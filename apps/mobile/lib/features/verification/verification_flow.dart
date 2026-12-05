import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../services/document_picker.dart';
import '../../services/secure_window.dart';
import '../../widgets/common.dart';

/// Clear-to-Match (FR-10 to FR-14). One step per screen, chosen from the server's state, so the member
/// can leave and come back at any point. Runs under FLAG_SECURE (documents and selfies on screen).
class VerificationFlow extends StatefulWidget {
  const VerificationFlow({super.key});

  @override
  State<VerificationFlow> createState() => _VerificationFlowState();
}

class _VerificationFlowState extends State<VerificationFlow> {
  ConsentText? _consent;
  String? _sessionId;
  bool _busy = false;
  bool _replacingDocument = false;
  Object? _error;
  final _appealNote = TextEditingController();

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    final state = AppScope.of(context);
    if (state.verification == null && !_busy) {
      _run(() async {
        await state.loadVerification();
        if (!(state.me?.hasVerificationConsent ?? false)) _consent = await state.verificationConsentText();
      });
    }
  }

  @override
  void dispose() {
    _appealNote.dispose();
    super.dispose();
  }

  Future<void> _run(Future<void> Function() action) async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await action();
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _upload(String kind, Future<PickedFile?> Function() pick) {
    final state = AppScope.of(context);
    return _run(() async {
      final file = await pick();
      if (file == null) return;
      await state.uploadDocument(kind, file);
      _replacingDocument = false;
    });
  }

  String _errorText(AppLocalizations l10n) {
    final e = _error;
    if (e is ApiException && e.code == 'invalid_document') return l10n.errorInvalidDocument;
    return errorMessage(l10n, e!);
  }

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final v = state.verification;
    final error = _error == null ? null : _errorText(l10n);
    void back() => Navigator.of(context).maybePop();

    Widget step(String title, {String? body, List<Widget> children = const [], Widget? bottom}) => StepScaffold(
          title: title,
          body: body,
          onBack: back,
          bottom: bottom,
          children: [...children, ErrorText(error)],
        );

    Widget content;
    if (v == null) {
      content = step(l10n.verifyTitle, children: [const Center(child: CircularProgressIndicator())]);
    } else if (!v.available) {
      content = step(l10n.verifyTitle, body: l10n.verifyUnavailable);
    } else if (!(state.me?.hasVerificationConsent ?? false)) {
      content = step(
        l10n.verifyConsentTitle,
        children: [if (_consent != null) Text(_consent!.text[state.languageCode] ?? _consent!.text['en']!, key: const Key('verify-consent-text'))],
        bottom: BusyButton(
          key: const Key('verify-agree'),
          label: l10n.consentAgree,
          busy: _busy || _consent == null,
          onPressed: () => _run(() => state.grantVerificationConsent(_consent!.version)),
        ),
      );
    } else if (v.claim == null) {
      content = step(l10n.claimTitle, children: [
        for (final (value, label) in [('divorced', l10n.claimDivorced), ('widowed', l10n.claimWidowed), ('legally_separated', l10n.claimSeparated)]) ...[
          OutlinedButton(key: Key('claim-$value'), onPressed: _busy ? null : () => _run(() => state.startVerification(value)), child: Text(label)),
          const SizedBox(height: 16),
        ],
      ]);
    } else if (v.memberCanEdit) {
      content = _editing(context, v, step);
    } else {
      content = _outcome(context, v, step);
    }

    return SecureScreen(child: content);
  }

  Widget _editing(BuildContext context, Verification v, Widget Function(String, {String? body, List<Widget> children, Widget? bottom}) step) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final banner = switch (v.status) {
      'info_requested' => [Text(l10n.statusInfoTitle, style: Theme.of(context).textTheme.titleLarge), if (v.message != null) Text(l10n.reviewerMessage(v.message!)), const Divider(height: 32)],
      'revoked' => [Text(l10n.statusRevokedTitle, style: Theme.of(context).textTheme.titleLarge), Text(_reason(l10n, v.reasonCode)), const Divider(height: 32)],
      _ => <Widget>[],
    };

    if (!v.identityReady) {
      if (v.identityCheck == 'failed' && _sessionId == null) {
        return step(l10n.identityFailedTitle, body: l10n.identityFailedBody(v.identityAttemptsLeft), children: [
          ...banner,
          if (v.identityAttemptsLeft > 0)
            OutlinedButton(
              key: const Key('identity-retry'),
              onPressed: _busy ? null : () => _run(() async => _sessionId = await state.startIdentityCheck()),
              child: Text(l10n.tryAgainButton),
            ),
          const SizedBox(height: 16),
          FilledButton(key: const Key('human-review'), onPressed: _busy ? null : () => _run(state.requestHumanReview), child: Text(l10n.humanReviewButton)),
        ]);
      }
      if (_sessionId == null) {
        return step(l10n.identityTitle, body: l10n.identityBody, children: banner,
            bottom: BusyButton(
              key: const Key('identity-start'),
              label: l10n.identityStartButton,
              busy: _busy,
              onPressed: () => _run(() async => _sessionId = await state.startIdentityCheck()),
            ));
      }
      // TODO(owner): replace with the chosen provider's capture SDK. Test mode lets testers pick the result.
      return step(l10n.identityTitle, body: l10n.identityTestNote, children: [
        for (final (outcome, label, key) in [('pass', l10n.identityTestPass, 'identity-pass'), ('fail', l10n.identityTestFail, 'identity-fail')]) ...[
          OutlinedButton(
            key: Key(key),
            onPressed: _busy
                ? null
                : () => _run(() async {
                      final id = _sessionId!;
                      _sessionId = null;
                      await state.completeIdentityCheck(id, fakeOutcome: outcome);
                    }),
            child: Text(label),
          ),
          const SizedBox(height: 16),
        ],
      ]);
    }

    if (v.needsHumanReviewPhotos) {
      return step(l10n.humanReviewTitle, body: l10n.humanReviewBody, children: [
        ...banner,
        _uploadRow(context, l10n.idPhotoLabel, v.documentKinds.contains('id_photo'), [
          (l10n.takePhotoButton, 'id-camera', () => _upload('id_photo', () => state.picker.camera())),
        ]),
        const SizedBox(height: 16),
        _uploadRow(context, l10n.selfieLabel, v.documentKinds.contains('selfie'), [
          (l10n.takePhotoButton, 'selfie-camera', () => _upload('selfie', () => state.picker.camera(selfie: true))),
        ]),
      ]);
    }

    final docTitle = v.requiredDocument == 'death_certificate' ? l10n.documentTitleDeath : l10n.documentTitleDecree;
    if (!v.hasRequiredDocument || _replacingDocument) {
      return step(docTitle, body: l10n.documentBody, children: [
        ...banner,
        for (final (label, key, pick) in [
          (l10n.takePhotoButton, 'doc-camera', state.picker.camera),
          (l10n.choosePhotoButton, 'doc-gallery', state.picker.gallery),
          (l10n.choosePdfButton, 'doc-pdf', state.picker.pdf),
        ]) ...[
          OutlinedButton(key: Key(key), onPressed: _busy ? null : () => _upload(v.requiredDocument, pick), child: Text(label)),
          const SizedBox(height: 12),
        ],
      ]);
    }

    return step(docTitle, children: [
      ...banner,
      _uploadRow(context, docTitle, true, const []),
      const SizedBox(height: 12),
      TextButton(key: const Key('replace-document'), onPressed: () => setState(() => _replacingDocument = true), child: Text(l10n.fixAndResendButton)),
    ], bottom: BusyButton(key: const Key('submit'), label: l10n.submitButton, busy: _busy, onPressed: v.canSubmit ? () => _run(state.submitVerification) : null));
  }

  Widget _outcome(BuildContext context, Verification v, Widget Function(String, {String? body, List<Widget> children, Widget? bottom}) step) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    switch (v.status) {
      case 'approved':
        return step(l10n.statusApprovedTitle, body: l10n.statusApprovedBody, children: [
          Chip(key: const Key('badge'), avatar: const Icon(Icons.verified, semanticLabel: ''), label: Text(l10n.badgeVerified)),
        ]);
      case 'rejected':
        final docTitle = v.requiredDocument == 'death_certificate' ? l10n.documentTitleDeath : l10n.documentTitleDecree;
        return step(l10n.statusRejectedTitle, children: [
          Text(_reason(l10n, v.reasonCode), key: const Key('reason'), style: Theme.of(context).textTheme.bodyLarge),
          if (v.message != null) ...[const SizedBox(height: 12), Text(l10n.reviewerMessage(v.message!))],
          const SizedBox(height: 24),
          // Documents are deleted at every decision, so an appeal brings a fresh copy.
          Text(l10n.appealNeedsDocument, key: const Key('appeal-needs-document')),
          const SizedBox(height: 12),
          _uploadRow(context, docTitle, v.hasRequiredDocument, v.hasRequiredDocument ? const [] : [
            (l10n.takePhotoButton, 'doc-camera', () => _upload(v.requiredDocument, state.picker.camera)),
            (l10n.choosePhotoButton, 'doc-gallery', () => _upload(v.requiredDocument, state.picker.gallery)),
            (l10n.choosePdfButton, 'doc-pdf', () => _upload(v.requiredDocument, state.picker.pdf)),
          ]),
          if (v.identityCheck == 'human_review') ...[
            const SizedBox(height: 12),
            _uploadRow(context, l10n.idPhotoLabel, v.documentKinds.contains('id_photo'),
                v.documentKinds.contains('id_photo') ? const [] : [(l10n.takePhotoButton, 'id-camera', () => _upload('id_photo', () => state.picker.camera()))]),
            const SizedBox(height: 12),
            _uploadRow(context, l10n.selfieLabel, v.documentKinds.contains('selfie'),
                v.documentKinds.contains('selfie') ? const [] : [(l10n.takePhotoButton, 'selfie-camera', () => _upload('selfie', () => state.picker.camera(selfie: true)))]),
          ],
          const SizedBox(height: 24),
          TextField(key: const Key('appeal-note'), controller: _appealNote, maxLength: 500, maxLines: 3, decoration: InputDecoration(labelText: l10n.appealLabel)),
        ], bottom: BusyButton(key: const Key('appeal'), label: l10n.appealButton, busy: _busy, onPressed: v.canAppeal ? () => _run(() => state.appealVerification(_appealNote.text)) : null));
      case 'appealed':
        return step(l10n.statusAppealedTitle, body: l10n.statusAppealedBody);
      default: // submitted, in_review
        return step(l10n.statusSubmittedTitle, body: l10n.statusSubmittedBody);
    }
  }

  Widget _uploadRow(BuildContext context, String label, bool done, List<(String, String, VoidCallback)> actions) => Card(
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            Row(children: [
              Icon(done ? Icons.check_circle : Icons.radio_button_unchecked, semanticLabel: ''),
              const SizedBox(width: 12),
              Expanded(child: Text(done ? '$label · ${AppLocalizations.of(context).documentAdded}' : label)),
            ]),
            for (final (text, key, onPressed) in actions) ...[
              const SizedBox(height: 12),
              OutlinedButton(key: Key(key), onPressed: _busy ? null : onPressed, child: Text(text)),
            ],
          ]),
        ),
      );

  static String _reason(AppLocalizations l10n, String? code) => switch (code) {
        'document_unreadable' => l10n.reason_document_unreadable,
        'document_not_accepted' => l10n.reason_document_not_accepted,
        'name_mismatch' => l10n.reason_name_mismatch,
        'status_not_shown' => l10n.reason_status_not_shown,
        'identity_not_confirmed' => l10n.reason_identity_not_confirmed,
        'suspected_forgery' => l10n.reason_suspected_forgery,
        'report' => l10n.reason_report,
        'expired' => l10n.reason_expired,
        'identity_changed' => l10n.reason_identity_changed,
        _ => l10n.reason_admin_decision,
      };
}

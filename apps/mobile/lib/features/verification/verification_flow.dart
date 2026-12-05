import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../config/test_tools.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../services/document_picker.dart';
import '../../services/secure_window.dart';
import '../../ui/ui.dart';
import '../../widgets/common.dart';
import 'test_identity_check.dart';

/// Verification has four numbered steps: consent, status, photo check, document.
const verificationSteps = 4;

/// A file picked but not sent yet (screen B8): kept in memory only, on a secure screen.
typedef _Pending = ({String kind, PickedFile file, Future<PickedFile?> Function() pick, bool camera});

/// Clear-to-Match (FR-10 to FR-14), screens B1 to B14 in docs/ui/screens/B-clear-to-match.md. The server's state
/// picks the screen, so the member can leave and come back at any point. A few steps are local to the app (Why we
/// check, Preview, Appeal), and Back moves between those. Runs under FLAG_SECURE (documents and selfies on screen).
class VerificationFlow extends StatefulWidget {
  const VerificationFlow({super.key});

  @override
  State<VerificationFlow> createState() => _VerificationFlowState();
}

class _VerificationFlowState extends State<VerificationFlow> {
  ConsentText? _consent;
  Object? _loadError;
  bool _whySeen = false;
  bool _consentTicked = false;
  ({String sessionId, String provider})? _session;
  _Pending? _pending;
  bool _appealing = false;
  bool _replacingDocument = false;
  bool _busy = false;
  Object? _error;
  final _appealNote = TextEditingController();

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _appealNote.dispose();
    super.dispose();
  }

  Future<void> _load() async {
    final state = AppScope.read(context);
    setState(() => _loadError = null);
    try {
      if (state.verification == null) await state.loadVerification();
      if (!(state.me?.hasVerificationConsent ?? false)) _consent = await state.verificationConsentText();
      if (mounted) setState(() {});
    } on ApiException catch (e) {
      if (mounted) setState(() => _loadError = e);
    }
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

  /// Picks a file and shows it on Preview; nothing is sent until the member taps Send this.
  Future<void> _pick(String kind, Future<PickedFile?> Function() pick, {bool camera = false}) async {
    setState(() => _error = null);
    final file = await pick();
    if (file == null || !mounted) return;
    setState(() => _pending = (kind: kind, file: file, pick: pick, camera: camera));
  }

  Future<void> _sendPending() {
    final p = _pending!;
    final state = AppScope.read(context);
    return _run(() async {
      await state.uploadDocument(p.kind, p.file);
      _pending = null;
      _replacingDocument = false;
    });
  }

  void _startCheck() {
    final state = AppScope.read(context);
    _run(() async => _session = await state.startIdentityCheck());
  }

  String _errorText(AppLocalizations l10n) {
    final e = _error;
    if (e is ApiException && e.code == 'invalid_document') return l10n.errorInvalidDocument;
    return errorMessage(l10n, e!);
  }

  /// Back on a local step goes to the step before it; otherwise it leaves the flow.
  VoidCallback? get _localBack {
    if (_pending != null) return () => setState(() => _pending = null);
    if (_appealing) return () => setState(() => _appealing = false);
    if (_replacingDocument) return () => setState(() => _replacingDocument = false);
    final consented = AppScope.read(context).me?.hasVerificationConsent ?? false;
    if (!consented && _whySeen) return () => setState(() => _whySeen = false);
    return null;
  }

  @override
  Widget build(BuildContext context) {
    final localBack = _localBack;
    return SecureScreen(
      child: PopScope(
        canPop: localBack == null,
        onPopInvokedWithResult: (didPop, _) {
          if (!didPop) localBack?.call();
        },
        child: _screen(context, localBack),
      ),
    );
  }

  Widget _screen(BuildContext context, VoidCallback? localBack) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final v = state.verification;
    final error = _error == null ? null : _errorText(l10n);
    void close() => Navigator.of(context).maybePop();

    Widget page(
      String title, {
      String? body,
      int? step,
      List<Widget> children = const [],
      Widget? primary,
      Widget? secondary,
    }) =>
        StepPage(
          title: title,
          body: body,
          step: step == null ? null : (step, verificationSteps),
          onBack: localBack ?? close,
          topActions: const [LanguageButton()],
          primary: primary,
          secondary: secondary,
          children: [
            ...children,
            if (error != null) ...[
              const SizedBox(height: AppSpace.l),
              Semantics(liveRegion: true, child: AppBanner(key: const Key('error'), kind: BannerKind.error, message: error)),
            ],
          ],
        );
    final closeButton = SecondaryButton(key: const Key('verify-done'), label: l10n.closeButton, onPressed: close);

    if (_loadError != null) {
      final e = _loadError!;
      return page(l10n.verifyTitle, children: [
        ErrorState(
          key: const Key('verify-load-error'),
          message: errorMessage(l10n, e),
          offline: e is ApiException && e.isNetwork,
          onRetry: _load,
        ),
      ]);
    }
    if (v == null) return page(l10n.verifyTitle, children: const [LoadingSkeleton(rows: 3)]);
    if (!v.available) return page(l10n.verifyTitle, body: l10n.verifyUnavailable, primary: closeButton);

    final pending = _pending;
    if (pending != null) {
      return page(
        l10n.previewTitle,
        body: l10n.previewBody,
        primary: PrimaryButton(key: const Key('preview-use'), label: l10n.previewUse, busy: _busy, onPressed: _sendPending),
        secondary: SecondaryButton(
          key: const Key('preview-retake'),
          label: pending.camera ? l10n.previewRetakePhoto : l10n.previewRetakeFile,
          icon: pending.camera ? Icons.photo_camera_outlined : Icons.folder_open_outlined,
          onPressed: _busy ? null : () => _pick(pending.kind, pending.pick, camera: pending.camera),
        ),
        children: [FilePreview(bytes: pending.file.bytes, isPdf: pending.file.contentType == 'application/pdf')],
      );
    }

    if (!(state.me?.hasVerificationConsent ?? false)) {
      if (!_whySeen) {
        return page(
          l10n.verifyWhyTitle,
          body: l10n.verifyWhyBody,
          primary: PrimaryButton(key: const Key('verify-why-next'), label: l10n.continueButton, onPressed: () => setState(() => _whySeen = true)),
          children: [
            IconLine(icon: Icons.person_outline, text: l10n.verifyWhyPerson),
            IconLine(icon: Icons.lock_outline, text: l10n.verifyWhyPrivate),
            IconLine(icon: Icons.delete_outline, text: l10n.verifyWhyDeleted),
            IconLine(icon: Icons.verified_outlined, text: l10n.verifyWhyBadge),
          ],
        );
      }
      final consent = _consent;
      return page(
        l10n.verifyConsentTitle,
        step: 1,
        primary: consent == null
            ? null
            : PrimaryButton(
                key: const Key('verify-agree'),
                label: l10n.continueButton,
                busy: _busy,
                onPressed: _consentTicked ? () => _run(() => state.grantVerificationConsent(consent.version)) : null,
              ),
        children: consent == null
            ? const [LoadingSkeleton(rows: 2)]
            : [
                QuoteCard(text: consent.text[state.languageCode] ?? consent.text['en']!, textKey: const Key('verify-consent-text')),
                const SizedBox(height: AppSpace.xl),
                CheckRow(
                  key: const Key('verify-consent-check'),
                  label: l10n.consentCheck,
                  value: _consentTicked,
                  onChanged: (on) => setState(() => _consentTicked = on),
                ),
              ],
      );
    }

    if (v.claim == null) {
      return page(l10n.claimTitle, body: l10n.claimBody, step: 2, children: [
        for (final (value, label) in [('divorced', l10n.claimDivorced), ('widowed', l10n.claimWidowed), ('legally_separated', l10n.claimSeparated)]) ...[
          SecondaryButton(key: Key('claim-$value'), label: label, onPressed: _busy ? null : () => _run(() => state.startVerification(value))),
          const SizedBox(height: AppSpace.l),
        ],
      ]);
    }

    return v.memberCanEdit ? _editing(context, v, page) : _outcome(context, v, page, closeButton);
  }

  Widget _editing(BuildContext context, Verification v, _Page page) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final banner = switch (v.status) {
      'info_requested' => [
          v.message == null
              ? AppBanner(key: const Key('status-banner'), kind: BannerKind.warning, message: l10n.statusInfoTitle)
              : AppBanner(key: const Key('status-banner'), kind: BannerKind.warning, title: l10n.statusInfoTitle, message: l10n.reviewerMessage(v.message!)),
          const SizedBox(height: AppSpace.xl),
        ],
      'revoked' => [
          AppBanner(key: const Key('status-banner'), kind: BannerKind.warning, title: l10n.statusRevokedTitle, message: _reason(l10n, v.reasonCode)),
          const SizedBox(height: AppSpace.xl),
        ],
      _ => <Widget>[],
    };
    final askPerson = PrimaryButton(key: const Key('human-review'), label: l10n.humanReviewButton, busy: _busy, onPressed: () => _run(state.requestHumanReview));

    if (!v.identityReady) {
      final session = _session;
      if (session != null) {
        // The fake provider's pass/fail picker is compiled out of production builds (testToolsCompiled).
        if (testToolsCompiled && state.config.allowsTestTools && session.provider == 'fake') {
          return page(l10n.identityTitle, step: 3, children: [
            ...banner,
            TestIdentityCheck(
              busy: _busy,
              onResult: (outcome) => _run(() async {
                _session = null;
                await state.completeIdentityCheck(session.sessionId, fakeOutcome: outcome);
              }),
            ),
          ]);
        }
        // TODO(owner): the chosen provider's capture SDK replaces this screen; until then a person checks.
        return page(l10n.identityTitle, body: l10n.identityNotReady, step: 3, children: banner, primary: askPerson);
      }
      if (v.identityCheck == 'failed') {
        return page(
          l10n.identityFailedTitle,
          body: l10n.identityFailedBody(v.identityAttemptsLeft),
          step: 3,
          children: banner,
          primary: askPerson,
          secondary: v.identityAttemptsLeft > 0
              ? SecondaryButton(key: const Key('identity-retry'), label: l10n.tryAgainButton, icon: Icons.refresh, onPressed: _busy ? null : _startCheck)
              : null,
        );
      }
      return page(
        l10n.identityTitle,
        body: l10n.identityBody,
        step: 3,
        primary: PrimaryButton(key: const Key('identity-start'), label: l10n.identityStartButton, busy: _busy, onPressed: _startCheck),
        children: [
          ...banner,
          IconLine(icon: Icons.wb_sunny_outlined, text: l10n.identityTipLight),
          IconLine(icon: Icons.badge_outlined, text: l10n.identityTipId),
        ],
      );
    }

    if (v.needsHumanReviewPhotos) {
      return page(l10n.humanReviewTitle, body: l10n.humanReviewBody, step: 3, children: [
        ...banner,
        ..._personCheckSlots(context, v),
      ]);
    }

    final docTitle = _docTitle(l10n, v);
    if (!v.hasRequiredDocument || _replacingDocument) {
      return page(docTitle, body: l10n.documentBody, step: 4, children: [
        ...banner,
        IconLine(icon: Icons.wb_sunny_outlined, text: l10n.documentTipFlat),
        IconLine(icon: Icons.crop_free, text: l10n.documentTipReadable),
        IconLine(icon: Icons.picture_as_pdf_outlined, text: l10n.documentTipPdf),
        const SizedBox(height: AppSpace.s),
        ..._documentButtons(context, v),
      ]);
    }

    return page(
      l10n.readyTitle,
      body: l10n.readyBody,
      step: 4,
      primary: PrimaryButton(key: const Key('submit'), label: l10n.submitButton, busy: _busy, onPressed: v.canSubmit ? () => _run(state.submitVerification) : null),
      children: [
        ...banner,
        UploadSlot(label: _docName(l10n, v), done: true),
        if (v.identityCheck == 'human_review') ...[
          const SizedBox(height: AppSpace.m),
          UploadSlot(label: l10n.idPhotoLabel, done: v.documentKinds.contains('id_photo')),
          const SizedBox(height: AppSpace.m),
          UploadSlot(label: l10n.selfieLabel, done: v.documentKinds.contains('selfie')),
        ],
        const SizedBox(height: AppSpace.l),
        Align(
          alignment: AlignmentDirectional.centerStart,
          child: TextAction(
            key: const Key('replace-document'),
            label: l10n.fixAndResendButton,
            icon: Icons.restart_alt,
            onPressed: () => setState(() => _replacingDocument = true),
          ),
        ),
      ],
    );
  }

  Widget _outcome(BuildContext context, Verification v, _Page page, Widget closeButton) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    switch (v.status) {
      case 'approved':
        return page(l10n.statusApprovedTitle, body: l10n.statusApprovedBody, primary: closeButton, children: const [
          Align(alignment: AlignmentDirectional.centerStart, child: VerifiedBadge(key: Key('badge'))),
        ]);
      case 'rejected' when _appealing:
        return page(
          l10n.appealTitle,
          primary: PrimaryButton(
            key: const Key('appeal'),
            label: l10n.appealSendButton,
            busy: _busy,
            onPressed: v.canAppeal ? () => _run(() => state.appealVerification(_appealNote.text)) : null,
          ),
          children: [
            // Documents are deleted at every decision, so an appeal brings a fresh copy.
            Text(l10n.appealNeedsDocument, key: const Key('appeal-needs-document'), style: Theme.of(context).textTheme.bodyLarge),
            const SizedBox(height: AppSpace.xl),
            UploadSlot(label: _docName(l10n, v), done: v.hasRequiredDocument, actions: _documentButtons(context, v)),
            if (v.identityCheck == 'human_review') ...[const SizedBox(height: AppSpace.m), ..._personCheckSlots(context, v)],
            const SizedBox(height: AppSpace.xl),
            InputField(label: l10n.appealLabel, fieldKey: const Key('appeal-note'), controller: _appealNote, maxLength: 500, maxLines: 4),
          ],
        );
      case 'rejected':
        return page(
          l10n.statusRejectedTitle,
          primary: PrimaryButton(key: const Key('appeal-start'), label: l10n.appealButton, onPressed: () => setState(() => _appealing = true)),
          children: [
            Text(_reason(l10n, v.reasonCode), key: const Key('reason'), style: Theme.of(context).textTheme.titleMedium),
            if (v.message != null) ...[const SizedBox(height: AppSpace.l), QuoteCard(text: l10n.reviewerMessage(v.message!))],
            const SizedBox(height: AppSpace.xl),
            Text(l10n.appealIntro, style: Theme.of(context).textTheme.bodyLarge),
          ],
        );
      case 'appealed':
        return page(l10n.statusAppealedTitle, body: l10n.statusAppealedBody, primary: closeButton);
      default: // submitted, in_review
        return page(l10n.statusSubmittedTitle, body: l10n.statusSubmittedBody, primary: closeButton, children: [
          IconLine(icon: Icons.check, text: l10n.reviewStepSent),
          IconLine(icon: Icons.hourglass_top, text: l10n.reviewStepChecking),
          IconLine(icon: Icons.notifications_none, text: l10n.reviewStepResult),
        ]);
    }
  }

  List<Widget> _documentButtons(BuildContext context, Verification v) {
    final picker = AppScope.of(context).picker;
    final l10n = AppLocalizations.of(context);
    final kind = v.requiredDocument;
    return [
      for (final (label, key, icon, pick, camera) in [
        (l10n.takePhotoButton, 'doc-camera', Icons.photo_camera_outlined, () => picker.camera(), true),
        (l10n.choosePhotoButton, 'doc-gallery', Icons.photo_library_outlined, picker.gallery, false),
        (l10n.choosePdfButton, 'doc-pdf', Icons.picture_as_pdf_outlined, picker.pdf, false),
      ]) ...[
        SecondaryButton(key: Key(key), label: label, icon: icon, onPressed: _busy ? null : () => _pick(kind, pick, camera: camera)),
        const SizedBox(height: AppSpace.m),
      ],
    ];
  }

  List<Widget> _personCheckSlots(BuildContext context, Verification v) {
    final picker = AppScope.of(context).picker;
    final l10n = AppLocalizations.of(context);
    Widget camera(String key, String kind, {bool selfie = false}) => SecondaryButton(
          key: Key(key),
          label: l10n.takePhotoButton,
          icon: Icons.photo_camera_outlined,
          onPressed: _busy ? null : () => _pick(kind, () => picker.camera(selfie: selfie), camera: true),
        );
    return [
      UploadSlot(label: l10n.idPhotoLabel, tip: l10n.idPhotoTip, done: v.documentKinds.contains('id_photo'), actions: [camera('id-camera', 'id_photo')]),
      const SizedBox(height: AppSpace.m),
      UploadSlot(label: l10n.selfieLabel, tip: l10n.selfieTip, done: v.documentKinds.contains('selfie'), actions: [camera('selfie-camera', 'selfie', selfie: true)]),
    ];
  }

  static String _docTitle(AppLocalizations l10n, Verification v) =>
      v.requiredDocument == 'death_certificate' ? l10n.documentTitleDeath : l10n.documentTitleDecree;

  /// The document's name, for slots: "Court decree", not the instruction "Add your court decree".
  static String _docName(AppLocalizations l10n, Verification v) =>
      v.requiredDocument == 'death_certificate' ? l10n.documentNameDeath : l10n.documentNameDecree;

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

typedef _Page = Widget Function(String title, {String? body, int? step, List<Widget> children, Widget? primary, Widget? secondary});

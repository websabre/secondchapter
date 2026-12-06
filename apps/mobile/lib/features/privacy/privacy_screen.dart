import 'package:intl/intl.dart';
import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../ui/ui.dart';
import '../../widgets/common.dart';
import '../../widgets/labels.dart';
import '../settings/settings_screens.dart';

// Slice H (docs/ui/screens/H-settings.md). FR-70 and DPDP: pause, what the member agreed to (with withdrawal), and a
// copy of their data.

/// H4: Privacy and your data.
class PrivacyScreen extends StatefulWidget {
  const PrivacyScreen({super.key});

  @override
  State<PrivacyScreen> createState() => _PrivacyScreenState();
}

class _PrivacyScreenState extends State<PrivacyScreen> {
  List<Map<String, dynamic>>? _consents;
  bool _busy = false;
  Object? _error;

  @override
  void initState() {
    super.initState();
    _loadConsents();
  }

  Future<void> _loadConsents() async {
    try {
      final c = await AppScope.read(context).consents();
      if (mounted) setState(() => _consents = c);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  String _date(String iso) => DateFormat.yMMMd(AppScope.read(context).languageCode).format(DateTime.parse(iso).toLocal());

  Future<void> _guard(Future<void> Function() action) async {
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

  Future<void> _pause(bool on) async {
    final l10n = AppLocalizations.of(context);
    final state = AppScope.read(context);
    if (on &&
        !await showConfirmDialog(context,
            title: l10n.pauseConfirmTitle,
            consequences: [l10n.pauseWhat1, l10n.pauseWhat2, l10n.pauseWhat3],
            confirmLabel: l10n.pauseSwitch,
            cancelLabel: l10n.cancelButton)) {
      return;
    }
    await _guard(() => state.pause(on));
  }

  Future<void> _withdrawVerification() async {
    final l10n = AppLocalizations.of(context);
    final state = AppScope.read(context);
    if (!await showConfirmDialog(context,
        title: l10n.consentWithdrawVerificationTitle,
        consequences: [l10n.consentWithdrawVerificationBody],
        confirmLabel: l10n.consentWithdraw,
        cancelLabel: l10n.cancelButton,
        destructive: true,
        confirmKey: const Key('withdraw-yes'))) {
      return;
    }
    await _guard(() async {
      final c = await state.withdrawConsent('verification');
      if (mounted) setState(() => _consents = c);
    });
  }

  Widget _card({Key? key, required List<Widget> children}) => Padding(
        padding: const EdgeInsets.only(bottom: AppSpace.m),
        child: DecoratedBox(
          key: key,
          decoration: BoxDecoration(
            color: AppColors.surface,
            borderRadius: BorderRadius.circular(AppRadius.card),
            border: Border.all(color: AppColors.divider),
          ),
          child: Padding(
            padding: const EdgeInsets.all(AppSpace.l),
            child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: children),
          ),
        ),
      );

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final state = AppScope.of(context);
    final text = Theme.of(context).textTheme;
    final paused = state.me?.status == 'paused';
    final e = _error;
    return StepPage(
      title: l10n.privacyTitle,
      onBack: () => Navigator.of(context).maybePop(),
      topActions: const [LanguageButton()],
      children: [
        if (e != null) ...[
          AppBanner(kind: BannerKind.error, message: errorMessage(l10n, e)),
          const SizedBox(height: AppSpace.m),
        ],
        _card(key: const Key('pause-card'), children: [
          Semantics(
            liveRegion: true,
            child: Text(paused ? l10n.pausedTitle : l10n.accountActive, style: text.titleMedium),
          ),
          const SizedBox(height: AppSpace.xs),
          Text(l10n.pauseHelp, style: text.bodyMedium),
          const SizedBox(height: AppSpace.m),
          SecondaryButton(
            key: const Key('pause-switch'),
            label: paused ? l10n.pauseOffButton : l10n.pauseSwitch,
            icon: paused ? Icons.play_arrow_outlined : Icons.pause_outlined,
            busy: _busy,
            onPressed: () => _pause(!paused),
          ),
        ]),
        SectionHeading(title: l10n.consentsTitle),
        if (_consents == null && e == null) const LoadingSkeleton(rows: 2),
        for (final c in _consents ?? const <Map<String, dynamic>>[])
          _card(key: Key('consent-${c['purpose']}'), children: [
            Text(label(l10n, 'consent_${c['purpose']}'), style: text.titleMedium),
            const SizedBox(height: AppSpace.xs),
            Text(c['text'] as String, style: text.bodyLarge),
            const SizedBox(height: AppSpace.s),
            Text(
              c['withdrawnAt'] != null ? l10n.consentWithdrawn(_date(c['withdrawnAt'] as String)) : l10n.consentGiven(_date(c['grantedAt'] as String)),
              style: text.bodyMedium!.copyWith(color: AppColors.inkMuted),
            ),
            if (c['withdrawnAt'] == null && c['purpose'] == 'verification')
              Align(
                alignment: AlignmentDirectional.centerStart,
                child: TextAction(
                  key: const Key('withdraw-verification'),
                  label: l10n.consentWithdraw,
                  destructive: true,
                  onPressed: _busy ? null : _withdrawVerification,
                ),
              ),
            if (c['withdrawnAt'] == null && c['purpose'] == 'account') ...[
              const SizedBox(height: AppSpace.xs),
              Text(l10n.consentAccountNote, style: text.bodyMedium),
            ],
          ]),
        SectionHeading(title: l10n.exportTitle),
        SectionRow(
          key: const Key('export'),
          icon: Icons.download_outlined,
          title: l10n.exportButton,
          onTap: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const ExportScreen())),
        ),
      ],
    );
  }
}

import 'dart:convert';

import 'package:intl/intl.dart';
import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../widgets/common.dart';
import '../../widgets/labels.dart';

/// FR-70 and DPDP: pause, what the member agreed to (with withdrawal), and a copy of their data.
class PrivacyScreen extends StatefulWidget {
  const PrivacyScreen({super.key});

  @override
  State<PrivacyScreen> createState() => _PrivacyScreenState();
}

class _PrivacyScreenState extends State<PrivacyScreen> {
  List<Map<String, dynamic>>? _consents;
  String? _export;
  bool _busy = false;

  @override
  void initState() {
    super.initState();
    AppScope.read(context).consents().then((c) {
      if (mounted) setState(() => _consents = c);
    });
  }

  String _date(String iso) => DateFormat.yMMMd(AppScope.read(context).languageCode).format(DateTime.parse(iso).toLocal());

  Future<void> _guard(Future<void> Function() action) async {
    setState(() => _busy = true);
    try {
      await action();
    } catch (e) {
      if (mounted) ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(errorMessage(AppLocalizations.of(context), e))));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _withdrawVerification() async {
    final l10n = AppLocalizations.of(context);
    final yes = await showDialog<bool>(
      context: context,
      builder: (c) => AlertDialog(
        title: Text(l10n.consentWithdrawVerificationTitle),
        content: Text(l10n.consentWithdrawVerificationBody),
        actions: [
          TextButton(onPressed: () => Navigator.pop(c, false), child: Text(l10n.cancelButton)),
          FilledButton(key: const Key('withdraw-yes'), onPressed: () => Navigator.pop(c, true), child: Text(l10n.consentWithdraw)),
        ],
      ),
    );
    if (yes != true || !mounted) return;
    await _guard(() async {
      final c = await AppScope.read(context).withdrawConsent('verification');
      if (mounted) setState(() => _consents = c);
    });
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final state = AppScope.of(context);
    final theme = Theme.of(context);
    final paused = state.me?.status == 'paused';
    return StepScaffold(
      title: l10n.privacyTitle,
      onBack: () => Navigator.of(context).maybePop(),
      children: [
        SwitchListTile(
          key: const Key('pause-switch'),
          contentPadding: EdgeInsets.zero,
          title: Text(l10n.pauseSwitch),
          subtitle: Text(l10n.pauseHelp),
          value: paused,
          onChanged: _busy ? null : (on) => _guard(() => state.pause(on)),
        ),
        const Divider(height: 32),
        Text(l10n.consentsTitle, style: theme.textTheme.titleLarge),
        for (final c in _consents ?? const <Map<String, dynamic>>[])
          Card(
            key: Key('consent-${c['purpose']}'),
            child: Padding(
              padding: const EdgeInsets.all(16),
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                Text(label(l10n, 'consent_${c['purpose']}'), style: theme.textTheme.titleMedium),
                const SizedBox(height: 4),
                Text(c['text'] as String),
                const SizedBox(height: 8),
                Text(c['withdrawnAt'] != null ? l10n.consentWithdrawn(_date(c['withdrawnAt'] as String)) : l10n.consentGiven(_date(c['grantedAt'] as String))),
                if (c['withdrawnAt'] == null && c['purpose'] == 'verification')
                  Align(
                    alignment: Alignment.centerLeft,
                    child: TextButton(key: const Key('withdraw-verification'), onPressed: _busy ? null : _withdrawVerification, child: Text(l10n.consentWithdraw)),
                  ),
                if (c['withdrawnAt'] == null && c['purpose'] == 'account') Text(l10n.consentAccountNote),
              ]),
            ),
          ),
        const Divider(height: 32),
        OutlinedButton(
          key: const Key('export'),
          onPressed: _busy
              ? null
              : () => _guard(() async {
                    final data = await state.exportData();
                    if (mounted) setState(() => _export = const JsonEncoder.withIndent('  ').convert(data));
                  }),
          child: Text(l10n.exportButton),
        ),
        if (_export != null) ...[
          const SizedBox(height: 12),
          Text(l10n.exportReady, style: theme.textTheme.titleMedium),
          SelectableText(_export!, key: const Key('export-json')),
        ],
      ],
    );
  }
}

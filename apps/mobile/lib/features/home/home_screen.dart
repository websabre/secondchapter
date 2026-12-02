import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../widgets/common.dart';

/// Placeholder home after sign-in: greeting and account settings (biometric unlock, sign out, delete).
/// Verification (M3), profile and matches (M4/M5) are added here.
class HomeScreen extends StatelessWidget {
  const HomeScreen({super.key});

  Future<void> _confirmDelete(BuildContext context) async {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final yes = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: Text(l10n.deleteConfirmTitle),
        content: Text(l10n.deleteConfirmBody),
        actions: [
          TextButton(key: const Key('delete-cancel'), onPressed: () => Navigator.pop(dialogContext, false), child: Text(l10n.cancelButton)),
          FilledButton(key: const Key('delete-yes'), onPressed: () => Navigator.pop(dialogContext, true), child: Text(l10n.deleteConfirmYes)),
        ],
      ),
    );
    if (yes != true) return;
    try {
      await state.deleteAccount();
    } on ApiException catch (e) {
      if (context.mounted) {
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(errorMessage(l10n, e))));
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final theme = Theme.of(context);
    return StepScaffold(
      title: l10n.homeTitle(state.me?.name ?? ''),
      body: l10n.homeBody,
      children: [
        const Divider(height: 32),
        Text(l10n.settingsTitle, style: theme.textTheme.titleLarge),
        if (state.biometricAvailable)
          SwitchListTile(
            key: const Key('biometric-switch'),
            contentPadding: EdgeInsets.zero,
            title: Text(l10n.biometricSwitch),
            value: state.biometricEnabled,
            onChanged: state.setBiometric,
          ),
        const SizedBox(height: 16),
        OutlinedButton(key: const Key('logout'), onPressed: state.logout, child: Text(l10n.logoutButton)),
        const SizedBox(height: 32),
        TextButton(
          key: const Key('delete-account'),
          style: TextButton.styleFrom(foregroundColor: theme.colorScheme.error),
          onPressed: () => _confirmDelete(context),
          child: Text(l10n.deleteAccountButton),
        ),
      ],
    );
  }
}

import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../services/api_client.dart';
import '../../ui/ui.dart';
import '../../widgets/common.dart';
import '../billing/plan_screen.dart';
import '../feedback/feedback_screen.dart';
import '../messaging/messaging_screens.dart';
import '../privacy/privacy_screen.dart';
import '../profile/profile_screens.dart';
import '../verification/verification_flow.dart';
import 'updates_button.dart';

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
      topActions: const [UpdatesButton(), LanguageButton()],
      wrapActions: true,
      children: [
        if (state.me?.clearToMatch ?? false)
          const Align(alignment: AlignmentDirectional.centerStart, child: VerifiedBadge(key: Key('home-badge')))
        else
          Card(
            child: Padding(
              padding: const EdgeInsets.all(16),
              child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
                Text(l10n.verifyCardTitle, style: theme.textTheme.titleLarge),
                const SizedBox(height: 8),
                Text(l10n.verifyCardBody),
                const SizedBox(height: 16),
                FilledButton(
                  key: const Key('open-verification'),
                  onPressed: () async {
                    state.verification = null;
                    await Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const VerificationFlow()));
                  },
                  child: Text((state.me?.verificationStatus ?? 'not_started') == 'not_started' ? l10n.verifyStartButton : l10n.verifyContinueButton),
                ),
              ]),
            ),
          ),
        const SizedBox(height: 16),
        OutlinedButton(
          key: const Key('open-profile'),
          onPressed: () {
            state.profile = null;
            Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const ProfileScreen()));
          },
          child: Text(l10n.profileButton),
        ),
        const SizedBox(height: 12),
        OutlinedButton(
          key: const Key('open-plans'),
          onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const PlanScreen())),
          child: Text(l10n.plansButton),
        ),
        const SizedBox(height: 12),
        OutlinedButton(
          key: const Key('open-support'),
          onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const SupportScreen())),
          child: Text(l10n.supportTitle),
        ),
        const SizedBox(height: 12),
        OutlinedButton(
          key: const Key('open-my-reports'),
          onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const MyReportsScreen())),
          child: Text(l10n.myReportsTitle),
        ),
        const SizedBox(height: 12),
        OutlinedButton(
          key: const Key('open-privacy'),
          onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const PrivacyScreen())),
          child: Text(l10n.privacyButton),
        ),
        const SizedBox(height: 12),
        OutlinedButton(
          key: const Key('open-feedback'),
          onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const FeedbackScreen())),
          child: Text(l10n.feedbackButton),
        ),
        const Divider(height: 32),
        Text(l10n.settingsTitle, style: theme.textTheme.titleLarge),
        if (state.biometricAvailable)
          SwitchListTile(
            key: const Key('biometric-switch'),
            contentPadding: EdgeInsets.zero,
            title: Text(l10n.biometricSwitch),
            value: state.biometricEnabled,
            onChanged: (on) => state.setBiometric(on, l10n.biometricReason),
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

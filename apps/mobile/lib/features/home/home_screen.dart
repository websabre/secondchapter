import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../ui/ui.dart';
import '../../widgets/common.dart';
import '../billing/plan_screen.dart';
import '../feedback/feedback_screen.dart';
import '../messaging/messaging_screens.dart';
import '../privacy/privacy_screen.dart';
import '../profile/profile_screens.dart';
import '../settings/settings_screens.dart';
import '../verification/verification_flow.dart';
import 'updates_button.dart';

// Slice H (docs/ui/screens/H-settings.md): the Me tab, grouped into sections (checkpoint 1, decision 11).

/// H1: the member's own hub. Your profile, Safety and help, Settings, Account.
class HomeScreen extends StatelessWidget {
  const HomeScreen({super.key});

  @override
  Widget build(BuildContext context) {
    final state = AppScope.of(context);
    final l10n = AppLocalizations.of(context);
    final nav = Navigator.of(context);
    void open(Widget screen) => nav.push(MaterialPageRoute<void>(builder: (_) => screen));
    final paused = state.me?.status == 'paused';
    return StepPage(
      title: l10n.homeTitle(state.me?.name ?? ''),
      body: l10n.meBody,
      topActions: const [UpdatesButton(), LanguageButton()],
      wrapActions: true,
      children: [
        if (state.me?.clearToMatch ?? false)
          const Align(alignment: AlignmentDirectional.centerStart, child: VerifiedBadge(key: Key('home-badge')))
        else ...[
          AppBanner(kind: BannerKind.info, title: l10n.verifyCardTitle, message: l10n.verifyCardBody),
          const SizedBox(height: AppSpace.m),
          PrimaryButton(
            key: const Key('open-verification'),
            label: (state.me?.verificationStatus ?? 'not_started') == 'not_started' ? l10n.verifyStartButton : l10n.verifyContinueButton,
            onPressed: () {
              state.verification = null;
              open(const VerificationFlow());
            },
          ),
        ],
        SectionHeading(title: l10n.meSectionProfile),
        SectionRow(
          key: const Key('open-profile'),
          icon: Icons.person_outline,
          title: l10n.profileButton,
          onTap: () {
            state.profile = null;
            open(const ProfileScreen());
          },
        ),
        SectionRow(
          key: const Key('open-visibility'),
          icon: Icons.visibility_outlined,
          title: l10n.whoSeesWhat,
          onTap: () async {
            await state.loadProfile(); // the screen edits the profile's rungs
            open(const VisibilityScreen());
          },
        ),
        SectionRow(key: const Key('open-plans'), icon: Icons.workspace_premium_outlined, title: l10n.plansButton, onTap: () => open(const PlanScreen())),
        SectionHeading(title: l10n.meSectionSafety),
        SectionRow(key: const Key('open-support'), icon: Icons.support_agent, title: l10n.supportTitle, onTap: () => open(const SupportScreen())),
        SectionRow(key: const Key('open-my-reports'), icon: Icons.flag_outlined, title: l10n.myReportsTitle, onTap: () => open(const MyReportsScreen())),
        SectionRow(key: const Key('open-feedback'), icon: Icons.rate_review_outlined, title: l10n.feedbackButton, onTap: () => open(const FeedbackScreen())),
        SectionHeading(title: l10n.settingsTitle),
        SectionRow(
          key: const Key('open-notification-settings'),
          icon: Icons.notifications_none,
          title: l10n.notificationsSettingsTitle,
          state: l10n.notificationsInApp,
          onTap: () => open(const NotificationSettingsScreen()),
        ),
        SectionRow(
          key: const Key('open-language'),
          icon: Icons.translate,
          title: l10n.languageTitle,
          state: state.languageCode == 'te' ? 'తెలుగు' : 'English',
          onTap: () => open(const LanguageSettingsScreen()),
        ),
        SectionRow(
          key: const Key('open-privacy'),
          icon: Icons.lock_outline,
          title: l10n.privacyButton,
          state: paused ? l10n.statePaused : null,
          onTap: () => open(const PrivacyScreen()),
        ),
        if (state.biometricAvailable)
          SwitchRow(
            key: const Key('biometric-switch'),
            title: l10n.biometricSwitch,
            value: state.biometricEnabled,
            onChanged: (on) => state.setBiometric(on, l10n.biometricReason),
          ),
        SectionHeading(title: l10n.meSectionAccount),
        SectionRow(key: const Key('logout'), icon: Icons.logout, title: l10n.logoutButton, onTap: state.logout),
        SectionRow(
          key: const Key('delete-account'),
          icon: Icons.delete_outline,
          title: l10n.deleteAccountButton,
          destructive: true,
          onTap: () => open(const DeleteAccountScreen()),
        ),
      ],
    );
  }
}

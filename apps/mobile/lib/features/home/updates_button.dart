import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../ui/ui.dart';
import '../messaging/messaging_screens.dart';

/// D-2: "Updates" in the top bar of every tab, with the unread count ("Updates, 3 new"). It replaces the
/// icon-only floating bell (checkpoint 1, decision 1) and opens the same notifications list.
class UpdatesButton extends StatelessWidget {
  const UpdatesButton({super.key});

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final unread = AppScope.of(context).unreadNotifications;
    return TextAction(
      key: const Key('open-notifications'),
      label: l10n.updatesButton,
      icon: Icons.notifications_outlined,
      badge: unread > 0 ? '$unread' : null,
      badgeLabel: unread > 0 ? l10n.updatesNew(unread) : null,
      onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const NotificationsScreen())),
    );
  }
}

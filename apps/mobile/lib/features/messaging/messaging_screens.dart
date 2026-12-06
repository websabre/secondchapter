import '../billing/plan_screen.dart';
import 'dart:async';

import 'package:material_ui/material_ui.dart';

import '../../app_state.dart';
import '../../l10n/gen/app_localizations.dart';
import '../../widgets/common.dart';
import '../../widgets/labels.dart';
import '../matches/match_screens.dart';
import '../requests/requests_screen.dart';
import '../profile/profile_screens.dart';
import '../support/support_screens.dart';
import '../verification/verification_flow.dart';

// Support, reports and the report sheet moved to features/support in slice J; re-exported so callers keep working.
export '../support/report_sheet.dart' show showReportSheet;
export '../support/support_screens.dart' show MyReportsScreen, SupportScreen, TicketScreen, NewTicketScreen, SafetyTipsScreen;

/// FR-52: every notification opens the item it is about.
class NotificationsScreen extends StatefulWidget {
  const NotificationsScreen({super.key});

  @override
  State<NotificationsScreen> createState() => _NotificationsScreenState();
}

class _NotificationsScreenState extends State<NotificationsScreen> {
  List<Map<String, dynamic>>? _items;

  @override
  void initState() {
    super.initState();
    _load();
  }

  Future<void> _load() async {
    final items = await AppScope.read(context).notifications();
    if (mounted) setState(() => _items = items);
  }

  Future<void> _open(Map<String, dynamic> n) async {
    final state = AppScope.read(context);
    final nav = Navigator.of(context);
    if (n['read'] != true) await state.markNotificationRead(n['id'] as String);
    final id = n['targetId'] as String;
    final Widget screen = switch (n['targetType']) {
      'match' => MatchScreen(matchId: id),
      'request' => RequestsScreen(onBack: () => nav.maybePop()),
      'verification' => const VerificationFlow(),
      'photo' => const PhotosScreen(),
      'report' => const MyReportsScreen(),
      'ticket' => TicketScreen(ticketId: id),
      'plan' => const PlanScreen(),
      _ => const NotificationsScreen(),
    };
    if (n['targetType'] == 'verification') state.verification = null;
    if (n['targetType'] == 'photo') await state.loadProfile();
    await nav.push(MaterialPageRoute<void>(builder: (_) => screen));
    _load();
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    return StepScaffold(
      title: l10n.notificationsTitle,
      onBack: () => Navigator.of(context).maybePop(),
      children: [
        if (_items == null) const Center(child: CircularProgressIndicator())
        else if (_items!.isEmpty) Text(l10n.notificationsEmpty)
        else
          for (final n in _items!)
            Card(
              child: ListTile(
                key: Key('notification-${n['id']}'),
                minVerticalPadding: 16,
                leading: Icon(n['read'] == true ? Icons.notifications_none : Icons.notifications_active, semanticLabel: ''),
                title: Text(label(l10n, 'n_${n['type']}'), style: TextStyle(fontWeight: n['read'] == true ? FontWeight.w400 : FontWeight.w700)),
                trailing: const Icon(Icons.chevron_right, semanticLabel: ''),
                onTap: () => _open(n),
              ),
            ),
      ],
    );
  }
}

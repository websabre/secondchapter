import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';
import '../../app_state.dart';
import '../feedback/feedback_screen.dart';
import '../matching/matching_screens.dart';
import '../messaging/messaging_screens.dart';
import 'home_screen.dart';

/// Signed-in home: four large, labelled tabs. "Me" holds profile, verification and settings.
class HomeShell extends StatefulWidget {
  const HomeShell({super.key});

  @override
  State<HomeShell> createState() => _HomeShellState();
}

class _HomeShellState extends State<HomeShell> {
  int _tab = 3;

  @override
  void initState() {
    super.initState();
    AppScope.read(context).refreshUnread().catchError((Object _) {});
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) maybeAskForFeedback(context);
    });
  }

  @override
  Widget build(BuildContext context) {
    final l10n = AppLocalizations.of(context);
    final unread = AppScope.of(context).unreadNotifications;
    return Scaffold(
      floatingActionButton: FloatingActionButton(
        key: const Key('open-notifications'),
        tooltip: l10n.notificationsTitle,
        onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => const NotificationsScreen())),
        child: Badge(isLabelVisible: unread > 0, label: Text('$unread'), child: const Icon(Icons.notifications_outlined)),
      ),
      body: IndexedStack(index: _tab, children: [
        _tab == 0 ? const TodayScreen() : const SizedBox(),
        _tab == 1 ? const RequestsScreen() : const SizedBox(),
        _tab == 2 ? const MatchesScreen() : const SizedBox(),
        const HomeScreen(),
      ]),
      bottomNavigationBar: NavigationBar(
        selectedIndex: _tab,
        onDestinationSelected: (i) => setState(() => _tab = i),
        labelBehavior: NavigationDestinationLabelBehavior.alwaysShow,
        destinations: [
          NavigationDestination(key: const Key('nav-today'), icon: const Icon(Icons.favorite_border), label: l10n.tabToday),
          NavigationDestination(key: const Key('nav-requests'), icon: const Icon(Icons.inbox_outlined), label: l10n.tabRequests),
          NavigationDestination(key: const Key('nav-matches'), icon: const Icon(Icons.people_outline), label: l10n.tabMatches),
          NavigationDestination(key: const Key('nav-me'), icon: const Icon(Icons.person_outline), label: l10n.tabMe),
        ],
      ),
    );
  }
}

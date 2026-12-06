import 'package:material_ui/material_ui.dart';

import '../../l10n/gen/app_localizations.dart';
import '../../app_state.dart';
import '../feedback/feedback_screen.dart';
import '../discovery/discovery_screens.dart';
import '../matches/match_screens.dart';
import '../requests/requests_screen.dart';
import 'home_screen.dart';

/// Signed-in home: four large, labelled tabs (checkpoint 1, decision 1): Suggestions, Requests, Chats, Me. The app
/// opens on Suggestions. "Me" holds profile, verification and settings. Updates is in each tab's top bar.
class HomeShell extends StatefulWidget {
  const HomeShell({super.key});

  @override
  State<HomeShell> createState() => _HomeShellState();
}

class _HomeShellState extends State<HomeShell> {
  int _tab = 0;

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
    return Scaffold(
      body: IndexedStack(index: _tab, children: [
        _tab == 0 ? const SuggestionsScreen() : const SizedBox(),
        _tab == 1 ? RequestsScreen(onOpenSuggestions: () => setState(() => _tab = 0)) : const SizedBox(),
        _tab == 2 ? ChatsScreen(onOpenSuggestions: () => setState(() => _tab = 0)) : const SizedBox(),
        _tab == 3 ? const HomeScreen() : const SizedBox(),
      ]),
      bottomNavigationBar: NavigationBar(
        selectedIndex: _tab,
        onDestinationSelected: (i) => setState(() => _tab = i),
        labelBehavior: NavigationDestinationLabelBehavior.alwaysShow,
        destinations: [
          NavigationDestination(key: const Key('nav-today'), icon: const Icon(Icons.explore_outlined), label: l10n.tabToday),
          NavigationDestination(key: const Key('nav-requests'), icon: const Icon(Icons.inbox_outlined), label: l10n.tabRequests),
          NavigationDestination(key: const Key('nav-matches'), icon: const Icon(Icons.chat_bubble_outline), label: l10n.tabMatches),
          NavigationDestination(key: const Key('nav-me'), icon: const Icon(Icons.person_outline), label: l10n.tabMe),
        ],
      ),
    );
  }
}

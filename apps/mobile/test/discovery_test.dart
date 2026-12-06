// Slice D (docs/ui/screens/D-discovery.md): Suggestions, the full card, filters with a live count, and Updates.
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'support/fake_api.dart';

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

Harness verified() => Harness.onboarded()..api.vStatus = 'approved';

Harness withCards(Harness h) => h
  ..api.todayCards.add(FakeApi.profileCard('u2', 'Ravi'))
  ..api.todayCards.add(FakeApi.profileCard('u3', 'Kiran'));

Future<void> start(WidgetTester tester, Harness h) async {
  await tester.pumpWidget(h.app);
  await tester.pumpAndSettle();
}

/// The live count asks 400 ms after the last change.
Future<void> waitForCount(WidgetTester tester) async {
  await tester.pump(const Duration(milliseconds: 450));
  await tester.pumpAndSettle();
}

Future<void> openFilters(WidgetTester tester, Harness h) async {
  await start(tester, h);
  await tapKey(tester, 'open-filters');
}

void main() {
  testWidgets('the app opens on Suggestions: verified cards with activity, the one line and the filter summary', (tester) async {
    final h = withCards(verified());
    await start(tester, h);

    expect(find.text("Today's suggestions"), findsOneWidget);
    expect(find.text('Hyderabad, within 50 km · Age 30 to 50'), findsOneWidget);
    expect(find.text('Ravi, 44 years'), findsOneWidget);
    expect(find.text('Active 3 days ago'), findsWidgets);
    expect(find.text('Replies to 80%'), findsWidgets);
    expect(find.text('“Loves music.”'), findsWidgets);
    expect(find.text('Marital status verified'), findsWidgets);
    expect(find.text('Photo appears when you both say yes'), findsWidgets); // step 0: no photo
  });

  testWidgets('Interested sends a like and says so; a mutual like says you both said yes', (tester) async {
    final h = withCards(verified());
    await start(tester, h);
    await tapKey(tester, 'like-u2');
    expect(h.api.liked, ['u2']);
    expect(find.text('We let them know you are interested.'), findsOneWidget);
    expect(find.byKey(const Key('card-u2')), findsNothing);

    h.api.likeMatches = true;
    await tapKey(tester, 'like-u3');
    expect(find.text('You both said yes. Their blurred photo is now visible.'), findsOneWidget);
  });

  testWidgets('Not now says what it does before and after: hidden for 3 months', (tester) async {
    final h = withCards(verified());
    await start(tester, h);
    expect(find.text('Not now hides Kiran for 3 months.'), findsOneWidget);
    await tapKey(tester, 'pass-u3');
    expect(h.api.passed, ['u3']);
    expect(find.text('Kiran is hidden for 3 months.'), findsOneWidget);
    expect(find.byKey(const Key('card-u3')), findsNothing);
  });

  testWidgets('Report from a card sends the report and takes the person off the list', (tester) async {
    final h = withCards(verified());
    await start(tester, h);
    await tapKey(tester, 'report-u2');
    await tapKey(tester, 'reason-fake_profile');
    await tapKey(tester, 'report-send');
    await tapKey(tester, 'report-done'); // slice J: the sheet confirms first
    expect(h.api.lastReport!['memberId'], 'u2');
    expect(h.api.lastReport!['reason'], 'fake_profile');
    expect(find.byKey(const Key('card-u2')), findsNothing);
    expect(find.byKey(const Key('card-u3')), findsOneWidget);
  });

  testWidgets('the full card shows each answer with its question, and its actions act on Suggestions', (tester) async {
    final h = withCards(verified());
    await start(tester, h);
    await tapKey(tester, 'view-u2');

    expect(find.text('Your marital status'), findsOneWidget);
    expect(find.text('Widowed'), findsOneWidget);
    expect(find.text('How many children do you have?'), findsOneWidget);
    expect(find.text('Photos, family name and phone appear only when you both agree to share them.'), findsOneWidget);
    expect(find.text('Not now hides Ravi for 3 months.'), findsOneWidget);

    await tapKey(tester, 'detail-pass');
    expect(h.api.passed, ['u2']);
    expect(find.text('Ravi is hidden for 3 months.'), findsOneWidget);

    await tapKey(tester, 'view-u3');
    await tapKey(tester, 'detail-like');
    expect(h.api.liked, ['u3']);
    expect(find.text('We let them know you are interested.'), findsOneWidget);
  });

  testWidgets('Report from the full card returns to a list without that person', (tester) async {
    final h = withCards(verified());
    await start(tester, h);
    await tapKey(tester, 'view-u2');
    await tapKey(tester, 'detail-report');
    await tapKey(tester, 'reason-fake_profile'); // slice J: no reason is chosen in advance
    await tapKey(tester, 'report-send');
    await tapKey(tester, 'report-done');
    expect(h.api.lastReport!['memberId'], 'u2');
    expect(find.text("Today's suggestions"), findsOneWidget);
    expect(find.byKey(const Key('card-u2')), findsNothing);
  });

  testWidgets('without the badge, Suggestions points to verification', (tester) async {
    final h = Harness.onboarded();
    await start(tester, h);
    expect(find.byKey(const Key('needs-badge')), findsOneWidget);
    expect(find.text('Get your badge first'), findsOneWidget);
    expect(find.byKey(const Key('open-filters')), findsNothing);
    await tester.ensureVisible(find.text('Start verification'));
    await tester.tap(find.text('Start verification'));
    await tester.pumpAndSettle();
    expect(find.text('Why we check'), findsOneWidget);
  });

  testWidgets('paused: says so and where to resume', (tester) async {
    final h = verified()..api.memberStatus = 'paused';
    await start(tester, h);
    expect(find.byKey(const Key('today-paused')), findsOneWidget);
    expect(find.text('Suggestions come back when you turn off Pause in Me, under Privacy.'), findsOneWidget);
  });

  testWidgets('empty: says why and offers Change filters', (tester) async {
    final h = verified();
    await start(tester, h);
    expect(find.byKey(const Key('today-empty')), findsOneWidget);
    await tester.ensureVisible(find.text('Change filters'));
    await tester.tap(find.text('Change filters'));
    await tester.pumpAndSettle();
    expect(find.text('Who you are looking for'), findsOneWidget);
  });

  testWidgets('a loading error offers Try again', (tester) async {
    final h = withCards(verified())..api.todayFailures = 1;
    await start(tester, h);
    expect(find.byKey(const Key('retry')), findsOneWidget);
    await tapKey(tester, 'retry');
    expect(find.byKey(const Key('card-u2')), findsOneWidget);
  });

  testWidgets('filters: the live count follows each change, and only a number is asked for', (tester) async {
    final h = verified();
    await openFilters(tester, h);
    expect(find.text("Results always stay in your city's state."), findsOneWidget);
    expect(find.text('20 people fit these filters'), findsOneWidget);

    await tester.ensureVisible(find.byTooltip('One less: Age to'));
    await tester.tap(find.byTooltip('One less: Age to'));
    await tester.pump();
    expect(find.text('Counting…'), findsOneWidget);
    await waitForCount(tester);
    expect(find.text('19 people fit these filters'), findsOneWidget);
    expect(h.api.previewBodies.last['ageMax'], 49);
    expect(h.api.filter['ageMax'], 50, reason: 'the preview saves nothing');
  });

  testWidgets('filters: no one fits suggests widening; an unavailable count says to save', (tester) async {
    final h = verified()..api.filterPreviewCount = (_) => 0;
    await openFilters(tester, h);
    expect(find.text('No one fits these filters right now. Try a wider distance or age range.'), findsOneWidget);

    h.api.filterPreviewStatus = 429;
    await tapKey(tester, 'radius-100');
    await waitForCount(tester);
    expect(find.text('Save to see who fits.'), findsOneWidget);
  });

  testWidgets('filters: Age from never passes Age to', (tester) async {
    final h = verified()..api.filter = {...verified().api.filter, 'ageMin': 49, 'ageMax': 50};
    await openFilters(tester, h);
    final more = find.byTooltip('One more: Age from');
    await tester.ensureVisible(more);
    await tester.tap(more);
    await tester.pumpAndSettle();
    expect(find.text('Age from 50 to 50'), findsOneWidget);
    expect(tester.widget<IconButton>(find.ancestor(of: find.byIcon(Icons.add), matching: find.byType(IconButton)).first).onPressed, isNull);
    await waitForCount(tester);
  });

  testWidgets('filters: radius, children, languages and community are saved, and Suggestions reload', (tester) async {
    final h = withCards(verified());
    await openFilters(tester, h);
    await tapKey(tester, 'radius-100');
    await tapKey(tester, 'children-no_children');
    await tapKey(tester, 'filter-lang-te');
    await tester.ensureVisible(find.byKey(const Key('filter-community')));
    await tester.enterText(find.byKey(const Key('filter-community')), ' Reddy ');
    await waitForCount(tester);
    await tapKey(tester, 'save-filters');

    expect(h.api.filter['radiusKm'], 100);
    expect(h.api.filter['children'], 'no_children');
    expect(h.api.filter['languages'], ['te']);
    expect(h.api.filter['community'], 'Reddy');
    expect(find.text('Hyderabad, within 100 km · Age 30 to 50'), findsOneWidget);
  });

  testWidgets('Updates is labelled on every tab and reads the unread count', (tester) async {
    final h = verified();
    h.api.notifications.addAll([
      for (var i = 0; i < 3; i++)
        {'id': 'n$i', 'type': 'message_received', 'actorId': 'u2', 'targetType': 'match', 'targetId': 'm1', 'createdAt': '2026-12-02T10:00:00Z', 'read': false},
    ]);
    await start(tester, h);
    final handle = tester.ensureSemantics();
    for (final tab in ['nav-today', 'nav-requests', 'nav-matches', 'nav-me']) {
      await tapKey(tester, tab);
      expect(find.bySemanticsLabel('Updates, 3 new'), findsOneWidget, reason: tab);
      expect(find.byKey(const Key('open-notifications')), findsOneWidget, reason: tab);
    }
    handle.dispose();
    await tapKey(tester, 'open-notifications');
    expect(find.text('Notifications'), findsWidgets);
  });

  testWidgets('the bottom bar reads Suggestions, Requests, Chats, Me', (tester) async {
    await start(tester, verified());
    for (final label in ['Suggestions', 'Requests', 'Chats', 'Me']) {
      expect(find.descendant(of: find.byType(NavigationBar), matching: find.text(label)), findsOneWidget, reason: label);
    }
  });
}

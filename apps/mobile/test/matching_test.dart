import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/services/secure_window.dart';

import 'support/fake_api.dart';

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

Harness verified() => Harness.onboarded()..api.vStatus = 'approved';

void main() {
  late List<bool> secure;
  setUp(() {
    secure = [];
    TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger.setMockMethodCallHandler(SecureScreen.channel, (call) async {
      secure.add((call.arguments as Map)['secure'] as bool);
      return null;
    });
  });

  // Suggestions and filters: test/discovery_test.dart (slice D).

  testWidgets('requests show status and history; a number request can be accepted', (tester) async {
    final h = verified();
    h.api.receivedRequests.add({
      'id': 'r1', 'kind': 'number_request', 'direction': 'received', 'status': 'seen', 'sentAt': '2026-12-01T10:00:00Z',
      'seenAt': '2026-12-01T11:00:00Z', 'respondedAt': null, 'expiresAt': '2026-12-15T10:00:00Z', 'matchId': 'm1', 'other': FakeApi.profileCard('u2', 'Ravi'),
    });
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'nav-requests');

    expect(find.text('Ravi'), findsOneWidget);
    expect(find.text('Asks to share family name and phone number'), findsOneWidget);
    expect(find.text('Seen'), findsOneWidget);
    expect(find.textContaining('Sent '), findsOneWidget);
    await tapKey(tester, 'accept-r1');
    expect(h.api.answered['r1'], isTrue);
    expect(find.text('Accepted'), findsOneWidget);
  });

  testWidgets('match ladder: sharing waits for them; agreeing opens; stopping closes; photos are secured', (tester) async {
    final h = verified();
    h.api.ladder[2] = {'open': false, 'iAgreed': false, 'theyAgreed': true}; // they asked for clear photos
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'nav-matches');
    expect(find.textContaining('Asks to share more'), findsOneWidget);
    await tapKey(tester, 'match-m1');

    expect(secure, [true]);
    expect(find.byKey(const Key('photo-blurred')), findsOneWidget);
    expect(find.text('They would like to share this.'), findsOneWidget);
    await tapKey(tester, 'agree-2');
    expect(find.byKey(const Key('photo-clear')), findsOneWidget);

    await tapKey(tester, 'agree-3'); // rung 3: number request; they have not agreed yet
    expect(find.text('You agreed. Waiting for them.'), findsOneWidget);
    expect(find.byKey(const Key('other-phone')), findsNothing);

    // Stopping an open step asks first, in plain words; Cancel keeps it.
    await tapKey(tester, 'withdraw-2');
    expect(find.text('Stop sharing Clear photo?'), findsOneWidget);
    expect(find.text('Ravi will no longer see it, and the steps after it close too. You can share again later.'), findsOneWidget);
    await tapKey(tester, 'confirm-cancel');
    expect(find.byKey(const Key('photo-clear')), findsOneWidget);

    await tapKey(tester, 'withdraw-2');
    await tapKey(tester, 'confirm-yes');
    expect(find.byKey(const Key('photo-clear')), findsNothing);
    expect(find.byKey(const Key('photo-blurred')), findsOneWidget);
    expect(h.api.ladder[3]!['iAgreed'], isFalse, reason: 'later steps close too');
  });

  testWidgets('a step only I agreed to closes without asking: they never saw it', (tester) async {
    final h = verified();
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'nav-matches');
    await tapKey(tester, 'match-m1');
    await tapKey(tester, 'agree-2');
    expect(find.text('You agreed. Waiting for them.'), findsOneWidget);
    await tapKey(tester, 'withdraw-2');
    expect(find.byType(AlertDialog), findsNothing);
    expect(h.api.ladder[2]!['iAgreed'], isFalse);
  });

  testWidgets('each ladder step says what it shows; a step out of reach says which comes first', (tester) async {
    final h = verified();
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'nav-matches');
    await tapKey(tester, 'match-m1');
    expect(find.text("You see each other's photos, clear."), findsOneWidget);
    expect(find.text('Opens after Clear photo.'), findsOneWidget); // step 3
    expect(find.byKey(const Key('agree-3')), findsNothing);
    expect(find.text('What Ravi shares with you'), findsOneWidget);
    expect(find.text('Your marital status'), findsOneWidget);
  });

  testWidgets('Chats rows show the newest message, yours marked, the time and the unread count', (tester) async {
    final h = verified()
      ..api.lastMessage = {'text': 'See you at the temple on Sunday.', 'sentAt': DateTime.now().toUtc().toIso8601String(), 'mine': false}
      ..api.unread = 2;
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'nav-matches');
    expect(find.text('See you at the temple on Sunday.'), findsOneWidget);
    expect(find.text('2'), findsOneWidget);
    final handle = tester.ensureSemantics();
    expect(find.bySemanticsLabel(RegExp(r'^Ravi, .*See you at the temple on Sunday\., 2 unread messages$')), findsOneWidget);
    handle.dispose();
  });

  testWidgets('Chats: my own newest message says "You:", and a new match says hello', (tester) async {
    final h = verified()..api.lastMessage = {'text': 'Thank you.', 'sentAt': '2026-11-20T10:00:00Z', 'mine': true};
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'nav-matches');
    expect(find.text('You: Thank you.'), findsOneWidget);

    h.api.lastMessage = null;
    await tapKey(tester, 'nav-today');
    await tapKey(tester, 'nav-matches');
    expect(find.text('Say hello. Chat is always free.'), findsOneWidget);
  });

  testWidgets('Chats: empty offers See suggestions; an error offers Try again', (tester) async {
    final h = verified()..api.hasMatch = false;
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'nav-matches');
    expect(find.text('No chats yet'), findsOneWidget);
    await tester.tap(find.text('See suggestions'));
    await tester.pumpAndSettle();
    expect(find.text("Today's suggestions"), findsOneWidget);

    h.api
      ..hasMatch = true
      ..matchListFailures = 1;
    await tapKey(tester, 'nav-matches');
    await tapKey(tester, 'retry');
    expect(find.byKey(const Key('match-m1')), findsOneWidget);
  });

  testWidgets('End this match asks first; then the match leaves Chats', (tester) async {
    final h = verified();
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'nav-matches');
    await tapKey(tester, 'match-m1');
    await tapKey(tester, 'close-match');
    expect(find.text('End this match with Ravi?'), findsOneWidget);
    expect(find.text("You will no longer see each other, and the chat closes. This can't be undone."), findsOneWidget);
    await tapKey(tester, 'confirm-cancel');
    expect(h.api.matchEnded, isFalse);

    await tapKey(tester, 'close-match');
    await tapKey(tester, 'confirm-yes');
    expect(h.api.matchEnded, isTrue);
    expect(find.byKey(const Key('match-m1')), findsNothing);
    expect(find.text('No chats yet'), findsOneWidget);
  });

  testWidgets('a match that has ended says so, with no actions', (tester) async {
    final h = verified();
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'nav-matches');
    h.api.matchEnded = true;
    await tapKey(tester, 'match-m1');
    expect(find.text('This match has ended'), findsOneWidget);
    expect(find.byKey(const Key('open-chat')), findsNothing);
    expect(find.byKey(const Key('block')), findsNothing);
  });

  testWidgets('block asks once more, then leaves the match', (tester) async {
    final h = verified();
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'nav-matches');
    await tapKey(tester, 'match-m1');
    await tapKey(tester, 'block');
    expect(find.text('Block Ravi?'), findsOneWidget);
    expect(find.text('Neither of you will see the other again, anywhere in the app.'), findsOneWidget);
    await tapKey(tester, 'block-yes');
    expect(h.api.blocked, ['u2']);
    expect(secure.last, isFalse);
  });
}

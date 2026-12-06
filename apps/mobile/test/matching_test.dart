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

    expect(find.text('Number request · Ravi'), findsOneWidget);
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

    await tapKey(tester, 'withdraw-2');
    expect(find.byKey(const Key('photo-clear')), findsNothing);
    expect(find.byKey(const Key('photo-blurred')), findsOneWidget);
  });

  testWidgets('block asks once more, then leaves the match', (tester) async {
    final h = verified();
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'nav-matches');
    await tapKey(tester, 'match-m1');
    await tapKey(tester, 'block');
    await tapKey(tester, 'block-yes');
    expect(h.api.blocked, ['u2']);
    expect(secure.last, isFalse);
  });
}

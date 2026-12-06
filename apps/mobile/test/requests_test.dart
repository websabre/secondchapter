// Slice F (docs/ui/screens/F-requests.md): Requests with status pills, dated history, answers that ask first, and
// the loading, error, empty and more states.
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';

import 'support/fake_api.dart';

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

Harness verified() => Harness.onboarded()..api.vStatus = 'approved';

String iso(DateTime t) => t.toUtc().toIso8601String();

Map<String, dynamic> request(String id, String name,
        {String kind = 'like', String direction = 'received', String status = 'seen', String? matchId, String? respondedAt}) =>
    {
      'id': id, 'kind': kind, 'direction': direction, 'status': status,
      'sentAt': '2026-12-01T10:00:00Z', 'seenAt': status == 'sent' ? null : '2026-12-01T11:00:00Z',
      'respondedAt': respondedAt, 'expiresAt': '2026-12-15T10:00:00Z', 'matchId': matchId,
      'other': FakeApi.profileCard('u-$id', name),
    };

Future<void> openRequests(WidgetTester tester, Harness h) async {
  await tester.pumpWidget(h.app);
  await tester.pumpAndSettle();
  await tapKey(tester, 'nav-requests');
}

void main() {
  testWidgets('received: each request says what it is, its status pill and its dated history', (tester) async {
    final h = verified();
    final today = DateTime.now().copyWith(hour: 9, minute: 30);
    h.api.receivedRequests
      ..add(request('r1', 'Ravi')..['sentAt'] = iso(today)..['seenAt'] = null..['status'] = 'sent')
      ..add(request('r2', 'Kiran', kind: 'number_request', status: 'declined', respondedAt: '2026-12-02T09:00:00Z'));
    await openRequests(tester, h);

    expect(find.text('Is interested in you'), findsOneWidget);
    expect(find.text('Asks to share family name and phone number'), findsOneWidget);
    expect(find.descendant(of: find.byKey(const Key('status-r1')), matching: find.text('Sent')), findsOneWidget);
    expect(find.descendant(of: find.byKey(const Key('status-r2')), matching: find.text('Declined')), findsOneWidget);
    expect(find.textContaining('Sent Today, '), findsOneWidget); // no hand-built 1/12/2026
    expect(find.textContaining(RegExp(r'^Seen \S+ \d+, ')), findsOneWidget); // a short date and the time
    expect(find.textContaining(RegExp(r'\d+/\d+/\d{4}')), findsNothing);
    expect(find.textContaining('Answered '), findsOneWidget);
    // Open until: only while it is open.
    expect(find.descendant(of: find.byKey(const Key('request-r1')), matching: find.textContaining('Open until')), findsOneWidget);
    expect(find.descendant(of: find.byKey(const Key('request-r2')), matching: find.textContaining('Open until')), findsNothing);
    // Only the open one can be answered.
    expect(find.byKey(const Key('accept-r1')), findsOneWidget);
    expect(find.byKey(const Key('accept-r2')), findsNothing);
    expect(find.text("Yes, I'm interested too"), findsOneWidget);
  });

  testWidgets('a card reads as one item: name, what, status and history', (tester) async {
    final handle = tester.ensureSemantics();
    final h = verified()..api.receivedRequests.add(request('r1', 'Ravi', kind: 'number_request'));
    await openRequests(tester, h);
    final node = tester.getSemantics(find.text('Asks to share family name and phone number'));
    expect(node.label, contains('Ravi'));
    expect(node.label, contains('Seen'));
    expect(node.label, contains('Open until'));
    handle.dispose();
  });

  testWidgets('sent: status and history only, nothing to answer', (tester) async {
    final h = verified()
      ..api.sentRequests.add(request('s1', 'Anitha', direction: 'sent', status: 'seen'))
      ..api.sentRequests.add(request('s2', 'Kamala', kind: 'number_request', direction: 'sent', status: 'expired'));
    await openRequests(tester, h);
    await tapKey(tester, 'tab-sent');

    expect(find.text('You showed interest'), findsOneWidget);
    expect(find.text('You asked to share family name and phone number'), findsOneWidget);
    expect(find.text('Expired'), findsOneWidget);
    expect(find.byKey(const Key('accept-s1')), findsNothing);
    expect(find.byKey(const Key('decline-s1')), findsNothing);
  });

  testWidgets('saying yes to interest says you can chat now, with Open chat', (tester) async {
    final h = verified()..api.receivedRequests.add(request('r1', 'Ravi', matchId: 'm1'));
    await openRequests(tester, h);
    await tapKey(tester, 'accept-r1');

    expect(h.api.answered['r1'], isTrue);
    expect(find.text('You both said yes. You can chat with Ravi now.'), findsOneWidget);
    expect(find.text('Accepted'), findsOneWidget);
    expect(find.byKey(const Key('open-match-r1')), findsOneWidget);
    await tapKey(tester, 'open-match-r1');
    expect(find.byKey(const Key('open-chat')), findsOneWidget); // the match screen, with Chat pinned
  });

  testWidgets('No, thank you asks first; Cancel keeps it, Say no declines', (tester) async {
    final h = verified()..api.receivedRequests.add(request('r1', 'Ravi', kind: 'number_request', matchId: 'm1'));
    await openRequests(tester, h);

    await tapKey(tester, 'decline-r1');
    expect(find.text('Say no to Ravi?'), findsOneWidget);
    expect(find.text('Ravi will see that you said no. Your family name and phone stay private, and your match stays open.'), findsOneWidget);
    await tapKey(tester, 'confirm-cancel');
    expect(h.api.answered, isEmpty);
    expect(find.byKey(const Key('accept-r1')), findsOneWidget);

    await tapKey(tester, 'decline-r1');
    await tapKey(tester, 'confirm-yes');
    expect(h.api.answered['r1'], isFalse);
    expect(find.text('You said no to Ravi.'), findsOneWidget);
    expect(find.text('Declined'), findsOneWidget);
    expect(find.byKey(const Key('accept-r1')), findsNothing);
  });

  testWidgets('already answered: the line says so and the list reloads', (tester) async {
    final h = verified()..api.receivedRequests.add(request('r1', 'Ravi'));
    await openRequests(tester, h);
    h.api.requestAlreadyAnswered = true;
    final asked = h.api.requestPagesAsked.length;
    await tapKey(tester, 'accept-r1');

    expect(find.text('This request was already answered, or has expired.'), findsOneWidget);
    expect(h.api.requestPagesAsked.length, asked + 1);
  });

  testWidgets('empty: each tab says what will appear, with See suggestions', (tester) async {
    final h = verified();
    await openRequests(tester, h);
    expect(find.text('No requests yet'), findsOneWidget);
    await tapKey(tester, 'tab-sent');
    expect(find.text("You haven't sent any yet"), findsOneWidget);
    await tester.ensureVisible(find.text('See suggestions'));
    await tester.tap(find.text('See suggestions'));
    await tester.pumpAndSettle();
    expect(find.text("Today's suggestions"), findsOneWidget);
  });

  testWidgets('an error offers Try again instead of a spinner forever', (tester) async {
    final h = verified()
      ..api.requestListFailures = 1
      ..api.receivedRequests.add(request('r1', 'Ravi'));
    await openRequests(tester, h);
    expect(find.byKey(const Key('retry')), findsOneWidget);
    await tapKey(tester, 'retry');
    expect(find.text('Ravi'), findsOneWidget);
  });

  testWidgets('Show more loads the next page', (tester) async {
    final h = verified()..api.requestPageSize = 2;
    for (var i = 1; i <= 3; i++) {
      h.api.receivedRequests.add(request('r$i', 'Person$i', status: 'accepted', respondedAt: '2026-12-02T09:00:00Z'));
    }
    await openRequests(tester, h);
    expect(find.text('Person3'), findsNothing);
    await tapKey(tester, 'requests-more');
    expect(h.api.requestPagesAsked.last, 2);
    expect(find.text('Person3'), findsOneWidget);
    expect(find.byKey(const Key('requests-more')), findsNothing);
  });

  testWidgets('from a notification, Requests opens with Back', (tester) async {
    final h = verified()
      ..api.receivedRequests.add(request('r1', 'Ravi'))
      ..api.notifications.add({
        'id': 'n1', 'type': 'like_received', 'actorId': 'u2', 'targetType': 'request', 'targetId': 'r1',
        'createdAt': '2026-12-02T10:00:00Z', 'read': false,
      });
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'open-notifications');
    await tester.tap(find.byKey(const Key('notification-n1')));
    await tester.pumpAndSettle();

    expect(find.text('Is interested in you'), findsOneWidget);
    expect(find.byType(BackButton), findsOneWidget);
    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();
    expect(find.text('Is interested in you'), findsNothing);
  });
}

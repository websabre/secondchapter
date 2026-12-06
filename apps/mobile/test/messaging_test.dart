import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/services/secure_window.dart';

import 'support/fake_api.dart';

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

Future<void> openChat(WidgetTester tester, Harness h) async {
  await tester.pumpWidget(h.app);
  await tester.pumpAndSettle();
  await tapKey(tester, 'nav-matches');
  await tapKey(tester, 'match-m1');
  await tapKey(tester, 'open-chat');
}

void main() {
  setUp(() {
    TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger.setMockMethodCallHandler(SecureScreen.channel, (_) async => null);
  });

  Harness verified() => Harness.onboarded()..api.vStatus = 'approved';

  testWidgets('chat sends for free, shows the early-chat safety tip, and marks their messages seen', (tester) async {
    final h = verified();
    h.api.messages.add({'id': 'in1', 'senderId': 'u2', 'mine': false, 'text': 'Namaste!', 'sentAt': '2026-12-02T10:00:00Z', 'seenAt': null, 'status': 'sent', 'warning': null});
    await openChat(tester, h);

    expect(find.byKey(const Key('safety-tip')), findsOneWidget);
    expect(find.text('Namaste!'), findsOneWidget);
    expect(h.api.seenCalls, 1);
    await tester.enterText(find.byKey(const Key('chat-input')), 'Hello Ravi, how are you?');
    await tapKey(tester, 'chat-send');
    expect(find.text('Hello Ravi, how are you?'), findsOneWidget);
    expect(find.text('Sent'), findsOneWidget);
  });

  testWidgets('a UPI id is refused with a plain reason', (tester) async {
    final h = verified();
    await openChat(tester, h);
    await tester.enterText(find.byKey(const Key('chat-input')), 'my upi is ravi@okaxis');
    await tapKey(tester, 'chat-send');

    expect(find.text("Not sent: please don't share UPI or bank details. Your message is still in the box, so you can change it."), findsOneWidget);
    expect(find.descendant(of: find.byKey(const Key('chat-input')), matching: find.text('my upi is ravi@okaxis')), findsOneWidget);
    expect(h.api.messages, isEmpty);
  });

  testWidgets('a flagged message shows a be-careful warning', (tester) async {
    final h = verified();
    h.api.messages.add({'id': 'in2', 'senderId': 'u2', 'mine': false, 'text': 'crypto returns', 'sentAt': '2026-12-02T10:00:00Z', 'seenAt': null, 'status': 'sent', 'warning': 'be_careful'});
    await openChat(tester, h);
    expect(find.byKey(const Key('warning-in2')), findsOneWidget);
  });

  testWidgets('new messages arrive in real time', (tester) async {
    final h = verified();
    await openChat(tester, h);
    h.api.messages.add({'id': 'rt1', 'senderId': 'u2', 'mine': false, 'text': 'Just arrived', 'sentAt': '2026-12-02T10:00:00Z', 'seenAt': null, 'status': 'sent', 'warning': null});
    h.realtime.push('message', {'matchId': 'm1'});
    await tester.pumpAndSettle();
    expect(find.text('Just arrived'), findsOneWidget);
  });

  testWidgets('every notification opens its item and is marked read', (tester) async {
    final h = verified();
    h.api.notifications.addAll([
      {'id': 'n1', 'type': 'message_received', 'actorId': 'u2', 'targetType': 'match', 'targetId': 'm1', 'createdAt': '2026-12-02T10:00:00Z', 'read': false},
      {'id': 'n2', 'type': 'report_outcome', 'actorId': null, 'targetType': 'report', 'targetId': 'rep1', 'createdAt': '2026-12-02T10:00:00Z', 'read': false},
    ]);
    h.api.reports.add({'id': 'rep1', 'targetMemberId': 'u3', 'reason': 'scam_or_money', 'status': 'resolved', 'outcome': 'suspended', 'createdAt': '2026-12-01T00:00:00Z', 'dueAt': '2026-12-02T00:00:00Z', 'resolvedAt': '2026-12-01T05:00:00Z'});
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'open-notifications');

    await tapKey(tester, 'notification-n1');
    expect(find.text('What you share with each other'), findsOneWidget); // the match
    await tester.pageBack();
    await tester.pumpAndSettle();

    await tapKey(tester, 'notification-n2');
    expect(find.text('We suspended the account.'), findsOneWidget); // the report outcome
    expect(h.api.notifications.every((n) => n['read'] == true), isTrue);
  });

  testWidgets('report from a match, with block', (tester) async {
    final h = verified();
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'nav-matches');
    await tapKey(tester, 'match-m1');
    await tapKey(tester, 'report');
    await tapKey(tester, 'reason-scam_or_money');
    await tester.enterText(find.byKey(const Key('report-note')), 'Asked for money');
    await tapKey(tester, 'report-send');

    expect(h.api.lastReport!['reason'], 'scam_or_money');
    expect(h.api.lastReport!['alsoBlock'], isTrue);
    expect(h.api.lastReport!['matchId'], 'm1');
  });

  testWidgets('support gives a ticket number and the response time', (tester) async {
    final h = verified();
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await openMe(tester);
    await tapKey(tester, 'open-support');
    await tapKey(tester, 'ticket-new'); // slice J: asking for help is its own screen
    await tapKey(tester, 'topic-verification');
    await tester.enterText(find.byKey(const Key('ticket-message')), 'I cannot upload my document.');
    await tapKey(tester, 'ticket-send');

    expect(find.text('Ticket SC-001041. We reply within 24 hours.'), findsOneWidget);
    await tapKey(tester, 'ticket-done');
    expect(find.byKey(const Key('ticket-t1')), findsOneWidget);
  });
}

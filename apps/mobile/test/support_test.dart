import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter/services.dart';
import 'package:second_chapter/services/dialer.dart';
import 'package:second_chapter/ui/ui.dart';

import 'support/fake_api.dart';

// Slice J (docs/ui/screens/J-support-safety.md): asking for help, a request as a conversation, safety tips, the
// report sheet and My reports.

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

Future<void> openSupport(WidgetTester tester, Harness h) async {
  await tester.pumpWidget(h.app);
  await tester.pumpAndSettle();
  await openMe(tester);
  await tapKey(tester, 'open-support');
}

Map<String, dynamic> ticket(String id, {String status = 'open', bool escalated = false, List<Map<String, dynamic>>? messages}) => {
      'id': id, 'number': 'SC-00200$id', 'category': 'payments', 'status': status, 'createdAt': '2026-12-02T04:30:00Z',
      'responseDueAt': '2026-12-03T04:30:00Z', 'responseHours': 24, 'escalated': escalated, 'escalatedTo': null,
      'messages': messages ?? [{'fromStaff': false, 'body': 'I was charged twice.', 'at': '2026-12-02T04:30:00Z'}],
    };

Map<String, dynamic> report(String id, {String? outcome, String? name = 'Ravi'}) => {
      'id': id, 'targetMemberId': 'u3', 'reason': 'scam_or_money', 'reportedFirstName': name, 'status': outcome == null ? 'open' : 'resolved', 'outcome': outcome,
      'createdAt': '2026-12-01T04:30:00Z', 'dueAt': '2026-12-02T04:30:00Z', 'resolvedAt': outcome == null ? null : '2026-12-01T09:30:00Z',
    };

void main() {
  Harness verified() => Harness.onboarded()..api.vStatus = 'approved';

  testWidgets('Send asks for a topic and a few words before anything is sent', (tester) async {
    final h = verified();
    await openSupport(tester, h);
    expect(find.byKey(const Key('tickets-empty')), findsOneWidget);
    await tapKey(tester, 'ticket-new');
    await tapKey(tester, 'ticket-send');
    expect(find.text('Choose a topic.'), findsOneWidget);
    expect(find.text('Write a few words so we can help.'), findsOneWidget);
    expect(h.api.tickets, isEmpty);

    await tapKey(tester, 'topic-payments');
    await tester.enterText(find.byKey(const Key('ticket-message')), 'I was charged twice.');
    await tapKey(tester, 'ticket-send');
    expect(find.text('We have your message'), findsOneWidget);
    expect(find.text('SC-001041'), findsOneWidget);
    expect(h.api.tickets.single['category'], 'payments');
  });

  testWidgets('a failed send keeps the topic and the words', (tester) async {
    final h = verified()..api.ticketOpenStatus = 500;
    await openSupport(tester, h);
    await tapKey(tester, 'ticket-new');
    await tapKey(tester, 'topic-safety');
    await tester.enterText(find.byKey(const Key('ticket-message')), 'Someone asked for money.');
    await tapKey(tester, 'ticket-send');
    expect(find.text('We have your message'), findsNothing);
    expect(find.text('Someone asked for money.'), findsOneWidget);
    expect(find.byType(AppBanner), findsOneWidget);
  });

  testWidgets('each request shows its number, status and reply time, or that it is late', (tester) async {
    final h = verified()..api.tickets.addAll([ticket('1'), ticket('2', escalated: true)]);
    await openSupport(tester, h);
    expect(find.text('Ticket SC-002001'), findsOneWidget);
    expect(find.descendant(of: find.byKey(const Key('ticket-1')), matching: find.text('Waiting for us')), findsOneWidget);
    expect(find.descendant(of: find.byKey(const Key('ticket-1')), matching: find.textContaining('We reply by')), findsOneWidget);
    expect(find.descendant(of: find.byKey(const Key('ticket-2')), matching: find.textContaining('passed to the person in charge')), findsOneWidget);
  });

  testWidgets('a request reads as a conversation; a reply is added', (tester) async {
    final h = verified()
      ..api.tickets.add(ticket('1', status: 'answered', messages: [
        {'fromStaff': false, 'body': 'I was charged twice.', 'at': '2026-12-02T04:30:00Z'},
        {'fromStaff': true, 'body': 'We have refunded the second payment.', 'at': '2026-12-02T06:30:00Z'},
      ]));
    await openSupport(tester, h);
    await tapKey(tester, 'ticket-1');
    expect(find.text('Second Chapter team'), findsOneWidget);
    expect(find.text('We have refunded the second payment.'), findsOneWidget);
    await tester.enterText(find.byKey(const Key('ticket-reply')), 'Thank you.');
    await tapKey(tester, 'ticket-reply-send');
    expect(find.text('Thank you.'), findsOneWidget);
  });

  testWidgets('a closed request has no reply box and offers Ask for help', (tester) async {
    final h = verified()..api.tickets.add(ticket('1', status: 'closed'));
    await openSupport(tester, h);
    await tapKey(tester, 'ticket-1');
    expect(find.byKey(const Key('ticket-reply')), findsNothing);
    expect(find.byKey(const Key('ticket-closed')), findsOneWidget);
    await tapKey(tester, 'ticket-ask-again');
    expect(find.text('Choose a topic and tell us what happened. A person replies.'), findsOneWidget);
  });

  testWidgets('safety tips include both helplines', (tester) async {
    final h = verified();
    await openSupport(tester, h);
    await tapKey(tester, 'open-safety-tips');
    expect(find.text('Never send money, gift cards or bank details, whatever the reason.'), findsOneWidget);
    await tester.ensureVisible(find.byKey(const Key('helpline-1930')));
    expect(find.text('Call 112 for police, ambulance or fire.'), findsOneWidget);
    expect(find.textContaining('Lost money online? Call 1930'), findsOneWidget);
  });

  group('helplines (owner decision J-Q2)', () {
    late Future<bool> Function(String) original;
    final dialled = <String>[];
    setUp(() {
      original = PhoneDialer.open;
      dialled.clear();
    });
    tearDown(() => PhoneDialer.open = original);

    Future<void> openTips(WidgetTester tester) async {
      await openSupport(tester, verified());
      await tapKey(tester, 'open-safety-tips');
    }

    testWidgets('each number stays visible with its purpose, and its button opens the dialler with it', (tester) async {
      PhoneDialer.open = (n) async {
        dialled.add(n);
        return true;
      };
      await openTips(tester);
      expect(find.text('Call 112 for police, ambulance or fire.'), findsOneWidget);
      expect(find.text('The buttons open your phone app with the number filled in. You press call.'), findsOneWidget);
      await tapKey(tester, 'call-112');
      await tapKey(tester, 'call-1930');
      expect(dialled, ['112', '1930']);
      expect(find.byKey(const Key('dialer-fallback')), findsNothing);
    });

    testWidgets('with no phone app, the number is copied and the member is told', (tester) async {
      PhoneDialer.open = (n) async => false;
      String? clipboard;
      tester.binding.defaultBinaryMessenger.setMockMethodCallHandler(SystemChannels.platform, (call) async {
        if (call.method == 'Clipboard.setData') clipboard = (call.arguments as Map)['text'] as String?;
        return null;
      });
      addTearDown(() => tester.binding.defaultBinaryMessenger.setMockMethodCallHandler(SystemChannels.platform, null));
      await openTips(tester);
      await tapKey(tester, 'call-1930');
      expect(clipboard, '1930');
      expect(find.text("This phone can't open a phone app. We copied 1930, so you can paste it where you make calls."), findsOneWidget);
    });
  });

  testWidgets('a report needs a reason, then confirms where the outcome will appear', (tester) async {
    final h = verified();
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'nav-matches');
    await tapKey(tester, 'match-m1');
    await tapKey(tester, 'report');
    await tapKey(tester, 'report-send');
    expect(find.text('Choose what happened.'), findsOneWidget);
    expect(h.api.lastReport, isNull);

    await tapKey(tester, 'reason-harassment');
    await tapKey(tester, 'report-send');
    expect(find.text('Report sent'), findsOneWidget);
    expect(find.textContaining("You'll find it under My reports."), findsOneWidget);
    expect(h.api.lastReport!['reason'], 'harassment');
    await tapKey(tester, 'report-done');
    expect(find.text('Report sent'), findsNothing);
  });

  testWidgets('a failed report keeps the sheet open with the choice', (tester) async {
    final h = verified()..api.reportStatus = 500;
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'nav-matches');
    await tapKey(tester, 'match-m1');
    await tapKey(tester, 'report');
    await tapKey(tester, 'reason-married');
    await tapKey(tester, 'report-send');
    expect(find.text('Report sent'), findsNothing);
    expect(find.byKey(const Key('report-send')), findsOneWidget);
    expect(find.byType(AppBanner), findsOneWidget);
  });

  testWidgets('My reports shows the due time or the outcome; Ask support opens with Safety chosen', (tester) async {
    final h = verified()..api.reports.addAll([report('r1'), report('r2', outcome: 'warned')]);
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await openMe(tester);
    await tapKey(tester, 'open-my-reports');
    expect(find.descendant(of: find.byKey(const Key('report-r1')), matching: find.text('Checking')), findsOneWidget);
    expect(find.descendant(of: find.byKey(const Key('report-r1')), matching: find.textContaining("We'll answer by")), findsOneWidget);
    expect(find.byKey(const Key('report-ask-r1')), findsNothing);
    expect(find.descendant(of: find.byKey(const Key('report-r2')), matching: find.text('We warned the member.')), findsOneWidget);

    await tapKey(tester, 'report-ask-r2');
    expect(tester.getSemantics(find.byKey(const Key('topic-safety'))), isSemantics(isChecked: true));
  });

  testWidgets('My reports names who was reported, or says they have left', (tester) async {
    final h = verified()..api.reports.addAll([report('r1'), report('r2', outcome: 'suspended', name: null)]);
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await openMe(tester);
    await tapKey(tester, 'open-my-reports');
    expect(find.descendant(of: find.byKey(const Key('report-r1')), matching: find.text('Ravi')), findsOneWidget);
    expect(find.descendant(of: find.byKey(const Key('report-r1')), matching: find.textContaining('Asked for money or a scam · Reported on')), findsOneWidget);
    expect(find.descendant(of: find.byKey(const Key('report-r2')), matching: find.text('A member who has left')), findsOneWidget);
  });

  testWidgets('lists that fail to load offer Try again', (tester) async {
    final h = verified()
      ..api.ticketsListStatus = 500
      ..api.reportsListStatus = 500;
    await openSupport(tester, h);
    expect(find.byKey(const Key('retry')), findsOneWidget);
    h.api.ticketsListStatus = 200;
    await tapKey(tester, 'retry');
    expect(find.byKey(const Key('tickets-empty')), findsOneWidget);

    await tapKey(tester, 'open-my-reports-from-support');
    expect(find.byKey(const Key('retry')), findsOneWidget);
    h.api.reportsListStatus = 200;
    await tapKey(tester, 'retry');
    expect(find.byKey(const Key('reports-empty')), findsOneWidget);
  });
}

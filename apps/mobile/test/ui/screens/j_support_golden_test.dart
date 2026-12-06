// Slice J goldens (docs/ui/screens/J-support-safety.md): Help and support, asking for help (with its checks and the
// confirmation), a request as a conversation, safety tips, the report sheet and My reports, in English and Telugu,
// at 100% and 200% text, on a 412 x 915 dp phone.
// Update: TZ=Asia/Kolkata flutter test --update-goldens test/ui/screens
@Tags(['golden'])
library;

import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/app.dart';
import 'package:second_chapter/services/dialer.dart';
import 'package:second_chapter/services/secure_window.dart';

import '../../support/fake_api.dart';

typedef Reach = Future<void> Function(WidgetTester tester, Harness h);

Future<void> tap(WidgetTester t, String key) async {
  await t.ensureVisible(find.byKey(Key(key)));
  await t.tap(find.byKey(Key(key)));
  await t.pumpAndSettle();
}

Future<void> me(WidgetTester t, Harness h) async {
  await t.pumpWidget(h.app);
  await t.pumpAndSettle();
  await openMe(t);
}

Reach then(Reach first, List<String> keys) => (t, h) async {
      await first(t, h);
      for (final k in keys) {
        await tap(t, k);
      }
    };

/// Scrolls the item to the top of the view, so no control is left cut in half at the edge.
Reach scrolledTo(Reach first, String key) => (t, h) async {
      await first(t, h);
      await Scrollable.ensureVisible(t.element(find.byKey(Key(key))));
      await t.pumpAndSettle();
    };

Harness approved(Harness h) => h..api.vStatus = 'approved';

Map<String, dynamic> ticket(String id, String category, String status, {bool escalated = false}) => {
      'id': id, 'number': 'SC-00104$id', 'category': category, 'status': status, 'createdAt': '2026-12-0${id}T04:30:00Z',
      'responseDueAt': '2026-12-0${int.parse(id) + 1}T04:30:00Z', 'responseHours': 24, 'escalated': escalated, 'escalatedTo': null,
      'messages': [
        {'fromStaff': false, 'body': 'I paid for Plus but I still see 10 suggestions.', 'at': '2026-12-0${id}T04:30:00Z'},
        if (status != 'open') {'fromStaff': true, 'body': 'Thank you. Plus is on now. Please open the app again.', 'at': '2026-12-0${id}T06:00:00Z'},
      ],
    };

Harness withTickets(Harness h) => approved(h)
  ..api.tickets.addAll([ticket('1', 'payments', 'answered'), ticket('2', 'verification', 'open', escalated: true), ticket('3', 'account', 'open')]);

Harness withReports(Harness h) => approved(h)
  ..api.reports.addAll([
    {'id': 'r1', 'targetMemberId': 'u3', 'reportedFirstName': 'Ravi', 'reason': 'scam_or_money', 'status': 'open', 'outcome': null, 'createdAt': '2026-12-02T04:30:00Z', 'dueAt': '2026-12-03T04:30:00Z', 'resolvedAt': null},
    {'id': 'r2', 'targetMemberId': 'u4', 'reportedFirstName': null, 'reason': 'fake_profile', 'status': 'resolved', 'outcome': 'suspended', 'createdAt': '2026-11-28T04:30:00Z', 'dueAt': '2026-11-29T04:30:00Z', 'resolvedAt': '2026-11-28T10:00:00Z'},
  ]);

Reach support = then(me, ['open-support']);

Future<void> matchReport(WidgetTester t, Harness h) async {
  await t.pumpWidget(h.app);
  await t.pumpAndSettle();
  for (final k in ['nav-matches', 'match-m1', 'report']) {
    await tap(t, k);
  }
}

Future<void> typed(WidgetTester t, Harness h) async {
  await then(support, ['ticket-new', 'topic-payments'])(t, h);
  await t.enterText(find.byKey(const Key('ticket-message')), 'I paid for Plus but I still see 10 suggestions.');
  await tap(t, 'ticket-send');
}

final screens = <String, (Harness Function(Harness), Reach)>{
  'j1-support-empty': (approved, support),
  'j1-support': (withTickets, support),
  'j1-support-more': (withTickets, scrolledTo(support, 'ticket-1')),
  'j1-support-error': ((h) => approved(h)..api.ticketsListStatus = 500, support),
  'j2-ask': (approved, then(support, ['ticket-new'])),
  'j2-ask-checks': (approved, then(support, ['ticket-new', 'ticket-send'])),
  'j3-sent': (approved, typed),
  'j4-ticket': (withTickets, then(support, ['ticket-1'])),
  'j4-ticket-late': (withTickets, then(support, ['ticket-2'])),
  'j4-ticket-closed': ((h) => approved(h)..api.tickets.add(ticket('1', 'payments', 'closed')), then(support, ['ticket-1'])),
  'j5-safety': (approved, then(support, ['open-safety-tips'])),
  'j5-safety-danger': (approved, scrolledTo(then(support, ['open-safety-tips']), 'helpline-112')),
  'j5-safety-copied': ((h) {
    PhoneDialer.open = (_) async => false; // a phone with no dialler: the number is copied instead
    TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger.setMockMethodCallHandler(SystemChannels.platform, (_) async => null);
    return approved(h);
  }, scrolledTo(then(support, ['open-safety-tips', 'call-112']), 'dialer-fallback')),
  'j6-report': (approved, matchReport),
  'j6-report-check': (approved, then(matchReport, ['report-send'])),
  'j6-report-sent': (approved, then(matchReport, ['reason-harassment', 'report-send'])),
  'j7-reports': (withReports, then(me, ['open-my-reports'])),
  'j7-reports-empty': (approved, then(me, ['open-my-reports'])),
};

void main() {
  setUp(() {
    TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger.setMockMethodCallHandler(SecureScreen.channel, (_) async => null);
  });

  for (final MapEntry(key: name, value: (setup, reach)) in screens.entries) {
    for (final lang in ['en', 'te']) {
      for (final scale in [1.0, 2.0]) {
        final pct = (scale * 100).round();
        testWidgets('$name ($lang, $pct% text)', (tester) async {
          tester.view.physicalSize = const Size(412, 915);
          tester.view.devicePixelRatio = 1;
          tester.platformDispatcher.textScaleFactorTestValue = scale;
          addTearDown(tester.view.reset);
          addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
          final h = setup(Harness.onboarded()..settings.lang = lang);
          await reach(tester, h);
          expect(tester.takeException(), isNull);
          await expectLater(find.byType(SecondChapterApp), matchesGoldenFile('goldens/$name.$lang.$pct.png'));
        });
      }
    }
  }
}

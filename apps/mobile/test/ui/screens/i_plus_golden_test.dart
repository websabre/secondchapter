// Slice I goldens (docs/ui/screens/I-plus.md): Plus before paying (count, what Plus adds, plans, the reply promise, the
// clauses), a chosen plan, payment results, a running and a stopped plan, the pilot with and without a date, not on
// sale, not verified, and a failed load, in English and Telugu, at 100% and 200% text, on a 412 x 915 dp phone.
// Update: TZ=Asia/Kolkata flutter test --update-goldens test/ui/screens
@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/app.dart';
import 'package:second_chapter/services/secure_window.dart';

import 'package:second_chapter/services/payments.dart';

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

Map<String, dynamic> running() => {
      'id': 's1', 'planCode': 'plus_month', 'status': 'active', 'autoRenew': true, 'startedAt': '2026-12-03T00:00:00Z',
      'endsAt': '2027-01-02T00:00:00Z', 'nextRenewalAt': '2027-01-02T00:00:00Z', 'nextRenewalPaise': 39900,
    };

Reach plus = then(me, ['open-plans']);

final screens = <String, (Harness Function(Harness), Reach)>{
  'i1-plus': (approved, plus),
  'i1-plus-plans': (approved, scrolledTo(plus, 'plan-plus_month')),
  'i1-plus-chosen': (approved, then(plus, ['plan-plus_month'])),
  'i1-plus-promise': (approved, scrolledTo(then(plus, ['plan-plus_week']), 'plan-promise')),
  'i1-plus-terms': (approved, scrolledTo(plus, 'plan-terms')),
  'i1-plus-none': ((h) => approved(h)..api.liveMatching = 0, plus),
  'i1-plus-unverified': ((h) => h, plus),
  'i1-plus-error': ((h) => approved(h)..api.plansStatus = 500, plus),
  'i1-pay-cancelled': ((h) => approved(h)..payments.next = const PaymentResult.cancelled(), then(plus, ['plan-plus_week', 'plan-buy-plus_week'])),
  'i2-paid': (approved, then(plus, ['plan-plus_month', 'plan-buy-plus_month'])),
  'i2-running': ((h) => approved(h)..api.currentPlan = running(), plus),
  'i2-running-more': ((h) => approved(h)..api.currentPlan = running(), scrolledTo(plus, 'plan-promise')),
  'i2-stopped': ((h) => approved(h)..api.currentPlan = running(), then(plus, ['plan-cancel'])),
  'i3-pilot': ((h) => approved(h)..api.freePlusForAll = true..api.pilotEndsAt = '2027-03-31T12:00:00Z', plus),
  'i3-pilot-no-date': ((h) => approved(h)..api.freePlusForAll = true, plus),
  'i4-unavailable': ((h) => approved(h)..api.plansAvailable = false, plus),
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

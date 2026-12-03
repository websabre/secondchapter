import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/services/payments.dart';

import 'support/fake_api.dart';

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

Future<void> openPlans(WidgetTester tester, Harness h) async {
  await tester.pumpWidget(h.app);
  await tester.pumpAndSettle();
  await tapKey(tester, 'open-plans');
}

Future<void> seen(WidgetTester tester, Finder f) async {
  await tester.scrollUntilVisible(f, 200, scrollable: find.byType(Scrollable).first);
  expect(f, findsOneWidget);
}

void main() {
  Harness verified() => Harness.onboarded()..api.vStatus = 'approved';

  testWidgets('the plan screen shows price, unlocks, the live count and what stays free before paying', (tester) async {
    final h = verified();
    await openPlans(tester, h);

    await seen(tester, find.text('12 verified, active profiles match your filters right now.'));
    await seen(tester, find.textContaining('₹499 a month. Renews until you stop it'));
    await seen(tester, find.descendant(of: find.byKey(const Key('plan-plus_month')), matching: find.text('25 suggestions a day')));
    await seen(tester, find.text('Pay ₹499'));
    await seen(tester, find.text('₹149 for 7 days. Does not renew.'));
    await seen(tester, find.text('Chat with your matches'));
    await seen(tester, find.text('10 suggestions a day'));
    expect(h.payments.opened, isEmpty);
  });

  testWidgets('paying sends the gateway result to the server, and stopping renewal is one tap', (tester) async {
    final h = verified();
    await openPlans(tester, h);
    await tapKey(tester, 'plan-buy-plus_month');

    expect(h.api.idempotencyKeys.single, hasLength(32));
    expect(h.payments.opened.single['subscriptionId'], 'sub_1');
    expect(h.api.lastConfirm, {'paymentId': 'p-1', 'gatewayPaymentId': 'pay_1', 'signature': 'sig_1'});
    expect(find.text('Payment received. Plus is on.'), findsOneWidget);
    expect(find.byKey(const Key('plan-current')), findsOneWidget);

    await tapKey(tester, 'plan-cancel');
    expect(find.textContaining('Renewal stopped. You keep Plus until'), findsOneWidget);
    expect(find.byKey(const Key('plan-cancel')), findsNothing);
  });

  testWidgets('a cancelled or failed payment says no money was taken and nothing is confirmed', (tester) async {
    final h = verified();
    h.payments.next = const PaymentResult.cancelled();
    await openPlans(tester, h);
    await tapKey(tester, 'plan-buy-plus_week');
    expect(find.text('Payment not completed. You were not charged.'), findsOneWidget);

    h.payments.next = const PaymentResult.failed();
    await tapKey(tester, 'plan-buy-plus_week');
    expect(find.textContaining("didn't go through and you were not charged"), findsOneWidget);
    expect(h.api.lastConfirm, isNull);
    expect(h.api.idempotencyKeys.toSet(), hasLength(2));
  });

  testWidgets('when plans are off nothing is offered, but the free list still shows', (tester) async {
    final h = verified()..api.plansAvailable = false;
    await openPlans(tester, h);
    expect(find.byKey(const Key('plan-unavailable')), findsOneWidget);
    expect(find.byKey(const Key('plan-buy-plus_month')), findsNothing);
    await seen(tester, find.text('Chat with your matches'));
  });

  testWidgets('the plan screen works at 200% text in Telugu', (tester) async {
    final h = verified()..settings.lang = 'te'..api.language = 'te';
    tester.platformDispatcher.textScaleFactorTestValue = 2.0;
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
    await openPlans(tester, h);
    expect(find.text('₹499 చెల్లించండి'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });
}

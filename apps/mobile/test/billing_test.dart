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
  await openMe(tester);
  await tapKey(tester, 'open-plans');
}

/// Choose the plan, then tap its Pay button (slice I: choose, then pay).
Future<void> pay(WidgetTester tester, String code) async {
  await tapKey(tester, 'plan-$code');
  await tapKey(tester, 'plan-buy-$code');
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
    await seen(tester, find.text('a month, GST included. Renews every month until you stop it.'));
    expect(find.text('₹399'), findsOneWidget);
    await seen(tester, find.text('25 suggestions a day'));
    await tapKey(tester, 'plan-plus_month');
    expect(find.text('Pay ₹399 · renews monthly'), findsOneWidget);
    await seen(tester, find.text('for 7 days, GST included. Does not renew.'));
    await tapKey(tester, 'plan-plus_week');
    expect(find.text('Pay ₹99'), findsOneWidget);
    await seen(tester, find.text('Chat with your matches'));
    await seen(tester, find.text('10 suggestions a day'));
    expect(h.payments.opened, isEmpty);
  });

  testWidgets('paying sends the gateway result to the server, and stopping renewal is one tap', (tester) async {
    final h = verified();
    await openPlans(tester, h);
    await pay(tester, 'plus_month');

    expect(h.api.idempotencyKeys.single, hasLength(32));
    expect(h.payments.opened.single['subscriptionId'], 'sub_1');
    expect(h.api.lastConfirm, {'paymentId': 'p-1', 'gatewayPaymentId': 'pay_1', 'signature': 'sig_1'});
    expect(find.text('Payment received. Plus is on.'), findsOneWidget);
    expect(find.byKey(const Key('plan-current')), findsOneWidget);
    expect(h.api.checkoutTermsVersions.single, 1);
    expect(find.text('Renews on Jan 2, 2027 for ₹399'), findsOneWidget);

    await tapKey(tester, 'plan-cancel');
    expect(find.textContaining('Renewal stopped. You keep Plus until'), findsOneWidget);
    expect(find.byKey(const Key('plan-cancel')), findsNothing);
  });

  testWidgets('a cancelled or failed payment says no money was taken and nothing is confirmed', (tester) async {
    final h = verified();
    h.payments.next = const PaymentResult.cancelled();
    await openPlans(tester, h);
    await pay(tester, 'plus_week');
    expect(find.text('Payment not completed. You were not charged.'), findsOneWidget);

    h.payments.next = const PaymentResult.failed();
    await pay(tester, 'plus_week');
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
    await tapKey(tester, 'plan-plus_week');
    expect(find.text('₹99 చెల్లించండి'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('every clause is shown before paying, with the real price filled in', (tester) async {
    final h = verified();
    await openPlans(tester, h);
    await seen(tester, find.text('Before you pay'));
    for (final clause in [
      'Plus monthly renews automatically every 30 days at ₹399, GST included, until you stop it.',
      'We remind you in the app 3 days before each renewal.',
      'Stop renewal any time with one tap on this screen. You keep Plus until the end of the period you paid for.',
      "Charged for a renewal you didn't want? Ask support within 48 hours and we refund that renewal in full.",
      "Otherwise we don't refund part of a period. Plus week never renews.",
      'Reply guarantee: if you contact at least 3 verified, active members in your first 14 days and none of them replies, you get one more period free, or a full refund if you prefer. Ask support.',
      "Charged twice or by mistake, or paid and Plus didn't start? We refund in full.",
      'If you delete your account, renewal stops at once. Unused days are not refunded.',
    ]) {
      await seen(tester, find.text(clause));
    }
  });

  testWidgets('if the terms changed while the screen was open, nothing is paid and the new terms load', (tester) async {
    final h = verified();
    await openPlans(tester, h);
    h.api.termsVersion = 2;
    await pay(tester, 'plus_week');
    expect(h.payments.opened, isEmpty);
    expect(find.text('The plan terms have changed. Please read them again before paying.'), findsOneWidget);
    await pay(tester, 'plus_week'); // the reloaded screen carries version 2
    expect(h.api.checkoutTermsVersions, [1, 2]);
    expect(h.payments.opened, hasLength(1));
  });

  testWidgets('during the pilot Plus is free for everyone and nothing can be bought', (tester) async {
    final h = verified()..api.freePlusForAll = true;
    await openPlans(tester, h);
    expect(find.text('Plus is free for everyone during the pilot'), findsOneWidget);
    await seen(tester, find.textContaining('After the pilot, Plus will cost ₹399 a month or ₹99 a week, GST included.'));
    expect(find.byKey(const Key('plan-buy-plus_month')), findsNothing);
    expect(find.byKey(const Key('plan-buy-plus_week')), findsNothing);
    expect(find.byKey(const Key('plan-terms')), findsNothing);
  });

  testWidgets('the renewal reminder opens the plan screen', (tester) async {
    final h = verified();
    h.api.notifications.add({'id': 'n-renew', 'type': 'plan_renewing', 'targetType': 'plan', 'targetId': 's1', 'read': false, 'createdAt': '2026-12-30T00:00:00Z', 'actor': null});
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'open-notifications');
    await tester.tap(find.text('Your Plus renews soon. See the date and amount, or stop renewal'));
    await tester.pumpAndSettle();
    expect(find.text('Plus'), findsWidgets); // slice I: the screen is called Plus
    expect(find.byKey(const Key('plan-live-count')), findsOneWidget);
  });

  testWidgets('the pilot-ending notice opens the plan screen with the countdown', (tester) async {
    final h = verified()
      ..api.freePlusForAll = true
      ..api.pilotEndsAt = DateTime.now().add(const Duration(days: 3)).toUtc().toIso8601String();
    h.api.notifications.add({'id': 'n-pilot', 'type': 'pilot_ending', 'targetType': 'plan', 'targetId': 'm-1', 'read': false, 'createdAt': '2026-12-30T00:00:00Z', 'actor': null});
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tapKey(tester, 'open-notifications');
    await tester.tap(find.text('Free Plus is ending soon. See the date and the prices after it. Nothing is charged unless you choose a plan'));
    await tester.pumpAndSettle();
    expect(find.textContaining('Free Plus ends in'), findsOneWidget);
  });
}

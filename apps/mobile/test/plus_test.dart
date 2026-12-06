import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/features/messaging/messaging_screens.dart';

import 'support/fake_api.dart';

// Slice I (docs/ui/screens/I-plus.md): choose, then pay; the reply promise; one-tap stop; pilot; states.

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

Future<void> openPlus(WidgetTester tester, Harness h) async {
  await tester.pumpWidget(h.app);
  await tester.pumpAndSettle();
  await openMe(tester);
  await tapKey(tester, 'open-plans');
}

Map<String, dynamic> runningPlan() => {
      'id': 's1', 'planCode': 'plus_month', 'status': 'active', 'autoRenew': true, 'startedAt': '2026-12-03T00:00:00Z',
      'endsAt': '2027-01-02T00:00:00Z', 'nextRenewalAt': '2027-01-02T00:00:00Z', 'nextRenewalPaise': 39900,
    };

void main() {
  Harness verified() => Harness.onboarded()..api.vStatus = 'approved';

  testWidgets('nothing is chosen at first; choosing a plan shows its own Pay button', (tester) async {
    final h = verified();
    await openPlus(tester, h);
    expect(find.byKey(const Key('plan-buy-plus_month')), findsNothing);
    expect(find.byKey(const Key('plan-buy-plus_week')), findsNothing);

    await tapKey(tester, 'plan-plus_week');
    expect(find.byKey(const Key('plan-buy-plus_week')), findsOneWidget);
    expect(find.byKey(const Key('plan-buy-plus_month')), findsNothing);
    expect(tester.getSemantics(find.byKey(const Key('plan-plus_week'))), isSemantics(isChecked: true));

    await tapKey(tester, 'plan-plus_month');
    expect(find.text('Pay ₹399 · renews monthly'), findsOneWidget);
    expect(h.payments.opened, isEmpty); // choosing never pays
  });

  testWidgets('the reply promise is in simple words, with the server numbers', (tester) async {
    final h = verified();
    await openPlus(tester, h);
    await tester.ensureVisible(find.byKey(const Key('plan-promise')));
    expect(find.text('Our reply promise'), findsOneWidget);
    expect(find.text('Contact at least 3 verified, active members in your first 14 days.'), findsOneWidget);
    expect(find.text('If none of them replies, you get one more period free, or your money back.'), findsOneWidget);
  });

  testWidgets('a running plan says when it renews; Stop renewal is one tap with no dialog', (tester) async {
    final h = verified()..api.currentPlan = runningPlan();
    await openPlus(tester, h);
    expect(find.text('Renews on Jan 2, 2027 for ₹399'), findsOneWidget);
    expect(find.text('One tap. You keep Plus until Jan 2, 2027, and nothing more is charged.'), findsOneWidget);
    expect(find.byKey(const Key('plan-plus_month')), findsNothing); // nothing to buy

    await tapKey(tester, 'plan-cancel');
    expect(find.byType(AlertDialog), findsNothing);
    expect(tester.getTopLeft(find.byKey(const Key('plan-message'))).dy, lessThan(400)); // scrolled back into view
    expect(find.text('Renewal stopped. You keep Plus until Jan 2, 2027.'), findsOneWidget);
    expect(find.text('Active until Jan 2, 2027'), findsOneWidget);
    expect(find.byKey(const Key('plan-cancel')), findsNothing);
  });

  testWidgets('after paying, the page scrolls back so the result is seen', (tester) async {
    tester.view.physicalSize = const Size(412, 915);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    final h = verified();
    await openPlus(tester, h);
    await tapKey(tester, 'plan-plus_week'); // the cards are below the fold, so this scrolls down
    await tapKey(tester, 'plan-buy-plus_week');
    final top = tester.getTopLeft(find.byKey(const Key('plan-message'))).dy;
    expect(top, inInclusiveRange(0, 915 / 2));
    expect(find.text('Payment received. Plus is on.'), findsOneWidget);
  });

  testWidgets('Help with a payment opens Support', (tester) async {
    final h = verified()..api.currentPlan = runningPlan();
    await openPlus(tester, h);
    await tapKey(tester, 'plan-help');
    expect(find.byType(SupportScreen), findsOneWidget);
  });

  testWidgets('the pilot banner names the end date when there is one', (tester) async {
    final h = verified()
      ..api.freePlusForAll = true
      ..api.pilotEndsAt = '2027-03-31T12:00:00Z';
    await openPlus(tester, h);
    expect(find.text('Plus is free for everyone until Mar 31, 2027'), findsOneWidget);
    expect(find.text('What you have now'), findsOneWidget);
    expect(find.byKey(const Key('plan-terms')), findsNothing);
    // Owner decision I-Q1: free Plus shows the suggestions, and says the reply guarantee comes with paid plans.
    await tester.ensureVisible(find.byKey(const Key('plan-guarantee-paid')));
    expect(find.text('25 suggestions a day'), findsOneWidget);
    expect(find.text('The reply guarantee comes with paid plans.'), findsOneWidget);
    expect(find.textContaining('Reply guarantee:'), findsNothing);
    expect(find.byKey(const Key('plan-promise')), findsNothing);
  });

  group('the last 7 days of the pilot count down (owner decision I-Q2)', () {
    String inDays(int d) {
      final t = DateTime.now().add(Duration(days: d));
      return DateTime(t.year, t.month, t.day, 18).toUtc().toIso8601String(); // evening, India time
    }

    for (final (days, words) in [(3, 'Free Plus ends in 3 days, on '), (1, 'Free Plus ends tomorrow, '), (0, 'Free Plus ends today, ')]) {
      testWidgets('$days days left: "$words…"', (tester) async {
        final h = verified()
          ..api.freePlusForAll = true
          ..api.pilotEndsAt = inDays(days);
        await openPlus(tester, h);
        expect(find.textContaining(words), findsOneWidget);
      });
    }

    testWidgets('8 days left still names only the date', (tester) async {
      final h = verified()
        ..api.freePlusForAll = true
        ..api.pilotEndsAt = inDays(8);
      await openPlus(tester, h);
      expect(find.textContaining('Plus is free for everyone until'), findsOneWidget);
      expect(find.textContaining('Free Plus ends'), findsNothing);
    });
  });

  testWidgets('without an end date the pilot banner says "during the pilot"', (tester) async {
    final h = verified()..api.freePlusForAll = true;
    await openPlus(tester, h);
    expect(find.text('Plus is free for everyone during the pilot'), findsOneWidget);
    expect(find.textContaining('until'), findsNothing);
  });

  testWidgets('an unverified member is told Plus adds nothing until the badge, not "no matches"', (tester) async {
    final h = Harness.onboarded();
    await openPlus(tester, h);
    expect(find.byKey(const Key('plan-unverified')), findsOneWidget);
    expect(find.text('Until then no one is shown to you, so Plus adds nothing yet.'), findsOneWidget);
    expect(find.byKey(const Key('plan-live-count')), findsNothing);
  });

  testWidgets('a failed load offers Try again instead of spinning', (tester) async {
    final h = verified()..api.plansStatus = 500;
    await openPlus(tester, h);
    expect(find.byKey(const Key('retry')), findsOneWidget);
    h.api.plansStatus = 200;
    await tapKey(tester, 'retry');
    expect(find.byKey(const Key('plan-live-count')), findsOneWidget);
  });
}

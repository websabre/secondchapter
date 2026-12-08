import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/services/app_store.dart';
import 'package:second_chapter/services/apple_purchases.dart';

import 'support/fake_api.dart';

// Slice iOS-3 (docs/ios.md, docs/billing/plan-terms.md "On iPhone"): on iPhone Plus is bought only through Apple.
// The app sends Apple's signed transaction to the server and finishes it with Apple only once the server accepts it.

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

Future<void> seen(WidgetTester tester, Finder f) async {
  await tester.scrollUntilVisible(f, 200, scrollable: find.byType(Scrollable).first);
  expect(f, findsOneWidget);
}

Future<void> pay(WidgetTester tester, String code) async {
  await tapKey(tester, 'plan-$code');
  await tapKey(tester, 'plan-buy-$code');
}

void main() {
  Harness iphone() => Harness.onboarded(iphone: true)..api.vStatus = 'approved';
  Harness android() => Harness.onboarded()..api.vStatus = 'approved';

  testWidgets("on iPhone the plan screen shows Apple's prices and the iPhone terms, never Razorpay", (tester) async {
    final h = iphone();
    await openPlans(tester, h);

    await seen(tester, find.text('a month, paid through Apple. Renews every month until you stop it.'));
    expect(find.text('₹399.00'), findsOneWidget);
    expect(find.text('₹399'), findsNothing); // our own price is not what Apple charges
    await seen(tester, find.text('for 7 days, paid through Apple. Does not renew.'));
    await seen(tester, find.text('Plus monthly renews automatically every month at ₹399.00, charged to your Apple ID, until you stop it.'));
    await seen(tester, find.text('Apple takes the payment, so only Apple can refund it. To ask, go to reportaproblem.apple.com.'));
    await seen(tester, find.text('Deleting your account does not stop Apple charging you. Stop renewal in your Apple subscriptions first.'));
    await seen(tester, find.text('If none of them replies, you get one more period free.'));
    expect(find.textContaining('GST included'), findsNothing);
    expect(find.textContaining('full refund'), findsNothing);
    await seen(tester, find.byKey(const Key('plan-restore')));

    await tapKey(tester, 'plan-plus_month');
    expect(find.text('Pay ₹399.00 · renews monthly'), findsOneWidget);
    expect(h.payments.opened, isEmpty);
  });

  testWidgets('the iPhone plan screen links to the terms of use, as App Review requires', (tester) async {
    final opened = <Uri>[];
    final original = WebLinks.open;
    WebLinks.open = (uri) async {
      opened.add(uri);
      return true;
    };
    addTearDown(() => WebLinks.open = original);
    final h = iphone();
    await openPlans(tester, h);
    await tapKey(tester, 'plan-terms-of-use');
    expect(opened.single.toString(), 'https://www.apple.com/legal/internet-services/itunes/dev/stdeula/');
    expect(find.byKey(const Key('plan-privacy')), findsNothing); // no SITE_URL in tests; the release build requires it
  });

  testWidgets('Android shows no Apple links on the plan screen', (tester) async {
    await openPlans(tester, android());
    expect(find.byKey(const Key('plan-legal')), findsNothing);
  });

  testWidgets("buying sends Apple's signed purchase for this member, and finishes it only after the server accepts", (tester) async {
    final h = iphone();
    await openPlans(tester, h);
    await pay(tester, 'plus_month');

    final store = h.appStore!;
    expect(store.bought.single, (productId: FakeAppStore.month, accountToken: 'm-1'));
    expect(h.api.appleVerified.single, {'signedTransaction': 'jws.${FakeAppStore.month}.m-1', 'termsVersion': 1});
    expect(store.finished, ['2000000001']);
    expect(h.api.idempotencyKeys, isEmpty); // Razorpay's checkout is never called on iPhone
    expect(h.payments.opened, isEmpty);
    expect(find.text('Payment received. Plus is on.'), findsOneWidget);
    expect(find.text('Renews on Jan 2, 2027'), findsOneWidget);
  });

  testWidgets('a purchase the server refuses stays unfinished with Apple, and says why', (tester) async {
    final h = iphone()..api.appleRejects = 'payment_unverified';
    await openPlans(tester, h);
    await pay(tester, 'plus_week');

    expect(h.api.appleVerified, hasLength(1));
    expect(h.appStore!.finished, isEmpty); // Apple offers it again at the next launch
    expect(find.text("We couldn't confirm this payment. If money left your account, contact Help and support with the time you paid."), findsOneWidget);
    expect(find.byKey(const Key('plan-current')), findsNothing);
  });

  testWidgets('a purchase that belongs to another account is not moved here, and is finished so it does not block', (tester) async {
    final h = iphone()..api.appleRejects = 'purchase_other_account';
    await openPlans(tester, h);
    await pay(tester, 'plus_month');

    expect(h.appStore!.finished, ['2000000001']);
    expect(find.text('This Apple ID already pays for Plus on another Second Chapter account. One subscription works for one account.'), findsOneWidget);
    expect(find.byKey(const Key('plan-current')), findsNothing);
  });

  testWidgets("closing Apple's sheet charges nothing; Ask to Buy waits for approval", (tester) async {
    final h = iphone();
    h.appStore!.next = StorePurchaseStatus.cancelled;
    await openPlans(tester, h);
    await pay(tester, 'plus_month');
    expect(find.text('Payment not completed. You were not charged.'), findsOneWidget);
    expect(h.api.appleVerified, isEmpty);

    h.appStore!.next = StorePurchaseStatus.pending;
    await tapKey(tester, 'plan-buy-plus_month');
    expect(find.text('Waiting for approval (Ask to Buy). Plus starts as soon as it is approved.'), findsOneWidget);
    expect(h.api.appleVerified, isEmpty);

    h.appStore!.next = StorePurchaseStatus.failed;
    await tapKey(tester, 'plan-buy-plus_month');
    expect(find.textContaining("The payment didn't go through"), findsOneWidget);
  });

  testWidgets('a plan Apple has no product for is not offered', (tester) async {
    final h = iphone();
    h.appStore!.priceList = {FakeAppStore.week: '₹99.00'};
    await openPlans(tester, h);
    expect(find.byKey(const Key('plan-plus_month')), findsNothing);
    await seen(tester, find.byKey(const Key('plan-plus_week')));
  });

  testWidgets('with no App Store products, nothing is sold but Restore purchases stays', (tester) async {
    final none = iphone()..api.appleEnabled = false; // the server has no App Store products yet
    await openPlans(tester, none);
    expect(find.byKey(const Key('plan-unavailable')), findsOneWidget);
    expect(find.byKey(const Key('plan-plus_week')), findsNothing);
    await seen(tester, find.byKey(const Key('plan-restore')));
  });

  testWidgets("Restore purchases sends the Apple ID's subscription to the server, or says there is none", (tester) async {
    final h = iphone();
    await openPlans(tester, h);
    await tapKey(tester, 'plan-restore');
    expect(find.text('There is no Apple subscription to restore on this Apple ID.'), findsOneWidget);
    expect(h.api.appleVerified, isEmpty);

    h.appStore!.entitlements = [FakeAppStore.transaction(FakeAppStore.month, id: '77')];
    await tapKey(tester, 'plan-restore');
    expect(h.api.appleVerified.single['signedTransaction'], 'jws.${FakeAppStore.month}.m-1');
    expect(h.appStore!.finished, ['77']);
    expect(find.text('Your Apple purchase is restored. Plus is on.'), findsOneWidget);
    expect(find.byKey(const Key('plan-current')), findsOneWidget);
  });

  testWidgets("on iPhone, Stop renewal of an Apple plan opens Apple's settings, then reloads", (tester) async {
    final h = iphone()..api.currentPlan = FakeApi.applePlan();
    await openPlans(tester, h);
    expect(find.text('Renews on Jan 2, 2027'), findsOneWidget);
    expect(find.text('Opens your Apple subscriptions, where you stop it. You keep Plus until Jan 2, 2027.'), findsOneWidget);

    h.api.currentPlan = FakeApi.applePlan(autoRenew: false); // what Apple's notification does on the server
    await tapKey(tester, 'plan-cancel');
    expect(h.appStore!.managed, 1);
    expect(find.text('Active until Jan 2, 2027'), findsOneWidget);
    expect(find.byKey(const Key('plan-cancel')), findsNothing);
    expect(h.api.requests.where((r) => r == 'POST /v1/billing/cancel'), isEmpty);
  });

  testWidgets('on Android, a plan bought on iPhone says where to stop it and offers no button', (tester) async {
    final h = android()..api.currentPlan = FakeApi.applePlan();
    await openPlans(tester, h);
    expect(find.text('Renews on Jan 2, 2027'), findsOneWidget);
    expect(find.byKey(const Key('plan-paid-through-apple')), findsOneWidget);
    expect(find.byKey(const Key('plan-cancel')), findsNothing);
    expect(find.byKey(const Key('plan-restore')), findsNothing);
    expect(tester.takeException(), isNull);
  });

  testWidgets('a renewal or an approved Ask to Buy that arrives later is delivered quietly while signed in', (tester) async {
    final h = iphone();
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();

    h.appStore!.emit(FakeAppStore.transaction(FakeAppStore.month, id: '88'));
    await tester.pumpAndSettle();
    expect(h.api.appleVerified.single, {'signedTransaction': 'jws.${FakeAppStore.month}.m-1', 'termsVersion': null});
    expect(h.appStore!.finished, ['88']);

    h.api.appleRejects = 'payment_unverified';
    h.appStore!.emit(FakeAppStore.transaction(FakeAppStore.month, id: '89'));
    await tester.pumpAndSettle();
    expect(h.appStore!.finished, ['88']); // left for the next launch
    expect(tester.takeException(), isNull);
  });

  group('deleting the account with a plan Apple renews', () {
    Future<void> openDelete(WidgetTester tester, Harness h) async {
      await tester.pumpWidget(h.app);
      await tester.pumpAndSettle();
      await openMe(tester);
      await tapKey(tester, 'delete-account');
    }

    const warning = "You pay for Plus through Apple. Deleting your account does not stop Apple's renewal. Stop it in your Apple subscriptions first.";

    testWidgets("on iPhone: warns first, opens Apple's settings, and the dialog repeats it", (tester) async {
      final h = iphone()..api.currentPlan = FakeApi.applePlan();
      await openDelete(tester, h);
      expect(find.text(warning), findsOneWidget);
      expect(find.text('If you have Plus, renewal stops at once. Unused days are not refunded.'), findsNothing);
      await tapKey(tester, 'delete-apple-manage');
      expect(h.appStore!.managed, 1);

      await tapKey(tester, 'delete-continue');
      expect(find.text(warning), findsNWidgets(2)); // on the page and in the confirm dialog
      await tapKey(tester, 'confirm-cancel');
      expect(h.api.deleted, isFalse);
    });

    testWidgets('on Android: warns, with no button to a store that is not on this phone', (tester) async {
      final h = android()..api.currentPlan = FakeApi.applePlan();
      await openDelete(tester, h);
      expect(find.text(warning), findsOneWidget);
      expect(find.byKey(const Key('delete-apple-manage')), findsNothing);
    });

    testWidgets('no warning for a Razorpay plan', (tester) async {
      final h = android()..api.currentPlan = {...FakeApi.applePlan(), 'store': 'razorpay', 'nextRenewalPaise': 39900};
      await openDelete(tester, h);
      expect(find.text(warning), findsNothing);
      expect(find.text('If you have Plus, renewal stops at once. Unused days are not refunded.'), findsOneWidget);
    });

    testWidgets('no warning once Apple renewal is already stopped', (tester) async {
      final stopped = iphone()..api.currentPlan = FakeApi.applePlan(autoRenew: false);
      await openDelete(tester, stopped);
      expect(find.text(warning), findsNothing);
    });
  });

  testWidgets('the iPhone plan screen works at 200% text in Telugu', (tester) async {
    final h = iphone()..settings.lang = 'te'..api.language = 'te';
    tester.platformDispatcher.textScaleFactorTestValue = 2.0;
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
    await openPlans(tester, h);
    await tapKey(tester, 'plan-plus_week');
    await seen(tester, find.byKey(const Key('plan-restore')));
    expect(tester.takeException(), isNull);
  });
}

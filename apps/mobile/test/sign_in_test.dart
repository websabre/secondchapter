import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/app_state.dart';
import 'package:second_chapter/services/stores.dart';
import 'package:second_chapter/ui/ui.dart';

import 'support/fake_api.dart';

Future<void> enterPhoneAndSend(WidgetTester tester, [String phone = '9876543210']) async {
  await tester.enterText(find.byKey(const Key('phone')), phone);
  await tester.tap(find.byKey(const Key('send-code')));
  await tester.pumpAndSettle();
}

/// A small mid-range phone: 360 x 640 logical pixels.
void smallPhone(WidgetTester tester) {
  tester.view.physicalSize = const Size(720, 1280);
  tester.view.devicePixelRatio = 2.0;
  addTearDown(tester.view.reset);
}

void main() {
  testWidgets('first run asks for a language, and Telugu carries through', (tester) async {
    final h = Harness(language: null);
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();

    expect(find.text('Choose your language'), findsOneWidget);
    expect(find.text('మీ భాషను ఎంచుకోండి'), findsOneWidget, reason: 'asked in both languages before any choice');
    await tester.tap(find.byKey(const Key('lang-te')));
    await tester.pumpAndSettle();

    // Welcome, already in Telugu, with the promise before anything is asked.
    expect(find.text('స్వాగతం'), findsOneWidget);
    expect(find.text('మీరిద్దరూ అవును అన్న తర్వాత చాట్ ఎప్పుడూ ఉచితం.'), findsOneWidget);
    await tester.tap(find.byKey(const Key('welcome-start')));
    await tester.pumpAndSettle();

    expect(find.text('మీ మొబైల్ నంబర్'), findsOneWidget);
    expect(h.settings.lang, 'te');
  });

  testWidgets('Back on Welcome returns to the language choice', (tester) async {
    final h = Harness(language: null);
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('lang-en')));
    await tester.pumpAndSettle();
    expect(find.text('Welcome'), findsOneWidget);
    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();
    expect(find.text('Choose your language'), findsOneWidget);
    expect(h.state.stage, Stage.chooseLanguage);
  });

  testWidgets('full sign-up: phone, code, consent, name, gender, date of birth, home', (tester) async {
    final h = Harness();
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();

    await enterPhoneAndSend(tester);
    expect(find.text('We sent a code on WhatsApp to ••••3210.'), findsOneWidget);

    await tester.enterText(find.byKey(const Key('code')), '123456'); // 6 digits sign in straight away (autofill)
    await tester.pumpAndSettle();
    expect(find.text('I am 18 or older. I agree.'), findsOneWidget);
    expect(find.text('Step 1 of 4'), findsOneWidget);
    // Nothing is ticked in advance: Continue does nothing until the member ticks the box.
    await tester.tap(find.byKey(const Key('agree')));
    await tester.pumpAndSettle();
    expect(h.state.stage, Stage.consent);
    await tester.tap(find.byKey(const Key('consent-check')));
    await tester.pump();
    await tester.tap(find.byKey(const Key('agree')));
    await tester.pumpAndSettle();

    await tester.enterText(find.byKey(const Key('name')), 'Lakshmi');
    await tester.tap(find.byKey(const Key('name-next')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('gender-woman')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('dob-day')), '5');
    await tester.enterText(find.byKey(const Key('dob-month')), '3');
    await tester.enterText(find.byKey(const Key('dob-year')), '1972');
    await tester.tap(find.byKey(const Key('finish')));
    await tester.pumpAndSettle();

    // First sign-in on this phone: the app lock is offered once.
    expect(find.text('Lock the app with your fingerprint?'), findsOneWidget);
    await tester.tap(find.byKey(const Key('biometric-later')));
    await tester.pumpAndSettle();

    expect(find.text("Today's suggestions"), findsOneWidget, reason: 'the app opens on Suggestions');
    await openMe(tester);
    expect(find.text('Welcome, Lakshmi'), findsOneWidget);
    expect(h.api.lastIdentityDob, '1972-03-05');
    expect(h.session.refresh, isNotNull);
    expect(h.state.stage, Stage.home);
    expect(h.settings.biometric, isFalse);
    expect(h.settings.offered, isTrue);
    expect(h.drafts.value, isEmpty, reason: 'the onboarding draft is deleted once the identity is saved');
  });

  testWidgets('the app lock offer turns the lock on, and is not asked again on this phone', (tester) async {
    final h = Harness()
      ..api.needsConsent = false
      ..api.needsIdentity = false
      ..api.name = 'Ravi';
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await enterPhoneAndSend(tester);
    await tester.enterText(find.byKey(const Key('code')), '123456');
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('biometric-yes')));
    await tester.pumpAndSettle();
    await openMe(tester);
    expect(find.text('Welcome, Ravi'), findsOneWidget);
    expect(h.settings.biometric, isTrue);
    expect(h.bio.prompts, 1, reason: 'the lock is confirmed with one unlock before it is turned on');

    // Signed out and back in: no second offer.
    await tester.ensureVisible(find.byKey(const Key('logout')));
    await tester.tap(find.byKey(const Key('logout')));
    await tester.pumpAndSettle();
    h.api.loggedOut = false;
    await enterPhoneAndSend(tester);
    await tester.enterText(find.byKey(const Key('code')), '123456');
    await tester.pumpAndSettle();
    await openMe(tester);
    expect(find.text('Welcome, Ravi'), findsOneWidget);
  });

  testWidgets('no app lock offer when the phone has no fingerprint or screen lock', (tester) async {
    final h = Harness(biometricAvailable: false)
      ..api.needsConsent = false
      ..api.needsIdentity = false
      ..api.name = 'Ravi';
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await enterPhoneAndSend(tester);
    await tester.enterText(find.byKey(const Key('code')), '123456');
    await tester.pumpAndSettle();
    await openMe(tester);
    expect(find.text('Welcome, Ravi'), findsOneWidget);
  });

  testWidgets('onboarding resumes where the member left off after the app is closed', (tester) async {
    final drafts = MemoryOnboardingDraftStore();
    final first = Harness(drafts: drafts, refreshToken: 'r')..api.needsConsent = false;
    await tester.pumpWidget(first.app);
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('name')), 'Lakshmi');
    await tester.tap(find.byKey(const Key('name-next')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('gender-woman')));
    await tester.pumpAndSettle();
    expect(drafts.value, containsPair('name', 'Lakshmi'));
    expect(drafts.value, containsPair('gender', 'woman'));
    expect(first.api.lastIdentityDob, isNull, reason: 'nothing is sent before Finish');

    // The app is closed and opened again.
    await tester.pumpWidget(const SizedBox());
    final next = Harness(drafts: drafts, refreshToken: 'r')..api.needsConsent = false;
    await tester.pumpWidget(next.app);
    await tester.pumpAndSettle();
    expect(find.text('Your date of birth'), findsOneWidget);
    expect(find.text('Step 4 of 4'), findsOneWidget);
    expect(next.state.stage, Stage.identity);
    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();
    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();
    expect(find.text('Lakshmi'), findsOneWidget);
  });

  testWidgets('the app lock is still offered when onboarding finishes after the app was closed', (tester) async {
    final h = Harness(refreshToken: 'r')..api.needsConsent = false; // resumed session, onboarding not finished
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('name')), 'Lakshmi');
    await tester.tap(find.byKey(const Key('name-next')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('gender-woman')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('dob-day')), '5');
    await tester.enterText(find.byKey(const Key('dob-month')), '3');
    await tester.enterText(find.byKey(const Key('dob-year')), '1972');
    await tester.tap(find.byKey(const Key('finish')));
    await tester.pumpAndSettle();
    expect(h.state.stage, Stage.offerBiometric);
  });

  testWidgets('signing out deletes the onboarding draft', (tester) async {
    final h = Harness.onboarded();
    h.drafts.value = {'step': '1', 'name': 'Lakshmi'};
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await openMe(tester);
    await tester.ensureVisible(find.byKey(const Key('logout')));
    await tester.tap(find.byKey(const Key('logout')));
    await tester.pumpAndSettle();
    expect(h.drafts.value, isEmpty);
  });

  testWidgets('consent that fails to load offers Try again', (tester) async {
    final h = Harness(refreshToken: 'r')..api.consentTextFailures = 1;
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    expect(find.text("This didn't load"), findsOneWidget);
    expect(find.byKey(const Key('agree')), findsNothing);
    await tester.tap(find.byKey(const Key('retry')));
    await tester.pumpAndSettle();
    expect(find.text('I am 18 or older. I agree.'), findsOneWidget);
  });

  testWidgets('resend waits for the timer, then offers a new code and SMS', (tester) async {
    final h = Harness();
    h.api.resendAfter = 3;
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await enterPhoneAndSend(tester);

    expect(find.text('You can ask for a new code in 3 seconds.'), findsOneWidget);
    expect(find.byKey(const Key('resend')), findsNothing);

    await tester.pump(const Duration(seconds: 3));
    expect(find.byKey(const Key('resend')), findsOneWidget);
    await tester.tap(find.byKey(const Key('use-sms')));
    await tester.pumpAndSettle();

    expect(find.text('We sent a code by SMS to ••••3210.'), findsOneWidget);
  });

  testWidgets('a wrong code shows tries left and offers resend and SMS at once', (tester) async {
    final h = Harness();
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await enterPhoneAndSend(tester);

    await tester.enterText(find.byKey(const Key('code')), '999999');
    await tester.pumpAndSettle();

    expect(find.text('That code is not right. 4 tries left.'), findsOneWidget);
    expect(find.byKey(const Key('resend')), findsOneWidget);
    expect(find.byKey(const Key('use-sms')), findsOneWidget);
  });

  testWidgets('if WhatsApp fails the member can switch to SMS', (tester) async {
    final h = Harness();
    h.api.whatsappFails = true;
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await enterPhoneAndSend(tester);

    expect(find.text('We could not send the code. Try again, or use SMS.'), findsOneWidget);
    await tester.tap(find.byKey(const Key('use-sms')));
    await tester.pumpAndSettle();
    expect(find.text('We sent a code by SMS to ••••3210.'), findsOneWidget);
  });

  testWidgets('only a bad number marks the field; a sending problem is a message below it', (tester) async {
    final h = Harness();
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await enterPhoneAndSend(tester, '98765');
    expect(find.byType(FieldError), findsOneWidget);
    expect(find.byType(AppBanner), findsNothing);

    h.api.whatsappFails = true;
    await enterPhoneAndSend(tester);
    expect(find.byType(FieldError), findsNothing);
    expect(find.byType(AppBanner), findsOneWidget);
  });

  testWidgets('switching language keeps what was typed', (tester) async {
    final h = Harness()
      ..api.needsConsent = false
      ..session.refresh = 'r';
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    expect(find.text('What is your name?'), findsOneWidget);

    await tester.enterText(find.byKey(const Key('name')), 'Ravi');
    await tester.tap(find.byKey(const Key('switch-language')));
    await tester.pumpAndSettle();

    expect(find.text('మీ పేరు ఏమిటి?'), findsOneWidget);
    expect(find.text('Ravi'), findsOneWidget);
    expect(h.api.language, 'te'); // the server learns the choice too
  });

  testWidgets('under 18 is blocked and nothing stays signed in', (tester) async {
    final h = Harness()
      ..api.needsConsent = false
      ..session.refresh = 'r';
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('name')), 'Teen');
    await tester.tap(find.byKey(const Key('name-next')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('gender-man')));
    await tester.pumpAndSettle();
    final year = DateTime.now().year - 15;
    await tester.enterText(find.byKey(const Key('dob-day')), '1');
    await tester.enterText(find.byKey(const Key('dob-month')), '1');
    await tester.enterText(find.byKey(const Key('dob-year')), '$year');
    await tester.tap(find.byKey(const Key('finish')));
    await tester.pumpAndSettle();

    expect(find.text('Sorry, you must be 18 or older'), findsOneWidget);
    expect(h.session.refresh, isNull);
  });

  testWidgets('impossible dates are caught before sending', (tester) async {
    final h = Harness()
      ..api.needsConsent = false
      ..session.refresh = 'r';
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('name')), 'Ravi');
    await tester.tap(find.byKey(const Key('name-next')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('gender-man')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('dob-day')), '31');
    await tester.enterText(find.byKey(const Key('dob-month')), '2');
    await tester.enterText(find.byKey(const Key('dob-year')), '1980');
    await tester.tap(find.byKey(const Key('finish')));
    await tester.pumpAndSettle();

    expect(find.text('Please enter a real date of birth.'), findsOneWidget);
    expect(h.api.lastIdentityDob, isNull);
  });

  testWidgets('fingerprint unlock: turned on in settings, asked on next open', (tester) async {
    final h = Harness()
      ..api.needsConsent = false
      ..api.needsIdentity = false
      ..api.name = 'Ravi'
      ..session.refresh = 'r';
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await openMe(tester);
    await tester.ensureVisible(find.byKey(const Key('biometric-switch')));
    await tester.tap(find.byKey(const Key('biometric-switch')));
    await tester.pumpAndSettle();
    expect(h.settings.biometric, isTrue);

    // Next app start.
    final next = Harness(biometric: true, refreshToken: 'r')
      ..api.needsConsent = false
      ..api.needsIdentity = false
      ..api.name = 'Ravi';
    await tester.pumpWidget(next.app, duration: Duration.zero);
    await tester.pumpWidget(const SizedBox());
    await tester.pumpWidget(next.app);
    await tester.pumpAndSettle();
    expect(find.text('Welcome back'), findsOneWidget);
    await tester.tap(find.byKey(const Key('unlock-button')));
    await tester.pumpAndSettle();
    await openMe(tester);
    expect(find.text('Welcome, Ravi'), findsOneWidget);
    expect(next.bio.prompts, 1);
  });

  testWidgets('delete account asks once more, then confirms and signs out', (tester) async {
    final h = Harness()
      ..api.needsConsent = false
      ..api.needsIdentity = false
      ..api.name = 'Ravi'
      ..session.refresh = 'r';
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await openMe(tester);
    final clearsBefore = h.picker.clears;

    await tester.ensureVisible(find.byKey(const Key('delete-account')));
    await tester.tap(find.byKey(const Key('delete-account')));
    await tester.pumpAndSettle();
    expect(find.text('Your profile, photos and details are deleted within 24 hours.'), findsOneWidget);
    await tester.tap(find.byKey(const Key('delete-continue')));
    await tester.pumpAndSettle();
    expect(find.text('Delete your account?'), findsOneWidget);
    await tester.tap(find.byKey(const Key('delete-yes')));
    await tester.pumpAndSettle();

    expect(find.text('Your account is being deleted'), findsOneWidget);
    expect(h.api.deleted, isTrue);
    expect(h.session.refresh, isNull);
    expect(h.picker.clears, greaterThan(clearsBefore)); // picker copies are deleted with the account
  });

  testWidgets('sign out returns to the phone screen', (tester) async {
    final h = Harness()
      ..api.needsConsent = false
      ..api.needsIdentity = false
      ..api.name = 'Ravi'
      ..session.refresh = 'r';
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await openMe(tester);
    expect(h.picker.clears, 1); // on start, for copies left by an interrupted pick
    await tester.ensureVisible(find.byKey(const Key('logout')));
    await tester.tap(find.byKey(const Key('logout')));
    await tester.pumpAndSettle();

    expect(find.text('Your mobile number'), findsOneWidget);
    expect(h.api.loggedOut, isTrue);
    expect(h.picker.clears, 2); // and on sign-out
  });

  for (final lang in ['en', 'te']) {
    testWidgets('200% text fits a small phone on the sign-in screens ($lang)', (tester) async {
      smallPhone(tester);
      tester.platformDispatcher.textScaleFactorTestValue = 2.0;
      addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
      final h = Harness(language: lang);
      await tester.pumpWidget(h.app);
      await tester.pumpAndSettle();
      expect(tester.takeException(), isNull);
      await enterPhoneAndSend(tester);
      await tester.enterText(find.byKey(const Key('code')), '999999');
      await tester.pumpAndSettle();
      expect(tester.takeException(), isNull);
    });
  }

  testWidgets('phone screen meets tap-target, label and contrast guidelines', (tester) async {
    smallPhone(tester);
    final handle = tester.ensureSemantics();
    final h = Harness();
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();

    await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
    await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
    await expectLater(tester, meetsGuideline(textContrastGuideline));
    expect(find.bySemanticsLabel('Show the app in Telugu'), findsOneWidget);
    handle.dispose();
  });

  final firstRun = <String, (Harness Function(), Future<void> Function(WidgetTester))>{
    'language': (() => Harness(language: null), (t) async {}),
    'welcome': (() => Harness(language: null), (t) async {
      await t.tap(find.byKey(const Key('lang-en')));
      await t.pumpAndSettle();
    }),
    'consent': (() => Harness(refreshToken: 'r'), (t) async {
      await t.tap(find.byKey(const Key('consent-check')));
      await t.pumpAndSettle();
    }),
    'date of birth': (() => Harness(refreshToken: 'r')..api.needsConsent = false, (t) async {
      await t.enterText(find.byKey(const Key('name')), 'Ravi');
      await t.tap(find.byKey(const Key('name-next')));
      await t.pumpAndSettle();
      await t.tap(find.byKey(const Key('gender-man')));
      await t.pumpAndSettle();
    }),
    'app lock offer': (() => Harness()
      ..api.needsConsent = false
      ..api.needsIdentity = false
      ..api.name = 'Ravi', (t) async {
      await enterPhoneAndSend(t);
      await t.enterText(find.byKey(const Key('code')), '123456');
      await t.pumpAndSettle();
    }),
    'unlock': (() => Harness(biometric: true, refreshToken: 'r')
      ..api.needsConsent = false
      ..api.needsIdentity = false, (t) async {}),
  };
  for (final MapEntry(key: name, value: (make, reach)) in firstRun.entries) {
    testWidgets('$name screen meets tap-target, label and contrast guidelines', (tester) async {
      smallPhone(tester);
      final handle = tester.ensureSemantics();
      await tester.pumpWidget(make().app);
      await tester.pumpAndSettle();
      await reach(tester);
      await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
      await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
      await expectLater(tester, meetsGuideline(textContrastGuideline));
      handle.dispose();
    });
  }
}

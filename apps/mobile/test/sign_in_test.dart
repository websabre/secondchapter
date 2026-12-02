import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/app_state.dart';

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
    await tester.tap(find.byKey(const Key('lang-te')));
    await tester.pumpAndSettle();

    expect(find.text('మీ మొబైల్ నంబర్'), findsOneWidget);
    expect(h.settings.lang, 'te');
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

    expect(find.text('Welcome, Lakshmi'), findsOneWidget);
    expect(h.api.lastIdentityDob, '1972-03-05');
    expect(h.session.refresh, isNotNull);
    expect(h.state.stage, Stage.home);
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

    await tester.ensureVisible(find.byKey(const Key('delete-account')));
    await tester.tap(find.byKey(const Key('delete-account')));
    await tester.pumpAndSettle();
    expect(find.text('Delete your account?'), findsOneWidget);
    await tester.tap(find.byKey(const Key('delete-yes')));
    await tester.pumpAndSettle();

    expect(find.text('Your account is being deleted'), findsOneWidget);
    expect(h.api.deleted, isTrue);
    expect(h.session.refresh, isNull);
  });

  testWidgets('sign out returns to the phone screen', (tester) async {
    final h = Harness()
      ..api.needsConsent = false
      ..api.needsIdentity = false
      ..api.name = 'Ravi'
      ..session.refresh = 'r';
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await tester.ensureVisible(find.byKey(const Key('logout')));
    await tester.tap(find.byKey(const Key('logout')));
    await tester.pumpAndSettle();

    expect(find.text('Your mobile number'), findsOneWidget);
    expect(h.api.loggedOut, isTrue);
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
}

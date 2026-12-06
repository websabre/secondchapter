import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/services/secure_window.dart';
import 'package:second_chapter/ui/ui.dart';

import 'support/fake_api.dart';

Future<void> openVerification(WidgetTester tester, Harness h) async {
  await tester.pumpWidget(h.app);
  await tester.pumpAndSettle();
  await openMe(tester);
  await tester.ensureVisible(find.byKey(const Key('open-verification')));
  await tester.tap(find.byKey(const Key('open-verification')));
  await tester.pumpAndSettle();
}

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)));
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

void main() {
  late List<bool> secureCalls;

  setUp(() {
    secureCalls = [];
    TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger.setMockMethodCallHandler(SecureScreen.channel, (call) async {
      secureCalls.add((call.arguments as Map)['secure'] as bool);
      return null;
    });
  });

  testWidgets('widow verifies: why, consent, claim, selfie check, death certificate, preview, submit', (tester) async {
    final h = Harness.onboarded();
    await openVerification(tester, h);

    expect(find.text('Why we check'), findsOneWidget);
    expect(find.text('It is deleted after the decision. We keep only the result.'), findsOneWidget);
    await tapKey(tester, 'verify-why-next');

    expect(find.text('Your document is deleted after review.'), findsOneWidget);
    expect(find.text('Step 1 of 4'), findsOneWidget);
    // Nothing is ticked in advance: Continue stays off until the member ticks the box.
    expect(tester.widget<PrimaryButton>(find.byKey(const Key('verify-agree'))).onPressed, isNull);
    await tapKey(tester, 'verify-consent-check');
    await tapKey(tester, 'verify-agree');
    await tapKey(tester, 'claim-widowed');
    await tapKey(tester, 'identity-start');
    expect(find.text('Test mode: no real check runs. Choose the result.'), findsOneWidget);
    await tapKey(tester, 'identity-pass');

    expect(find.text('Add the death certificate'), findsOneWidget);
    expect(find.text('Step 4 of 4'), findsOneWidget);
    await tapKey(tester, 'doc-pdf');
    // Preview first: nothing is sent until the member says so.
    expect(find.text('Is it clear?'), findsOneWidget);
    expect(find.text('PDF chosen'), findsOneWidget);
    expect(h.api.uploadedKinds, isEmpty);
    await tapKey(tester, 'preview-use');

    expect(find.text('Ready to send'), findsOneWidget);
    await tapKey(tester, 'submit');

    expect(find.text('Thank you. We are checking'), findsOneWidget);
    expect(find.text('A person on our team reads it'), findsOneWidget);
    expect(h.api.uploadedKinds, ['death_certificate']);
    expect(h.api.vStatus, 'submitted');

    await tapKey(tester, 'verify-done');
    expect(find.byKey(const Key('open-verification')), findsOneWidget);
  });

  testWidgets('a failed selfie offers retry or a person, who needs an ID photo and a selfie', (tester) async {
    final h = Harness.onboarded()..api.hasVerificationConsent = true;
    await openVerification(tester, h);
    await tapKey(tester, 'claim-divorced');
    await tapKey(tester, 'identity-start');
    await tapKey(tester, 'identity-fail');

    expect(find.text('The selfie check did not work'), findsOneWidget);
    expect(find.textContaining('You can try 2 more times'), findsOneWidget);
    expect(find.byKey(const Key('identity-retry')), findsOneWidget);
    await tapKey(tester, 'human-review');

    expect(find.text('A person will check'), findsOneWidget);
    await tapKey(tester, 'id-camera');
    await tapKey(tester, 'preview-use');
    await tapKey(tester, 'selfie-camera');
    await tapKey(tester, 'preview-use');
    expect(find.text('Add your court decree'), findsOneWidget);
    await tapKey(tester, 'doc-camera');
    // Take again: a new photo replaces the preview, and still nothing is sent.
    await tapKey(tester, 'preview-retake');
    expect(h.picker.picks, 4);
    expect(h.api.uploadedKinds, ['id_photo', 'selfie']);
    await tapKey(tester, 'preview-use');
    await tapKey(tester, 'submit');

    expect(h.api.uploadedKinds, ['id_photo', 'selfie', 'decree']);
    expect(h.api.vStatus, 'submitted');
  });

  testWidgets('a rejection shows the reason in plain words and lets the member appeal', (tester) async {
    final h = Harness.onboarded()
      ..api.hasVerificationConsent = true
      ..api.vClaim = 'divorced'
      ..api.vStatus = 'rejected'
      ..api.reasonCode = 'name_mismatch'
      ..api.reviewerMessage = 'Please send the decree with your current name.';
    await openVerification(tester, h);

    expect(find.text('We could not verify this'), findsOneWidget);
    expect(find.text('The name on the document does not match your profile.'), findsOneWidget);
    expect(find.text('Message from our team: Please send the decree with your current name.'), findsOneWidget);
    await tapKey(tester, 'appeal-start');

    // The earlier copy was deleted at the decision: the appeal waits for a fresh one.
    expect(find.text('Your appeal'), findsOneWidget);
    expect(find.byKey(const Key('appeal-needs-document')), findsOneWidget);
    expect(tester.widget<PrimaryButton>(find.byKey(const Key('appeal'))).onPressed, isNull);
    await tapKey(tester, 'doc-pdf');
    await tapKey(tester, 'preview-use');
    expect(h.api.uploadedKinds, ['decree']);
    await tester.enterText(find.byKey(const Key('appeal-note')), 'My name changed after the decree.');
    await tapKey(tester, 'appeal');

    expect(find.text('Your appeal is being reviewed'), findsOneWidget);
    expect(h.api.appealNote, 'My name changed after the decree.');
  });

  testWidgets('verified members see the badge on Home', (tester) async {
    final h = Harness.onboarded()..api.vStatus = 'approved';
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await openMe(tester);

    expect(find.byKey(const Key('home-badge')), findsOneWidget);
    expect(find.text('Marital status verified'), findsOneWidget);
    expect(find.byKey(const Key('open-verification')), findsNothing);
  });

  testWidgets('verification screens set the Android secure flag and clear it on leaving', (tester) async {
    final h = Harness.onboarded();
    await openVerification(tester, h);
    expect(secureCalls, [true]);

    await tester.pageBack();
    await tester.pumpAndSettle();
    expect(secureCalls, [true, false]);
  });

  testWidgets('says plainly when verification is not available yet', (tester) async {
    final h = Harness.onboarded()..api.verificationAvailable = false;
    await openVerification(tester, h);
    expect(find.text('Verification is not available yet. We will let you know.'), findsOneWidget);
  });

  testWidgets('document step fits a small phone at 200% text in Telugu', (tester) async {
    tester.view.physicalSize = const Size(720, 1280);
    tester.view.devicePixelRatio = 2.0;
    addTearDown(tester.view.reset);
    tester.platformDispatcher.textScaleFactorTestValue = 2.0;
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
    final h = Harness.onboarded()
      ..settings.lang = 'te'
      ..api.hasVerificationConsent = true
      ..api.vClaim = 'divorced'
      ..api.identityCheck = 'passed';
    await openVerification(tester, h);

    expect(find.text('మీ కోర్టు డిక్రీని జోడించండి'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('Back on consent returns to Why we check, and system back does the same', (tester) async {
    final h = Harness.onboarded();
    await openVerification(tester, h);
    await tapKey(tester, 'verify-why-next');
    await tester.tap(find.byType(BackButton));
    await tester.pumpAndSettle();
    expect(find.text('Why we check'), findsOneWidget);

    await tapKey(tester, 'verify-why-next');
    await tester.binding.handlePopRoute();
    await tester.pumpAndSettle();
    expect(find.text('Why we check'), findsOneWidget);
  });

  testWidgets('a real identity provider never shows test mode; a person checks instead', (tester) async {
    final h = Harness.onboarded()
      ..api.hasVerificationConsent = true
      ..api.vClaim = 'divorced'
      ..api.identityProvider = 'acme';
    await openVerification(tester, h);
    await tapKey(tester, 'identity-start');

    expect(find.textContaining('Test mode'), findsNothing);
    expect(find.byKey(const Key('identity-pass')), findsNothing);
    expect(find.text('The photo check is not ready in the app yet. A person on our team can check instead.'), findsOneWidget);
    await tapKey(tester, 'human-review');
    expect(find.text('A person will check'), findsOneWidget);
  });

  testWidgets('a loading error offers Try again', (tester) async {
    final h = Harness.onboarded()..api.verificationFailures = 1;
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await openMe(tester);
    h.state.verification = null; // Home may have loaded it; open the flow cold.
    await tester.ensureVisible(find.byKey(const Key('open-verification')));
    await tester.tap(find.byKey(const Key('open-verification')));
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('verify-load-error')), findsOneWidget);
    await tester.tap(find.byKey(const Key('retry')));
    await tester.pumpAndSettle();
    expect(find.text('Why we check'), findsOneWidget);
  });

  testWidgets('a request for more information shows the team\'s message on the step that needs work', (tester) async {
    final h = Harness.onboarded()
      ..api.hasVerificationConsent = true
      ..api.vClaim = 'divorced'
      ..api.identityCheck = 'passed'
      ..api.vStatus = 'info_requested'
      ..api.reviewerMessage = 'Please send all pages.';
    await openVerification(tester, h);

    expect(find.byKey(const Key('status-banner')), findsOneWidget);
    expect(find.text('We need a little more'), findsOneWidget);
    expect(find.text('Message from our team: Please send all pages.'), findsOneWidget);
    expect(find.text('Add your court decree'), findsOneWidget);
  });

  testWidgets('approved: the badge on Me says what it means when tapped', (tester) async {
    final h = Harness.onboarded()..api.vStatus = 'approved';
    await tester.pumpWidget(h.app);
    await tester.pumpAndSettle();
    await openMe(tester);
    await tester.ensureVisible(find.byKey(const Key('home-badge')));
    await tester.tap(find.byKey(const Key('home-badge')));
    await tester.pumpAndSettle();
    expect(find.textContaining('A person on our team checked it and decided.'), findsOneWidget);
  });
}

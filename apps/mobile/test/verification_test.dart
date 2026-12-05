import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/services/secure_window.dart';
import 'package:second_chapter/widgets/common.dart';

import 'support/fake_api.dart';

Future<void> openVerification(WidgetTester tester, Harness h) async {
  await tester.pumpWidget(h.app);
  await tester.pumpAndSettle();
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

  testWidgets('widow verifies: consent, claim, selfie check, death certificate, submit', (tester) async {
    final h = Harness.onboarded();
    await openVerification(tester, h);

    expect(find.text('Your document is deleted after review.'), findsOneWidget);
    await tapKey(tester, 'verify-agree');
    await tapKey(tester, 'claim-widowed');
    await tapKey(tester, 'identity-start');
    expect(find.text('Test mode: no real check runs. Choose the result.'), findsOneWidget);
    await tapKey(tester, 'identity-pass');

    expect(find.text('Add the death certificate'), findsOneWidget);
    await tapKey(tester, 'doc-pdf');
    await tapKey(tester, 'submit');

    expect(find.text('Thank you. We are checking'), findsOneWidget);
    expect(h.api.uploadedKinds, ['death_certificate']);
    expect(h.api.vStatus, 'submitted');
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
    await tapKey(tester, 'selfie-camera');
    expect(find.text('Add your court decree'), findsOneWidget);
    await tapKey(tester, 'doc-camera');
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
    // The earlier copy was deleted at the decision: the appeal waits for a fresh one.
    expect(find.byKey(const Key('appeal-needs-document')), findsOneWidget);
    await tester.ensureVisible(find.byKey(const Key('appeal')));
    expect(tester.widget<BusyButton>(find.byKey(const Key('appeal'))).onPressed, isNull);
    await tapKey(tester, 'doc-pdf');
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

    expect(find.byKey(const Key('home-badge')), findsOneWidget);
    expect(find.text('Clear-to-Match verified'), findsOneWidget);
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
}

// Slice B goldens (docs/ui/screens/B-clear-to-match.md): every Clear-to-Match screen, in English and Telugu, at
// 100% and 200% text, on a 412 x 915 dp phone. Update: flutter test --update-goldens test/ui/screens
@Tags(['golden'])
library;

import 'dart:convert';
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/app.dart';
import 'package:second_chapter/services/secure_window.dart';
import 'package:second_chapter/ui/ui.dart';

import '../../support/fake_api.dart';

typedef Reach = Future<void> Function(WidgetTester tester, Harness h);

/// A small picture of a printed page, so the photo preview shows a real image.
final documentPhoto = base64Decode(File('test/ui/screens/document_photo.b64').readAsStringSync());

Future<void> tap(WidgetTester t, String key) async {
  await t.ensureVisible(find.byKey(Key(key)));
  await t.tap(find.byKey(Key(key)));
  await t.pumpAndSettle();
}

Future<void> openFlow(WidgetTester t, Harness h) async {
  await t.pumpWidget(h.app);
  await t.pumpAndSettle();
  await openMe(t);
  await tap(t, 'open-verification');
}

/// Shows the flow with the server in [status], then switches the server to [then] and reloads, for screens Home
/// does not open directly (an approved member has no start button).
Future<void> openThen(WidgetTester t, Harness h, String then) async {
  await openFlow(t, h);
  h.api.vStatus = then;
  await t.runAsync(h.state.loadVerification);
  await t.pumpAndSettle();
}

Future<void> decodePreview(WidgetTester t) async {
  await t.runAsync(() => precacheImage(MemoryImage(documentPhoto), t.element(find.byType(FilePreview))));
  await t.pumpAndSettle();
}

/// Consent given and status chosen: the member is at the photo check.
Harness atPhotoCheck(Harness h) => h
  ..api.hasVerificationConsent = true
  ..api.vClaim = 'divorced';

Harness atDocument(Harness h) => atPhotoCheck(h)..api.identityCheck = 'passed';

Harness rejected(Harness h) => atDocument(h)
  ..api.vStatus = 'rejected'
  ..api.reasonCode = 'name_mismatch'
  ..api.reviewerMessage = 'Please send the decree with your current name.';

final screens = <String, (Harness Function(Harness), Reach)>{
  'b1-why': ((h) => h, openFlow),
  'b2-consent': ((h) => h, (t, h) async {
    await openFlow(t, h);
    await tap(t, 'verify-why-next');
  }),
  'b3-status': ((h) => h..api.hasVerificationConsent = true, openFlow),
  'b4-photo-check': (atPhotoCheck, openFlow),
  'b4-test-mode': (atPhotoCheck, (t, h) async {
    await openFlow(t, h);
    await tap(t, 'identity-start');
  }),
  'b4-not-ready': ((h) => atPhotoCheck(h)..api.identityProvider = 'acme', (t, h) async {
    await openFlow(t, h);
    await tap(t, 'identity-start');
  }),
  'b5-check-failed': ((h) => atPhotoCheck(h)
    ..api.identityCheck = 'failed'
    ..api.identityAttemptsLeft = 2, openFlow),
  'b6-person-checks': ((h) => atPhotoCheck(h)
    ..api.identityCheck = 'human_review'
    ..api.uploadedKinds.add('id_photo'), openFlow),
  'b7-document': ((h) => atDocument(h)..api.vClaim = 'widowed', openFlow),
  'b8-preview-photo': (atDocument, (t, h) async {
    h.picker.photo = documentPhoto;
    await openFlow(t, h);
    await tap(t, 'doc-camera');
    await decodePreview(t);
  }),
  'b8-preview-pdf': (atDocument, (t, h) async {
    await openFlow(t, h);
    await tap(t, 'doc-pdf');
  }),
  'b9-ready': ((h) => atDocument(h)..api.uploadedKinds.add('decree'), openFlow),
  'b10-in-review': ((h) => atDocument(h)..api.vStatus = 'submitted', openFlow),
  'b11-approved': ((h) => atDocument(h)..api.vStatus = 'submitted', (t, h) => openThen(t, h, 'approved')),
  'b12-rejected': (rejected, openFlow),
  'b13-appeal': (rejected, (t, h) async {
    await openFlow(t, h);
    await tap(t, 'appeal-start');
  }),
  'b14-appeal-in-review': ((h) => atDocument(h)..api.vStatus = 'appealed', openFlow),
  'b-info-requested': ((h) => atDocument(h)
    ..api.vStatus = 'info_requested'
    ..api.reviewerMessage = 'Please send all pages of the decree.', openFlow),
  'b-unavailable': ((h) => h..api.verificationAvailable = false, openFlow),
  'b-load-error': ((h) => h, (t, h) async {
    await t.pumpWidget(h.app);
    await t.pumpAndSettle();
    await openMe(t);
    h.state.verification = null;
    h.api.verificationFailures = 1;
    await tap(t, 'open-verification');
  }),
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

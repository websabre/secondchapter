// Slice A goldens (docs/ui/screens/A-first-run.md): every first-run and sign-in screen, in English and Telugu,
// at 100% and 200% text, on a 412 x 915 dp phone. Update: flutter test --update-goldens test/ui/screens
@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/app.dart';
import 'package:second_chapter/services/secure_window.dart';

import '../../support/fake_api.dart';

typedef Reach = Future<Harness> Function(WidgetTester tester, String lang);

Future<void> tap(WidgetTester t, String key) async {
  await t.ensureVisible(find.byKey(Key(key)));
  await t.tap(find.byKey(Key(key)));
  await t.pumpAndSettle();
}

Future<Harness> open(WidgetTester t, Harness h) async {
  await t.pumpWidget(h.app);
  await t.pumpAndSettle();
  return h;
}

Future<void> sendCode(WidgetTester t) async {
  await t.enterText(find.byKey(const Key('phone')), '9876543210');
  await tap(t, 'send-code');
}

Harness identity(String lang) => Harness(language: lang, refreshToken: 'r')..api.needsConsent = false;

final screens = <String, Reach>{
  'a1-language': (t, lang) => open(t, Harness(language: null)),
  'a2-welcome': (t, lang) async {
    final h = await open(t, Harness(language: null));
    await tap(t, 'lang-$lang');
    return h;
  },
  'a3-phone': (t, lang) => open(t, Harness(language: lang)),
  'a3-phone-sms-offered': (t, lang) async {
    final h = await open(t, Harness(language: lang)..api.whatsappFails = true);
    await sendCode(t);
    return h;
  },
  'a4-code': (t, lang) async {
    final h = await open(t, Harness(language: lang));
    await sendCode(t);
    await t.enterText(find.byKey(const Key('code')), '48');
    await t.pump();
    return h;
  },
  'a4-code-wrong': (t, lang) async {
    final h = await open(t, Harness(language: lang));
    await sendCode(t);
    await t.enterText(find.byKey(const Key('code')), '999999');
    await t.pumpAndSettle();
    return h;
  },
  'a5-consent': (t, lang) => open(t, Harness(language: lang, refreshToken: 'r')),
  'a6-name': (t, lang) => open(t, identity(lang)),
  'a7-gender': (t, lang) async {
    final h = await open(t, identity(lang));
    await t.enterText(find.byKey(const Key('name')), 'Lakshmi');
    await tap(t, 'name-next');
    return h;
  },
  'a8-dob-error': (t, lang) async {
    final h = await open(t, identity(lang));
    await t.enterText(find.byKey(const Key('name')), 'Lakshmi');
    await tap(t, 'name-next');
    await tap(t, 'gender-woman');
    await t.enterText(find.byKey(const Key('dob-day')), '31');
    await t.enterText(find.byKey(const Key('dob-month')), '2');
    await t.enterText(find.byKey(const Key('dob-year')), '1980');
    await tap(t, 'finish');
    return h;
  },
  'a10-app-lock-offer': (t, lang) async {
    final h = await open(t, Harness(language: lang)
      ..api.needsConsent = false
      ..api.needsIdentity = false
      ..api.name = 'Lakshmi');
    await sendCode(t);
    await t.enterText(find.byKey(const Key('code')), '123456');
    await t.pumpAndSettle();
    return h;
  },
  'a11-unlock': (t, lang) => open(t, Harness(language: lang, biometric: true, refreshToken: 'r')
    ..api.needsConsent = false
    ..api.needsIdentity = false
    ..api.name = 'Lakshmi'),
};

void main() {
  setUp(() {
    TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger.setMockMethodCallHandler(SecureScreen.channel, (_) async => null);
  });

  for (final MapEntry(key: name, value: reach) in screens.entries) {
    for (final lang in ['en', 'te']) {
      for (final scale in [1.0, 2.0]) {
        final pct = (scale * 100).round();
        testWidgets('$name ($lang, $pct% text)', (tester) async {
          tester.view.physicalSize = const Size(412, 915);
          tester.view.devicePixelRatio = 1;
          tester.platformDispatcher.textScaleFactorTestValue = scale;
          addTearDown(tester.view.reset);
          addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
          await reach(tester, lang);
          expect(tester.takeException(), isNull);
          await expectLater(find.byType(SecondChapterApp), matchesGoldenFile('goldens/$name.$lang.$pct.png'));
        });
      }
    }
  }
}

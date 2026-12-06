import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/services/secure_window.dart';

import 'support/fake_api.dart';

/// M8 accessibility pass: every key signed-in screen, in English and Telugu, fits a small phone at 200% text,
/// and meets the tap-target, label and contrast guidelines (TalkBack reads every control).
typedef Open = Future<void> Function(WidgetTester tester);

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.ensureVisible(find.byKey(Key(key)).first);
  await tester.tap(find.byKey(Key(key)).first);
  await tester.pumpAndSettle();
}

final screens = <String, (bool verified, Open open)>{
  'me': (true, openMe),
  'today': (true, (t) => tapKey(t, 'nav-today')),
  'requests': (true, (t) => tapKey(t, 'nav-requests')),
  'matches': (true, (t) => tapKey(t, 'nav-matches')),
  'match and reveal ladder': (true, (t) async {
    await tapKey(t, 'nav-matches');
    await tapKey(t, 'match-m1');
  }),
  'chat': (true, (t) async {
    await tapKey(t, 'nav-matches');
    await tapKey(t, 'match-m1');
    await tapKey(t, 'open-chat');
  }),
  'notifications': (true, (t) => tapKey(t, 'open-notifications')),
  'profile': (true, (t) async {
    await openMe(t);
    await tapKey(t, 'open-profile');
  }),
  'plans': (true, (t) async {
    await openMe(t);
    await tapKey(t, 'open-plans');
  }),
  'privacy': (true, (t) async {
    await openMe(t);
    await tapKey(t, 'open-privacy');
  }),
  'feedback': (true, (t) async {
    await openMe(t);
    await tapKey(t, 'open-feedback');
  }),
  'support': (true, (t) async {
    await openMe(t);
    await tapKey(t, 'open-support');
  }),
  'verification': (false, (t) async {
    await openMe(t);
    await tapKey(t, 'open-verification');
  }),
};

Harness harness(bool verified, String lang) {
  final h = Harness.onboarded()
    ..settings.lang = lang
    ..api.language = lang
    ..api.vStatus = verified ? 'approved' : 'not_started';
  h.api.todayCards.add(FakeApi.profileCard('u2', 'Ravi'));
  return h;
}

void smallPhone(WidgetTester tester) {
  tester.view.physicalSize = const Size(720, 1280); // 360 x 640 dp
  tester.view.devicePixelRatio = 2.0;
  addTearDown(tester.view.reset);
}

void main() {
  setUp(() {
    TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger.setMockMethodCallHandler(SecureScreen.channel, (_) async => null);
  });

  for (final entry in screens.entries) {
    final (verified, open) = entry.value;
    for (final lang in ['en', 'te']) {
      testWidgets('${entry.key} fits a small phone at 200% text ($lang)', (tester) async {
        smallPhone(tester);
        tester.platformDispatcher.textScaleFactorTestValue = 2.0;
        addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
        await tester.pumpWidget(harness(verified, lang).app);
        await tester.pumpAndSettle();
        await open(tester);
        expect(tester.takeException(), isNull);
      });
    }

    testWidgets('${entry.key} meets tap-target, label and contrast guidelines', (tester) async {
      smallPhone(tester);
      final handle = tester.ensureSemantics();
      await tester.pumpWidget(harness(verified, 'en').app);
      await tester.pumpAndSettle();
      await open(tester);
      await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
      await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
      await expectLater(tester, meetsGuideline(textContrastGuideline));
      handle.dispose();
    });
  }
}

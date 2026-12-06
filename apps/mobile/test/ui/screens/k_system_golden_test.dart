// Slice K goldens (docs/ui/screens/K-system-states.md): no internet, not answering, maintenance (with and without an
// end time), please update (and its store fallback) and please sign in again, in English and Telugu, at 100% and
// 200% text, on a 412 x 915 dp phone.
// Update: TZ=Asia/Kolkata flutter test --update-goldens test/ui/screens
@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/app.dart';
import 'package:second_chapter/services/app_store.dart';
import 'package:second_chapter/services/secure_window.dart';

import '../../support/fake_api.dart';

typedef Reach = Future<void> Function(WidgetTester tester, Harness h);

Future<void> opened(WidgetTester t, Harness h) async {
  await t.pumpWidget(h.app);
  await t.pumpAndSettle();
}

Reach then(Reach first, List<String> keys) => (t, h) async {
      await first(t, h);
      for (final k in keys) {
        await t.ensureVisible(find.byKey(Key(k)));
        await t.tap(find.byKey(Key(k)));
        await t.pumpAndSettle();
      }
    };

final _store = AppStore.open;

final screens = <String, (Harness Function(Harness), Reach)>{
  'k1-offline': ((h) => h..api.statusCode = 0, opened),
  'k2-unreachable': ((h) => h..api.statusCode = 503, opened),
  'k3-maintenance': ((h) => h..api.maintenance = true, opened),
  'k3-maintenance-until': ((h) => h
    ..api.maintenance = true
    ..api.maintenanceUntil = '2027-01-10T04:30:00Z', opened),
  'k4-update': ((h) => h..api.minAppVersion = '99.0.0', opened),
  'k4-update-no-store': ((h) {
    AppStore.open = () async => false; // a phone with no Play Store
    return h..api.minAppVersion = '99.0.0';
  }, then(opened, ['update-open-store'])),
  'k5-session-expired': ((h) => h..api.refreshFailStatus = 401, opened),
};

void main() {
  setUp(() {
    AppStore.open = _store;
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

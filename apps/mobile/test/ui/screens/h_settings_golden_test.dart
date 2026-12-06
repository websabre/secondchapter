// Slice H goldens (docs/ui/screens/H-settings.md): Me in sections, Notifications, Language, Privacy (active, paused,
// the pause question), a copy of your data and its share warning, and deleting the account, in English and Telugu,
// at 100% and 200% text, on a 412 x 915 dp phone.
// Update: TZ=Asia/Kolkata flutter test --update-goldens test/ui/screens
@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/app.dart';
import 'package:second_chapter/services/secure_window.dart';

import '../../support/fake_api.dart';

typedef Reach = Future<void> Function(WidgetTester tester, Harness h);

Future<void> tap(WidgetTester t, String key) async {
  await t.ensureVisible(find.byKey(Key(key)));
  await t.tap(find.byKey(Key(key)));
  await t.pumpAndSettle();
}

Future<void> me(WidgetTester t, Harness h) async {
  await t.pumpWidget(h.app);
  await t.pumpAndSettle();
  await openMe(t);
}

Reach then(Reach first, List<String> keys) => (t, h) async {
      await first(t, h);
      for (final k in keys) {
        await tap(t, k);
      }
    };

/// Scrolls the item to the top of the view, so no control is left cut in half at the edge.
Reach scrolledTo(Reach first, String key) => (t, h) async {
      await first(t, h);
      await Scrollable.ensureVisible(t.element(find.byKey(Key(key))));
      await t.pumpAndSettle();
    };

Harness approved(Harness h) => h..api.vStatus = 'approved';

Harness withExport(Harness h) => approved(h)
  ..api.exportPayload = {
    'formatVersion': 2, 'memberId': 'me', 'phone': '+919000000001', 'language': 'en', 'status': 'active',
    'createdAt': '2026-11-02T10:00:00Z', 'identity': {'name': 'Lakshmi'},
    'chapterCard': {'maritalStatus': 'widowed', 'children': 'two', 'oneLine': 'Teacher'}, 'verificationStatus': 'approved',
    'consents': [{}, {}], 'photos': [{}, {}], 'matches': [{}], 'myMessages': [{}, {}, {}, {}],
    'requestsSent': [{}], 'requestsReceived': [{}, {}], 'reports': <Object>[], 'supportTickets': <Object>[], 'payments': <Object>[],
  };

final screens = <String, (Harness Function(Harness), Reach)>{
  'h1-me': (approved, me),
  'h1-me-unverified': ((h) => h, me),
  'h1-me-settings': (approved, scrolledTo(me, 'open-support')),
  'h1-me-account': (approved, scrolledTo(me, 'open-language')),
  'h2-notifications': (approved, then(me, ['open-notification-settings'])),
  'h3-language': (approved, then(me, ['open-language'])),
  'h4-privacy': (approved, then(me, ['open-privacy'])),
  'h4-pause-confirm': (approved, then(me, ['open-privacy', 'pause-switch'])),
  'h4-privacy-paused': (approved, then(me, ['open-privacy', 'pause-switch', 'confirm-yes'])),
  'h4-privacy-consents': (approved, scrolledTo(then(me, ['open-privacy']), 'consent-account')),
  'h5-export': (withExport, then(me, ['open-privacy', 'export'])),
  'h5-export-summary': (withExport, then(me, ['open-privacy', 'export', 'export-load'])),
  'h5-share-confirm': (withExport, then(me, ['open-privacy', 'export', 'export-load', 'export-share'])),
  'h6-delete': (approved, then(me, ['delete-account'])),
  'h6-delete-confirm': (approved, then(me, ['delete-account', 'delete-continue'])),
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

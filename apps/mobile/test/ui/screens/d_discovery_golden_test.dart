// Slice D goldens (docs/ui/screens/D-discovery.md): Suggestions and its states, the full card, the filters with
// their live count, and the other tabs' top bar, in English and Telugu, at 100% and 200% text, on a 412 x 915 dp
// phone. Update: flutter test --update-goldens test/ui/screens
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

Future<void> start(WidgetTester t, Harness h) async {
  await t.pumpWidget(h.app);
  await t.pumpAndSettle();
}

Future<void> filters(WidgetTester t, Harness h) async {
  await start(t, h);
  await tap(t, 'open-filters');
}

/// A verified member with two suggestions and three unread updates.
Harness suggestions(Harness h) {
  h.api
    ..vStatus = 'approved'
    ..todayCards.add(FakeApi.profileCard('u2', 'Ravi'))
    ..todayCards.add(FakeApi.profileCard('u3', 'Kiran'))
    ..notifications.addAll([
      for (var i = 0; i < 3; i++)
        {'id': 'n$i', 'type': 'message_received', 'actorId': 'u2', 'targetType': 'match', 'targetId': 'm1', 'createdAt': '2026-12-02T10:00:00Z', 'read': false},
    ]);
  return h;
}

Harness approved(Harness h) => h..api.vStatus = 'approved';

final screens = <String, (Harness Function(Harness), Reach)>{
  'd1-suggestions': (suggestions, start),
  'd1-card-actions': (suggestions, (t, h) async {
    await start(t, h);
    await t.ensureVisible(find.byKey(const Key('report-u2')));
    await t.pumpAndSettle();
  }),
  'd1-after-not-now': (suggestions, (t, h) async {
    await start(t, h);
    await tap(t, 'pass-u2');
    await t.ensureVisible(find.byKey(const Key('today-notice')));
    await t.pumpAndSettle();
  }),
  'd1-needs-badge': ((h) => h, start),
  'd1-paused': ((h) => approved(h)..api.memberStatus = 'paused', start),
  'd1-empty': (approved, start),
  'd1-error': ((h) => approved(h)..api.todayFailures = 1, start),
  'd2-full-card': (suggestions, (t, h) async {
    await start(t, h);
    await tap(t, 'view-u2');
  }),
  'd2-full-card-actions': (suggestions, (t, h) async {
    await start(t, h);
    await tap(t, 'view-u2');
    await t.ensureVisible(find.byKey(const Key('detail-report')));
    await t.pumpAndSettle();
  }),
  'd3-filters': (approved, filters),
  'd3-filters-ages': (approved, (t, h) async {
    await filters(t, h);
    await t.ensureVisible(find.byKey(const Key('age-max')));
    await t.pumpAndSettle();
  }),
  'd3-filters-languages': ((h) => approved(h)..api.filter = {...h.api.filter, 'languages': ['te', 'en']}, (t, h) async {
    await filters(t, h);
    await t.ensureVisible(find.byKey(const Key('filter-community')));
    await t.pumpAndSettle();
  }),
  'd3-filters-zero': ((h) => approved(h)..api.filterPreviewCount = (_) => 0, filters),
  'd3-filters-unavailable': ((h) => approved(h)..api.filterPreviewStatus = 429, filters),
  'd0-requests-tab': (suggestions, (t, h) async {
    await start(t, h);
    await tap(t, 'nav-requests');
  }),
  'd0-chats-tab': (suggestions, (t, h) async {
    await start(t, h);
    await tap(t, 'nav-matches');
  }),
  'd0-me-tab': (suggestions, (t, h) async {
    await start(t, h);
    await openMe(t);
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

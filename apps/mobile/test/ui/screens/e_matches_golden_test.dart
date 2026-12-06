// Slice E goldens (docs/ui/screens/E-matches.md): the Chats tab and its states, one match, the Reveal Ladder in each
// state, and the confirmations, in English and Telugu, at 100% and 200% text, on a 412 x 915 dp phone.
// Update: flutter test --update-goldens test/ui/screens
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

Future<void> chats(WidgetTester t, Harness h) async {
  await t.pumpWidget(h.app);
  await t.pumpAndSettle();
  await tap(t, 'nav-matches');
}

Future<void> match(WidgetTester t, Harness h) async {
  await chats(t, h);
  await tap(t, 'match-m1');
}

Reach scrolledTo(String key) => (t, h) async {
      await match(t, h);
      await t.ensureVisible(find.byKey(Key(key)));
      await t.pumpAndSettle();
    };

Reach confirm(String key) => (t, h) async {
      await match(t, h);
      await tap(t, key);
    };

/// A verified member matched with Ravi, who wrote last and asked to share clear photos.
Harness talking(Harness h) {
  h.api
    ..vStatus = 'approved'
    ..lastMessage = {'text': 'Namaste. I liked what you wrote about your garden. Do you grow vegetables too?', 'sentAt': '2026-12-01T09:30:00Z', 'mine': false}
    ..unread = 2
    ..ladder[2] = {'open': false, 'iAgreed': false, 'theyAgreed': true};
  return h;
}

Harness approved(Harness h) => h..api.vStatus = 'approved';

/// Clear photos and the family name and phone are open.
Harness phoneOpen(Harness h) => approved(h)
  ..api.ladder[2] = {'open': true, 'iAgreed': true, 'theyAgreed': true}
  ..api.ladder[3] = {'open': true, 'iAgreed': true, 'theyAgreed': true}
  ..api.ladder[4] = {'open': false, 'iAgreed': true, 'theyAgreed': false};

final screens = <String, (Harness Function(Harness), Reach)>{
  'e1-chats': (talking, chats),
  'e1-chats-new': (approved, chats),
  'e1-chats-empty': ((h) => approved(h)..api.hasMatch = false, chats),
  'e1-chats-error': ((h) => approved(h)..api.matchListFailures = 1, chats),
  'e2-match': (talking, match),
  'e2-match-shares': (talking, scrolledTo('match-shares')),
  'e2-match-phone': (phoneOpen, scrolledTo('other-phone')),
  'e3-ladder-asked': (talking, scrolledTo('rung-2')),
  'e3-ladder-open': (phoneOpen, scrolledTo('rung-4')),
  'e3-stop-confirm': (phoneOpen, confirm('withdraw-2')),
  'e2-end-confirm': (talking, confirm('close-match')),
  'e2-block-confirm': (talking, confirm('block')),
  'e2-ended': ((h) => approved(h)..api.matchEnded = true, (t, h) async {
    h.api.matchEnded = false;
    await chats(t, h);
    h.api.matchEnded = true;
    await tap(t, 'match-m1');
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

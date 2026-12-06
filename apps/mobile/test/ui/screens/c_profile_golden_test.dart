// Slice C goldens (docs/ui/screens/C-profile.md): every profile screen, in English and Telugu, at 100% and 200%
// text, on a 412 x 915 dp phone. Update: flutter test --update-goldens test/ui/screens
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

final portrait = base64Decode(File('test/ui/screens/document_photo.b64').readAsStringSync());

Future<void> tap(WidgetTester t, String key) async {
  await t.ensureVisible(find.byKey(Key(key)));
  await t.tap(find.byKey(Key(key)));
  await t.pumpAndSettle();
}

Future<void> hub(WidgetTester t, Harness h) async {
  await t.pumpWidget(h.app);
  await t.pumpAndSettle();
  await openMe(t);
  await tap(t, 'open-profile');
}

Future<void> section(WidgetTester t, Harness h, String key) async {
  await hub(t, h);
  await tap(t, key);
}

Future<void> cardStep(WidgetTester t, Harness h, int step) async {
  await section(t, h, 'section-card');
  for (var i = 0; i < step; i++) {
    await tap(t, 'card-next');
  }
}

/// Step 0 stays at the top, so one golden shows the heading, the ladder and the stepper; the others scroll to the card.
Future<void> previewAt(WidgetTester t, Harness h, int rung) async {
  await hub(t, h);
  await tap(t, 'open-preview');
  for (var i = 0; i < rung; i++) {
    final more = find.widgetWithIcon(IconButton, Icons.add); // the stepper's "One more" button
    await t.ensureVisible(more);
    await t.tap(more);
    await t.pumpAndSettle();
  }
  expect(find.byKey(const Key('preview-card')), findsOneWidget, reason: 'preview at step $rung');
  if (rung > 0) {
    await t.ensureVisible(find.byKey(const Key('preview-card')));
    await t.pumpAndSettle();
  }
}

/// Lakshmi has filled in most of her profile: the card, a line, three photos in different states.
Harness filledIn(Harness h) {
  h.api.details = {'familyName': 'Varma', 'city': 'hyderabad', 'languages': ['te', 'en'], 'community': null};
  h.api.card = {
    'marital_status': 'widowed', 'children': 2, 'children_live_with': 'with_me', 'living_arrangement': 'with_parents',
    'relocation': 'within_state', 'obligations': null, 'non_negotiables': ['no_smoking', 'vegetarian'],
  };
  h.api.oneLine = {'text': 'I love old Telugu songs and long walks.', 'status': 'approved', 'reasonCode': null};
  h.api.photos.add({'id': 'p1', 'position': 0, 'status': 'approved', 'reasonCode': null});
  return h;
}

final screens = <String, (Harness Function(Harness), Reach)>{
  'c1-hub-new': ((h) => h, hub),
  'c1-hub': ((h) => filledIn(h)..api.oneLine = {'text': null, 'status': null, 'reasonCode': null}, hub),
  'c1-hub-needs-change': ((h) => filledIn(h)..api.photos.add({'id': 'p2', 'position': 1, 'status': 'rejected', 'reasonCode': 'group_photo'}), hub),
  'c1-hub-error': ((h) => h..api.profileFailures = 1, hub),
  'c2-details': (filledIn, (t, h) => section(t, h, 'section-details')),
  'c2-city-sheet': (filledIn, (t, h) async {
    await section(t, h, 'section-details');
    await tap(t, 'city');
  }),
  'c3-card-marital': (filledIn, (t, h) => cardStep(t, h, 0)),
  'c3-card-children': (filledIn, (t, h) => cardStep(t, h, 1)),
  'c3-rung-sheet': (filledIn, (t, h) async {
    await cardStep(t, h, 1);
    await tap(t, 'rung-change');
  }),
  'c3-card-limit': (filledIn, (t, h) async {
    await cardStep(t, h, 6);
    for (final v in ['no_drinking', 'same_city', 'wants_children']) {
      await tap(t, 'opt-$v');
    }
  }),
  'c4-one-line': (filledIn, (t, h) => section(t, h, 'section-one-line')),
  'c4-one-line-rejected': ((h) => filledIn(h)..api.oneLine = {'text': 'Call me on 98765 43210', 'status': 'rejected', 'reasonCode': 'contact_details'},
      (t, h) => section(t, h, 'section-one-line')),
  'c5-photos': ((h) => filledIn(h)
    ..api.photos.add({'id': 'p2', 'position': 1, 'status': 'pending', 'reasonCode': null})
    ..api.photos.add({'id': 'p3', 'position': 2, 'status': 'rejected', 'reasonCode': 'group_photo'}), (t, h) => section(t, h, 'section-photos')),
  'c5-photo-preview': (filledIn, (t, h) async {
    h.picker.photo = portrait;
    await section(t, h, 'section-photos');
    await tap(t, 'add-photo');
    await t.runAsync(() => precacheImage(MemoryImage(portrait), t.element(find.byType(FilePreview))));
    await t.pumpAndSettle();
  }),
  'c5-delete-confirm': (filledIn, (t, h) async {
    await section(t, h, 'section-photos');
    await tap(t, 'photo-delete-p1');
  }),
  'c6-who-sees-what': (filledIn, (t, h) => section(t, h, 'section-visibility')),
  'c7-preview-0': (filledIn, (t, h) => previewAt(t, h, 0)),
  'c7-preview-2': (filledIn, (t, h) => previewAt(t, h, 2)),
  'c7-preview-4': (filledIn, (t, h) => previewAt(t, h, 4)),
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

// Every gallery component, in English and Telugu: tap targets of at least 48dp, a label on everything
// tappable, and readable text contrast. Also checks the gallery app itself switches language and text size.
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/ui/gallery/gallery.dart';

import 'harness.dart';

void main() {
  for (final entry in galleryEntries) {
    for (final lang in ['en', 'te']) {
      testWidgets('${entry.id} meets tap-target, label and contrast guidelines ($lang)', (tester) async {
        phone(tester, height: 3000);
        final handle = tester.ensureSemantics();
        await tester.pumpWidget(wrap(Builder(builder: (context) => entry.build(context, GallerySample(lang))), lang: lang));
        await tester.pump();
        await tester.pump(const Duration(milliseconds: 300));
        await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
        await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
        await expectLater(tester, meetsGuideline(textContrastGuideline));
        handle.dispose();
      });
    }
  }

  testWidgets('the gallery lists every component and switches language and text size', (tester) async {
    phone(tester);
    await tester.pumpWidget(const GalleryApp());
    await tester.pump();
    for (final tap in ['gallery-language', 'gallery-scale']) {
      await tester.tap(find.byKey(Key(tap)));
      await tester.pump();
    }
    for (final e in galleryEntries) {
      await tester.scrollUntilVisible(find.byKey(Key('gallery-${e.id}')), 400, scrollable: find.byType(Scrollable).first);
      await tester.pump(const Duration(milliseconds: 300));
      expect(tester.takeException(), isNull, reason: e.id);
    }
  });
}

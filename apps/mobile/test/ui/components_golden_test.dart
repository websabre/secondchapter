// Golden tests: every gallery component, in English and Telugu, at 100% and 200% text (412 dp wide phone).
// Update after an intended change:  flutter test --update-goldens test/ui/components_golden_test.dart
// Files: test/ui/goldens/<component>.<lang>.<100|200>.png
@Tags(['golden'])
library;

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/ui/gallery/gallery.dart';

import 'harness.dart';

void main() {
  for (final entry in galleryEntries) {
    for (final lang in ['en', 'te']) {
      for (final scale in [1.0, 2.0]) {
        final pct = (scale * 100).round();
        testWidgets('${entry.id} ($lang, $pct% text)', (tester) async {
          phone(tester, height: 5000);
          final boundary = GlobalKey();
          await tester.pumpWidget(wrap(
            Builder(builder: (context) => entry.build(context, GallerySample(lang))),
            lang: lang,
            scale: scale,
            boundary: boundary,
          ));
          // Two frames rather than pumpAndSettle: the busy spinner never settles.
          await tester.pump();
          await tester.pump(const Duration(milliseconds: 300));
          expect(tester.takeException(), isNull);
          await expectLater(find.byKey(boundary), matchesGoldenFile('goldens/${entry.id}.$lang.$pct.png'));
        });
      }
    }
  }
}

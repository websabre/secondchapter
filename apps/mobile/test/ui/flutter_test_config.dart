// Applies to every test under test/ui: the design system's real fonts, and golden comparison rules.
import 'dart:async';
import 'dart:io';

import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

Future<void> testExecutable(FutureOr<void> Function() testMain) async {
  TestWidgetsFlutterBinding.ensureInitialized();
  await loadAppFonts();
  final base = goldenFileComparator;
  if (base is LocalFileComparator) {
    // Goldens are made on macOS. Other systems (Linux CI) rasterise text slightly differently, so there the
    // goldens still render every component at 100% and 200% (and fail on overflow or exceptions), but the
    // pixel comparison is skipped. On macOS the comparison is exact: a tolerance hid a changed icon.
    if (!Platform.isMacOS) goldenFileComparator = _RenderOnlyComparator(base.basedir);
  }
  await testMain();
}

/// Loads Noto Sans, Noto Sans Telugu and the Material icons, so goldens show real text instead of boxes.
Future<void> loadAppFonts() async {
  Future<void> family(String name, List<String> files) async {
    final loader = FontLoader(name);
    for (final f in files) {
      loader.addFont(Future.value(ByteData.sublistView(File(f).readAsBytesSync())));
    }
    await loader.load();
  }

  await family('NotoSans', ['assets/fonts/NotoSans-Regular.ttf', 'assets/fonts/NotoSans-SemiBold.ttf']);
  await family('NotoSansTelugu', ['assets/fonts/NotoSansTelugu-Regular.ttf', 'assets/fonts/NotoSansTelugu-SemiBold.ttf']);
  final flutterRoot = Platform.environment['FLUTTER_ROOT'] ?? '/opt/homebrew/share/flutter';
  final icons = File('$flutterRoot/bin/cache/artifacts/material_fonts/MaterialIcons-Regular.otf');
  if (icons.existsSync()) await family('MaterialIcons', [icons.path]);
}

class _RenderOnlyComparator extends LocalFileComparator {
  _RenderOnlyComparator(Uri basedir) : super(basedir.resolve('placeholder_test.dart'));

  @override
  Future<bool> compare(Uint8List imageBytes, Uri golden) async => true;

  @override
  Future<void> update(Uri golden, Uint8List imageBytes) async {}
}

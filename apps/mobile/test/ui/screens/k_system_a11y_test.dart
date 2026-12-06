// Slice K accessibility: no internet, not answering, maintenance, please update and please sign in again meet Android's tap-target, label and contrast guidelines.
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/services/secure_window.dart';

import '../../support/fake_api.dart';
import 'k_system_golden_test.dart' show screens;

void main() {
  setUp(() {
    TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger.setMockMethodCallHandler(SecureScreen.channel, (_) async => null);
  });

  for (final MapEntry(key: name, value: (setup, reach)) in screens.entries) {
    testWidgets('$name meets the accessibility guidelines', (tester) async {
      tester.view.physicalSize = const Size(412, 915); // the same phone as the goldens
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.reset);
      final handle = tester.ensureSemantics();
      await reach(tester, setup(Harness.onboarded()));
      await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
      await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
      await expectLater(tester, meetsGuideline(textContrastGuideline));
      handle.dispose();
    });
  }
}

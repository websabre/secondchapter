// Slice E accessibility: the Chats tab, a match, the ladder and its confirmations meets Android's tap-target, label and contrast guidelines.
import 'package:flutter_test/flutter_test.dart';
import 'package:second_chapter/services/secure_window.dart';

import '../../support/fake_api.dart';
import 'e_matches_golden_test.dart' show screens;

void main() {
  setUp(() {
    TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger.setMockMethodCallHandler(SecureScreen.channel, (_) async => null);
  });

  for (final MapEntry(key: name, value: (setup, reach)) in screens.entries) {
    testWidgets('$name meets the accessibility guidelines', (tester) async {
      final handle = tester.ensureSemantics();
      await reach(tester, setup(Harness.onboarded()));
      await expectLater(tester, meetsGuideline(androidTapTargetGuideline));
      await expectLater(tester, meetsGuideline(labeledTapTargetGuideline));
      await expectLater(tester, meetsGuideline(textContrastGuideline));
      handle.dispose();
    });
  }
}

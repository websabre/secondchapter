import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/services/secure_window.dart';

import 'support/fake_api.dart';

/// Checkpoint 1, decision 9: test-mode copy ("Test mode", "Simulate") must never appear in a release build.
/// These tests guard the code; tool/check_release_copy.sh checks the built app itself.
void main() {
  setUp(() {
    TestDefaultBinaryMessengerBinding.instance.defaultBinaryMessenger.setMockMethodCallHandler(SecureScreen.channel, (_) async => null);
  });

  for (final lang in ['en', 'te']) {
    testWidgets('a production build never shows test mode, even if the server reports the fake provider ($lang)', (tester) async {
      final h = Harness.onboarded(environment: 'production')
        ..settings.lang = lang
        ..api.hasVerificationConsent = true
        ..api.vClaim = 'divorced'
        ..api.identityProvider = 'fake';
      await tester.pumpWidget(h.app);
      await tester.pumpAndSettle();
      await openMe(tester);
      await tester.ensureVisible(find.byKey(const Key('open-verification')));
      await tester.tap(find.byKey(const Key('open-verification')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('identity-start')));
      await tester.pumpAndSettle();

      for (final words in ['Test mode', 'Simulate', 'పరీక్ష']) {
        expect(find.textContaining(words), findsNothing, reason: words);
      }
      expect(find.byKey(const Key('identity-pass')), findsNothing);
      expect(find.byKey(const Key('human-review')), findsOneWidget);
    });
  }

  test('test-mode copy is used in one file only, and that file is built only behind testToolsCompiled', () {
    final users = <String>[];
    final builders = <String>[];
    for (final f in Directory('lib').listSync(recursive: true).whereType<File>()) {
      if (!f.path.endsWith('.dart') || f.path.contains('/gen/')) continue;
      final lines = f.readAsLinesSync();
      if (lines.any((l) => l.contains('identityTest'))) users.add(f.path);
      for (var i = 0; i < lines.length; i++) {
        if (lines[i].contains('TestIdentityCheck(') && !f.path.endsWith('test_identity_check.dart')) {
          // The guard must be on the condition that builds it, a few lines above at most.
          final context = lines.sublist((i - 4).clamp(0, i), i + 1).join('\n');
          builders.add('${f.path}:${i + 1}:${context.contains('testToolsCompiled')}');
        }
      }
    }
    expect(users, ['lib/features/verification/test_identity_check.dart']);
    expect(builders, ['lib/features/verification/verification_flow.dart:${_line('TestIdentityCheck(')}:true']);
  });
}

int _line(String needle) =>
    File('lib/features/verification/verification_flow.dart').readAsLinesSync().indexWhere((l) => l.contains(needle)) + 1;

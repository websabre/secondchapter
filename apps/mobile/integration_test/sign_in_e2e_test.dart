// End to end on a device or emulator against a real API with the fake OTP sender (Development):
//   Android emulator: flutter test integration_test/sign_in_e2e_test.dart --dart-define=API_BASE_URL=http://10.0.2.2:8080
//   iOS simulator:    flutter test integration_test/sign_in_e2e_test.dart -d <simulator> --dart-define=API_BASE_URL=http://localhost:8080
// Reads the code from the API's development-only /dev/otp endpoint, as a tester would read WhatsApp.
import 'dart:convert';
import 'dart:math';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:integration_test/integration_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:second_chapter/app.dart';
import 'package:second_chapter/app_state.dart';
import 'package:second_chapter/config/app_config.dart';
import 'package:second_chapter/services/api_client.dart';
import 'package:second_chapter/services/biometric.dart';
import 'package:second_chapter/services/stores.dart';

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  testWidgets('new member signs up end to end against the API', (tester) async {
    // On a device the integration binding leaves text input to the real keyboard; let enterText type.
    tester.binding.testTextInput.register();
    addTearDown(tester.binding.testTextInput.unregister);
    final config = AppConfig.fromEnvironment();
    final phone = '9${Random().nextInt(900000000) + 100000000}';
    final session = SecureSessionStore();
    await session.writeRefreshToken(null);
    final state = AppState(
      api: ApiClient(baseUrl: config.apiBaseUrl),
      session: session,
      settings: MemorySettingsStore(lang: 'te'),
      biometric: FakeBiometricUnlock(available: false),
      config: config,
    );
    final watch = Stopwatch()..start();

    await tester.pumpWidget(SecondChapterApp(state: state));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('phone')), phone);
    // ignore: avoid_print
    print('E2E typed phone: "$phone" field: "${tester.widget<TextField>(find.byKey(const Key('phone'))).controller!.text}"');
    await tester.tap(find.byKey(const Key('send-code')));
    await tester.pumpAndSettle();

    final onScreenError = find.byKey(const Key('error'));
    if (onScreenError.evaluate().isNotEmpty) {
      fail('Sending the code failed on screen: ${tester.widget<Text>(onScreenError).data}');
    }
    final devOtp = await http.get(Uri.parse('${config.apiBaseUrl}/dev/otp?phone=$phone'));
    expect(devOtp.statusCode, 200, reason: 'dev/otp: ${devOtp.statusCode} ${devOtp.body}');
    final otp = jsonDecode(devOtp.body)['code'] as String;
    await tester.enterText(find.byKey(const Key('code')), otp);
    await tester.pumpAndSettle();
    final signedIn = watch.elapsed;

    await tester.tap(find.byKey(const Key('consent-check')));
    await tester.pump();
    await tester.tap(find.byKey(const Key('agree')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('name')), 'E2E లక్ష్మి');
    await tester.tap(find.byKey(const Key('name-next')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('gender-woman')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('dob-day')), '5');
    await tester.enterText(find.byKey(const Key('dob-month')), '3');
    await tester.enterText(find.byKey(const Key('dob-year')), '1972');
    await tester.tap(find.byKey(const Key('finish')));
    await tester.pumpAndSettle();
    watch.stop();

    expect(state.stage, Stage.home);
    // A new member lands on Suggestions, which asks for the Clear-to-Match badge first (slice D).
    expect(find.byKey(const Key('needs-badge')), findsOneWidget);
    expect(find.text('ముందు మీ బ్యాడ్జ్ పొందండి'), findsOneWidget);
    // ignore: avoid_print
    print('E2E: code accepted after ${signedIn.inMilliseconds} ms; onboarding finished after ${watch.elapsedMilliseconds} ms');
  });
}

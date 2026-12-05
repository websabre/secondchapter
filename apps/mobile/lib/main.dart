import 'package:material_ui/material_ui.dart';

import 'app.dart';
import 'app_state.dart';
import 'config/app_config.dart';
import 'services/api_client.dart';
import 'services/biometric.dart';
import 'services/stores.dart';

void main() {
  // TODO(M6): Sentry for Flutter (EU, PII off, scrubbing) once DSNs exist; see docs/observability.md.
  final config = AppConfig.fromEnvironment();
  final state = AppState(
    api: ApiClient(baseUrl: config.apiBaseUrl),
    session: SecureSessionStore(),
    settings: PrefsSettingsStore(),
    drafts: SecureOnboardingDraftStore(),
    biometric: DeviceBiometricUnlock(),
    config: config,
  );
  runApp(SecondChapterApp(state: state));
}

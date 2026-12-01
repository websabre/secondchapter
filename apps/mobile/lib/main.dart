import 'package:material_ui/material_ui.dart';

import 'api/status_api.dart';
import 'app.dart';
import 'config/app_config.dart';

void main() {
  // TODO(M2): Sentry for Flutter (EU, PII off, scrubbing) once DSNs exist; see docs/observability.md.
  final config = AppConfig.fromEnvironment();
  runApp(SecondChapterApp(statusApi: StatusApi(baseUrl: config.apiBaseUrl)));
}

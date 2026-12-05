/// Build-time configuration, set per environment with --dart-define:
///   flutter run --dart-define=API_BASE_URL=http://10.0.2.2:8080 --dart-define=APP_ENV=local
///   flutter build apk --dart-define=API_BASE_URL=https://api-staging.example --dart-define=APP_ENV=staging --dart-define=ATTESTATION_TOKEN=fake-ok
/// No secrets belong here: anything compiled into the app can be read from the APK.
class AppConfig {
  const AppConfig({required this.apiBaseUrl, required this.environment, this.attestationToken = ''});

  factory AppConfig.fromEnvironment() => const AppConfig(
        apiBaseUrl: String.fromEnvironment('API_BASE_URL', defaultValue: 'http://10.0.2.2:8080'),
        environment: String.fromEnvironment('APP_ENV', defaultValue: 'local'),
        // TODO(owner): replace with a Play Integrity token per request once the Google Cloud project exists.
        // Staging uses the API's "fake" attestation mode, which accepts "fake-ok".
        attestationToken: String.fromEnvironment('ATTESTATION_TOKEN', defaultValue: ''),
      );

  /// Base URL of the public API, without a trailing slash.
  final String apiBaseUrl;

  /// local, staging or production.
  final String environment;

  final String attestationToken;

  /// Whether test-only screens may show. Production never; see also `testToolsCompiled`.
  bool get allowsTestTools => environment != 'production';
}

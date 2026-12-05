/// Test-only screens, such as the fake identity check, are compiled in only when this is true. It is a compile-time
/// constant, so a production build (`--dart-define=APP_ENV=production`, as the release workflow uses) leaves
/// their code and copy out of the app entirely. `tool/check_release_copy.sh` checks the built app for it.
const bool testToolsCompiled = String.fromEnvironment('APP_ENV', defaultValue: 'local') != 'production';

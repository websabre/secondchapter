// Slice K (docs/ui/screens/K-system-states.md). Kept as constants so no plugin is needed to read them;
// test/system_states_test.dart fails if they drift from pubspec.yaml or the Gradle applicationId.

/// This build's version name (pubspec.yaml `version`, without the build number).
const appVersion = '1.0.0';

/// The Android application ID, for the Play Store link. TODO(owner): final ID (docs/open-questions.md).
const appPackageId = 'com.secondchapter.app';

/// The iOS bundle ID; test/system_states_test.dart checks it against the Xcode project.
const appBundleId = 'com.secondchapter.app';

/// The App Store's numeric app ID (App Store Connect, App Information, "Apple ID"), set at build time with
/// --dart-define=APP_STORE_ID. Empty until the app record exists: the update screen then says how to find the app.
const appStoreId = String.fromEnvironment('APP_STORE_ID');

/// The promo site, set at build time with --dart-define=SITE_URL (no trailing slash). TODO(owner): final domain.
const siteUrl = String.fromEnvironment('SITE_URL');

/// The privacy policy on the promo site, or null in a build without SITE_URL.
Uri? get privacyPolicyUrl => siteUrl.isEmpty ? null : Uri.parse('$siteUrl/privacy');

/// Terms of use shown with an Apple subscription (App Review guideline 3.1.2). Apple's standard licence agreement
/// unless we publish our own: --dart-define=TERMS_URL. TODO(owner, counsel): keep Apple's or publish ours.
const termsOfUseUrl = String.fromEnvironment('TERMS_URL', defaultValue: 'https://www.apple.com/legal/internet-services/itunes/dev/stdeula/');

/// True when [current] is older than [minimum]. Both are major.minor.patch; anything unreadable never blocks.
bool isOlderVersion(String current, String minimum) {
  List<int>? parts(String v) {
    final p = v.split('.');
    if (p.length != 3) return null;
    final n = p.map(int.tryParse).toList();
    return n.contains(null) ? null : n.cast<int>();
  }

  final a = parts(current), b = parts(minimum);
  if (a == null || b == null) return false;
  for (var i = 0; i < 3; i++) {
    if (a[i] != b[i]) return a[i] < b[i];
  }
  return false;
}

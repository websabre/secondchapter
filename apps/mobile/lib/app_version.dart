// Slice K (docs/ui/screens/K-system-states.md). Kept as constants so no plugin is needed to read them;
// test/system_states_test.dart fails if they drift from pubspec.yaml or the Gradle applicationId.

/// This build's version name (pubspec.yaml `version`, without the build number).
const appVersion = '1.0.0';

/// The Android application ID, for the Play Store link. TODO(owner): final ID (docs/open-questions.md).
const appPackageId = 'com.secondchapter.app';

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

import 'package:url_launcher/url_launcher.dart';

import '../app_version.dart';

/// Opens this app's Play Store listing (slice K, forced update): the Play Store app first, then the web page.
/// A seam like `PhoneDialer`, so tests replace [open].
class AppStore {
  AppStore._();

  /// Returns false when neither could be opened.
  static Future<bool> Function() open = _openListing;

  static Future<bool> _openListing() async {
    for (final uri in [
      Uri.parse('market://details?id=$appPackageId'),
      Uri.https('play.google.com', '/store/apps/details', {'id': appPackageId}),
    ]) {
      try {
        if (await launchUrl(uri, mode: LaunchMode.externalApplication)) return true;
      } on Object {
        // try the next one
      }
    }
    return false;
  }
}

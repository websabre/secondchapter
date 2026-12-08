import 'package:flutter/foundation.dart' show TargetPlatform, defaultTargetPlatform;
import 'package:url_launcher/url_launcher.dart';

import '../app_version.dart';

/// Opens this app's store listing (slice K, forced update): Play Store on Android, App Store on iPhone (slice iOS-4).
/// The store app first, then the web page. A seam like `PhoneDialer`, so tests replace [open].
class AppStore {
  AppStore._();

  /// Returns false when neither could be opened. On iPhone also when the build has no App Store ID yet.
  static Future<bool> Function() open = _openListing;

  /// Where this phone's listing is, store app first. Empty on iPhone until APP_STORE_ID is set at build time.
  static List<Uri> listing(TargetPlatform platform) => platform == TargetPlatform.iOS
      ? [
          if (appStoreId.isNotEmpty) Uri.parse('itms-apps://apps.apple.com/app/id$appStoreId'),
          if (appStoreId.isNotEmpty) Uri.https('apps.apple.com', '/app/id$appStoreId'),
        ]
      : [
          Uri.parse('market://details?id=$appPackageId'),
          Uri.https('play.google.com', '/store/apps/details', {'id': appPackageId}),
        ];

  static Future<bool> _openListing() async {
    for (final uri in listing(defaultTargetPlatform)) {
      try {
        if (await launchUrl(uri, mode: LaunchMode.externalApplication)) return true;
      } on Object {
        // try the next one
      }
    }
    return false;
  }
}

/// Opens a web page in the phone's browser (privacy policy, terms of use). Tests replace [open].
class WebLinks {
  WebLinks._();

  static Future<bool> Function(Uri uri) open = (uri) async {
    try {
      return await launchUrl(uri, mode: LaunchMode.externalApplication);
    } on Object {
      return false;
    }
  };
}

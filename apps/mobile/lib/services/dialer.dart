import 'package:url_launcher/url_launcher.dart';

/// Opens the phone's dialler with a number filled in; the member presses call themselves. Never places a call
/// (tel: opens the dialler, and the app has no CALL_PHONE permission). Returns false when no app can dial, such as
/// on a tablet without a phone app. Tests replace [open].
class PhoneDialer {
  PhoneDialer._();

  static Future<bool> Function(String number) open = _openDialer;

  static Future<bool> _openDialer(String number) async {
    final uri = Uri(scheme: 'tel', path: number);
    try {
      if (!await canLaunchUrl(uri)) return false;
      return await launchUrl(uri, mode: LaunchMode.externalApplication);
    } on Object {
      return false;
    }
  }
}

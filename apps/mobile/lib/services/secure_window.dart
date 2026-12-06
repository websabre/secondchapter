import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

/// Protects the screen while this widget is on it. Wrap every screen that shows or captures documents, selfies or
/// photos.
/// - Android: FLAG_SECURE (no screenshots, no screen recording, hidden in recent apps).
/// - iOS (ios/Runner/AppDelegate.swift): hidden in the app switcher and covered while the screen is recorded or
///   mirrored. iOS has no public way to block a screenshot.
class SecureScreen extends StatefulWidget {
  const SecureScreen({super.key, required this.child});

  static const channel = MethodChannel('second_chapter/secure');

  final Widget child;

  @override
  State<SecureScreen> createState() => _SecureScreenState();
}

class _SecureScreenState extends State<SecureScreen> {
  @override
  void initState() {
    super.initState();
    _set(true);
  }

  @override
  void dispose() {
    _set(false);
    super.dispose();
  }

  Future<void> _set(bool secure) async {
    try {
      await SecureScreen.channel.invokeMethod<void>('setSecure', {'secure': secure});
    } on MissingPluginException {
      // No platform side (widget tests): nothing to do.
    } on PlatformException {
      // Never block the member because the flag could not be set.
    }
  }

  @override
  Widget build(BuildContext context) => widget.child;
}

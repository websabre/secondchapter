import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

/// Turns on Android's FLAG_SECURE while this widget is on screen (no screenshots, no screen recording,
/// hidden in recent apps). Wrap every screen that shows or captures documents, selfies or photos.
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
      // Not Android (tests, future iOS): nothing to do.
    } on PlatformException {
      // Never block the member because the flag could not be set.
    }
  }

  @override
  Widget build(BuildContext context) => widget.child;
}

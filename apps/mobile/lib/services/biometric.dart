import 'package:local_auth/local_auth.dart';

/// Unlock after the first sign-in with fingerprint, face or the phone's screen lock (FR-01).
abstract class BiometricUnlock {
  Future<bool> isAvailable();
  Future<bool> unlock(String reason);
}

class DeviceBiometricUnlock implements BiometricUnlock {
  final _auth = LocalAuthentication();

  @override
  Future<bool> isAvailable() async {
    try {
      return await _auth.isDeviceSupported();
    } on Exception {
      return false;
    }
  }

  @override
  Future<bool> unlock(String reason) async {
    try {
      // biometricOnly: false lets people without a fingerprint use their screen lock PIN instead.
      return await _auth.authenticate(localizedReason: reason, biometricOnly: false);
    } on Exception {
      return false;
    }
  }
}

class FakeBiometricUnlock implements BiometricUnlock {
  FakeBiometricUnlock({this.available = true, this.succeeds = true});

  bool available;
  bool succeeds;
  int prompts = 0;

  @override
  Future<bool> isAvailable() async => available;

  @override
  Future<bool> unlock(String reason) async {
    // The real plugin asserts a non-empty reason (the system prompt's text); fail the same way in tests.
    if (reason.isEmpty) throw ArgumentError.value(reason, 'reason', 'must not be empty');
    prompts++;
    return succeeds;
  }
}

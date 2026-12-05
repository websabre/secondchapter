import 'dart:convert';
import 'dart:math';

import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:shared_preferences/shared_preferences.dart';

/// Secrets: the refresh token and the install's device id. Android Keystore-backed storage.
abstract class SessionStore {
  Future<String?> readRefreshToken();
  Future<void> writeRefreshToken(String? token);
  Future<String> deviceId();
}

class SecureSessionStore implements SessionStore {
  // Excluded from Android cloud backup by allowBackup=false in the manifest.
  final _storage = const FlutterSecureStorage();

  @override
  Future<String?> readRefreshToken() => _storage.read(key: 'refresh_token');

  @override
  Future<void> writeRefreshToken(String? token) =>
      token == null ? _storage.delete(key: 'refresh_token') : _storage.write(key: 'refresh_token', value: token);

  @override
  Future<String> deviceId() async {
    final existing = await _storage.read(key: 'device_id');
    if (existing != null) return existing;
    final id = newUuidV4();
    await _storage.write(key: 'device_id', value: id);
    return id;
  }
}

/// Plain preferences: chosen language, the biometric opt-in, and whether the opt-in was offered.
abstract class SettingsStore {
  Future<String?> language();
  Future<void> setLanguage(String code);
  Future<bool> biometricEnabled();
  Future<void> setBiometricEnabled(bool value);
  Future<bool> biometricOffered();
  Future<void> setBiometricOffered(bool value);
}

/// Onboarding answers not yet sent (name, gender, date of birth and the step), so a member can close the app
/// and come back where they left off (UI decision 6). Personal data, so it lives in encrypted storage on the
/// phone only, and is deleted when the identity is saved, on sign-out, on the under-18 block and on deletion.
abstract class OnboardingDraftStore {
  Future<Map<String, String>> read();
  Future<void> write(Map<String, String> draft);
  Future<void> clear();
}

class SecureOnboardingDraftStore implements OnboardingDraftStore {
  final _storage = const FlutterSecureStorage();
  static const _key = 'onboarding_draft';

  @override
  Future<Map<String, String>> read() async {
    final raw = await _storage.read(key: _key);
    if (raw == null) return {};
    try {
      return (jsonDecode(raw) as Map<String, dynamic>).map((k, v) => MapEntry(k, '$v'));
    } on FormatException {
      return {};
    }
  }

  @override
  Future<void> write(Map<String, String> draft) => _storage.write(key: _key, value: jsonEncode(draft));

  @override
  Future<void> clear() => _storage.delete(key: _key);
}

class PrefsSettingsStore implements SettingsStore {
  Future<SharedPreferences> get _prefs => SharedPreferences.getInstance();

  @override
  Future<String?> language() async => (await _prefs).getString('language');

  @override
  Future<void> setLanguage(String code) async => (await _prefs).setString('language', code);

  @override
  Future<bool> biometricEnabled() async => (await _prefs).getBool('biometric') ?? false;

  @override
  Future<void> setBiometricEnabled(bool value) async => (await _prefs).setBool('biometric', value);

  @override
  Future<bool> biometricOffered() async => (await _prefs).getBool('biometric_offered') ?? false;

  @override
  Future<void> setBiometricOffered(bool value) async => (await _prefs).setBool('biometric_offered', value);
}

String newUuidV4() {
  final r = Random.secure();
  final b = List<int>.generate(16, (_) => r.nextInt(256));
  b[6] = (b[6] & 0x0f) | 0x40;
  b[8] = (b[8] & 0x3f) | 0x80;
  String hex(int from, int to) => b.sublist(from, to).map((x) => x.toRadixString(16).padLeft(2, '0')).join();
  return '${hex(0, 4)}-${hex(4, 6)}-${hex(6, 8)}-${hex(8, 10)}-${hex(10, 16)}';
}

/// In-memory stores for tests.
class MemorySessionStore implements SessionStore {
  String? refresh;
  final String id = newUuidV4();

  @override
  Future<String?> readRefreshToken() async => refresh;

  @override
  Future<void> writeRefreshToken(String? token) async => refresh = token;

  @override
  Future<String> deviceId() async => id;
}

class MemorySettingsStore implements SettingsStore {
  MemorySettingsStore({this.lang, this.biometric = false, this.offered = false});

  String? lang;
  bool biometric;
  bool offered;

  @override
  Future<String?> language() async => lang;

  @override
  Future<void> setLanguage(String code) async => lang = code;

  @override
  Future<bool> biometricEnabled() async => biometric;

  @override
  Future<void> setBiometricEnabled(bool value) async => biometric = value;

  @override
  Future<bool> biometricOffered() async => offered;

  @override
  Future<void> setBiometricOffered(bool value) async => offered = value;
}

class MemoryOnboardingDraftStore implements OnboardingDraftStore {
  Map<String, String> value = {};

  @override
  Future<Map<String, String>> read() async => Map.of(value);

  @override
  Future<void> write(Map<String, String> draft) async => value = Map.of(draft);

  @override
  Future<void> clear() async => value = {};
}

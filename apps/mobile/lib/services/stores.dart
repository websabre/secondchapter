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

/// Plain preferences: chosen language and the biometric opt-in.
abstract class SettingsStore {
  Future<String?> language();
  Future<void> setLanguage(String code);
  Future<bool> biometricEnabled();
  Future<void> setBiometricEnabled(bool value);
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
  MemorySettingsStore({this.lang, this.biometric = false});

  String? lang;
  bool biometric;

  @override
  Future<String?> language() async => lang;

  @override
  Future<void> setLanguage(String code) async => lang = code;

  @override
  Future<bool> biometricEnabled() async => biometric;

  @override
  Future<void> setBiometricEnabled(bool value) async => biometric = value;
}

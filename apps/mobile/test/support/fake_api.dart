import 'dart:convert';

import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:second_chapter/app.dart';
import 'package:second_chapter/app_state.dart';
import 'package:second_chapter/config/app_config.dart';
import 'package:second_chapter/services/api_client.dart';
import 'package:second_chapter/services/biometric.dart';
import 'package:second_chapter/services/stores.dart';

/// An in-memory stand-in for the API, following the server's contract and error codes.
class FakeApi {
  String code = '123456';
  int attemptsLeft = 5;
  bool needsConsent = true;
  bool needsIdentity = true;
  String? name;
  String language = 'en';
  bool whatsappFails = false;
  int resendAfter = 30;
  final requests = <String>[];
  String? lastIdentityDob;
  bool deleted = false;
  bool loggedOut = false;

  Map<String, dynamic> me() => {
        'id': 'm-1',
        'phone': '••••3210',
        'language': language,
        'status': 'active',
        'createdAt': '2026-12-02T00:00:00Z',
        'identity': {'name': name, 'gender': null, 'dateOfBirth': null},
        'onboarding': {'needsConsent': needsConsent, 'needsIdentity': needsIdentity, 'accountConsentVersion': 1},
      };

  Map<String, dynamic> tokens() => {
        'accessToken': 'access-${requests.length}',
        'accessTokenExpiresAt': '2026-12-02T00:15:00Z',
        'refreshToken': 'refresh-${requests.length}',
        'refreshTokenExpiresAt': '2027-01-01T00:00:00Z',
      };

  http.Response _json(int status, Object body) => http.Response(jsonEncode(body), status, headers: {'content-type': 'application/json'});

  http.Response _problem(int status, String code, [Map<String, dynamic> extra = const {}]) =>
      _json(status, {'status': status, 'code': code, ...extra});

  late final client = MockClient((request) async {
    final route = '${request.method} ${request.url.path}';
    requests.add(route);
    final body = request.body.isEmpty ? <String, dynamic>{} : jsonDecode(request.body) as Map<String, dynamic>;
    switch (route) {
      case 'POST /v1/auth/otp/request':
        final digits = (body['phone'] as String).replaceAll(RegExp(r'\D'), '');
        if (digits.length < 10) return _problem(400, 'invalid_phone');
        if (body['channel'] == 'whatsapp' && whatsappFails) return _problem(503, 'send_failed', {'fallbackChannel': 'sms'});
        return _json(202, {
          'channel': body['channel'],
          'resendAfterSeconds': resendAfter,
          'expiresInSeconds': 300,
          'fallbackChannel': body['channel'] == 'whatsapp' ? 'sms' : null,
          'maskedPhone': '••••${digits.substring(digits.length - 4)}',
        });
      case 'POST /v1/auth/otp/verify':
        if (body['code'] != code) {
          attemptsLeft--;
          return _problem(400, 'code_invalid', {'attemptsLeft': attemptsLeft});
        }
        return _json(200, {'tokens': tokens(), 'memberId': 'm-1', 'isNewMember': true, 'onboarding': me()['onboarding']});
      case 'POST /v1/auth/refresh':
        return deleted || loggedOut ? _problem(401, 'token_invalid') : _json(200, tokens());
      case 'POST /v1/auth/logout':
        loggedOut = true;
        return http.Response('', 204);
      case 'GET /v1/me':
        return _json(200, me());
      case 'GET /v1/consents/account':
        return _json(200, {
          'purpose': 'account',
          'version': 1,
          'text': {'en': 'I am 18 or older. I agree.', 'te': 'నాకు 18 ఏళ్లు. నేను అంగీకరిస్తున్నాను.'},
        });
      case 'POST /v1/me/consents':
        needsConsent = false;
        return _json(200, me());
      case 'PUT /v1/me/identity':
        lastIdentityDob = body['dateOfBirth'] as String;
        if (DateTime.parse(lastIdentityDob!).isAfter(DateTime.now().subtract(const Duration(days: 18 * 365 + 5)))) {
          deleted = true;
          return _problem(403, 'underage');
        }
        name = body['name'] as String;
        needsIdentity = false;
        return _json(200, me());
      case 'PUT /v1/me/language':
        language = body['language'] as String;
        return _json(200, me());
      case 'DELETE /v1/me':
        deleted = true;
        return _json(202, {'status': 'pending_deletion', 'completesBy': '2026-12-03T00:00:00Z'});
    }
    return http.Response('', 404);
  });
}

class Harness {
  Harness({String? language = 'en', bool biometric = false, String? refreshToken, bool biometricAvailable = true})
      : settings = MemorySettingsStore(lang: language, biometric: biometric),
        session = MemorySessionStore()..refresh = refreshToken,
        bio = FakeBiometricUnlock(available: biometricAvailable);

  final api = FakeApi();
  final MemorySettingsStore settings;
  final MemorySessionStore session;
  final FakeBiometricUnlock bio;

  late final state = AppState(
    api: ApiClient(baseUrl: 'http://api.test', client: api.client),
    session: session,
    settings: settings,
    biometric: bio,
    config: const AppConfig(apiBaseUrl: 'http://api.test', environment: 'test', attestationToken: 'fake-ok'),
  );

  SecondChapterApp get app => SecondChapterApp(state: state);
}

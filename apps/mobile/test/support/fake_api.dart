import 'dart:convert';

import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:second_chapter/app.dart';
import 'package:second_chapter/app_state.dart';
import 'package:second_chapter/config/app_config.dart';
import 'package:second_chapter/services/api_client.dart';
import 'package:second_chapter/services/biometric.dart';
import 'package:second_chapter/services/document_picker.dart';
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

  // Verification (M3)
  bool verificationAvailable = true;
  bool hasVerificationConsent = false;
  String vStatus = 'not_started';
  String? vClaim;
  String identityCheck = 'not_started';
  int identityAttemptsLeft = 3;
  final uploadedKinds = <String>[];
  String? reasonCode;
  String? reviewerMessage;
  String? appealNote;

  // Profile (M4)
  Map<String, dynamic> details = {'familyName': null, 'city': null, 'languages': <String>[], 'community': null};
  Map<String, Object?> card = {};
  Map<String, dynamic> oneLine = {'text': null, 'status': null, 'reasonCode': null};
  Map<String, int> rungs = {
    'marital_status': 0, 'children': 0, 'children_live_with': 4, 'living_arrangement': 4,
    'obligations': 4, 'relocation': 0, 'non_negotiables': 4, 'one_line': 0,
  };
  final photos = <Map<String, dynamic>>[];
  Map<String, Object?>? lastCardSaved;

  List<String> get missing => [
        if (details['city'] == null) 'details',
        for (final f in ['marital_status', 'children', 'living_arrangement', 'relocation']) if (card[f] == null) f,
      ];

  Map<String, dynamic> profile() => {
        ...details,
        'fullCard': {
          'fields': [
            for (final e in card.entries)
              if (e.value != null) {'field': e.key, 'value': e.value is List ? null : '${e.value}', 'values': e.value is List ? e.value : null},
          ],
        },
        'oneLine': oneLine,
        'rungs': rungs,
        'photos': photos,
        'missing': missing,
        'complete': missing.isEmpty,
      };

  String get requiredDocument => vClaim == 'widowed' ? 'death_certificate' : 'decree';

  Map<String, dynamic> verification() => {
        'available': verificationAvailable,
        'status': vStatus,
        'claim': vClaim,
        'requiredDocument': requiredDocument,
        'identityCheck': identityCheck,
        'identityAttemptsLeft': identityAttemptsLeft,
        'documents': [for (final k in uploadedKinds.toSet()) {'id': 'd-$k', 'kind': k, 'uploadedAt': '2026-12-02T00:00:00Z'}],
        'reasonCode': reasonCode,
        'message': reviewerMessage,
        'canSubmit': (identityCheck == 'passed' || identityCheck == 'human_review') && uploadedKinds.contains(requiredDocument),
        'canAppeal': vStatus == 'rejected',
        'clearToMatch': vStatus == 'approved',
      };

  Map<String, dynamic> me() => {
        'id': 'm-1',
        'phone': '••••3210',
        'language': language,
        'status': 'active',
        'createdAt': '2026-12-02T00:00:00Z',
        'identity': {'name': name, 'gender': null, 'dateOfBirth': null},
        'onboarding': {'needsConsent': needsConsent, 'needsIdentity': needsIdentity, 'accountConsentVersion': 1},
        'verification': {'status': vStatus, 'clearToMatch': vStatus == 'approved', 'hasVerificationConsent': hasVerificationConsent},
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
    if (route == 'POST /v1/me/profile/photos') {
      photos.add({'id': 'p${photos.length + 1}', 'position': photos.length, 'status': 'pending', 'reasonCode': null});
      return _json(200, profile());
    }
    if (request.method == 'DELETE' && request.url.path.startsWith('/v1/me/profile/photos/')) {
      photos.removeWhere((p) => p['id'] == request.url.pathSegments.last);
      return _json(200, profile());
    }
    if (request.method == 'POST' && request.url.path.endsWith('/appeal') && request.url.path.startsWith('/v1/me/profile/photos/')) {
      final id = request.url.pathSegments[request.url.pathSegments.length - 2];
      photos.firstWhere((p) => p['id'] == id)['status'] = 'appealed';
      return _json(200, profile());
    }
    if (route == 'POST /v1/verification/documents') {
      final kind = RegExp(r'name="kind"\r\n\r\n(\w+)').firstMatch(utf8.decode(request.bodyBytes, allowMalformed: true))?.group(1);
      uploadedKinds.add(kind!);
      return _json(200, verification());
    }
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
        if (body['purpose'] == 'verification') {
          hasVerificationConsent = true;
        } else {
          needsConsent = false;
        }
        return _json(200, me());
      case 'GET /v1/consents/verification':
        return _json(200, {'purpose': 'verification', 'version': 1, 'text': {'en': 'Your document is deleted after review.', 'te': 'పరిశీలన తర్వాత పత్రం తొలగించబడుతుంది.'}});
      case 'GET /v1/cities':
        return _json(200, [
          {'code': 'hyderabad', 'name': 'Hyderabad', 'state': 'TS'},
          {'code': 'visakhapatnam', 'name': 'Visakhapatnam', 'state': 'AP'},
        ]);
      case 'GET /v1/me/profile':
        return _json(200, profile());
      case 'PUT /v1/me/profile/details':
        details = {'familyName': body['familyName'], 'city': body['city'], 'languages': body['languages'], 'community': body['community']};
        return _json(200, profile());
      case 'PUT /v1/me/profile/chapter-card':
        lastCardSaved = Map.of(body);
        card = {
          'marital_status': body['maritalStatus'], 'children': body['children'], 'children_live_with': body['childrenLiveWith'],
          'living_arrangement': body['livingArrangement'], 'relocation': body['relocation'], 'obligations': body['obligations'],
          'non_negotiables': body['nonNegotiables'],
        };
        return _json(200, profile());
      case 'PUT /v1/me/profile/one-line':
        final text = body['text'] as String;
        final contact = RegExp(r'\d{10}|@').hasMatch(text);
        oneLine = {'text': text, 'status': contact ? 'rejected' : 'approved', 'reasonCode': contact ? 'contact_details' : null};
        return _json(200, profile());
      case 'POST /v1/me/profile/one-line/appeal':
        oneLine['status'] = 'appealed';
        return _json(200, profile());
      case 'PUT /v1/me/profile/visibility':
        body.forEach((k, v) => rungs[k] = v as int);
        return _json(200, profile());
      case 'GET /v1/verification':
        return _json(200, verification());
      case 'POST /v1/verification/start':
        vClaim = body['claim'] as String;
        return _json(200, verification());
      case 'POST /v1/verification/identity/session':
        return _json(200, {'sessionId': 'fake_1', 'provider': 'fake'});
      case 'POST /v1/verification/identity/complete':
        identityAttemptsLeft--;
        identityCheck = body['fakeOutcome'] == 'fail' ? 'failed' : 'passed';
        return _json(200, verification());
      case 'POST /v1/verification/identity/human-review':
        identityCheck = 'human_review';
        return _json(200, verification());
      case 'POST /v1/verification/submit':
        vStatus = 'submitted';
        return _json(200, verification());
      case 'POST /v1/verification/appeal':
        appealNote = body['note'] as String?;
        vStatus = 'appealed';
        return _json(200, verification());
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
  final picker = FakeDocumentPicker();

  late final state = AppState(
    api: ApiClient(baseUrl: 'http://api.test', client: api.client),
    session: session,
    settings: settings,
    biometric: bio,
    config: const AppConfig(apiBaseUrl: 'http://api.test', environment: 'test', attestationToken: 'fake-ok'),
    picker: picker,
  );

  /// A signed-in, onboarded member landing on Home.
  static Harness onboarded() => Harness(refreshToken: 'r')
    ..api.needsConsent = false
    ..api.needsIdentity = false
    ..api.name = 'Lakshmi';

  SecondChapterApp get app => SecondChapterApp(state: state);
}

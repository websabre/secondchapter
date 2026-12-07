import 'dart:async';
import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart' show Key;

import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:second_chapter/app.dart';
import 'package:second_chapter/app_state.dart';
import 'package:second_chapter/config/app_config.dart';
import 'package:second_chapter/services/api_client.dart';
import 'package:second_chapter/services/apple_purchases.dart';
import 'package:second_chapter/services/biometric.dart';
import 'package:second_chapter/services/document_picker.dart';
import 'package:second_chapter/services/payments.dart';
import 'package:second_chapter/services/realtime.dart';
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
  int consentTextFailures = 0;

  // Slice K: GET /v1/status. 0 means the phone has no network for it.
  int statusCode = 200;
  String? minAppVersion;
  bool maintenance = false;
  String? maintenanceUntil;
  int statusCalls = 0;

  /// When set, POST /v1/auth/refresh answers with this status (0: no network) and [refreshErrorCode].
  int? refreshFailStatus;
  String refreshErrorCode = 'token_invalid';

  /// The identity provider the server reports: `fake` on local and staging, a real name in production.
  String identityProvider = 'fake';

  /// The next N `GET /v1/verification` calls fail with 503.
  int verificationFailures = 0;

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

  /// The next N `GET /v1/me/profile` calls fail with 503.
  int profileFailures = 0;

  /// The rungs asked for on `GET /v1/me/profile/preview`, in order.
  final previewRungs = <int>[];

  /// A simplified copy of the server's ProfileProjection: what a match sees at [rung].
  Map<String, dynamic> preview(int rung) {
    bool visible(String field) => rung >= 4 || (rungs[field] ?? 4) <= rung;
    return {
      'memberId': 'me', 'firstName': name ?? '', 'age': 51,
      'city': details['city'] == null ? null : (details['city'] == 'visakhapatnam' ? 'Visakhapatnam' : 'Hyderabad'),
      'state': null, 'languages': details['languages'], 'verified': vStatus == 'approved', 'openRung': rung,
      'fields': [
        for (final e in card.entries)
          if (e.value != null && !(e.value is List && (e.value as List).isEmpty) && visible(e.key))
            {'field': e.key, 'value': e.value is List ? null : '${e.value}', 'values': e.value is List ? e.value : null},
        if (oneLine['status'] == 'approved' && visible('one_line')) {'field': 'one_line', 'value': oneLine['text'], 'values': null},
      ],
      'photos': rung < 1 ? [] : [for (final p in photos) if (p['status'] == 'approved') {'id': p['id'], 'variant': rung >= 2 ? 'clear' : 'blurred'}],
      'familyName': rung >= 3 ? details['familyName'] : null,
      'phone': rung >= 3 ? '+91 90000 00005' : null,
      'community': rung >= 4 ? details['community'] : null,
      'lastActiveAt': null, 'replyRatePercent': null,
    };
  }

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

  // Privacy (M8)
  String memberStatus = 'active';
  final consentRecords = <Map<String, dynamic>>[
    {'purpose': 'account', 'version': 1, 'language': 'en', 'text': 'I agree to the terms.', 'grantedAt': '2026-12-01T10:00:00Z', 'withdrawnAt': null},
    {'purpose': 'verification', 'version': 1, 'language': 'en', 'text': 'Check my marital status.', 'grantedAt': '2026-12-01T10:05:00Z', 'withdrawnAt': null},
  ];
  int exports = 0;

  // Feedback (M9)
  bool feedbackShow = false;
  String feedbackContext = 'general';
  final feedbackSent = <Map<String, dynamic>>[];
  int feedbackDismissed = 0;

  // Billing (M7)
  bool plansAvailable = true;
  int liveMatching = 12;
  Map<String, dynamic>? currentPlan;
  final idempotencyKeys = <String>[];
  Map<String, dynamic>? lastConfirm;
  bool confirmRejects = false;
  bool freePlusForAll = false;
  String? pilotEndsAt;
  int plansStatus = 200;
  int termsVersion = 1;
  final checkoutTermsVersions = <Object?>[];

  // Apple in-app purchase (slice iOS-3): the server's App Store product IDs, and POST /v1/billing/apple/verify.
  bool appleEnabled = true;
  final appleVerified = <Map<String, dynamic>>[];

  /// When set, /apple/verify refuses with this code ('payment_unverified' 400, 'purchase_other_account' 409).
  String? appleRejects;

  Map<String, dynamic> planScreen() {
    // As the API: free Plus carries no reply guarantee unless the member is on a plan they paid for.
    final unlocks = freePlusForAll && currentPlan == null ? ['daily_suggestions_25'] : ['daily_suggestions_25', 'reply_guarantee'];
    return {
        'available': plansAvailable,
        'liveMatchingProfiles': liveMatching,
        'plans': [
          {'code': 'plus_month', 'days': 30, 'recurring': true, 'pricePaise': 39900, 'currency': 'INR', 'unlocks': unlocks,
            'appleProductId': appleEnabled ? FakeAppStore.month : null},
          {'code': 'plus_week', 'days': 7, 'recurring': false, 'pricePaise': 9900, 'currency': 'INR', 'unlocks': unlocks,
            'appleProductId': appleEnabled ? FakeAppStore.week : null},
        ],
        'alwaysFree': ['chat_with_matches', 'likes', 'requests_tracker', 'reveal_ladder', 'daily_suggestions_10'],
        'current': currentPlan,
        'freePlusForAll': freePlusForAll,
        'pricesIncludeGst': true,
        'termsVersion': termsVersion,
        'replyGuaranteeDays': 14,
        'replyGuaranteeMinContacts': 3,
        'renewalReminderDays': 3,
        'pilotEndsAt': pilotEndsAt,
        'replyGuaranteeOnPaidPlans': true,
      };
  }

  // Matching (M5)
  final todayCards = <Map<String, dynamic>>[];
  final liked = <String>[];
  final passed = <String>[];
  bool likeMatches = false;
  /// The filter sheet's live count: a function of the unsaved filters, so tests can show it changing.
  int Function(Map<String, dynamic> f) filterPreviewCount = (f) => ((f['ageMax'] as int) - (f['ageMin'] as int)).clamp(0, 99);
  int filterPreviewStatus = 200;
  int todayFailures = 0;
  final previewBodies = <Map<String, dynamic>>[];
  Map<String, dynamic> filter = {'city': 'hyderabad', 'radiusKm': 50, 'ageMin': 30, 'ageMax': 50, 'languages': <String>[], 'children': 'any', 'community': null, 'citiesInRange': ['hyderabad']};
  final receivedRequests = <Map<String, dynamic>>[];
  final sentRequests = <Map<String, dynamic>>[];
  final answered = <String, bool>{};
  final ladder = <int, Map<String, bool>>{1: {'open': true, 'iAgreed': true, 'theyAgreed': true}, 2: {'open': false, 'iAgreed': false, 'theyAgreed': false}, 3: {'open': false, 'iAgreed': false, 'theyAgreed': false}, 4: {'open': false, 'iAgreed': false, 'theyAgreed': false}};
  final blocked = <String>[];

  static Map<String, dynamic> profileCard(String id, String name, {int rung = 0, String? phone}) => {
        'memberId': id, 'firstName': name, 'age': 44, 'city': 'Hyderabad', 'state': 'TS', 'languages': ['te'], 'verified': true, 'openRung': rung,
        'fields': [
          {'field': 'marital_status', 'value': 'widowed', 'values': null},
          {'field': 'children', 'value': '2', 'values': null},
          {'field': 'one_line', 'value': 'Loves music.', 'values': null},
        ],
        'photos': rung >= 1 ? [{'id': 'ph1', 'variant': rung >= 2 ? 'clear' : 'blurred'}] : [],
        'familyName': rung >= 3 ? 'Varma' : null, 'phone': rung >= 3 ? phone ?? '+91 98765 43210' : null, 'community': null,
        'lastActiveAt': DateTime.now().toUtc().subtract(const Duration(days: 3)).toIso8601String(), 'replyRatePercent': 80,
      };

  int get openRung => ladder.entries.where((e) => e.value['open']!).map((e) => e.key).fold(0, (a, b) => a > b ? a : b);

  Map<String, dynamic> matchDetail() => {
        'id': 'm1', 'state': matchEnded ? 'closed' : 'mutual', 'openRung': openRung,
        'ladder': [for (final e in ladder.entries) {'rung': e.key, ...e.value}],
        'other': matchEnded ? null : profileCard('u2', 'Ravi', rung: openRung),
      };

  // The Chats list (slice E): the match's newest message and unread count, an empty list, a failure, an ended match.
  bool hasMatch = true;
  Map<String, dynamic>? lastMessage;
  int unread = 0;
  int matchListFailures = 0;

  /// Slice F: the requests list fails this many times; pages of this size; answering returns 409 invalid_state.
  int requestListFailures = 0;
  int requestPageSize = 25;
  bool requestAlreadyAnswered = false;
  final requestPagesAsked = <int>[];

  /// When answering records `respondedAt`; null means now. Goldens fix it so the pixels don't change daily.
  String? answerTime;
  bool matchEnded = false;

  // Chat, notifications, safety, support (M6)
  final messages = <Map<String, dynamic>>[];

  /// Slice G: sends fail offline this many times; every clientKey sent; the match ended; the list fails;
  /// messages returned only when `before` is given; and every `before` asked.
  int sendOffline = 0;

  /// Slice H: a full export, shaped like the API's DataExport.
  Map<String, dynamic>? exportPayload;
  final sentClientKeys = <String>[];
  bool chatEnded = false;
  int messageListFailures = 0;
  final olderMessages = <Map<String, dynamic>>[];
  final beforeAsked = <String>[];

  /// The `sentAt` given to a sent message; null means now. Goldens fix it.
  String? messageTime;

  /// How long a send takes, so a test can see Sending….
  Duration? sendDelay;
  int seenCalls = 0;
  final notifications = <Map<String, dynamic>>[];
  final reports = <Map<String, dynamic>>[];
  Map<String, dynamic>? lastReport;
  final tickets = <Map<String, dynamic>>[];
  int reportStatus = 200;
  int reportsListStatus = 200;
  int ticketsListStatus = 200;
  int ticketOpenStatus = 200;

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
        'canAppeal': vStatus == 'rejected' && uploadedKinds.contains(requiredDocument)
            && (identityCheck != 'human_review' || (uploadedKinds.contains('id_photo') && uploadedKinds.contains('selfie'))),
        'clearToMatch': vStatus == 'approved',
      };

  /// A renewing plan bought through Apple, as the API returns it: no renewal price (Apple sets it).
  static Map<String, dynamic> applePlan({bool autoRenew = true}) => {
        'id': 's-apple', 'planCode': 'plus_month', 'status': autoRenew ? 'active' : 'cancelled', 'autoRenew': autoRenew,
        'startedAt': '2026-12-03T00:00:00Z', 'endsAt': '2027-01-02T00:00:00Z', 'nextRenewalAt': autoRenew ? '2027-01-02T00:00:00Z' : null,
        'nextRenewalPaise': null, 'store': 'app_store',
      };

  Map<String, dynamic> me() => {
        'id': 'm-1',
        'phone': '••••3210',
        'language': language,
        'status': memberStatus,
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
    final seg = request.url.pathSegments;
    switch (route) {
      case 'POST /v1/me/pause':
        memberStatus = 'paused';
        return _json(200, {'status': memberStatus});
      case 'POST /v1/me/resume':
        memberStatus = 'active';
        return _json(200, {'status': memberStatus});
      case 'GET /v1/me/consents':
        return _json(200, consentRecords);
      case 'POST /v1/me/consents/verification/withdraw':
        consentRecords[1] = {...consentRecords[1], 'withdrawnAt': '2026-12-03T09:00:00Z'};
        vStatus = 'not_started';
        return _json(200, consentRecords);
      case 'GET /v1/me/export':
        exports++;
        return _json(200, exportPayload ?? {'memberId': 'me', 'identity': {'name': name}, 'note': 'This is your data as we hold it today.'});
      case 'GET /v1/feedback/prompt':
        return _json(200, {'show': feedbackShow, 'context': feedbackContext});
      case 'POST /v1/feedback':
        feedbackSent.add(jsonDecode(request.body) as Map<String, dynamic>);
        feedbackShow = false;
        return http.Response('', 204);
      case 'POST /v1/feedback/dismiss':
        feedbackDismissed++;
        feedbackShow = false;
        return http.Response('', 204);
      case 'GET /v1/billing/plans':
        if (plansStatus != 200) return _problem(plansStatus, 'server_error');
        return _json(200, planScreen());
      case 'POST /v1/billing/checkout':
        final key = request.headers['Idempotency-Key'];
        if (key == null) return _problem(400, 'idempotency_key_required');
        if (freePlusForAll) return _problem(409, 'plus_free_now');
        if (!plansAvailable) return _problem(503, 'plans_unavailable');
        final checkoutBody = jsonDecode(request.body) as Map<String, dynamic>;
        checkoutTermsVersions.add(checkoutBody['termsVersion']);
        if (checkoutBody['termsVersion'] != termsVersion) return _problem(409, 'terms_changed');
        idempotencyKeys.add(key);
        final plan = checkoutBody['plan'] as String;
        return _json(200, {'paymentId': 'p-${idempotencyKeys.length}', 'keyId': 'rzp_test_fake', 'orderId': plan == 'plus_week' ? 'order_1' : null,
            'subscriptionId': plan == 'plus_month' ? 'sub_1' : null, 'amountPaise': plan == 'plus_week' ? 9900 : 39900, 'currency': 'INR', 'planCode': plan});
      case 'POST /v1/billing/confirm':
        lastConfirm = jsonDecode(request.body) as Map<String, dynamic>;
        if (confirmRejects) return _problem(400, 'payment_unverified');
        currentPlan = {'id': 's1', 'planCode': 'plus_month', 'status': 'active', 'autoRenew': true, 'startedAt': '2026-12-03T00:00:00Z', 'endsAt': '2027-01-02T00:00:00Z',
          'nextRenewalAt': '2027-01-02T00:00:00Z', 'nextRenewalPaise': 39900, 'store': 'razorpay'};
        return _json(200, planScreen());
      case 'POST /v1/billing/apple/verify':
        final verify = jsonDecode(request.body) as Map<String, dynamic>;
        appleVerified.add(verify);
        if (!appleEnabled) return _problem(503, 'plans_unavailable');
        if (appleRejects == 'purchase_other_account') return _problem(409, 'purchase_other_account');
        if (appleRejects != null) return _problem(400, appleRejects!);
        currentPlan = applePlan();
        return _json(200, planScreen());
      case 'POST /v1/billing/cancel':
        currentPlan = {...?currentPlan, 'status': 'cancelled', 'autoRenew': false, 'nextRenewalAt': null, 'nextRenewalPaise': null};
        return _json(200, planScreen());
    }
    if (request.method == 'POST' && seg.length == 4 && seg[1] == 'discovery' && seg[3] == 'like') {
      liked.add(seg[2]);
      return _json(200, {'status': likeMatches ? 'matched' : 'sent', 'matchId': likeMatches ? 'm1' : null});
    }
    if (request.method == 'POST' && seg.length == 4 && seg[1] == 'discovery' && seg[3] == 'pass') {
      passed.add(seg[2]);
      return http.Response('', 204);
    }
    if (request.method == 'POST' && seg.length == 4 && seg[1] == 'requests') {
      if (requestAlreadyAnswered) return _problem(409, 'invalid_state');
      answered[seg[2]] = seg[3] == 'accept';
      final r = receivedRequests.firstWhere((x) => x['id'] == seg[2]);
      r['status'] = seg[3] == 'accept' ? 'accepted' : 'declined';
      r['respondedAt'] = answerTime ?? DateTime.now().toUtc().toIso8601String();
      return _json(200, r);
    }
    if (seg.length == 5 && seg[1] == 'matches' && seg[3] == 'reveal') {
      final rung = int.parse(seg[4]);
      if (request.method == 'POST') {
        ladder[rung]!['iAgreed'] = true;
        if (ladder[rung]!['theyAgreed']!) ladder[rung]!['open'] = true;
      } else {
        for (final r in ladder.keys.where((r) => r >= rung)) {
          ladder[r] = {'open': false, 'iAgreed': false, 'theyAgreed': ladder[r]!['theyAgreed']!};
        }
      }
      return _json(200, matchDetail());
    }
    if (request.method == 'POST' && seg.length == 4 && seg[1] == 'members' && seg[3] == 'block') {
      blocked.add(seg[2]);
      return http.Response('', 204);
    }
    if (seg.length == 4 && seg[1] == 'matches' && seg[3] == 'messages') {
      if (request.method == 'GET') {
        if (messageListFailures > 0) {
          messageListFailures--;
          return _problem(503, 'unavailable');
        }
        final before = request.url.queryParameters['before'];
        if (before != null) {
          beforeAsked.add(before);
          return _json(200, olderMessages);
        }
        return _json(200, messages);
      }
      final body = jsonDecode(request.body) as Map<String, dynamic>;
      final text = body['text'] as String;
      final key = body['clientKey'] as String;
      sentClientKeys.add(key);
      if (sendDelay != null) await Future<void>.delayed(sendDelay!);
      if (sendOffline > 0) {
        sendOffline--;
        throw http.ClientException('offline');
      }
      if (chatEnded) return _problem(409, 'invalid_state');
      if (RegExp(r'@ok|@ybl').hasMatch(text)) return _problem(422, 'message_blocked', {'reason': 'payment_details'});
      final same = messages.where((x) => x['clientKey'] == key);
      if (same.isNotEmpty) return _json(200, same.first); // idempotent, like the server
      final m = {'id': 'x${messages.length}', 'senderId': 'm-1', 'mine': true, 'text': text, 'sentAt': messageTime ?? DateTime.now().toUtc().toIso8601String(), 'seenAt': null, 'status': 'sent', 'warning': null, 'clientKey': key};
      messages.insert(0, m);
      return _json(200, m);
    }
    if (seg.length == 5 && seg[1] == 'matches' && seg[4] == 'seen') {
      seenCalls++;
      return http.Response('', 204);
    }
    if (seg.length == 4 && seg[1] == 'notifications' && seg[3] == 'read') {
      notifications.firstWhere((n) => n['id'] == seg[2])['read'] = true;
      return http.Response('', 204);
    }
    if (seg.length == 4 && seg[1] == 'support' && seg[2] == 'tickets') {
      return _json(200, tickets.firstWhere((t) => t['id'] == seg[3]));
    }
    if (route.startsWith('POST /v1/support/tickets/') && seg.length == 5 && seg[4] == 'messages') {
      final t = tickets.firstWhere((t) => t['id'] == seg[3]);
      (t['messages'] as List).add({'fromStaff': false, 'body': (jsonDecode(request.body) as Map)['message'], 'at': '2026-12-02T01:00:00Z'});
      t['status'] = 'open';
      return _json(200, t);
    }
    if (route == 'GET /v1/requests') {
      if (requestListFailures > 0) {
        requestListFailures--;
        return _problem(503, 'unavailable');
      }
      final all = request.url.queryParameters['direction'] == 'sent' ? sentRequests : receivedRequests;
      final page = int.tryParse(request.url.queryParameters['page'] ?? '') ?? 1;
      requestPagesAsked.add(page);
      final items = all.skip((page - 1) * requestPageSize).take(requestPageSize).toList();
      return _json(200, {'items': items, 'page': page, 'pageSize': requestPageSize, 'total': all.length});
    }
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
      case 'GET /v1/status':
        statusCalls++;
        if (statusCode == 0) throw http.ClientException('offline');
        if (statusCode != 200) return _problem(statusCode, 'unavailable');
        return _json(200, {
          'status': 'ok', 'service': 'second-chapter-api', 'version': 'test', 'environment': 'testing',
          'serverTime': '2026-12-06T04:30:00Z', 'minAppVersion': minAppVersion, 'maintenance': maintenance,
          'maintenanceUntil': maintenanceUntil,
        });
      case 'POST /v1/auth/refresh':
        if (refreshFailStatus case final s?) {
          if (s == 0) throw http.ClientException('offline');
          return _problem(s, refreshErrorCode);
        }
        return deleted || loggedOut ? _problem(401, 'token_invalid') : _json(200, tokens());
      case 'POST /v1/auth/logout':
        loggedOut = true;
        return http.Response('', 204);
      case 'GET /v1/me':
        return _json(200, me());
      case 'GET /v1/consents/account':
        if (consentTextFailures > 0) {
          consentTextFailures--;
          return _problem(503, 'unavailable');
        }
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
      case 'GET /v1/notifications':
        return _json(200, {'items': notifications, 'page': 1, 'pageSize': 30, 'total': notifications.length});
      case 'GET /v1/notifications/unread-count':
        return _json(200, {'count': notifications.where((n) => n['read'] != true).length});
      case 'POST /v1/reports':
        if (reportStatus != 200) return _problem(reportStatus, 'server_error');
        lastReport = body;
        return _json(200, {'id': 'rep1', 'status': 'open', 'reportedFirstName': 'Ravi'});
      case 'GET /v1/reports':
        if (reportsListStatus != 200) return _problem(reportsListStatus, 'server_error');
        return _json(200, reports);
      case 'GET /v1/support/tickets':
        if (ticketsListStatus != 200) return _problem(ticketsListStatus, 'server_error');
        return _json(200, tickets);
      case 'POST /v1/support/tickets':
        if (ticketOpenStatus != 200) return _problem(ticketOpenStatus, 'server_error');
        final t = {'id': 't${tickets.length + 1}', 'number': 'SC-00104${tickets.length + 1}', 'category': body['category'], 'status': 'open',
          'createdAt': '2026-12-02T00:00:00Z', 'responseDueAt': '2026-12-03T00:00:00Z', 'responseHours': 24, 'escalated': false, 'escalatedTo': null,
          'messages': [{'fromStaff': false, 'body': body['message'], 'at': '2026-12-02T00:00:00Z'}]};
        tickets.add(t);
        return _json(200, t);
      case 'GET /v1/discovery/today':
        if (vStatus != 'approved') return _problem(403, 'verification_required');
        if (todayFailures > 0) {
          todayFailures--;
          return _problem(500, 'server_error');
        }
        return _json(200, todayCards);
      case 'GET /v1/discovery/filters':
        return _json(200, filter);
      case 'POST /v1/discovery/filters/preview':
        previewBodies.add(body);
        if (filterPreviewStatus != 200) return _problem(filterPreviewStatus, 'rate_limited');
        return _json(200, {'count': filterPreviewCount(body)});
      case 'PUT /v1/discovery/filters':
        filter = {...filter, ...body};
        return _json(200, filter);
      case 'GET /v1/matches':
        if (matchListFailures > 0) {
          matchListFailures--;
          return _problem(500, 'server_error');
        }
        final items = [
          if (hasMatch && !matchEnded)
            {'id': 'm1', 'state': 'mutual', 'openRung': openRung, 'createdAt': '2026-12-02T00:00:00Z', 'other': profileCard('u2', 'Ravi', rung: openRung),
              'theyAskedFor': [for (final e in ladder.entries) if (e.value['theyAgreed']! && !e.value['open']!) e.key], 'lastMessage': lastMessage, 'unread': unread},
        ];
        return _json(200, {'items': items, 'page': 1, 'pageSize': 25, 'total': items.length});
      case 'GET /v1/matches/m1':
        return _json(200, matchDetail());
      case 'POST /v1/matches/m1/close':
        matchEnded = true;
        return http.Response('', 204);
      case 'GET /v1/cities':
        return _json(200, [
          {'code': 'hyderabad', 'name': 'Hyderabad', 'state': 'TS'},
          {'code': 'visakhapatnam', 'name': 'Visakhapatnam', 'state': 'AP'},
        ]);
      case 'GET /v1/me/profile':
        if (profileFailures > 0) {
          profileFailures--;
          return _problem(503, 'unavailable');
        }
        return _json(200, profile());
      case 'GET /v1/me/profile/preview':
        final rung = int.parse(request.url.queryParameters['rung'] ?? '0');
        previewRungs.add(rung);
        return _json(200, preview(rung));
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
        if (verificationFailures > 0) {
          verificationFailures--;
          return _problem(503, 'unavailable');
        }
        return _json(200, verification());
      case 'POST /v1/verification/start':
        vClaim = body['claim'] as String;
        return _json(200, verification());
      case 'POST /v1/verification/identity/session':
        return _json(200, {'sessionId': 'fake_1', 'provider': identityProvider});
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
  Harness({
    String? language = 'en',
    bool biometric = false,
    String? refreshToken,
    bool biometricAvailable = true,
    bool biometricOffered = false,
    MemoryOnboardingDraftStore? drafts,
    this.environment = 'test',
    bool iphone = false,
  })  : appStore = iphone ? FakeAppStore() : null,
        settings = MemorySettingsStore(lang: language, biometric: biometric, offered: biometricOffered),
        drafts = drafts ?? MemoryOnboardingDraftStore(),
        session = MemorySessionStore()..refresh = refreshToken,
        bio = FakeBiometricUnlock(available: biometricAvailable);

  final api = FakeApi();

  /// The build's APP_ENV as the app sees it at run time; 'production' hides test-only screens.
  final String environment;
  final MemorySettingsStore settings;
  final MemorySessionStore session;
  final MemoryOnboardingDraftStore drafts;
  final FakeBiometricUnlock bio;
  final picker = FakeDocumentPicker();
  final realtime = FakeRealtime();
  final payments = FakePaymentLauncher();

  /// Apple's App Store: set on an iPhone harness, null on Android.
  final FakeAppStore? appStore;

  late final state = AppState(
    api: ApiClient(baseUrl: 'http://api.test', client: api.client),
    session: session,
    settings: settings,
    biometric: bio,
    config: AppConfig(apiBaseUrl: 'http://api.test', environment: environment, attestationToken: 'fake-ok'),
    picker: picker,
    realtime: realtime,
    payments: payments,
    appStore: appStore,
    drafts: drafts,
  );

  /// A signed-in, onboarded member landing on Home.
  static Harness onboarded({String environment = 'test', bool iphone = false}) => Harness(refreshToken: 'r', environment: environment, iphone: iphone)
    ..api.needsConsent = false
    ..api.needsIdentity = false
    ..api.name = 'Lakshmi';

  SecondChapterApp get app => SecondChapterApp(state: state);
}

/// Stands in for the Razorpay sheet: returns whatever the test sets.
class FakePaymentLauncher implements PaymentLauncher {
  PaymentResult next = const PaymentResult.success('pay_1', 'sig_1');
  final opened = <Map<String, dynamic>>[];

  @override
  Future<PaymentResult> open(Map<String, dynamic> checkout, {required String description}) async {
    opened.add(checkout);
    return next;
  }
}

/// The app opens on Suggestions (slice D, checkpoint 1 decision 1). Tests of the screens under Me go there first,
/// as a member would.
Future<void> openMe(WidgetTester tester) async {
  await tester.tap(find.byKey(const Key('nav-me')));
  await tester.pumpAndSettle();
}

/// Stands in for Apple's App Store on an iPhone harness: prices, the purchase sheet, restore and Apple's settings.
class FakeAppStore implements AppStoreBilling {
  static const month = 'com.secondchapter.app.plus.month';
  static const week = 'com.secondchapter.app.plus.week';

  /// What Apple knows: a product missing here is not on sale.
  Map<String, String> priceList = {month: '₹399.00', week: '₹99.00'};

  /// What the purchase sheet returns; by default a purchase, signed for the account token it was given.
  StorePurchaseStatus next = StorePurchaseStatus.purchased;
  final bought = <({String productId, String accountToken})>[];
  final finished = <String>[];
  List<StoreTransaction> entitlements = [];
  int managed = 0;
  final _updates = StreamController<StoreTransaction>.broadcast();

  static StoreTransaction transaction(String productId, {String id = '2000000001', String account = 'm-1'}) =>
      StoreTransaction(id: id, productId: productId, signed: 'jws.$productId.$account');

  /// A renewal or an approved Ask to Buy arriving from Apple outside a purchase.
  void emit(StoreTransaction t) => _updates.add(t);

  @override
  Future<Map<String, String>> prices(Set<String> productIds) async =>
      {for (final id in productIds) if (priceList[id] != null) id: priceList[id]!};

  @override
  Future<StorePurchase> buy(String productId, {required String accountToken}) async {
    bought.add((productId: productId, accountToken: accountToken));
    return next == StorePurchaseStatus.purchased
        ? StorePurchase(next, transaction(productId, account: accountToken))
        : StorePurchase(next);
  }

  @override
  Future<List<StoreTransaction>> restore() async => entitlements;

  @override
  Future<void> finish(StoreTransaction transaction) async => finished.add(transaction.id);

  @override
  Future<void> manageSubscriptions() async => managed++;

  @override
  Stream<StoreTransaction> get updates => _updates.stream;
}

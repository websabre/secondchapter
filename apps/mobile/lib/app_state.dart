import 'dart:async';
import 'dart:math';
import 'package:material_ui/material_ui.dart';

import 'app_version.dart';
import 'config/app_config.dart';
import 'services/api_client.dart';
import 'services/apple_purchases.dart';
import 'services/biometric.dart';
import 'services/document_picker.dart';
import 'services/payments.dart';
import 'services/realtime.dart';
import 'services/stores.dart';

/// Where the member is in the app. One task per screen; the root shows the screen for the stage.
enum Stage {
  loading, chooseLanguage, signedOut, locked, consent, identity, offerBiometric, home, underage, deleted,
  // Slice K (docs/ui/screens/K-system-states.md): app-wide states that take over the screen.
  offline, unreachable, maintenance, updateRequired, sessionExpired,
}

class Me {
  Me.fromJson(Map<String, dynamic> j)
      : id = j['id'] as String,
        phone = j['phone'] as String,
        language = j['language'] as String,
        status = j['status'] as String? ?? 'active',
        name = (j['identity'] as Map<String, dynamic>)['name'] as String?,
        needsConsent = (j['onboarding'] as Map<String, dynamic>)['needsConsent'] as bool,
        needsIdentity = (j['onboarding'] as Map<String, dynamic>)['needsIdentity'] as bool,
        accountConsentVersion = (j['onboarding'] as Map<String, dynamic>)['accountConsentVersion'] as int,
        clearToMatch = (j['verification'] as Map<String, dynamic>?)?['clearToMatch'] as bool? ?? false,
        verificationStatus = (j['verification'] as Map<String, dynamic>?)?['status'] as String? ?? 'not_started',
        hasVerificationConsent = (j['verification'] as Map<String, dynamic>?)?['hasVerificationConsent'] as bool? ?? false;

  final String id;
  final String phone;
  final String language;
  final String status;
  final String? name;
  final bool needsConsent;
  final bool needsIdentity;
  final int accountConsentVersion;
  final bool clearToMatch;
  final String verificationStatus;
  final bool hasVerificationConsent;
}

/// The member's own profile (M4), as the API reports it. Kept close to the JSON on purpose.
class MyProfile {
  MyProfile(this.json);

  final Map<String, dynamic> json;

  String? get familyName => json['familyName'] as String?;
  String? get city => json['city'] as String?;
  List<String> get languages => (json['languages'] as List<dynamic>).cast<String>();
  String? get community => json['community'] as String?;
  List<String> get missing => (json['missing'] as List<dynamic>).cast<String>();
  bool get complete => json['complete'] as bool;
  Map<String, int> get rungs => (json['rungs'] as Map<String, dynamic>).map((k, v) => MapEntry(k, v as int));
  Map<String, dynamic> get oneLine => json['oneLine'] as Map<String, dynamic>;
  List<Map<String, dynamic>> get photos => (json['photos'] as List<dynamic>).cast<Map<String, dynamic>>();

  /// The full card's fields as field → value (or list of values).
  Map<String, Object?> get fields => {
        for (final f in ((json['fullCard'] as Map<String, dynamic>)['fields'] as List<dynamic>).cast<Map<String, dynamic>>())
          f['field'] as String: f['value'] ?? f['values'],
      };
}

/// The member's Clear-to-Match verification, as the API reports it (see VerificationView on the server).
class Verification {
  Verification.fromJson(Map<String, dynamic> j)
      : available = j['available'] as bool,
        status = j['status'] as String,
        claim = j['claim'] as String?,
        requiredDocument = j['requiredDocument'] as String,
        identityCheck = j['identityCheck'] as String,
        identityAttemptsLeft = j['identityAttemptsLeft'] as int,
        documentKinds = (j['documents'] as List<dynamic>).map((d) => (d as Map<String, dynamic>)['kind'] as String).toSet(),
        reasonCode = j['reasonCode'] as String?,
        message = j['message'] as String?,
        canSubmit = j['canSubmit'] as bool,
        canAppeal = j['canAppeal'] as bool,
        clearToMatch = j['clearToMatch'] as bool;

  final bool available;
  final String status;
  final String? claim;
  final String requiredDocument;
  final String identityCheck;
  final int identityAttemptsLeft;
  final Set<String> documentKinds;
  final String? reasonCode;
  final String? message;
  final bool canSubmit;
  final bool canAppeal;
  final bool clearToMatch;

  bool get memberCanEdit => status == 'not_started' || status == 'info_requested' || status == 'revoked';
  bool get identityReady => identityCheck == 'passed' || identityCheck == 'human_review';
  bool get hasRequiredDocument => documentKinds.contains(requiredDocument);
  bool get needsHumanReviewPhotos => identityCheck == 'human_review' && !(documentKinds.contains('id_photo') && documentKinds.contains('selfie'));
}

class OtpSent {
  OtpSent.fromJson(Map<String, dynamic> j)
      : channel = j['channel'] as String,
        resendAfterSeconds = j['resendAfterSeconds'] as int,
        fallbackChannel = j['fallbackChannel'] as String?,
        maskedPhone = j['maskedPhone'] as String;

  final String channel;
  final int resendAfterSeconds;
  final String? fallbackChannel;
  final String maskedPhone;
}

class ConsentText {
  ConsentText(this.version, this.text);

  final int version;
  final Map<String, String> text;
}

/// App-wide state: language, session and onboarding. Screens call these methods and rebuild on change.
class AppState extends ChangeNotifier {
  AppState({
    required this.api,
    required this.session,
    required this.settings,
    required this.biometric,
    required this.config,
    DocumentPicker? picker,
    Realtime? realtime,
    PaymentLauncher? payments,
    AppStoreBilling? appStore,
    OnboardingDraftStore? drafts,
  })  : picker = picker ?? DeviceDocumentPicker(),
        appStore = appStore ?? StoreKitBilling.forThisPhone(),
        drafts = drafts ?? SecureOnboardingDraftStore(),
        payments = payments ?? RazorpayLauncher(),
        realtime = realtime ?? SignalRRealtime() {
    this.realtime.events.listen((e) {
      if (e.name == 'notification') {
        unreadNotifications++;
        notifyListeners();
      }
    });
    api.onUnauthorized = refreshTokens;
  }

  final ApiClient api;
  final SessionStore session;
  final SettingsStore settings;
  final BiometricUnlock biometric;
  final AppConfig config;
  final DocumentPicker picker;
  final Realtime realtime;
  final PaymentLauncher payments;

  /// Apple's App Store on iPhone (slice iOS-3); null on Android, which pays with Razorpay ([payments]).
  final AppStoreBilling? appStore;
  StreamSubscription<StoreTransaction>? _appStoreUpdates;
  final OnboardingDraftStore drafts;
  int unreadNotifications = 0;
  static final _random = Random.secure();
  Verification? verification;
  MyProfile? profile;
  List<Map<String, dynamic>> cities = [];

  Stage stage = Stage.loading;
  Locale? locale;
  Me? me;
  bool biometricEnabled = false;
  bool biometricAvailable = false;

  /// The app lock is offered once per phone, after the first code sign-in reaches Home.
  bool biometricOffered = false;
  bool _offerBiometricAtHome = false;

  String get languageCode => locale?.languageCode ?? 'en';

  /// When maintenance is expected to end, if the operator said (slice K3).
  String? maintenanceUntil;

  /// The last refresh failed for a reason that isn't a refusal (no network, server error): the session is kept.
  ApiException? _refreshProblem;
  DateTime? _lastStatusCheck;

  /// The app's own clock, replaceable in tests.
  @visibleForTesting
  DateTime Function() now = DateTime.now;

  Future<void> start() async {
    unawaited(picker.clearCopies()); // copies left by a pick the app was closed during
    final lang = await settings.language();
    if (lang != null) locale = Locale(lang); // the system states (slice K) speak the member's language too
    if (!await _checkStatus(atStart: true)) return;
    biometricEnabled = await settings.biometricEnabled();
    biometricAvailable = await biometric.isAvailable();
    biometricOffered = await settings.biometricOffered();
    if (lang == null) {
      _go(Stage.chooseLanguage);
      return;
    }
    locale = Locale(lang);
    if (await session.readRefreshToken() == null) {
      _go(Stage.signedOut);
    } else if (biometricEnabled && biometricAvailable) {
      _go(Stage.locked);
    } else {
      await _resume();
    }
  }

  Future<void> chooseLanguage(String code) async {
    await settings.setLanguage(code);
    locale = Locale(code);
    _go(Stage.signedOut);
  }

  /// FR-03: switch at any time without losing what is on screen. Screens keep their own state;
  /// only the locale changes. The server learns the choice when signed in.
  Future<void> switchLanguage(String code) async {
    await settings.setLanguage(code);
    locale = Locale(code);
    notifyListeners();
    if (me != null) {
      try {
        await api.put('/v1/me/language', {'language': code});
      } on ApiException {
        // Not important enough to interrupt the member; sent again next time.
      }
    }
  }

  Future<OtpSent> requestOtp(String phone, {String channel = 'whatsapp'}) async {
    final body = await api.post('/v1/auth/otp/request', {
      'phone': phone,
      'channel': channel,
      'deviceId': await session.deviceId(),
      'attestationToken': config.attestationToken,
      'language': languageCode,
    }, auth: false);
    return OtpSent.fromJson(body);
  }

  Future<void> verifyOtp(String phone, String code) async {
    final body = await api.post('/v1/auth/otp/verify', {
      'phone': phone,
      'code': code,
      'deviceId': await session.deviceId(),
      'language': languageCode,
    }, auth: false);
    await _useTokens(body['tokens'] as Map<String, dynamic>);
    _offerBiometricAtHome = true;
    await _loadMe();
  }

  /// Called by ApiClient on a 401. Rotates the refresh token; signs out if the server refuses.
  Future<bool> refreshTokens() async {
    final refresh = await session.readRefreshToken();
    if (refresh == null) return false;
    try {
      final body = await api.post('/v1/auth/refresh', {'refreshToken': refresh, 'deviceId': await session.deviceId()}, auth: false);
      await _useTokens(body);
      return true;
    } on ApiException catch (e) {
      if (e.isNetwork || e.status >= 500) {
        _refreshProblem = e; // keep the session: the server had a bad moment, or the phone is offline
      } else if (e.code == 'account_inactive') {
        await _signOutLocally(); // suspended or deleted: "nothing is lost" would not be true (K-8)
      } else {
        await _clearSession(); // expired, revoked, or used from another phone (K-6)
        _go(Stage.sessionExpired);
      }
      return false;
    }
  }

  /// Slice K. Reads `/v1/status` and moves to maintenance or update when the operator asks. At start, a status that
  /// can't be read shows no internet or not answering; in the foreground it changes nothing. Returns true to go on.
  Future<bool> _checkStatus({required bool atStart}) async {
    _lastStatusCheck = now();
    final Map<String, dynamic> body;
    try {
      body = await api.get('/v1/status', auth: false);
    } on ApiException catch (e) {
      if (atStart && (e.isNetwork || e.status >= 500)) {
        _go(e.isNetwork ? Stage.offline : Stage.unreachable);
        return false;
      }
      return true; // anything else never locks members out
    }
    final minimum = body['minAppVersion'] as String?;
    if (minimum != null && isOlderVersion(appVersion, minimum)) {
      _go(Stage.updateRequired); // before maintenance: updating is the one thing the member can do
      return false;
    }
    if (body['maintenance'] == true) {
      maintenanceUntil = body['maintenanceUntil'] as String?;
      _go(Stage.maintenance);
      return false;
    }
    return true;
  }

  /// The app came back to the foreground. A screen that waits on the service tries again by itself; elsewhere the
  /// status is checked at most once a minute, and only maintenance or a forced update changes anything.
  Future<void> resumed() async {
    switch (stage) {
      case Stage.offline || Stage.unreachable || Stage.maintenance:
        await start();
      case Stage.loading || Stage.updateRequired || Stage.underage || Stage.deleted:
        return;
      default:
        final last = _lastStatusCheck;
        if (last != null && now().difference(last) < const Duration(minutes: 1)) return;
        await _checkStatus(atStart: false);
    }
  }

  Future<void> unlock(String reason) async {
    if (await biometric.unlock(reason)) await _resume();
  }

  Future<void> signInAgain() => _signOutLocally();

  Future<ConsentText> consentText() async {
    final body = await api.get('/v1/consents/account', auth: false);
    return ConsentText(body['version'] as int, (body['text'] as Map<String, dynamic>).cast<String, String>());
  }

  Future<void> grantConsent(int version) async {
    final body = await api.post('/v1/me/consents', {'purpose': 'account', 'version': version, 'language': languageCode});
    _applyMe(body);
  }

  /// Throws ApiException; on 'underage' the account is already gone on the server.
  Future<void> setIdentity(String name, String gender, DateTime dateOfBirth) async {
    final dob = '${dateOfBirth.year.toString().padLeft(4, '0')}-'
        '${dateOfBirth.month.toString().padLeft(2, '0')}-${dateOfBirth.day.toString().padLeft(2, '0')}';
    try {
      final body = await api.put('/v1/me/identity', {'name': name, 'gender': gender, 'dateOfBirth': dob});
      await drafts.clear();
      _applyMe(body);
    } on ApiException catch (e) {
      if (e.code == 'underage') {
        await _clearSession();
        _go(Stage.underage);
      }
      rethrow;
    }
  }

  /// [reason] is the line the system unlock prompt shows; Android refuses an empty one.
  Future<void> setBiometric(bool enabled, String reason) async {
    if (enabled && !await biometric.unlock(reason)) return; // confirm the person can unlock before turning it on
    biometricEnabled = enabled;
    await settings.setBiometricEnabled(enabled);
    notifyListeners();
  }

  /// The one-time offer after the first sign-in: "Yes" turns the lock on (after one successful unlock), and
  /// either way the member goes Home.
  Future<void> acceptBiometricOffer(String reason) async {
    await setBiometric(true, reason);
    _go(Stage.home);
  }

  void declineBiometricOffer() => _go(Stage.home);

  Future<void> logout() async {
    final refresh = await session.readRefreshToken();
    try {
      await api.post('/v1/auth/logout', {'refreshToken': refresh}, auth: false);
    } on ApiException {
      // Signing out locally is what matters to the member.
    }
    await _signOutLocally();
  }

  Future<void> deleteAccount() async {
    await api.delete('/v1/me');
    await _clearSession();
    _go(Stage.deleted);
  }

  void backToStart() => _go(Stage.signedOut);

  // ---- Profile and Chapter Card (M4) ----

  /// The cities a member can live in or search from, loaded once.
  Future<void> loadCities() async {
    if (cities.isEmpty) {
      final list = await api.getList('/v1/cities', auth: false);
      cities = list.cast<Map<String, dynamic>>();
    }
  }

  Future<MyProfile> loadProfile() async {
    await loadCities();
    return _profile(api.get('/v1/me/profile'));
  }

  Future<MyProfile> saveDetails({String? familyName, required String city, required List<String> languages, String? community}) =>
      _profile(api.put('/v1/me/profile/details', {'familyName': familyName, 'city': city, 'languages': languages, 'community': community}));

  Future<MyProfile> saveChapterCard(Map<String, Object?> card) => _profile(api.put('/v1/me/profile/chapter-card', card));

  Future<MyProfile> saveOneLine(String text) => _profile(api.put('/v1/me/profile/one-line', {'text': text}));

  Future<MyProfile> appealOneLine(String note) => _profile(api.post('/v1/me/profile/one-line/appeal', {'note': note}));

  /// What a match sees of the member at [rung] (0 to 4): the server's own projection, so it can't disagree with
  /// discovery or the match screen.
  Future<Map<String, dynamic>> previewProfile(int rung) => api.get('/v1/me/profile/preview?rung=$rung');

  Future<MyProfile> saveVisibility(Map<String, int> rungs) => _profile(api.put('/v1/me/profile/visibility', rungs));

  Future<MyProfile> uploadPhoto(PickedFile file) => _profile(api.upload('/v1/me/profile/photos', const {}, file.bytes, file.contentType));

  Future<MyProfile> deletePhoto(String id) => _profile(api.delete('/v1/me/profile/photos/$id'));

  Future<MyProfile> appealPhoto(String id, String note) => _profile(api.post('/v1/me/profile/photos/$id/appeal', {'note': note}));

  /// URL and headers for one of the member's own photos (Image.network).
  (String, Map<String, String>) ownPhoto(String id) =>
      ('${api.baseUrl}/v1/me/profile/photos/$id', {if (api.accessToken != null) 'Authorization': 'Bearer ${api.accessToken}'});

  Future<MyProfile> _profile(Future<Map<String, dynamic>> call) async {
    profile = MyProfile(await call);
    notifyListeners();
    return profile!;
  }

  // ---- Privacy (M8) ----

  Future<String> pause(bool on) async {
    final r = await api.post(on ? '/v1/me/pause' : '/v1/me/resume', null);
    await refreshMe();
    return r['status'] as String;
  }

  Future<List<Map<String, dynamic>>> consents() async => (await api.getList('/v1/me/consents')).cast<Map<String, dynamic>>();

  Future<List<Map<String, dynamic>>> withdrawConsent(String purpose) async {
    final r = (await api.post('/v1/me/consents/$purpose/withdraw', null))['items'] as List<dynamic>;
    await refreshMe();
    return r.cast<Map<String, dynamic>>();
  }

  Future<Map<String, dynamic>> exportData() => api.get('/v1/me/export');

  // ---- Feedback (M9) ----

  /// Whether to ask for feedback now (the server decides: 3 days after joining, then at most monthly).
  Future<({bool show, String context})> feedbackPrompt() async {
    final r = await api.get('/v1/feedback/prompt');
    return (show: r['show'] == true, context: (r['context'] as String?) ?? 'general');
  }

  Future<void> sendFeedback({required int rating, String? text, String context = 'general', bool contactMe = false}) =>
      api.post('/v1/feedback', {'rating': rating, 'text': text, 'context': context, 'contactMe': contactMe});

  Future<void> dismissFeedback() => api.post('/v1/feedback/dismiss', null);

  // ---- Plans and payments (M7) ----

  Future<Map<String, dynamic>> plans() => api.get('/v1/billing/plans');

  /// Pays for a plan. Returns the new plan screen, or null if the member cancelled the sheet.
  /// Throws ApiException('payment_failed') if the gateway reported a failure.
  /// [termsVersion] is the version of the terms the member was shown; the server refuses an outdated one
  /// (ApiException 'terms_changed'), so nobody pays under terms they did not see.
  Future<Map<String, dynamic>?> buy(String plan, String description, {required int termsVersion}) async {
    final key = List.generate(16, (_) => _random.nextInt(256).toRadixString(16).padLeft(2, '0')).join();
    final checkout = await api.post('/v1/billing/checkout', {'plan': plan, 'termsVersion': termsVersion}, headers: {'Idempotency-Key': key});
    final result = await payments.open(checkout, description: description);
    if (result.cancelled) return null;
    if (result.failed) throw ApiException(402, 'payment_failed');
    return api.post('/v1/billing/confirm',
        {'paymentId': checkout['paymentId'], 'gatewayPaymentId': result.gatewayPaymentId, 'signature': result.signature});
  }

  Future<Map<String, dynamic>> cancelPlan() => api.post('/v1/billing/cancel', null);

  // ---- Plans bought through Apple (slice iOS-3) ----

  /// Buys a plan with Apple's purchase sheet. Returns the new plan screen, or null if the member closed the sheet.
  /// Throws ApiException 'purchase_pending' while Apple waits (Ask to Buy), 'payment_failed' if Apple reported a
  /// failure, and the server's codes ('payment_unverified', 'purchase_other_account') if it refused the purchase.
  Future<Map<String, dynamic>?> buyFromApple(String productId, {required int termsVersion}) async {
    final store = appStore!;
    final r = await store.buy(productId, accountToken: me!.id);
    return switch (r.status) {
      StorePurchaseStatus.cancelled => null,
      StorePurchaseStatus.pending => throw ApiException(202, 'purchase_pending'),
      StorePurchaseStatus.failed => throw ApiException(402, 'payment_failed'),
      StorePurchaseStatus.purchased => _deliverAppleTransaction(r.transaction!, termsVersion: termsVersion),
    };
  }

  /// Restore purchases: sends the Apple ID's current subscriptions to the server. Returns the new plan screen, or
  /// null when this Apple ID has nothing to restore. A subscription that belongs to another account is not moved.
  Future<Map<String, dynamic>?> restoreApplePurchases({required int termsVersion}) async {
    Map<String, dynamic>? screen;
    ApiException? refused;
    for (final t in await appStore!.restore()) {
      try {
        screen = await _deliverAppleTransaction(t, termsVersion: termsVersion);
      } on ApiException catch (e) {
        if (e.isNetwork) rethrow;
        refused = e;
      }
    }
    if (screen == null && refused != null) throw refused;
    return screen;
  }

  /// Apple's subscription settings: on iPhone, stopping renewal happens there, never through our server.
  Future<void> manageAppleSubscription() => appStore!.manageSubscriptions();

  /// The server checks Apple's signature, the product and the member; only then is the transaction finished with
  /// Apple. A purchase that belongs to another account is finished too: Apple's notifications keep that account's
  /// plan up to date, and an unfinished transaction would block buying the same product again. Anything else (no
  /// network, a server error) leaves it unfinished, so Apple offers it again at the next launch.
  Future<Map<String, dynamic>> _deliverAppleTransaction(StoreTransaction t, {int? termsVersion}) async {
    try {
      final screen = await api.post('/v1/billing/apple/verify', {'signedTransaction': t.signed, 'termsVersion': termsVersion});
      await appStore!.finish(t);
      return screen;
    } on ApiException catch (e) {
      if (e.code == 'purchase_other_account') await appStore!.finish(t);
      rethrow;
    }
  }

  /// Renewals, Ask to Buy approvals and interrupted purchases, delivered quietly while signed in.
  void _watchAppStore() {
    final store = appStore;
    if (store == null || _appStoreUpdates != null) return;
    _appStoreUpdates = store.updates.listen((t) async {
      if (me == null) return; // not signed in: stays unfinished with Apple and comes again
      try {
        await _deliverAppleTransaction(t);
        notifyListeners();
      } on ApiException {
        // Left for the next launch, or for Restore purchases.
      }
    });
  }

  // ---- Chat, notifications, safety and support (M6) ----

  /// Newest first, 50 at a time; [before] (a `sentAt`) asks for older ones.
  Future<List<Map<String, dynamic>>> messages(String matchId, {String? before}) async =>
      (await api.getList('/v1/matches/$matchId/messages${before == null ? '' : '?before=${Uri.encodeQueryComponent(before)}'}'))
          .cast<Map<String, dynamic>>();

  /// Throws ApiException 'message_blocked' with data['reason'] when the message is not allowed.
  /// [clientKey] makes a retry safe: the server returns the first message instead of storing a second.
  Future<Map<String, dynamic>> sendMessage(String matchId, String text, {String? clientKey}) =>
      api.post('/v1/matches/$matchId/messages', {'text': text, 'clientKey': clientKey ?? newUuidV4()});

  Future<void> markSeen(String matchId) => api.post('/v1/matches/$matchId/messages/seen', null);

  Future<List<Map<String, dynamic>>> notifications() async =>
      ((await api.get('/v1/notifications'))['items'] as List<dynamic>).cast<Map<String, dynamic>>();

  Future<void> refreshUnread() async {
    unreadNotifications = (await api.get('/v1/notifications/unread-count'))['count'] as int;
    notifyListeners();
  }

  Future<void> markNotificationRead(String id) async {
    await api.post('/v1/notifications/$id/read', null);
    if (unreadNotifications > 0) unreadNotifications--;
    notifyListeners();
  }

  Future<void> report(String memberId, String reason, String note, {String? matchId, bool alsoBlock = false}) =>
      api.post('/v1/reports', {'memberId': memberId, 'reason': reason, 'note': note, 'matchId': matchId, 'alsoBlock': alsoBlock});

  Future<List<Map<String, dynamic>>> myReports() async => (await api.getList('/v1/reports')).cast<Map<String, dynamic>>();

  Future<List<Map<String, dynamic>>> tickets() async => (await api.getList('/v1/support/tickets')).cast<Map<String, dynamic>>();

  Future<Map<String, dynamic>> ticket(String id) => api.get('/v1/support/tickets/$id');

  Future<Map<String, dynamic>> openTicket(String category, String message) =>
      api.post('/v1/support/tickets', {'category': category, 'message': message});

  Future<Map<String, dynamic>> replyTicket(String id, String message) => api.post('/v1/support/tickets/$id/messages', {'message': message});

  // ---- Matching (M5) ----

  Future<List<Map<String, dynamic>>> today() async => (await api.getList('/v1/discovery/today')).cast<Map<String, dynamic>>();

  Future<Map<String, dynamic>> filters() => api.get('/v1/discovery/filters');

  Future<Map<String, dynamic>> saveFilters(Map<String, Object?> f) => api.put('/v1/discovery/filters', f);

  /// How many live profiles these unsaved filters would show (a number only; rate-limited on the server).
  Future<int> previewFilters(Map<String, Object?> f) async => (await api.post('/v1/discovery/filters/preview', f))['count'] as int;

  /// Returns "sent" or "matched".
  Future<String> like(String memberId) async => (await api.post('/v1/discovery/$memberId/like', null))['status'] as String;

  Future<void> pass(String memberId) => api.post('/v1/discovery/$memberId/pass', null);

  Future<List<Map<String, dynamic>>> requests(String direction) async =>
      ((await api.get('/v1/requests?direction=$direction'))['items'] as List<dynamic>).cast<Map<String, dynamic>>();

  /// One page of requests, with the paging fields (`items`, `page`, `pageSize`, `total`).
  Future<Map<String, dynamic>> requestsPage(String direction, int page) =>
      api.get('/v1/requests?direction=$direction&page=$page');

  Future<void> answerRequest(String id, bool accept) => api.post('/v1/requests/$id/${accept ? 'accept' : 'decline'}', null);

  Future<List<Map<String, dynamic>>> matches() async =>
      ((await api.get('/v1/matches'))['items'] as List<dynamic>).cast<Map<String, dynamic>>();

  Future<Map<String, dynamic>> match(String id) => api.get('/v1/matches/$id');

  Future<Map<String, dynamic>> agreeRung(String matchId, int rung) => api.post('/v1/matches/$matchId/reveal/$rung', null);

  Future<Map<String, dynamic>> withdrawRung(String matchId, int rung) => api.delete('/v1/matches/$matchId/reveal/$rung');

  Future<void> closeMatch(String matchId) => api.post('/v1/matches/$matchId/close', null);

  Future<void> block(String memberId) => api.post('/v1/members/$memberId/block', null);

  (String, Map<String, String>) memberPhoto(String memberId, String photoId, String variant) =>
      ('${api.baseUrl}/v1/members/$memberId/photos/$photoId?variant=$variant', {if (api.accessToken != null) 'Authorization': 'Bearer ${api.accessToken}'});

  // ---- Clear-to-Match verification (M3) ----

  Future<Verification> loadVerification() => _verification(api.get('/v1/verification'));

  Future<ConsentText> verificationConsentText() async {
    final body = await api.get('/v1/consents/verification', auth: false);
    return ConsentText(body['version'] as int, (body['text'] as Map<String, dynamic>).cast<String, String>());
  }

  Future<void> grantVerificationConsent(int version) async {
    _applyMe(await api.post('/v1/me/consents', {'purpose': 'verification', 'version': version, 'language': languageCode}));
  }

  Future<Verification> startVerification(String claim) => _verification(api.post('/v1/verification/start', {'claim': claim}));

  /// Starts a photo check. [provider] says which service runs it: `fake` only on local and staging servers.
  Future<({String sessionId, String provider})> startIdentityCheck() async {
    final body = await api.post('/v1/verification/identity/session', null);
    return (sessionId: body['sessionId'] as String, provider: body['provider'] as String? ?? '');
  }

  /// [fakeOutcome] is used only by the test-mode provider (staging); real providers ignore it.
  Future<Verification> completeIdentityCheck(String sessionId, {String? fakeOutcome}) =>
      _verification(api.post('/v1/verification/identity/complete', {'sessionId': sessionId, 'fakeOutcome': fakeOutcome}));

  Future<Verification> requestHumanReview() => _verification(api.post('/v1/verification/identity/human-review', null));

  Future<Verification> uploadDocument(String kind, PickedFile file) =>
      _verification(api.upload('/v1/verification/documents', {'kind': kind}, file.bytes, file.contentType));

  Future<Verification> submitVerification() async {
    final v = await _verification(api.post('/v1/verification/submit', null));
    await _loadMe();
    return v;
  }

  Future<Verification> appealVerification(String note) => _verification(api.post('/v1/verification/appeal', {'note': note}));

  Future<Verification> _verification(Future<Map<String, dynamic>> call) async {
    verification = Verification.fromJson(await call);
    notifyListeners();
    return verification!;
  }

  Future<void> _resume() async {
    _refreshProblem = null;
    if (await refreshTokens()) {
      try {
        await _loadMe();
        return;
      } on ApiException catch (e) {
        if (e.isNetwork || e.status >= 500) return _go(e.isNetwork ? Stage.offline : Stage.unreachable);
        // anything else: fall through to sign-in
      }
    } else if (_refreshProblem case final problem?) {
      return _go(problem.isNetwork ? Stage.offline : Stage.unreachable); // the session is kept for Try again
    }
    if (stage != Stage.signedOut && stage != Stage.sessionExpired) _go(Stage.signedOut);
  }

  Future<void> _useTokens(Map<String, dynamic> tokens) async {
    api.accessToken = tokens['accessToken'] as String;
    await session.writeRefreshToken(tokens['refreshToken'] as String);
  }

  Future<void> _loadMe() async => _applyMe(await api.get('/v1/me'));

  Future<void> refreshMe() async {
    await _loadMe();
    notifyListeners();
  }

  void _applyMe(Map<String, dynamic> body) {
    me = Me.fromJson(body);
    realtime.connect(api.baseUrl, () async => api.accessToken ?? '');
    // Onboarding still open means this is the account's first sign-in, even if the app was closed in between,
    // so the app lock is offered when Home is reached.
    if (me!.needsConsent || me!.needsIdentity) _offerBiometricAtHome = true;
    if (me!.needsConsent) {
      _go(Stage.consent);
    } else if (me!.needsIdentity) {
      _go(Stage.identity);
    } else if (_offerBiometricAtHome && biometricAvailable && !biometricEnabled && !biometricOffered) {
      _offerBiometricAtHome = false;
      biometricOffered = true;
      unawaited(settings.setBiometricOffered(true));
      _go(Stage.offerBiometric);
    } else {
      _offerBiometricAtHome = false;
      _go(Stage.home);
    }
  }

  Future<void> _clearSession() async {
    await picker.clearCopies();
    api.accessToken = null;
    me = null;
    await session.writeRefreshToken(null);
    await drafts.clear();
    biometricEnabled = false;
    await settings.setBiometricEnabled(false);
  }

  Future<void> _signOutLocally() async {
    await _clearSession();
    _go(Stage.signedOut);
  }

  void _go(Stage next) {
    stage = next;
    if (next == Stage.home) _watchAppStore();
    notifyListeners();
  }
}

/// Gives every screen access to the app state.
class AppScope extends InheritedNotifier<AppState> {
  const AppScope({super.key, required AppState state, required super.child}) : super(notifier: state);

  static AppState of(BuildContext context) => context.dependOnInheritedWidgetOfExactType<AppScope>()!.notifier!;

  /// For initState and callbacks: reads the state without subscribing to its changes.
  static AppState read(BuildContext context) => context.getInheritedWidgetOfExactType<AppScope>()!.notifier!;
}

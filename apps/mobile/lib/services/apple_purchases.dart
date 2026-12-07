import 'dart:async';
import 'dart:io' show Platform;

import 'package:flutter/services.dart' show PlatformException;
import 'package:in_app_purchase_platform_interface/in_app_purchase_platform_interface.dart';
import 'package:in_app_purchase_storekit/in_app_purchase_storekit.dart';
import 'package:in_app_purchase_storekit/store_kit_2_wrappers.dart';

// Slice iOS-3 (docs/ios.md, docs/billing/apple-iap.md). On iPhone, Plus is bought with Apple's in-app purchase
// (StoreKit 2). The app never decides that a purchase is good: it sends Apple's signed transaction to the server
// (POST /v1/billing/apple/verify), and finishes the transaction with Apple only after the server has accepted it.
// Razorpay is never offered on iPhone.

/// One transaction Apple signed: [signed] is the JWS the server checks against Apple's certificates.
class StoreTransaction {
  const StoreTransaction({required this.id, required this.productId, required this.signed});

  final String id;
  final String productId;
  final String signed;
}

enum StorePurchaseStatus { purchased, cancelled, pending, failed }

/// What Apple's purchase sheet returned. Only [StorePurchaseStatus.purchased] carries a transaction.
class StorePurchase {
  const StorePurchase(this.status, [this.transaction]);

  final StorePurchaseStatus status;
  final StoreTransaction? transaction;
}

/// Apple's App Store, behind an interface so screens can be tested without a phone.
abstract class AppStoreBilling {
  /// Apple's price for each product, as Apple formats it for the member's storefront. A product Apple doesn't know
  /// (not set up, or not on sale here) is left out, and so is not offered.
  Future<Map<String, String>> prices(Set<String> productIds);

  /// Opens Apple's purchase sheet. [accountToken] is the member's ID: Apple puts it in the signed transaction as
  /// appAccountToken, and the server refuses a purchase made for another account.
  Future<StorePurchase> buy(String productId, {required String accountToken});

  /// The Apple ID's current subscriptions on this phone (Restore purchases).
  Future<List<StoreTransaction>> restore();

  /// Tells Apple the purchase was delivered. Until then Apple offers the transaction again at every launch.
  Future<void> finish(StoreTransaction transaction);

  /// Apple's own subscription settings, where the member stops renewal.
  Future<void> manageSubscriptions();

  /// Transactions that arrive outside a purchase: renewals, an Ask to Buy approval, or a purchase whose delivery was
  /// interrupted (Apple offers unfinished ones again at launch).
  Stream<StoreTransaction> get updates;
}

/// The real App Store, through the Flutter team's in_app_purchase_storekit plugin (StoreKit 2).
class StoreKitBilling implements AppStoreBilling {
  /// StoreKit only on iPhone; Android pays with Razorpay.
  static AppStoreBilling? forThisPhone() => Platform.isIOS ? StoreKitBilling() : null;

  InAppPurchaseStoreKitPlatform? _platform;
  StreamSubscription<List<PurchaseDetails>>? _listening;
  late final _updates = StreamController<StoreTransaction>.broadcast(onListen: () => _store());
  Completer<StorePurchase>? _waiting;
  String? _waitingFor;

  /// Registers the plugin and starts Apple's transaction listener on first use, not at app start: updates that arrive
  /// before anyone listens stay unfinished with Apple and come again.
  InAppPurchaseStoreKitPlatform _store() {
    final existing = _platform;
    if (existing != null) return existing;
    InAppPurchaseStoreKitPlatform.registerPlatform();
    final platform = InAppPurchasePlatform.instance as InAppPurchaseStoreKitPlatform;
    _platform = platform;
    _listening = platform.purchaseStream.listen(_onDetails);
    return platform;
  }

  static StoreTransaction? _transaction(PurchaseDetails d) {
    final id = d.purchaseID;
    final jws = d.verificationData.serverVerificationData;
    return id == null || jws.isEmpty ? null : StoreTransaction(id: id, productId: d.productID, signed: jws);
  }

  void _onDetails(List<PurchaseDetails> list) {
    for (final d in list) {
      final waiting = _waiting;
      final mine = waiting != null && !waiting.isCompleted && d.productID == _waitingFor;
      final t = _transaction(d);
      switch (d.status) {
        case PurchaseStatus.purchased || PurchaseStatus.restored:
          if (t == null) continue;
          if (mine && d.status == PurchaseStatus.purchased) {
            waiting.complete(StorePurchase(StorePurchaseStatus.purchased, t));
          } else {
            _updates.add(t);
          }
        case PurchaseStatus.canceled:
          if (mine) waiting.complete(const StorePurchase(StorePurchaseStatus.cancelled));
        case PurchaseStatus.pending:
          if (mine) waiting.complete(const StorePurchase(StorePurchaseStatus.pending));
        case PurchaseStatus.error:
          if (mine) waiting.complete(const StorePurchase(StorePurchaseStatus.failed));
      }
    }
  }

  @override
  Future<Map<String, String>> prices(Set<String> productIds) async {
    if (productIds.isEmpty) return const {};
    _store();
    try {
      final products = await SK2Product.products(productIds.toList());
      return {for (final p in products) p.id: p.displayPrice};
    } on PlatformException {
      return const {}; // no answer from Apple: nothing is offered rather than a price we can't confirm
    }
  }

  @override
  Future<StorePurchase> buy(String productId, {required String accountToken}) async {
    _store();
    final done = Completer<StorePurchase>();
    _waiting = done;
    _waitingFor = productId;
    try {
      final SK2ProductPurchaseResult result;
      try {
        result = await SK2Product.purchase(productId, options: SK2ProductPurchaseOptions(appAccountToken: accountToken));
      } on PlatformException {
        return const StorePurchase(StorePurchaseStatus.failed);
      }
      switch (result) {
        case SK2ProductPurchaseResult.userCancelled:
          return const StorePurchase(StorePurchaseStatus.cancelled);
        case SK2ProductPurchaseResult.pending:
          return const StorePurchase(StorePurchaseStatus.pending); // Ask to Buy: the approval arrives in [updates]
        case SK2ProductPurchaseResult.unverified:
          return const StorePurchase(StorePurchaseStatus.failed);
        case SK2ProductPurchaseResult.success:
          // The signed transaction comes through the listener, sent just before this result.
          return await done.future.timeout(const Duration(seconds: 30), onTimeout: () => const StorePurchase(StorePurchaseStatus.pending));
      }
    } finally {
      _waiting = null;
      _waitingFor = null;
    }
  }

  @override
  Future<List<StoreTransaction>> restore() async {
    _store();
    Future<List<StoreTransaction>> current() async => [
          for (final t in await SK2Transaction.currentEntitlements())
            if (t.receiptData case final jws? when jws.isNotEmpty) StoreTransaction(id: t.id, productId: t.productId, signed: jws),
        ];
    final found = await current();
    if (found.isNotEmpty) return found;
    try {
      await AppStore().sync(); // asks Apple again; may ask the member to sign in to their Apple ID
    } on PlatformException {
      return const [];
    }
    return current();
  }

  @override
  Future<void> finish(StoreTransaction transaction) async {
    final id = int.tryParse(transaction.id);
    if (id != null) await SK2Transaction.finish(id);
  }

  @override
  Future<void> manageSubscriptions() => AppStore().showManageSubscriptions();

  @override
  Stream<StoreTransaction> get updates => _updates.stream;

  /// For completeness; the app keeps one instance for its lifetime.
  Future<void> dispose() async {
    await _listening?.cancel();
    await _updates.close();
  }
}

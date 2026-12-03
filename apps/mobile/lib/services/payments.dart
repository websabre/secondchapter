import 'dart:async';

import 'package:razorpay_flutter/razorpay_flutter.dart';

/// What the gateway's checkout sheet returned. The server verifies the signature; the app never decides.
class PaymentResult {
  const PaymentResult.success(this.gatewayPaymentId, this.signature) : cancelled = false, failed = false;
  const PaymentResult.cancelled() : gatewayPaymentId = null, signature = null, cancelled = true, failed = false;
  const PaymentResult.failed() : gatewayPaymentId = null, signature = null, cancelled = false, failed = true;

  final String? gatewayPaymentId;
  final String? signature;
  final bool cancelled;
  final bool failed;
}

/// Opens the payment sheet (UPI and cards). Behind an interface so screens can be tested without a device.
abstract class PaymentLauncher {
  Future<PaymentResult> open(Map<String, dynamic> checkout, {required String description});
}

/// Razorpay Standard Checkout. No phone or name is pre-filled: Razorpay asks for what it needs itself.
class RazorpayLauncher implements PaymentLauncher {
  @override
  Future<PaymentResult> open(Map<String, dynamic> checkout, {required String description}) {
    final razorpay = Razorpay();
    final done = Completer<PaymentResult>();
    razorpay.on(Razorpay.EVENT_PAYMENT_SUCCESS, (PaymentSuccessResponse r) {
      if (!done.isCompleted) done.complete(PaymentResult.success(r.paymentId, r.signature));
    });
    razorpay.on(Razorpay.EVENT_PAYMENT_ERROR, (PaymentFailureResponse r) {
      if (!done.isCompleted) done.complete(r.code == Razorpay.PAYMENT_CANCELLED ? const PaymentResult.cancelled() : const PaymentResult.failed());
    });
    razorpay.on(Razorpay.EVENT_EXTERNAL_WALLET, (ExternalWalletResponse _) {
      if (!done.isCompleted) done.complete(const PaymentResult.cancelled());
    });
    razorpay.open({
      'key': checkout['keyId'],
      if (checkout['orderId'] != null) 'order_id': checkout['orderId'],
      if (checkout['subscriptionId'] != null) 'subscription_id': checkout['subscriptionId'],
      if (checkout['orderId'] != null) 'amount': checkout['amountPaise'],
      'currency': checkout['currency'] ?? 'INR',
      'name': 'Second Chapter', // TODO(owner): final product name
      'description': description,
      'notes': {'payment': checkout['paymentId']},
    });
    return done.future.whenComplete(razorpay.clear);
  }
}

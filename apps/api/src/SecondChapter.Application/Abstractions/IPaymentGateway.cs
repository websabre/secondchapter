namespace SecondChapter.Application.Abstractions;

public sealed record GatewayCheckout(string? OrderId, string? SubscriptionId);

public sealed record GatewayWebhook(string EventId, string Type, string? OrderId, string? SubscriptionId, string? PaymentId, string? FailureReason);

/// <summary>Razorpay in production (test mode on staging). Signatures are always checked server-side.</summary>
public interface IPaymentGateway
{
    string KeyId { get; }
    Task<GatewayCheckout> CreateOrderAsync(Guid paymentId, long amountPaise, CancellationToken ct);
    Task<GatewayCheckout> CreateSubscriptionAsync(Guid paymentId, string planCode, CancellationToken ct);
    Task CancelSubscriptionAsync(string subscriptionId, CancellationToken ct);
    Task RefundAsync(string paymentId, long amountPaise, CancellationToken ct);

    /// <summary>Checkout callback: HMAC of order_id|payment_id (or payment_id|subscription_id).</summary>
    bool VerifyCheckoutSignature(string? orderId, string? subscriptionId, string paymentId, string signature);

    /// <summary>Parses a webhook after checking its signature over the raw body; null when the signature is wrong.</summary>
    GatewayWebhook? ParseWebhook(string rawBody, string? signature, string? eventIdHeader);
}

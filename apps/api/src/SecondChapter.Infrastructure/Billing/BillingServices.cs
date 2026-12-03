using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Billing;

namespace SecondChapter.Infrastructure.Billing;

public sealed class BillingOptions
{
    public const string SectionName = "Billing";

    /// <summary>"razorpay" (test or live keys) or "fake" (development and tests; refused in Production).</summary>
    public string Gateway { get; set; } = "fake";

    public string KeyId { get; set; } = string.Empty;
    public string KeySecret { get; set; } = string.Empty;
    public string WebhookSecret { get; set; } = string.Empty;

    /// <summary>Razorpay plan id (dashboard) for the recurring monthly plan.</summary>
    public string MonthlyGatewayPlanId { get; set; } = string.Empty;

    /// <summary>TODO(owner): real prices in paise. These defaults are placeholders, not decided prices.</summary>
    public long PlusMonthPricePaise { get; set; } = 49900;
    public long PlusWeekPricePaise { get; set; } = 14900;

    public IReadOnlyList<Plan> Plans() =>
    [
        new("plus_month", 30, Recurring: true, PlusMonthPricePaise),
        new("plus_week", 7, Recurring: false, PlusWeekPricePaise),
    ];

    public Plan? Find(string? code) => Plans().FirstOrDefault(p => p.Code == code);
}

/// <summary>
/// Feature flags (spec: "use feature flags for paid features and the reply guarantee"). The plan screen lists only
/// unlocks whose flag is on, so nothing is sold that does not work.
/// </summary>
public sealed class FeatureFlags
{
    public const string SectionName = "Features";

    /// <summary>Plans can be bought at all.</summary>
    public bool PaidPlans { get; set; } = true;

    /// <summary>Plus: more daily suggestions.</summary>
    public bool ExtraSuggestions { get; set; } = true;

    /// <summary>Plus: reply guarantee (FR-81), applied by hand in the pilot.</summary>
    public bool ReplyGuarantee { get; set; } = true;

    public int FreeDailySuggestions { get; set; } = 10;
    public int PlusDailySuggestions { get; set; } = 25;
}

/// <summary>Razorpay's documented signatures: HMAC-SHA256 hex.</summary>
public static class RazorpaySignatures
{
    public static string Hmac(string secret, string payload) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload)));

    public static bool Equal(string expected, string? actual) =>
        actual is not null && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected), Encoding.ASCII.GetBytes(actual.ToLowerInvariant()));

    /// <summary>Order checkout: order_id|payment_id. Subscription checkout: payment_id|subscription_id.</summary>
    public static string Checkout(string secret, string? orderId, string? subscriptionId, string paymentId) =>
        Hmac(secret, orderId is not null ? $"{orderId}|{paymentId}" : $"{paymentId}|{subscriptionId}");

    public static GatewayWebhook? Parse(string webhookSecret, string rawBody, string? signature, string? eventIdHeader)
    {
        if (string.IsNullOrEmpty(webhookSecret) || !Equal(Hmac(webhookSecret, rawBody), signature))
        {
            return null;
        }

        using var doc = JsonDocument.Parse(rawBody);
        var root = doc.RootElement;
        var type = root.GetProperty("event").GetString()!;
        string? Get(string entity, string prop) =>
            root.TryGetProperty("payload", out var p) && p.TryGetProperty(entity, out var e) && e.TryGetProperty("entity", out var en)
            && en.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        // Razorpay sends x-razorpay-event-id; fall back to a hash of the body so a byte-identical replay is still caught.
        var eventId = !string.IsNullOrEmpty(eventIdHeader) ? eventIdHeader : "body:" + Hmac("replay", rawBody);
        return new GatewayWebhook(eventId, type, Get("payment", "order_id"), Get("subscription", "id") ?? Get("payment", "subscription_id"),
            Get("payment", "id"), Get("payment", "error_description"));
    }
}

internal sealed class RazorpayGateway(HttpClient http, IOptions<BillingOptions> options, ILogger<RazorpayGateway> logger) : IPaymentGateway
{
    private BillingOptions O => options.Value;

    public string KeyId => O.KeyId;

    private HttpRequestMessage Request(HttpMethod method, string path, object? body)
    {
        var r = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        r.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.ASCII.GetBytes($"{O.KeyId}:{O.KeySecret}")));
        return r;
    }

    private async Task<JsonElement> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        using var response = await http.SendAsync(request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Razorpay {Path} failed with HTTP {Status}", request.RequestUri, (int)response.StatusCode);
            throw new InvalidOperationException($"Payment gateway error ({(int)response.StatusCode}).");
        }

        return JsonDocument.Parse(text).RootElement.Clone();
    }

    public async Task<GatewayCheckout> CreateOrderAsync(Guid paymentId, long amountPaise, CancellationToken ct)
    {
        var order = await SendAsync(Request(HttpMethod.Post, "v1/orders", new { amount = amountPaise, currency = "INR", receipt = paymentId.ToString("N") }), ct);
        return new GatewayCheckout(order.GetProperty("id").GetString(), null);
    }

    public async Task<GatewayCheckout> CreateSubscriptionAsync(Guid paymentId, string planCode, CancellationToken ct)
    {
        var sub = await SendAsync(Request(HttpMethod.Post, "v1/subscriptions",
            new { plan_id = O.MonthlyGatewayPlanId, total_count = 12, customer_notify = 1, notes = new { payment = paymentId.ToString("N") } }), ct);
        return new GatewayCheckout(null, sub.GetProperty("id").GetString());
    }

    public Task CancelSubscriptionAsync(string subscriptionId, CancellationToken ct) =>
        SendAsync(Request(HttpMethod.Post, $"v1/subscriptions/{subscriptionId}/cancel", new { cancel_at_cycle_end = 1 }), ct);

    public Task RefundAsync(string paymentId, long amountPaise, CancellationToken ct) =>
        SendAsync(Request(HttpMethod.Post, $"v1/payments/{paymentId}/refund", new { amount = amountPaise }), ct);

    public bool VerifyCheckoutSignature(string? orderId, string? subscriptionId, string paymentId, string signature) =>
        RazorpaySignatures.Equal(RazorpaySignatures.Checkout(O.KeySecret, orderId, subscriptionId, paymentId), signature);

    public GatewayWebhook? ParseWebhook(string rawBody, string? signature, string? eventIdHeader) =>
        RazorpaySignatures.Parse(O.WebhookSecret, rawBody, signature, eventIdHeader);
}

/// <summary>
/// Development and tests: behaves like Razorpay test mode (same signatures with the configured secrets) without
/// calling it. Records refunds and cancellations. Refused in Production.
/// </summary>
public sealed class FakePaymentGateway(IOptions<BillingOptions> options) : IPaymentGateway
{
    public ConcurrentQueue<(string PaymentId, long Paise)> Refunds { get; } = new();
    public ConcurrentQueue<string> Cancelled { get; } = new();
    public bool FailNextRefund { get; set; }

    public string KeyId => "rzp_test_fake";

    public Task<GatewayCheckout> CreateOrderAsync(Guid paymentId, long amountPaise, CancellationToken ct) =>
        Task.FromResult(new GatewayCheckout("order_" + paymentId.ToString("N")[..14], null));

    public Task<GatewayCheckout> CreateSubscriptionAsync(Guid paymentId, string planCode, CancellationToken ct) =>
        Task.FromResult(new GatewayCheckout(null, "sub_" + paymentId.ToString("N")[..14]));

    public Task CancelSubscriptionAsync(string subscriptionId, CancellationToken ct)
    {
        Cancelled.Enqueue(subscriptionId);
        return Task.CompletedTask;
    }

    public Task RefundAsync(string paymentId, long amountPaise, CancellationToken ct)
    {
        if (FailNextRefund)
        {
            FailNextRefund = false;
            throw new InvalidOperationException("Payment gateway error (400).");
        }

        Refunds.Enqueue((paymentId, amountPaise));
        return Task.CompletedTask;
    }

    public bool VerifyCheckoutSignature(string? orderId, string? subscriptionId, string paymentId, string signature) =>
        RazorpaySignatures.Equal(RazorpaySignatures.Checkout(options.Value.KeySecret, orderId, subscriptionId, paymentId), signature);

    public GatewayWebhook? ParseWebhook(string rawBody, string? signature, string? eventIdHeader) =>
        RazorpaySignatures.Parse(options.Value.WebhookSecret, rawBody, signature, eventIdHeader);
}

public static class BillingRegistration
{
    public static IServiceCollection AddBilling(this IServiceCollection services, IConfiguration configuration, IHostEnvironment env)
    {
        services.Configure<BillingOptions>(configuration.GetSection(BillingOptions.SectionName));
        services.Configure<FeatureFlags>(configuration.GetSection(FeatureFlags.SectionName));
        var o = configuration.GetSection(BillingOptions.SectionName).Get<BillingOptions>() ?? new BillingOptions();
        if (o.Gateway == "razorpay")
        {
            services.AddHttpClient<IPaymentGateway, RazorpayGateway>(c =>
            {
                c.BaseAddress = new Uri("https://api.razorpay.com/");
                c.Timeout = TimeSpan.FromSeconds(15);
            });
        }
        else
        {
            if (env.IsProduction())
            {
                throw new InvalidOperationException("Billing:Gateway must be razorpay in Production.");
            }

            services.AddSingleton<FakePaymentGateway>();
            services.AddSingleton<IPaymentGateway>(sp => sp.GetRequiredService<FakePaymentGateway>());
        }

        return services;
    }
}

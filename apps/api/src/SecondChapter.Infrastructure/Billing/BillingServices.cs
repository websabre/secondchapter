using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Billing;
using SecondChapter.Infrastructure.Persistence;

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

    /// <summary>Prices in paise, GST included (owner decision 2026-12-04: ₹399 a month, ₹99 a week).</summary>
    public long PlusMonthPricePaise { get; set; } = 39900;
    public long PlusWeekPricePaise { get; set; } = 9900;

    /// <summary>
    /// Version of the plan terms shown before payment (docs/billing/plan-terms.md). Raise it whenever the price,
    /// renewal, cancellation or refund wording changes: checkout then refuses an older version, so no one pays
    /// under terms they did not see.
    /// </summary>
    public int TermsVersion { get; set; } = 2;

    /// <summary>Days before an automatic renewal that the member gets an in-app reminder.</summary>
    public int RenewalReminderDays { get; set; } = 3;

    /// <summary>Reply guarantee: contacts (distinct verified, active people) needed in the window before it applies.</summary>
    public int GuaranteeMinContacts { get; set; } = 3;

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

    /// <summary>
    /// Pilot: everyone gets Plus at no charge, regardless of gender (owner decision 2026-12-04). While on, the plan
    /// screen says so and checkout is closed, so no one pays for what is free.
    /// </summary>
    public bool FreePlusForAll { get; set; }

    /// <summary>
    /// When the free-Plus pilot is planned to end, shown to members as <c>pilotEndsAt</c>. Information only: it does
    /// not switch <see cref="FreePlusForAll"/> off. Unset (or past) means no date is shown. TODO(owner): pilot length.
    /// </summary>
    public DateTimeOffset? FreePlusUntil { get; set; }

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

/// <summary>
/// Account deletion (FR-70): stop every automatic renewal at the gateway before our records go, so a deleted member is
/// never charged again by Razorpay. An App Store subscription cannot be cancelled by the server: only the member can,
/// in Apple's settings, and the iOS app says so before deletion. If Apple renews it afterwards, the payment is recorded
/// detached (BillingService, "billing.paid_after_deletion") and Apple handles any refund. Runs first in <see cref="Jobs.MemberDeletionJob"/>; if the gateway cannot be reached the job fails
/// and the hourly sweep retries it (and the failed-job alert fires), still well inside 24 hours.
/// </summary>
internal sealed class BillingMemberEraser(AppDbContext db, IPaymentGateway gateway, TimeProvider clock, ILogger<BillingMemberEraser> logger)
    : Jobs.IMemberDataEraser
{
    public async Task EraseAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var renewing = await db.Subscriptions
            .Where(s => s.MemberId == memberId && s.Status == SubscriptionStatus.Active && s.GatewaySubscriptionId != null && s.Store == PaymentStore.Razorpay)
            .ToListAsync(cancellationToken);
        foreach (var s in renewing)
        {
            await gateway.CancelSubscriptionAsync(s.GatewaySubscriptionId!, cancellationToken);
            s.Cancel(clock.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken); // recorded one by one, so a retry never cancels twice
            logger.LogInformation("Cancelled gateway subscription {SubscriptionId} for a deleted member", s.Id);
        }
    }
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

        services.AddScoped<Jobs.IMemberDataEraser, BillingMemberEraser>();

        services.Configure<Apple.AppleStoreOptions>(configuration.GetSection(Apple.AppleStoreOptions.SectionName));
        var apple = configuration.GetSection(Apple.AppleStoreOptions.SectionName).Get<Apple.AppleStoreOptions>() ?? new Apple.AppleStoreOptions();
        if (apple.Enabled && o.Plans().All(p => apple.ProductFor(p.Code) is null))
        {
            throw new InvalidOperationException("AppleStore:Enabled needs at least one AppleStore:Products entry.");
        }

        services.AddSingleton<Apple.AppleSignedData>();
        return services;
    }
}

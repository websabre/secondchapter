namespace SecondChapter.Application.Abstractions;

/// <summary>M9 analytics funnel: increments today's counter for an event (SecondChapter.Domain.Ops.FunnelEvents).
/// Never takes a member id or any content. Failures are swallowed: analytics never breaks a member's action.</summary>
public interface IFunnel
{
    Task RecordAsync(string funnelEvent, CancellationToken cancellationToken = default);
}

/// <summary>Short-lived operational counters (5-minute buckets in Valkey) that feed the alerts.</summary>
public interface IOpsCounters
{
    Task IncrementAsync(string name);

    Task<long> SumAsync(string name, TimeSpan window);
}

public static class OpsCounterNames
{
    public const string OtpSent = "otp.sent";
    public const string OtpFailed = "otp.failed";
    public const string PaymentPaid = "payment.paid";
    public const string PaymentFailed = "payment.failed";
    public const string WebhookRejected = "payment.webhook_rejected";
}

public sealed record Alert(string Key, string Severity, string Title, string Text);

/// <summary>Where alerts and the daily report go (a chat webhook in production; TODO(owner): which channel).</summary>
public interface IAlertSink
{
    Task SendAsync(Alert alert, CancellationToken cancellationToken);
}

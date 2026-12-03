using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Billing;
using SecondChapter.Domain.Matching;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Ops;
using SecondChapter.Domain.Profiles;
using SecondChapter.Domain.Safety;
using SecondChapter.Domain.Support;
using SecondChapter.Domain.Verification;
using SecondChapter.Infrastructure.Persistence;
using StackExchange.Redis;

namespace SecondChapter.Infrastructure.Ops;

public sealed class AlertOptions
{
    public const string SectionName = "Alerts";

    /// <summary>Incoming-webhook URL (Slack, Google Chat or Discord style JSON). Empty: alerts go to the log only.</summary>
    public string WebhookUrl { get; set; } = string.Empty;
    public string Environment { get; set; } = "local";
    public int OtpFailuresMin { get; set; } = 5;
    public double OtpFailureRate { get; set; } = 0.2;
    public int PaymentFailuresMin { get; set; } = 5;
    public int WebhookRejectionsMin { get; set; } = 5;
    public long JobBacklogMax { get; set; } = 100;
    public int DiskPercentMax { get; set; } = 80;
    public string[] DiskPaths { get; set; } = ["/"];
    public int VerificationWaitHoursMax { get; set; } = 48;
    public int RepeatAfterMinutes { get; set; } = 60;
}

internal sealed class PostgresFunnel(AppDbContext db, TimeProvider clock, ILogger<PostgresFunnel> logger) : IFunnel
{
    public async Task RecordAsync(string funnelEvent, CancellationToken cancellationToken = default)
    {
        if (!FunnelEvents.All.Contains(funnelEvent))
        {
            throw new ArgumentException("Unknown funnel event.", nameof(funnelEvent));
        }

        try
        {
            var day = MemberProfile.TodayInIndia(clock.GetUtcNow());
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO funnel_daily (day, event, count) VALUES ({day}, {funnelEvent}, 1)
                ON CONFLICT (day, event) DO UPDATE SET count = funnel_daily.count + 1
                """, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Funnel event {Event} not recorded", funnelEvent);
        }
    }
}

internal sealed class RedisOpsCounters(IConnectionMultiplexer redis, TimeProvider clock) : IOpsCounters
{
    private static readonly TimeSpan Bucket = TimeSpan.FromMinutes(5);

    private static string Key(string name, long bucket) => $"ops:{name}:{bucket}";

    private long BucketOf(DateTimeOffset t) => t.ToUnixTimeSeconds() / (long)Bucket.TotalSeconds;

    public async Task IncrementAsync(string name)
    {
        try
        {
            var key = Key(name, BucketOf(clock.GetUtcNow()));
            var db = redis.GetDatabase();
            await db.StringIncrementAsync(key);
            await db.KeyExpireAsync(key, TimeSpan.FromHours(3));
        }
        catch (RedisException)
        {
            // Counters feed alerts only; never fail the member's request.
        }
    }

    public async Task<long> SumAsync(string name, TimeSpan window)
    {
        var now = BucketOf(clock.GetUtcNow());
        var from = BucketOf(clock.GetUtcNow() - window);
        var keys = Enumerable.Range(0, (int)(now - from) + 1).Select(i => (RedisKey)Key(name, from + i)).ToArray();
        var values = await redis.GetDatabase().StringGetAsync(keys);
        return values.Sum(v => v.HasValue ? (long)v : 0);
    }
}

/// <summary>Posts {"text": ..., "content": ...} so Slack, Google Chat and Discord incoming webhooks all accept it.</summary>
internal sealed class WebhookAlertSink(HttpClient http, IOptions<AlertOptions> options, ILogger<WebhookAlertSink> logger) : IAlertSink
{
    public async Task SendAsync(Alert alert, CancellationToken cancellationToken)
    {
        var text = $"[{options.Value.Environment}] {alert.Severity.ToUpperInvariant()}: {alert.Title}\n{alert.Text}";
        if (string.IsNullOrEmpty(options.Value.WebhookUrl))
        {
            // No channel configured: log as an error so it still reaches Sentry and the logs.
            logger.LogError("Alert {Key} not delivered (Alerts:WebhookUrl is empty): {Title}", alert.Key, alert.Title);
            return;
        }

        logger.LogWarning("Alert {Key}: {Title}", alert.Key, alert.Title);

        using var r = await http.PostAsJsonAsync(options.Value.WebhookUrl, new { text, content = text }, cancellationToken);
        if (!r.IsSuccessStatusCode)
        {
            logger.LogError("Alert webhook returned {Status}", (int)r.StatusCode);
            throw new HttpRequestException($"Alert webhook returned {(int)r.StatusCode}");
        }
    }
}

/// <summary>Development and tests: keeps alerts in memory (and logs them).</summary>
public sealed class RecordingAlertSink(ILogger<RecordingAlertSink> logger) : IAlertSink
{
    public ConcurrentQueue<Alert> Sent { get; } = new();

    public Task SendAsync(Alert alert, CancellationToken cancellationToken)
    {
        logger.LogWarning("Alert {Key}: {Title}", alert.Key, alert.Title);
        Sent.Enqueue(alert);
        return Task.CompletedTask;
    }
}

/// <summary>Raises an alert at most once per RepeatAfterMinutes for the same key.</summary>
public sealed class AlertService(IAlertSink sink, IConnectionMultiplexer redis, IOptions<AlertOptions> options)
{
    public async Task<bool> RaiseAsync(Alert alert, CancellationToken ct, bool force = false)
    {
        if (!force && !await redis.GetDatabase().StringSetAsync($"alert:sent:{alert.Key}", "1",
                TimeSpan.FromMinutes(options.Value.RepeatAfterMinutes), When.NotExists))
        {
            return false;
        }

        await sink.SendAsync(alert, ct);
        return true;
    }
}

/// <summary>Every 5 minutes: OTP failures, payment failures, rejected webhooks, job backlog, disk, review backlog.</summary>
public sealed class AlertsJob(
    AlertService alerts, IOpsCounters counters, AppDbContext db, IOptions<AlertOptions> options, TimeProvider clock, IServiceProvider services)
{
    public async Task<IReadOnlyList<Alert>> RunAsync(CancellationToken ct = default)
    {
        var o = options.Value;
        var found = new List<Alert>();

        var sent = await counters.SumAsync(OpsCounterNames.OtpSent, TimeSpan.FromMinutes(15));
        var failed = await counters.SumAsync(OpsCounterNames.OtpFailed, TimeSpan.FromMinutes(15));
        if (failed >= o.OtpFailuresMin && failed >= (sent + failed) * o.OtpFailureRate)
        {
            found.Add(new Alert("otp-failures", "critical", "OTP sending is failing",
                $"{failed} of {sent + failed} codes failed to send in the last 15 minutes. Check the WhatsApp/SMS provider (runbook: Alerts)."));
        }

        var payFailed = await counters.SumAsync(OpsCounterNames.PaymentFailed, TimeSpan.FromMinutes(30));
        if (payFailed >= o.PaymentFailuresMin)
        {
            found.Add(new Alert("payment-failures", "warning", "Payments are failing",
                $"{payFailed} payments failed in the last 30 minutes. Check the Razorpay dashboard status."));
        }

        var rejected = await counters.SumAsync(OpsCounterNames.WebhookRejected, TimeSpan.FromMinutes(30));
        if (rejected >= o.WebhookRejectionsMin)
        {
            found.Add(new Alert("webhook-rejected", "warning", "Payment webhooks are being rejected",
                $"{rejected} webhooks failed the signature check in 30 minutes. The webhook secret may be wrong, or someone is probing."));
        }

        if (services.GetService<JobStorage>() is { } storage)
        {
            var stats = storage.GetMonitoringApi().GetStatistics();
            if (stats.Enqueued > o.JobBacklogMax)
            {
                found.Add(new Alert("job-backlog", "warning", "Background jobs are backing up", $"{stats.Enqueued} jobs waiting. Check the Hangfire dashboard and the API logs."));
            }

            if (stats.Failed > 0)
            {
                found.Add(new Alert("job-failed", "warning", "Background jobs failed", $"{stats.Failed} failed jobs in Hangfire. Retry or delete them after checking the error."));
            }
        }

        foreach (var path in o.DiskPaths)
        {
            try
            {
                var drive = new DriveInfo(path);
                var used = 100 - (int)(100.0 * drive.AvailableFreeSpace / drive.TotalSize);
                if (used >= o.DiskPercentMax)
                {
                    found.Add(new Alert($"disk-{path}", "critical", "Disk almost full", $"{path} is {used}% full. Free space before the database stops."));
                }
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
            {
                found.Add(new Alert($"disk-{path}", "warning", "Disk check failed", $"Could not read {path}."));
            }
        }

        var waitCutoff = clock.GetUtcNow().AddHours(-o.VerificationWaitHoursMax);
        var waiting = await db.VerificationCases.CountAsync(c => c.Status == VerificationStatus.Submitted && c.SubmittedAt < waitCutoff, ct);
        if (waiting > 0)
        {
            found.Add(new Alert("verification-backlog", "warning", "Verifications are waiting too long", $"{waiting} cases submitted more than {o.VerificationWaitHoursMax} hours ago."));
        }

        var overdue = await db.Reports.CountAsync(r => r.Status == ReportStatus.Open && r.DueAt < clock.GetUtcNow(), ct);
        if (overdue > 0)
        {
            found.Add(new Alert("reports-overdue", "warning", "Reports past their 24-hour promise", $"{overdue} open reports are overdue."));
        }

        foreach (var a in found)
        {
            await alerts.RaiseAsync(a, ct);
        }

        return found;
    }
}

/// <summary>Daily at 08:00 IST: yesterday in numbers (no names, phones or text). Stored and sent to the alert channel.</summary>
public sealed class HealthReportJob(AppDbContext db, AlertService alerts, IOpsCounters counters, TimeProvider clock)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = false };

    public async Task<Dictionary<string, object>> BuildAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var since = now.AddDays(-1);
        var day = MemberProfile.TodayInIndia(now).AddDays(-1);
        var funnel = await db.FunnelDays.AsNoTracking().Where(f => f.Day == day).ToDictionaryAsync(f => f.Event, f => f.Count, ct);
        var oldestWaiting = await db.VerificationCases.Where(c => c.Status == VerificationStatus.Submitted).MinAsync(c => (DateTimeOffset?)c.SubmittedAt, ct);
        return new Dictionary<string, object>
        {
            ["day"] = day.ToString("yyyy-MM-dd"),
            ["members_total"] = await db.Members.CountAsync(m => m.Status != MemberStatus.PendingDeletion, ct),
            ["members_active_24h"] = await db.Members.CountAsync(m => m.LastActiveAt >= since, ct),
            ["members_paused"] = await db.Members.CountAsync(m => m.Status == MemberStatus.Paused, ct),
            ["deletions_pending"] = await db.Members.CountAsync(m => m.Status == MemberStatus.PendingDeletion, ct),
            ["funnel"] = FunnelEvents.All.ToDictionary(e => e, e => funnel.GetValueOrDefault(e)),
            ["verification_queue"] = await db.VerificationCases.CountAsync(c => c.Status == VerificationStatus.Submitted || c.Status == VerificationStatus.InReview || c.Status == VerificationStatus.Appealed, ct),
            ["verification_oldest_waiting_hours"] = oldestWaiting is { } o ? (int)(now - o).TotalHours : 0,
            ["photos_waiting_review"] = await db.Photos.CountAsync(p => p.Status == ModerationStatus.Pending || p.Status == ModerationStatus.Appealed, ct),
            ["reports_open"] = await db.Reports.CountAsync(r => r.Status == ReportStatus.Open, ct),
            ["reports_overdue"] = await db.Reports.CountAsync(r => r.Status == ReportStatus.Open && r.DueAt < now, ct),
            ["tickets_open"] = await db.SupportTickets.CountAsync(t => t.Status == TicketStatus.Open, ct),
            ["tickets_overdue"] = await db.SupportTickets.CountAsync(t => t.Status == TicketStatus.Open && t.ResponseDueAt < now, ct),
            ["matches_24h"] = await db.Matches.CountAsync(m => m.CreatedAt >= since, ct),
            ["messages_24h"] = await db.Messages.CountAsync(m => m.SentAt >= since, ct),
            ["payments_paid_24h"] = await db.Payments.CountAsync(p => p.PaidAt >= since, ct),
            ["payments_failed_24h"] = await db.Payments.CountAsync(p => p.Status == PaymentStatus.Failed && p.CreatedAt >= since, ct),
            ["plus_active"] = await db.Subscriptions.CountAsync(s => s.EndsAt > now && (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Cancelled), ct),
            ["feedback_24h"] = await db.Feedback.CountAsync(f => f.CreatedAt >= since, ct),
            ["feedback_avg_rating_7d"] = Math.Round(await db.Feedback.Where(f => f.CreatedAt >= now.AddDays(-7)).AverageAsync(f => (double?)f.Rating, ct) ?? 0, 1),
            ["otp_failed_24h"] = await counters.SumAsync(OpsCounterNames.OtpFailed, TimeSpan.FromHours(3)),
        };
    }

    public async Task<HealthReport> RunAsync(CancellationToken ct = default)
    {
        var report = await BuildAsync(ct);
        var day = DateOnly.Parse((string)report["day"], System.Globalization.CultureInfo.InvariantCulture);
        var json = JsonSerializer.Serialize(report, Json);
        var row = await db.HealthReports.SingleOrDefaultAsync(r => r.Day == day, ct);
        if (row is null)
        {
            row = HealthReport.Create(day, json, clock.GetUtcNow());
            db.HealthReports.Add(row);
        }
        else
        {
            row.Replace(json, clock.GetUtcNow());
        }

        await db.SaveChangesAsync(ct);
        var funnel = (Dictionary<string, int>)report["funnel"];
        var text = string.Join('\n',
            $"Members: {report["members_total"]} ({report["members_active_24h"]} active in 24h, {report["members_paused"]} paused)",
            $"Funnel {report["day"]}: " + string.Join(" > ", FunnelEvents.All.Select(e => $"{e.Replace('_', ' ')} {funnel[e]}")),
            $"Verification queue: {report["verification_queue"]} (oldest {report["verification_oldest_waiting_hours"]}h); photos to review: {report["photos_waiting_review"]}",
            $"Reports open: {report["reports_open"]} (overdue {report["reports_overdue"]}); tickets open: {report["tickets_open"]} (overdue {report["tickets_overdue"]})",
            $"Matches {report["matches_24h"]}, messages {report["messages_24h"]}; payments {report["payments_paid_24h"]} paid / {report["payments_failed_24h"]} failed; Plus active {report["plus_active"]}",
            $"Feedback: {report["feedback_24h"]} new, average {report["feedback_avg_rating_7d"]}/5 over 7 days");
        await alerts.RaiseAsync(new Alert($"health-report-{report["day"]}", "info", "Daily health report", text), ct, force: true);
        return row;
    }
}

public static class OpsRegistration
{
    public static IServiceCollection AddOps(this IServiceCollection services, IConfiguration configuration, bool development)
    {
        services.Configure<AlertOptions>(configuration.GetSection(AlertOptions.SectionName));
        services.AddScoped<IFunnel, PostgresFunnel>();
        services.AddSingleton<IOpsCounters, RedisOpsCounters>();
        services.AddScoped<AlertService>();
        services.AddScoped<AlertsJob>();
        services.AddScoped<HealthReportJob>();
        var webhook = configuration.GetValue<string>("Alerts:WebhookUrl");
        if (development && string.IsNullOrEmpty(webhook))
        {
            services.AddSingleton<RecordingAlertSink>();
            services.AddSingleton<IAlertSink>(sp => sp.GetRequiredService<RecordingAlertSink>());
        }
        else
        {
            services.AddHttpClient<IAlertSink, WebhookAlertSink>(c => c.Timeout = TimeSpan.FromSeconds(10));
        }

        return services;
    }
}

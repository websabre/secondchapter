using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Billing;
using SecondChapter.Domain.Matching;
using SecondChapter.Domain.Safety;
using SecondChapter.Domain.Support;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Infrastructure.Jobs;

/// <summary>
/// How long working data is kept while an account exists (M8, DPDP storage limitation). Every period is a
/// proposal: TODO(counsel) confirm each one (docs/open-questions.md). Deleted accounts go at once (MemberDeletionJob);
/// verification documents and staff IPs have their own jobs.
/// </summary>
public sealed class RetentionOptions
{
    public const string SectionName = "Retention";
    public int NotificationsDays { get; set; } = 180;
    public int DailyMatchesDays { get; set; } = 30;
    public int ClosedRequestsDays { get; set; } = 365;
    public int RefreshTokensDaysAfterEnd { get; set; } = 30;
    public int ProcessedWebhooksDays { get; set; } = 90;
    public int UnpaidPaymentsDays { get; set; } = 90;
    /// <summary>Support tickets: 12 months after they were opened (owner proposal for counsel, 2026-12-05).</summary>
    public int ClosedTicketsDays { get; set; } = 365;

    /// <summary>
    /// Payment records of deleted accounts (detached, no member id) are kept this long for accounting.
    /// TODO(CA): confirm the period required by company law and GST rules. 8 is a placeholder.
    /// </summary>
    public int AccountingRecordsYears { get; set; } = 8;
    public int ResolvedReportsDays { get; set; } = 730;
}

public sealed record RetentionResult(int Notifications, int DailyMatches, int Passes, int Requests, int RefreshTokens, int Webhooks,
    int UnpaidPayments, int Tickets, int Reports, int AccountingRecords = 0)
{
    public override string ToString() =>
        $"notifications={Notifications};daily_matches={DailyMatches};passes={Passes};requests={Requests};refresh_tokens={RefreshTokens};" +
        $"webhooks={Webhooks};unpaid_payments={UnpaidPayments};tickets={Tickets};reports={Reports};accounting_records={AccountingRecords}";
}

/// <summary>Daily: deletes working data past its retention period, and records the counts (never the content).</summary>
public sealed class DataRetentionJob(AppDbContext db, IOptions<RetentionOptions> options, IAuditWriter audit, TimeProvider clock, ILogger<DataRetentionJob> logger)
{
    public async Task<RetentionResult> RunAsync(CancellationToken ct = default)
    {
        var o = options.Value;
        var now = clock.GetUtcNow();
        var notificationCutoff = now.AddDays(-o.NotificationsDays);
        var requestCutoff = now.AddDays(-o.ClosedRequestsDays);
        var webhookCutoff = now.AddDays(-o.ProcessedWebhooksDays);
        var unpaidCutoff = now.AddDays(-o.UnpaidPaymentsDays);
        var ticketCutoff = now.AddDays(-o.ClosedTicketsDays);
        var reportCutoff = now.AddDays(-o.ResolvedReportsDays);

        var notifications = await db.Notifications.Where(n => n.CreatedAt < notificationCutoff).ExecuteDeleteAsync(ct);
        var dayCutoff = DateOnly.FromDateTime(now.AddDays(-o.DailyMatchesDays).UtcDateTime);
        var dailyMatches = await db.DailyMatches.Where(d => d.Date < dayCutoff).ExecuteDeleteAsync(ct);
        var passCutoff = now - Pass.Lifetime;
        var passes = await db.Passes.Where(p => p.At < passCutoff).ExecuteDeleteAsync(ct);
        var requests = await db.Requests.Where(r => r.SentAt < requestCutoff
            && (r.Status == RequestStatus.Declined || r.Status == RequestStatus.Expired || r.Status == RequestStatus.Withdrawn)).ExecuteDeleteAsync(ct);
        var tokenCutoff = now.AddDays(-o.RefreshTokensDaysAfterEnd);
        var tokens = await db.RefreshTokens.Where(t => t.ExpiresAt < tokenCutoff || (t.RevokedAt != null && t.RevokedAt < tokenCutoff)).ExecuteDeleteAsync(ct);
        var webhooks = await db.ProcessedWebhooks.Where(w => w.ReceivedAt < webhookCutoff).ExecuteDeleteAsync(ct);
        var unpaid = await db.Payments.Where(p => p.CreatedAt < unpaidCutoff
            && (p.Status == PaymentStatus.Created || p.Status == PaymentStatus.Failed)).ExecuteDeleteAsync(ct);
        var tickets = await db.SupportTickets.Where(t => t.Status == TicketStatus.Closed && t.CreatedAt < ticketCutoff).ExecuteDeleteAsync(ct);
        var reports = await db.Reports.Where(r => r.Status == ReportStatus.Resolved && r.ResolvedAt < reportCutoff).ExecuteDeleteAsync(ct);
        var accountingCutoff = now.AddYears(-Math.Max(1, o.AccountingRecordsYears));
        var accounting = await db.Payments.Where(p => p.MemberId == null && p.PaidAt < accountingCutoff).ExecuteDeleteAsync(ct);

        var result = new RetentionResult(notifications, dailyMatches, passes, requests, tokens, webhooks, unpaid, tickets, reports, accounting);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.System, "system", "retention.run", now, null, result.ToString()), cancellationToken: ct);
        logger.LogInformation("Retention run: {Result}", result.ToString());
        return result;
    }
}

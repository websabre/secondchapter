using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SecondChapter.Api.Admin;
using SecondChapter.Api.Common;
using SecondChapter.Api.Features.Auth;
using SecondChapter.Api.Internal;
using SecondChapter.Application.Abstractions;
using SecondChapter.Application.Staff;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Matching;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Messaging;
using SecondChapter.Domain.Safety;
using SecondChapter.Domain.Support;
using SecondChapter.Domain.Verification;
using SecondChapter.Infrastructure.Auth;
using SecondChapter.Infrastructure.Messaging;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Messaging;

/// <summary>FR-60 (report and block, outcome within 24 hours) and FR-90 (support tickets with escalation).</summary>
public static class SafetyEndpoints
{
    public static IEndpointRouteBuilder MapSafetyEndpoints(this IEndpointRouteBuilder app)
    {
        var reports = app.MapGroup("/v1/reports").WithTags("Safety").RequireMember();
        reports.MapPost("/", ReportAsync).WithName("Report").RequireRateLimiting(MemberRateLimits.Reports)
            .WithSummary("Report a member (optionally block at the same time). You see the outcome within 24 hours.").Produces<ReportView>();
        reports.MapGet("/", MyReportsAsync).WithName("MyReports").Produces<IReadOnlyList<ReportView>>();

        var support = app.MapGroup("/v1/support/tickets").WithTags("Support").RequireMember();
        support.MapPost("/", OpenTicketAsync).WithName("OpenTicket").RequireRateLimiting(MemberRateLimits.Support).WithSummary("Returns the ticket number and the stated response time.").Produces<TicketView>();
        support.MapGet("/", MyTicketsAsync).WithName("MyTickets").Produces<IReadOnlyList<TicketView>>();
        support.MapGet("/{id:guid}", MyTicketAsync).WithName("GetTicket").Produces<TicketView>();
        support.MapPost("/{id:guid}/messages", ReplyAsMemberAsync).WithName("ReplyToTicket").RequireRateLimiting(MemberRateLimits.Support).Produces<TicketView>();

        var admin = app.MapGroup("/admin/v1").AddEndpointFilter<InternalOnlyFilter>().RequireStaff(StaffRoles.Support, StaffRoles.Admin).ExcludeFromDescription();
        admin.MapGet("/reports", ReportQueueAsync);
        admin.MapPost("/reports/{id:guid}/resolve", ResolveAsync);
        admin.MapGet("/support/tickets", TicketQueueAsync);
        admin.MapGet("/support/tickets/{id:guid}", TicketAsync);
        admin.MapPost("/support/tickets/{id:guid}/reply", ReplyAsStaffAsync);
        admin.MapPost("/support/tickets/{id:guid}/close", CloseTicketAsync);
        return app;
    }

    public sealed record ReportRequest(Guid MemberId, string? Reason, string? Note, Guid? MatchId, Guid? MessageId, bool AlsoBlock);
    /// <summary>
    /// A report as its reporter sees it. <c>ReportedFirstName</c> is the reported member's first name, sent only in the
    /// reporter's own list and replies; null once that member has asked to delete their account (owner decision J-Q1).
    /// </summary>
    public sealed record ReportView(Guid Id, Guid TargetMemberId, string Reason, string Status, string? Outcome, DateTimeOffset CreatedAt, DateTimeOffset DueAt, DateTimeOffset? ResolvedAt,
        string? ReportedFirstName);
    public sealed record AdminReportView(Guid Id, Guid? ReporterId, Guid TargetMemberId, string TargetName, string Reason, string? Note, bool Automatic,
        string Status, string? Outcome, DateTimeOffset CreatedAt, DateTimeOffset DueAt, bool Overdue, string? FlaggedMessage);
    public sealed record ResolveRequest(string? Outcome, string? Note);
    public sealed record TicketRequest(string? Category, string? Message);
    public sealed record ReplyRequest(string? Message);
    public sealed record TicketMessageView(bool FromStaff, string Body, DateTimeOffset At);
    public sealed record TicketView(Guid Id, string Number, string Category, string Status, DateTimeOffset CreatedAt, DateTimeOffset ResponseDueAt,
        int ResponseHours, bool Escalated, Guid? EscalatedTo, IReadOnlyList<TicketMessageView> Messages);

    private static ReportView View(Report r, string? reportedFirstName) =>
        new(r.Id, r.TargetMemberId, r.Reason, r.Status.ToString().ToLowerInvariant(), r.Outcome, r.CreatedAt, r.DueAt, r.ResolvedAt, reportedFirstName);

    /// <summary>First names of the given members, leaving out anyone whose account is being deleted.</summary>
    private static Task<Dictionary<Guid, string?>> FirstNamesAsync(AppDbContext db, IReadOnlyCollection<Guid> memberIds, CancellationToken ct) =>
        db.Members.AsNoTracking()
            .Where(m => memberIds.Contains(m.Id) && m.Status != MemberStatus.PendingDeletion)
            .Join(db.MemberProfiles, m => m.Id, p => p.MemberId, (m, p) => new { m.Id, p.Name })
            .ToDictionaryAsync(x => x.Id, x => x.Name, ct);

    private static TicketView View(SupportTicket t, int hours) => new(t.Id, t.Reference, t.Category, t.Status.ToString().ToLowerInvariant(), t.CreatedAt,
        t.ResponseDueAt, hours, t.EscalatedAt is not null, t.EscalatedTo, t.Messages.OrderBy(m => m.At).Select(m => new TicketMessageView(m.FromStaff, m.Body, m.At)).ToList());

    private static async Task<IResult> ReportAsync(ReportRequest r, HttpContext http, AppDbContext db, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        if (!await db.Members.AnyAsync(m => m.Id == r.MemberId, ct))
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        Report report;
        try
        {
            report = Report.Create(me.Id, r.MemberId, r.Reason ?? string.Empty, r.Note, r.MatchId, r.MessageId, clock.GetUtcNow());
        }
        catch (ArgumentException ex)
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidReason, ex.Message);
        }

        db.Reports.Add(report);
        if (r.AlsoBlock && !await db.Blocks.AnyAsync(b => b.BlockerId == me.Id && b.BlockedId == r.MemberId, ct))
        {
            db.Blocks.Add(Block.Create(me.Id, r.MemberId, clock.GetUtcNow()));
            foreach (var match in await db.Matches.Include(x => x.Grants)
                .Where(x => (x.MemberA == me.Id && x.MemberB == r.MemberId) || (x.MemberA == r.MemberId && x.MemberB == me.Id)).ToListAsync(ct))
            {
                match.Close(me.Id, clock.GetUtcNow(), blocked: true);
            }
        }

        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{me.Id}", "report.created", clock.GetUtcNow(), $"report:{report.Id}",
            $"reason={report.Reason}"), cancellationToken: ct);
        var names = await FirstNamesAsync(db, [report.TargetMemberId], ct);
        return TypedResults.Ok(View(report, names.GetValueOrDefault(report.TargetMemberId)));
    }

    private static async Task<IResult> MyReportsAsync(HttpContext http, AppDbContext db, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var rows = await db.Reports.AsNoTracking().Where(r => r.ReporterId == me.Id).OrderByDescending(r => r.CreatedAt).Take(100).ToListAsync(ct);
        var names = await FirstNamesAsync(db, rows.Select(r => r.TargetMemberId).Distinct().ToList(), ct);
        return TypedResults.Ok(rows.Select(r => View(r, names.GetValueOrDefault(r.TargetMemberId))).ToList());
    }

    private static async Task<IResult> ReportQueueAsync(string? status, AppDbContext db, MessageCipher cipher, TimeProvider clock, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var open = status != "resolved";
        var rows = await db.Reports.AsNoTracking()
            .Where(r => open ? r.Status == ReportStatus.Open : r.Status == ReportStatus.Resolved)
            .OrderBy(r => r.DueAt).Take(200)
            .Join(db.MemberProfiles, r => r.TargetMemberId, p => p.MemberId, (r, p) => new { r, p.Name })
            .ToListAsync(ct);
        var messageIds = rows.Where(x => x.r.MessageId is not null).Select(x => x.r.MessageId!.Value).ToList();
        // Staff see the flagged message itself (needed to decide); it is decrypted for this screen only, never logged.
        var messages = await db.Messages.AsNoTracking().Where(m => messageIds.Contains(m.Id)).ToDictionaryAsync(m => m.Id, ct);
        return TypedResults.Ok(rows.Select(x => new AdminReportView(x.r.Id, x.r.ReporterId, x.r.TargetMemberId, x.Name ?? "(no name)", x.r.Reason, x.r.Note,
            x.r.ReporterId is null, x.r.Status.ToString().ToLowerInvariant(), x.r.Outcome, x.r.CreatedAt, x.r.DueAt, x.r.IsOverdue(now),
            x.r.MessageId is { } mid && messages.TryGetValue(mid, out var msg) ? cipher.Decrypt(msg.Body) : null)).ToList());
    }

    private static async Task<IResult> ResolveAsync(Guid id, ResolveRequest r, HttpContext http, AppDbContext db, TokenService tokens,
        NotificationService notify, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var staff = StaffActor.From(http);
        var report = await db.Reports.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (report is null)
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        var now = clock.GetUtcNow();
        try
        {
            report.Resolve(staff.Id, r.Outcome ?? string.Empty, r.Note, now);
        }
        catch (ArgumentException)
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidReason, "Choose an outcome.");
        }
        catch (InvalidOperationException ex)
        {
            return ApiErrors.Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, ex.Message);
        }

        switch (report.Outcome)
        {
            case Report.Outcomes.VerificationRevoked:
                var vcase = await db.VerificationCases.SingleOrDefaultAsync(c => c.MemberId == report.TargetMemberId, ct);
                if (vcase?.Status == VerificationStatus.Approved)
                {
                    vcase.Revoke(RevocationReasons.Report, now);
                }

                break;
            case Report.Outcomes.Suspended:
                var target = await db.Members.SingleAsync(m => m.Id == report.TargetMemberId, ct);
                target.Suspend();
                await tokens.RevokeAllForMemberAsync(target.Id, "suspended", ct);
                break;
            case Report.Outcomes.ContentRemoved when report.MessageId is { } mid:
                await db.Messages.Where(m => m.Id == mid).ExecuteDeleteAsync(ct);
                break;
        }

        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Staff, staff.AuditName, "report.resolved", now, $"report:{id}",
            $"outcome={report.Outcome}"), staff.Ip, ct);
        if (report.ReporterId is { } reporter)
        {
            await notify.NotifyAsync(reporter, Notification.Types.ReportOutcome, null, Notification.Targets.Report, report.Id, ct);
        }

        if (report.Outcome == Report.Outcomes.Warned)
        {
            await notify.NotifyAsync(report.TargetMemberId, Notification.Types.SafetyWarning, null, Notification.Targets.Report, report.Id, ct);
        }

        return TypedResults.Ok(new { status = "resolved", outcome = report.Outcome });
    }

    private static async Task<IResult> OpenTicketAsync(TicketRequest r, HttpContext http, AppDbContext db, IOptions<SupportOptions> options, TimeProvider clock, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var hours = options.Value.ResponseHours;
        SupportTicket t;
        try
        {
            t = SupportTicket.Open(me.Id, r.Category ?? string.Empty, r.Message ?? string.Empty, TimeSpan.FromHours(hours), clock.GetUtcNow());
        }
        catch (ArgumentException ex)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, ex.Message);
        }

        db.SupportTickets.Add(t);
        await db.SaveChangesAsync(ct);
        await db.Entry(t).ReloadAsync(ct); // the database assigns the ticket number
        return TypedResults.Ok(View(t, hours));
    }

    private static async Task<IResult> MyTicketsAsync(HttpContext http, AppDbContext db, IOptions<SupportOptions> options, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var rows = await db.SupportTickets.AsNoTracking().Where(t => t.MemberId == me.Id).OrderByDescending(t => t.CreatedAt).Take(50).ToListAsync(ct);
        return TypedResults.Ok(rows.Select(t => View(t, options.Value.ResponseHours)).ToList());
    }

    private static async Task<IResult> MyTicketAsync(Guid id, HttpContext http, AppDbContext db, IOptions<SupportOptions> options, CancellationToken ct)
    {
        var t = await db.SupportTickets.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.MemberId == CurrentMember.From(http).Id, ct);
        return t is null ? ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.") : TypedResults.Ok(View(t, options.Value.ResponseHours));
    }

    private static async Task<IResult> ReplyAsMemberAsync(Guid id, ReplyRequest r, HttpContext http, AppDbContext db, IOptions<SupportOptions> options, TimeProvider clock, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var t = await db.SupportTickets.SingleOrDefaultAsync(x => x.Id == id && x.MemberId == me.Id, ct);
        if (t is null)
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        try
        {
            t.AddMessage(false, me.Id, r.Message ?? string.Empty, clock.GetUtcNow(), TimeSpan.FromHours(options.Value.ResponseHours));
        }
        catch (ArgumentException ex)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, ex.Message);
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(View(t, options.Value.ResponseHours));
    }

    private static async Task<IResult> TicketQueueAsync(string? status, AppDbContext db, IOptions<SupportOptions> options, CancellationToken ct)
    {
        var q = db.SupportTickets.AsNoTracking();
        q = status switch
        {
            "escalated" => q.Where(t => t.EscalatedAt != null && t.Status == TicketStatus.Open),
            "all" => q,
            _ => q.Where(t => t.Status == TicketStatus.Open),
        };
        var rows = await q.OrderBy(t => t.ResponseDueAt).Take(200).ToListAsync(ct);
        return TypedResults.Ok(rows.Select(t => View(t, options.Value.ResponseHours)).ToList());
    }

    private static async Task<IResult> TicketAsync(Guid id, HttpContext http, AppDbContext db, IOptions<SupportOptions> options, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var t = await db.SupportTickets.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (t is null)
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        var staff = StaffActor.From(http);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Staff, staff.AuditName, "support.viewed", clock.GetUtcNow(), $"ticket:{id}"), staff.Ip, ct);
        return TypedResults.Ok(View(t, options.Value.ResponseHours));
    }

    private static async Task<IResult> ReplyAsStaffAsync(Guid id, ReplyRequest r, HttpContext http, AppDbContext db, IOptions<SupportOptions> options,
        NotificationService notify, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var staff = StaffActor.From(http);
        var t = await db.SupportTickets.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (t is null)
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        try
        {
            t.AddMessage(true, staff.Id, r.Message ?? string.Empty, clock.GetUtcNow(), TimeSpan.FromHours(options.Value.ResponseHours));
        }
        catch (ArgumentException ex)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, ex.Message);
        }

        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Staff, staff.AuditName, "support.replied", clock.GetUtcNow(), $"ticket:{id}"), staff.Ip, ct);
        await notify.NotifyAsync(t.MemberId, Notification.Types.SupportReply, null, Notification.Targets.Ticket, t.Id, ct);
        return TypedResults.Ok(View(t, options.Value.ResponseHours));
    }

    private static async Task<IResult> CloseTicketAsync(Guid id, HttpContext http, AppDbContext db, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var staff = StaffActor.From(http);
        var t = await db.SupportTickets.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (t is null)
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        t.Close(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Staff, staff.AuditName, "support.closed", clock.GetUtcNow(), $"ticket:{id}"), staff.Ip, ct);
        return Results.NoContent();
    }
}

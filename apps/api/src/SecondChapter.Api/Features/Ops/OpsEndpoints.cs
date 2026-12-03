using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SecondChapter.Api.Admin;
using SecondChapter.Api.Common;
using SecondChapter.Api.Features.Auth;
using SecondChapter.Application.Abstractions;
using SecondChapter.Application.Staff;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Ops;
using SecondChapter.Infrastructure.Ops;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Ops;

/// <summary>M9: the in-app feedback prompt, and the staff operations views (funnel, health reports, feedback, test alert).</summary>
public static class OpsEndpoints
{
    public static IEndpointRouteBuilder MapOpsEndpoints(this IEndpointRouteBuilder app)
    {
        var fb = app.MapGroup("/v1/feedback").WithTags("Feedback").RequireMember();
        fb.MapGet("/prompt", PromptAsync).WithName("FeedbackPrompt")
            .WithSummary("Whether to ask for feedback now (at most once a month, never in the first 3 days).").Produces<PromptView>();
        fb.MapPost("/", SendAsync).WithName("SendFeedback").RequireRateLimiting(MemberRateLimits.Support)
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status400BadRequest);
        fb.MapPost("/dismiss", DismissAsync).WithName("DismissFeedbackPrompt").Produces(StatusCodes.Status204NoContent);

        var admin = app.MapGroup("/admin/v1/ops").AddEndpointFilter<SecondChapter.Api.Internal.InternalOnlyFilter>().ExcludeFromDescription();
        admin.MapPost("/test-alert", TestAlertAsync).RequireStaff(StaffRoles.Admin);
        admin.MapGet("/funnel", FunnelAsync).RequireStaff(StaffRoles.Support, StaffRoles.Admin);
        admin.MapGet("/health-reports", ReportsAsync).RequireStaff(StaffRoles.Support, StaffRoles.Admin);
        admin.MapPost("/health-reports/run", RunReportAsync).RequireStaff(StaffRoles.Admin);
        admin.MapGet("/feedback", FeedbackAsync).RequireStaff(StaffRoles.Support, StaffRoles.Admin);
        return app;
    }

    public sealed record PromptView(bool Show, string Context);
    public sealed record FeedbackRequest(int Rating, string? Text, string? Context, bool ContactMe);
    public sealed record FunnelRow(string Event, int Count, int? PercentOfPrevious);
    public sealed record FunnelView(DateOnly From, DateOnly To, IReadOnlyList<FunnelRow> Steps);
    public sealed record HealthReportView(DateOnly Day, DateTimeOffset CreatedAt, JsonElement Report);
    public sealed record FeedbackItem(Guid Id, int Rating, string? Text, string Context, Guid? MemberId, DateTimeOffset CreatedAt);

    private static async Task<string> ContextFor(Guid memberId, AppDbContext db, CancellationToken ct) =>
        await db.Payments.AnyAsync(p => p.MemberId == memberId && p.Status == Domain.Billing.PaymentStatus.Paid, ct) ? "after_payment"
        : await db.Matches.AnyAsync(m => m.MemberA == memberId || m.MemberB == memberId, ct) ? "after_first_match"
        : "general";

    private static async Task<IResult> PromptAsync(HttpContext http, AppDbContext db, TimeProvider clock, IConfiguration config, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var now = clock.GetUtcNow();
        var state = await db.FeedbackPromptStates.AsNoTracking().SingleOrDefaultAsync(s => s.MemberId == me.Id, ct);
        var show = me.Status == MemberStatus.Active
            && now - me.CreatedAt >= TimeSpan.FromDays(config.GetValue("Feedback:FirstAfterDays", 3))
            && (state is null || now - state.LastAt >= TimeSpan.FromDays(config.GetValue("Feedback:RepeatAfterDays", 30)));
        return TypedResults.Ok(new PromptView(show, await ContextFor(me.Id, db, ct)));
    }

    private static async Task Touch(Guid memberId, AppDbContext db, DateTimeOffset now, CancellationToken ct)
    {
        var state = await db.FeedbackPromptStates.SingleOrDefaultAsync(s => s.MemberId == memberId, ct);
        if (state is null)
        {
            db.FeedbackPromptStates.Add(FeedbackPromptState.Create(memberId, now));
        }
        else
        {
            state.Touch(now);
        }
    }

    private static async Task<IResult> SendAsync(FeedbackRequest request, HttpContext http, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var now = clock.GetUtcNow();
        Feedback feedback;
        try
        {
            feedback = Feedback.Create(me.Id, request.Rating, request.Text, request.Context ?? await ContextFor(me.Id, db, ct), request.ContactMe, now);
        }
        catch (ArgumentException)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, "Choose 1 to 5 stars; up to 1000 characters.");
        }

        db.Feedback.Add(feedback);
        await Touch(me.Id, db, now, ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> DismissAsync(HttpContext http, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        await Touch(CurrentMember.From(http).Id, db, clock.GetUtcNow(), ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> TestAlertAsync(HttpContext http, AlertService alerts, IAlertSink sink, IOptions<AlertOptions> options,
        IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var staff = StaffActor.From(http);
        var now = clock.GetUtcNow();
        if (sink is not RecordingAlertSink && string.IsNullOrEmpty(options.Value.WebhookUrl))
        {
            return ApiErrors.Problem(StatusCodes.Status502BadGateway, "alert_failed", "No alert channel is configured (Alerts:WebhookUrl).");
        }

        try
        {
            await alerts.RaiseAsync(new Alert("test-" + now.ToUnixTimeSeconds(), "info", "Test alert",
                $"Sent from the staff console at {now:yyyy-MM-dd HH:mm} UTC. If you can read this, alerts reach this channel."), ct, force: true);
        }
        catch (HttpRequestException)
        {
            return ApiErrors.Problem(StatusCodes.Status502BadGateway, "alert_failed", "The alert channel did not accept the message.");
        }

        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Staff, staff.AuditName, "ops.test_alert", now, null), staff.Ip, ct);
        return TypedResults.Ok(new { sent = true, at = now });
    }

    private static async Task<IResult> FunnelAsync(int? days, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var to = MemberProfile.TodayInIndia(clock.GetUtcNow());
        var from = to.AddDays(-Math.Clamp(days ?? 30, 1, 366) + 1);
        var counts = await db.FunnelDays.AsNoTracking().Where(f => f.Day >= from && f.Day <= to)
            .GroupBy(f => f.Event).Select(g => new { g.Key, Count = g.Sum(x => x.Count) }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var steps = new List<FunnelRow>();
        int? previous = null;
        foreach (var e in FunnelEvents.All)
        {
            var c = counts.GetValueOrDefault(e);
            // The waitlist is a separate audience (many join before the app exists), so sign-up is not a share of it.
            steps.Add(new FunnelRow(e, c, previous is > 0 && e != FunnelEvents.SignedUp ? (int)Math.Round(100.0 * c / previous.Value) : null));
            previous = c;
        }

        return TypedResults.Ok(new FunnelView(from, to, steps));
    }

    private static async Task<IResult> ReportsAsync(int? page, AppDbContext db, CancellationToken ct)
    {
        var paging = PageRequest.From(page, 14);
        var total = await db.HealthReports.CountAsync(ct);
        var rows = await db.HealthReports.AsNoTracking().OrderByDescending(r => r.Day).Skip(paging.Skip).Take(paging.PageSize).ToListAsync(ct);
        return TypedResults.Ok(new PagedList<HealthReportView>(
            rows.Select(r => new HealthReportView(r.Day, r.CreatedAt, JsonDocument.Parse(r.Json).RootElement.Clone())).ToList(), paging.Page, paging.PageSize, total));
    }

    private static async Task<IResult> RunReportAsync(HttpContext http, HealthReportJob job, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var staff = StaffActor.From(http);
        var r = await job.RunAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Staff, staff.AuditName, "ops.health_report_run", clock.GetUtcNow(), $"day:{r.Day:yyyy-MM-dd}"), staff.Ip, ct);
        return TypedResults.Ok(new HealthReportView(r.Day, r.CreatedAt, JsonDocument.Parse(r.Json).RootElement.Clone()));
    }

    private static async Task<IResult> FeedbackAsync(int? page, AppDbContext db, CancellationToken ct)
    {
        var paging = PageRequest.From(page, 50);
        var total = await db.Feedback.CountAsync(ct);
        var rows = await db.Feedback.AsNoTracking().OrderByDescending(f => f.CreatedAt).Skip(paging.Skip).Take(paging.PageSize)
            .Select(f => new FeedbackItem(f.Id, f.Rating, f.Text, f.Context, f.MemberId, f.CreatedAt)).ToListAsync(ct);
        return TypedResults.Ok(new PagedList<FeedbackItem>(rows, paging.Page, paging.PageSize, total));
    }
}

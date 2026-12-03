using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Common;
using SecondChapter.Api.Features.Auth;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Common;
using SecondChapter.Domain.Members;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Me;

/// <summary>
/// FR-70 and DPDP: pause, the member's consent records with withdrawal, and a data export (stub: the member's own
/// records as JSON; other people's data is never included).
/// </summary>
public static class PrivacyEndpoints
{
    public const string ExportRateLimitPolicy = "member-export";

    public static IEndpointRouteBuilder MapPrivacyEndpoints(this IEndpointRouteBuilder app)
    {
        var me = app.MapGroup("/v1/me").WithTags("Privacy").RequireMember();
        me.MapPost("/pause", PauseAsync).WithName("PauseAccount")
            .WithSummary("Hide from suggestions and stop new likes and requests. Matches and chat stay. Resume any time.")
            .Produces<PauseState>();
        me.MapPost("/resume", ResumeAsync).WithName("ResumeAccount").Produces<PauseState>();
        me.MapGet("/consents", ListConsentsAsync).WithName("ListConsents").Produces<List<ConsentRecord>>();
        me.MapPost("/consents/{purpose}/withdraw", WithdrawAsync).WithName("WithdrawConsent")
            .WithSummary("Withdraw a consent. 'verification' deletes the verification and any documents; 'account' is withdrawn by deleting the account.")
            .Produces<List<ConsentRecord>>().ProducesProblem(StatusCodes.Status409Conflict);
        me.MapGet("/export", ExportAsync).WithName("ExportMyData").RequireRateLimiting(ExportRateLimitPolicy)
            .WithSummary("Your own data as JSON (stub). Limited to a few a day.")
            .Produces<DataExport>().ProducesProblem(StatusCodes.Status429TooManyRequests);
        return app;
    }

    public sealed record PauseState(string Status);
    public sealed record ConsentRecord(string Purpose, int Version, string Language, string Text, DateTimeOffset GrantedAt, DateTimeOffset? WithdrawnAt);
    public sealed record ExportIdentity(string? Name, string? Gender, string? DateOfBirth, string? FamilyName, string? City, IReadOnlyList<string> Languages, string? Community);
    public sealed record ExportItem(string Kind, string Status, DateTimeOffset At, string? Detail);
    public sealed record DataExport(DateTimeOffset GeneratedAt, Guid MemberId, string Phone, string Language, string Status, DateTimeOffset CreatedAt,
        ExportIdentity Identity, object? ChapterCard, object? Filters, string VerificationStatus, IReadOnlyList<ConsentRecord> Consents,
        IReadOnlyList<ExportItem> Photos, IReadOnlyList<ExportItem> RequestsSent, int RequestsReceived, int Matches, int MessagesSent,
        IReadOnlyList<ExportItem> Reports, IReadOnlyList<ExportItem> SupportTickets, IReadOnlyList<ExportItem> Payments, string Note);

    private static async Task<IResult> PauseAsync(HttpContext http, AppDbContext db, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var member = CurrentMember.From(http);
        if (member.Pause())
        {
            await db.SaveChangesAsync(ct);
            await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{member.Id}", "member.paused", clock.GetUtcNow(), $"member:{member.Id}"), cancellationToken: ct);
        }

        return TypedResults.Ok(new PauseState(Snake(member.Status)));
    }

    private static async Task<IResult> ResumeAsync(HttpContext http, AppDbContext db, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var member = CurrentMember.From(http);
        if (member.Resume(clock.GetUtcNow()))
        {
            await db.SaveChangesAsync(ct);
            await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{member.Id}", "member.resumed", clock.GetUtcNow(), $"member:{member.Id}"), cancellationToken: ct);
        }

        return TypedResults.Ok(new PauseState(Snake(member.Status)));
    }

    private static string Snake(MemberStatus s) => Profile.ProfileProjection.Snake(s);

    private static Task<List<ConsentRecord>> ConsentsAsync(Guid memberId, AppDbContext db, CancellationToken ct) =>
        db.MemberConsents.AsNoTracking().Where(c => c.MemberId == memberId).OrderBy(c => c.GrantedAt)
            .Select(c => new ConsentRecord(c.Purpose, c.Version, c.Language, c.Text, c.GrantedAt, c.WithdrawnAt)).ToListAsync(ct);

    private static async Task<IResult> ListConsentsAsync(HttpContext http, AppDbContext db, CancellationToken ct) =>
        TypedResults.Ok(await ConsentsAsync(CurrentMember.From(http).Id, db, ct));

    private static async Task<IResult> WithdrawAsync(string purpose, HttpContext http, AppDbContext db, IDocumentStore store, IAuditWriter audit,
        TimeProvider clock, CancellationToken ct)
    {
        var member = CurrentMember.From(http);
        if (purpose == MeEndpoints.AccountConsentPurpose)
        {
            // The service can't run without it; withdrawing it is deleting the account (one tap, DELETE /v1/me).
            return ApiErrors.Problem(StatusCodes.Status409Conflict, "delete_account_instead", "To withdraw this consent, delete your account.");
        }

        var now = clock.GetUtcNow();
        var active = await db.MemberConsents.Where(c => c.MemberId == member.Id && c.Purpose == purpose && c.WithdrawnAt == null).ToListAsync(ct);
        if (active.Count == 0)
        {
            return TypedResults.Ok(await ConsentsAsync(member.Id, db, ct));
        }

        if (purpose == "verification")
        {
            // Processing stops: documents are erased from storage (checked), then the case and its outcome go.
            // The member is unverified and hidden until they verify again.
            var verification = await db.VerificationCases.SingleOrDefaultAsync(c => c.MemberId == member.Id, ct);
            if (verification is not null)
            {
                foreach (var key in verification.LiveDocuments.Select(d => d.StorageKey).ToList())
                {
                    await store.DeleteAsync(key, ct);
                    if (await store.ExistsAsync(key, ct))
                    {
                        throw new InvalidOperationException("Verification document still exists after delete.");
                    }
                }

                db.VerificationCases.Remove(verification);
            }
        }

        foreach (var c in active)
        {
            c.Withdraw(now);
        }

        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{member.Id}", "member.consent.withdrawn", now,
            $"member:{member.Id}", $"purpose={purpose}"), cancellationToken: ct);
        return TypedResults.Ok(await ConsentsAsync(member.Id, db, ct));
    }

    private static async Task<IResult> ExportAsync(HttpContext http, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var m = CurrentMember.From(http);
        var id = m.Id;
        PhoneNumber.TryParse(m.Phone, out var phone);
        var p = m.Profile;
        var card = await db.ChapterCards.AsNoTracking().SingleOrDefaultAsync(c => c.MemberId == id, ct);
        var filter = await db.SearchFilters.AsNoTracking().SingleOrDefaultAsync(f => f.MemberId == id, ct);
        var verification = await db.VerificationCases.AsNoTracking().Where(c => c.MemberId == id).Select(c => (Domain.Verification.VerificationStatus?)c.Status).SingleOrDefaultAsync(ct);
        var photos = await db.Photos.AsNoTracking().Where(x => x.MemberId == id)
            .Select(x => new ExportItem("photo", x.Status.ToString(), x.CreatedAt, x.ReasonCode)).ToListAsync(ct);
        var sent = await db.Requests.AsNoTracking().Where(r => r.FromMemberId == id)
            .Select(r => new ExportItem(r.Kind.ToString(), r.Status.ToString(), r.SentAt, null)).ToListAsync(ct);
        var reports = await db.Reports.AsNoTracking().Where(r => r.ReporterId == id)
            .Select(r => new ExportItem("report", r.Status.ToString(), r.CreatedAt, r.Reason + (r.Outcome == null ? "" : " -> " + r.Outcome))).ToListAsync(ct);
        var tickets = await db.SupportTickets.AsNoTracking().Where(t => t.MemberId == id)
            .Select(t => new ExportItem("ticket", t.Status.ToString(), t.CreatedAt, t.Category)).ToListAsync(ct);
        var payments = await db.Payments.AsNoTracking().Where(x => x.MemberId == id)
            .Select(x => new ExportItem("payment", x.Status.ToString(), x.CreatedAt, x.PlanCode + " " + x.AmountPaise + " paise")).ToListAsync(ct);

        var export = new DataExport(
            clock.GetUtcNow(), id, phone.E164, m.Language, Snake(m.Status), m.CreatedAt,
            new ExportIdentity(p.Name, p.Gender?.ToString().ToLowerInvariant(), p.DateOfBirth?.ToString("yyyy-MM-dd"), p.FamilyName, p.CityCode, p.Languages, p.Community),
            card is null ? null : new
            {
                card.MaritalStatus, card.Children, card.ChildrenLiveWith, card.LivingArrangement, card.Obligations, card.Relocation,
                card.NonNegotiables, card.OneLine,
            },
            filter is null ? null : new { filter.CityCode, filter.RadiusKm, filter.AgeMin, filter.AgeMax, filter.Languages, filter.Children, filter.Community },
            verification is { } v ? Profile.ProfileProjection.Snake(v) : "not_started",
            await ConsentsAsync(id, db, ct),
            photos, sent,
            await db.Requests.CountAsync(r => r.ToMemberId == id, ct),
            await db.Matches.CountAsync(x => x.MemberA == id || x.MemberB == id, ct),
            await db.Messages.CountAsync(x => x.SenderId == id, ct),
            reports, tickets, payments,
            // TODO(owner/counsel): a full export (message text, photos as files) delivered as a download link; this is the stub.
            "This is your data as we hold it today. Photos and messages are listed by count; ask Help and support for copies. Verification documents are deleted after review and are not kept.");
        http.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(export);
    }
}

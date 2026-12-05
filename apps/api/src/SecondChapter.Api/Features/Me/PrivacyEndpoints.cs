using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Common;
using SecondChapter.Api.Features.Auth;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Common;
using SecondChapter.Domain.Members;
using SecondChapter.Infrastructure.Messaging;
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
            .WithSummary("Your own data as JSON: profile, Chapter Card, matches, your own messages, requests and payments. Other members' data and internal moderation notes are left out. Limited to a few a day.")
            .Produces<DataExport>().ProducesProblem(StatusCodes.Status429TooManyRequests);
        return app;
    }

    public sealed record PauseState(string Status);
    public sealed record ConsentRecord(string Purpose, int Version, string Language, string Text, DateTimeOffset GrantedAt, DateTimeOffset? WithdrawnAt);
    public sealed record ExportIdentity(string? Name, string? Gender, string? DateOfBirth, string? FamilyName, string? City, IReadOnlyList<string> Languages, string? Community);
    public sealed record ExportItem(string Kind, string Status, DateTimeOffset At, string? Detail);
    /// <summary>
    /// The member's own data (owner/counsel scope, 2026-12-05). Other members appear only as an opaque match reference
    /// (never their name, photos, card or messages), and internal moderation notes and flags are left out.
    /// </summary>
    public sealed record DataExport(int FormatVersion, DateTimeOffset GeneratedAt, Guid MemberId, string Phone, string Language, string Status, DateTimeOffset CreatedAt,
        ExportIdentity Identity, object? ChapterCard, object? Filters, string VerificationStatus, IReadOnlyList<ConsentRecord> Consents,
        IReadOnlyList<ExportItem> Photos, IReadOnlyList<ExportMatch> Matches, IReadOnlyList<ExportMessage> MyMessages, bool MessagesTruncated,
        IReadOnlyList<ExportRequest> RequestsSent, IReadOnlyList<ExportRequest> RequestsReceived,
        IReadOnlyList<ExportItem> Reports, IReadOnlyList<ExportItem> SupportTickets, IReadOnlyList<ExportPayment> Payments,
        IReadOnlyList<ExportPlan> Plans, IReadOnlyList<string> NotIncluded, string Note);

    public sealed record ExportMatch(Guid MatchRef, DateTimeOffset CreatedAt, string State, int OpenRung, DateTimeOffset? ClosedAt, bool ClosedByMe);
    public sealed record ExportMessage(Guid MatchRef, DateTimeOffset SentAt, string Text, DateTimeOffset? SeenAt);
    public sealed record ExportRequest(string Kind, string Status, DateTimeOffset SentAt, DateTimeOffset? RespondedAt);
    public sealed record ExportPayment(string Plan, long AmountPaise, long RefundedPaise, string Status, DateTimeOffset CreatedAt, DateTimeOffset? PaidAt, int TermsVersion);
    public sealed record ExportPlan(string Plan, string Status, bool AutoRenew, DateTimeOffset StartedAt, DateTimeOffset EndsAt);

    /// <summary>Most messages in one export; older ones are listed by count (MessagesTruncated).</summary>
    public const int ExportMessageLimit = 10_000;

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

    private static async Task<IResult> ExportAsync(HttpContext http, AppDbContext db, MessageCipher cipher, TimeProvider clock, CancellationToken ct)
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
        var sent = await db.Requests.AsNoTracking().Where(r => r.FromMemberId == id).OrderBy(r => r.SentAt)
            .Select(r => new { r.Kind, r.Status, r.SentAt, r.RespondedAt }).ToListAsync(ct);
        // Received: what happened, never who sent it (that is the other member's data).
        var received = await db.Requests.AsNoTracking().Where(r => r.ToMemberId == id).OrderBy(r => r.SentAt)
            .Select(r => new { r.Kind, r.Status, r.SentAt, r.RespondedAt }).ToListAsync(ct);
        var reports = await db.Reports.AsNoTracking().Where(r => r.ReporterId == id)
            .Select(r => new ExportItem("report", r.Status.ToString(), r.CreatedAt, r.Reason + (r.Outcome == null ? "" : " -> " + r.Outcome))).ToListAsync(ct);
        var tickets = await db.SupportTickets.AsNoTracking().Where(t => t.MemberId == id)
            .Select(t => new ExportItem("ticket", t.Status.ToString(), t.CreatedAt, t.Category)).ToListAsync(ct);
        var payments = await db.Payments.AsNoTracking().Where(x => x.MemberId == id).OrderBy(x => x.CreatedAt)
            .Select(x => new ExportPayment(x.PlanCode, x.AmountPaise, x.RefundedPaise, x.Status.ToString(), x.CreatedAt, x.PaidAt, x.TermsVersion)).ToListAsync(ct);
        var plans = await db.Subscriptions.AsNoTracking().Where(x => x.MemberId == id).OrderBy(x => x.StartedAt)
            .Select(x => new ExportPlan(x.PlanCode, x.Status.ToString(), x.AutoRenew, x.StartedAt, x.EndsAt)).ToListAsync(ct);

        var matchRows = await db.Matches.AsNoTracking().Where(x => x.MemberA == id || x.MemberB == id).OrderBy(x => x.CreatedAt).ToListAsync(ct);
        var matches = matchRows.Select(x => new ExportMatch(x.Id, x.CreatedAt, Profile.ProfileProjection.Snake(x.State), x.OpenRung, x.ClosedAt, x.ClosedBy == id)).ToList();

        // Only messages this member wrote; the other side's messages are theirs. Moderation flags are internal.
        var myMessageCount = await db.Messages.CountAsync(x => x.SenderId == id, ct);
        var rows = await db.Messages.AsNoTracking().Where(x => x.SenderId == id).OrderByDescending(x => x.SentAt).Take(ExportMessageLimit)
            .Select(x => new { x.MatchId, x.SentAt, x.Body, x.SeenAt }).ToListAsync(ct);
        var messages = rows.OrderBy(x => x.SentAt).Select(x => new ExportMessage(x.MatchId, x.SentAt, cipher.Decrypt(x.Body), x.SeenAt)).ToList();

        var export = new DataExport(
            2, clock.GetUtcNow(), id, phone.E164, m.Language, Snake(m.Status), m.CreatedAt,
            new ExportIdentity(p.Name, p.Gender?.ToString().ToLowerInvariant(), p.DateOfBirth?.ToString("yyyy-MM-dd"), p.FamilyName, p.CityCode, p.Languages, p.Community),
            card is null ? null : new
            {
                card.MaritalStatus, card.Children, card.ChildrenLiveWith, card.LivingArrangement, card.Obligations, card.Relocation,
                card.NonNegotiables, card.OneLine,
            },
            filter is null ? null : new { filter.CityCode, filter.RadiusKm, filter.AgeMin, filter.AgeMax, filter.Languages, filter.Children, filter.Community },
            verification is { } v ? Profile.ProfileProjection.Snake(v) : "not_started",
            await ConsentsAsync(id, db, ct),
            photos, matches, messages, myMessageCount > messages.Count,
            sent.Select(r => new ExportRequest(Profile.ProfileProjection.Snake(r.Kind), Profile.ProfileProjection.Snake(r.Status), r.SentAt, r.RespondedAt)).ToList(),
            received.Select(r => new ExportRequest(Profile.ProfileProjection.Snake(r.Kind), Profile.ProfileProjection.Snake(r.Status), r.SentAt, r.RespondedAt)).ToList(),
            reports, tickets, payments, plans,
            [
                "Other members' profiles, photos, names and messages (matches are shown by a reference only)",
                "Who sent you a like or request",
                "Internal moderation notes and flags, and staff notes",
                "Verification documents (deleted when we decided; only the outcome is kept)",
                "Photo files (ask Help and support for copies)",
            ],
            "This is your data as we hold it today.");
        http.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(export);
    }
}

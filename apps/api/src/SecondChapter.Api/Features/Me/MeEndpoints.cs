using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Common;
using SecondChapter.Api.Features.Auth;
using SecondChapter.Application.Abstractions;
using SecondChapter.Application.Consent;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Common;
using SecondChapter.Domain.Members;
using SecondChapter.Infrastructure.Auth;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features;

/// <summary>The signed-in member's own account: profile identity (FR-02), language (FR-03), consents, deletion (FR-70).</summary>
public static class MeEndpoints
{
    public const string AccountConsentPurpose = "account";

    public static IEndpointRouteBuilder MapMeEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/v1/consents/{purpose}", GetConsentText).WithTags("Consent").WithName("GetConsentText")
            .WithSummary("Current consent wording for a purpose, in every language.")
            .Produces<ConsentTextResponse>().ProducesProblem(StatusCodes.Status404NotFound);

        var me = app.MapGroup("/v1/me").WithTags("Me").RequireMember();
        me.MapGet("/", GetMe).WithName("GetMe").Produces<MeResponse>();
        me.MapPut("/language", SetLanguageAsync).WithName("SetLanguage").Produces<MeResponse>().ProducesProblem(StatusCodes.Status400BadRequest);
        me.MapPost("/consents", GrantConsentAsync).WithName("GrantConsent").Produces<MeResponse>().ProducesProblem(StatusCodes.Status400BadRequest);
        me.MapPut("/identity", SetIdentityAsync).WithName("SetIdentity")
            .WithSummary("Name, gender and date of birth, set only by the member. Under 18 is refused.")
            .Produces<MeResponse>().ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);
        me.MapDelete("/", DeleteAsync).WithName("DeleteAccount")
            .WithSummary("Delete the account. Completes within 24 hours; signs out everywhere immediately.")
            .Produces<DeletionScheduled>(StatusCodes.Status202Accepted);
        return app;
    }

    public sealed record ConsentTextResponse(string Purpose, int Version, IReadOnlyDictionary<string, string> Text);
    public sealed record Onboarding(bool NeedsConsent, bool NeedsIdentity, int AccountConsentVersion);
    public sealed record ProfileIdentity(string? Name, string? Gender, string? DateOfBirth);
    public sealed record MeResponse(Guid Id, string Phone, string Language, string Status, DateTimeOffset CreatedAt,
        ProfileIdentity Identity, Onboarding Onboarding, VerificationSummary Verification);

    /// <summary>FR-14: the Clear-to-Match badge. Matches see it from M5; revoked hides the profile.</summary>
    public sealed record VerificationSummary(string Status, bool ClearToMatch, bool HasVerificationConsent);
    public sealed record LanguageRequest(string? Language);
    public sealed record ConsentRequest(string? Purpose, int Version, string? Language);
    public sealed record IdentityRequest(string? Name, string? Gender, string? DateOfBirth);
    public sealed record DeletionScheduled(string Status, DateTimeOffset CompletesBy);

    private static IResult GetConsentText(string purpose)
    {
        var consent = purpose is "waitlist" or AccountConsentPurpose or "verification" ? ConsentCatalog.Latest(purpose) : null;
        return consent is null
            ? ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.UnknownConsent, "Unknown consent.")
            : TypedResults.Ok(new ConsentTextResponse(consent.Purpose, consent.Version, consent.Text));
    }

    private static async Task<IResult> GetMe(HttpContext http, AppDbContext db, CancellationToken ct) =>
        TypedResults.Ok(await ToResponse(CurrentMember.From(http), db, ct));

    private static async Task<IResult> SetLanguageAsync(LanguageRequest request, HttpContext http, AppDbContext db, CancellationToken ct)
    {
        if (request.Language is null || !Member.Languages.Contains(request.Language))
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidLanguage, "Unsupported language.");
        }

        var member = CurrentMember.From(http);
        member.SetLanguage(request.Language);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await ToResponse(member, db, ct));
    }

    private static async Task<IResult> GrantConsentAsync(
        ConsentRequest request, HttpContext http, AppDbContext db, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var consent = request.Purpose is null ? null : ConsentCatalog.Find(request.Purpose, request.Version);
        if (consent is null || consent.Purpose is not (AccountConsentPurpose or "verification"))
        {
            return ApiErrors.BadRequest(ApiErrors.UnknownConsentVersion, "Please update the app.");
        }

        var member = CurrentMember.From(http);
        var language = Member.NormalizeLanguage(request.Language ?? member.Language);
        var now = clock.GetUtcNow();
        db.MemberConsents.Add(MemberConsent.Grant(member.Id, consent.Purpose, consent.Version, language, consent.For(language), now));
        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{member.Id}", "member.consent.granted", now,
            $"member:{member.Id}", $"purpose={consent.Purpose};version={consent.Version}"), cancellationToken: ct);
        return TypedResults.Ok(await ToResponse(member, db, ct));
    }

    private static async Task<IResult> SetIdentityAsync(
        IdentityRequest request, HttpContext http, AppDbContext db, TokenService tokens, IAuditWriter audit, TimeProvider clock,
        IEnumerable<IIdentityChangeListener> listeners, CancellationToken ct)
    {
        var member = CurrentMember.From(http);
        if ((await OnboardingFor(member, db, ct)).NeedsConsent)
        {
            return ApiErrors.Problem(StatusCodes.Status409Conflict, ApiErrors.ConsentRequired, "Please accept the terms first.");
        }

        if (!Enum.TryParse<Gender>(request.Gender, ignoreCase: true, out var gender) || !Enum.IsDefined(gender))
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidGender, "Choose an option.");
        }

        if (!DateOnly.TryParseExact(request.DateOfBirth, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dob))
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidDateOfBirth, "Enter your date of birth.");
        }

        var now = clock.GetUtcNow();
        var actor = $"member:{member.Id}";
        var firstTime = !member.Profile.HasIdentity;
        IReadOnlyList<string> changed;
        try
        {
            changed = member.Profile.SetIdentity(request.Name ?? string.Empty, gender, dob, MemberProfile.TodayInIndia(now), now);
        }
        catch (UnderageException)
        {
            if (firstTime)
            {
                // Sign-up is blocked and nothing about the person is kept: the account is removed now and the
                // audit record says only that a sign-up was blocked (no id, phone or date).
                await tokens.RevokeAllForMemberAsync(member.Id, "underage", ct);
                db.Members.Remove(member);
                await db.SaveChangesAsync(ct);
                await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Anonymous, "anonymous", "member.signup.blocked_underage", now), cancellationToken: ct);
            }
            else
            {
                await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, actor, "member.identity.change_refused", now, actor, "reason=underage"), cancellationToken: ct);
            }

            return ApiErrors.Problem(StatusCodes.Status403Forbidden, ApiErrors.Underage, "Second Chapter is only for people aged 18 and over.");
        }
        catch (ArgumentException ex)
        {
            return ex.ParamName == "name"
                ? ApiErrors.BadRequest(ApiErrors.InvalidName, "Enter your name (up to 80 characters).")
                : ApiErrors.BadRequest(ApiErrors.InvalidDateOfBirth, "Enter your date of birth.");
        }

        if (changed.Count > 0)
        {
            await db.SaveChangesAsync(ct);
            // Field names only, never the values.
            await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, actor,
                firstTime ? "member.identity.set" : "member.identity.changed", now, actor, $"fields={string.Join(',', changed)}"), cancellationToken: ct);
            if (!firstTime)
            {
                foreach (var listener in listeners)
                {
                    await listener.IdentityChangedAsync(member.Id, changed, ct); // M3: verified members go back to review
                }
            }
        }

        return TypedResults.Ok(await ToResponse(member, db, ct));
    }

    private static async Task<IResult> DeleteAsync(
        HttpContext http, AppDbContext db, TokenService tokens, IJobScheduler jobs, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var member = CurrentMember.From(http);
        var now = clock.GetUtcNow();
        member.RequestDeletion(now);
        await db.SaveChangesAsync(ct);
        await tokens.RevokeAllForMemberAsync(member.Id, "account_deleted", ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{member.Id}", "member.deletion.requested", now,
            $"member:{member.Id}"), cancellationToken: ct);
        jobs.EnqueueMemberDeletion(member.Id);
        // TODO(M6): send the deletion confirmation message once notifications exist; the app shows it now.
        return TypedResults.Accepted((string?)null, new DeletionScheduled("pending_deletion", now.AddHours(24)));
    }

    internal static async Task<Onboarding> OnboardingFor(Member member, AppDbContext db, CancellationToken ct)
    {
        var latest = ConsentCatalog.Latest(AccountConsentPurpose);
        var hasConsent = await db.MemberConsents.AnyAsync(c => c.MemberId == member.Id && c.Purpose == AccountConsentPurpose
            && c.Version == latest.Version && c.WithdrawnAt == null, ct);
        return new Onboarding(!hasConsent, !member.Profile.HasIdentity, latest.Version);
    }

    private static async Task<MeResponse> ToResponse(Member m, AppDbContext db, CancellationToken ct)
    {
        PhoneNumber.TryParse(m.Phone, out var phone);
        return new MeResponse(m.Id, phone.Masked, m.Language, m.Status.ToString().ToLowerInvariant(), m.CreatedAt,
            new ProfileIdentity(m.Profile.Name, m.Profile.Gender?.ToString().ToLowerInvariant(),
                m.Profile.DateOfBirth?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            await OnboardingFor(m, db, ct),
            await VerificationFor(m, db, ct));
    }

    private static async Task<VerificationSummary> VerificationFor(Member m, AppDbContext db, CancellationToken ct)
    {
        var c = await db.VerificationCases.AsNoTracking().IgnoreAutoIncludes().SingleOrDefaultAsync(x => x.MemberId == m.Id, ct);
        var consent = await db.MemberConsents.AnyAsync(x => x.MemberId == m.Id && x.Purpose == "verification" && x.WithdrawnAt == null, ct);
        return new VerificationSummary(c is null ? "not_started" : Verification.VerificationView.Name(c.Status), c?.IsClearToMatch == true, consent);
    }
}

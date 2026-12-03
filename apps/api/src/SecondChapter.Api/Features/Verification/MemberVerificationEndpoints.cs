using SecondChapter.Domain.Ops;
using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Common;
using SecondChapter.Api.Features.Auth;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Verification;
using SecondChapter.Infrastructure.Documents;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Persistence;
using SecondChapter.Infrastructure.Verification;

namespace SecondChapter.Api.Features.Verification;

/// <summary>FR-10 to FR-14, member side: consent, ID and selfie check, document upload, submit, appeal.</summary>
public static class MemberVerificationEndpoints
{
    public const string ConsentPurpose = "verification";

    public static IEndpointRouteBuilder MapMemberVerificationEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/v1/verification").WithTags("Verification").RequireMember();
        g.MapGet("/", GetAsync).WithName("GetVerification").Produces<VerificationView>();
        g.MapPost("/start", StartAsync).WithName("StartVerification")
            .WithSummary("Choose divorced, widowed or legally separated. Needs the verification consent.")
            .Produces<VerificationView>().ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        g.MapPost("/identity/session", StartIdentityAsync).WithName("StartIdentityCheck").Produces<IdentitySession>();
        g.MapPost("/identity/complete", CompleteIdentityAsync).WithName("CompleteIdentityCheck").Produces<VerificationView>();
        g.MapPost("/identity/human-review", HumanReviewAsync).WithName("RequestHumanIdentityReview")
            .WithSummary("After a failed selfie check: a person compares an ID photo and a selfie instead.").Produces<VerificationView>();
        g.MapPost("/documents", UploadAsync).WithName("UploadVerificationDocument").RequireRateLimiting(MemberRateLimits.Uploads)
            .WithSummary("JPEG, PNG or PDF up to 10 MB. Encrypted before storage; deleted after review.")
            .DisableAntiforgery() // bearer-token API, no cookies: CSRF does not apply
            .Accepts<IFormFile>("multipart/form-data")
            .Produces<VerificationView>().ProducesProblem(StatusCodes.Status400BadRequest);
        g.MapPost("/submit", SubmitAsync).WithName("SubmitVerification").Produces<VerificationView>();
        g.MapPost("/appeal", AppealAsync).WithName("AppealVerification").Produces<VerificationView>();
        return app;
    }

    public sealed record StartRequest(string? Claim);
    public sealed record IdentitySession(string SessionId, string Provider);
    public sealed record CompleteIdentityRequest(string? SessionId, string? FakeOutcome);
    public sealed record AppealRequest(string? Note);

    private static async Task<VerificationCase?> CaseOf(Member m, AppDbContext db, CancellationToken ct) =>
        await db.VerificationCases.SingleOrDefaultAsync(c => c.MemberId == m.Id, ct);

    private static async Task<IResult> GetAsync(HttpContext http, AppDbContext db, VerificationAvailability availability, CancellationToken ct) =>
        TypedResults.Ok(VerificationView.From(await CaseOf(CurrentMember.From(http), db, ct), availability.Enabled));

    private static async Task<IResult> StartAsync(StartRequest request, HttpContext http, AppDbContext db,
        VerificationAvailability availability, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        if (!availability.Enabled)
        {
            return Unavailable();
        }

        if (!VerificationView.TryParseClaim(request.Claim, out var claim))
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidClaim, "Choose divorced, widowed or legally separated.");
        }

        var member = CurrentMember.From(http);
        if (!await db.MemberConsents.AnyAsync(c => c.MemberId == member.Id && c.Purpose == ConsentPurpose && c.WithdrawnAt == null, ct))
        {
            return ApiErrors.Problem(StatusCodes.Status409Conflict, ApiErrors.ConsentRequired, "Please agree to the verification terms first.");
        }

        var now = clock.GetUtcNow();
        var c = await CaseOf(member, db, ct);
        if (c is null)
        {
            c = VerificationCase.Start(member.Id, claim, now);
            db.VerificationCases.Add(c);
        }
        else
        {
            try
            {
                c.ChangeClaim(claim, now);
            }
            catch (VerificationTransitionException ex)
            {
                return InvalidState(ex);
            }
        }

        await db.SaveChangesAsync(ct);
        await Audit(audit, member, "verification.started", c, clock, $"claim={VerificationView.Name(claim)}", ct);
        return TypedResults.Ok(VerificationView.From(c, true));
    }

    private static async Task<IResult> StartIdentityAsync(HttpContext http, AppDbContext db, VerificationAvailability availability,
        IServiceProvider services, TimeProvider clock, CancellationToken ct)
    {
        if (!availability.Enabled)
        {
            return Unavailable();
        }

        var member = CurrentMember.From(http);
        var c = await CaseOf(member, db, ct);
        if (c is null)
        {
            return NotStarted();
        }

        var provider = services.GetRequiredService<IIdentityCheckProvider>();
        var session = await provider.StartSessionAsync(member.Id, ct);
        try
        {
            c.StartIdentityCheck(session, clock.GetUtcNow());
        }
        catch (VerificationTransitionException ex)
        {
            return InvalidState(ex);
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(new IdentitySession(session, provider.Name));
    }

    private static async Task<IResult> CompleteIdentityAsync(CompleteIdentityRequest request, HttpContext http, AppDbContext db,
        VerificationAvailability availability, IServiceProvider services, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        if (!availability.Enabled)
        {
            return Unavailable();
        }

        var member = CurrentMember.From(http);
        var c = await CaseOf(member, db, ct);
        if (c is null || c.IdentitySessionId is null || c.IdentitySessionId != request.SessionId)
        {
            return ApiErrors.Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, "Start the check again.");
        }

        var outcome = await services.GetRequiredService<IIdentityCheckProvider>().GetResultAsync(c.IdentitySessionId, request.FakeOutcome, ct);
        if (outcome == IdentityCheckOutcome.Pending)
        {
            return TypedResults.Ok(VerificationView.From(c, true));
        }

        try
        {
            c.RecordIdentityResult(outcome == IdentityCheckOutcome.Passed, clock.GetUtcNow());
        }
        catch (VerificationTransitionException ex)
        {
            return InvalidState(ex);
        }

        await db.SaveChangesAsync(ct);
        await Audit(audit, member, outcome == IdentityCheckOutcome.Passed ? "verification.identity.passed" : "verification.identity.failed",
            c, clock, $"attempt={c.IdentityAttempts}", ct);
        return TypedResults.Ok(VerificationView.From(c, true));
    }

    private static async Task<IResult> HumanReviewAsync(HttpContext http, AppDbContext db, VerificationAvailability availability,
        IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        if (!availability.Enabled)
        {
            return Unavailable();
        }

        var member = CurrentMember.From(http);
        var c = await CaseOf(member, db, ct);
        if (c is null)
        {
            return NotStarted();
        }

        try
        {
            c.RequestHumanIdentityReview(clock.GetUtcNow());
        }
        catch (VerificationTransitionException ex)
        {
            return InvalidState(ex);
        }

        await db.SaveChangesAsync(ct);
        await Audit(audit, member, "verification.identity.human_review_requested", c, clock, null, ct);
        return TypedResults.Ok(VerificationView.From(c, true));
    }

    private static async Task<IResult> UploadAsync(HttpContext http, AppDbContext db, VerificationAvailability availability,
        IServiceProvider services, IJobScheduler jobs, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        if (!availability.Enabled)
        {
            return Unavailable();
        }

        var member = CurrentMember.From(http);
        var c = await CaseOf(member, db, ct);
        if (c is null)
        {
            return NotStarted();
        }

        if (!http.Request.HasFormContentType)
        {
            return BadDocument();
        }

        var form = await http.Request.ReadFormAsync(ct);
        var file = form.Files.GetFile("file");
        var kind = form["kind"].ToString();
        if (file is null || !DocumentKinds.All.Contains(kind) || file.Length is <= 0 or > VerificationDocument.MaxBytes
            || !VerificationDocument.AllowedContentTypes.Contains(file.ContentType))
        {
            return BadDocument();
        }

        byte[] bytes;
        using (var buffer = new MemoryStream((int)file.Length))
        {
            await file.CopyToAsync(buffer, ct);
            bytes = buffer.ToArray();
        }

        if (!DocumentCipher.LooksLike(bytes, file.ContentType))
        {
            return BadDocument(); // the bytes are not the declared JPEG/PNG/PDF
        }

        var now = clock.GetUtcNow();
        var document = VerificationDocument.Create(c.Id, kind, file.ContentType, bytes.LongLength, now);
        IReadOnlyList<VerificationDocument> replaced;
        try
        {
            replaced = c.AddDocument(document, now);
        }
        catch (VerificationTransitionException ex)
        {
            return InvalidState(ex);
        }

        await services.GetRequiredService<IDocumentStore>().PutAsync(document.StorageKey, bytes, file.ContentType, ct);
        Array.Clear(bytes);
        await db.SaveChangesAsync(ct);
        foreach (var old in replaced)
        {
            jobs.EnqueueDocumentDeletion(old.Id);
        }

        await Audit(audit, member, "verification.document.uploaded", c, clock, $"kind={kind};bytes={document.SizeBytes}", ct);
        return TypedResults.Ok(VerificationView.From(c, true));
    }

    private static async Task<IResult> SubmitAsync(HttpContext http, AppDbContext db, VerificationAvailability availability,
        IAuditWriter audit, TimeProvider clock, IFunnel funnel, CancellationToken ct)
    {
        if (!availability.Enabled)
        {
            return Unavailable();
        }

        var member = CurrentMember.From(http);
        var c = await CaseOf(member, db, ct);
        if (c is null)
        {
            return NotStarted();
        }

        var firstSubmission = c.SubmittedAt is null;
        try
        {
            c.Submit(clock.GetUtcNow());
        }
        catch (VerificationTransitionException ex)
        {
            return InvalidState(ex);
        }

        await db.SaveChangesAsync(ct);
        await Audit(audit, member, "verification.submitted", c, clock, $"identity={VerificationView.Name(c.IdentityCheck)}", ct);
        if (firstSubmission)
        {
            await funnel.RecordAsync(FunnelEvents.VerificationSubmitted, ct);
        }
        return TypedResults.Ok(VerificationView.From(c, true));
    }

    private static async Task<IResult> AppealAsync(AppealRequest request, HttpContext http, AppDbContext db,
        VerificationAvailability availability, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var member = CurrentMember.From(http);
        var c = await CaseOf(member, db, ct);
        if (c is null)
        {
            return NotStarted();
        }

        try
        {
            c.Appeal(request.Note, clock.GetUtcNow());
        }
        catch (VerificationTransitionException ex)
        {
            return InvalidState(ex);
        }

        await db.SaveChangesAsync(ct);
        await Audit(audit, member, "verification.appealed", c, clock, null, ct);
        return TypedResults.Ok(VerificationView.From(c, availability.Enabled));
    }

    private static Task Audit(IAuditWriter audit, Member m, string action, VerificationCase c, TimeProvider clock, string? detail, CancellationToken ct) =>
        audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{m.Id}", action, clock.GetUtcNow(), $"verification:{c.Id}", detail),
            cancellationToken: ct);

    private static IResult Unavailable() =>
        ApiErrors.Problem(StatusCodes.Status503ServiceUnavailable, ApiErrors.VerificationUnavailable, "Verification is not available yet.");

    private static IResult NotStarted() =>
        ApiErrors.Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, "Start verification first.");

    private static IResult InvalidState(VerificationTransitionException ex) =>
        ApiErrors.Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, ex.Message);

    private static IResult BadDocument() =>
        ApiErrors.BadRequest(ApiErrors.InvalidDocument, "Upload a clear photo (JPEG or PNG) or a PDF, up to 10 MB.");
}

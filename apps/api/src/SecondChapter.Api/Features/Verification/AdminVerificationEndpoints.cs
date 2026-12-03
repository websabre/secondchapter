using SecondChapter.Domain.Ops;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Admin;
using SecondChapter.Api.Common;
using SecondChapter.Api.Internal;
using SecondChapter.Application.Abstractions;
using SecondChapter.Application.Staff;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Verification;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Verification;

/// <summary>
/// FR-12/FR-100, reviewer side. Internal port only; the staff member is re-checked on every call; every view,
/// document view and decision is audited with the reviewer's IP. Documents can be opened only by the reviewer
/// who has the case in review. A person always decides; OCR only gives hints.
/// </summary>
public static class AdminVerificationEndpoints
{
    public static IEndpointRouteBuilder MapAdminVerificationEndpoints(this IEndpointRouteBuilder app)
    {
        var reviewers = app.MapGroup("/admin/v1/verifications")
            .AddEndpointFilter<InternalOnlyFilter>()
            .ExcludeFromDescription();

        var review = reviewers.MapGroup("").RequireStaff(StaffRoles.Reviewer, StaffRoles.Admin);
        review.MapGet("/", ListAsync);
        review.MapGet("/{id:guid}", DetailAsync);
        review.MapPost("/{id:guid}/claim", ClaimAsync);
        review.MapGet("/{id:guid}/documents/{documentId:guid}", DocumentAsync);
        review.MapGet("/{id:guid}/documents/{documentId:guid}/ocr", OcrAsync);
        review.MapPost("/{id:guid}/approve", ApproveAsync);
        review.MapPost("/{id:guid}/reject", RejectAsync);
        review.MapPost("/{id:guid}/request-info", RequestInfoAsync);

        // FR-14: revoke on report (support handles reports) or by an admin.
        reviewers.MapPost("/{id:guid}/revoke", RevokeAsync).RequireStaff(StaffRoles.Support, StaffRoles.Admin);
        return app;
    }

    public sealed record QueueItem(Guid Id, string MemberName, string Claim, string Status, string IdentityCheck,
        DateTimeOffset? SubmittedAt, bool ClaimedByMe, bool ClaimedByOther);

    public sealed record CaseDetail(Guid Id, Guid MemberId, string MemberName, string? Gender, string? DateOfBirth, string Claim,
        string Status, string IdentityCheck, int IdentityAttempts, string RequiredDocument, bool ClaimedByMe, Guid? ReviewerId,
        string? ReasonCode, string? MessageToMember, string? AppealNote, DateTimeOffset? SubmittedAt, DateTimeOffset? DecidedAt,
        IReadOnlyList<DocumentItem> Documents, IReadOnlyList<string> RejectionReasons, IReadOnlyList<string> RevocationReasons);

    public sealed record DocumentItem(Guid Id, string Kind, string ContentType, long SizeBytes, DateTimeOffset UploadedAt,
        bool Available, DateTimeOffset? DeletionVerifiedAt);

    public sealed record DecisionRequest(string? Reason, string? Message);

    private static async Task<IResult> ListAsync(string? view, int? page, int? pageSize, HttpContext http, AppDbContext db, CancellationToken ct)
    {
        var staff = StaffActor.From(http);
        var paging = PageRequest.From(page, pageSize);
        IQueryable<VerificationCase> q = db.VerificationCases.AsNoTracking().IgnoreAutoIncludes();
        q = view == "all"
            ? q.Where(c => c.Status != VerificationStatus.Draft)
            : q.Where(c => c.Status == VerificationStatus.Submitted || c.Status == VerificationStatus.Appealed
                           || (c.Status == VerificationStatus.InReview && c.ReviewerId == staff.Id));
        q = q.OrderBy(c => c.SubmittedAt); // oldest first: nobody waits longest

        var total = await q.CountAsync(ct);
        var rows = await q.Skip(paging.Skip).Take(paging.PageSize)
            .Join(db.MemberProfiles, c => c.MemberId, p => p.MemberId, (c, p) => new { c, p.Name })
            .ToListAsync(ct);
        var items = rows.Select(r => new QueueItem(r.c.Id, r.Name ?? "(no name)", VerificationView.Name(r.c.Claim), VerificationView.Name(r.c.Status),
            VerificationView.Name(r.c.IdentityCheck), r.c.SubmittedAt, r.c.ReviewerId == staff.Id && r.c.Status == VerificationStatus.InReview,
            r.c.ReviewerId != null && r.c.ReviewerId != staff.Id && r.c.Status == VerificationStatus.InReview)).ToList();
        return TypedResults.Ok(new PagedList<QueueItem>(items, paging.Page, paging.PageSize, total));
    }

    private static async Task<IResult> DetailAsync(Guid id, HttpContext http, AppDbContext db, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var staff = StaffActor.From(http);
        var c = await db.VerificationCases.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (c is null)
        {
            return NotFound();
        }

        var profile = await db.MemberProfiles.AsNoTracking().SingleAsync(p => p.MemberId == c.MemberId, ct);
        await Audit(audit, staff, "verification.viewed", c, clock, null, ct);
        return TypedResults.Ok(new CaseDetail(c.Id, c.MemberId, profile.Name ?? "(no name)", profile.Gender?.ToString().ToLowerInvariant(),
            profile.DateOfBirth?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), VerificationView.Name(c.Claim), VerificationView.Name(c.Status),
            VerificationView.Name(c.IdentityCheck), c.IdentityAttempts, VerificationCase.RequiredDocumentKind(c.Claim),
            c.Status == VerificationStatus.InReview && c.ReviewerId == staff.Id, c.ReviewerId, c.ReasonCode, c.MessageToMember, c.AppealNote,
            c.SubmittedAt, c.DecidedAt,
            c.Documents.OrderBy(d => d.UploadedAt).Select(d => new DocumentItem(d.Id, d.Kind, d.ContentType, d.SizeBytes, d.UploadedAt,
                d.DeletedAt is null && !d.PendingDeletion, d.DeletionVerifiedAt)).ToList(),
            RejectionReasons.All, RevocationReasons.All));
    }

    private static Task<IResult> ClaimAsync(Guid id, HttpContext http, AppDbContext db, IAuditWriter audit, TimeProvider clock, CancellationToken ct) =>
        Decide(id, http, db, audit, clock, "verification.claimed", null, (c, staff, now) => c.StartReview(staff.Id, now), ct);

    private static async Task<IResult> ApproveAsync(Guid id, HttpContext http, AppDbContext db, IAuditWriter audit, TimeProvider clock,
        IJobScheduler jobs, IFunnel funnel, CancellationToken ct)
    {
        var approved = false;
        var result = await Decide(id, http, db, audit, clock, "verification.approved", null, (c, staff, now) => c.Approve(staff.Id, now), ct,
            after: c =>
            {
                approved = true;
                foreach (var d in c.Documents.Where(d => d.PendingDeletion))
                {
                    jobs.EnqueueDocumentDeletion(d.Id); // delete straight away after approval
                }
            });
        if (approved)
        {
            await funnel.RecordAsync(FunnelEvents.Verified, ct);
        }

        return result;
    }

    private static Task<IResult> RejectAsync(Guid id, DecisionRequest request, HttpContext http, AppDbContext db, IAuditWriter audit,
        TimeProvider clock, CancellationToken ct) =>
        !RejectionReasons.All.Contains(request.Reason ?? string.Empty)
            ? Task.FromResult(ApiErrors.BadRequest(ApiErrors.InvalidReason, "Choose a reason."))
            : Decide(id, http, db, audit, clock, "verification.rejected", $"reason={request.Reason}",
                (c, staff, now) => c.Reject(staff.Id, request.Reason!, request.Message, now), ct);

    private static Task<IResult> RequestInfoAsync(Guid id, DecisionRequest request, HttpContext http, AppDbContext db, IAuditWriter audit,
        TimeProvider clock, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(request.Message)
            ? Task.FromResult(ApiErrors.BadRequest(ApiErrors.Validation, "Say what the member should send."))
            : Decide(id, http, db, audit, clock, "verification.info_requested", null,
                (c, staff, now) => c.RequestInfo(staff.Id, request.Message!, now), ct);

    private static Task<IResult> RevokeAsync(Guid id, DecisionRequest request, HttpContext http, AppDbContext db, IAuditWriter audit,
        TimeProvider clock, CancellationToken ct) =>
        !RevocationReasons.All.Contains(request.Reason ?? string.Empty)
            ? Task.FromResult(ApiErrors.BadRequest(ApiErrors.InvalidReason, "Choose a reason."))
            : Decide(id, http, db, audit, clock, "verification.revoked", $"reason={request.Reason}",
                (c, _, now) => c.Revoke(request.Reason!, now), ct);

    private static async Task<IResult> DocumentAsync(Guid id, Guid documentId, HttpContext http, AppDbContext db, IServiceProvider services,
        IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var (c, doc, error) = await ReviewableDocument(id, documentId, http, db, ct);
        if (error is not null)
        {
            return error;
        }

        var bytes = await services.GetRequiredService<IDocumentStore>().GetAsync(doc!.StorageKey, ct);
        if (bytes is null)
        {
            return NotFound();
        }

        await Audit(audit, StaffActor.From(http), "verification.document.viewed", c!, clock, $"document={doc.Id};kind={doc.Kind}", ct);
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Headers.XContentTypeOptions = "nosniff";
        return Results.File(bytes, doc.ContentType, enableRangeProcessing: false);
    }

    private static async Task<IResult> OcrAsync(Guid id, Guid documentId, HttpContext http, AppDbContext db, IServiceProvider services,
        IDocumentOcr ocr, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var (c, doc, error) = await ReviewableDocument(id, documentId, http, db, ct);
        if (error is not null)
        {
            return error;
        }

        var bytes = await services.GetRequiredService<IDocumentStore>().GetAsync(doc!.StorageKey, ct);
        if (bytes is null)
        {
            return NotFound();
        }

        // Hints go to the reviewer's screen only: never stored, never logged.
        var hints = await ocr.ReadAsync(bytes, doc.ContentType, ct);
        await Audit(audit, StaffActor.From(http), "verification.document.ocr_viewed", c!, clock, $"document={doc.Id}", ct);
        http.Response.Headers.CacheControl = "no-store";
        return TypedResults.Ok(hints);
    }

    private static async Task<(VerificationCase? Case, VerificationDocument? Doc, IResult? Error)> ReviewableDocument(
        Guid id, Guid documentId, HttpContext http, AppDbContext db, CancellationToken ct)
    {
        var staff = StaffActor.From(http);
        var c = await db.VerificationCases.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        var doc = c?.Documents.SingleOrDefault(d => d.Id == documentId);
        if (c is null || doc is null || doc.DeletedAt is not null)
        {
            return (null, null, NotFound());
        }

        if (c.Status != VerificationStatus.InReview || c.ReviewerId != staff.Id)
        {
            return (null, null, ApiErrors.Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, "Start reviewing this case to open its documents."));
        }

        return (c, doc, null);
    }

    private static async Task<IResult> Decide(Guid id, HttpContext http, AppDbContext db, IAuditWriter audit, TimeProvider clock,
        string action, string? detail, Action<VerificationCase, StaffActor, DateTimeOffset> change, CancellationToken ct,
        Action<VerificationCase>? after = null)
    {
        var staff = StaffActor.From(http);
        var c = await db.VerificationCases.SingleOrDefaultAsync(x => x.Id == id, ct);
        if (c is null)
        {
            return NotFound();
        }

        try
        {
            change(c, staff, clock.GetUtcNow());
            await db.SaveChangesAsync(ct);
        }
        catch (VerificationTransitionException ex)
        {
            return ApiErrors.Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, ex.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ApiErrors.Problem(StatusCodes.Status409Conflict, ApiErrors.Conflict, "Someone else changed this case. Reload it.");
        }

        after?.Invoke(c);
        await Audit(audit, staff, action, c, clock, detail, ct);
        if (action != "verification.claimed")
        {
            await http.RequestServices.GetRequiredService<Messaging.NotificationService>().NotifyAsync(c.MemberId,
                Domain.Messaging.Notification.Types.VerificationDecided, null, Domain.Messaging.Notification.Targets.Verification, c.Id, ct);
        }
        return TypedResults.Ok(new { status = VerificationView.Name(c.Status) });
    }

    private static Task Audit(IAuditWriter audit, StaffActor staff, string action, VerificationCase c, TimeProvider clock, string? detail, CancellationToken ct) =>
        audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Staff, staff.AuditName, action, clock.GetUtcNow(), $"verification:{c.Id}", detail), staff.Ip, ct);

    private static IResult NotFound() => ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
}

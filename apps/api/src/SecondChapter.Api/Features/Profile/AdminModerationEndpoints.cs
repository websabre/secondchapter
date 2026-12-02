using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Admin;
using SecondChapter.Api.Common;
using SecondChapter.Api.Internal;
using SecondChapter.Application.Abstractions;
using SecondChapter.Application.Staff;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Profiles;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Profile;

/// <summary>
/// FR-61: photo and text moderation by a person (support or admin). Every view and decision is audited with
/// the staff IP. Rejections carry a reason code the member sees, with a way to fix or appeal.
/// TODO(owner): automatic pre-checks with a vision/LLM moderation provider (data-processing terms first).
/// </summary>
public static class AdminModerationEndpoints
{
    public static IEndpointRouteBuilder MapAdminModerationEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/admin/v1/moderation")
            .AddEndpointFilter<InternalOnlyFilter>()
            .RequireStaff(StaffRoles.Support, StaffRoles.Admin)
            .ExcludeFromDescription();
        g.MapGet("/photos", PhotosAsync);
        g.MapGet("/photos/{id:guid}/image", PhotoImageAsync);
        g.MapPost("/photos/{id:guid}/decide", DecidePhotoAsync);
        g.MapGet("/texts", TextsAsync);
        g.MapPost("/texts/{memberId:guid}/decide", DecideTextAsync);
        return app;
    }

    public sealed record PhotoQueueItem(Guid Id, Guid MemberId, string MemberName, string Status, string? ReasonCode, string? AppealNote, DateTimeOffset CreatedAt);
    public sealed record TextQueueItem(Guid MemberId, string MemberName, string Text, string? ReasonCode, string? AppealNote);
    public sealed record Decision(bool Approve, string? Reason);

    private static async Task<IResult> PhotosAsync(int? page, AppDbContext db, CancellationToken ct)
    {
        var paging = PageRequest.From(page, 50);
        var q = db.Photos.AsNoTracking().Where(p => p.Status == ModerationStatus.Pending || p.Status == ModerationStatus.Appealed).OrderBy(p => p.CreatedAt);
        var total = await q.CountAsync(ct);
        var rows = await q.Skip(paging.Skip).Take(paging.PageSize)
            .Join(db.MemberProfiles, p => p.MemberId, m => m.MemberId, (p, m) => new { p, m.Name }).ToListAsync(ct);
        return TypedResults.Ok(new PagedList<PhotoQueueItem>(rows.Select(r => new PhotoQueueItem(r.p.Id, r.p.MemberId, r.Name ?? "(no name)",
            ProfileProjection.Snake(r.p.Status)!, r.p.ReasonCode, r.p.AppealNote, r.p.CreatedAt)).ToList(), paging.Page, paging.PageSize, total));
    }

    private static async Task<IResult> PhotoImageAsync(Guid id, HttpContext http, AppDbContext db, IServiceProvider services, IAuditWriter audit,
        TimeProvider clock, CancellationToken ct)
    {
        var photo = await db.Photos.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);
        if (photo is null)
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        var staff = StaffActor.From(http);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Staff, staff.AuditName, "moderation.photo.viewed", clock.GetUtcNow(), $"photo:{id}"), staff.Ip, ct);
        return await ProfileEndpoints.PhotoFile(services, photo.ClearKey, http, ct);
    }

    private static async Task<IResult> DecidePhotoAsync(Guid id, Decision d, HttpContext http, AppDbContext db, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var photo = await db.Photos.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (photo is null)
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        var staff = StaffActor.From(http);
        try
        {
            photo.Decide(staff.Id, d.Approve, d.Reason, clock.GetUtcNow());
        }
        catch (ArgumentException)
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidReason, "Choose a reason.");
        }
        catch (InvalidOperationException ex)
        {
            return ApiErrors.Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, ex.Message);
        }

        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Staff, staff.AuditName, d.Approve ? "moderation.photo.approved" : "moderation.photo.rejected",
            clock.GetUtcNow(), $"photo:{id}", d.Approve ? null : $"reason={d.Reason}"), staff.Ip, ct);
        await http.RequestServices.GetRequiredService<Messaging.NotificationService>().NotifyAsync(photo.MemberId,
            Domain.Messaging.Notification.Types.PhotoDecided, null, Domain.Messaging.Notification.Targets.Photo, photo.Id, ct);
        return TypedResults.Ok(new { status = ProfileProjection.Snake(photo.Status) });
    }

    private static async Task<IResult> TextsAsync(AppDbContext db, CancellationToken ct)
    {
        var rows = await db.ChapterCards.AsNoTracking()
            .Where(c => c.OneLineStatus == ModerationStatus.Appealed || c.OneLineStatus == ModerationStatus.Pending)
            .Join(db.MemberProfiles, c => c.MemberId, m => m.MemberId, (c, m) => new { c, m.Name }).Take(100).ToListAsync(ct);
        return TypedResults.Ok(rows.Select(r => new TextQueueItem(r.c.MemberId, r.Name ?? "(no name)", r.c.OneLine ?? string.Empty, r.c.OneLineReason, r.c.OneLineAppeal)).ToList());
    }

    private static async Task<IResult> DecideTextAsync(Guid memberId, Decision d, HttpContext http, AppDbContext db, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var card = await db.ChapterCards.SingleOrDefaultAsync(c => c.MemberId == memberId, ct);
        if (card is null)
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        if (!d.Approve && !ModerationReasons.Text.Contains(d.Reason ?? string.Empty))
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidReason, "Choose a reason.");
        }

        var staff = StaffActor.From(http);
        try
        {
            card.DecideOneLine(d.Approve, d.Reason, clock.GetUtcNow());
        }
        catch (InvalidOperationException ex)
        {
            return ApiErrors.Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, ex.Message);
        }

        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Staff, staff.AuditName, d.Approve ? "moderation.text.approved" : "moderation.text.rejected",
            clock.GetUtcNow(), $"member:{memberId}", d.Approve ? null : $"reason={d.Reason}"), staff.Ip, ct);
        return TypedResults.Ok(new { status = ProfileProjection.Snake(card.OneLineStatus) });
    }
}

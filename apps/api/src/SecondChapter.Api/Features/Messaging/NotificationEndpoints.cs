using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Common;
using SecondChapter.Api.Features.Auth;
using SecondChapter.Domain.Messaging;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Messaging;

public static class NotificationEndpoints
{
    public sealed record NotificationView(Guid Id, string Type, Guid? ActorId, string TargetType, Guid TargetId, DateTimeOffset CreatedAt, bool Read);

    public static NotificationView ToView(Notification n) => new(n.Id, n.Type, n.ActorId, n.TargetType, n.TargetId, n.CreatedAt, n.ReadAt is not null);

    public static IEndpointRouteBuilder MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/v1/notifications").WithTags("Notifications").RequireMember();
        g.MapGet("/", async (int? page, HttpContext http, AppDbContext db, CancellationToken ct) =>
        {
            var me = CurrentMember.From(http);
            var paging = PageRequest.From(page, 30);
            var q = db.Notifications.AsNoTracking().Where(n => n.MemberId == me.Id).OrderByDescending(n => n.CreatedAt);
            var total = await q.CountAsync(ct);
            var items = (await q.Skip(paging.Skip).Take(paging.PageSize).ToListAsync(ct)).Select(ToView).ToList();
            return TypedResults.Ok(new PagedList<NotificationView>(items, paging.Page, paging.PageSize, total));
        }).WithName("ListNotifications").WithSummary("Each item names the thing it opens (targetType + targetId).");
        g.MapGet("/unread-count", async (HttpContext http, AppDbContext db, CancellationToken ct) =>
            TypedResults.Ok(new { count = await db.Notifications.CountAsync(n => n.MemberId == CurrentMember.From(http).Id && n.ReadAt == null, ct) }))
            .WithName("UnreadNotificationCount");
        g.MapPost("/{id:guid}/read", async (Guid id, HttpContext http, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        {
            var n = await db.Notifications.SingleOrDefaultAsync(x => x.Id == id && x.MemberId == CurrentMember.From(http).Id, ct);
            if (n is null)
            {
                return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
            }

            n.MarkRead(clock.GetUtcNow());
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).WithName("MarkNotificationRead");
        return app;
    }
}

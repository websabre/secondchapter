using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Features.Matching;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Messaging;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Messaging;

/// <summary>Members connect here (JWT); the server pushes messages, seen receipts and notifications to "member:{id}".</summary>
[Microsoft.AspNetCore.Authorization.Authorize(Policy = Auth.MemberAuthExtensions.Policy)]
public sealed class ChatHub : Hub
{
    public static string Group(Guid memberId) => $"member:{memberId}";

    public override async Task OnConnectedAsync()
    {
        if (Guid.TryParse(Context.User?.FindFirst("sub")?.Value, out var id))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, Group(id));
        }

        await base.OnConnectedAsync();
    }
}

/// <summary>Push to phones that are not connected. TODO(owner): FCM once push is confirmed (open question).</summary>
public interface IPushSender
{
    Task SendAsync(Guid memberId, string type, CancellationToken ct);
}

internal sealed class NoPushSender : IPushSender
{
    public Task SendAsync(Guid memberId, string type, CancellationToken ct) => Task.CompletedTask;
}

/// <summary>
/// FR-52: notifications only for real events from live members, and each opens its item. An event whose actor
/// is not live (dormant, unverified, suspended, deleted) produces nothing.
/// </summary>
public sealed class NotificationService(AppDbContext db, DiscoveryService discovery, IHubContext<ChatHub> hub, IPushSender push, TimeProvider clock)
{
    public async Task NotifyAsync(Guid recipient, string type, Guid? actor, string targetType, Guid targetId, CancellationToken ct)
    {
        if (actor is { } a && !await discovery.Visible().AnyAsync(m => m.Id == a, ct))
        {
            return; // never a notification from someone who is not live
        }

        if (!await db.Members.AnyAsync(m => m.Id == recipient && (m.Status == MemberStatus.Active || m.Status == MemberStatus.Paused), ct))
        {
            return;
        }

        var n = Notification.Create(recipient, type, actor, targetType, targetId, clock.GetUtcNow());
        db.Notifications.Add(n);
        await db.SaveChangesAsync(ct);
        await hub.Clients.Group(ChatHub.Group(recipient)).SendAsync("notification", NotificationEndpoints.ToView(n), ct);
        await push.SendAsync(recipient, type, ct);
    }
}

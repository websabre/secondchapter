using SecondChapter.Domain.Ops;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Common;
using SecondChapter.Api.Features.Auth;
using SecondChapter.Api.Features.Matching;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Matching;
using SecondChapter.Domain.Messaging;
using SecondChapter.Domain.Profiles;
using SecondChapter.Domain.Safety;
using SecondChapter.Infrastructure.Messaging;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Messaging;

/// <summary>
/// FR-50: free text chat with every mutual match: no paywall, ever. Early chat (before name and phone are
/// shared, rung 3) blocks money requests, payment details and off-platform handles with a reason; investment and
/// escort patterns are delivered with a warning and queued for review (FR-60). Bodies are encrypted at rest.
/// </summary>
public static class ChatEndpoints
{
    public const string MessageBlocked = "message_blocked";

    public static IEndpointRouteBuilder MapChatEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/v1/matches/{matchId:guid}/messages").WithTags("Chat").RequireMember();
        g.MapGet("/", ListAsync).WithName("ListMessages")
            .WithSummary("Newest first, 50 per page; pass `before` (a sentAt) for older messages.").Produces<IReadOnlyList<MessageView>>();
        g.MapPost("/", SendAsync).WithName("SendMessage").RequireRateLimiting(MemberRateLimits.ChatSend)
            .WithSummary("Always free. Idempotent on clientKey. Early chat blocks money requests, payment details and handles.")
            .Produces<MessageView>().ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        g.MapPost("/seen", SeenAsync).WithName("MarkMessagesSeen").Produces(StatusCodes.Status204NoContent);
        return app;
    }

    public sealed record SendRequest(string? Text, string? ClientKey);
    public sealed record MessageView(Guid Id, Guid SenderId, bool Mine, string Text, DateTimeOffset SentAt, DateTimeOffset? SeenAt, string Status, string? Warning);

    private static MessageView View(Message m, Guid me, MessageCipher cipher) =>
        new(m.Id, m.SenderId, m.SenderId == me, cipher.Decrypt(m.Body), m.SentAt, m.SeenAt, m.SeenAt is null ? "sent" : "seen",
            m.Flag is not null && m.SenderId != me ? "be_careful" : null);

    private static async Task<(Match? Match, IResult? Error)> ActiveMatch(Guid matchId, Guid me, AppDbContext db, CancellationToken ct)
    {
        var match = await db.Matches.Include(x => x.Grants).SingleOrDefaultAsync(x => x.Id == matchId, ct);
        if (match is null || !match.Includes(me))
        {
            return (null, ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found."));
        }

        return match.IsActive ? (match, null) : (null, ApiErrors.Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, "This match has ended."));
    }

    private static async Task<IResult> ListAsync(Guid matchId, DateTimeOffset? before, HttpContext http, AppDbContext db, MessageCipher cipher, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var match = await db.Matches.AsNoTracking().SingleOrDefaultAsync(x => x.Id == matchId, ct);
        if (match is null || !match.Includes(me.Id))
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        var q = db.Messages.AsNoTracking().Where(m => m.MatchId == matchId);
        if (before is { } b)
        {
            q = q.Where(m => m.SentAt < b);
        }

        var rows = await q.OrderByDescending(m => m.SentAt).Take(50).ToListAsync(ct);
        return TypedResults.Ok(rows.Select(m => View(m, me.Id, cipher)).ToList());
    }

    private static async Task<IResult> SendAsync(Guid matchId, SendRequest r, HttpContext http, AppDbContext db, MessageCipher cipher,
        IHubContext<ChatHub> hub, NotificationService notify, DiscoveryService discovery, IAuditWriter audit, TimeProvider clock, IFunnel funnel, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var text = r.Text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > Message.MaxLength || string.IsNullOrWhiteSpace(r.ClientKey) || r.ClientKey.Length > 64)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, "Write a message (up to 2000 characters).");
        }

        var (match, error) = await ActiveMatch(matchId, me.Id, db, ct);
        if (error is not null)
        {
            return error;
        }

        // Idempotency: the same clientKey from the same sender returns the original message.
        var existing = await db.Messages.AsNoTracking().SingleOrDefaultAsync(m => m.SenderId == me.Id && m.ClientKey == r.ClientKey, ct);
        if (existing is not null)
        {
            return TypedResults.Ok(View(existing, me.Id, cipher));
        }

        var other = match!.Other(me.Id);
        if (await discovery.IsBlockedAsync(me.Id, other, ct))
        {
            return ApiErrors.Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, "This match has ended.");
        }

        var now = clock.GetUtcNow();
        var early = match.OpenRung < Rungs.NameAndPhone;
        var verdict = ContentRules.CheckChat(text, early);
        if (verdict.Action == ChatAction.Block)
        {
            // Not stored, not delivered. Only the fact and the reason are recorded, never the text.
            await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{me.Id}", "chat.blocked", now, $"match:{matchId}",
                $"reason={verdict.Reason}"), cancellationToken: ct);
            return ApiErrors.Problem(StatusCodes.Status422UnprocessableEntity, MessageBlocked, "This message was not sent.",
                new Dictionary<string, object?> { ["reason"] = verdict.Reason });
        }

        var message = Message.Create(matchId, me.Id, cipher.Encrypt(text), r.ClientKey, verdict.Action == ChatAction.Flag ? verdict.Reason : null, now);
        db.Messages.Add(message);
        match.MarkChatting();
        if (verdict.Action == ChatAction.Flag)
        {
            db.Reports.Add(Report.Create(null, me.Id, $"auto_{verdict.Reason}", null, matchId, message.Id, now));
        }

        try
        {
            await db.SaveChangesAsync(ct);
            if (await db.Messages.CountAsync(x => x.SenderId == me.Id, ct) == 1)
            {
                await funnel.RecordAsync(FunnelEvents.FirstMessage, ct);
            }
        }
        catch (DbUpdateException)
        {
            // A concurrent retry with the same clientKey won; return that message.
            db.ChangeTracker.Clear();
            var won = await db.Messages.AsNoTracking().SingleAsync(m => m.SenderId == me.Id && m.ClientKey == r.ClientKey, ct);
            return TypedResults.Ok(View(won, me.Id, cipher));
        }

        await hub.Clients.Group(ChatHub.Group(other)).SendAsync("message", new { matchId, message = View(message, other, cipher) }, ct);
        await notify.NotifyAsync(other, Notification.Types.MessageReceived, me.Id, Notification.Targets.Match, matchId, ct);
        return TypedResults.Ok(View(message, me.Id, cipher));
    }

    private static async Task<IResult> SeenAsync(Guid matchId, HttpContext http, AppDbContext db, IHubContext<ChatHub> hub, TimeProvider clock, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var match = await db.Matches.AsNoTracking().SingleOrDefaultAsync(x => x.Id == matchId, ct);
        if (match is null || !match.Includes(me.Id))
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        var now = clock.GetUtcNow();
        var unseen = await db.Messages.Where(m => m.MatchId == matchId && m.SenderId != me.Id && m.SeenAt == null).ToListAsync(ct);
        unseen.ForEach(m => m.MarkSeen(now));
        await db.SaveChangesAsync(ct);
        if (unseen.Count > 0)
        {
            await hub.Clients.Group(ChatHub.Group(match.Other(me.Id))).SendAsync("seen", new { matchId, upTo = now }, ct);
        }

        return Results.NoContent();
    }
}

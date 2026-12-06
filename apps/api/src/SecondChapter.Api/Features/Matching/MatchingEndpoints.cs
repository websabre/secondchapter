using SecondChapter.Domain.Ops;
using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Common;
using SecondChapter.Api.Features.Auth;
using SecondChapter.Api.Features.Messaging;
using SecondChapter.Domain.Messaging;
using SecondChapter.Api.Features.Profile;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Matching;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Profiles;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Matching;

/// <summary>FR-30, FR-31, FR-40, FR-41, FR-51: discovery, likes, matches, the Reveal Ladder and the request tracker.</summary>
public static class MatchingEndpoints
{
    public const string VerificationRequired = "verification_required";
    public const string NotAvailable = "not_available";

    public static IEndpointRouteBuilder MapMatchingEndpoints(this IEndpointRouteBuilder app)
    {
        var d = app.MapGroup("/v1/discovery").WithTags("Discovery").RequireMember();
        d.MapGet("/filters", GetFiltersAsync).WithName("GetFilters").Produces<FilterView>();
        d.MapPut("/filters", SetFiltersAsync).WithName("SetFilters")
            .WithSummary("Strict filters. Results always stay in the state of the search city.").Produces<FilterView>();
        d.MapPost("/filters/preview", PreviewFiltersAsync).WithName("PreviewFilters")
            .WithSummary("How many live profiles these filters would show. A number only; nothing is saved. Rate-limited.")
            .RequireRateLimiting(MemberRateLimits.FilterPreview).Produces<FilterPreview>();
        d.MapGet("/today", TodayAsync).WithName("TodaysMatches")
            .WithSummary("Up to 10 curated suggestions for today. Only verified members active in the last 14 days.")
            .Produces<IReadOnlyList<ProfileProjection.ProfileCard>>();
        d.MapPost("/{memberId:guid}/like", LikeAsync).WithName("Like").RequireRateLimiting(MemberRateLimits.Likes).Produces<LikeResult>();
        d.MapPost("/{memberId:guid}/pass", PassAsync).WithName("Pass").Produces(StatusCodes.Status204NoContent);

        var r = app.MapGroup("/v1/requests").WithTags("Requests").RequireMember();
        r.MapGet("/", RequestsAsync).WithName("ListRequests")
            .WithSummary("Likes and number requests with status (sent, seen, accepted, declined, expired) and history.")
            .Produces<PagedList<RequestItem>>();
        r.MapPost("/{id:guid}/accept", AcceptAsync).WithName("AcceptRequest").Produces<RequestItem>();
        r.MapPost("/{id:guid}/decline", DeclineAsync).WithName("DeclineRequest").Produces<RequestItem>();

        var m = app.MapGroup("/v1/matches").WithTags("Matches").RequireMember();
        m.MapGet("/", MatchesAsync).WithName("ListMatches")
            .WithSummary("Your matches, most recent activity first: the newest message, or when the match was made if there is none yet.")
            .Produces<PagedList<MatchItem>>();
        m.MapGet("/{id:guid}", MatchAsync).WithName("GetMatch").Produces<MatchDetail>();
        m.MapPost("/{id:guid}/reveal/{rung:int}", RevealAsync).WithName("AgreeToRung")
            .WithSummary("Agree to open a rung. It opens only when both agree; rung 3 sends a number request.").Produces<MatchDetail>();
        m.MapDelete("/{id:guid}/reveal/{rung:int}", WithdrawAsync).WithName("WithdrawRung")
            .WithSummary("Close a rung again (and every rung above it).").Produces<MatchDetail>();
        m.MapPost("/{id:guid}/close", CloseAsync).WithName("CloseMatch").Produces(StatusCodes.Status204NoContent);

        var members = app.MapGroup("/v1/members").WithTags("Members").RequireMember();
        members.MapPost("/{id:guid}/block", BlockAsync).WithName("BlockMember").Produces(StatusCodes.Status204NoContent);
        members.MapGet("/{id:guid}/photos/{photoId:guid}", PhotoAsync).WithName("GetMemberPhoto")
            .WithSummary("Blurred from rung 1, clear from rung 2, only between matches.");
        return app;
    }

    public sealed record FilterView(string City, int RadiusKm, int AgeMin, int AgeMax, string[] Languages, string Children, string? Community,
        IReadOnlyList<string> CitiesInRange);
    public sealed record FilterRequest(string? City, int RadiusKm, int AgeMin, int AgeMax, string[]? Languages, string? Children, string? Community);
    public sealed record FilterPreview(int Count);
    public sealed record LikeResult(string Status, Guid? MatchId);
    public sealed record RequestItem(Guid Id, string Kind, string Direction, string Status, DateTimeOffset SentAt, DateTimeOffset? SeenAt,
        DateTimeOffset? RespondedAt, DateTimeOffset ExpiresAt, Guid? MatchId, ProfileProjection.ProfileCard? Other);
    public sealed record RungState(int Rung, bool Open, bool IAgreed, bool TheyAgreed);
    public sealed record MatchItem(Guid Id, string State, int OpenRung, DateTimeOffset CreatedAt, ProfileProjection.ProfileCard? Other, IReadOnlyList<int> TheyAskedFor,
        LastMessagePreview? LastMessage, int Unread);

    /// <summary>The newest message in a match, for the Chats list (UI checkpoint 1, decision 3). Only the two members
    /// see it: the match list holds the caller's own matches. The text is cut to <see cref="PreviewLength"/>.</summary>
    public sealed record LastMessagePreview(string Text, DateTimeOffset SentAt, bool Mine);

    public const int PreviewLength = 120;

    private static string Preview(string text) => text.Length <= PreviewLength ? text : text[..(PreviewLength - 1)].TrimEnd() + "…";
    public sealed record MatchDetail(Guid Id, string State, int OpenRung, IReadOnlyList<RungState> Ladder, ProfileProjection.ProfileCard? Other);

    private static IResult Problem(int status, string code, string title) => ApiErrors.Problem(status, code, title);

    private static async Task<IResult?> RequireVerified(Member me, DiscoveryService svc, CancellationToken ct) =>
        await svc.IsClearToMatchAsync(me.Id, ct)
            ? null
            : Problem(StatusCodes.Status403Forbidden, VerificationRequired, "Get your Clear-to-Match badge to see matches.");

    private static FilterView View(SearchFilter f) => new(f.CityCode, f.RadiusKm, f.AgeMin, f.AgeMax, f.Languages,
        ProfileProjection.Snake(f.Children), f.Community, f.AllowedCityCodes());

    private static async Task<IResult> GetFiltersAsync(HttpContext http, DiscoveryService svc, AppDbContext db, CancellationToken ct)
    {
        var f = await svc.FilterForAsync(CurrentMember.From(http), ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(View(f));
    }

    private static async Task<IResult> SetFiltersAsync(FilterRequest r, HttpContext http, DiscoveryService svc, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var f = await svc.FilterForAsync(me, ct);
        try
        {
            f.Set(r.City ?? string.Empty, r.RadiusKm, r.AgeMin, r.AgeMax, r.Languages,
                ProfileProjection.Parse<ChildrenFilter>(r.Children) ?? ChildrenFilter.Any, r.Community, clock.GetUtcNow());
        }
        catch (ArgumentException ex)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, ex.Message);
        }

        // New filters: today's suggestions are recomputed.
        await db.DailyMatches.Where(x => x.MemberId == me.Id && x.Date == svc.Today).ExecuteDeleteAsync(ct);
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(View(f));
    }

    private static async Task<IResult> PreviewFiltersAsync(FilterRequest r, HttpContext http, DiscoveryService svc, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        if (await RequireVerified(me, svc, ct) is { } denied)
        {
            return denied;
        }

        var f = svc.Unsaved(me);
        try
        {
            f.Set(r.City ?? string.Empty, r.RadiusKm, r.AgeMin, r.AgeMax, r.Languages,
                ProfileProjection.Parse<ChildrenFilter>(r.Children) ?? ChildrenFilter.Any, r.Community);
        }
        catch (ArgumentException ex)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, ex.Message);
        }

        return TypedResults.Ok(new FilterPreview(await svc.PreviewCountAsync(me, f, ct)));
    }

    private static async Task<IResult> TodayAsync(HttpContext http, DiscoveryService svc, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        if (await RequireVerified(me, svc, ct) is { } denied)
        {
            return denied;
        }

        if (me.Status == MemberStatus.Paused)
        {
            return TypedResults.Ok(new List<ProfileProjection.ProfileCard>()); // paused: no suggestions until resumed
        }

        var cards = new List<ProfileProjection.ProfileCard>();
        foreach (var id in await svc.TodayAsync(me, ct))
        {
            if (await svc.CardAsync(id, Rungs.Card, ct) is { } card)
            {
                cards.Add(card);
            }
        }

        return TypedResults.Ok(cards);
    }

    private static async Task<IResult> LikeAsync(Guid memberId, HttpContext http, DiscoveryService svc, AppDbContext db, IAuditWriter audit,
        NotificationService notify, TimeProvider clock, IFunnel funnel, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        if (await RequireVerified(me, svc, ct) is { } denied)
        {
            return denied;
        }

        if (me.Status == MemberStatus.Paused)
        {
            return Problem(StatusCodes.Status409Conflict, "account_paused", "Resume your account to like someone.");
        }

        if (memberId == me.Id || !await svc.Visible().AnyAsync(m => m.Id == memberId, ct) || await svc.IsBlockedAsync(me.Id, memberId, ct))
        {
            return Problem(StatusCodes.Status404NotFound, NotAvailable, "This profile is not available.");
        }

        var now = clock.GetUtcNow();
        await db.Passes.Where(p => p.MemberId == me.Id && p.TargetId == memberId).ExecuteDeleteAsync(ct);
        var existingMatch = await db.Matches.Include(x => x.Grants).SingleOrDefaultAsync(x =>
            (x.MemberA == me.Id && x.MemberB == memberId) || (x.MemberA == memberId && x.MemberB == me.Id), ct);
        if (existingMatch is { IsActive: true })
        {
            return TypedResults.Ok(new LikeResult("matched", existingMatch.Id));
        }

        var theirLike = await db.Requests.SingleOrDefaultAsync(r => r.Kind == RequestKind.Like && r.FromMemberId == memberId
            && r.ToMemberId == me.Id && (r.Status == RequestStatus.Sent || r.Status == RequestStatus.Seen), ct);
        if (theirLike is not null)
        {
            return TypedResults.Ok(await MatchUpAsync(theirLike, me.Id, db, audit, notify, funnel, now, ct));
        }

        var mine = await db.Requests.AnyAsync(r => r.Kind == RequestKind.Like && r.FromMemberId == me.Id && r.ToMemberId == memberId
            && (r.Status == RequestStatus.Sent || r.Status == RequestStatus.Seen), ct);
        if (!mine)
        {
            var like = Request.Create(RequestKind.Like, me.Id, memberId, now);
            db.Requests.Add(like);
            await db.SaveChangesAsync(ct);
            await notify.NotifyAsync(memberId, Notification.Types.LikeReceived, me.Id, Notification.Targets.Request, like.Id, ct);
        }

        return TypedResults.Ok(new LikeResult("sent", null));
    }

    /// <summary>Both said yes: accept the open like, record the reply, create the match (rung 1 opens).</summary>
    private static async Task<LikeResult> MatchUpAsync(Request theirLike, Guid me, AppDbContext db, IAuditWriter audit, NotificationService notify,
        IFunnel funnel, DateTimeOffset now, CancellationToken ct)
    {
        var old = await db.Matches.SingleOrDefaultAsync(x =>
            (x.MemberA == me && x.MemberB == theirLike.FromMemberId) || (x.MemberA == theirLike.FromMemberId && x.MemberB == me), ct);
        if (old is not null)
        {
            db.Matches.Remove(old); // an earlier, closed match between the same two people
            await db.SaveChangesAsync(ct);
        }

        var match = Match.Create(me, theirLike.FromMemberId, now);
        db.Matches.Add(match);
        theirLike.Accept(now, match.Id);
        var reply = Request.Create(RequestKind.Like, me, theirLike.FromMemberId, now, match.Id);
        reply.Accept(now, match.Id);
        db.Requests.Add(reply);
        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{me}", "match.created", now, $"match:{match.Id}"), cancellationToken: ct);
        await notify.NotifyAsync(theirLike.FromMemberId, Notification.Types.MatchCreated, me, Notification.Targets.Match, match.Id, ct);
        await notify.NotifyAsync(me, Notification.Types.MatchCreated, theirLike.FromMemberId, Notification.Targets.Match, match.Id, ct);
        foreach (var who in new[] { me, theirLike.FromMemberId })
        {
            if (await db.Matches.CountAsync(x => x.MemberA == who || x.MemberB == who, ct) == 1)
            {
                await funnel.RecordAsync(FunnelEvents.FirstMatch, ct);
            }
        }

        return new LikeResult("matched", match.Id);
    }

    private static async Task<IResult> PassAsync(Guid memberId, HttpContext http, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var now = clock.GetUtcNow();
        await db.Passes.Where(p => p.MemberId == me.Id && p.TargetId == memberId).ExecuteDeleteAsync(ct);
        db.Passes.Add(Pass.Create(me.Id, memberId, now));
        foreach (var like in await db.Requests.Where(r => r.Kind == RequestKind.Like && r.FromMemberId == memberId && r.ToMemberId == me.Id
            && (r.Status == RequestStatus.Sent || r.Status == RequestStatus.Seen)).ToListAsync(ct))
        {
            like.Decline(now); // a pass is a polite no; the sender sees "declined"
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> RequestsAsync(string? direction, int? page, HttpContext http, AppDbContext db, DiscoveryService svc,
        TimeProvider clock, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var received = direction != "sent";
        var paging = PageRequest.From(page, 25);
        var q = db.Requests.Where(r => r.Kind != RequestKind.Message && (received ? r.ToMemberId == me.Id : r.FromMemberId == me.Id));
        if (received)
        {
            // A like list never shows a dormant or unverified profile.
            var visible = svc.Visible().Select(m => m.Id);
            q = q.Where(r => visible.Contains(r.FromMemberId));
            var blocked = db.Blocks.Where(b => b.BlockerId == me.Id || b.BlockedId == me.Id).Select(b => b.BlockerId == me.Id ? b.BlockedId : b.BlockerId);
            q = q.Where(r => !blocked.Contains(r.FromMemberId));
        }

        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(r => r.SentAt).Skip(paging.Skip).Take(paging.PageSize).ToListAsync(ct);
        if (received)
        {
            rows.ForEach(r => r.MarkSeen(clock.GetUtcNow())); // opening the list is "seen"
            await db.SaveChangesAsync(ct);
        }

        var items = new List<RequestItem>();
        foreach (var r in rows)
        {
            items.Add(await ItemAsync(r, me.Id, db, svc, ct));
        }

        return TypedResults.Ok(new PagedList<RequestItem>(items, paging.Page, paging.PageSize, total));
    }

    private static async Task<RequestItem> ItemAsync(Request r, Guid me, AppDbContext db, DiscoveryService svc, CancellationToken ct)
    {
        var other = r.FromMemberId == me ? r.ToMemberId : r.FromMemberId;
        var rung = r.MatchId is { } mid ? (await db.Matches.Include(x => x.Grants).AsNoTracking().SingleOrDefaultAsync(x => x.Id == mid, ct))?.OpenRung ?? 0 : 0;
        return new RequestItem(r.Id, ProfileProjection.Snake(r.Kind), r.FromMemberId == me ? "sent" : "received", ProfileProjection.Snake(r.Status),
            r.SentAt, r.SeenAt, r.RespondedAt, r.ExpiresAt, r.MatchId, await svc.CardAsync(other, rung, ct));
    }

    private static async Task<IResult> AcceptAsync(Guid id, HttpContext http, AppDbContext db, DiscoveryService svc, IAuditWriter audit,
        NotificationService notify, TimeProvider clock, IFunnel funnel, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var r = await db.Requests.SingleOrDefaultAsync(x => x.Id == id && x.ToMemberId == me.Id, ct);
        if (r is null)
        {
            return Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        if (!r.IsOpen)
        {
            return Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, $"This request is already {ProfileProjection.Snake(r.Status)}.");
        }

        var now = clock.GetUtcNow();
        if (r.Kind == RequestKind.Like)
        {
            if (await RequireVerified(me, svc, ct) is { } denied)
            {
                return denied;
            }

            await MatchUpAsync(r, me.Id, db, audit, notify, funnel, now, ct);
        }
        else
        {
            var match = await db.Matches.Include(x => x.Grants).SingleOrDefaultAsync(x => x.Id == r.MatchId, ct);
            if (match is null || !match.IsActive)
            {
                return Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, "This match is closed.");
            }

            try
            {
                match.Grant(me.Id, Rungs.NameAndPhone, now);
            }
            catch (InvalidOperationException ex)
            {
                return Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, ex.Message);
            }

            r.Accept(now);
            await db.SaveChangesAsync(ct);
            await notify.NotifyAsync(r.FromMemberId, Notification.Types.RevealOpened, me.Id, Notification.Targets.Match, match.Id, ct);
        }

        return TypedResults.Ok(await ItemAsync(r, me.Id, db, svc, ct));
    }

    private static async Task<IResult> DeclineAsync(Guid id, HttpContext http, AppDbContext db, DiscoveryService svc, TimeProvider clock, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var r = await db.Requests.SingleOrDefaultAsync(x => x.Id == id && x.ToMemberId == me.Id, ct);
        if (r is null)
        {
            return Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        if (!r.IsOpen)
        {
            return Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, $"This request is already {ProfileProjection.Snake(r.Status)}.");
        }

        r.Decline(clock.GetUtcNow());
        if (r.Kind == RequestKind.NumberRequest && r.MatchId is { } mid)
        {
            var match = await db.Matches.Include(x => x.Grants).SingleAsync(x => x.Id == mid, ct);
            if (match.IsActive)
            {
                match.Withdraw(r.FromMemberId, Rungs.NameAndPhone, clock.GetUtcNow()); // their side's offer is cleared too
            }
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await ItemAsync(r, me.Id, db, svc, ct));
    }

    private static async Task<IResult> MatchesAsync(int? page, HttpContext http, AppDbContext db, DiscoveryService svc,
        SecondChapter.Infrastructure.Messaging.MessageCipher cipher, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var paging = PageRequest.From(page, 25);
        var q = db.Matches.Include(x => x.Grants).AsNoTracking()
            .Where(x => (x.MemberA == me.Id || x.MemberB == me.Id) && (x.State == MatchState.Mutual || x.State == MatchState.Chatting));
        var total = await q.CountAsync(ct);
        // Most recent activity first (owner decision on E-Q1, 2026-12-06): a match with a fresh message rises above a
        // quiet newer one. Uses the (MatchId, SentAt) index; Id breaks ties so pages never overlap.
        var rows = await q
            .OrderByDescending(x => db.Messages.Where(m => m.MatchId == x.Id).Max(m => (DateTimeOffset?)m.SentAt) ?? x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Skip(paging.Skip).Take(paging.PageSize).ToListAsync(ct);
        var ids = rows.Select(x => x.Id).ToList();
        var last = (await db.Messages.AsNoTracking().Where(m => ids.Contains(m.MatchId))
            .GroupBy(m => m.MatchId).Select(g => g.OrderByDescending(m => m.SentAt).First()).ToListAsync(ct))
            .ToDictionary(m => m.MatchId);
        var unread = await db.Messages.AsNoTracking().Where(m => ids.Contains(m.MatchId) && m.SenderId != me.Id && m.SeenAt == null)
            .GroupBy(m => m.MatchId).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var items = new List<MatchItem>();
        foreach (var x in rows)
        {
            var meA = x.MemberA == me.Id;
            var asked = x.Grants.Where(g => g.OpenedAt is null && g.GrantedBy(!meA) && !g.GrantedBy(meA)).Select(g => g.Rung).ToList();
            var preview = last.TryGetValue(x.Id, out var m) ? new LastMessagePreview(Preview(cipher.Decrypt(m.Body)), m.SentAt, m.SenderId == me.Id) : null;
            items.Add(new MatchItem(x.Id, ProfileProjection.Snake(x.State), x.OpenRung, x.CreatedAt, await svc.CardAsync(x.Other(me.Id), x.OpenRung, ct), asked,
                preview, unread.GetValueOrDefault(x.Id)));
        }

        return TypedResults.Ok(new PagedList<MatchItem>(items, paging.Page, paging.PageSize, total));
    }

    private static async Task<(Match? Match, IResult? Error)> MyMatch(Guid id, Member me, AppDbContext db, CancellationToken ct)
    {
        var match = await db.Matches.Include(x => x.Grants).SingleOrDefaultAsync(x => x.Id == id, ct);
        return match is null || !match.Includes(me.Id)
            ? (null, Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found."))
            : (match, null);
    }

    private static async Task<MatchDetail> DetailAsync(Match x, Guid me, DiscoveryService svc, CancellationToken ct)
    {
        var meA = x.MemberA == me;
        var ladder = x.Grants.OrderBy(g => g.Rung).Select(g => new RungState(g.Rung, g.OpenedAt is not null, g.GrantedBy(meA), g.GrantedBy(!meA))).ToList();
        return new MatchDetail(x.Id, ProfileProjection.Snake(x.State), x.OpenRung, ladder,
            x.IsActive ? await svc.CardAsync(x.Other(me), x.OpenRung, ct) : null);
    }

    private static async Task<IResult> MatchAsync(Guid id, HttpContext http, AppDbContext db, DiscoveryService svc, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var (match, error) = await MyMatch(id, me, db, ct);
        if (error is not null)
        {
            return error;
        }

        // Opening a match marks number requests to me as seen.
        foreach (var r in await db.Requests.Where(r => r.MatchId == id && r.ToMemberId == me.Id && r.Status == RequestStatus.Sent).ToListAsync(ct))
        {
            r.MarkSeen(DateTimeOffset.UtcNow);
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await DetailAsync(match!, me.Id, svc, ct));
    }

    private static async Task<IResult> RevealAsync(Guid id, int rung, HttpContext http, AppDbContext db, DiscoveryService svc, IAuditWriter audit,
        NotificationService notify, TimeProvider clock, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var (match, error) = await MyMatch(id, me, db, ct);
        if (error is not null)
        {
            return error;
        }

        var now = clock.GetUtcNow();
        bool opened;
        Request? numberRequest = null;
        try
        {
            opened = match!.Grant(me.Id, rung, now);
        }
        catch (ArgumentException)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, "Unknown step.");
        }
        catch (InvalidOperationException ex)
        {
            return Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, ex.Message);
        }

        if (rung == Rungs.NameAndPhone)
        {
            var open = await db.Requests.Where(r => r.MatchId == id && r.Kind == RequestKind.NumberRequest
                && (r.Status == RequestStatus.Sent || r.Status == RequestStatus.Seen)).ToListAsync(ct);
            if (opened)
            {
                open.Where(r => r.ToMemberId == me.Id).ToList().ForEach(r => r.Accept(now));
            }
            else if (!open.Any(r => r.FromMemberId == me.Id))
            {
                // FR-51: the number request is the request to open rung 3, tracked with a status.
                numberRequest = Request.Create(RequestKind.NumberRequest, me.Id, match.Other(me.Id), now, id);
                db.Requests.Add(numberRequest);
            }
        }

        await db.SaveChangesAsync(ct);
        var other = match.Other(me.Id);
        if (opened)
        {
            await notify.NotifyAsync(other, Notification.Types.RevealOpened, me.Id, Notification.Targets.Match, id, ct);
        }
        else if (numberRequest is not null)
        {
            await notify.NotifyAsync(other, Notification.Types.NumberRequest, me.Id, Notification.Targets.Request, numberRequest.Id, ct);
        }
        else
        {
            await notify.NotifyAsync(other, Notification.Types.RevealRequested, me.Id, Notification.Targets.Match, id, ct);
        }
        if (opened)
        {
            await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{me.Id}", "reveal.opened", now, $"match:{id}", $"rung={rung}"),
                cancellationToken: ct);
        }

        return TypedResults.Ok(await DetailAsync(match, me.Id, svc, ct));
    }

    private static async Task<IResult> WithdrawAsync(Guid id, int rung, HttpContext http, AppDbContext db, DiscoveryService svc, IAuditWriter audit,
        TimeProvider clock, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var (match, error) = await MyMatch(id, me, db, ct);
        if (error is not null)
        {
            return error;
        }

        var now = clock.GetUtcNow();
        try
        {
            match!.Withdraw(me.Id, Math.Clamp(rung, Rungs.BlurredPhoto, Rungs.FullCard), now);
        }
        catch (InvalidOperationException ex)
        {
            return Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, ex.Message);
        }

        if (rung <= Rungs.NameAndPhone)
        {
            foreach (var r in await db.Requests.Where(r => r.MatchId == id && r.FromMemberId == me.Id && r.Kind == RequestKind.NumberRequest
                && (r.Status == RequestStatus.Sent || r.Status == RequestStatus.Seen)).ToListAsync(ct))
            {
                r.Withdraw(now);
            }
        }

        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{me.Id}", "reveal.withdrawn", now, $"match:{id}", $"rung={rung}"),
            cancellationToken: ct);
        return TypedResults.Ok(await DetailAsync(match, me.Id, svc, ct));
    }

    private static async Task<IResult> CloseAsync(Guid id, HttpContext http, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var (match, error) = await MyMatch(id, me, db, ct);
        if (error is not null)
        {
            return error;
        }

        match!.Close(me.Id, clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> BlockAsync(Guid id, HttpContext http, AppDbContext db, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        if (id == me.Id || !await db.Members.AnyAsync(m => m.Id == id, ct))
        {
            return Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        var now = clock.GetUtcNow();
        if (!await db.Blocks.AnyAsync(b => b.BlockerId == me.Id && b.BlockedId == id, ct))
        {
            db.Blocks.Add(Block.Create(me.Id, id, now));
        }

        foreach (var match in await db.Matches.Include(x => x.Grants)
            .Where(x => (x.MemberA == me.Id && x.MemberB == id) || (x.MemberA == id && x.MemberB == me.Id)).ToListAsync(ct))
        {
            match.Close(me.Id, now, blocked: true);
        }

        foreach (var r in await db.Requests.Where(r => ((r.FromMemberId == me.Id && r.ToMemberId == id) || (r.FromMemberId == id && r.ToMemberId == me.Id))
            && (r.Status == RequestStatus.Sent || r.Status == RequestStatus.Seen)).ToListAsync(ct))
        {
            if (r.FromMemberId == me.Id) r.Withdraw(now); else r.Decline(now);
        }

        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{me.Id}", "member.blocked", now, $"member:{id}"), cancellationToken: ct);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> PhotoAsync(Guid id, Guid photoId, string? variant, HttpContext http, AppDbContext db, IServiceProvider services, CancellationToken ct)
    {
        var me = CurrentMember.From(http);
        var photo = await db.Photos.AsNoTracking().SingleOrDefaultAsync(p => p.Id == photoId && p.MemberId == id && p.Status == ModerationStatus.Approved, ct);
        var match = await db.Matches.Include(x => x.Grants).AsNoTracking().SingleOrDefaultAsync(x =>
            ((x.MemberA == me.Id && x.MemberB == id) || (x.MemberA == id && x.MemberB == me.Id)) && (x.State == MatchState.Mutual || x.State == MatchState.Chatting), ct);
        var clear = variant != "blurred";
        var needed = clear ? Rungs.ClearPhoto : Rungs.BlurredPhoto;
        if (photo is null || match is null || match.OpenRung < needed)
        {
            return Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        return await ProfileEndpoints.PhotoFile(services, clear ? photo.ClearKey : photo.BlurredKey, http, ct);
    }
}

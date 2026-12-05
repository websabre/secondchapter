using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Features.Profile;
using SecondChapter.Domain.Matching;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Profiles;
using SecondChapter.Domain.Verification;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Matching;

/// <summary>
/// FR-30/FR-31: who may appear to whom. A profile is shown only when the member is active, verified
/// (Clear-to-Match), active in the last 14 days and has a complete card; filters are strict and mutual; blocked,
/// matched and passed people never come back. Every list re-checks this at read time, so a profile that goes
/// dormant or loses its badge vanishes at once.
/// </summary>
public sealed class DiscoveryService(AppDbContext db, TimeProvider clock,
    Microsoft.Extensions.Options.IOptions<SecondChapter.Infrastructure.Billing.FeatureFlags> flags)
{
    public static readonly TimeSpan ActiveWindow = TimeSpan.FromDays(14);

    private DateTimeOffset Now => clock.GetUtcNow();
    public DateOnly Today => MemberProfile.TodayInIndia(Now);

    /// <summary>Members who may currently be shown to others (FR-31): live, verified, active in 14 days.</summary>
    public IQueryable<Member> Visible()
    {
        var cutoff = Now - ActiveWindow;
        return db.Members.Where(m => m.Status == MemberStatus.Active && m.LastActiveAt >= cutoff
            && db.VerificationCases.Any(v => v.MemberId == m.Id && v.Status == VerificationStatus.Approved));
    }

    public Task<bool> IsClearToMatchAsync(Guid memberId, CancellationToken ct) =>
        db.VerificationCases.AnyAsync(v => v.MemberId == memberId && v.Status == VerificationStatus.Approved, ct);

    public async Task<SearchFilter> FilterForAsync(Member me, CancellationToken ct)
    {
        var filter = await db.SearchFilters.SingleOrDefaultAsync(f => f.MemberId == me.Id, ct);
        if (filter is null)
        {
            var age = me.Profile.DateOfBirth is { } dob ? MemberProfile.AgeOn(dob, Today) : 35;
            filter = SearchFilter.Default(me.Id, me.Profile.CityCode ?? "hyderabad", age);
            db.SearchFilters.Add(filter);
        }

        return filter;
    }

    public async Task<HashSet<Guid>> ExcludedForAsync(Guid me, CancellationToken ct)
    {
        var passCutoff = Now - Pass.Lifetime;
        var ids = new HashSet<Guid>();
        ids.UnionWith(await db.Blocks.Where(b => b.BlockerId == me || b.BlockedId == me)
            .Select(b => b.BlockerId == me ? b.BlockedId : b.BlockerId).ToListAsync(ct));
        ids.UnionWith(await db.Matches.Where(m => m.MemberA == me || m.MemberB == me)
            .Select(m => m.MemberA == me ? m.MemberB : m.MemberA).ToListAsync(ct));
        ids.UnionWith(await db.Passes.Where(p => p.MemberId == me && p.At > passCutoff).Select(p => p.TargetId).ToListAsync(ct));
        return ids;
    }

    public Task<bool> IsBlockedAsync(Guid a, Guid b, CancellationToken ct) =>
        db.Blocks.AnyAsync(x => (x.BlockerId == a && x.BlockedId == b) || (x.BlockerId == b && x.BlockedId == a), ct);

    /// <summary>Today's curated suggestions, computed once per India day and re-checked on every read.</summary>
    public async Task<IReadOnlyList<Guid>> TodayAsync(Member me, CancellationToken ct)
    {
        var today = Today;
        var stored = await db.DailyMatches.Where(d => d.MemberId == me.Id && d.Date == today).OrderBy(d => d.Rank)
            .Select(d => d.CandidateId).ToListAsync(ct);
        if (stored.Count == 0 && !await db.DailyMatches.AnyAsync(d => d.MemberId == me.Id && d.Date == today, ct))
        {
            stored = await ComputeAsync(me, today, ct);
        }

        // Re-check at read time: dormant, unverified, blocked, matched or passed people vanish.
        var excluded = await ExcludedForAsync(me.Id, ct);
        var visible = (await Visible().Where(m => stored.Contains(m.Id)).Select(m => m.Id).ToListAsync(ct)).ToHashSet();
        var filter = await FilterForAsync(me, ct);
        var allowed = filter.AllowedCityCodes();
        var inArea = (await db.MemberProfiles.Where(p => stored.Contains(p.MemberId) && allowed.Contains(p.CityCode!))
            .Select(p => p.MemberId).ToListAsync(ct)).ToHashSet();
        return stored.Where(id => visible.Contains(id) && inArea.Contains(id) && !excluded.Contains(id)).ToList();
    }

    /// <summary>Plus (paid, behind a feature flag) gets more daily suggestions; everyone else gets the free number.</summary>
    public async Task<int> DailyLimitAsync(Guid memberId, CancellationToken ct)
    {
        var f = flags.Value;
        if (!f.ExtraSuggestions)
        {
            return f.FreeDailySuggestions;
        }

        if (f.FreePlusForAll)
        {
            return f.PlusDailySuggestions; // pilot: Plus for everyone
        }

        if (!f.PaidPlans)
        {
            return f.FreeDailySuggestions;
        }

        var now = Now;
        var plus = await db.Subscriptions.AnyAsync(s => s.MemberId == memberId && s.EndsAt > now
            && (s.Status == Domain.Billing.SubscriptionStatus.Active || s.Status == Domain.Billing.SubscriptionStatus.Cancelled), ct);
        return plus ? f.PlusDailySuggestions : f.FreeDailySuggestions;
    }

    /// <summary>FR-80: how many live profiles match the member's filters right now (shown before payment).</summary>
    public async Task<int> LiveMatchingCountAsync(Member me, CancellationToken ct) => (await CandidatesAsync(me, Today, ct)).Count;

    /// <summary>The same count for filters the member is still editing (the filter sheet). Nothing is saved: the
    /// filter is built in memory and never added to the context.</summary>
    public async Task<int> PreviewCountAsync(Member me, SearchFilter unsaved, CancellationToken ct) =>
        (await CandidatesAsync(me, Today, ct, unsaved)).Count;

    /// <summary>A filter that is never stored, for <see cref="PreviewCountAsync"/>.</summary>
    public SearchFilter Unsaved(Member me) => SearchFilter.Default(me.Id, me.Profile.CityCode ?? "hyderabad", 35);

    private async Task<List<Guid>> ComputeAsync(Member me, DateOnly today, CancellationToken ct)
    {
        var picked = (await CandidatesAsync(me, today, ct)).Take(await DailyLimitAsync(me.Id, ct)).ToList();
        for (var i = 0; i < picked.Count; i++)
        {
            db.DailyMatches.Add(DailyMatch.Create(me.Id, today, picked[i], i));
        }

        await db.SaveChangesAsync(ct);
        return picked;
    }

    private async Task<List<Guid>> CandidatesAsync(Member me, DateOnly today, CancellationToken ct, SearchFilter? unsaved = null)
    {
        var filter = unsaved;
        if (filter is null)
        {
            filter = await FilterForAsync(me, ct);
            await db.SaveChangesAsync(ct);
        }

        var myCard = await db.ChapterCards.AsNoTracking().SingleOrDefaultAsync(c => c.MemberId == me.Id, ct);
        var myAge = me.Profile.DateOfBirth is { } d ? MemberProfile.AgeOn(d, today) : 0;
        var want = me.Profile.Gender == Gender.Woman ? Gender.Man : Gender.Woman;
        var allowed = filter.AllowedCityCodes();
        var excluded = await ExcludedForAsync(me.Id, ct);
        var alreadyLiked = await db.Requests.Where(r => r.FromMemberId == me.Id && r.Kind == RequestKind.Like
            && (r.Status == RequestStatus.Sent || r.Status == RequestStatus.Seen)).Select(r => r.ToMemberId).ToListAsync(ct);

        var pool = await Visible().AsNoTracking()
            .Where(m => m.Id != me.Id && m.Profile.Gender == want && allowed.Contains(m.Profile.CityCode!)
                && db.ChapterCards.Any(c => c.MemberId == m.Id))
            .Take(1000).ToListAsync(ct);
        var ids = pool.Select(m => m.Id).ToList();
        var cards = await db.ChapterCards.AsNoTracking().Where(c => ids.Contains(c.MemberId)).ToDictionaryAsync(c => c.MemberId, ct);
        var filters = await db.SearchFilters.AsNoTracking().Where(f => ids.Contains(f.MemberId)).ToDictionaryAsync(f => f.MemberId, ct);
        var likedMe = (await db.Requests.Where(r => r.ToMemberId == me.Id && r.Kind == RequestKind.Like
            && (r.Status == RequestStatus.Sent || r.Status == RequestStatus.Seen)).Select(r => r.FromMemberId).ToListAsync(ct)).ToHashSet();
        var rates = await ReplyRatesAsync(ids, ct);

        var picked = pool
            .Where(m => !excluded.Contains(m.Id) && !alreadyLiked.Contains(m.Id) && cards[m.Id].IsComplete && m.Profile.DateOfBirth is not null)
            .Where(m =>
            {
                var age = MemberProfile.AgeOn(m.Profile.DateOfBirth!.Value, today);
                var theirs = filters.GetValueOrDefault(m.Id);
                return filter.Accepts(m.Profile.CityCode, age, m.Profile.Languages, cards[m.Id].Children, m.Profile.Community)
                    // Mutual: I must also fit what they chose to look for (defaults are not a choice).
                    && (theirs?.ChosenAt is null || theirs.Accepts(me.Profile.CityCode, myAge, me.Profile.Languages, myCard?.Children, me.Profile.Community));
            })
            .OrderByDescending(m => likedMe.Contains(m.Id))
            .ThenByDescending(m => rates.GetValueOrDefault(m.Id) ?? 50)
            .ThenByDescending(m => m.LastActiveAt)
            .ThenBy(m => HashCode.Combine(m.Id, today.DayNumber, me.Id))
            .Select(m => m.Id)
            .ToList();
        return picked;
    }

    /// <summary>FR-31 reply rate: answered share of likes and number requests received 7-90 days ago.</summary>
    public async Task<Dictionary<Guid, int?>> ReplyRatesAsync(IReadOnlyCollection<Guid> memberIds, CancellationToken ct)
    {
        var from = Now.AddDays(-90);
        var to = Now.AddDays(-7);
        var rows = await db.Requests.Where(r => memberIds.Contains(r.ToMemberId) && r.Kind != RequestKind.Message && r.SentAt >= from && r.SentAt <= to)
            .GroupBy(r => r.ToMemberId)
            .Select(g => new { Id = g.Key, Total = g.Count(), Answered = g.Count(r => r.Status == RequestStatus.Accepted || r.Status == RequestStatus.Declined) })
            .ToListAsync(ct);
        return memberIds.ToDictionary(id => id, id => rows.FirstOrDefault(r => r.Id == id) is { } r ? ReplyRate.Percent(r.Answered, r.Total) : null);
    }

    /// <summary>The card one member sees of another at an open rung, with last-active and reply rate.</summary>
    public async Task<ProfileProjection.ProfileCard?> CardAsync(Guid memberId, int openRung, CancellationToken ct)
    {
        var m = await db.Members.AsNoTracking().SingleOrDefaultAsync(x => x.Id == memberId, ct);
        if (m is null)
        {
            return null;
        }

        var card = await db.ChapterCards.AsNoTracking().SingleOrDefaultAsync(c => c.MemberId == memberId, ct);
        var photos = openRung >= Rungs.BlurredPhoto ? await db.Photos.AsNoTracking().Where(p => p.MemberId == memberId).ToListAsync(ct) : [];
        var verified = await IsClearToMatchAsync(memberId, ct);
        var rate = (await ReplyRatesAsync([memberId], ct))[memberId];
        return ProfileProjection.For(m, card, photos, verified, openRung, Today, m.LastActiveAt, rate);
    }
}

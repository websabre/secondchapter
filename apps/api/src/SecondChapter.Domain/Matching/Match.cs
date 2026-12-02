using SecondChapter.Domain.Profiles;

namespace SecondChapter.Domain.Matching;

public enum MatchState { Mutual = 1, Chatting = 2, Closed = 3, Blocked = 4 }

/// <summary>
/// Two members who both said yes. Drives chat (M6) and the Reveal Ladder (FR-40): a rung opens only when both
/// sides have agreed and the rung below is open; either side can withdraw, which closes that rung and every
/// rung above it. Rung 1 (blurred photo) opens on the mutual like itself (decision 2026-12-02).
/// </summary>
public sealed class Match
{
    private readonly List<RevealGrant> _grants = [];

    public Guid Id { get; private set; }
    public Guid MemberA { get; private set; }
    public Guid MemberB { get; private set; }
    public MatchState State { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public Guid? ClosedBy { get; private set; }
    public IReadOnlyList<RevealGrant> Grants => _grants;

    private Match() { }

    public static Match Create(Guid one, Guid other, DateTimeOffset now)
    {
        var (a, b) = one.CompareTo(other) < 0 ? (one, other) : (other, one); // one row per pair
        var m = new Match { Id = Guid.CreateVersion7(now), MemberA = a, MemberB = b, State = MatchState.Mutual, CreatedAt = now };
        for (var rung = Rungs.BlurredPhoto; rung <= Rungs.FullCard; rung++)
        {
            m._grants.Add(RevealGrant.Create(m.Id, rung));
        }

        m.Grant(a, Rungs.BlurredPhoto, now);
        m.Grant(b, Rungs.BlurredPhoto, now);
        return m;
    }

    public bool Includes(Guid member) => member == MemberA || member == MemberB;

    public Guid Other(Guid member) => member == MemberA ? MemberB : member == MemberB ? MemberA : throw new ArgumentException("Not in this match.");

    public bool IsActive => State is MatchState.Mutual or MatchState.Chatting;

    /// <summary>The highest open rung (0 when none).</summary>
    public int OpenRung => _grants.Where(g => g.OpenedAt is not null).Select(g => g.Rung).DefaultIfEmpty(0).Max();

    public RevealGrant GrantFor(int rung) => _grants.Single(g => g.Rung == rung);

    /// <summary>One side agrees to open a rung. Returns true when this opened it (both sides now agree).</summary>
    public bool Grant(Guid member, int rung, DateTimeOffset now)
    {
        RequireActive(member);
        if (rung is < Rungs.BlurredPhoto or > Rungs.FullCard)
        {
            throw new ArgumentException("Unknown rung.", nameof(rung));
        }

        if (rung > Rungs.BlurredPhoto && GrantFor(rung - 1).OpenedAt is null)
        {
            throw new InvalidOperationException("Open the step before this one first.");
        }

        return GrantFor(rung).Agree(member == MemberA, now);
    }

    /// <summary>Either side closes a rung again; every higher rung closes with it.</summary>
    public void Withdraw(Guid member, int rung, DateTimeOffset now)
    {
        RequireActive(member);
        foreach (var g in _grants.Where(g => g.Rung >= rung))
        {
            g.Withdraw(member == MemberA);
        }
    }

    public void MarkChatting()
    {
        if (State == MatchState.Mutual)
        {
            State = MatchState.Chatting;
        }
    }

    /// <summary>Closing is allowed at any time by either side; everything revealed closes.</summary>
    public void Close(Guid member, DateTimeOffset now, bool blocked = false)
    {
        if (!Includes(member))
        {
            throw new ArgumentException("Not in this match.");
        }

        if (!IsActive)
        {
            return;
        }

        State = blocked ? MatchState.Blocked : MatchState.Closed;
        ClosedAt = now;
        ClosedBy = member;
        foreach (var g in _grants)
        {
            g.Withdraw(true);
            g.Withdraw(false);
        }
    }

    private void RequireActive(Guid member)
    {
        if (!Includes(member))
        {
            throw new ArgumentException("Not in this match.");
        }

        if (!IsActive)
        {
            throw new InvalidOperationException("This match is closed.");
        }
    }
}

/// <summary>Both flags are required to open a rung (spec: RevealGrant).</summary>
public sealed class RevealGrant
{
    public Guid MatchId { get; private set; }
    public int Rung { get; private set; }
    public bool GrantedByA { get; private set; }
    public bool GrantedByB { get; private set; }
    public DateTimeOffset? OpenedAt { get; private set; }

    private RevealGrant() { }

    internal static RevealGrant Create(Guid matchId, int rung) => new() { MatchId = matchId, Rung = rung };

    public bool GrantedBy(bool sideA) => sideA ? GrantedByA : GrantedByB;

    internal bool Agree(bool sideA, DateTimeOffset now)
    {
        if (sideA) GrantedByA = true; else GrantedByB = true;
        if (GrantedByA && GrantedByB && OpenedAt is null)
        {
            OpenedAt = now;
            return true;
        }

        return false;
    }

    internal void Withdraw(bool sideA)
    {
        if (sideA) GrantedByA = false; else GrantedByB = false;
        OpenedAt = null;
    }
}

using SecondChapter.Domain.Matching;

namespace SecondChapter.UnitTests.Matching;

public class MatchingDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid A = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid B = Guid.Parse("00000000-0000-0000-0000-00000000000b");

    [Fact]
    public void A_new_match_opens_rung_one_and_stores_the_pair_once_in_order()
    {
        var m = Match.Create(B, A, Now);
        Assert.Equal(A, m.MemberA);
        Assert.Equal(1, m.OpenRung);
        Assert.Equal(4, m.Grants.Count);
    }

    [Fact]
    public void Rung_opens_only_when_both_agree_and_in_order()
    {
        var m = Match.Create(A, B, Now);
        Assert.False(m.Grant(A, 2, Now));
        Assert.Equal(1, m.OpenRung);
        Assert.Throws<InvalidOperationException>(() => m.Grant(A, 3, Now)); // rung 2 not open yet
        Assert.True(m.Grant(B, 2, Now));
        Assert.Equal(2, m.OpenRung);
    }

    [Fact]
    public void Either_side_withdrawing_closes_that_rung_and_all_above()
    {
        var m = Match.Create(A, B, Now);
        foreach (var r in new[] { 2, 3, 4 })
        {
            m.Grant(A, r, Now);
            m.Grant(B, r, Now);
        }

        Assert.Equal(4, m.OpenRung);
        m.Withdraw(B, 3, Now);
        Assert.Equal(2, m.OpenRung);
        Assert.False(m.GrantFor(4).GrantedByB);
        Assert.False(m.GrantFor(3).GrantedByB);
        Assert.True(m.GrantFor(3).GrantedByA); // A's offer stays; it reopens if B agrees again
        Assert.True(m.Grant(B, 3, Now));
    }

    [Fact]
    public void Closing_ends_everything_and_outsiders_cannot_act()
    {
        var m = Match.Create(A, B, Now);
        Assert.Throws<ArgumentException>(() => m.Grant(Guid.NewGuid(), 2, Now));
        m.Close(B, Now);
        Assert.Equal(0, m.OpenRung);
        Assert.Throws<InvalidOperationException>(() => m.Grant(A, 1, Now));
    }

    [Fact]
    public void Request_history_goes_sent_seen_then_one_final_status()
    {
        var r = Request.Create(RequestKind.Like, A, B, Now);
        r.MarkSeen(Now.AddMinutes(5));
        r.Accept(Now.AddMinutes(10));
        Assert.Equal(RequestStatus.Accepted, r.Status);
        Assert.Equal(Now.AddMinutes(5), r.SeenAt);
        Assert.Throws<InvalidOperationException>(() => r.Decline(Now));
        Assert.Throws<ArgumentException>(() => Request.Create(RequestKind.Like, A, A, Now));
    }

    [Fact]
    public void Requests_expire_after_their_lifetime()
    {
        var like = Request.Create(RequestKind.Like, A, B, Now);
        like.ExpireIfDue(Now.AddDays(29));
        Assert.Equal(RequestStatus.Sent, like.Status);
        like.ExpireIfDue(Now.AddDays(30));
        Assert.Equal(RequestStatus.Expired, like.Status);
        Assert.Equal(Now.AddDays(14), Request.Create(RequestKind.NumberRequest, A, B, Now).ExpiresAt);
    }

    [Fact]
    public void Search_area_never_crosses_the_state_line()
    {
        var f = SearchFilter.Default(A, "khammam", 40);
        f.Set("khammam", 200, 30, 50, null, ChildrenFilter.Any, null, Now);
        var cities = f.AllowedCityCodes();
        Assert.Contains("hyderabad", cities);
        Assert.DoesNotContain("vijayawada", cities); // 98 km away, but in Andhra Pradesh
        Assert.DoesNotContain("guntur", cities);
    }

    [Fact]
    public void Filter_checks_age_language_children_and_community()
    {
        var f = SearchFilter.Default(A, "hyderabad", 40);
        f.Set("hyderabad", 50, 35, 45, ["te"], ChildrenFilter.NoChildren, "x", Now);
        Assert.True(f.Accepts("secunderabad", 40, ["te", "en"], 0, "x"));
        Assert.False(f.Accepts("secunderabad", 46, ["te"], 0, "x"));
        Assert.False(f.Accepts("secunderabad", 40, ["en"], 0, "x"));
        Assert.False(f.Accepts("secunderabad", 40, ["te"], 1, "x"));
        Assert.False(f.Accepts("secunderabad", 40, ["te"], 0, "y"));
        Assert.False(f.Accepts("warangal", 40, ["te"], 0, "x")); // 140 km
    }

    [Theory]
    [InlineData(0, 2, null)]
    [InlineData(2, 4, 50)]
    [InlineData(3, 3, 100)]
    public void Reply_rate_needs_enough_requests(int answered, int received, int? expected)
    {
        Assert.Equal(expected, ReplyRate.Percent(answered, received));
    }
}

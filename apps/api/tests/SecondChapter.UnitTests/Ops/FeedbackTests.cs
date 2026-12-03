using SecondChapter.Domain.Ops;

namespace SecondChapter.UnitTests.Ops;

public class FeedbackTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 4, 0, 0, TimeSpan.Zero);
    private static readonly Guid Member = Guid.NewGuid();

    [Fact]
    public void Feedback_is_anonymous_unless_the_member_asks_to_be_contacted()
    {
        Assert.Null(Feedback.Create(Member, 4, "Fine", "general", contactMe: false, Now).MemberId);
        Assert.Equal(Member, Feedback.Create(Member, 4, "Fine", "general", contactMe: true, Now).MemberId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void Rating_must_be_one_to_five(int rating) =>
        Assert.Throws<ArgumentException>(() => Feedback.Create(Member, rating, null, "general", false, Now));

    [Fact]
    public void Context_must_be_known_and_text_is_bounded()
    {
        Assert.Throws<ArgumentException>(() => Feedback.Create(Member, 3, null, "somewhere", false, Now));
        Assert.Throws<ArgumentException>(() => Feedback.Create(Member, 3, new string('a', 1001), "general", false, Now));
        Assert.Equal(1000, Feedback.Create(Member, 3, new string('a', 1000), "after_payment", false, Now).Text!.Length);
    }

    [Fact]
    public void Funnel_events_are_in_journey_order()
    {
        Assert.Equal(FunnelEvents.WaitlistJoined, FunnelEvents.All[0]);
        Assert.Equal(FunnelEvents.FirstPayment, FunnelEvents.All[^1]);
        Assert.Equal(FunnelEvents.All.Count, FunnelEvents.All.Distinct().Count());
    }
}

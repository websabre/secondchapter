using SecondChapter.Domain.Safety;
using SecondChapter.Domain.Support;

namespace SecondChapter.UnitTests.Safety;

public class SafetySupportDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Reports_are_due_within_24_hours_and_resolved_once()
    {
        var r = Report.Create(Guid.NewGuid(), Guid.NewGuid(), "harassment", "  rude  ", null, null, Now);
        Assert.Equal(Now.AddHours(24), r.DueAt);
        Assert.Equal("rude", r.Note);
        Assert.False(r.IsOverdue(Now.AddHours(23)));
        Assert.True(r.IsOverdue(Now.AddHours(25)));
        Assert.Throws<ArgumentException>(() => r.Resolve(Guid.NewGuid(), "ban_forever", null, Now));
        r.Resolve(Guid.NewGuid(), Report.Outcomes.Warned, null, Now);
        Assert.False(r.IsOverdue(Now.AddDays(3)));
        Assert.Throws<InvalidOperationException>(() => r.Resolve(Guid.NewGuid(), Report.Outcomes.NoAction, null, Now));
    }

    [Fact]
    public void Reports_need_a_known_reason_and_not_yourself()
    {
        var me = Guid.NewGuid();
        Assert.Throws<ArgumentException>(() => Report.Create(me, Guid.NewGuid(), "dislike", null, null, null, Now));
        Assert.Throws<ArgumentException>(() => Report.Create(me, me, "other", null, null, null, Now));
    }

    [Fact]
    public void Ticket_escalates_only_when_unanswered_past_due_and_a_member_reply_resets_the_clock()
    {
        var t = SupportTicket.Open(Guid.NewGuid(), "account", "Help", TimeSpan.FromHours(24), Now);
        Assert.False(t.NeedsEscalation(Now.AddHours(23)));
        Assert.True(t.NeedsEscalation(Now.AddHours(25)));

        t.AddMessage(true, Guid.NewGuid(), "We're on it", Now.AddHours(2), TimeSpan.FromHours(24));
        Assert.Equal(TicketStatus.Answered, t.Status);
        Assert.False(t.NeedsEscalation(Now.AddDays(5)));

        t.AddMessage(false, t.MemberId, "Still broken", Now.AddDays(1), TimeSpan.FromHours(24));
        Assert.Equal(TicketStatus.Open, t.Status);
        Assert.Equal(Now.AddDays(2), t.ResponseDueAt);
        Assert.Throws<ArgumentException>(() => SupportTicket.Open(Guid.NewGuid(), "random", "x", TimeSpan.FromHours(24), Now));
    }
}

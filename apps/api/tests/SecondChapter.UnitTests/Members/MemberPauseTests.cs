using SecondChapter.Domain.Common;
using SecondChapter.Domain.Members;

namespace SecondChapter.UnitTests.Members;

public class MemberPauseTests
{
    private static Member New()
    {
        PhoneNumber.TryParse("9876543210", out var phone);
        return Member.Create(phone, "en", DateTimeOffset.UtcNow.AddDays(-30));
    }

    [Fact]
    public void Pause_and_resume_only_from_the_right_state_and_resume_counts_as_activity()
    {
        var m = New();
        Assert.True(m.Pause());
        Assert.False(m.Pause());
        Assert.True(m.CanSignIn);
        var now = DateTimeOffset.UtcNow;
        Assert.True(m.Resume(now));
        Assert.Equal(now, m.LastActiveAt);
        Assert.False(m.Resume(now));
    }

    [Fact]
    public void A_suspended_or_deleting_member_cannot_pause_or_resume_into_active()
    {
        var m = New();
        m.Suspend();
        Assert.False(m.Pause());
        Assert.False(m.Resume(DateTimeOffset.UtcNow));
        Assert.Equal(MemberStatus.Suspended, m.Status);
    }
}

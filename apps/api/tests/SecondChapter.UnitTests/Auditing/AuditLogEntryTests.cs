using SecondChapter.Domain.Auditing;

namespace SecondChapter.UnitTests.Auditing;

public class AuditLogEntryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Create_sets_fields_and_trims()
    {
        var e = AuditLogEntry.Create(AuditActorType.Staff, "  staff:abc ", AuditActions.StaffLoginSucceeded, Now, " staff:abc ", "  ");

        Assert.Equal("staff:abc", e.Actor);
        Assert.Equal(AuditActions.StaffLoginSucceeded, e.Action);
        Assert.Equal("staff:abc", e.Target);
        Assert.Null(e.Detail);
        Assert.Equal(AuditActorType.Staff, e.ActorType);
        Assert.Equal(Now, e.At);
    }

    [Theory]
    [InlineData("", "a.b")]
    [InlineData("  ", "a.b")]
    [InlineData("system", "")]
    public void Create_requires_actor_and_action(string actor, string action)
    {
        Assert.Throws<ArgumentException>(() => AuditLogEntry.Create(AuditActorType.System, actor, action, Now));
    }

    [Fact]
    public void Create_rejects_non_utc_timestamps()
    {
        var ist = new DateTimeOffset(2026, 12, 1, 15, 30, 0, TimeSpan.FromHours(5.5));
        Assert.Throws<ArgumentException>(() => AuditLogEntry.Create(AuditActorType.System, "system", "x", ist));
    }

    [Fact]
    public void Create_rejects_overlong_detail()
    {
        var detail = new string('x', AuditLogEntry.MaxDetailLength + 1);
        Assert.Throws<ArgumentException>(() => AuditLogEntry.Create(AuditActorType.System, "system", "x", Now, detail: detail));
    }
}

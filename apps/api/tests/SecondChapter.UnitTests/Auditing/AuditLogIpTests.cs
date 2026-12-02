using SecondChapter.Domain.Auditing;

namespace SecondChapter.UnitTests.Auditing;

public class AuditLogIpTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);

    private static AuditLogEntry Entry(AuditActorType type, string action) =>
        AuditLogEntry.Create(type, type == AuditActorType.Staff ? "staff:1" : "x", action, Now);

    [Theory]
    [InlineData(AuditActorType.Staff, "waitlist.exported", true)]
    [InlineData(AuditActorType.Staff, "staff.login.succeeded", true)]
    [InlineData(AuditActorType.Anonymous, "staff.login.failed", true)]
    [InlineData(AuditActorType.Member, "member.identity.changed", false)]
    [InlineData(AuditActorType.System, "staff.seeded", false)]
    [InlineData(AuditActorType.Anonymous, "waitlist.joined", false)]
    public void Ip_is_kept_only_for_staff_actions_and_staff_sign_in_attempts(AuditActorType type, string action, bool expected)
    {
        Assert.Equal(expected, AuditLogIp.MayRecordIp(Entry(type, action)));
        Assert.Equal(expected, AuditLogIp.For(Entry(type, action), "203.0.113.7") is not null);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-ip")]
    public void Missing_or_invalid_ip_is_not_stored(string? ip)
    {
        Assert.Null(AuditLogIp.For(Entry(AuditActorType.Staff, "x"), ip));
    }

    [Fact]
    public void Ipv4_mapped_ipv6_is_stored_as_ipv4()
    {
        Assert.Equal("203.0.113.7", AuditLogIp.For(Entry(AuditActorType.Staff, "x"), "::ffff:203.0.113.7")!.Ip);
    }

    [Theory]
    [InlineData("203.0.113.77", "203.0.113.0")]
    [InlineData("2001:db8:abcd:12:1:2:3:4", "2001:db8:abcd::")]
    [InlineData("garbage", "masked")]
    public void Masking_drops_the_host_part(string ip, string expected)
    {
        Assert.Equal(expected, AuditLogIp.MaskAddress(ip));
    }

    [Fact]
    public void Mask_is_applied_once()
    {
        var ip = AuditLogIp.For(Entry(AuditActorType.Staff, "x"), "203.0.113.77")!;
        ip.Mask(Now);
        ip.Mask(Now.AddDays(1));

        Assert.Equal("203.0.113.0", ip.Ip);
        Assert.Equal(Now, ip.MaskedAt);
    }
}

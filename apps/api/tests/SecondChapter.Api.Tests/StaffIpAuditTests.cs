using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Tests;

[Collection(ApiCollection.Name)]
public class StaffIpAuditTests(ApiFixture fixture)
{
    [Fact]
    public async Task Staff_ip_is_stored_beside_the_record_and_member_ip_is_not()
    {
        await using var factory = fixture.CreateFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var writer = scope.ServiceProvider.GetRequiredService<IAuditWriter>();
        var staff = AuditLogEntry.Create(AuditActorType.Staff, $"staff:{Guid.NewGuid()}", "test.staff", DateTimeOffset.UtcNow);
        var member = AuditLogEntry.Create(AuditActorType.Member, $"member:{Guid.NewGuid()}", "test.member", DateTimeOffset.UtcNow);

        await writer.AppendAsync(staff, "203.0.113.7");
        await writer.AppendAsync(member, "198.51.100.9");

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal("203.0.113.7", (await db.AuditLogIps.SingleAsync(x => x.AuditId == staff.Id)).Ip);
        Assert.False(await db.AuditLogIps.AnyAsync(x => x.AuditId == member.Id));
    }

    [Fact]
    public async Task Retention_job_masks_old_staff_ips_and_keeps_recent_ones_and_the_records()
    {
        await using var factory = fixture.CreateFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var writer = scope.ServiceProvider.GetRequiredService<IAuditWriter>();
        var old = AuditLogEntry.Create(AuditActorType.Staff, "staff:old", "test.old", DateTimeOffset.UtcNow.AddDays(-400));
        var recent = AuditLogEntry.Create(AuditActorType.Staff, "staff:recent", "test.recent", DateTimeOffset.UtcNow.AddDays(-10));
        await writer.AppendAsync(old, "203.0.113.77");
        await writer.AppendAsync(recent, "203.0.113.88");

        var masked = await scope.ServiceProvider.GetRequiredService<StaffIpRetentionJob>().RunAsync();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.ChangeTracker.Clear();
        Assert.True(masked >= 1);
        var oldIp = await db.AuditLogIps.SingleAsync(x => x.AuditId == old.Id);
        Assert.Equal("203.0.113.0", oldIp.Ip);
        Assert.NotNull(oldIp.MaskedAt);
        Assert.Equal("203.0.113.88", (await db.AuditLogIps.SingleAsync(x => x.AuditId == recent.Id)).Ip);
        Assert.True(await db.AuditLog.AnyAsync(x => x.Id == old.Id)); // the audit record itself is untouched
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SecondChapter.Application.Abstractions;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Domain.Auditing;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Tests;

[Collection(ApiCollection.Name)]
public class AuditLogTests(ApiFixture fixture)
{
    [Fact]
    public async Task Audit_records_can_be_appended_and_read_back()
    {
        await using var factory = fixture.CreateFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var writer = scope.ServiceProvider.GetRequiredService<IAuditWriter>();
        var marker = Guid.NewGuid().ToString();

        await writer.AppendAsync(AuditLogEntry.Create(AuditActorType.System, "system", "test.append", DateTimeOffset.UtcNow, detail: marker));

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await db.AuditLog.AsNoTracking().SingleAsync(x => x.Detail == marker);
        Assert.True(saved.Id > 0);
        Assert.Equal(AuditActorType.System, saved.ActorType);
    }

    [Theory]
    [InlineData("UPDATE audit_log SET action = 'tampered'")]
    [InlineData("DELETE FROM audit_log")]
    [InlineData("TRUNCATE audit_log CASCADE")] // CASCADE would get past the audit_log_ip foreign key; the trigger still stops it
    public async Task Database_blocks_update_delete_and_truncate(string sql)
    {
        await using var factory = fixture.CreateFactory();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IAuditWriter>()
                .AppendAsync(AuditLogEntry.Create(AuditActorType.System, "system", "test.seed", DateTimeOffset.UtcNow));
        }

        await using var conn = new NpgsqlConnection(fixture.PostgresConnectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);

        var ex = await Assert.ThrowsAsync<PostgresException>(() => cmd.ExecuteNonQueryAsync());
        Assert.Contains("append-only", ex.MessageText);
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Infrastructure.Jobs;

public sealed class StaffAuditOptions
{
    public const string SectionName = "StaffAudit";

    /// <summary>
    /// Days a staff IP is kept in full before its last part is masked.
    /// TODO(counsel): confirm the retention period (docs/open-questions.md). 365 is a placeholder.
    /// </summary>
    public int IpRetentionDays { get; set; } = 365;
}

/// <summary>Daily: masks staff IP addresses older than the retention period. The audit records stay.</summary>
public sealed class StaffIpRetentionJob(
    AppDbContext db, TimeProvider clock, IOptions<StaffAuditOptions> options, ILogger<StaffIpRetentionJob> logger)
{
    private const int BatchSize = 500;

    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var cutoff = now.AddDays(-options.Value.IpRetentionDays);
        var total = 0;

        while (true)
        {
            var batch = await db.AuditLogIps
                .Where(ip => ip.MaskedAt == null && db.AuditLog.Any(a => a.Id == ip.AuditId && a.At < cutoff))
                .OrderBy(ip => ip.AuditId)
                .Take(BatchSize)
                .ToListAsync(ct);
            if (batch.Count == 0)
            {
                break;
            }

            batch.ForEach(ip => ip.Mask(now));
            await db.SaveChangesAsync(ct);
            total += batch.Count;
        }

        logger.LogInformation("Masked {Count} staff IP addresses older than {Days} days", total, options.Value.IpRetentionDays);
        return total;
    }
}

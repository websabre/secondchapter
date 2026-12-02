using SecondChapter.Domain.Auditing;

namespace SecondChapter.Application.Abstractions;

/// <summary>Appends audit records. There is deliberately no update or delete.</summary>
public interface IAuditWriter
{
    /// <param name="staffIp">
    /// Client IP for staff actions and staff-console sign-in attempts only; ignored for any other record.
    /// </param>
    Task AppendAsync(AuditLogEntry entry, string? staffIp = null, CancellationToken cancellationToken = default);
}

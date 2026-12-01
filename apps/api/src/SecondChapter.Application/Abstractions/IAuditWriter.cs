using SecondChapter.Domain.Auditing;

namespace SecondChapter.Application.Abstractions;

/// <summary>Appends audit records. There is deliberately no update or delete.</summary>
public interface IAuditWriter
{
    Task AppendAsync(AuditLogEntry entry, CancellationToken cancellationToken = default);
}

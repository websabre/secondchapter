using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Infrastructure.Staff;

namespace SecondChapter.Admin.Security;

/// <summary>
/// Writes one append-only record for every staff sign-in outcome, with the client IP (staff only; see
/// AuditLogIp). Never records the typed email for unknown accounts, nor passwords or codes.
/// </summary>
public sealed class StaffLoginAudit(IAuditWriter writer, TimeProvider clock, IHttpContextAccessor http)
{
    public static string ActorFor(StaffUser user) => $"staff:{user.Id}";

    public Task RecordAsync(string action, StaffUser? user, string? detail = null, CancellationToken ct = default)
    {
        var entry = user is null
            ? AuditLogEntry.Create(AuditActorType.Anonymous, "anonymous", action, clock.GetUtcNow(), detail: detail)
            : AuditLogEntry.Create(AuditActorType.Staff, ActorFor(user), action, clock.GetUtcNow(), ActorFor(user), detail);
        return writer.AppendAsync(entry, http.HttpContext?.Connection.RemoteIpAddress?.ToString(), ct);
    }
}

using System.Net;
using System.Net.Sockets;

namespace SecondChapter.Domain.Auditing;

/// <summary>
/// The client IP address of a staff audit record. Kept outside <see cref="AuditLogEntry"/> so it can be
/// masked after the retention period without touching the append-only audit record.
/// Stored only for staff actions and staff-console sign-in attempts, never for member activity.
/// Never sent to analytics or error tracking.
/// </summary>
public sealed class AuditLogIp
{
    public long AuditId { get; private set; }
    public string Ip { get; private set; } = default!;
    public DateTimeOffset? MaskedAt { get; private set; }

    private AuditLogIp() { }

    /// <summary>
    /// For an already-saved entry (its Id is set). Returns null when the entry may not carry an IP or the
    /// address does not parse.
    /// </summary>
    public static AuditLogIp? For(AuditLogEntry entry, string? ip)
    {
        if (!MayRecordIp(entry) || string.IsNullOrWhiteSpace(ip) || !IPAddress.TryParse(ip.Trim(), out var parsed))
        {
            return null;
        }

        if (parsed.IsIPv4MappedToIPv6)
        {
            parsed = parsed.MapToIPv4();
        }

        return new AuditLogIp { AuditId = entry.Id, Ip = parsed.ToString() };
    }

    /// <summary>Staff actors, plus sign-in attempts on the staff console (which may be anonymous).</summary>
    public static bool MayRecordIp(AuditLogEntry entry) =>
        entry.ActorType == AuditActorType.Staff ||
        (entry.ActorType == AuditActorType.Anonymous && entry.Action.StartsWith("staff.", StringComparison.Ordinal));

    public void Mask(DateTimeOffset now)
    {
        if (MaskedAt is not null)
        {
            return;
        }

        Ip = MaskAddress(Ip);
        MaskedAt = now;
    }

    /// <summary>IPv4: zero the last octet (a.b.c.0). IPv6: keep the first 48 bits.</summary>
    public static string MaskAddress(string ip)
    {
        if (!IPAddress.TryParse(ip, out var address))
        {
            return "masked";
        }

        var bytes = address.GetAddressBytes();
        var keep = address.AddressFamily == AddressFamily.InterNetwork ? 3 : 6;
        for (var i = keep; i < bytes.Length; i++)
        {
            bytes[i] = 0;
        }

        return new IPAddress(bytes).ToString();
    }
}

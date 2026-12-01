namespace SecondChapter.Api.Internal;

/// <summary>
/// Admin endpoints are served only on a separate port that the reverse proxy never routes to,
/// and additionally require a shared key known only to the admin container.
/// </summary>
public sealed class InternalApiOptions
{
    public const string SectionName = "InternalApi";
    public const string KeyHeader = SecondChapter.ServiceDefaults.InternalApiHeaders.Key;

    /// <summary>Local TCP port admin endpoints listen on (8081 in containers).</summary>
    public int Port { get; set; } = 8081;

    /// <summary>Shared secret; if empty, admin endpoints refuse every call (fail closed).</summary>
    public string Key { get; set; } = string.Empty;
}

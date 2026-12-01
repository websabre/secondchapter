namespace SecondChapter.ServiceDefaults;

/// <summary>Shared between the API (which checks it) and the admin console (which sends it).</summary>
public static class InternalApiHeaders
{
    public const string Key = "X-Internal-Key";
}

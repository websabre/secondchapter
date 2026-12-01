namespace SecondChapter.ServiceDefaults;

/// <summary>Build and environment facts for status endpoints and telemetry tags.</summary>
public sealed record AppInfo(string Service, string Version, string Environment);

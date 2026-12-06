using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using SecondChapter.Api.Internal;
using SecondChapter.ServiceDefaults;

namespace SecondChapter.Api.Endpoints;

public static class SystemEndpoints
{
    public static IEndpointRouteBuilder MapSystemEndpoints(this IEndpointRouteBuilder app)
    {
        var v1 = app.MapGroup("/v1").WithTags("System");

        v1.MapGet("/status", (AppInfo info, TimeProvider clock, IOptionsMonitor<AppStatusOptions> options) =>
                TypedResults.Ok(StatusResponse.Create(info, clock.GetUtcNow(), options.CurrentValue)))
            .WithName("GetStatus")
            .WithSummary("Service status for the app's hello screen and uptime checks.")
            .WithDescription("Also tells the app the oldest version it may run (minAppVersion) and whether the service is "
                + "closed for maintenance. Both are set by the operator (AppStatus settings); null minAppVersion means any "
                + "version may run. Status stays \"ok\" during maintenance, so uptime checks do not alert.");

        // Admin endpoints: internal port + shared key only, and never in the public OpenAPI document.
        var admin = app.MapGroup("/admin/v1")
            .AddEndpointFilter<InternalOnlyFilter>()
            .ExcludeFromDescription();

        admin.MapGet("/ping", (AppInfo info, TimeProvider clock, IOptionsMonitor<AppStatusOptions> options) =>
            TypedResults.Ok(StatusResponse.Create(info, clock.GetUtcNow(), options.CurrentValue)));

        return app;
    }
}

/// <summary>
/// Operator switches the app reads from <c>GET /v1/status</c> (UI decision 3, slice K). Set by environment variables
/// (<c>AppStatus__MinAppVersion</c>, <c>AppStatus__Maintenance</c>, <c>AppStatus__MaintenanceUntil</c>).
/// </summary>
public sealed partial class AppStatusOptions
{
    public const string SectionName = "AppStatus";

    /// <summary>Oldest Android app version (major.minor.patch) allowed to run; older apps must update. Null: any.</summary>
    public string? MinAppVersion { get; set; }

    /// <summary>The service is closed for maintenance; the app shows the maintenance screen.</summary>
    public bool Maintenance { get; set; }

    /// <summary>When maintenance is expected to end, shown to members. Ignored unless maintenance is on.</summary>
    public DateTimeOffset? MaintenanceUntil { get; set; }

    public static bool IsVersion(string value) => VersionPattern().IsMatch(value);

    [GeneratedRegex(@"^\d{1,4}\.\d{1,4}\.\d{1,4}$")]
    private static partial Regex VersionPattern();
}

public sealed record StatusResponse(
    string Status,
    string Service,
    string Version,
    string Environment,
    DateTimeOffset ServerTime,
    string? MinAppVersion = null,
    bool Maintenance = false,
    DateTimeOffset? MaintenanceUntil = null)
{
    public static StatusResponse Create(AppInfo info, DateTimeOffset now, AppStatusOptions o) => new(
        "ok", info.Service, info.Version, info.Environment, now,
        string.IsNullOrWhiteSpace(o.MinAppVersion) ? null : o.MinAppVersion,
        o.Maintenance,
        o.Maintenance && o.MaintenanceUntil > now ? o.MaintenanceUntil : null);
}

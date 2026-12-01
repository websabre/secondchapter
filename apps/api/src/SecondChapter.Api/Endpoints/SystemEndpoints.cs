using SecondChapter.Api.Internal;
using SecondChapter.ServiceDefaults;

namespace SecondChapter.Api.Endpoints;

public static class SystemEndpoints
{
    public static IEndpointRouteBuilder MapSystemEndpoints(this IEndpointRouteBuilder app)
    {
        var v1 = app.MapGroup("/v1").WithTags("System");

        v1.MapGet("/status", (AppInfo info, TimeProvider clock) =>
                TypedResults.Ok(new StatusResponse("ok", info.Service, info.Version, info.Environment, clock.GetUtcNow())))
            .WithName("GetStatus")
            .WithSummary("Service status for the app's hello screen and uptime checks.");

        // Admin endpoints: internal port + shared key only, and never in the public OpenAPI document.
        var admin = app.MapGroup("/admin/v1")
            .AddEndpointFilter<InternalOnlyFilter>()
            .ExcludeFromDescription();

        admin.MapGet("/ping", (AppInfo info, TimeProvider clock) =>
            TypedResults.Ok(new StatusResponse("ok", info.Service, info.Version, info.Environment, clock.GetUtcNow())));

        return app;
    }
}

public sealed record StatusResponse(string Status, string Service, string Version, string Environment, DateTimeOffset ServerTime);

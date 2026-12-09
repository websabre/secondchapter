using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Sentry;
using Sentry.AspNetCore;
using SecondChapter.ServiceDefaults.Observability;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace SecondChapter.ServiceDefaults;

public static class ServiceDefaultsExtensions
{
    public const string ReadyTag = "ready";

    /// <summary>
    /// Structured logging (JSON to stdout), Sentry with PII scrubbing, forwarded headers from the
    /// reverse proxy, and base health checks. Shared by the API and the admin console.
    /// </summary>
    public static WebApplicationBuilder AddServiceDefaults(this WebApplicationBuilder builder, string serviceName)
    {
        var config = builder.Configuration;
        var environment = builder.Environment.EnvironmentName.ToLowerInvariant();
        var version = config["App:Version"] is { Length: > 0 } v ? v : "dev";
        var appInfo = new AppInfo(serviceName, version, environment);
        builder.Services.AddSingleton(appInfo);

        var sentryDsn = config["Sentry:Dsn"] ?? string.Empty;
        var sentryEnabled = sentryDsn.Length > 0;

        builder.Services.AddSerilog((services, logger) =>
        {
            logger.ReadFrom.Configuration(config)
                .ReadFrom.Services(services) // extra sinks registered in DI (tests capture logs this way)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("service", serviceName)
                .Enrich.WithProperty("environment", environment)
                .Enrich.WithProperty("version", version);

            if (config.GetValue("Logging:Json", defaultValue: true))
            {
                logger.WriteTo.Console(new RenderedCompactJsonFormatter());
            }
            else
            {
                logger.WriteTo.Console();
            }

            if (sentryEnabled)
            {
                logger.WriteTo.Sentry(o =>
                {
                    o.MinimumEventLevel = LogEventLevel.Error;
                    o.MinimumBreadcrumbLevel = LogEventLevel.Information;
                });
            }
        });

        builder.UseSentry(o => // the Serilog sink reuses this SDK instance
        {
            o.Dsn = sentryDsn; // empty disables the SDK (local dev, tests)
            o.Environment = environment;
            o.Release = $"{serviceName}@{version}";
            o.SendDefaultPii = false;
            o.MaxRequestBodySize = Sentry.Extensibility.RequestSize.None;
            o.AttachStacktrace = true;
            o.TracesSampleRate = config.GetValue("Sentry:TracesSampleRate", 0.0);
            o.SetBeforeSend((evt, _) => SentryScrubbing.ScrubEvent(evt));
            o.SetBeforeBreadcrumb((crumb, _) => SentryScrubbing.ScrubBreadcrumb(crumb));
        });

        builder.Services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
            // Containers have no public port; the only caller is the reverse proxy on the Docker network.
            o.KnownIPNetworks.Clear();
            o.KnownProxies.Clear();
        });

        builder.Services.AddHealthChecks();
        return builder;
    }

    /// <summary>Forwarded headers, request logging and the two health endpoints.</summary>
    public static WebApplication UseServiceDefaults(this WebApplication app)
    {
        app.UseForwardedHeaders();
        app.UseSerilogRequestLogging(o =>
        {
            // Default template logs the path only (no query string, no body).
            o.GetLevel = (ctx, _, ex) =>
                ex is not null || ctx.Response.StatusCode >= 500 ? LogEventLevel.Error
                : ctx.Request.Path.StartsWithSegments("/health") ? LogEventLevel.Verbose
                : LogEventLevel.Information;
        });

        // Liveness: the process is up. No dependencies, so a database blip never restarts the container.
        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = _ => false,
            ResponseWriter = WriteHealthResponse,
        }).AllowAnonymous().ExcludeFromDescription();

        // Readiness: dependencies (Postgres, Redis) answer.
        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = check => check.Tags.Contains(ReadyTag),
            ResponseWriter = WriteHealthResponse,
        }).AllowAnonymous().ExcludeFromDescription(); // probes never sign in (the admin's fallback policy requires staff)

        return app;
    }

    // Status names only; never exception messages (they can contain hostnames or connection strings).
    private static Task WriteHealthResponse(HttpContext context, HealthReport report)
    {
        context.Response.ContentType = "application/json";
        var body = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.ToDictionary(e => e.Key, e => e.Value.Status.ToString()),
        };
        return context.Response.WriteAsync(JsonSerializer.Serialize(body));
    }
}

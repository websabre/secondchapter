using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Application.Abstractions;
using SecondChapter.Infrastructure.Auditing;
using SecondChapter.Infrastructure.Captcha;
using SecondChapter.Infrastructure.Persistence;
using StackExchange.Redis;

namespace SecondChapter.Infrastructure;

public static class DependencyInjection
{
    public const string PostgresConnectionName = "Postgres";
    public const string RedisConnectionName = "Redis";

    /// <summary>Registers the database context, audit writer and TimeProvider.</summary>
    public static IServiceCollection AddPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = PostgresConnectionString(configuration, "Database:MaxPoolSize", 40);

        services.AddDbContext<AppDbContext>(options => options
            .UseNpgsql(connectionString, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history"))
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IAuditWriter, EfAuditWriter>();
        services.AddSingleton(TimeProvider.System);
        return services;
    }

    /// <summary>
    /// The Postgres connection string with a bounded pool (M8 load test: Npgsql's default of 100 per pool, times the
    /// API, Hangfire and admin pools, exceeded Postgres's max_connections of 100). An explicit "Maximum Pool Size"
    /// in the connection string wins.
    /// </summary>
    public static string PostgresConnectionString(IConfiguration configuration, string poolSetting, int defaultPool)
    {
        var raw = configuration.GetConnectionString(PostgresConnectionName)
            ?? throw new InvalidOperationException($"ConnectionStrings:{PostgresConnectionName} is not configured.");
        var builder = new Npgsql.NpgsqlConnectionStringBuilder(raw);
        if (!raw.Contains("Maximum Pool Size", StringComparison.OrdinalIgnoreCase) && !raw.Contains("MaxPoolSize", StringComparison.OrdinalIgnoreCase))
        {
            builder.MaxPoolSize = configuration.GetValue(poolSetting, defaultPool);
        }

        return builder.ConnectionString;
    }

    /// <summary>Cloudflare Turnstile verification for public forms.</summary>
    public static IServiceCollection AddCaptcha(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<TurnstileOptions>(configuration.GetSection(TurnstileOptions.SectionName));
        services.AddHttpClient<ICaptchaVerifier, TurnstileVerifier>(c =>
        {
            c.BaseAddress = new Uri("https://challenges.cloudflare.com/");
            c.Timeout = TimeSpan.FromSeconds(5);
        });
        return services;
    }

    /// <summary>Registers a shared Redis connection. Connects lazily and keeps retrying, so a Redis outage
    /// shows up in the readiness check instead of crashing the process.</summary>
    public static IServiceCollection AddRedis(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(RedisConnectionName)
            ?? throw new InvalidOperationException($"ConnectionStrings:{RedisConnectionName} is not configured.");

        services.AddSingleton<IConnectionMultiplexer>(_ =>
        {
            var options = ConfigurationOptions.Parse(connectionString);
            options.AbortOnConnectFail = false;
            return ConnectionMultiplexer.Connect(options);
        });
        return services;
    }
}

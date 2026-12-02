using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Infrastructure.Persistence;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace SecondChapter.Api.Tests.Infrastructure;

/// <summary>Real PostgreSQL and Redis in containers, migrated once per test run.</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const string InternalKey = "test-internal-key";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();

    public string PostgresConnectionString => _postgres.GetConnectionString();
    public string RedisConnectionString => _redis.GetConnectionString();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());

        await using var factory = CreateFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await _redis.DisposeAsync();
    }

    /// <param name="internalPort">
    /// The test server reports local port 0, so passing 0 makes requests look like they arrived on
    /// the internal admin port. The default (8081) makes them look like public traffic.
    /// </param>
    public WebApplicationFactory<Program> CreateFactory(int internalPort = 8081, string redis = "") =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("ConnectionStrings:Postgres", PostgresConnectionString);
            b.UseSetting("ConnectionStrings:Redis", redis.Length > 0 ? redis : RedisConnectionString);
            b.UseSetting("InternalApi:Port", internalPort.ToString(System.Globalization.CultureInfo.InvariantCulture));
            b.UseSetting("InternalApi:Key", InternalKey);
            b.UseSetting("App:Version", "test");
            b.UseSetting("Jobs:Enabled", "false"); // tests call jobs directly
        });
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}

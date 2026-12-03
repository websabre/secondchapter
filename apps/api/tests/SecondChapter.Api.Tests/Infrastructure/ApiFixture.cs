using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Admin;
using SecondChapter.Api.Internal;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Infrastructure.Persistence;
using SecondChapter.Infrastructure.Staff;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace SecondChapter.Api.Tests.Infrastructure;

/// <summary>Real PostgreSQL and Redis in containers, migrated once per test run.</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const string InternalKey = "test-internal-key";
    public const string GoodCaptcha = "captcha-ok";
    public const string RazorpayKeySecret = "test-razorpay-key-secret";
    public const string RazorpayWebhookSecret = "test-razorpay-webhook-secret";
    public static readonly Guid EscalationOwner = Guid.Parse("0e5ca1a7-0000-4000-8000-000000000001");

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();

    // S3-compatible object storage (Adobe S3Mock, Apache-2.0) for verification documents.
    private readonly DotNet.Testcontainers.Containers.IContainer _s3 = new DotNet.Testcontainers.Builders.ContainerBuilder("adobe/s3mock:5.2.3")
        .WithPortBinding(9090, true)
        .WithWaitStrategy(DotNet.Testcontainers.Builders.Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(9090).ForPath("/")))
        .Build();

    public const string DocumentsBucket = "verification-docs-test";
    public static readonly string DocumentKey = Convert.ToBase64String("test-document-master-key-32bytes"u8.ToArray());

    public string S3Url => $"http://{_s3.Hostname}:{_s3.GetMappedPublicPort(9090)}";

    /// <summary>Every log event written by any factory from this fixture (rendered text and properties).</summary>
    public CapturingSink Logs { get; } = new();

    public string PostgresConnectionString => _postgres.GetConnectionString();
    public string RedisConnectionString => _redis.GetConnectionString();

    public async Task InitializeAsync()
    {
        await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync(), _s3.StartAsync());

        await using var factory = CreateFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
        await _redis.DisposeAsync();
        await _s3.DisposeAsync();
    }

    /// <param name="internalPort">
    /// The test server reports local port 0, so passing 0 makes requests look like they arrived on
    /// the internal admin port. The default (8081) makes them look like public traffic.
    /// </param>
    public WebApplicationFactory<Program> CreateFactory(
        int internalPort = 8081, string redis = "", IDictionary<string, string>? settings = null,
        Action<IServiceCollection>? services = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("ConnectionStrings:Postgres", PostgresConnectionString);
            b.UseSetting("ConnectionStrings:Redis", redis.Length > 0 ? redis : RedisConnectionString);
            b.UseSetting("InternalApi:Port", internalPort.ToString(CultureInfo.InvariantCulture));
            b.UseSetting("InternalApi:Key", InternalKey);
            b.UseSetting("App:Version", "test");
            b.UseSetting("Jobs:Enabled", "false"); // tests call jobs directly
            b.UseSetting("Cors:SiteOrigins:0", "https://site.example");
            b.UseSetting("Otp:Pepper", "test-pepper-0123456789abcdef0123456789abcdef");
            b.UseSetting("Otp:UseFakeSender", "true");
            b.UseSetting("Otp:MaxPerIpPerHour", "100000"); // the test server has no client IP: all tests share one bucket
            b.UseSetting("Auth:JwtSigningKey", "test-jwt-signing-key-0123456789abcdef0123456789");
            b.UseSetting("Attestation:Mode", "fake");
            b.UseSetting("Documents:Bucket", DocumentsBucket);
            b.UseSetting("Documents:ServiceUrl", S3Url);
            b.UseSetting("Documents:AccessKey", "test");
            b.UseSetting("Documents:SecretKey", "test");
            b.UseSetting("Documents:MasterKeys:k1", DocumentKey);
            b.UseSetting("Documents:CreateBucket", "true");
            b.UseSetting("Verification:IdentityProvider", "fake");
            b.UseSetting("Messages:Keys:m1", Convert.ToBase64String("test-message-master-key-32bytes!"u8.ToArray()));
            b.UseSetting("Support:EscalationOwnerStaffId", EscalationOwner.ToString());
            b.UseSetting("Billing:Gateway", "fake");
            b.UseSetting("Billing:KeySecret", RazorpayKeySecret);
            b.UseSetting("Billing:WebhookSecret", RazorpayWebhookSecret);
            foreach (var (k, v) in settings ?? new Dictionary<string, string>())
            {
                b.UseSetting(k, v);
            }

            b.ConfigureTestServices(s =>
            {
                s.AddSingleton<ICaptchaVerifier>(new FakeCaptcha());
                s.AddSingleton<Serilog.Core.ILogEventSink>(Logs);
                services?.Invoke(s);
            });
        });

    /// <summary>An HTTP client that looks like the admin console on the internal port, acting as this staff member.</summary>
    public static HttpClient AdminClient(WebApplicationFactory<Program> internalFactory, Guid? staffId, string ip = "203.0.113.5")
    {
        var client = internalFactory.CreateClient();
        client.DefaultRequestHeaders.Add(InternalApiOptions.KeyHeader, InternalKey);
        if (staffId is not null)
        {
            client.DefaultRequestHeaders.Add(StaffActor.IdHeader, staffId.ToString());
        }

        client.DefaultRequestHeaders.Add(StaffActor.IpHeader, ip);
        return client;
    }

    /// <summary>Creates a staff account with the given role directly in the database (the API has no Identity UI).</summary>
    /// <summary>Empties Valkey/Redis (OTP limits are shared across tests because the test server has no client IP).</summary>
    public async Task FlushRedisAsync()
    {
        await using var admin = await StackExchange.Redis.ConnectionMultiplexer.ConnectAsync(RedisConnectionString + ",allowAdmin=true");
        await admin.GetServers().Single().FlushDatabaseAsync();
    }

    public async Task<Guid> CreateStaffAsync(string role, bool lockedOut = false)
    {
        await using var factory = CreateFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var roleRow = await db.Roles.SingleOrDefaultAsync(r => r.Name == role);
        if (roleRow is null)
        {
            roleRow = new StaffRole(role) { Id = Guid.NewGuid(), NormalizedName = role.ToUpperInvariant() };
            db.Roles.Add(roleRow);
        }

        var email = $"api-staff-{Guid.NewGuid():N}@example.test";
        var user = new StaffUser
        {
            Id = Guid.CreateVersion7(), UserName = email, Email = email, NormalizedEmail = email.ToUpperInvariant(),
            NormalizedUserName = email.ToUpperInvariant(), SecurityStamp = Guid.NewGuid().ToString(),
            LockoutEnabled = true, LockoutEnd = lockedOut ? DateTimeOffset.UtcNow.AddHours(1) : null,
        };
        db.Users.Add(user);
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = roleRow.Id });
        await db.SaveChangesAsync();
        return user.Id;
    }

    public async Task<List<(AuditLogEntry Entry, string? Ip)>> AuditAsync(string action)
    {
        await using var factory = CreateFactory();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.AuditLog.AsNoTracking().Where(a => a.Action == action).OrderBy(a => a.Id).ToListAsync();
        var ids = rows.Select(r => r.Id).ToList();
        var ips = await db.AuditLogIps.AsNoTracking().Where(i => ids.Contains(i.AuditId)).ToDictionaryAsync(i => i.AuditId, i => i.Ip);
        return rows.Select(r => (r, ips.GetValueOrDefault(r.Id))).ToList();
    }

    public sealed class CapturingSink : Serilog.Core.ILogEventSink
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> _events = new();

        public void Emit(Serilog.Events.LogEvent logEvent)
        {
            using var writer = new StringWriter(CultureInfo.InvariantCulture);
            new Serilog.Formatting.Compact.RenderedCompactJsonFormatter().Format(logEvent, writer);
            _events.Enqueue(writer.ToString() + logEvent.Exception);
        }

        public string All => string.Join('\n', _events);
    }

    private sealed class FakeCaptcha : ICaptchaVerifier
    {
        public Task<bool> VerifyAsync(string? token, string? remoteIp, CancellationToken cancellationToken = default) =>
            Task.FromResult(token == GoodCaptcha);
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "api";
}

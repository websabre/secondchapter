using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using SecondChapter.Admin.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Application.Staff;
using SecondChapter.Domain.Auditing;
using SecondChapter.Infrastructure.Persistence;
using SecondChapter.Infrastructure.Staff;
using Testcontainers.PostgreSql;

namespace SecondChapter.Admin.Tests;

public sealed partial class AdminFixture : IAsyncLifetime
{
    public const string SeedEmail = "seed-admin@example.test";
    public const string SeedPassword = "Seed-Admin-Pass-1!";
    public const string StaffPassword = "Staff-Member-Pass-1!";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public WebApplicationFactory<Program> Factory { get; private set; } = default!;

    /// <summary>Stands in for the API's internal admin endpoints; records every request.</summary>
    public FakeAdminApi Api { get; } = new();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        // Migrate before the host starts, because the admin seeds staff at startup.
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_postgres.GetConnectionString(), o => o.MigrationsHistoryTable("__ef_migrations_history"))
            .UseSnakeCaseNamingConvention().Options;
        await using (var db = new AppDbContext(options))
        {
            await db.Database.MigrateAsync();
        }

        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Testing");
            b.UseSetting("ConnectionStrings:Postgres", _postgres.GetConnectionString());
            b.UseSetting("AdminApi:BaseUrl", "http://127.0.0.1:1/");
            b.UseSetting("AdminApi:InternalKey", "unused");
            b.UseSetting("Admin:Seed:Email", SeedEmail);
            b.UseSetting("Admin:Seed:Password", SeedPassword);
            b.ConfigureTestServices(services =>
                services.AddHttpClient<AdminApiClient>().ConfigurePrimaryHttpMessageHandler(() => Api));
        });
        _ = Factory.Server; // start the host (runs the seeder)
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    public HttpClient CreateClient() => Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        HandleCookies = true,
        BaseAddress = new Uri("https://localhost"), // cookies are Secure outside Development
    });

    /// <summary>Signs in a fresh staff member with an enrolled authenticator; returns the client and user.</summary>
    public async Task<(HttpClient Client, StaffUser User)> SignedInAsync(string role)
    {
        var user = await CreateStaffAsync(role, withAuthenticator: true);
        var client = CreateClient();
        await LoginAsync(client, user.Email!, StaffPassword);
        var done = await PostFormAsync(client, "/account/login-2fa", new() { ["Input.Code"] = await CurrentCodeAsync(user) });
        Assert.Equal(HttpStatusCode.Redirect, done.StatusCode);
        return (client, user);
    }

    public async Task<StaffUser> CreateStaffAsync(string role = StaffRoles.Reviewer, bool withAuthenticator = false)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<StaffUser>>();
        var email = $"staff-{Guid.NewGuid():N}@example.test";
        var user = new StaffUser { Id = Guid.CreateVersion7(), UserName = email, Email = email, EmailConfirmed = true, DisplayName = "Test" };
        Assert.True((await users.CreateAsync(user, StaffPassword)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        if (withAuthenticator)
        {
            await users.ResetAuthenticatorKeyAsync(user);
            await users.SetTwoFactorEnabledAsync(user, true);
        }

        return user;
    }

    public async Task<string> CurrentCodeAsync(StaffUser user)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<StaffUser>>();
        var key = await users.GetAuthenticatorKeyAsync(await users.FindByIdAsync(user.Id.ToString()) ?? user);
        return Totp(key!, DateTimeOffset.UtcNow);
    }

    public async Task<List<AuditLogEntry>> AuditForAsync(string actor)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.AuditLog.AsNoTracking().Where(a => a.Actor == actor || a.Target == actor).OrderBy(a => a.Id).ToListAsync();
    }

    public async Task<List<AuditLogEntry>> AuditByActionAsync(string action)
    {
        await using var scope = Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.AuditLog.AsNoTracking().Where(a => a.Action == action).ToListAsync();
    }

    /// <summary>GETs a form page and POSTs the fields with its antiforgery token.</summary>
    public static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string url, Dictionary<string, string> fields)
    {
        var page = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync();
        var token = AntiforgeryToken().Match(html);
        Assert.True(token.Success, "antiforgery token not found on " + url);
        fields["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        return await client.PostAsync(url, new FormUrlEncodedContent(fields));
    }

    /// <summary>Posts a Blazor server-rendered form: antiforgery token plus the form's _handler name.</summary>
    public static async Task<HttpResponseMessage> PostBlazorFormAsync(HttpClient client, string url, string formName, Dictionary<string, string> fields)
    {
        var page = await client.GetAsync(url);
        var html = await page.Content.ReadAsStringAsync();
        var token = AntiforgeryToken().Match(html);
        Assert.True(token.Success, "antiforgery token not found on " + url);
        fields["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        fields["_handler"] = formName;
        return await client.PostAsync(url, new FormUrlEncodedContent(fields));
    }

    public static Task<HttpResponseMessage> LoginAsync(HttpClient client, string email, string password, string url = "/account/login") =>
        PostFormAsync(client, url, new() { ["Input.Email"] = email, ["Input.Password"] = password });

    /// <summary>RFC 6238 TOTP (SHA-1, 30 s, 6 digits), as authenticator apps compute it.</summary>
    public static string Totp(string base32Key, DateTimeOffset at)
    {
        var key = Base32Decode(base32Key);
        var counter = BitConverter.GetBytes(at.ToUnixTimeSeconds() / 30);
        if (BitConverter.IsLittleEndian)
        {
            Array.Reverse(counter);
        }

        var hash = HMACSHA1.HashData(key, counter);
        var offset = hash[^1] & 0x0f;
        var binary = ((hash[offset] & 0x7f) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static byte[] Base32Decode(string input)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var clean = input.TrimEnd('=').ToUpperInvariant();
        var output = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c in clean)
        {
            buffer = (buffer << 5) | alphabet.IndexOf(c);
            bits += 5;
            if (bits >= 8)
            {
                output.Add((byte)(buffer >> (bits - 8)));
                bits -= 8;
            }
        }

        return [.. output];
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}

[CollectionDefinition(Name)]
public sealed class AdminCollection : ICollectionFixture<AdminFixture>
{
    public const string Name = "admin";
}

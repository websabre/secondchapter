using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Admin;
using SecondChapter.Api.Common;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using SecondChapter.Api.Features;
using SecondChapter.Api.Features.Auth;
using SecondChapter.Api.Features.Waitlist;
using SecondChapter.Domain.Common;
using SecondChapter.Infrastructure.Auth;
using SecondChapter.Api.Endpoints;
using SecondChapter.Api.Internal;
using SecondChapter.Infrastructure;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Persistence;
using SecondChapter.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("second-chapter-api");
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddRedis(builder.Configuration);
builder.Services.AddBackgroundJobs(builder.Configuration);
builder.Services.AddCaptcha(builder.Configuration);
builder.Services.AddMemberAuth(builder.Configuration, builder.Environment);
SecondChapter.Infrastructure.Verification.VerificationServices.AddVerification(builder.Services, builder.Configuration, builder.Environment);
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o => o.MultipartBodyLengthLimit = 11 * 1024 * 1024);

// Members authenticate with short-lived JWTs issued by TokenService (no passwords, no cookies).
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    var jwt = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()!;
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = JwtOptions.Issuer,
        ValidAudience = JwtOptions.Audience,
        IssuerSigningKey = jwt.SecurityKey(),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = "sub",
    };
});
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(MemberAuthExtensions.Policy, p => p.AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme).RequireAuthenticatedUser().RequireClaim("sub"));

// Rate limits for public, unauthenticated endpoints. Partitioned by client IP, kept in memory only
// (member IPs are never stored). Limits are generous because mobile carriers in India share IPs (CGNAT);
// the captcha is the main defence. Single API instance in the pilot; move to Redis if we scale out.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.OnRejected = async (ctx, ct) =>
        await ApiErrors.Problem(StatusCodes.Status429TooManyRequests, ApiErrors.RateLimited, "Too many attempts. Please wait a few minutes.")
            .ExecuteAsync(ctx.HttpContext);
    o.AddPolicy(WaitlistEndpoints.RateLimitPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("RateLimits:WaitlistPerIpPer10Min", 20),
            Window = TimeSpan.FromMinutes(10),
            QueueLimit = 0,
        }));
    // Sign-in endpoints, per IP, on top of OtpService's per-phone/device/IP limits (stops code guessing
    // across many phones from one place). Generous for shared carrier IPs.
    o.AddPolicy(AuthEndpoints.RateLimitPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("RateLimits:AuthPerIpPer10Min", 120),
            Window = TimeSpan.FromMinutes(10),
            QueueLimit = 0,
        }));
});

// The promo site (Cloudflare Pages) posts the waitlist form from the browser.
builder.Services.AddCors(o => o.AddPolicy(WaitlistEndpoints.CorsPolicy, p => p
    .WithOrigins(builder.Configuration.GetSection("Cors:SiteOrigins").Get<string[]>() ?? [])
    .WithMethods("POST")
    .WithHeaders("Content-Type")));
builder.Services.Configure<InternalApiOptions>(builder.Configuration.GetSection(InternalApiOptions.SectionName));

builder.Services.AddHealthChecks()
    .AddNpgSql(
        builder.Configuration.GetConnectionString(DependencyInjection.PostgresConnectionName)!,
        name: "postgres", tags: [ServiceDefaultsExtensions.ReadyTag], timeout: TimeSpan.FromSeconds(3))
    .AddRedis(
        sp => sp.GetRequiredService<StackExchange.Redis.IConnectionMultiplexer>(),
        name: "redis", tags: [ServiceDefaultsExtensions.ReadyTag], timeout: TimeSpan.FromSeconds(3));

builder.Services.AddScoped<SecondChapter.Api.Features.Matching.DiscoveryService>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi("v1", o => o.AddDocumentTransformer((doc, _, _) =>
{
    doc.Info.Title = "Second Chapter API";
    doc.Info.Version = "v1";
    doc.Servers?.Clear(); // host-specific; clients set their own base URL per environment
    return Task.CompletedTask;
}));

var app = builder.Build();

// `dotnet SecondChapter.Api.dll migrate` applies EF Core migrations and exits.
// Run as a one-shot container before the API and admin start (see infra/docker-compose*.yml).
if (args.Contains("migrate", StringComparer.OrdinalIgnoreCase))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    app.Logger.LogInformation("Applying database migrations");
    await db.Database.MigrateAsync();
    app.Logger.LogInformation("Database migrations applied");
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseServiceDefaults();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapOpenApi("/openapi/{documentName}.json");
app.MapSystemEndpoints();
app.MapWaitlistEndpoints();
app.MapAuthEndpoints();
app.MapMeEndpoints();
SecondChapter.Api.Features.Verification.MemberVerificationEndpoints.MapMemberVerificationEndpoints(app);
SecondChapter.Api.Features.Verification.AdminVerificationEndpoints.MapAdminVerificationEndpoints(app);
SecondChapter.Api.Features.Profile.ProfileEndpoints.MapProfileEndpoints(app);
SecondChapter.Api.Features.Profile.AdminModerationEndpoints.MapAdminModerationEndpoints(app);
SecondChapter.Api.Features.Matching.MatchingEndpoints.MapMatchingEndpoints(app);

// Staging testers (no real WhatsApp/SMS yet): an admin can read the fake sender's last code in the console.
// Internal port, admin role, audited; exists only when the fake sender is on, which Production refuses.
if (app.Configuration.GetValue<bool>("Otp:UseFakeSender") && !app.Environment.IsProduction())
{
    app.MapGet("/admin/v1/test-otp", async (string phone, FakeOtpInbox inbox, HttpContext http,
            SecondChapter.Application.Abstractions.IAuditWriter audit, TimeProvider clock, CancellationToken ct) =>
        {
            var staff = SecondChapter.Api.Admin.StaffActor.From(http);
            await audit.AppendAsync(SecondChapter.Domain.Auditing.AuditLogEntry.Create(
                SecondChapter.Domain.Auditing.AuditActorType.Staff, staff.AuditName, "test_otp.viewed", clock.GetUtcNow()), staff.Ip, ct);
            return PhoneNumber.TryParse(phone, out var p) && inbox.Latest(p) is { } last
                ? Results.Ok(new { code = last.Code, channel = last.Channel.ToString().ToLowerInvariant() })
                : Results.NotFound();
        })
        .AddEndpointFilter<SecondChapter.Api.Internal.InternalOnlyFilter>()
        .RequireStaff(SecondChapter.Application.Staff.StaffRoles.Admin)
        .ExcludeFromDescription();
}

// Development only: read the fake sender's last code for a phone (emulator demos). Never in other environments.
if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Otp:UseFakeSender"))
{
    app.MapGet("/dev/otp", (string phone, FakeOtpInbox inbox) =>
            PhoneNumber.TryParse(phone, out var p) && inbox.Latest(p) is { } last
                ? Results.Ok(new { code = last.Code, channel = last.Channel.ToString().ToLowerInvariant() })
                : Results.NotFound())
        .ExcludeFromDescription();
}

await app.RunAsync();

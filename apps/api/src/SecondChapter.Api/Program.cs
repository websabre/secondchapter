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
SecondChapter.Infrastructure.Ops.OpsRegistration.AddOps(builder.Services, builder.Configuration, builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing"));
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
    // WebSocket clients cannot set headers: the hub accepts the access token in the query string.
    o.Events = new JwtBearerEvents
    {
        OnMessageReceived = ctx =>
        {
            if (ctx.HttpContext.Request.Path.StartsWithSegments("/v1/hubs") && ctx.Request.Query["access_token"] is { Count: > 0 } token)
            {
                ctx.Token = token;
            }

            return Task.CompletedTask;
        },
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
    // M8: a global limit on every request. Members are limited by their id; anonymous callers by IP (generous,
    // because carrier NAT puts many people behind one IP). Health probes, the internal admin port and the
    // signed Razorpay webhook are exempt. In memory, single instance in the pilot.
    var perMember = builder.Configuration.GetValue("RateLimits:MemberPerMinute", 300);
    var perIp = builder.Configuration.GetValue("RateLimits:AnonymousPerIpPerMinute", 600);
    var internalPort = builder.Configuration.GetValue("InternalApi:Port", 8081);
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
    {
        var path = http.Request.Path;
        if (path.StartsWithSegments("/health") || path.StartsWithSegments("/v1/billing/webhook") || http.Connection.LocalPort == internalPort)
        {
            return RateLimitPartition.GetNoLimiter("exempt");
        }

        var member = http.User.FindFirst("sub")?.Value;
        return member is not null
            ? RateLimitPartition.GetSlidingWindowLimiter("m:" + member, _ => new SlidingWindowRateLimiterOptions
                { PermitLimit = perMember, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6, QueueLimit = 0 })
            : RateLimitPartition.GetSlidingWindowLimiter("ip:" + (http.Connection.RemoteIpAddress?.ToString() ?? "unknown"), _ => new SlidingWindowRateLimiterOptions
                { PermitLimit = perIp, Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6, QueueLimit = 0 });
    });
    o.AddMemberPolicies(builder.Configuration);
    // Data export is heavy: a few a day per member.
    o.AddPolicy(SecondChapter.Api.Features.Me.PrivacyEndpoints.ExportRateLimitPolicy, http => RateLimitPartition.GetFixedWindowLimiter(
        http.User.FindFirst("sub")?.Value ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("RateLimits:ExportPerDay", 3),
            Window = TimeSpan.FromDays(1),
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
builder.Services.AddOptions<AppStatusOptions>()
    .Bind(builder.Configuration.GetSection(AppStatusOptions.SectionName))
    .Validate(o => string.IsNullOrWhiteSpace(o.MinAppVersion) || AppStatusOptions.IsVersion(o.MinAppVersion), "AppStatus:MinAppVersion must look like 1.2.0")
    .ValidateOnStart();

builder.Services.AddHealthChecks()
    .AddNpgSql(
        DependencyInjection.PostgresConnectionString(builder.Configuration, "Database:MaxPoolSize", 40),
        name: "postgres", tags: [ServiceDefaultsExtensions.ReadyTag], timeout: TimeSpan.FromSeconds(3))
    .AddRedis(
        sp => sp.GetRequiredService<StackExchange.Redis.IConnectionMultiplexer>(),
        name: "redis", tags: [ServiceDefaultsExtensions.ReadyTag], timeout: TimeSpan.FromSeconds(3));

builder.Services.AddScoped<SecondChapter.Api.Features.Matching.DiscoveryService>();
builder.Services.AddScoped<SecondChapter.Api.Features.Messaging.NotificationService>();
builder.Services.AddScoped<SecondChapter.Api.Features.Billing.BillingService>();
builder.Services.AddScoped<SecondChapter.Api.Features.Billing.AppleBillingService>();
SecondChapter.Infrastructure.Billing.BillingRegistration.AddBilling(builder.Services, builder.Configuration, builder.Environment);
builder.Services.AddSingleton<SecondChapter.Api.Features.Messaging.IPushSender, SecondChapter.Api.Features.Messaging.NoPushSender>();

// Chat bodies are encrypted at rest with their own keys (Messages:Keys), separate from document keys.
var messageOptions = builder.Configuration.GetSection(SecondChapter.Infrastructure.Messaging.MessagesOptions.SectionName)
    .Get<SecondChapter.Infrastructure.Messaging.MessagesOptions>() ?? new();
if (!messageOptions.Keys.TryGetValue(messageOptions.CurrentKeyId, out var messageKey) || Convert.FromBase64String(messageKey).Length != 32)
{
    throw new InvalidOperationException("Messages:Keys must hold a base64 32-byte key for Messages:CurrentKeyId.");
}

builder.Services.AddSingleton(new SecondChapter.Infrastructure.Messaging.MessageCipher(new SecondChapter.Infrastructure.Documents.DocumentCipher(
    messageOptions.Keys.ToDictionary(k => k.Key, k => Convert.FromBase64String(k.Value)), messageOptions.CurrentKeyId)));

// Real-time chat and notifications over SignalR, scaled out through the Redis/Valkey backplane.
builder.Services.AddSignalR().AddStackExchangeRedis(builder.Configuration.GetConnectionString(DependencyInjection.RedisConnectionName)!,
    o => o.Configuration.ChannelPrefix = StackExchange.Redis.RedisChannel.Literal("sc-signalr"));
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

// `dotnet SecondChapter.Api.dll seed-load <members> <tokens-file>`: load-test data, Development only.
var seedAt = Array.FindIndex(args, a => a.Equals("seed-load", StringComparison.OrdinalIgnoreCase));
if (seedAt >= 0)
{
    Environment.ExitCode = await SecondChapter.Api.Features.Dev.LoadSeed.RunAsync(app.Services, app.Environment,
        int.Parse(args[seedAt + 1], System.Globalization.CultureInfo.InvariantCulture), args[seedAt + 2], app.Logger);
    return;
}

// `dotnet SecondChapter.Api.dll seed-demo`: four demo members for trying the app by hand, Development only.
if (args.Any(a => a.Equals("seed-demo", StringComparison.OrdinalIgnoreCase)))
{
    Environment.ExitCode = await SecondChapter.Api.Features.Dev.DemoSeed.RunAsync(app.Services, app.Environment, app.Logger);
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseServiceDefaults();
app.UseCors();
app.UseAuthentication();
app.UseRateLimiter(); // after authentication so member limits partition by member id

app.UseAuthorization();

app.MapOpenApi("/openapi/{documentName}.json");
// Browsable API reference: Swagger UI over the published OpenAPI document, at /docs. On outside Production;
// OpenApi:Ui=true turns it on there too. The document itself is public everywhere (the smoke test checks it).
if (app.Configuration.GetValue("OpenApi:Ui", !app.Environment.IsProduction()))
{
    app.UseSwaggerUI(o =>
    {
        o.RoutePrefix = "docs";
        o.DocumentTitle = "Second Chapter API";
        o.SwaggerEndpoint("/openapi/v1.json", "Second Chapter API v1");
    });
    app.MapGet("/", () => Results.Redirect("/docs")).ExcludeFromDescription();
}
app.MapSystemEndpoints();
app.MapWaitlistEndpoints();
app.MapAuthEndpoints();
app.MapMeEndpoints();
SecondChapter.Api.Features.Me.PrivacyEndpoints.MapPrivacyEndpoints(app);
SecondChapter.Api.Features.Verification.MemberVerificationEndpoints.MapMemberVerificationEndpoints(app);
SecondChapter.Api.Features.Verification.AdminVerificationEndpoints.MapAdminVerificationEndpoints(app);
SecondChapter.Api.Features.Profile.ProfileEndpoints.MapProfileEndpoints(app);
SecondChapter.Api.Features.Profile.AdminModerationEndpoints.MapAdminModerationEndpoints(app);
SecondChapter.Api.Features.Matching.MatchingEndpoints.MapMatchingEndpoints(app);
SecondChapter.Api.Features.Messaging.ChatEndpoints.MapChatEndpoints(app);
SecondChapter.Api.Features.Messaging.NotificationEndpoints.MapNotificationEndpoints(app);
SecondChapter.Api.Features.Messaging.SafetyEndpoints.MapSafetyEndpoints(app);
SecondChapter.Api.Features.Billing.BillingEndpoints.MapBillingEndpoints(app);
SecondChapter.Api.Features.Ops.OpsEndpoints.MapOpsEndpoints(app);
app.MapHub<SecondChapter.Api.Features.Messaging.ChatHub>("/v1/hubs/chat");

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

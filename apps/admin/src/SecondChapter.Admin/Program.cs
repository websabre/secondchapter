using SecondChapter.Admin.Components;
using SecondChapter.Admin.Security;
using SecondChapter.Admin.Services;
using SecondChapter.Infrastructure;
using SecondChapter.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults("second-chapter-admin");
builder.Services.AddPersistence(builder.Configuration);
builder.Services.AddStaffIdentity(builder.Environment);
builder.Services.AddHttpContextAccessor();

builder.Services.AddHealthChecks().AddNpgSql(
    DependencyInjection.PostgresConnectionString(builder.Configuration, "Database:MaxPoolSize", 10),
    name: "postgres", tags: [ServiceDefaultsExtensions.ReadyTag], timeout: TimeSpan.FromSeconds(3));

builder.Services.AddTransient<StaffHeadersHandler>();
builder.Services.AddHttpClient<AdminApiClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["AdminApi:BaseUrl"]
        ?? throw new InvalidOperationException("AdminApi:BaseUrl is not configured."));
    client.DefaultRequestHeaders.Add(InternalApiHeaders.Key, builder.Configuration["AdminApi:InternalKey"] ?? string.Empty);
    client.Timeout = TimeSpan.FromSeconds(30);
}).AddHttpMessageHandler<StaffHeadersHandler>();

builder.Services.AddRazorPages();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddCascadingAuthenticationState();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts(); // TLS terminates at the proxy, which also redirects HTTP to HTTPS.
}

app.UseServiceDefaults();
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);

app.Use(async (context, next) =>
{
    // Staff console: never cached, never framed, never indexed.
    var headers = context.Response.Headers;
    headers.XFrameOptions = "DENY";
    headers.XContentTypeOptions = "nosniff";
    headers["Referrer-Policy"] = "no-referrer";
    headers["X-Robots-Tag"] = "noindex, nofollow";
    headers.CacheControl = "no-store";
    await next();
});

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapStaticAssets().AllowAnonymous();
app.MapRazorPages();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

// Verification documents for the reviewer who has the case in review. Never cached, never framed, and
// sandboxed so a hostile PDF cannot run script on the console's origin. The API audits every view.
app.MapGet("/verification/{id:guid}/documents/{documentId:guid}", async (Guid id, Guid documentId, AdminApiClient api, HttpContext http, CancellationToken ct) =>
{
    using var upstream = await api.GetDocumentAsync(id, documentId, ct);
    if (!upstream.IsSuccessStatusCode)
    {
        return Results.StatusCode((int)upstream.StatusCode);
    }

    var bytes = await upstream.Content.ReadAsByteArrayAsync(ct);
    http.Response.Headers.CacheControl = "no-store";
    http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; img-src 'self'; style-src 'unsafe-inline'; sandbox";
    http.Response.Headers.ContentDisposition = "inline";
    return Results.File(bytes, upstream.Content.Headers.ContentType?.MediaType ?? "application/octet-stream");
}).RequireAuthorization(StaffPolicies.ReviewerOrAdmin);

// Photos awaiting moderation (support/admin). Never cached; the API audits each view.
app.MapGet("/moderation/photos/{id:guid}", async (Guid id, AdminApiClient api, HttpContext http, CancellationToken ct) =>
{
    using var upstream = await api.GetModerationPhotoAsync(id, ct);
    if (!upstream.IsSuccessStatusCode)
    {
        return Results.StatusCode((int)upstream.StatusCode);
    }

    http.Response.Headers.CacheControl = "no-store";
    return Results.File(await upstream.Content.ReadAsByteArrayAsync(ct), "image/jpeg");
}).RequireAuthorization(StaffPolicies.SupportOrAdmin);

// CSV download (Blazor pages cannot stream a file). Proxies the API export; the API audits it.
app.MapGet("/waitlist/export.csv", async (AdminApiClient api, HttpContext http, CancellationToken ct) =>
{
    using var upstream = await api.ExportWaitlistAsync(ct);
    if (!upstream.IsSuccessStatusCode)
    {
        return Results.StatusCode((int)upstream.StatusCode);
    }

    var name = upstream.Content.Headers.ContentDisposition?.FileNameStar ?? upstream.Content.Headers.ContentDisposition?.FileName ?? "waitlist.csv";
    var bytes = await upstream.Content.ReadAsByteArrayAsync(ct);
    return Results.File(bytes, "text/csv; charset=utf-8", name.Trim('"'));
}).RequireAuthorization(StaffPolicies.SupportOrAdmin);

await StaffSeeder.SeedAsync(app.Services, app.Configuration, app.Logger);

await app.RunAsync();

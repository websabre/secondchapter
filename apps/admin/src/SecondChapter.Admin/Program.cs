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
    builder.Configuration.GetConnectionString(DependencyInjection.PostgresConnectionName)!,
    name: "postgres", tags: [ServiceDefaultsExtensions.ReadyTag], timeout: TimeSpan.FromSeconds(3));

builder.Services.AddHttpClient<AdminApiClient>(client =>
{
    client.BaseAddress = new Uri(builder.Configuration["AdminApi:BaseUrl"]
        ?? throw new InvalidOperationException("AdminApi:BaseUrl is not configured."));
    client.DefaultRequestHeaders.Add(InternalApiHeaders.Key, builder.Configuration["AdminApi:InternalKey"] ?? string.Empty);
    client.Timeout = TimeSpan.FromSeconds(5);
});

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

await StaffSeeder.SeedAsync(app.Services, app.Configuration, app.Logger);

await app.RunAsync();

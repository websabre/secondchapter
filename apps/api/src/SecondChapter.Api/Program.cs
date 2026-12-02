using Microsoft.EntityFrameworkCore;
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
builder.Services.Configure<InternalApiOptions>(builder.Configuration.GetSection(InternalApiOptions.SectionName));

builder.Services.AddHealthChecks()
    .AddNpgSql(
        builder.Configuration.GetConnectionString(DependencyInjection.PostgresConnectionName)!,
        name: "postgres", tags: [ServiceDefaultsExtensions.ReadyTag], timeout: TimeSpan.FromSeconds(3))
    .AddRedis(
        sp => sp.GetRequiredService<StackExchange.Redis.IConnectionMultiplexer>(),
        name: "redis", tags: [ServiceDefaultsExtensions.ReadyTag], timeout: TimeSpan.FromSeconds(3));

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

app.MapOpenApi("/openapi/{documentName}.json");
app.MapSystemEndpoints();

await app.RunAsync();

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SecondChapter.Api.Endpoints;
using SecondChapter.Api.Tests.Infrastructure;

namespace SecondChapter.Api.Tests;

[Collection(ApiCollection.Name)]
public class HealthAndStatusTests(ApiFixture fixture)
{
    [Fact]
    public async Task Live_returns_healthy_without_checking_dependencies()
    {
        await using var factory = fixture.CreateFactory();
        var response = await factory.CreateClient().GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Healthy", body.GetProperty("status").GetString());
        Assert.Empty(body.GetProperty("checks").EnumerateObject());
    }

    [Fact]
    public async Task Api_reference_is_browsable_outside_production()
    {
        await using var factory = fixture.CreateFactory();
        var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        var page = await client.GetAsync("/docs/index.html");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Contains("swagger-ui", await page.Content.ReadAsStringAsync());

        var root = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, root.StatusCode);
        Assert.Equal("/docs", root.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Api_reference_can_be_turned_off_and_the_document_stays_published()
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string> { ["OpenApi:Ui"] = "false" });
        var client = factory.CreateClient(new() { AllowAutoRedirect = false });

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/docs/index.html")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/openapi/v1.json")).StatusCode);
    }

    [Fact]
    public async Task Ready_checks_postgres_and_redis()
    {
        await using var factory = fixture.CreateFactory();
        var response = await factory.CreateClient().GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Healthy", body.GetProperty("status").GetString());
        Assert.Equal("Healthy", body.GetProperty("checks").GetProperty("postgres").GetString());
        Assert.Equal("Healthy", body.GetProperty("checks").GetProperty("redis").GetString());
    }

    [Fact]
    public async Task Ready_is_unhealthy_when_redis_is_unreachable_and_leaks_no_details()
    {
        await using var factory = fixture.CreateFactory(redis: "127.0.0.1:1,connectTimeout=200");
        var response = await factory.CreateClient().GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"redis\":\"Unhealthy\"", text);
        Assert.DoesNotContain("127.0.0.1", text);
    }

    [Fact]
    public async Task Status_returns_service_version_and_environment()
    {
        await using var factory = fixture.CreateFactory();
        var status = await factory.CreateClient().GetFromJsonAsync<StatusResponse>("/v1/status");

        Assert.NotNull(status);
        Assert.Equal("ok", status.Status);
        Assert.Equal("second-chapter-api", status.Service);
        Assert.Equal("test", status.Version);
        Assert.Equal("testing", status.Environment);
        Assert.True(DateTimeOffset.UtcNow - status.ServerTime < TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Status_by_default_sets_no_minimum_version_and_no_maintenance()
    {
        await using var factory = fixture.CreateFactory();
        var body = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/v1/status");

        Assert.Equal(JsonValueKind.Null, body.GetProperty("minAppVersion").ValueKind);
        Assert.False(body.GetProperty("maintenance").GetBoolean());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("maintenanceUntil").ValueKind);
    }

    [Fact]
    public async Task Status_reports_the_minimum_app_version_and_maintenance_set_by_the_operator()
    {
        var until = DateTimeOffset.UtcNow.AddHours(2);
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string>
        {
            ["AppStatus:MinAppVersion"] = "1.2.0",
            ["AppStatus:Maintenance"] = "true",
            ["AppStatus:MaintenanceUntil"] = until.ToString("O"),
        });
        var status = await factory.CreateClient().GetFromJsonAsync<StatusResponse>("/v1/status");

        Assert.NotNull(status);
        Assert.Equal("ok", status.Status); // uptime checks do not alert during planned maintenance
        Assert.Equal("1.2.0", status.MinAppVersion);
        Assert.True(status.Maintenance);
        Assert.Equal(until.ToUnixTimeSeconds(), status.MaintenanceUntil!.Value.ToUnixTimeSeconds());
    }

    [Theory]
    [InlineData("false", "+2")] // an end time without maintenance is not shown
    [InlineData("true", "-1")]  // an end time already past is not shown
    public async Task Maintenance_end_time_is_shown_only_while_maintenance_is_on_and_still_ahead(string on, string hours)
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string>
        {
            ["AppStatus:Maintenance"] = on,
            ["AppStatus:MaintenanceUntil"] = DateTimeOffset.UtcNow.AddHours(int.Parse(hours)).ToString("O"),
        });
        var status = await factory.CreateClient().GetFromJsonAsync<StatusResponse>("/v1/status");

        Assert.Null(status!.MaintenanceUntil);
    }

    [Fact]
    public async Task An_empty_minimum_version_means_any_version()
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string> { ["AppStatus:MinAppVersion"] = "" });
        var status = await factory.CreateClient().GetFromJsonAsync<StatusResponse>("/v1/status");

        Assert.Null(status!.MinAppVersion);
    }

    [Fact]
    public async Task A_malformed_minimum_version_stops_the_api_from_starting()
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string> { ["AppStatus:MinAppVersion"] = "1.2" });

        var error = Record.Exception(() => factory.CreateClient());
        Assert.NotNull(error);
        Assert.Contains("MinAppVersion", error.ToString());
    }

    [Fact]
    public async Task Unknown_route_returns_problem_details()
    {
        await using var factory = fixture.CreateFactory();
        var response = await factory.CreateClient().GetAsync("/v1/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}

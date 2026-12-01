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
    public async Task Unknown_route_returns_problem_details()
    {
        await using var factory = fixture.CreateFactory();
        var response = await factory.CreateClient().GetAsync("/v1/does-not-exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}

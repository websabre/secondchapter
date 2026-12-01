using System.Net;
using SecondChapter.Api.Internal;
using SecondChapter.Api.Tests.Infrastructure;

namespace SecondChapter.Api.Tests;

[Collection(ApiCollection.Name)]
public class AdminEndpointTests(ApiFixture fixture)
{
    [Fact]
    public async Task Admin_endpoints_are_not_found_on_the_public_port_even_with_the_key()
    {
        await using var factory = fixture.CreateFactory(internalPort: 8081); // test server port 0 = public
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(InternalApiOptions.KeyHeader, ApiFixture.InternalKey);
        // A spoofed Host header naming the internal port must not help.
        client.DefaultRequestHeaders.Host = "api.example.test:8081";

        var response = await client.GetAsync("/admin/v1/ping");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Admin_endpoints_on_the_internal_port_require_the_key()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0);
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/admin/v1/ping")).StatusCode);

        client.DefaultRequestHeaders.Add(InternalApiOptions.KeyHeader, "wrong");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/admin/v1/ping")).StatusCode);
    }

    [Fact]
    public async Task Admin_ping_succeeds_on_the_internal_port_with_the_key()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(InternalApiOptions.KeyHeader, ApiFixture.InternalKey);

        var response = await client.GetAsync("/admin/v1/ping");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

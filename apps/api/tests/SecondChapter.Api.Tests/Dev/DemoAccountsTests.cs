using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Features.Dev;
using SecondChapter.Api.Tests.Auth;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Infrastructure.Messaging;
using SecondChapter.Infrastructure.Persistence;
using static SecondChapter.Api.Tests.Auth.AuthTestClient;

namespace SecondChapter.Api.Tests.Dev;

/// <summary>Demo accounts for trying the app by hand: a fixed code for listed numbers, Development and Testing only.</summary>
[Collection(ApiCollection.Name)]
public class DemoAccountsTests(ApiFixture fixture)
{
    private static readonly Dictionary<string, string> Demo = new()
    {
        ["Otp:DemoCode"] = "123456",
        ["Otp:DemoPhones:0"] = "9000000001",
        ["Otp:DemoPhones:1"] = "9000000002",
        ["Otp:DemoPhones:2"] = "9000000003",
        ["Otp:DemoPhones:3"] = "9000000004",
        ["Otp:DemoPhones:4"] = "9000000005",
    };

    [Fact]
    public async Task Seeded_demo_members_sign_in_with_the_demo_code_and_land_ready_to_use()
    {
        await using var factory = fixture.CreateFactory(settings: Demo);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var cipher = scope.ServiceProvider.GetRequiredService<MessageCipher>();
            await DemoSeed.SeedAsync(db, cipher, DateTimeOffset.UtcNow);
            Assert.Equal(0, await DemoSeed.SeedAsync(db, cipher, DateTimeOffset.UtcNow)); // running it again changes nothing
        }

        var lakshmi = new AuthTestClient(factory) { Phone = "9000000001" };
        (await lakshmi.RequestCodeAsync()).EnsureSuccessStatusCode();
        var signedIn = await Json(await lakshmi.VerifyAsync("123456"));
        lakshmi.UseTokens(signedIn.GetProperty("tokens"));

        var me = await lakshmi.Http.GetFromJsonAsync<JsonElement>("/v1/me");
        Assert.False(me.GetProperty("onboarding").GetProperty("needsConsent").GetBoolean());
        Assert.False(me.GetProperty("onboarding").GetProperty("needsIdentity").GetBoolean());
        Assert.Equal("approved", me.GetProperty("verification").GetProperty("status").GetString());

        var match = Assert.Single((await lakshmi.Http.GetFromJsonAsync<JsonElement>("/v1/matches")).GetProperty("items").EnumerateArray());
        var messages = await lakshmi.Http.GetFromJsonAsync<JsonElement>($"/v1/matches/{match.GetProperty("id").GetGuid()}/messages");
        Assert.Equal(3, (messages.ValueKind == JsonValueKind.Array ? messages : messages.GetProperty("items")).GetArrayLength());

        var suggestions = await lakshmi.Http.GetFromJsonAsync<JsonElement>("/v1/discovery/today");
        Assert.Contains("Suresh", suggestions.GetRawText());

        // The fresh number gets the same code and starts sign-up from the beginning.
        var fresh = new AuthTestClient(factory) { Phone = DemoSeed.FreshSignUpPhone };
        (await fresh.RequestCodeAsync()).EnsureSuccessStatusCode();
        var body = await Json(await fresh.VerifyAsync("123456"));
        fresh.UseTokens(body.GetProperty("tokens"));
        Assert.True((await fresh.Http.GetFromJsonAsync<JsonElement>("/v1/me")).GetProperty("onboarding").GetProperty("needsConsent").GetBoolean());
    }

    [Fact]
    public async Task Other_numbers_still_get_a_random_code()
    {
        await using var factory = fixture.CreateFactory(settings: Demo);
        var someone = new AuthTestClient(factory);
        (await someone.RequestCodeAsync()).EnsureSuccessStatusCode();
        if (someone.LatestCode() != "123456") // one in a million it is random and equal
        {
            Assert.Equal("code_invalid", await CodeOf(await someone.VerifyAsync("123456")));
        }
    }

    [Theory]
    [InlineData("Staging")]
    [InlineData("Production")]
    public void The_api_refuses_to_start_with_a_demo_code_outside_development(string environment)
    {
        var settings = new Dictionary<string, string>(Demo) { ["environment"] = environment };
        using var factory = fixture.CreateFactory(settings: settings);
        var error = Assert.ThrowsAny<Exception>(() => factory.CreateClient());
        var all = error.ToString();
        Assert.True(all.Contains("Otp:DemoCode", StringComparison.Ordinal) || all.Contains("Otp:UseFakeSender is not allowed", StringComparison.Ordinal), all);
    }
}

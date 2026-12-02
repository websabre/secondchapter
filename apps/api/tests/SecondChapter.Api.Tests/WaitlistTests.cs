using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Application.Consent;
using SecondChapter.Application.Staff;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Tests;

[Collection(ApiCollection.Name)]
public class WaitlistTests(ApiFixture fixture)
{
    private static int _counter;

    // Unique valid Indian mobile per call.
    private static string NewPhone() => $"98{Interlocked.Increment(ref _counter) + Random.Shared.Next(10_000_000, 80_000_000):D8}";

    private static object Body(string phone, string name = "Lakshmi Devi", string city = "hyderabad", bool consent = true,
        string captcha = ApiFixture.GoodCaptcha, int version = 1, string lang = "te") =>
        new { name, phone, city, language = lang, consent, consentVersion = version, captchaToken = captcha };

    private static async Task<string?> CodeOf(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString();

    [Fact]
    public async Task Join_saves_the_entry_with_the_exact_consent_text_shown()
    {
        await using var factory = fixture.CreateFactory();
        var phone = NewPhone();

        var response = await factory.CreateClient().PostAsJsonAsync("/v1/waitlist", Body("+91 " + phone));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var entry = await scope.ServiceProvider.GetRequiredService<AppDbContext>().WaitlistEntries.SingleAsync(e => e.Phone == "+91" + phone);
        Assert.Equal("Lakshmi Devi", entry.Name);
        Assert.Equal("te", entry.Language);
        Assert.Equal(1, entry.ConsentVersion);
        Assert.Equal(ConsentCatalog.Find("waitlist", 1)!.Text["te"], entry.ConsentText);
        Assert.Contains(await fixture.AuditAsync("waitlist.joined"), a => a.Entry.Target == $"waitlist:{entry.Id}" && a.Ip is null);
    }

    [Fact]
    public async Task Duplicate_phone_gets_the_same_answer_and_no_second_entry()
    {
        await using var factory = fixture.CreateFactory();
        var client = factory.CreateClient();
        var phone = NewPhone();

        var first = await client.PostAsJsonAsync("/v1/waitlist", Body(phone));
        var second = await client.PostAsJsonAsync("/v1/waitlist", Body("0" + phone, name: "Someone Else"));

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        await using var scope = factory.Services.CreateAsyncScope();
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<AppDbContext>().WaitlistEntries.CountAsync(e => e.Phone == "+91" + phone));
    }

    [Theory]
    [InlineData("12345", "hyderabad", true, 1, ApiFixture.GoodCaptcha, HttpStatusCode.BadRequest, "invalid_phone")]
    [InlineData("+14155550123", "hyderabad", true, 1, ApiFixture.GoodCaptcha, HttpStatusCode.BadRequest, "invalid_phone")]
    [InlineData(null, "mumbai", true, 1, ApiFixture.GoodCaptcha, HttpStatusCode.BadRequest, "invalid_city")]
    [InlineData(null, "hyderabad", false, 1, ApiFixture.GoodCaptcha, HttpStatusCode.BadRequest, "consent_required")]
    [InlineData(null, "hyderabad", true, 99, ApiFixture.GoodCaptcha, HttpStatusCode.BadRequest, "unknown_consent_version")]
    [InlineData(null, "hyderabad", true, 1, "bad-token", HttpStatusCode.Forbidden, "captcha_failed")]
    public async Task Invalid_submissions_are_refused_with_stable_codes(
        string? phone, string city, bool consent, int version, string captcha, HttpStatusCode status, string code)
    {
        await using var factory = fixture.CreateFactory();
        var response = await factory.CreateClient().PostAsJsonAsync("/v1/waitlist",
            Body(phone ?? NewPhone(), city: city, consent: consent, captcha: captcha, version: version));

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(code, await CodeOf(response));
    }

    [Fact]
    public async Task Blank_name_is_refused()
    {
        await using var factory = fixture.CreateFactory();
        var response = await factory.CreateClient().PostAsJsonAsync("/v1/waitlist", Body(NewPhone(), name: "   "));
        Assert.Equal("invalid_name", await CodeOf(response));
    }

    [Fact]
    public async Task Too_many_submissions_from_one_ip_are_rate_limited()
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string> { ["RateLimits:WaitlistPerIpPer10Min"] = "3" });
        var client = factory.CreateClient();
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await client.PostAsJsonAsync("/v1/waitlist", Body(NewPhone()))).StatusCode);
        }

        var limited = await client.PostAsJsonAsync("/v1/waitlist", Body(NewPhone()));
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal("rate_limited", await CodeOf(limited));
    }

    [Fact]
    public async Task Cors_allows_the_site_origin_only()
    {
        await using var factory = fixture.CreateFactory();
        var client = factory.CreateClient();

        HttpRequestMessage Preflight(string origin)
        {
            var m = new HttpRequestMessage(HttpMethod.Options, "/v1/waitlist");
            m.Headers.Add("Origin", origin);
            m.Headers.Add("Access-Control-Request-Method", "POST");
            m.Headers.Add("Access-Control-Request-Headers", "content-type");
            return m;
        }

        var allowed = await client.SendAsync(Preflight("https://site.example"));
        var other = await client.SendAsync(Preflight("https://evil.example"));

        Assert.Equal("https://site.example", allowed.Headers.GetValues("Access-Control-Allow-Origin").Single());
        Assert.False(other.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Admin_list_requires_a_support_or_admin_staff_member()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0);
        var reviewer = await fixture.CreateStaffAsync(StaffRoles.Reviewer);
        var locked = await fixture.CreateStaffAsync(StaffRoles.Admin, lockedOut: true);

        Assert.Equal(HttpStatusCode.Forbidden, (await ApiFixture.AdminClient(factory, null).GetAsync("/admin/v1/waitlist")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ApiFixture.AdminClient(factory, Guid.NewGuid()).GetAsync("/admin/v1/waitlist")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ApiFixture.AdminClient(factory, reviewer).GetAsync("/admin/v1/waitlist")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ApiFixture.AdminClient(factory, locked).GetAsync("/admin/v1/waitlist")).StatusCode);
    }

    [Fact]
    public async Task Admin_endpoints_are_not_reachable_on_the_public_port()
    {
        await using var factory = fixture.CreateFactory(internalPort: 8081);
        var support = await fixture.CreateStaffAsync(StaffRoles.Support);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiFixture.AdminClient(factory, support).GetAsync("/admin/v1/waitlist/export")).StatusCode);
    }

    [Fact]
    public async Task Support_can_list_and_export_and_both_are_audited_with_staff_ip()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0);
        var phone = NewPhone();
        await factory.CreateClient().PostAsJsonAsync("/v1/waitlist", Body(phone, name: "=HYPERLINK(\"x\")"));
        var support = await fixture.CreateStaffAsync(StaffRoles.Support);
        var client = ApiFixture.AdminClient(factory, support, ip: "203.0.113.99");

        var list = await client.GetFromJsonAsync<JsonElement>("/admin/v1/waitlist?page=1&pageSize=500");
        Assert.Equal(100, list.GetProperty("pageSize").GetInt32()); // clamped
        Assert.True(list.GetProperty("total").GetInt32() >= 1);

        var export = await client.GetAsync("/admin/v1/waitlist/export");
        Assert.Equal("text/csv", export.Content.Headers.ContentType?.MediaType);
        var bytes = await export.Content.ReadAsByteArrayAsync();
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        var csv = Encoding.UTF8.GetString(bytes[3..]);
        Assert.StartsWith("created_at_utc,name,phone,city,language,consent_version,consent_text", csv);
        Assert.Contains("\"'=HYPERLINK(\"\"x\"\")\"", csv); // formula neutralised
        Assert.Contains($"'+91 {phone[..5]} {phone[5..]}", csv);

        var actor = $"staff:{support}";
        Assert.Contains(await fixture.AuditAsync("waitlist.listed"), a => a.Entry.Actor == actor && a.Ip == "203.0.113.99");
        Assert.Contains(await fixture.AuditAsync("waitlist.exported"), a => a.Entry.Actor == actor && a.Ip == "203.0.113.99");
    }
}

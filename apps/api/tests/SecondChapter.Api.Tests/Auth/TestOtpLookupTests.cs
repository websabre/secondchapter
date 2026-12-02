using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Application.Staff;

namespace SecondChapter.Api.Tests.Auth;

[Collection(ApiCollection.Name)]
public class TestOtpLookupTests(ApiFixture fixture)
{
    [Fact]
    public async Task Admin_can_read_a_fake_code_on_the_internal_port_and_it_is_audited()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0);
        var app = new AuthTestClient(factory);
        await app.RequestCodeAsync();
        var admin = await fixture.CreateStaffAsync(StaffRoles.Admin);
        var support = await fixture.CreateStaffAsync(StaffRoles.Support);

        var body = await ApiFixture.AdminClient(factory, admin).GetFromJsonAsync<JsonElement>($"/admin/v1/test-otp?phone={app.Phone}");
        Assert.Equal(app.LatestCode(), body.GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.Forbidden, (await ApiFixture.AdminClient(factory, support).GetAsync($"/admin/v1/test-otp?phone={app.Phone}")).StatusCode);
        Assert.Contains(await fixture.AuditAsync("test_otp.viewed"), a => a.Entry.Actor == $"staff:{admin}" && a.Ip == "203.0.113.5");
    }

    [Fact]
    public async Task Not_on_the_public_port_and_not_without_the_fake_sender()
    {
        await using var publicFactory = fixture.CreateFactory(internalPort: 8081);
        var admin = await fixture.CreateStaffAsync(StaffRoles.Admin);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiFixture.AdminClient(publicFactory, admin).GetAsync("/admin/v1/test-otp?phone=9876543210")).StatusCode);

        await using var realSender = fixture.CreateFactory(internalPort: 0, settings: new Dictionary<string, string> { ["Otp:UseFakeSender"] = "false" });
        Assert.Equal(HttpStatusCode.NotFound, (await ApiFixture.AdminClient(realSender, admin).GetAsync("/admin/v1/test-otp?phone=9876543210")).StatusCode);
    }
}

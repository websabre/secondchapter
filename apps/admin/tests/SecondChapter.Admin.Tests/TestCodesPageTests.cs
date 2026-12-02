using System.Net;
using SecondChapter.Application.Staff;

namespace SecondChapter.Admin.Tests;

[Collection(AdminCollection.Name)]
public class TestCodesPageTests(AdminFixture fx)
{
    [Fact]
    public async Task Admin_sees_the_test_code_and_others_cannot_open_the_page()
    {
        fx.Api.Json("GET admin/v1/test-otp", new { code = "482913", channel = "whatsapp" });
        var (admin, _) = await fx.SignedInAsync(StaffRoles.Admin);
        var (support, _) = await fx.SignedInAsync(StaffRoles.Support);

        var html = await (await admin.GetAsync("/test-codes?phone=9876543210")).Content.ReadAsStringAsync();
        Assert.Contains("482913", html);
        Assert.Contains(fx.Api.Requests, r => r.Path == "admin/v1/test-otp" && r.Query.Contains("9876543210"));
        Assert.Equal(HttpStatusCode.Redirect, (await support.GetAsync("/test-codes")).StatusCode);
    }
}

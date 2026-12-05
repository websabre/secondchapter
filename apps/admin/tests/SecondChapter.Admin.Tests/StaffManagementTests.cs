using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Admin.Pages.Account;
using SecondChapter.Admin.Security;
using SecondChapter.Application.Staff;
using SecondChapter.Domain.Auditing;
using SecondChapter.Infrastructure.Staff;

namespace SecondChapter.Admin.Tests;

/// <summary>The first admin adds and manages the other staff (CLAUDE.md: no self-registration; every admin action audited).</summary>
[Collection(AdminCollection.Name)]
public partial class StaffManagementTests(AdminFixture fx)
{
    private const string NewPassword = "My-Own-Reviewer-Pass-9";

    [GeneratedRegex("data-testid=\"one-time-password\"[\\s\\S]*?<code>([^<]+)</code>")]
    private static partial Regex OneTime();

    private static string OneTimeFrom(string html)
    {
        var m = OneTime().Match(html);
        Assert.True(m.Success, "no one-time password on the page");
        return WebUtility.HtmlDecode(m.Groups[1].Value);
    }

    private async Task<StaffUser> FindAsync(string email)
    {
        await using var scope = fx.Factory.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<UserManager<StaffUser>>().FindByEmailAsync(email))!;
    }

    private async Task<(string Email, string Password)> AddAsync(HttpClient admin, string role)
    {
        var email = $"new-{Guid.NewGuid():N}@example.test";
        var res = await AdminFixture.PostBlazorFormAsync(admin, "/staff", "create",
            new() { ["DisplayName"] = "Priya", ["Email"] = email, ["Role"] = role });
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var html = await res.Content.ReadAsStringAsync();
        Assert.DoesNotContain(email, res.RequestMessage!.RequestUri!.ToString()); // nothing about it in the URL
        return (email, OneTimeFrom(html));
    }

    /// <summary>First sign-in of a new person: password, authenticator set-up, then their own password.</summary>
    private async Task<HttpClient> FirstSignInAsync(string email, string oneTime)
    {
        var client = fx.CreateClient();
        var login = await AdminFixture.LoginAsync(client, email, oneTime);
        Assert.Contains("/account/enroll-authenticator", login.Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);
        await client.GetAsync("/account/enroll-authenticator"); // creates the key the phone would scan
        var enrolled = await AdminFixture.PostFormAsync(client, "/account/enroll-authenticator",
            new() { ["Input.Code"] = await fx.CurrentCodeAsync(await FindAsync(email)) });
        Assert.Contains("/account/change-password", enrolled.Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);

        // The console stays closed until the one-time password is replaced.
        var blocked = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, blocked.StatusCode);

        var changed = await AdminFixture.PostFormAsync(client, "/account/change-password", new()
        {
            ["Input.CurrentPassword"] = oneTime, ["Input.NewPassword"] = NewPassword, ["Input.ConfirmPassword"] = NewPassword,
        });
        Assert.Equal(HttpStatusCode.Redirect, changed.StatusCode);
        return client;
    }

    [Fact]
    public async Task An_admin_adds_a_reviewer_who_sets_up_an_authenticator_and_their_own_password()
    {
        var (admin, adminUser) = await fx.SignedInAsync(StaffRoles.Admin);
        var (email, oneTime) = await AddAsync(admin, StaffRoles.Reviewer);
        Assert.Equal(20, oneTime.Length);

        var reviewer = await FirstSignInAsync(email, oneTime);
        Assert.Equal(HttpStatusCode.OK, (await reviewer.GetAsync("/verification")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await reviewer.GetAsync("/staff")).StatusCode); // reviewers never manage staff

        var user = await FindAsync(email);
        Assert.False(user.MustChangePassword);
        var audit = await fx.AuditForAsync(StaffLoginAudit.ActorFor(user));
        Assert.Contains(audit, a => a.Action == AuditActions.StaffCreated && a.Actor == $"staff:{adminUser.Id}" && a.Detail == "role=reviewer");
        Assert.Contains(audit, a => a.Action == AuditActions.StaffPasswordChanged && a.Detail == "required");
        Assert.DoesNotContain(audit, a => a.Detail?.Contains(oneTime, StringComparison.Ordinal) == true);

        // The one-time password no longer works.
        var again = fx.CreateClient();
        await AdminFixture.LoginAsync(again, email, oneTime);
        Assert.Equal(HttpStatusCode.Redirect, (await again.GetAsync("/")).StatusCode);
        var page = await (await AdminFixture.LoginAsync(fx.CreateClient(), email, oneTime)).Content.ReadAsStringAsync();
        Assert.Contains(WebUtility.HtmlEncode(LoginModel.InvalidMessage), page);
    }

    [Theory]
    [InlineData(StaffRoles.Support)]
    [InlineData(StaffRoles.Reviewer)]
    public async Task Only_admins_open_the_staff_page(string role)
    {
        var (client, _) = await fx.SignedInAsync(role);
        var res = await client.GetAsync("/staff");
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Contains("/account/access-denied", res.Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Removing_access_stops_sign_in_and_giving_it_back_restores_it()
    {
        var (admin, _) = await fx.SignedInAsync(StaffRoles.Admin);
        var leaver = await fx.CreateStaffAsync(StaffRoles.Support, withAuthenticator: true);

        var off = await AdminFixture.PostBlazorFormAsync(admin, "/staff", $"disable-{leaver.Id}", new() { ["StaffId"] = leaver.Id.ToString() });
        Assert.Equal(HttpStatusCode.Redirect, off.StatusCode);
        Assert.Contains("Access removed", WebUtility.HtmlDecode(await (await admin.GetAsync("/staff")).Content.ReadAsStringAsync()));

        var refused = await AdminFixture.LoginAsync(fx.CreateClient(), leaver.Email!, AdminFixture.StaffPassword);
        Assert.Equal(HttpStatusCode.OK, refused.StatusCode); // stays on the sign-in page
        Assert.Contains(WebUtility.HtmlEncode(LoginModel.InvalidMessage), await refused.Content.ReadAsStringAsync()); // same as a wrong password
        Assert.Contains(await fx.AuditForAsync(StaffLoginAudit.ActorFor(leaver)), a => a.Action == AuditActions.StaffLoginFailed && a.Detail == "disabled");

        await AdminFixture.PostBlazorFormAsync(admin, "/staff", $"enable-{leaver.Id}", new() { ["StaffId"] = leaver.Id.ToString() });
        var back = await AdminFixture.LoginAsync(fx.CreateClient(), leaver.Email!, AdminFixture.StaffPassword);
        Assert.Contains("/account/login-2fa", back.Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);

        var audit = await fx.AuditForAsync(StaffLoginAudit.ActorFor(leaver));
        Assert.Contains(audit, a => a.Action == AuditActions.StaffDisabled);
        Assert.Contains(audit, a => a.Action == AuditActions.StaffEnabled && a.Detail == "access_restored");
    }

    [Fact]
    public async Task Role_changes_apply_and_an_admin_cannot_change_their_own_account()
    {
        var (admin, me) = await fx.SignedInAsync(StaffRoles.Admin);
        var other = await fx.CreateStaffAsync(StaffRoles.Reviewer, withAuthenticator: true);
        await AdminFixture.PostBlazorFormAsync(admin, "/staff", $"role-{other.Id}",
            new() { ["StaffId"] = other.Id.ToString(), ["Role"] = StaffRoles.Support });
        await using (var scope = fx.Factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<StaffUser>>();
            Assert.Equal([StaffRoles.Support], await users.GetRolesAsync((await users.FindByIdAsync(other.Id.ToString()))!));
        }

        Assert.Contains(await fx.AuditForAsync(StaffLoginAudit.ActorFor(other)),
            a => a.Action == AuditActions.StaffRoleChanged && a.Detail == "from=reviewer;to=support");

        // The page offers no controls for your own row, and the service refuses a crafted post.
        var html = await (await admin.GetAsync("/staff")).Content.ReadAsStringAsync();
        Assert.DoesNotContain($"disable-{me.Id}", html);
        var self = await AdminFixture.PostBlazorFormAsync(admin, "/staff", $"disable-{other.Id}", new() { ["StaffId"] = me.Id.ToString() });
        Assert.Contains(StaffDirectory.SelfNotAllowed, WebUtility.HtmlDecode(await self.Content.ReadAsStringAsync()));
        Assert.Null((await FindAsync(me.Email!)).DisabledAt);
    }

    [Fact]
    public async Task Resetting_the_authenticator_and_password_sends_the_person_through_set_up_again()
    {
        var (admin, _) = await fx.SignedInAsync(StaffRoles.Admin);
        var person = await fx.CreateStaffAsync(StaffRoles.Support, withAuthenticator: true);

        await AdminFixture.PostBlazorFormAsync(admin, "/staff", $"authenticator-{person.Id}", new() { ["StaffId"] = person.Id.ToString() });
        var reset = await AdminFixture.PostBlazorFormAsync(admin, "/staff", $"password-{person.Id}", new() { ["StaffId"] = person.Id.ToString() });
        var oneTime = OneTimeFrom(await reset.Content.ReadAsStringAsync());

        var old = await AdminFixture.LoginAsync(fx.CreateClient(), person.Email!, AdminFixture.StaffPassword);
        Assert.Equal(HttpStatusCode.OK, old.StatusCode); // the old password is gone

        var client = await FirstSignInAsync(person.Email!, oneTime);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/support")).StatusCode);

        var audit = await fx.AuditForAsync(StaffLoginAudit.ActorFor(person));
        Assert.Contains(audit, a => a.Action == AuditActions.StaffAuthenticatorReset);
        Assert.Contains(audit, a => a.Action == AuditActions.StaffPasswordReset);
    }

    [Fact]
    public async Task Any_staff_member_can_change_their_own_password()
    {
        var (client, user) = await fx.SignedInAsync(StaffRoles.Reviewer);
        var res = await AdminFixture.PostFormAsync(client, "/account/change-password", new()
        {
            ["Input.CurrentPassword"] = AdminFixture.StaffPassword, ["Input.NewPassword"] = NewPassword, ["Input.ConfirmPassword"] = NewPassword,
        });
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/verification")).StatusCode); // still signed in
        Assert.Contains(await fx.AuditForAsync(StaffLoginAudit.ActorFor(user)), a => a.Action == AuditActions.StaffPasswordChanged && a.Detail == "voluntary");
    }

    [Fact]
    public void One_time_passwords_meet_the_staff_password_rules()
    {
        for (var i = 0; i < 200; i++)
        {
            var p = StaffDirectory.NewOneTimePassword();
            Assert.Equal(20, p.Length);
            Assert.Contains(p, char.IsLower);
            Assert.Contains(p, char.IsUpper);
            Assert.Contains(p, char.IsDigit);
            Assert.Contains(p, c => !char.IsLetterOrDigit(c));
        }
    }
}

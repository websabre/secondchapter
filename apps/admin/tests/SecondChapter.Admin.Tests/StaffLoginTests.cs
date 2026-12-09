using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Admin.Security;
using SecondChapter.Application.Staff;
using SecondChapter.Domain.Auditing;
using SecondChapter.Infrastructure.Staff;

namespace SecondChapter.Admin.Tests;

[Collection(AdminCollection.Name)]
public class StaffLoginTests(AdminFixture fx)
{
    [Fact]
    public async Task Console_requires_sign_in()
    {
        var response = await fx.CreateClient().GetAsync("/");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/account/login", response.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_probes_answer_without_sign_in(string path)
    {
        // Railway's health check (and any uptime monitor) never signs in; a redirect to the login page is a failure.
        var response = await fx.CreateClient().GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task There_is_no_self_registration()
    {
        // Anonymous callers learn nothing about which routes exist: everything leads to sign-in.
        var anonymous = await fx.CreateClient().GetAsync("/account/register");
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
        Assert.StartsWith("/account/login", anonymous.Headers.Location!.PathAndQuery, StringComparison.OrdinalIgnoreCase);

        // Signed-in staff see that the page does not exist.
        var user = await fx.CreateStaffAsync(withAuthenticator: true);
        var client = fx.CreateClient();
        await AdminFixture.LoginAsync(client, user.Email!, AdminFixture.StaffPassword);
        await AdminFixture.PostFormAsync(client, "/account/login-2fa", new() { ["Input.Code"] = await fx.CurrentCodeAsync(user) });

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/account/register")).StatusCode);
    }

    [Fact]
    public async Task First_admin_is_seeded_from_configuration_and_audited()
    {
        await using var scope = fx.Factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<StaffUser>>();
        var admin = await users.FindByEmailAsync(AdminFixture.SeedEmail);

        Assert.NotNull(admin);
        Assert.True(await users.IsInRoleAsync(admin, StaffRoles.Admin));
        Assert.False(admin.TwoFactorEnabled); // must enrol an authenticator at first sign-in
        Assert.Contains(await fx.AuditForAsync(StaffLoginAudit.ActorFor(admin)), a => a.Action == AuditActions.StaffSeeded);
    }

    [Fact]
    public async Task Wrong_password_is_refused_and_audited()
    {
        var user = await fx.CreateStaffAsync();
        var response = await AdminFixture.LoginAsync(fx.CreateClient(), user.Email!, "Wrong-Password-1!");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Email or password is not correct", await response.Content.ReadAsStringAsync());
        var audit = await fx.AuditForAsync(StaffLoginAudit.ActorFor(user));
        Assert.Contains(audit, a => a.Action == AuditActions.StaffLoginFailed && a.Detail == "bad_password");
    }

    [Fact]
    public async Task Unknown_account_is_audited_without_recording_the_typed_email()
    {
        var email = $"nobody-{Guid.NewGuid():N}@example.test";
        await AdminFixture.LoginAsync(fx.CreateClient(), email, "Whatever-Pass-1!");

        var failures = await fx.AuditByActionAsync(AuditActions.StaffLoginFailed);
        Assert.Contains(failures, a => a.Actor == "anonymous" && a.Detail == "unknown_account");
        Assert.DoesNotContain(failures, a => (a.Detail ?? "").Contains(email) || a.Actor.Contains(email));
    }

    [Fact]
    public async Task Account_locks_after_five_failures_and_then_refuses_the_right_password()
    {
        var user = await fx.CreateStaffAsync();
        var client = fx.CreateClient();
        for (var i = 0; i < StaffIdentityExtensions.MaxFailedAttempts; i++)
        {
            await AdminFixture.LoginAsync(client, user.Email!, "Wrong-Password-1!");
        }

        var response = await AdminFixture.LoginAsync(client, user.Email!, AdminFixture.StaffPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("locked", await response.Content.ReadAsStringAsync());
        Assert.Contains(await fx.AuditForAsync(StaffLoginAudit.ActorFor(user)), a => a.Action == AuditActions.StaffLoginLockedOut);
    }

    [Fact]
    public async Task First_sign_in_forces_authenticator_enrolment_before_the_console_opens()
    {
        var user = await fx.CreateStaffAsync();
        var client = fx.CreateClient();

        var login = await AdminFixture.LoginAsync(client, user.Email!, AdminFixture.StaffPassword);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.StartsWith("/account/enroll-authenticator", login.Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);

        // Password-only session cannot open the console.
        var blocked = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, blocked.StatusCode);
        Assert.Contains("/account/access-denied", blocked.Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);

        // A wrong code does not enrol.
        var wrong = await AdminFixture.PostFormAsync(client, "/account/enroll-authenticator", new() { ["Input.Code"] = "000000" });
        Assert.Equal(HttpStatusCode.OK, wrong.StatusCode);

        var enrol = await AdminFixture.PostFormAsync(client, "/account/enroll-authenticator",
            new() { ["Input.Code"] = await fx.CurrentCodeAsync(user) });
        Assert.Equal(HttpStatusCode.Redirect, enrol.StatusCode);
        Assert.Equal("/", enrol.Headers.Location!.OriginalString);

        var home = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        Assert.Contains("Hello, " + user.Email, await home.Content.ReadAsStringAsync());

        var audit = await fx.AuditForAsync(StaffLoginAudit.ActorFor(user));
        Assert.Contains(audit, a => a.Action == AuditActions.StaffAuthenticatorEnrolled);
        Assert.Contains(audit, a => a.Action == AuditActions.StaffTwoFactorFailed && a.Detail == "enrolment");
    }

    [Fact]
    public async Task Enrolled_staff_need_a_valid_code_every_sign_in()
    {
        var user = await fx.CreateStaffAsync(StaffRoles.Support, withAuthenticator: true);
        var client = fx.CreateClient();

        var login = await AdminFixture.LoginAsync(client, user.Email!, AdminFixture.StaffPassword);
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.StartsWith("/account/login-2fa", login.Headers.Location!.OriginalString, StringComparison.OrdinalIgnoreCase);

        // Not signed in yet.
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/")).StatusCode);

        var wrong = await AdminFixture.PostFormAsync(client, "/account/login-2fa", new() { ["Input.Code"] = "000000" });
        Assert.Contains("not correct", await wrong.Content.ReadAsStringAsync());

        var right = await AdminFixture.PostFormAsync(client, "/account/login-2fa",
            new() { ["Input.Code"] = await fx.CurrentCodeAsync(user) });
        Assert.Equal(HttpStatusCode.Redirect, right.StatusCode);
        Assert.Equal("/", right.Headers.Location!.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);

        var audit = await fx.AuditForAsync(StaffLoginAudit.ActorFor(user));
        Assert.Contains(audit, a => a.Action == AuditActions.StaffTwoFactorFailed);
        Assert.Contains(audit, a => a.Action == AuditActions.StaffLoginSucceeded && a.Detail == "mfa");
    }

    [Fact]
    public async Task Return_url_to_another_site_is_ignored()
    {
        var user = await fx.CreateStaffAsync(withAuthenticator: true);
        var client = fx.CreateClient();
        await AdminFixture.LoginAsync(client, user.Email!, AdminFixture.StaffPassword,
            "/account/login?returnUrl=https%3A%2F%2Fevil.example%2F");

        var response = await AdminFixture.PostFormAsync(client, "/account/login-2fa?returnUrl=https%3A%2F%2Fevil.example%2F",
            new() { ["Input.Code"] = await fx.CurrentCodeAsync(user) });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Sign_out_is_audited_and_ends_the_session()
    {
        var user = await fx.CreateStaffAsync(withAuthenticator: true);
        var client = fx.CreateClient();
        await AdminFixture.LoginAsync(client, user.Email!, AdminFixture.StaffPassword);
        await AdminFixture.PostFormAsync(client, "/account/login-2fa", new() { ["Input.Code"] = await fx.CurrentCodeAsync(user) });
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/")).StatusCode);

        var logout = await AdminFixture.PostFormAsync(client, "/account/logout", []);
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);

        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/")).StatusCode);
        Assert.Contains(await fx.AuditForAsync(StaffLoginAudit.ActorFor(user)), a => a.Action == AuditActions.StaffLoggedOut);
    }

    [Fact]
    public async Task Sign_in_attempts_record_the_client_ip_beside_the_audit_record()
    {
        var user = await fx.CreateStaffAsync();
        var client = fx.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.42"); // as set by the proxy

        await AdminFixture.LoginAsync(client, user.Email!, "Wrong-Password-1!");

        await using var scope = fx.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<SecondChapter.Infrastructure.Persistence.AppDbContext>();
        var failure = (await fx.AuditForAsync(StaffLoginAudit.ActorFor(user))).Single(a => a.Action == AuditActions.StaffLoginFailed);
        var ip = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.SingleAsync(
            db.AuditLogIps, x => x.AuditId == failure.Id);
        Assert.Equal("203.0.113.42", ip.Ip);
    }

    [Theory]
    [InlineData("123456", "123456")]
    [InlineData(" 123 456 ", "123456")]
    [InlineData("123-456", "123456")]
    [InlineData(null, "")]
    public void Codes_are_normalised(string? input, string expected)
    {
        Assert.Equal(expected, TotpCode.Normalize(input));
    }
}

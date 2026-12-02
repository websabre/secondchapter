using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Persistence;
using static SecondChapter.Api.Tests.Auth.AuthTestClient;

namespace SecondChapter.Api.Tests.Auth;

/// <summary>Tokens (rotation, reuse, logout), onboarding (consent, identity, 18+), language and deletion.</summary>
[Collection(ApiCollection.Name)]
public class AccountTests(ApiFixture fixture)
{
    [Fact]
    public async Task Refresh_rotates_and_reusing_an_old_token_signs_the_session_out()
    {
        await using var factory = fixture.CreateFactory();
        var app = new AuthTestClient(factory);
        await app.SignInAsync();
        var first = app.RefreshToken!;

        var rotated = await app.RefreshAsync();
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        app.UseTokens(await rotated.Content.ReadFromJsonAsync<JsonElement>());
        Assert.NotEqual(first, app.RefreshToken);

        var replay = await app.RefreshAsync(first);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal("token_reused", await CodeOf(replay));

        // The whole family is gone, including the newest token.
        Assert.Equal("token_invalid", await CodeOf(await app.RefreshAsync()));
    }

    [Fact]
    public async Task Refresh_token_from_another_device_is_treated_as_stolen()
    {
        await using var factory = fixture.CreateFactory();
        var app = new AuthTestClient(factory);
        await app.SignInAsync();

        Assert.Equal("token_reused", await CodeOf(await app.RefreshAsync(deviceId: Guid.NewGuid().ToString())));
        Assert.Equal("token_invalid", await CodeOf(await app.RefreshAsync()));
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        await using var factory = fixture.CreateFactory();
        var app = new AuthTestClient(factory);
        await app.SignInAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await app.Http.PostAsJsonAsync("/v1/auth/logout", new { refreshToken = app.RefreshToken })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.RefreshAsync()).StatusCode);
    }

    [Fact]
    public async Task Me_needs_a_valid_access_token()
    {
        await using var factory = fixture.CreateFactory();
        var app = new AuthTestClient(factory);
        await app.SignInAsync();
        Assert.Equal(HttpStatusCode.OK, (await app.Http.GetAsync("/v1/me")).StatusCode);

        var tampered = factory.CreateClient();
        tampered.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", app.AccessToken![..^4] + "AAAA");
        Assert.Equal(HttpStatusCode.Unauthorized, (await tampered.GetAsync("/v1/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/v1/me")).StatusCode);
    }

    [Fact]
    public async Task Onboarding_needs_consent_before_identity_and_stores_the_exact_text()
    {
        await using var factory = fixture.CreateFactory();
        var app = new AuthTestClient(factory);
        await app.SignInAsync();

        var early = await app.IdentityAsync("1980-05-20");
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);
        Assert.Equal("consent_required", await CodeOf(early));

        Assert.Equal(HttpStatusCode.OK, (await app.ConsentAsync()).StatusCode);
        var me = await (await app.IdentityAsync("1980-05-20", name: "  Ravi   Kumar ")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Ravi Kumar", me.GetProperty("identity").GetProperty("name").GetString());
        Assert.Equal("man", me.GetProperty("identity").GetProperty("gender").GetString());
        Assert.Equal("1980-05-20", me.GetProperty("identity").GetProperty("dateOfBirth").GetString());
        Assert.False(me.GetProperty("onboarding").GetProperty("needsConsent").GetBoolean());
        Assert.False(me.GetProperty("onboarding").GetProperty("needsIdentity").GetBoolean());

        await using var scope = factory.Services.CreateAsyncScope();
        var consent = await scope.ServiceProvider.GetRequiredService<AppDbContext>().MemberConsents.SingleAsync(c => c.MemberId == app.MemberId);
        Assert.Equal(SecondChapter.Application.Consent.ConsentCatalog.Find("account", 1)!.Text["te"], consent.Text);
    }

    [Theory]
    [InlineData("nonbinary-not-offered", "1980-01-01", "invalid_gender")]
    [InlineData("woman", "20-05-1980", "invalid_date_of_birth")]
    [InlineData("woman", "2999-01-01", "invalid_date_of_birth")]
    public async Task Identity_input_is_checked(string gender, string dob, string code)
    {
        await using var factory = fixture.CreateFactory();
        var app = new AuthTestClient(factory);
        await app.SignInAsync();
        await app.ConsentAsync();
        Assert.Equal(code, await CodeOf(await app.IdentityAsync(dob, gender: gender)));
    }

    [Fact]
    public async Task Under_18_sign_up_is_blocked_and_only_the_block_is_recorded()
    {
        await using var factory = fixture.CreateFactory();
        var app = new AuthTestClient(factory);
        await app.SignInAsync();
        await app.ConsentAsync();
        var seventeen = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5.5)).AddYears(-17).ToString("yyyy-MM-dd");

        var r = await app.IdentityAsync(seventeen);

        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Equal("underage", await CodeOf(r));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Members.AnyAsync(m => m.Id == app.MemberId));
        Assert.False(await db.MemberConsents.AnyAsync(c => c.MemberId == app.MemberId));
        var blocked = await fixture.AuditAsync("member.signup.blocked_underage");
        Assert.Contains(blocked, b => b.Entry.Actor == "anonymous" && b.Entry.Target == null && b.Entry.Detail == null);
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.RefreshAsync()).StatusCode);
    }

    [Fact]
    public async Task Exactly_18_today_in_india_is_allowed()
    {
        await using var factory = fixture.CreateFactory();
        var app = new AuthTestClient(factory);
        await app.SignInAsync();
        await app.ConsentAsync();
        var eighteen = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5.5)).AddYears(-18).ToString("yyyy-MM-dd");
        Assert.Equal(HttpStatusCode.OK, (await app.IdentityAsync(eighteen)).StatusCode);
    }

    [Fact]
    public async Task Identity_edits_are_audited_by_field_name_only()
    {
        await using var factory = fixture.CreateFactory();
        var app = new AuthTestClient(factory);
        await app.OnboardAsync();

        Assert.Equal(HttpStatusCode.OK, (await app.IdentityAsync("1981-06-21", name: "Ravi K")).StatusCode);
        var under = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-10).ToString("yyyy-MM-dd");
        Assert.Equal("underage", await CodeOf(await app.IdentityAsync(under)));

        var actor = $"member:{app.MemberId}";
        Assert.Contains(await fixture.AuditAsync("member.identity.set"), a => a.Entry.Actor == actor && a.Entry.Detail == "fields=name,gender,date_of_birth");
        var changed = (await fixture.AuditAsync("member.identity.changed")).Single(a => a.Entry.Actor == actor);
        Assert.Equal("fields=name,date_of_birth", changed.Entry.Detail);
        Assert.DoesNotContain("Ravi", changed.Entry.Detail);
        Assert.Contains(await fixture.AuditAsync("member.identity.change_refused"), a => a.Entry.Actor == actor);
        Assert.Equal(HttpStatusCode.OK, (await app.Http.GetAsync("/v1/me")).StatusCode); // existing adult account kept
    }

    [Fact]
    public async Task Language_can_be_switched()
    {
        await using var factory = fixture.CreateFactory();
        var app = new AuthTestClient(factory);
        await app.SignInAsync();

        var me = await (await app.Http.PutAsJsonAsync("/v1/me/language", new { language = "en" })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("en", me.GetProperty("language").GetString());
        Assert.Equal("invalid_language", await CodeOf(await app.Http.PutAsJsonAsync("/v1/me/language", new { language = "fr" })));
    }

    [Fact]
    public async Task Consent_text_is_published_for_the_app()
    {
        await using var factory = fixture.CreateFactory();
        var body = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/v1/consents/account");
        Assert.Equal(1, body.GetProperty("version").GetInt32());
        Assert.Contains("18", body.GetProperty("text").GetProperty("en").GetString());
    }

    [Fact]
    public async Task Deleting_signs_out_at_once_and_the_job_removes_everything()
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string> { ["Otp:ResendCooldownSeconds"] = "0" });
        var app = new AuthTestClient(factory);
        await app.OnboardAsync();
        var waitlistClient = factory.CreateClient();
        await waitlistClient.PostAsJsonAsync("/v1/waitlist", new
        {
            name = "Ravi", phone = app.Phone, city = "hyderabad", language = "en", consent = true, consentVersion = 1, captchaToken = ApiFixture.GoodCaptcha,
        });

        var deleted = await app.Http.DeleteAsync("/v1/me");
        Assert.Equal(HttpStatusCode.Accepted, deleted.StatusCode);
        var due = (await deleted.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("completesBy").GetDateTimeOffset();
        Assert.True(due <= DateTimeOffset.UtcNow.AddHours(24.1));

        Assert.Equal("account_inactive", await CodeOf(await app.Http.GetAsync("/v1/me")));
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.RefreshAsync()).StatusCode);
        Assert.Contains(app.MemberId, factory.Services.GetRequiredService<RecordingJobScheduler>().MemberDeletions);

        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<MemberDeletionJob>().RunAsync(app.MemberId);
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Members.AnyAsync(m => m.Id == app.MemberId));
        Assert.False(await db.MemberProfiles.AnyAsync(m => m.MemberId == app.MemberId));
        Assert.False(await db.MemberConsents.AnyAsync(m => m.MemberId == app.MemberId));
        Assert.False(await db.RefreshTokens.AnyAsync(m => m.MemberId == app.MemberId));
        Assert.False(await db.WaitlistEntries.AnyAsync(w => w.Phone == "+91" + app.Phone));
        Assert.Contains(await fixture.AuditAsync("member.deleted"), a => a.Entry.Target == $"member:{app.MemberId}");

        // The same phone can sign up again as a brand-new member.
        var again = new AuthTestClient(factory) { Phone = app.Phone };
        Assert.True((await again.SignInAsync()).GetProperty("isNewMember").GetBoolean());
    }

    [Fact]
    public async Task Sweep_finishes_pending_deletions_that_were_missed()
    {
        await using var factory = fixture.CreateFactory();
        var app = new AuthTestClient(factory);
        await app.SignInAsync();
        await app.Http.DeleteAsync("/v1/me");
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Members.Where(m => m.Id == app.MemberId)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.DeletionRequestedAt, DateTimeOffset.UtcNow.AddHours(-2)));

        var swept = await scope.ServiceProvider.GetRequiredService<MemberDeletionJob>().SweepAsync();

        Assert.True(swept >= 1);
        Assert.False(await db.Members.AnyAsync(m => m.Id == app.MemberId));
    }
}

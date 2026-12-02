using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SecondChapter.Domain.Common;
using SecondChapter.Domain.Members;
using SecondChapter.Infrastructure.Auth;

namespace SecondChapter.UnitTests.Members;

public class MemberDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 2);

    private static MemberProfile NewProfile()
    {
        PhoneNumber.TryParse("9876543210", out var phone);
        return Member.Create(phone, "te", Now).Profile;
    }

    [Theory]
    [InlineData("2008-12-02", 18)] // 18th birthday today
    [InlineData("2008-12-03", 17)] // tomorrow
    [InlineData("1966-02-28", 60)]
    public void Age_is_counted_by_birthday(string dob, int age)
    {
        Assert.Equal(age, MemberProfile.AgeOn(DateOnly.Parse(dob, System.Globalization.CultureInfo.InvariantCulture), Today));
    }

    [Fact]
    public void Leap_day_birthdays_turn_over_on_the_first_of_march()
    {
        var dob = new DateOnly(2008, 2, 29);
        Assert.Equal(17, MemberProfile.AgeOn(dob, new DateOnly(2026, 2, 28)));
        Assert.Equal(18, MemberProfile.AgeOn(dob, new DateOnly(2026, 3, 1)));
    }

    [Fact]
    public void Today_is_the_date_in_india()
    {
        // 20:00 UTC on 1 Dec is already 01:30 on 2 Dec in India.
        Assert.Equal(new DateOnly(2026, 12, 2), MemberProfile.TodayInIndia(new DateTimeOffset(2026, 12, 1, 20, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void Under_18_is_refused()
    {
        Assert.Throws<UnderageException>(() => NewProfile().SetIdentity("Ravi", Gender.Man, new DateOnly(2008, 12, 3), Today, Now));
    }

    [Fact]
    public void First_identity_reports_every_field_and_edits_report_only_changes()
    {
        var p = NewProfile();
        Assert.Equal(["name", "gender", "date_of_birth"], p.SetIdentity("Ravi", Gender.Man, new DateOnly(1980, 1, 1), Today, Now));
        Assert.Empty(p.SetIdentity("  Ravi ", Gender.Man, new DateOnly(1980, 1, 1), Today, Now));
        Assert.Equal(["date_of_birth"], p.SetIdentity("Ravi", Gender.Man, new DateOnly(1980, 1, 2), Today, Now));
        Assert.True(p.HasIdentity);
    }

    [Theory]
    [InlineData("", "1980-01-01", "name")]
    [InlineData("Ravi", "2027-01-01", "dateOfBirth")]
    [InlineData("Ravi", "1890-01-01", "dateOfBirth")]
    public void Implausible_identity_is_refused(string name, string dob, string param)
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            NewProfile().SetIdentity(name, Gender.Woman, DateOnly.Parse(dob, System.Globalization.CultureInfo.InvariantCulture), Today, Now));
        Assert.Equal(param, ex.ParamName);
    }

    [Fact]
    public void Last_active_is_written_at_most_hourly()
    {
        PhoneNumber.TryParse("9876543210", out var phone);
        var m = Member.Create(phone, "en", Now);
        m.Touch(Now.AddMinutes(30));
        Assert.Equal(Now, m.LastActiveAt);
        m.Touch(Now.AddMinutes(61));
        Assert.Equal(Now.AddMinutes(61), m.LastActiveAt);
    }

    [Fact]
    public void Deletion_stops_sign_in()
    {
        PhoneNumber.TryParse("9876543210", out var phone);
        var m = Member.Create(phone, "xx", Now);
        Assert.Equal("en", m.Language);
        m.RequestDeletion(Now);
        Assert.False(m.CanSignIn);
        Assert.Equal(Now, m.DeletionRequestedAt);
    }

    [Fact]
    public void Refresh_token_is_unusable_after_rotation_revocation_or_expiry()
    {
        var t = RefreshToken.Issue(Guid.NewGuid(), Guid.NewGuid(), "h", "d", Now, TimeSpan.FromDays(30));
        Assert.True(t.IsUsable(Now));
        Assert.False(t.IsUsable(Now.AddDays(31)));
        t.MarkReplaced(Guid.NewGuid(), Now);
        Assert.False(t.IsUsable(Now));
        Assert.Equal("rotated", t.RevokedReason);
    }

    [Fact]
    public async Task Whatsapp_sender_posts_an_authentication_template_with_the_code()
    {
        var handler = new RecordingHandler();
        var sender = CreateWhatsApp(handler);
        PhoneNumber.TryParse("9876543210", out var phone);

        Assert.True(await sender.SendAsync(phone, "123456", "te"));

        Assert.Equal("https://graph.facebook.com/v21.0/PNID/messages", handler.Uri);
        Assert.Equal("Bearer secret-token", handler.Auth);
        using var json = JsonDocument.Parse(handler.Body!);
        var root = json.RootElement;
        Assert.Equal("919876543210", root.GetProperty("to").GetString());
        Assert.Equal("otp_login", root.GetProperty("template").GetProperty("name").GetString());
        Assert.Equal("te", root.GetProperty("template").GetProperty("language").GetProperty("code").GetString());
        Assert.Contains("123456", handler.Body);
    }

    [Fact]
    public async Task Whatsapp_sender_reports_provider_errors()
    {
        var sender = CreateWhatsApp(new RecordingHandler(HttpStatusCode.BadRequest));
        PhoneNumber.TryParse("9876543210", out var phone);
        Assert.False(await sender.SendAsync(phone, "123456", "en"));
    }

    [Theory]
    [InlineData("Production", "true", "play-integrity", "Otp:UseFakeSender")]
    [InlineData("Production", "false", "fake", "Attestation:Mode")]
    [InlineData("Staging", "false", "off", "Attestation:Mode")]
    public void Unsafe_auth_settings_stop_startup(string environment, string fake, string attestation, string expected)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Otp:Pepper"] = new string('p', 40),
            ["Otp:UseFakeSender"] = fake,
            ["Auth:JwtSigningKey"] = new string('k', 40),
            ["Attestation:Mode"] = attestation,
        }).Build();

        var ex = Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddMemberAuth(config, new FakeEnv(environment)));
        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public void Missing_secrets_stop_startup()
    {
        var config = new ConfigurationBuilder().Build();
        Assert.Throws<InvalidOperationException>(() => new ServiceCollection().AddMemberAuth(config, new FakeEnv("Development")));
    }

    private static SecondChapter.Application.Abstractions.IOtpSender CreateWhatsApp(RecordingHandler handler)
    {
        var options = Options.Create(new WhatsAppOptions { ApiVersion = "v21.0", PhoneNumberId = "PNID", AccessToken = "secret-token", TemplateName = "otp_login" });
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://graph.facebook.com/") };
        var type = typeof(WhatsAppOptions).Assembly.GetType("SecondChapter.Infrastructure.Auth.WhatsAppCloudOtpSender")!;
        var loggerType = typeof(NullLogger<>).MakeGenericType(type);
        var logger = loggerType.GetField("Instance")!.GetValue(null);
        return (SecondChapter.Application.Abstractions.IOtpSender)Activator.CreateInstance(type, http, options, logger)!;
    }

    private sealed class RecordingHandler(HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public string? Uri { get; private set; }
        public string? Auth { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uri = request.RequestUri!.ToString();
            Auth = request.Headers.Authorization?.ToString();
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent("{}") };
        }
    }

    private sealed class FakeEnv(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "test";
        public string ContentRootPath { get; set; } = ".";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}

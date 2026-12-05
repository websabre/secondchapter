using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SecondChapter.Application.Abstractions;

namespace SecondChapter.Infrastructure.Auth;

public static class AuthServices
{
    /// <summary>
    /// OTP, senders, attestation and tokens. Refuses unsafe settings outside Development and Testing:
    /// missing pepper or signing key, the fake OTP sender in Production, or attestation off/fake in Production.
    /// </summary>
    public static IServiceCollection AddMemberAuth(this IServiceCollection services, IConfiguration configuration, IHostEnvironment env)
    {
        var otp = configuration.GetSection(OtpOptions.SectionName).Get<OtpOptions>() ?? new OtpOptions();
        var jwt = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        var attestation = configuration.GetSection(AttestationOptions.SectionName).Get<AttestationOptions>() ?? new AttestationOptions();
        var whatsApp = configuration.GetSection(WhatsAppOptions.SectionName).Get<WhatsAppOptions>() ?? new WhatsAppOptions();
        var relaxed = env.IsDevelopment() || env.IsEnvironment("Testing");

        Require(otp.Pepper.Length >= 32, "Otp:Pepper must be set (32+ characters).");
        Require(jwt.JwtSigningKey.Length >= 32, "Auth:JwtSigningKey must be set (32+ characters).");
        if (otp.DemoCode.Length > 0)
        {
            // A fixed code is a back door: never outside a developer's machine or the test suite.
            Require(relaxed, "Otp:DemoCode is allowed only in Development and Testing.");
            Require(otp.UseFakeSender, "Otp:DemoCode needs Otp:UseFakeSender (no real messages to demo numbers).");
            Require(otp.DemoCode.Length == 6 && otp.DemoCode.All(char.IsAsciiDigit), "Otp:DemoCode must be 6 digits.");
        }

        if (env.IsProduction())
        {
            Require(!otp.UseFakeSender, "Otp:UseFakeSender is not allowed in Production.");
            Require(attestation.Mode == "play-integrity", "Attestation:Mode must be play-integrity in Production.");
        }
        else if (!relaxed)
        {
            Require(attestation.Mode != "off", "Attestation:Mode 'off' is allowed only in Development and Testing.");
        }

        services.Configure<OtpOptions>(configuration.GetSection(OtpOptions.SectionName));
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<AttestationOptions>(configuration.GetSection(AttestationOptions.SectionName));
        services.Configure<WhatsAppOptions>(configuration.GetSection(WhatsAppOptions.SectionName));

        services.AddSingleton<FakeOtpInbox>();
        if (otp.UseFakeSender)
        {
            services.AddSingleton<IOtpSender>(sp => new FakeOtpSender(OtpChannel.WhatsApp, sp.GetRequiredService<FakeOtpInbox>()));
            services.AddSingleton<IOtpSender>(sp => new FakeOtpSender(OtpChannel.Sms, sp.GetRequiredService<FakeOtpInbox>()));
        }
        else if (whatsApp.IsConfigured)
        {
            services.AddHttpClient<WhatsAppCloudOtpSender>(c =>
            {
                c.BaseAddress = new Uri("https://graph.facebook.com/");
                c.Timeout = TimeSpan.FromSeconds(10);
            });
            services.AddTransient<IOtpSender>(sp => sp.GetRequiredService<WhatsAppCloudOtpSender>());
        }

        services.AddSingleton<IAppAttestationVerifier, ConfiguredAttestationVerifier>();
        services.AddScoped<OtpService>();
        services.AddScoped<TokenService>();
        return services;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}

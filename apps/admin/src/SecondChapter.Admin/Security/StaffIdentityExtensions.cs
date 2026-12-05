using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using SecondChapter.Application.Staff;
using SecondChapter.Infrastructure.Persistence;
using SecondChapter.Infrastructure.Staff;

namespace SecondChapter.Admin.Security;

public static class StaffPolicies
{
    /// <summary>Signed in with password only. Allowed to reach the authenticator enrolment page and sign out, nothing else.</summary>
    public const string SignedIn = "staff-signed-in";

    /// <summary>Waitlist and support tools. Always combined with the MFA requirement.</summary>
    public const string SupportOrAdmin = "staff-support-or-admin";

    /// <summary>Verification queue. Always combined with the MFA requirement.</summary>
    public const string ReviewerOrAdmin = "staff-reviewer-or-admin";

    /// <summary>Staff management and revocations. Always combined with the MFA requirement.</summary>
    public const string AdminOnly = "staff-admin";

    /// <summary>The change-password page: after the code step, including the forced change (no console access yet).</summary>
    public const string PasswordChange = "staff-password-change";

    /// <summary>Identity adds amr=mfa only after a successful authenticator-code sign-in.</summary>
    public const string MfaClaimType = "amr";
    public const string MfaClaimValue = "mfa";

    /// <summary>Code step passed but a password change is due: only the change-password page opens.</summary>
    public const string PasswordChangeClaimValue = "mfa_password_change_due";
}

public static class StaffIdentityExtensions
{
    public static readonly TimeSpan SessionLength = TimeSpan.FromMinutes(20);
    public static readonly TimeSpan LockoutLength = TimeSpan.FromMinutes(15);
    public const int MaxFailedAttempts = 5;

    public static IServiceCollection AddStaffIdentity(this IServiceCollection services, IHostEnvironment env)
    {
        services
            .AddIdentity<StaffUser, StaffRole>(o =>
            {
                o.Password.RequiredLength = 12;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = true;
                o.Password.RequireUppercase = true;
                o.Password.RequireNonAlphanumeric = true;
                o.Lockout.AllowedForNewUsers = true;
                o.Lockout.MaxFailedAccessAttempts = MaxFailedAttempts;
                o.Lockout.DefaultLockoutTimeSpan = LockoutLength;
                o.User.RequireUniqueEmail = true;
                o.SignIn.RequireConfirmedAccount = false; // staff are created by an admin, never self-registered
            })
            .AddEntityFrameworkStores<AppDbContext>()
            .AddSignInManager<StaffSignInManager>()
            .AddDefaultTokenProviders();

        services.ConfigureApplicationCookie(o =>
        {
            o.Cookie.Name = "sc_admin";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.SecurePolicy = env.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            o.ExpireTimeSpan = SessionLength;
            o.SlidingExpiration = true;
            o.LoginPath = "/account/login";
            o.LogoutPath = "/account/logout";
            o.AccessDeniedPath = "/account/access-denied";
        });

        // Short-lived cookie that carries the user between the password step and the code step.
        services.Configure<CookieAuthenticationOptions>(IdentityConstants.TwoFactorUserIdScheme, o =>
        {
            o.Cookie.Name = "sc_admin_2fa";
            o.Cookie.HttpOnly = true;
            o.Cookie.SameSite = SameSiteMode.Strict;
            o.Cookie.SecurePolicy = env.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
            o.ExpireTimeSpan = TimeSpan.FromMinutes(5);
        });

        // Re-validate the cookie against the database often so a disabled or reset account is cut off quickly.
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(5));

        services.AddAuthorizationBuilder()
            .SetDefaultPolicy(MfaPolicy())
            .SetFallbackPolicy(MfaPolicy())
            .AddPolicy(StaffPolicies.SignedIn, p => p.RequireAuthenticatedUser())
            // Never use [Authorize(Roles = ...)] alone: it replaces the default policy and would drop the
            // MFA requirement. Use these named policies, which always include it.
            .AddPolicy(StaffPolicies.SupportOrAdmin, p => p.Combine(MfaPolicy()).RequireRole(StaffRoles.Support, StaffRoles.Admin))
            .AddPolicy(StaffPolicies.ReviewerOrAdmin, p => p.Combine(MfaPolicy()).RequireRole(StaffRoles.Reviewer, StaffRoles.Admin))
            .AddPolicy(StaffPolicies.AdminOnly, p => p.Combine(MfaPolicy()).RequireRole(StaffRoles.Admin))
            .AddPolicy(StaffPolicies.PasswordChange, p => p.RequireAuthenticatedUser()
                .RequireClaim(StaffPolicies.MfaClaimType, StaffPolicies.MfaClaimValue, StaffPolicies.PasswordChangeClaimValue));

        services.AddScoped<StaffLoginAudit>();
        services.AddScoped<StaffDirectory>();
        return services;
    }

    private static AuthorizationPolicy MfaPolicy() => new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireClaim(StaffPolicies.MfaClaimType, StaffPolicies.MfaClaimValue)
        .Build();
}

using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using QRCoder;
using SecondChapter.Admin.Security;
using SecondChapter.Domain.Auditing;
using SecondChapter.Infrastructure.Staff;
using SecondChapter.ServiceDefaults;

namespace SecondChapter.Admin.Pages.Account;

/// <summary>Mandatory authenticator-app (TOTP) enrolment. Reachable with a password-only session.</summary>
[Authorize(Policy = StaffPolicies.SignedIn)]
public sealed class EnrollAuthenticatorModel(
    UserManager<StaffUser> users,
    SignInManager<StaffUser> signIn,
    StaffLoginAudit audit,
    AppInfo app) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public string SharedKey { get; private set; } = string.Empty;
    public string QrCodeDataUri { get; private set; } = string.Empty;
    public string? ErrorMessage { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
        {
            return RedirectToPage("/Account/Login");
        }

        if (user.TwoFactorEnabled)
        {
            return LocalRedirect("/");
        }

        await LoadKeyAsync(user);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
        {
            return RedirectToPage("/Account/Login");
        }

        if (user.TwoFactorEnabled)
        {
            return LocalRedirect("/");
        }

        var code = TotpCode.Normalize(Input.Code);
        var valid = ModelState.IsValid && await users.VerifyTwoFactorTokenAsync(
            user, users.Options.Tokens.AuthenticatorTokenProvider, code);

        if (!valid)
        {
            await audit.RecordAsync(AuditActions.StaffTwoFactorFailed, user, "enrolment");
            ErrorMessage = "That code is not correct. Check the time on your phone and use the current code.";
            await LoadKeyAsync(user);
            return Page();
        }

        await users.SetTwoFactorEnabledAsync(user, true); // also rotates the security stamp
        await audit.RecordAsync(AuditActions.StaffAuthenticatorEnrolled, user);

        await audit.RecordAsync(AuditActions.StaffLoginSucceeded, user, "mfa;after_enrolment");
        if (user.MustChangePassword)
        {
            // One-time password from an admin: only the change-password page opens until it is replaced.
            await signIn.SignInWithClaimsAsync(user, isPersistent: false,
                [new Claim(StaffPolicies.MfaClaimType, StaffPolicies.PasswordChangeClaimValue)]);
            return RedirectToPage("/Account/ChangePassword");
        }

        // Re-issue the session with amr=mfa so the console opens.
        await signIn.SignInWithClaimsAsync(user, isPersistent: false,
            [new Claim(StaffPolicies.MfaClaimType, StaffPolicies.MfaClaimValue)]);

        return LocalRedirect(SafeReturnUrl.Resolve(ReturnUrl, Url));
    }

    private async Task LoadKeyAsync(StaffUser user)
    {
        var key = await users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            await users.ResetAuthenticatorKeyAsync(user);
            key = await users.GetAuthenticatorKeyAsync(user) ?? throw new InvalidOperationException("Authenticator key not created.");
        }

        SharedKey = string.Join(' ', key.ToLowerInvariant().Chunk(4).Select(c => new string(c)));

        var issuer = app.Environment == "production" ? "Second Chapter" : $"Second Chapter ({app.Environment})";
        var uri = $"otpauth://totp/{Uri.EscapeDataString(issuer)}:{Uri.EscapeDataString(user.Email ?? user.UserName ?? "staff")}" +
                  $"?secret={key}&issuer={Uri.EscapeDataString(issuer)}&digits=6";

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(uri, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data).GetGraphic(6);
        QrCodeDataUri = "data:image/png;base64," + Convert.ToBase64String(png);
    }

    public sealed class InputModel
    {
        [Required, StringLength(9, MinimumLength = 6), Display(Name = "6-digit code from the app")]
        public string Code { get; set; } = string.Empty;
    }
}

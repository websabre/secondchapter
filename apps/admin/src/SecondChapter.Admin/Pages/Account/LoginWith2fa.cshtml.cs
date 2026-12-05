using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Security.Claims;
using SecondChapter.Admin.Security;
using SecondChapter.Domain.Auditing;
using SecondChapter.Infrastructure.Staff;

namespace SecondChapter.Admin.Pages.Account;

[AllowAnonymous]
public sealed class LoginWith2faModel(SignInManager<StaffUser> signIn, StaffLoginAudit audit) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public string? ErrorMessage { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        return await signIn.GetTwoFactorAuthenticationUserAsync() is null
            ? RedirectToPage("/Account/Login")
            : Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await signIn.GetTwoFactorAuthenticationUserAsync();
        if (user is null)
        {
            return RedirectToPage("/Account/Login");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var code = TotpCode.Normalize(Input.Code);
        var result = await signIn.TwoFactorAuthenticatorSignInAsync(code, isPersistent: false, rememberClient: false);

        if (result.Succeeded)
        {
            await audit.RecordAsync(AuditActions.StaffLoginSucceeded, user, "mfa");
            if (user.MustChangePassword)
            {
                // One-time password from an admin: only the change-password page opens until it is replaced.
                await signIn.SignInWithClaimsAsync(user, isPersistent: false,
                    [new Claim(StaffPolicies.MfaClaimType, StaffPolicies.PasswordChangeClaimValue)]);
                return RedirectToPage("/Account/ChangePassword");
            }

            return LocalRedirect(SafeReturnUrl.Resolve(ReturnUrl, Url));
        }

        if (result.IsLockedOut)
        {
            await audit.RecordAsync(AuditActions.StaffLoginLockedOut, user, "code_step");
            ErrorMessage = LoginModel.LockedMessage;
            return Page();
        }

        await audit.RecordAsync(AuditActions.StaffTwoFactorFailed, user);
        ErrorMessage = "That code is not correct. Use the current 6-digit code from your authenticator app.";
        return Page();
    }

    public sealed class InputModel
    {
        [Required, StringLength(9, MinimumLength = 6), Display(Name = "6-digit code")]
        public string Code { get; set; } = string.Empty;
    }
}

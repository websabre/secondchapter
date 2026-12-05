using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SecondChapter.Admin.Security;
using SecondChapter.Domain.Auditing;
using SecondChapter.Infrastructure.Staff;

namespace SecondChapter.Admin.Pages.Account;

[AllowAnonymous]
public sealed class LoginModel(SignInManager<StaffUser> signIn, UserManager<StaffUser> users, StaffLoginAudit audit) : PageModel
{
    public const string InvalidMessage = "Email or password is not correct.";
    public const string LockedMessage = "This account is locked after too many attempts. Try again in 15 minutes or ask an admin.";

    [BindProperty]
    public InputModel Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public string? ErrorMessage { get; private set; }

    public async Task OnGetAsync()
    {
        // Start from a clean slate: drop any half-finished two-factor sign-in.
        await HttpContext.SignOutAsync(IdentityConstants.TwoFactorUserIdScheme);
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await users.FindByEmailAsync(Input.Email.Trim());
        if (user is null)
        {
            await audit.RecordAsync(AuditActions.StaffLoginFailed, null, "unknown_account");
            ErrorMessage = InvalidMessage;
            return Page();
        }

        var result = await signIn.PasswordSignInAsync(user, Input.Password, isPersistent: false, lockoutOnFailure: true);

        if (result.RequiresTwoFactor)
        {
            // Password correct; the sign-in is recorded once the code step finishes.
            return RedirectToPage("/Account/LoginWith2fa", new { ReturnUrl });
        }

        if (result.Succeeded)
        {
            // Only possible before an authenticator is enrolled. The session is limited to the
            // enrolment page by the authorization policy (no amr=mfa claim yet).
            await audit.RecordAsync(AuditActions.StaffLoginSucceeded, user, "password_only;enrolment_required");
            return RedirectToPage("/Account/EnrollAuthenticator", new { ReturnUrl });
        }

        if (result.IsLockedOut)
        {
            await audit.RecordAsync(AuditActions.StaffLoginLockedOut, user, "password_step");
            ErrorMessage = LockedMessage;
            return Page();
        }

        // A switched-off account gets the same message as a wrong password: it reveals nothing to someone guessing.
        await audit.RecordAsync(AuditActions.StaffLoginFailed, user, user.IsDisabled ? "disabled" : result.IsNotAllowed ? "not_allowed" : "bad_password");
        ErrorMessage = InvalidMessage;
        return Page();
    }

    public sealed class InputModel
    {
        [Required, EmailAddress, Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [Required, DataType(DataType.Password), Display(Name = "Password")]
        public string Password { get; set; } = string.Empty;
    }
}

using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SecondChapter.Admin.Security;
using SecondChapter.Domain.Auditing;
using SecondChapter.Infrastructure.Staff;

namespace SecondChapter.Admin.Pages.Account;

/// <summary>
/// Choose a new password. Required straight after the code step when an admin set a one-time password (the console
/// stays closed until then); also open to any signed-in staff member who wants to change theirs.
/// </summary>
[Authorize(Policy = StaffPolicies.PasswordChange)]
public sealed class ChangePasswordModel(UserManager<StaffUser> users, SignInManager<StaffUser> signIn, StaffLoginAudit audit) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool Required { get; private set; }
    public string? ErrorMessage { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
        {
            return RedirectToPage("/Account/Login");
        }

        Required = user.MustChangePassword;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await users.GetUserAsync(User);
        if (user is null)
        {
            return RedirectToPage("/Account/Login");
        }

        Required = user.MustChangePassword;
        if (!ModelState.IsValid)
        {
            return Page();
        }

        if (Input.NewPassword == Input.CurrentPassword)
        {
            ErrorMessage = "Choose a password different from the one you were given.";
            return Page();
        }

        var result = await users.ChangePasswordAsync(user, Input.CurrentPassword, Input.NewPassword); // rotates the stamp
        if (!result.Succeeded)
        {
            ErrorMessage = result.Errors.Any(e => e.Code == "PasswordMismatch")
                ? "Your current password is not correct."
                : "Use at least 12 characters, with a capital letter, a small letter, a number and a symbol.";
            return Page();
        }

        user.MustChangePassword = false;
        await users.UpdateAsync(user);
        await audit.RecordAsync(AuditActions.StaffPasswordChanged, user, Required ? "required" : "voluntary");
        await signIn.SignInWithClaimsAsync(user, isPersistent: false, [new Claim(StaffPolicies.MfaClaimType, StaffPolicies.MfaClaimValue)]);
        return LocalRedirect("/");
    }

    public sealed class InputModel
    {
        [Required, DataType(DataType.Password), Display(Name = "Current password")]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required, StringLength(128, MinimumLength = 12), DataType(DataType.Password), Display(Name = "New password")]
        public string NewPassword { get; set; } = string.Empty;

        [Required, Compare(nameof(NewPassword), ErrorMessage = "The two new passwords are not the same."), DataType(DataType.Password),
         Display(Name = "New password again")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}

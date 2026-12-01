using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SecondChapter.Admin.Security;

namespace SecondChapter.Admin.Pages.Account;

[AllowAnonymous]
public sealed class AccessDeniedModel : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public IActionResult OnGet()
    {
        // A password-only session (authenticator not yet enrolled) is sent to enrolment, not refused.
        if (User.Identity?.IsAuthenticated == true &&
            !User.HasClaim(StaffPolicies.MfaClaimType, StaffPolicies.MfaClaimValue))
        {
            return RedirectToPage("/Account/EnrollAuthenticator", new { ReturnUrl });
        }

        return Page();
    }
}

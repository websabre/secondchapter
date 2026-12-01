using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SecondChapter.Admin.Security;
using SecondChapter.Domain.Auditing;
using SecondChapter.Infrastructure.Staff;

namespace SecondChapter.Admin.Pages.Account;

[Authorize(Policy = StaffPolicies.SignedIn)]
public sealed class LogoutModel(SignInManager<StaffUser> signIn, UserManager<StaffUser> users, StaffLoginAudit audit) : PageModel
{
    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var user = await users.GetUserAsync(User);
        await signIn.SignOutAsync();
        if (user is not null)
        {
            await audit.RecordAsync(AuditActions.StaffLoggedOut, user);
        }

        return RedirectToPage("/Account/Login");
    }
}

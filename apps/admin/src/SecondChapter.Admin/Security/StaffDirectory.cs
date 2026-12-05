using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SecondChapter.Application.Staff;
using SecondChapter.Domain.Auditing;
using SecondChapter.Infrastructure.Staff;

namespace SecondChapter.Admin.Security;

public sealed record StaffRow(Guid Id, string DisplayName, string Email, string Role, bool AuthenticatorSet, bool Disabled, bool LockedOut,
    bool MustChangePassword, DateTimeOffset CreatedAt);

/// <summary>An outcome: an error to show, or success with a one-time password to show once (never stored or logged).</summary>
public sealed record StaffResult(string? Error, string? OneTimePassword = null)
{
    public bool Ok => Error is null;
    public static StaffResult Fail(string error) => new(error);
}

/// <summary>
/// Admin-only staff management. Admins add people with a one-time password they must replace after the code step,
/// change roles, remove access (the account is switched off, not deleted: audit records point at it) and reset
/// authenticators or passwords. Nobody can do these to their own account, so at least one admin always remains.
/// Every change rotates the security stamp, so open sessions end within the validation interval (5 minutes),
/// and writes an audit record.
/// </summary>
public sealed class StaffDirectory(UserManager<StaffUser> users, StaffLoginAudit audit, TimeProvider clock)
{
    public const string SelfNotAllowed = "You can't do this to your own account. Ask another admin.";

    public async Task<List<StaffRow>> ListAsync(CancellationToken ct = default)
    {
        var all = await users.Users.AsNoTracking().OrderBy(u => u.DisabledAt != null).ThenBy(u => u.DisplayName).ToListAsync(ct);
        var now = clock.GetUtcNow();
        var rows = new List<StaffRow>(all.Count);
        foreach (var u in all)
        {
            var role = (await users.GetRolesAsync(u)).FirstOrDefault() ?? "none";
            rows.Add(new StaffRow(u.Id, u.DisplayName, u.Email ?? string.Empty, role, u.TwoFactorEnabled, u.IsDisabled,
                !u.IsDisabled && u.LockoutEnd > now, u.MustChangePassword, u.CreatedAt));
        }

        return rows;
    }

    public async Task<StaffResult> CreateAsync(Guid actorId, string? displayName, string? email, string? role)
    {
        var name = displayName?.Trim() ?? string.Empty;
        var mail = email?.Trim() ?? string.Empty;
        if (name.Length is < 1 or > 80)
        {
            return StaffResult.Fail("Enter a name of up to 80 characters.");
        }

        if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(mail) || mail.Length > 200)
        {
            return StaffResult.Fail("Enter a valid email address.");
        }

        if (role is null || !StaffRoles.All.Contains(role))
        {
            return StaffResult.Fail("Choose a role.");
        }

        if (await users.FindByEmailAsync(mail) is not null)
        {
            return StaffResult.Fail("Someone already has this email. If their access was removed, give it back from the list.");
        }

        var password = NewOneTimePassword();
        var user = new StaffUser
        {
            Id = Guid.CreateVersion7(),
            UserName = mail,
            Email = mail,
            EmailConfirmed = true,
            DisplayName = name,
            CreatedAt = clock.GetUtcNow(),
            MustChangePassword = true,
        };
        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded)
        {
            return StaffResult.Fail("The account could not be created (" + string.Join(", ", created.Errors.Select(e => e.Code)) + ").");
        }

        await users.AddToRoleAsync(user, role);
        await audit.RecordActionAsync(AuditActions.StaffCreated, actorId, user, $"role={role}");
        return new StaffResult(null, password);
    }

    public Task<StaffResult> ChangeRoleAsync(Guid actorId, Guid targetId, string? role) => ChangeAsync(actorId, targetId, async user =>
    {
        if (role is null || !StaffRoles.All.Contains(role))
        {
            return StaffResult.Fail("Choose a role.");
        }

        var current = await users.GetRolesAsync(user);
        if (current.SequenceEqual([role]))
        {
            return new StaffResult(null);
        }

        await users.RemoveFromRolesAsync(user, current);
        await users.AddToRoleAsync(user, role);
        await users.UpdateSecurityStampAsync(user);
        await audit.RecordActionAsync(AuditActions.StaffRoleChanged, actorId, user, $"from={string.Join('+', current)};to={role}");
        return new StaffResult(null);
    });

    public Task<StaffResult> DisableAsync(Guid actorId, Guid targetId) => ChangeAsync(actorId, targetId, async user =>
    {
        if (user.IsDisabled)
        {
            return new StaffResult(null);
        }

        user.DisabledAt = clock.GetUtcNow();
        await users.UpdateAsync(user);
        await users.UpdateSecurityStampAsync(user); // ends open sessions
        await audit.RecordActionAsync(AuditActions.StaffDisabled, actorId, user);
        return new StaffResult(null);
    });

    /// <summary>Gives access back. Also clears a lockout after failed attempts.</summary>
    public Task<StaffResult> EnableAsync(Guid actorId, Guid targetId) => ChangeAsync(actorId, targetId, async user =>
    {
        var wasDisabled = user.IsDisabled;
        user.DisabledAt = null;
        await users.UpdateAsync(user);
        await users.SetLockoutEndDateAsync(user, null);
        await users.ResetAccessFailedCountAsync(user);
        await audit.RecordActionAsync(AuditActions.StaffEnabled, actorId, user, wasDisabled ? "access_restored" : "unlocked");
        return new StaffResult(null);
    });

    /// <summary>For a lost or new phone: the person sets up the authenticator again at the next sign-in.</summary>
    public Task<StaffResult> ResetAuthenticatorAsync(Guid actorId, Guid targetId) => ChangeAsync(actorId, targetId, async user =>
    {
        await users.SetTwoFactorEnabledAsync(user, false);
        await users.ResetAuthenticatorKeyAsync(user); // the old phone's codes stop working; also rotates the stamp
        await audit.RecordActionAsync(AuditActions.StaffAuthenticatorReset, actorId, user);
        return new StaffResult(null);
    });

    /// <summary>A forgotten password: a one-time password, replaced by the person right after the code step.</summary>
    public Task<StaffResult> ResetPasswordAsync(Guid actorId, Guid targetId) => ChangeAsync(actorId, targetId, async user =>
    {
        var password = NewOneTimePassword();
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var reset = await users.ResetPasswordAsync(user, token, password); // rotates the stamp
        if (!reset.Succeeded)
        {
            return StaffResult.Fail("The password could not be reset.");
        }

        user.MustChangePassword = true;
        await users.UpdateAsync(user);
        await audit.RecordActionAsync(AuditActions.StaffPasswordReset, actorId, user);
        return new StaffResult(null, password);
    });

    private async Task<StaffResult> ChangeAsync(Guid actorId, Guid targetId, Func<StaffUser, Task<StaffResult>> change)
    {
        if (actorId == targetId)
        {
            return StaffResult.Fail(SelfNotAllowed);
        }

        var user = await users.FindByIdAsync(targetId.ToString());
        return user is null ? StaffResult.Fail("That account no longer exists.") : await change(user);
    }

    /// <summary>20 characters from an alphabet without look-alikes, plus one of each class Identity requires.</summary>
    public static string NewOneTimePassword()
    {
        const string letters = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKMNPQRSTUVWXYZ23456789";
        var chars = new char[20];
        for (var i = 0; i < 16; i++)
        {
            chars[i] = letters[RandomNumberGenerator.GetInt32(letters.Length)];
        }

        chars[16] = "abcdefghjkmnpqrstuvwxyz"[RandomNumberGenerator.GetInt32(23)];
        chars[17] = "ABCDEFGHJKMNPQRSTUVWXYZ"[RandomNumberGenerator.GetInt32(23)];
        chars[18] = "23456789"[RandomNumberGenerator.GetInt32(8)];
        chars[19] = "-!@#"[RandomNumberGenerator.GetInt32(4)];
        return new string(chars);
    }
}

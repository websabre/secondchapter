using Microsoft.AspNetCore.Identity;

namespace SecondChapter.Infrastructure.Staff;

/// <summary>An admin-console staff account (reviewer, support or admin). Members never use this.</summary>
public sealed class StaffUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Set when an admin created the account or reset the password: the person must choose their own
    /// password right after the authenticator step, so the admin never knows a working password.</summary>
    public bool MustChangePassword { get; set; }

    /// <summary>Access removed by an admin. Sign-in is refused; the row stays because audit records point at it.</summary>
    public DateTimeOffset? DisabledAt { get; set; }

    public bool IsDisabled => DisabledAt is not null;
}

public sealed class StaffRole : IdentityRole<Guid>
{
    public StaffRole() { }

    public StaffRole(string name) : base(name) { }
}

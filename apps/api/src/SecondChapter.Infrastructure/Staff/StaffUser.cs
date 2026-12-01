using Microsoft.AspNetCore.Identity;

namespace SecondChapter.Infrastructure.Staff;

/// <summary>An admin-console staff account (reviewer, support or admin). Members never use this.</summary>
public sealed class StaffUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class StaffRole : IdentityRole<Guid>
{
    public StaffRole() { }

    public StaffRole(string name) : base(name) { }
}

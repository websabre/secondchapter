namespace SecondChapter.Application.Staff;

/// <summary>Staff roles for the admin console. Reviewer sees only the verification queue.</summary>
public static class StaffRoles
{
    public const string Reviewer = "reviewer";
    public const string Support = "support";
    public const string Admin = "admin";

    public static readonly IReadOnlyList<string> All = [Reviewer, Support, Admin];
}

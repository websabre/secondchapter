namespace SecondChapter.Domain.Auditing;

/// <summary>Stable action codes for the audit log. Add new codes here; never rename existing ones.</summary>
public static class AuditActions
{
    public const string StaffLoginSucceeded = "staff.login.succeeded";
    public const string StaffLoginFailed = "staff.login.failed";
    public const string StaffLoginLockedOut = "staff.login.locked_out";
    public const string StaffTwoFactorSucceeded = "staff.2fa.succeeded";
    public const string StaffTwoFactorFailed = "staff.2fa.failed";
    public const string StaffAuthenticatorEnrolled = "staff.2fa.enrolled";
    public const string StaffLoggedOut = "staff.logout";
    public const string StaffSeeded = "staff.seeded";
}

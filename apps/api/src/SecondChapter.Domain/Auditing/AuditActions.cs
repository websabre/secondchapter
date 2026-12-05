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
    public const string StaffCreated = "staff.created";
    public const string StaffRoleChanged = "staff.role_changed";
    public const string StaffDisabled = "staff.disabled";
    public const string StaffEnabled = "staff.enabled";
    public const string StaffAuthenticatorReset = "staff.2fa.reset";
    public const string StaffPasswordReset = "staff.password.reset";
    public const string StaffPasswordChanged = "staff.password.changed";
}

namespace SecondChapter.Admin.Components;

/// <summary>Plain words for the API's codes, for the staff console (English).</summary>
public static class Labels
{
    public static string Claim(string c) => c switch
    {
        "divorced" => "Divorced",
        "widowed" => "Widowed",
        "legally_separated" => "Legally separated",
        _ => c,
    };

    public static string Status(string s) => s switch
    {
        "not_started" => "Not started",
        "submitted" => "Submitted",
        "in_review" => "In review",
        "info_requested" => "More info requested",
        "approved" => "Approved",
        "rejected" => "Rejected",
        "appealed" => "Appealed",
        "revoked" => "Revoked",
        _ => s,
    };

    public static string Identity(string s) => s switch
    {
        "passed" => "Passed",
        "failed" => "Failed",
        "human_review" => "Needs a person (compare ID photo and selfie)",
        _ => "Not started",
    };

    public static string Document(string kind) => kind switch
    {
        "decree" => "Court decree",
        "death_certificate" => "Death certificate",
        "id_photo" => "ID photo",
        "selfie" => "Selfie",
        _ => kind,
    };

    public static string Reason(string code) => code switch
    {
        "document_unreadable" => "Document can't be read",
        "document_not_accepted" => "This kind of document isn't accepted",
        "name_mismatch" => "Name doesn't match the profile",
        "status_not_shown" => "Document doesn't show the marital status",
        "identity_not_confirmed" => "Identity not confirmed (ID/selfie)",
        "suspected_forgery" => "Document appears altered",
        "report" => "After a report",
        "expired" => "Verification expired",
        "identity_changed" => "Member changed name, gender or date of birth",
        "admin_decision" => "Admin decision",
        "no_clear_face" => "Face not clearly visible",
        "not_you" => "Doesn't look like the member",
        "group_photo" => "Group photo",
        "low_quality" => "Too dark, blurred or small",
        "contact_details" => "Shows contact or payment details",
        "inappropriate" => "Not appropriate",
        "fake_profile" => "Fake profile",
        "scam_or_money" => "Scam or asking for money",
        "harassment" => "Harassment",
        "inappropriate_photos" => "Inappropriate photos",
        "married" => "Still married",
        "underage" => "Under 18",
        "other" => "Other",
        "auto_investment" => "Automatic flag: investment talk",
        "auto_escort" => "Automatic flag: escort talk",
        "auto_money_request" => "Automatic flag: money request",
        "no_action" => "No action needed",
        "warned" => "Warned the member",
        "content_removed" => "Removed the message",
        "verification_revoked" => "Revoked the badge (re-review)",
        "suspended" => "Suspended the account",
        _ => code,
    };

    public static string Rupees(long paise) => $"₹{paise / 100m:0.00}";

    public static string Error(string code) => code switch
    {
        "invalid_state" => "That step isn't possible now (someone may have changed the case). Reload and check.",
        "conflict" => "Someone else changed this case at the same time. Reload it.",
        "invalid_reason" => "Choose a reason.",
        "validation_failed" => "Write a message for the member.",
        "staff_forbidden" => "Your role can't do this.",
        "refund_failed" => "Razorpay refused the refund. Nothing was recorded; check the Razorpay dashboard.",
        _ => "That didn't work. Try again.",
    };
}

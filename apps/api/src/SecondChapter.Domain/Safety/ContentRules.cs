using System.Text.RegularExpressions;

namespace SecondChapter.Domain.Safety;

/// <summary>
/// Automatic checks for member text (profile line, early chat). Contact details and payment handles are kept
/// off the platform until members choose to share them through the Reveal Ladder (rung 3).
/// </summary>
public static partial class ContentRules
{
    // UPI ids look like name@bank (okaxis, ybl, paytm, upi, ...). Emails are caught separately.
    [GeneratedRegex(@"\b[\w.\-]{2,}@(ok\w+|ybl|ibl|axl|paytm|upi|apl|icici|sbi|hdfcbank|kotak|yesbank|airtel|jio)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Upi();

    [GeneratedRegex(@"[\w.+\-]+@[\w\-]+\.[A-Za-z]{2,}")]
    private static partial Regex Email();

    [GeneratedRegex(@"(?<!\d)(?:\+?91[\s\-]?|0)?[6-9](?:[\s\-]?\d){9}(?!\d)")]
    private static partial Regex Phone();

    [GeneratedRegex(@"(https?://|www\.|\b[\w\-]+\.(com|in|net|org|me|ly|io|app)\b|t\.me/|wa\.me/)", RegexOptions.IgnoreCase)]
    private static partial Regex Link();

    [GeneratedRegex(@"(telegram|insta(gram)?|snapchat|whats\s?app|signal app|\bfb\b|facebook)|(^|\s)@[A-Za-z0-9_.]{3,}", RegexOptions.IgnoreCase)]
    private static partial Regex Handle();

    [GeneratedRegex(@"\b(ifsc|account\s*(no|number)|a/?c\s*no|bank\s*details|[A-Z]{4}0[A-Z0-9]{6})\b", RegexOptions.IgnoreCase)]
    private static partial Regex Bank();

    [GeneratedRegex(@"\b(send|transfer|need|lend|borrow|loan|pay)\b.{0,30}\b(money|rs\.?|rupees|₹|inr|amount|cash|\d{3,})|\b(google\s?pay|gpay|phonepe|paytm)\b", RegexOptions.IgnoreCase)]
    private static partial Regex MoneyRequest();

    [GeneratedRegex(@"\b(invest(ment)?|crypto|bitcoin|forex|trading|double your|guaranteed returns?|stock tips?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Investment();

    [GeneratedRegex(@"\b(escort|call\s?girl|massage service|hourly rate|full night)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Escort();

    /// <summary>Profile text: returns a reason code when it contains contact or payment details, else null.</summary>
    public static string? Check(string text) =>
        Upi().IsMatch(text) || Email().IsMatch(text) || Phone().IsMatch(text) || Link().IsMatch(text) || Handle().IsMatch(text) || Bank().IsMatch(text)
            ? "contact_details"
            : null;

    /// <summary>Chat (FR-60). Block = not delivered, the sender is told why; Flag = delivered with a safety warning and queued for review.</summary>
    public static ChatVerdict CheckChat(string text, bool earlyChat)
    {
        if (earlyChat)
        {
            if (MoneyRequest().IsMatch(text)) return new(ChatAction.Block, "money_request");
            if (Upi().IsMatch(text) || Bank().IsMatch(text)) return new(ChatAction.Block, "payment_details");
            if (Handle().IsMatch(text) || Link().IsMatch(text) || Phone().IsMatch(text) || Email().IsMatch(text)) return new(ChatAction.Block, "off_platform_contact");
        }
        else if (MoneyRequest().IsMatch(text) || Upi().IsMatch(text) || Bank().IsMatch(text))
        {
            return new(ChatAction.Flag, "money_request");
        }

        if (Investment().IsMatch(text)) return new(ChatAction.Flag, "investment");
        if (Escort().IsMatch(text)) return new(ChatAction.Flag, "escort");
        return new(ChatAction.Allow, null);
    }
}

public enum ChatAction { Allow, Flag, Block }

public sealed record ChatVerdict(ChatAction Action, string? Reason);

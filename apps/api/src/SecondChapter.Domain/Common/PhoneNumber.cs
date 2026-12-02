namespace SecondChapter.Domain.Common;

/// <summary>
/// An Indian mobile number in E.164 form (+91 followed by 10 digits starting 6-9).
/// Launch is India-only; accepting only +91 also blocks international SMS pumping.
/// Never log the value.
/// </summary>
public readonly record struct PhoneNumber
{
    public string E164 { get; }

    private PhoneNumber(string e164) => E164 = e164;

    /// <summary>Accepts 98765 43210, 098765-43210, 919876543210, +91 98765 43210 and similar.</summary>
    public static bool TryParse(string? input, out PhoneNumber phone)
    {
        phone = default;
        if (string.IsNullOrWhiteSpace(input) || input.Length > 25)
        {
            return false;
        }

        var hasPlus = input.TrimStart().StartsWith('+');
        Span<char> digits = stackalloc char[25];
        var n = 0;
        foreach (var c in input)
        {
            if (char.IsAsciiDigit(c))
            {
                digits[n++] = c;
            }
            else if (c is not (' ' or '-' or '(' or ')' or '+' or '.'))
            {
                return false;
            }
        }

        var d = digits[..n];
        if (d.Length == 12 && d.StartsWith("91"))
        {
            d = d[2..];
        }
        else if (d.Length == 11 && d[0] == '0' && !hasPlus)
        {
            d = d[1..];
        }
        else if (d.Length != 10 || hasPlus)
        {
            return false;
        }

        if (d[0] is < '6' or > '9')
        {
            return false;
        }

        phone = new PhoneNumber("+91" + new string(d));
        return true;
    }

    /// <summary>For display to staff: +91 98765 43210.</summary>
    public string Formatted => $"{E164[..3]} {E164[3..8]} {E164[8..]}";

    /// <summary>Last digits only, for user-facing confirmations ("code sent to ••••3210").</summary>
    public string Masked => "••••" + E164[^4..];

    public override string ToString() => Masked; // accidental logging shows only the last four digits
}

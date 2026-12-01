using Microsoft.AspNetCore.Mvc;

namespace SecondChapter.Admin.Security;

public static class TotpCode
{
    /// <summary>Accepts "123 456" or "123-456" as typed or pasted.</summary>
    public static string Normalize(string? code) =>
        new((code ?? string.Empty).Where(char.IsAsciiDigit).ToArray());
}

public static class SafeReturnUrl
{
    /// <summary>Only same-site relative paths; anything else goes to the console home.</summary>
    public static string Resolve(string? returnUrl, IUrlHelper url) =>
        !string.IsNullOrEmpty(returnUrl) && url.IsLocalUrl(returnUrl) && !returnUrl.StartsWith("/account/", StringComparison.OrdinalIgnoreCase)
            ? returnUrl
            : "/";
}

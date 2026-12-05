using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace SecondChapter.Api.Common;

/// <summary>
/// M8 "rate limits everywhere": per-member limits on actions that others feel (spam dies fast) or that cost
/// money or storage. Partitioned by member id (never stored). Values from RateLimits:{name}.
/// </summary>
public static class MemberRateLimits
{
    public const string ChatSend = "member-chat-send";
    public const string Likes = "member-likes";
    public const string Reports = "member-reports";
    public const string Support = "member-support";
    public const string Uploads = "member-uploads";
    public const string Checkout = "member-checkout";

    /// <summary>The live count on the filter sheet: a number only, but narrow filters could be used to probe who
    /// exists, so it is limited per member.</summary>
    public const string FilterPreview = "member-filter-preview";

    private static readonly (string Name, int Permit, TimeSpan Window)[] Defaults =
    [
        (ChatSend, 30, TimeSpan.FromMinutes(1)),
        (Likes, 100, TimeSpan.FromHours(1)),
        (Reports, 20, TimeSpan.FromDays(1)),
        (Support, 30, TimeSpan.FromDays(1)),
        (Uploads, 30, TimeSpan.FromHours(1)),
        (Checkout, 10, TimeSpan.FromMinutes(10)),
        (FilterPreview, 60, TimeSpan.FromMinutes(10)),
    ];

    public static void AddMemberPolicies(this RateLimiterOptions o, IConfiguration config)
    {
        foreach (var (name, permit, window) in Defaults)
        {
            var limit = config.GetValue($"RateLimits:{name}", permit);
            o.AddPolicy(name, http => RateLimitPartition.GetFixedWindowLimiter(
                http.User.FindFirst("sub")?.Value ?? "ip:" + http.Connection.RemoteIpAddress,
                _ => new FixedWindowRateLimiterOptions { PermitLimit = limit, Window = window, QueueLimit = 0 }));
        }
    }
}

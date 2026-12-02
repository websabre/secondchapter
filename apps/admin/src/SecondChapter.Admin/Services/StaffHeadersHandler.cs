using System.Security.Claims;

namespace SecondChapter.Admin.Services;

/// <summary>
/// Tells the API which staff member is acting and from which IP, on every admin call. The API re-checks the
/// staff member's roles and lockout in the database and writes the audit record with this IP.
/// Admin pages that call the API are server-rendered, so the HTTP context is always the staff request.
/// </summary>
public sealed class StaffHeadersHandler(IHttpContextAccessor http) : DelegatingHandler
{
    public const string IdHeader = "X-Staff-Id";
    public const string IpHeader = "X-Staff-Ip";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var context = http.HttpContext;
        var staffId = context?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrEmpty(staffId))
        {
            request.Headers.Remove(IdHeader);
            request.Headers.Add(IdHeader, staffId);
        }

        var ip = context?.Connection.RemoteIpAddress?.ToString();
        if (!string.IsNullOrEmpty(ip))
        {
            request.Headers.Remove(IpHeader);
            request.Headers.Add(IpHeader, ip);
        }

        return base.SendAsync(request, cancellationToken);
    }
}

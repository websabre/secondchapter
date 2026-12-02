using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Common;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Admin;

/// <summary>The staff member an admin call is made for, re-checked against the database on every call.</summary>
public sealed record StaffActor(Guid Id, IReadOnlySet<string> Roles, string? Ip)
{
    public const string IdHeader = "X-Staff-Id";
    public const string IpHeader = "X-Staff-Ip";

    public string AuditName => $"staff:{Id}";

    public static StaffActor From(HttpContext context) =>
        context.Items[typeof(StaffActor)] as StaffActor
        ?? throw new InvalidOperationException("RequireStaff filter did not run for this endpoint.");
}

/// <summary>
/// Defence in depth behind the internal port and key: the admin console says which staff member is acting,
/// and the API checks that the account exists, is not locked out, and holds one of the allowed roles.
/// </summary>
public sealed class RequireStaffFilter(IReadOnlyCollection<string> allowedRoles) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (!Guid.TryParse(http.Request.Headers[StaffActor.IdHeader], out var staffId))
        {
            return Forbidden();
        }

        var db = http.RequestServices.GetRequiredService<AppDbContext>();
        var clock = http.RequestServices.GetRequiredService<TimeProvider>();
        var staff = await db.Users.AsNoTracking()
            .Where(u => u.Id == staffId)
            .Select(u => new
            {
                u.LockoutEnd,
                Roles = db.UserRoles.Where(r => r.UserId == u.Id)
                    .Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name!).ToList(),
            })
            .SingleOrDefaultAsync(http.RequestAborted);

        if (staff is null || staff.LockoutEnd > clock.GetUtcNow() || !staff.Roles.Any(allowedRoles.Contains))
        {
            return Forbidden();
        }

        var ip = http.Request.Headers[StaffActor.IpHeader].ToString();
        http.Items[typeof(StaffActor)] = new StaffActor(staffId, staff.Roles.ToHashSet(), ip.Length > 0 ? ip : null);
        return await next(context);
    }

    private static IResult Forbidden() =>
        ApiErrors.Problem(StatusCodes.Status403Forbidden, ApiErrors.StaffForbidden, "Staff member not allowed.");
}

public static class StaffFilterExtensions
{
    public static TBuilder RequireStaff<TBuilder>(this TBuilder builder, params string[] roles)
        where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilterFactory((_, next) =>
        {
            var filter = new RequireStaffFilter(roles);
            return ctx => filter.InvokeAsync(ctx, next);
        });
}

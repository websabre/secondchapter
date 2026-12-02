using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Common;
using SecondChapter.Domain.Members;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Auth;

/// <summary>The signed-in member for this request, loaded by <see cref="ActiveMemberFilter"/>.</summary>
public static class CurrentMember
{
    public static Member From(HttpContext http) =>
        http.Items[typeof(Member)] as Member ?? throw new InvalidOperationException("ActiveMemberFilter did not run.");
}

/// <summary>
/// Every member endpoint: the JWT must be valid (authorization policy) and the account must still be able to
/// sign in (not pending deletion). Also records last-active time, at most once an hour.
/// </summary>
public sealed class ActiveMemberFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        if (!Guid.TryParse(http.User.FindFirstValue("sub") ?? http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            return Inactive();
        }

        var db = http.RequestServices.GetRequiredService<AppDbContext>();
        var member = await db.Members.SingleOrDefaultAsync(m => m.Id == id, http.RequestAborted);
        if (member is null || !member.CanSignIn)
        {
            return Inactive();
        }

        var before = member.LastActiveAt;
        member.Touch(http.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow());
        if (member.LastActiveAt != before)
        {
            await db.SaveChangesAsync(http.RequestAborted);
        }

        http.Items[typeof(Member)] = member;
        return await next(context);
    }

    private static IResult Inactive() =>
        ApiErrors.Problem(StatusCodes.Status401Unauthorized, ApiErrors.AccountInactive, "Please sign in again.");
}

public static class MemberAuthExtensions
{
    public const string Policy = "member";

    public static RouteGroupBuilder RequireMember(this RouteGroupBuilder group) =>
        (RouteGroupBuilder)group.RequireAuthorization(Policy).AddEndpointFilter<ActiveMemberFilter>();
}

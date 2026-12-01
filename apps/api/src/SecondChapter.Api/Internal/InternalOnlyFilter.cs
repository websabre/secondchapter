using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace SecondChapter.Api.Internal;

/// <summary>
/// Guards /admin endpoints. Checks the port the connection actually arrived on (not the Host header,
/// which a client controls) and then the shared internal key.
/// </summary>
public sealed class InternalOnlyFilter(IOptions<InternalApiOptions> options) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var decision = Evaluate(options.Value, context.HttpContext.Connection.LocalPort,
            context.HttpContext.Request.Headers[InternalApiOptions.KeyHeader].ToString());

        return decision switch
        {
            InternalAccess.Allowed => await next(context),
            InternalAccess.WrongPort => Results.NotFound(), // do not reveal the endpoint exists
            InternalAccess.NotConfigured => Results.StatusCode(StatusCodes.Status503ServiceUnavailable),
            _ => Results.Unauthorized(),
        };
    }

    public static InternalAccess Evaluate(InternalApiOptions options, int localPort, string? presentedKey)
    {
        if (localPort != options.Port)
        {
            return InternalAccess.WrongPort;
        }

        if (string.IsNullOrEmpty(options.Key))
        {
            return InternalAccess.NotConfigured;
        }

        if (string.IsNullOrEmpty(presentedKey))
        {
            return InternalAccess.BadKey;
        }

        var expected = SHA256.HashData(Encoding.UTF8.GetBytes(options.Key));
        var actual = SHA256.HashData(Encoding.UTF8.GetBytes(presentedKey));
        return CryptographicOperations.FixedTimeEquals(expected, actual) ? InternalAccess.Allowed : InternalAccess.BadKey;
    }
}

public enum InternalAccess
{
    Allowed,
    WrongPort,
    NotConfigured,
    BadKey,
}

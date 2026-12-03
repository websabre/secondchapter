using SecondChapter.Domain.Ops;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Admin;
using SecondChapter.Api.Common;
using SecondChapter.Application.Abstractions;
using SecondChapter.Application.Consent;
using SecondChapter.Application.Staff;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Common;
using SecondChapter.Domain.Waitlist;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Waitlist;

public static class WaitlistEndpoints
{
    public const string ConsentPurpose = "waitlist";
    public const string RateLimitPolicy = "waitlist";
    public const string CorsPolicy = "public-site";

    public static IEndpointRouteBuilder MapWaitlistEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/v1/waitlist", JoinAsync)
            .WithTags("Waitlist")
            .WithName("JoinWaitlist")
            .WithSummary("Join the Phase 0 waitlist from the promo site. Captcha-protected and rate-limited.")
            .RequireRateLimiting(RateLimitPolicy)
            .RequireCors(CorsPolicy)
            .Produces<WaitlistReceived>(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        var admin = app.MapGroup("/admin/v1/waitlist")
            .AddEndpointFilter<Internal.InternalOnlyFilter>()
            .RequireStaff(StaffRoles.Support, StaffRoles.Admin)
            .ExcludeFromDescription();
        admin.MapGet("/", ListAsync);
        admin.MapGet("/export", ExportAsync);

        return app;
    }

    // ---- Public ------------------------------------------------------------------------------------

    public sealed record JoinWaitlistRequest(
        string? Name, string? Phone, string? City, string? Language, bool Consent, int ConsentVersion, string? CaptchaToken);

    public sealed record WaitlistReceived(string Status);

    private static async Task<IResult> JoinAsync(
        JoinWaitlistRequest request, HttpContext http, AppDbContext db, ICaptchaVerifier captcha,
        IAuditWriter audit, TimeProvider clock, ILoggerFactory loggers, IFunnel funnel, CancellationToken ct)
    {
        if (WaitlistEntry.NormalizeName(request.Name) is null)
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidName, "Enter your name (up to 80 characters).");
        }

        if (!PhoneNumber.TryParse(request.Phone, out var phone))
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidPhone, "Enter a 10-digit Indian mobile number.");
        }

        if (!TryParseCity(request.City, out var city))
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidCity, "Choose a city.");
        }

        if (!request.Consent)
        {
            return ApiErrors.BadRequest(ApiErrors.ConsentRequired, "Consent is required to join the waitlist.");
        }

        var consent = ConsentCatalog.Find(ConsentPurpose, request.ConsentVersion);
        if (consent is null)
        {
            return ApiErrors.BadRequest(ApiErrors.UnknownConsentVersion, "Please reload the page and try again.");
        }

        // The client IP goes to Cloudflare for the captcha check only; it is not stored for members.
        if (!await captcha.VerifyAsync(request.CaptchaToken, http.Connection.RemoteIpAddress?.ToString(), ct))
        {
            return ApiErrors.Problem(StatusCodes.Status403Forbidden, ApiErrors.CaptchaFailed, "Please complete the check and try again.");
        }

        var language = request.Language is "te" ? "te" : "en";

        // Same answer whether or not the number is already on the list, so the form cannot be used to
        // find out who has signed up.
        if (!await db.WaitlistEntries.AnyAsync(e => e.Phone == phone.E164, ct))
        {
            var entry = WaitlistEntry.Create(request.Name!, phone, city, language,
                consent.Purpose, consent.Version, consent.For(language), clock.GetUtcNow());
            db.WaitlistEntries.Add(entry);
            try
            {
                await db.SaveChangesAsync(ct);
                await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Anonymous, "anonymous", "waitlist.joined",
                    clock.GetUtcNow(), $"waitlist:{entry.Id}", $"city={city};consent=v{consent.Version}"), cancellationToken: ct);
                await funnel.RecordAsync(FunnelEvents.WaitlistJoined, ct);
            }
            catch (DbUpdateException)
            {
                // Lost a race with a duplicate submission: the unique index kept one entry.
                loggers.CreateLogger("Waitlist").LogInformation("Duplicate waitlist submission ignored");
            }
        }

        return TypedResults.Accepted((string?)null, new WaitlistReceived("received"));
    }

    private static bool TryParseCity(string? value, out WaitlistCity city)
    {
        city = value?.Trim().ToLowerInvariant() switch
        {
            "hyderabad" => WaitlistCity.Hyderabad,
            "visakhapatnam" => WaitlistCity.Visakhapatnam,
            "other" => WaitlistCity.Other,
            _ => 0,
        };
        return city != 0;
    }

    // ---- Admin (internal port, staff re-checked, every call audited) --------------------------------

    public sealed record WaitlistItem(
        Guid Id, string Name, string Phone, string City, string Language, int ConsentVersion, string ConsentText, DateTimeOffset CreatedAt);

    private static async Task<IResult> ListAsync(
        int? page, int? pageSize, HttpContext http, AppDbContext db, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var staff = StaffActor.From(http);
        var paging = PageRequest.From(page, pageSize);
        var query = db.WaitlistEntries.AsNoTracking().OrderByDescending(e => e.CreatedAt);
        var total = await query.CountAsync(ct);
        var rows = await query.Skip(paging.Skip).Take(paging.PageSize).ToListAsync(ct);

        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Staff, staff.AuditName, "waitlist.listed",
            clock.GetUtcNow(), "waitlist", $"page={paging.Page};rows={rows.Count}"), staff.Ip, ct);

        return TypedResults.Ok(new PagedList<WaitlistItem>(rows.Select(ToItem).ToList(), paging.Page, paging.PageSize, total));
    }

    private static async Task<IResult> ExportAsync(
        HttpContext http, AppDbContext db, IAuditWriter audit, TimeProvider clock, CancellationToken ct)
    {
        var staff = StaffActor.From(http);
        var rows = await db.WaitlistEntries.AsNoTracking().OrderBy(e => e.CreatedAt).ToListAsync(ct);

        var csv = new StringBuilder();
        csv.AppendLine("created_at_utc,name,phone,city,language,consent_version,consent_text");
        foreach (var e in rows.Select(ToItem))
        {
            csv.AppendJoin(',', new[]
            {
                e.CreatedAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture),
                e.Name, e.Phone, e.City, e.Language,
                e.ConsentVersion.ToString(System.Globalization.CultureInfo.InvariantCulture), e.ConsentText,
            }.Select(Csv.Cell)).AppendLine();
        }

        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Staff, staff.AuditName, "waitlist.exported",
            clock.GetUtcNow(), "waitlist", $"rows={rows.Count}"), staff.Ip, ct);

        // UTF-8 with BOM so spreadsheet apps show Telugu names correctly.
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        return Results.File(bytes, "text/csv; charset=utf-8", $"waitlist-{clock.GetUtcNow():yyyyMMdd-HHmm}.csv");
    }

    private static WaitlistItem ToItem(WaitlistEntry e)
    {
        PhoneNumber.TryParse(e.Phone, out var phone);
        return new WaitlistItem(e.Id, e.Name, phone.Formatted, e.City.ToString(), e.Language, e.ConsentVersion, e.ConsentText, e.CreatedAt);
    }
}

/// <summary>RFC 4180 cells, with spreadsheet formula injection neutralised.</summary>
public static class Csv
{
    public static string Cell(string? value)
    {
        var v = value ?? string.Empty;
        if (v.Length > 0 && v[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            v = "'" + v; // shown as text, never evaluated as a formula
        }

        return v.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? "\"" + v.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : v;
    }
}

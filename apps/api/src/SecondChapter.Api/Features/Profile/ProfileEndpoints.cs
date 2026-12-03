using Microsoft.EntityFrameworkCore;
using SecondChapter.Api.Common;
using SecondChapter.Api.Features.Auth;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Auditing;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Profiles;
using SecondChapter.Infrastructure.Persistence;
using SecondChapter.Infrastructure.Profiles;
using SecondChapter.Infrastructure.Verification;

namespace SecondChapter.Api.Features.Profile;

/// <summary>FR-20 and FR-61, member side: details, Chapter Card with per-field rungs, photos, moderation outcomes.</summary>
public static class ProfileEndpoints
{
    public static IEndpointRouteBuilder MapProfileEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/v1/cities", () => TypedResults.Ok(Cities.All.Select(c => new { c.Code, c.Name, c.State })))
            .WithTags("Profile").WithName("ListCities");

        var g = app.MapGroup("/v1/me/profile").WithTags("Profile").RequireMember();
        g.MapGet("/", GetAsync).WithName("GetMyProfile").Produces<MyProfile>();
        g.MapPut("/details", SetDetailsAsync).WithName("SetProfileDetails").Produces<MyProfile>();
        g.MapPut("/chapter-card", SetCardAsync).WithName("SetChapterCard")
            .WithSummary("Required: marital status, children (and who they live with), living arrangement, relocation.").Produces<MyProfile>();
        g.MapPut("/one-line", SetOneLineAsync).WithName("SetOneLine")
            .WithSummary("Checked automatically: contact or payment details are rejected with a reason.").Produces<MyProfile>();
        g.MapPost("/one-line/appeal", AppealOneLineAsync).WithName("AppealOneLine").Produces<MyProfile>();
        g.MapPut("/visibility", SetVisibilityAsync).WithName("SetFieldRungs")
            .WithSummary("Choose the reveal rung (0-4) at which each Chapter Card field becomes visible.").Produces<MyProfile>();
        g.MapGet("/preview", PreviewAsync).WithName("PreviewMyProfile")
            .WithSummary("What a match sees at a given open rung.").Produces<ProfileProjection.ProfileCard>();
        g.MapPost("/photos", UploadPhotoAsync).WithName("UploadPhoto").RequireRateLimiting(MemberRateLimits.Uploads).DisableAntiforgery().Accepts<IFormFile>("multipart/form-data")
            .WithSummary("JPEG or PNG up to 8 MB. Re-encoded without location data; shown after a person approves it.").Produces<MyProfile>();
        g.MapDelete("/photos/{id:guid}", DeletePhotoAsync).WithName("DeletePhoto").Produces<MyProfile>();
        g.MapPut("/photos/order", ReorderAsync).WithName("ReorderPhotos").Produces<MyProfile>();
        g.MapPost("/photos/{id:guid}/appeal", AppealPhotoAsync).WithName("AppealPhoto").Produces<MyProfile>();
        g.MapGet("/photos/{id:guid}", OwnPhotoAsync).WithName("GetMyPhoto");
        return app;
    }

    public sealed record DetailsRequest(string? FamilyName, string? City, string[]? Languages, string? Community);
    public sealed record CardRequest(string? MaritalStatus, int? Children, string? ChildrenLiveWith, string? LivingArrangement,
        string? Obligations, string? Relocation, string[]? NonNegotiables);
    public sealed record OneLineRequest(string? Text);
    public sealed record AppealRequest(string? Note);
    public sealed record OrderRequest(Guid[]? PhotoIds);

    public sealed record PhotoItem(Guid Id, int Position, string Status, string? ReasonCode);
    public sealed record OneLineState(string? Text, string? Status, string? ReasonCode);
    public sealed record MyProfile(
        string? FamilyName, string? City, string[] Languages, string? Community,
        ProfileProjection.ProfileCard FullCard, OneLineState OneLine, IReadOnlyDictionary<string, int> Rungs,
        IReadOnlyList<PhotoItem> Photos, IReadOnlyList<string> Missing, bool Complete);

    internal static async Task<ChapterCard> CardOf(Guid memberId, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var card = await db.ChapterCards.SingleOrDefaultAsync(c => c.MemberId == memberId, ct);
        if (card is null)
        {
            card = ChapterCard.Empty(memberId, clock.GetUtcNow());
            db.ChapterCards.Add(card);
        }

        return card;
    }

    private static async Task<MyProfile> View(Member m, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var card = await db.ChapterCards.AsNoTracking().SingleOrDefaultAsync(c => c.MemberId == m.Id, ct) ?? ChapterCard.Empty(m.Id, clock.GetUtcNow());
        var photos = await db.Photos.AsNoTracking().Where(p => p.MemberId == m.Id).OrderBy(p => p.Position).ToListAsync(ct);
        var verified = await db.VerificationCases.AnyAsync(c => c.MemberId == m.Id && c.Status == Domain.Verification.VerificationStatus.Approved, ct);
        var missing = card.Missing().ToList();
        if (!m.Profile.HasDetails)
        {
            missing.Insert(0, "details");
        }

        return new MyProfile(m.Profile.FamilyName, m.Profile.CityCode, m.Profile.Languages, m.Profile.Community,
            ProfileProjection.For(m, card, photos, verified, Rungs.FullCard, MemberProfile.TodayInIndia(clock.GetUtcNow())),
            new OneLineState(card.OneLine, ProfileProjection.Snake(card.OneLineStatus), card.OneLineReason),
            CardFields.All.ToDictionary(f => f, card.RungOf),
            photos.Select(p => new PhotoItem(p.Id, p.Position, ProfileProjection.Snake(p.Status)!, p.ReasonCode)).ToList(),
            missing, missing.Count == 0);
    }

    private static async Task<IResult> GetAsync(HttpContext http, AppDbContext db, TimeProvider clock, CancellationToken ct) =>
        TypedResults.Ok(await View(CurrentMember.From(http), db, clock, ct));

    private static async Task<IResult> SetDetailsAsync(DetailsRequest r, HttpContext http, AppDbContext db, TimeProvider clock,
        IAuditWriter audit, IEnumerable<IIdentityChangeListener> listeners, CancellationToken ct)
    {
        var m = CurrentMember.From(http);
        bool familyChanged;
        try
        {
            familyChanged = m.Profile.SetDetails(r.FamilyName, r.City ?? string.Empty, r.Languages ?? [], r.Community, clock.GetUtcNow());
        }
        catch (ArgumentException ex)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, ex.Message);
        }

        await db.SaveChangesAsync(ct);
        if (familyChanged)
        {
            await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{m.Id}", "member.identity.changed", clock.GetUtcNow(),
                $"member:{m.Id}", "fields=family_name"), cancellationToken: ct);
            foreach (var l in listeners)
            {
                await l.IdentityChangedAsync(m.Id, ["family_name"], ct);
            }
        }

        return TypedResults.Ok(await View(m, db, clock, ct));
    }

    private static async Task<IResult> SetCardAsync(CardRequest r, HttpContext http, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var m = CurrentMember.From(http);
        var status = ProfileProjection.Parse<MaritalStatus>(r.MaritalStatus);
        var living = ProfileProjection.Parse<LivingArrangement>(r.LivingArrangement);
        var relocation = ProfileProjection.Parse<Relocation>(r.Relocation);
        if (status is null || living is null || relocation is null || r.Children is null)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, "Answer every required question.");
        }

        var card = await CardOf(m.Id, db, clock, ct);
        try
        {
            card.Set(status.Value, r.Children.Value, ProfileProjection.Parse<ChildrenLiveWith>(r.ChildrenLiveWith), living.Value,
                ProfileProjection.Parse<MonthlyObligations>(r.Obligations), relocation.Value, r.NonNegotiables, clock.GetUtcNow());
        }
        catch (ArgumentException ex)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, ex.Message);
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await View(m, db, clock, ct));
    }

    private static async Task<IResult> SetOneLineAsync(OneLineRequest r, HttpContext http, AppDbContext db, TimeProvider clock,
        IAuditWriter audit, CancellationToken ct)
    {
        var m = CurrentMember.From(http);
        var card = await CardOf(m.Id, db, clock, ct);
        try
        {
            card.SetOneLine(r.Text, clock.GetUtcNow());
        }
        catch (ArgumentException ex)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, ex.Message);
        }

        await db.SaveChangesAsync(ct);
        if (card.OneLineStatus == ModerationStatus.Rejected)
        {
            await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.System, "system", "moderation.text.auto_rejected", clock.GetUtcNow(),
                $"member:{m.Id}", $"reason={card.OneLineReason}"), cancellationToken: ct);
        }

        return TypedResults.Ok(await View(m, db, clock, ct));
    }

    private static async Task<IResult> AppealOneLineAsync(AppealRequest r, HttpContext http, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var m = CurrentMember.From(http);
        var card = await CardOf(m.Id, db, clock, ct);
        try
        {
            card.AppealOneLine(r.Note, clock.GetUtcNow());
        }
        catch (InvalidOperationException ex)
        {
            return ApiErrors.Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, ex.Message);
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await View(m, db, clock, ct));
    }

    private static async Task<IResult> SetVisibilityAsync(Dictionary<string, int> rungs, HttpContext http, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var m = CurrentMember.From(http);
        var card = await CardOf(m.Id, db, clock, ct);
        try
        {
            foreach (var (field, rung) in rungs)
            {
                card.SetRung(field, rung, clock.GetUtcNow());
            }
        }
        catch (ArgumentException ex)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, ex.Message);
        }

        db.Entry(card).Property(c => c.Rungs).IsModified = true;
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await View(m, db, clock, ct));
    }

    private static async Task<IResult> PreviewAsync(int? rung, HttpContext http, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var m = CurrentMember.From(http);
        var card = await db.ChapterCards.AsNoTracking().SingleOrDefaultAsync(c => c.MemberId == m.Id, ct);
        var photos = await db.Photos.AsNoTracking().Where(p => p.MemberId == m.Id).ToListAsync(ct);
        var verified = await db.VerificationCases.AnyAsync(c => c.MemberId == m.Id && c.Status == Domain.Verification.VerificationStatus.Approved, ct);
        return TypedResults.Ok(ProfileProjection.For(m, card, photos, verified, Math.Clamp(rung ?? 0, 0, 4), MemberProfile.TodayInIndia(clock.GetUtcNow())));
    }

    private static async Task<IResult> UploadPhotoAsync(HttpContext http, AppDbContext db, TimeProvider clock, IServiceProvider services,
        VerificationAvailability storage, IAuditWriter audit, CancellationToken ct)
    {
        var m = CurrentMember.From(http);
        var store = services.GetService<IDocumentStore>();
        if (store is null)
        {
            return ApiErrors.Problem(StatusCodes.Status503ServiceUnavailable, ApiErrors.VerificationUnavailable, "Photo storage is not available yet.");
        }

        if (await db.Photos.CountAsync(p => p.MemberId == m.Id, ct) >= Photo.MaxPerMember)
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, $"You can have up to {Photo.MaxPerMember} photos.");
        }

        var file = http.Request.HasFormContentType ? (await http.Request.ReadFormAsync(ct)).Files.GetFile("file") : null;
        if (file is null || file.Length is <= 0 or > Photo.MaxBytes)
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidDocument, "Choose a photo (JPEG or PNG) up to 8 MB.");
        }

        byte[] bytes;
        using (var buffer = new MemoryStream((int)file.Length))
        {
            await file.CopyToAsync(buffer, ct);
            bytes = buffer.ToArray();
        }

        var processed = PhotoProcessor.Process(bytes);
        if (processed is null)
        {
            return ApiErrors.BadRequest(ApiErrors.InvalidDocument, "That doesn't look like a photo, or it is too small.");
        }

        var position = (await db.Photos.Where(p => p.MemberId == m.Id).MaxAsync(p => (int?)p.Position, ct) ?? -1) + 1;
        var photo = Photo.Create(m.Id, position, clock.GetUtcNow());
        await store.PutAsync(photo.ClearKey, processed.Clear, "image/jpeg", ct);
        await store.PutAsync(photo.BlurredKey, processed.Blurred, "image/jpeg", ct);
        db.Photos.Add(photo);
        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{m.Id}", "photo.uploaded", clock.GetUtcNow(), $"photo:{photo.Id}"),
            cancellationToken: ct);
        return TypedResults.Ok(await View(m, db, clock, ct));
    }

    private static async Task<IResult> DeletePhotoAsync(Guid id, HttpContext http, AppDbContext db, TimeProvider clock, IServiceProvider services,
        IAuditWriter audit, CancellationToken ct)
    {
        var m = CurrentMember.From(http);
        var photo = await db.Photos.SingleOrDefaultAsync(p => p.Id == id && p.MemberId == m.Id, ct);
        if (photo is null)
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        var store = services.GetRequiredService<IDocumentStore>();
        await PhotoStorage.DeleteVerifiedAsync(store, photo.ClearKey, ct);
        await PhotoStorage.DeleteVerifiedAsync(store, photo.BlurredKey, ct);
        db.Photos.Remove(photo);
        var rest = await db.Photos.Where(p => p.MemberId == m.Id && p.Id != id).OrderBy(p => p.Position).ToListAsync(ct);
        for (var i = 0; i < rest.Count; i++)
        {
            rest[i].MoveTo(i);
        }

        await db.SaveChangesAsync(ct);
        await audit.AppendAsync(AuditLogEntry.Create(AuditActorType.Member, $"member:{m.Id}", "photo.deleted", clock.GetUtcNow(), $"photo:{id}", "verified=true"),
            cancellationToken: ct);
        return TypedResults.Ok(await View(m, db, clock, ct));
    }

    private static async Task<IResult> ReorderAsync(OrderRequest r, HttpContext http, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var m = CurrentMember.From(http);
        var photos = await db.Photos.Where(p => p.MemberId == m.Id).ToListAsync(ct);
        var ids = r.PhotoIds ?? [];
        if (ids.Length != photos.Count || ids.Distinct().Count() != ids.Length || ids.Any(i => photos.All(p => p.Id != i)))
        {
            return ApiErrors.BadRequest(ApiErrors.Validation, "Send every photo id once.");
        }

        for (var i = 0; i < ids.Length; i++)
        {
            photos.Single(p => p.Id == ids[i]).MoveTo(i);
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await View(m, db, clock, ct));
    }

    private static async Task<IResult> AppealPhotoAsync(Guid id, AppealRequest r, HttpContext http, AppDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var m = CurrentMember.From(http);
        var photo = await db.Photos.SingleOrDefaultAsync(p => p.Id == id && p.MemberId == m.Id, ct);
        if (photo is null)
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        try
        {
            photo.Appeal(r.Note);
        }
        catch (InvalidOperationException ex)
        {
            return ApiErrors.Problem(StatusCodes.Status409Conflict, ApiErrors.InvalidState, ex.Message);
        }

        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(await View(m, db, clock, ct));
    }

    private static async Task<IResult> OwnPhotoAsync(Guid id, string? variant, HttpContext http, AppDbContext db, IServiceProvider services, CancellationToken ct)
    {
        var m = CurrentMember.From(http);
        var photo = await db.Photos.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id && p.MemberId == m.Id, ct);
        return photo is null
            ? ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.")
            : await PhotoFile(services, variant == "blurred" ? photo.BlurredKey : photo.ClearKey, http, ct);
    }

    internal static async Task<IResult> PhotoFile(IServiceProvider services, string key, HttpContext http, CancellationToken ct)
    {
        var bytes = await services.GetRequiredService<IDocumentStore>().GetAsync(key, ct);
        if (bytes is null)
        {
            return ApiErrors.Problem(StatusCodes.Status404NotFound, ApiErrors.NotFound, "Not found.");
        }

        http.Response.Headers.CacheControl = "private, no-store";
        return Results.File(bytes, "image/jpeg");
    }
}

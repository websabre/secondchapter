using Microsoft.EntityFrameworkCore;
using SecondChapter.Application.Abstractions;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Infrastructure.Profiles;

/// <summary>Account deletion: removes every photo (clear and blurred) from storage and checks it is gone.</summary>
internal sealed class PhotoMemberEraser(AppDbContext db, IDocumentStore store) : IMemberDataEraser
{
    public async Task EraseAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var photos = await db.Photos.Where(p => p.MemberId == memberId).ToListAsync(cancellationToken);
        foreach (var key in photos.SelectMany(p => new[] { p.ClearKey, p.BlurredKey }))
        {
            await PhotoStorage.DeleteVerifiedAsync(store, key, cancellationToken);
        }
    }
}

public static class PhotoStorage
{
    public static async Task DeleteVerifiedAsync(IDocumentStore store, string key, CancellationToken ct)
    {
        await store.DeleteAsync(key, ct);
        if (await store.ExistsAsync(key, ct))
        {
            throw new InvalidOperationException("Photo still exists in storage after delete.");
        }
    }
}

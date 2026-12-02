using System.Collections.Concurrent;
using SecondChapter.Application.Abstractions;

namespace SecondChapter.Infrastructure.Verification;

/// <summary>
/// Stand-in until an ID/selfie-liveness provider is chosen. The app's test screen sends the outcome it wants
/// ("pass" or "fail"). Refused in Production at startup.
/// </summary>
public sealed class FakeIdentityCheckProvider : IIdentityCheckProvider
{
    private readonly ConcurrentDictionary<string, Guid> _sessions = new();

    public string Name => "fake";

    public Task<string> StartSessionAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        var id = "fake_" + Guid.NewGuid().ToString("N");
        _sessions[id] = memberId;
        return Task.FromResult(id);
    }

    public Task<IdentityCheckOutcome> GetResultAsync(string sessionId, string? fakeOutcome, CancellationToken cancellationToken = default) =>
        Task.FromResult(!_sessions.TryRemove(sessionId, out _)
            ? IdentityCheckOutcome.Failed
            : fakeOutcome == "fail" ? IdentityCheckOutcome.Failed : IdentityCheckOutcome.Passed);
}

/// <summary>No OCR provider yet: reviewers read the document themselves.</summary>
public sealed class NoDocumentOcr : IDocumentOcr
{
    public Task<IReadOnlyList<OcrHint>> ReadAsync(byte[] document, string contentType, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<OcrHint>>([]);
}

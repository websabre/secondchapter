namespace SecondChapter.Application.Abstractions;

/// <summary>
/// Private object storage for verification documents. Callers pass plaintext; implementations store only
/// ciphertext (envelope encryption) and never log content.
/// </summary>
public interface IDocumentStore
{
    Task PutAsync(string key, byte[] plaintext, string contentType, CancellationToken cancellationToken = default);
    Task<byte[]?> GetAsync(string key, CancellationToken cancellationToken = default);
    Task DeleteAsync(string key, CancellationToken cancellationToken = default);
    Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>Object keys under a prefix last modified before the cutoff (orphan sweep).</summary>
    Task<IReadOnlyList<string>> ListOlderThanAsync(string prefix, DateTimeOffset cutoff, CancellationToken cancellationToken = default);
}

public enum IdentityCheckOutcome
{
    Pending,
    Passed,
    Failed,
}

/// <summary>
/// ID check and selfie liveness (FR-10). The app runs the provider's capture SDK; the server only starts a
/// session and asks the provider for the result. TODO(owner): provider not chosen (docs/open-questions.md).
/// </summary>
public interface IIdentityCheckProvider
{
    string Name { get; }
    Task<string> StartSessionAsync(Guid memberId, CancellationToken cancellationToken = default);

    /// <param name="fakeOutcome">Honoured only by the fake provider (development/staging tests).</param>
    Task<IdentityCheckOutcome> GetResultAsync(string sessionId, string? fakeOutcome, CancellationToken cancellationToken = default);
}

public sealed record OcrHint(string Label, string Value);

/// <summary>
/// OCR assist for reviewers: names and dates read from a document. Computed on demand for the reviewer's
/// screen; never stored, logged or sent to an LLM. A human always decides.
/// TODO(owner): provider not chosen (self-hosted Tesseract keeps data in India; a cloud service may not).
/// </summary>
public interface IDocumentOcr
{
    Task<IReadOnlyList<OcrHint>> ReadAsync(byte[] document, string contentType, CancellationToken cancellationToken = default);
}

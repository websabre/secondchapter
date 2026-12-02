namespace SecondChapter.Application.Abstractions;

/// <summary>
/// Told when a member changes identity data (name, gender, date of birth) after first setting it.
/// Verification (M3) uses this to send a verified member back to review.
/// </summary>
public interface IIdentityChangeListener
{
    Task IdentityChangedAsync(Guid memberId, IReadOnlyList<string> changedFields, CancellationToken cancellationToken);
}

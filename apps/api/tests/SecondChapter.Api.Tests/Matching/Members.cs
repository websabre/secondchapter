using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Domain.Common;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Profiles;
using SecondChapter.Domain.Verification;
using SecondChapter.Infrastructure.Auth;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Tests.Matching;

/// <summary>Builds members straight through the domain: verified, complete card, chosen city, age and gender.</summary>
public sealed class Members(WebApplicationFactory<Program> factory)
{
    private static int _seq;

    public sealed record TestMember(Guid Id, string Name, HttpClient Http);

    public async Task<TestMember> CreateAsync(string city, int age, Gender gender, bool verified = true, int children = 0,
        string[]? languages = null, int lastActiveDaysAgo = 0, string? community = null)
    {
        var now = DateTimeOffset.UtcNow;
        PhoneNumber.TryParse("8" + (Interlocked.Increment(ref _seq) + Random.Shared.Next(100_000_000, 900_000_000)).ToString("D9"), out var phone);
        var name = $"{city}-{age}-{gender}-{Guid.NewGuid().ToString("N")[..4]}";
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var m = Member.Create(phone, "en", now);
        var today = MemberProfile.TodayInIndia(now);
        m.Profile.SetIdentity(name, gender, today.AddYears(-age).AddDays(-10), today, now);
        m.Profile.SetDetails("Family", city, languages ?? ["te"], community, now);
        db.Members.Add(m);
        var card = ChapterCard.Empty(m.Id, now);
        card.Set(MaritalStatus.Divorced, children, children > 0 ? ChildrenLiveWith.WithMe : null, LivingArrangement.Alone,
            MonthlyObligations.Under10k, Relocation.WithinState, ["no_smoking"], now);
        card.SetOneLine("Loves music and cooking.", now);
        db.ChapterCards.Add(card);
        if (verified)
        {
            var c = VerificationCase.Start(m.Id, MaritalClaim.Divorced, now);
            c.StartIdentityCheck("s", now);
            c.RecordIdentityResult(true, now);
            c.AddDocument(VerificationDocument.Create(c.Id, DocumentKinds.Decree, "application/pdf", 100, now), now);
            c.Submit(now);
            var reviewer = Guid.NewGuid();
            c.StartReview(reviewer, now);
            c.Approve(reviewer, now);
            db.VerificationCases.Add(c);
        }

        await db.SaveChangesAsync();
        if (lastActiveDaysAgo > 0)
        {
            await SetLastActiveAsync(m.Id, lastActiveDaysAgo);
        }

        var tokens = await scope.ServiceProvider.GetRequiredService<TokenService>().IssueAsync(m, Guid.NewGuid().ToString());
        var http = factory.CreateClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return new TestMember(m.Id, name, http);
    }

    /// <summary>Moves last-active into the past. Note: any authenticated call by that member refreshes it.</summary>
    public async Task SetLastActiveAsync(Guid id, int daysAgo)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Members.Where(x => x.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.LastActiveAt, DateTimeOffset.UtcNow.AddDays(-daysAgo)));
    }
}

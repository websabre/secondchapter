using SecondChapter.Domain.Common;
using SecondChapter.Domain.Matching;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Profiles;
using SecondChapter.Domain.Verification;
using SecondChapter.Infrastructure.Auth;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Dev;

/// <summary>
/// `dotnet SecondChapter.Api.dll seed-load &lt;members&gt; &lt;tokens-file&gt;`: creates verified members with complete cards
/// in the two launch cities, matches half of them in pairs, and writes "memberId,accessToken" lines for the load test.
/// Refused outside Development: it creates fake people and tokens.
/// </summary>
public static class LoadSeed
{
    private static readonly string[] Cities = ["hyderabad", "visakhapatnam"];

    public static async Task<int> RunAsync(IServiceProvider services, IHostEnvironment env, int count, string outPath, ILogger logger)
    {
        if (!env.IsDevelopment())
        {
            logger.LogError("seed-load runs only in Development");
            return 1;
        }

        var now = DateTimeOffset.UtcNow;
        var today = MemberProfile.TodayInIndia(now);
        var created = new List<Member>();
        for (var batch = 0; batch < count; batch += 250)
        {
            await using var scope = services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            for (var i = batch; i < Math.Min(count, batch + 250); i++)
            {
                PhoneNumber.TryParse("6" + Random.Shared.Next(100_000_000, 999_999_999).ToString("D9"), out var phone);
                var m = Member.Create(phone, i % 3 == 0 ? "te" : "en", now);
                var gender = i % 2 == 0 ? Gender.Woman : Gender.Man;
                m.Profile.SetIdentity($"Load {i}", gender, today.AddYears(-(30 + i % 25)).AddDays(-(i % 300)), today, now);
                m.Profile.SetDetails("Test", Cities[i / 2 % 2], ["te", "en"], null, now);
                db.Members.Add(m);
                var card = ChapterCard.Empty(m.Id, now);
                card.Set(i % 4 == 0 ? MaritalStatus.Widowed : MaritalStatus.Divorced, i % 3, i % 3 > 0 ? ChildrenLiveWith.WithMe : null,
                    LivingArrangement.Alone, MonthlyObligations.Under10k, Relocation.WithinState, ["no_smoking"], now);
                card.SetOneLine("Load test member.", now);
                db.ChapterCards.Add(card);
                var c = VerificationCase.Start(m.Id, MaritalClaim.Divorced, now);
                c.StartIdentityCheck("load", now);
                c.RecordIdentityResult(true, now);
                c.AddDocument(VerificationDocument.Create(c.Id, DocumentKinds.Decree, "application/pdf", 100, now), now);
                c.Submit(now);
                var reviewer = Guid.NewGuid();
                c.StartReview(reviewer, now);
                c.Approve(reviewer, now);
                db.VerificationCases.Add(c);
                created.Add(m);
            }

            await db.SaveChangesAsync();
        }

        await using (var scope = services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            for (var i = 0; i + 1 < created.Count / 2; i += 2)
            {
                db.Matches.Add(Match.Create(created[i].Id, created[i + 1].Id, now)); // woman i with man i+1, same city
            }

            await db.SaveChangesAsync();
        }

        await using (var scope = services.CreateAsyncScope())
        {
            var tokens = scope.ServiceProvider.GetRequiredService<TokenService>();
            await using var file = File.CreateText(outPath);
            foreach (var m in created)
            {
                var pair = await tokens.IssueAsync(m, "load-" + m.Id.ToString("N")[..8]);
                await file.WriteLineAsync($"{m.Id},{pair.AccessToken}");
            }
        }

        logger.LogInformation("Seeded {Count} members; tokens in {Path}", created.Count, outPath);
        return 0;
    }
}

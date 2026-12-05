using Microsoft.EntityFrameworkCore;
using SecondChapter.Application.Consent;
using SecondChapter.Domain.Common;
using SecondChapter.Domain.Matching;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Messaging;
using SecondChapter.Domain.Profiles;
using SecondChapter.Domain.Verification;
using SecondChapter.Infrastructure.Messaging;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Features.Dev;

/// <summary>
/// `dotnet SecondChapter.Api.dll seed-demo`: four ready-to-use demo members in Hyderabad, so the app can be tried by hand.
/// They sign in with the Development-only demo code (`Otp:DemoCode`, 123456). Safe to run again: existing demo numbers
/// are left as they are. Refused outside Development: it creates fake people.
/// <list type="bullet">
/// <item>9000000001 Lakshmi (woman, widowed): matched with Ravi, with a short chat. Sees Suresh in her suggestions.</item>
/// <item>9000000002 Ravi (man, divorced): matched with Lakshmi; has a like waiting from Anitha.</item>
/// <item>9000000003 Anitha (woman, divorced): has liked Ravi. Sees Suresh in her suggestions.</item>
/// <item>9000000004 Suresh (man, widowed): no connections yet. Sees Lakshmi and Anitha.</item>
/// <item>9000000005 is not created: use it to try sign-up, consent, the Chapter Card and verification from scratch.</item>
/// </list>
/// </summary>
public static class DemoSeed
{
    public sealed record DemoPerson(string Phone, string Name, Gender Gender, int Age, MaritalClaim Claim, string Language, int Children, string OneLine);

    public static readonly DemoPerson[] People =
    [
        new("9000000001", "Lakshmi", Gender.Woman, 46, MaritalClaim.Widowed, "te", 1, "Retired teacher. Morning walks, Carnatic music and my garden."),
        new("9000000002", "Ravi", Gender.Man, 49, MaritalClaim.Divorced, "en", 0, "Bank officer. I cook on Sundays and read in the evenings."),
        new("9000000003", "Anitha", Gender.Woman, 41, MaritalClaim.Divorced, "te", 2, "Pharmacist and mother of two. Family comes first."),
        new("9000000004", "Suresh", Gender.Man, 44, MaritalClaim.Widowed, "en", 1, "Civil engineer. Quiet, honest, fond of old Telugu films."),
    ];

    public const string FreshSignUpPhone = "9000000005";

    public static async Task<int> RunAsync(IServiceProvider services, IHostEnvironment env, ILogger logger)
    {
        if (!env.IsDevelopment())
        {
            logger.LogError("seed-demo runs only in Development");
            return 1;
        }

        await using var scope = services.CreateAsyncScope();
        var created = await SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(),
            scope.ServiceProvider.GetRequiredService<MessageCipher>(), DateTimeOffset.UtcNow);
        logger.LogInformation("Demo members ready ({Created} created now). Sign in with 9000000001 to 9000000004 and the demo code", created);
        return 0;
    }

    /// <summary>Creates the demo people that are missing, and their connections. Returns how many were created.</summary>
    public static async Task<int> SeedAsync(AppDbContext db, MessageCipher cipher, DateTimeOffset now)
    {
        var today = MemberProfile.TodayInIndia(now);
        var ids = new Dictionary<string, Guid>();
        var created = 0;
        foreach (var d in People)
        {
            PhoneNumber.TryParse(d.Phone, out var phone);
            var existing = await db.Members.Where(m => m.Phone == phone.E164).Select(m => (Guid?)m.Id).SingleOrDefaultAsync();
            if (existing is { } id)
            {
                ids[d.Phone] = id;
                continue;
            }

            var m = Member.Create(phone, d.Language, now);
            m.Profile.SetIdentity(d.Name, d.Gender, today.AddYears(-d.Age).AddDays(-40), today, now);
            m.Profile.SetDetails("Demo", "hyderabad", ["te", "en"], null, now);
            db.Members.Add(m);
            foreach (var purpose in new[] { MeEndpoints.AccountConsentPurpose, "verification" })
            {
                var consent = ConsentCatalog.Latest(purpose);
                db.MemberConsents.Add(MemberConsent.Grant(m.Id, consent.Purpose, consent.Version, d.Language, consent.For(d.Language), now));
            }

            var card = ChapterCard.Empty(m.Id, now);
            card.Set(d.Claim == MaritalClaim.Widowed ? MaritalStatus.Widowed : MaritalStatus.Divorced, d.Children,
                d.Children > 0 ? ChildrenLiveWith.WithMe : null, LivingArrangement.Alone, MonthlyObligations.Under10k,
                Relocation.WithinState, ["no_smoking"], now);
            card.SetOneLine(d.OneLine, now);
            db.ChapterCards.Add(card);

            // Approved as if a reviewer had checked it. The document row is marked deleted, as after a real decision.
            var c = VerificationCase.Start(m.Id, d.Claim, now);
            c.StartIdentityCheck("demo", now);
            c.RecordIdentityResult(true, now);
            c.AddDocument(VerificationDocument.Create(c.Id, d.Claim == MaritalClaim.Widowed ? DocumentKinds.DeathCertificate : DocumentKinds.Decree,
                "application/pdf", 100, now), now);
            c.Submit(now);
            var reviewer = Guid.Empty;
            c.StartReview(reviewer, now);
            c.Approve(reviewer, now);
            db.VerificationCases.Add(c);
            ids[d.Phone] = m.Id;
            created++;
        }

        await db.SaveChangesAsync();

        var lakshmi = ids["9000000001"];
        var ravi = ids["9000000002"];
        var anitha = ids["9000000003"];
        if (!await db.Matches.AnyAsync(x => (x.MemberA == lakshmi && x.MemberB == ravi) || (x.MemberA == ravi && x.MemberB == lakshmi)))
        {
            var start = now.AddHours(-3);
            var match = Match.Create(ravi, lakshmi, start);
            db.Matches.Add(match);
            var like = Request.Create(RequestKind.Like, ravi, lakshmi, start.AddMinutes(-30));
            like.Accept(start, match.Id);
            var back = Request.Create(RequestKind.Like, lakshmi, ravi, start, match.Id);
            back.Accept(start, match.Id);
            db.Requests.AddRange(like, back);
            var chat = new (Guid From, string Text)[]
            {
                (ravi, "Namaste Lakshmi garu. I liked your line about the garden."),
                (lakshmi, "Namaste Ravi garu. Thank you. Do you live near Kukatpally?"),
                (ravi, "Yes, near the metro station. Would you like to talk a little more here first?"),
            };
            for (var i = 0; i < chat.Length; i++)
            {
                db.Messages.Add(Message.Create(match.Id, chat[i].From, cipher.Encrypt(chat[i].Text), $"demo-{i}", null, start.AddMinutes(10 * (i + 1))));
            }

            match.MarkChatting();
        }

        if (!await db.Requests.AnyAsync(r => r.FromMemberId == anitha && r.ToMemberId == ravi))
        {
            db.Requests.Add(Request.Create(RequestKind.Like, anitha, ravi, now.AddHours(-1)));
        }

        await db.SaveChangesAsync();
        return created;
    }
}

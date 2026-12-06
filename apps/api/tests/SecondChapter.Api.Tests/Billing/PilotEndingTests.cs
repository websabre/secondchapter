using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Api.Tests.Matching;
using SecondChapter.Domain.Members;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Persistence;

namespace SecondChapter.Api.Tests.Billing;

/// <summary>Owner decision I-Q2: a reminder 7 days before the free-Plus pilot ends (docs/billing/plan-terms.md).</summary>
[Collection(ApiCollection.Name)]
public class PilotEndingTests(ApiFixture fixture)
{
    private static Dictionary<string, string> Pilot(bool on, double daysLeft) => new()
    {
        ["Features:FreePlusForAll"] = on ? "true" : "false",
        ["Features:FreePlusUntil"] = DateTimeOffset.UtcNow.AddDays(daysLeft).ToString("O", CultureInfo.InvariantCulture),
    };

    private static async Task<List<JsonElement>> RemindersAsync(Members.TestMember m) =>
        (await m.Http.GetFromJsonAsync<JsonElement>("/v1/notifications")).GetProperty("items").EnumerateArray()
            .Where(n => n.GetProperty("type").GetString() == "pilot_ending").ToList();

    private static async Task RunJobAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory, int times = 1)
    {
        for (var i = 0; i < times; i++)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<PilotEndingJob>().RunAsync();
        }
    }

    [Fact]
    public async Task Inside_the_last_7_days_each_live_member_gets_one_reminder_that_opens_the_plan()
    {
        await using var factory = fixture.CreateFactory(settings: Pilot(on: true, daysLeft: 3));
        var members = new Members(factory);
        var live = await members.CreateAsync("hyderabad", 41, Gender.Woman);
        var paused = await members.CreateAsync("hyderabad", 42, Gender.Man);
        var dormant = await members.CreateAsync("hyderabad", 43, Gender.Woman);
        await paused.Http.PostAsync("/v1/me/pause", null);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Members.Where(m => m.Id == dormant.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(m => m.LastActiveAt, DateTimeOffset.UtcNow.AddDays(-20)));
        }

        await RunJobAsync(factory, times: 2); // a second run must not repeat it

        var note = Assert.Single(await RemindersAsync(live));
        Assert.Equal("plan", note.GetProperty("targetType").GetString());
        Assert.Empty(await RemindersAsync(paused));
        Assert.Empty(await RemindersAsync(dormant)); // not seen for 14 days: not a live member
    }

    [Fact]
    public async Task Nothing_is_sent_before_the_last_7_days()
    {
        await using var factory = fixture.CreateFactory(settings: Pilot(on: true, daysLeft: 10));
        var live = await new Members(factory).CreateAsync("hyderabad", 41, Gender.Woman);
        await RunJobAsync(factory);
        Assert.Empty(await RemindersAsync(live));
    }

    [Fact]
    public async Task Nothing_is_sent_once_the_pilot_is_switched_off()
    {
        await using var factory = fixture.CreateFactory(settings: Pilot(on: false, daysLeft: 3));
        var live = await new Members(factory).CreateAsync("hyderabad", 41, Gender.Woman);
        await RunJobAsync(factory);
        Assert.Empty(await RemindersAsync(live));
    }

    [Fact]
    public async Task Nothing_is_sent_without_an_end_date_or_after_it()
    {
        await using (var noDate = fixture.CreateFactory(settings: new Dictionary<string, string> { ["Features:FreePlusForAll"] = "true" }))
        {
            var m = await new Members(noDate).CreateAsync("hyderabad", 41, Gender.Woman);
            await RunJobAsync(noDate);
            Assert.Empty(await RemindersAsync(m));
        }

        await using var ended = fixture.CreateFactory(settings: Pilot(on: true, daysLeft: -1));
        var late = await new Members(ended).CreateAsync("hyderabad", 41, Gender.Woman);
        await RunJobAsync(ended);
        Assert.Empty(await RemindersAsync(late));
    }
}

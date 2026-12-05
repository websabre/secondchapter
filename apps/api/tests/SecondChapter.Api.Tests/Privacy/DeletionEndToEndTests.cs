using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Api.Tests.Matching;
using SecondChapter.Api.Tests.Profile;
using SecondChapter.Api.Tests.Verification;
using SecondChapter.Application.Abstractions;
using SecondChapter.Domain.Members;
using SecondChapter.Domain.Verification;
using SecondChapter.Infrastructure.Billing;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Persistence;
using StackExchange.Redis;
using static SecondChapter.Api.Tests.Auth.AuthTestClient;

namespace SecondChapter.Api.Tests.Privacy;

/// <summary>
/// M8 checkpoint "deletion is proven end to end": a member with every kind of data (verification documents,
/// photos, consents, filters, likes, a match, chat, notifications, a report each way, a ticket, a payment, a pass and
/// a block) deletes the account; afterwards no table, no stored object and no Valkey key holds their id or phone.
/// Only the append-only audit log keeps the random id (member.deleted).
/// </summary>
[Collection(ApiCollection.Name)]
public class DeletionEndToEndTests(ApiFixture fixture)
{
    [Fact]
    public async Task Deleting_an_account_leaves_nothing_behind_but_the_audit_record()
    {
        await using var factory = fixture.CreateFactory();
        var members = new Members(factory);

        // A: real sign-up, consents, verification with a stored document, photos, approved.
        var kit = new VerificationTestKit(fixture, factory);
        await kit.SubmittedAsync();
        var a = kit.Member;
        var aId = a.MemberId;
        await ProfileTests.UploadPhotoAsync(a, ProfileTests.JpegWithExif());
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.VerificationCases.Where(c => c.MemberId == aId).ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, VerificationStatus.Approved));
            var m = await db.Members.SingleAsync(x => x.Id == aId);
            m.Profile.SetDetails("Family", "hyderabad", ["te"], null, DateTimeOffset.UtcNow);
            await db.SaveChangesAsync();
        }

        var keys = await StoredKeysAsync(factory, aId);
        Assert.True(keys.Count >= 3, "expected a document and photo objects in storage");

        var b = await members.CreateAsync("hyderabad", 40, Gender.Man);
        var c = await members.CreateAsync("hyderabad", 41, Gender.Man);
        var d = await members.CreateAsync("hyderabad", 42, Gender.Man);

        // Interactions in both directions.
        (await b.Http.PostAsync($"/v1/discovery/{aId}/like", null)).EnsureSuccessStatusCode();
        var received = await a.Http.GetFromJsonAsync<JsonElement>("/v1/requests?direction=received");
        var requestId = received.GetProperty("items").EnumerateArray().First().GetProperty("id").GetGuid();
        (await a.Http.PostAsync($"/v1/requests/{requestId}/accept", null)).EnsureSuccessStatusCode();
        var matchId = (await a.Http.GetFromJsonAsync<JsonElement>("/v1/matches")).GetProperty("items")[0].GetProperty("id").GetGuid();
        (await a.Http.PostAsJsonAsync($"/v1/matches/{matchId}/messages", new { text = "Namaste from A", clientKey = "a1" })).EnsureSuccessStatusCode();
        (await b.Http.PostAsJsonAsync($"/v1/matches/{matchId}/messages", new { text = "Hello A", clientKey = "b1" })).EnsureSuccessStatusCode();
        (await a.Http.PostAsJsonAsync("/v1/reports", new { memberId = b.Id, reason = "scam_or_money", note = "test" })).EnsureSuccessStatusCode();
        (await b.Http.PostAsJsonAsync("/v1/reports", new { memberId = aId, reason = "scam_or_money", note = "test" })).EnsureSuccessStatusCode();
        (await a.Http.PostAsJsonAsync("/v1/support/tickets", new { category = "account", message = "Please help." })).EnsureSuccessStatusCode();
        (await a.Http.PutAsJsonAsync("/v1/discovery/filters", new { city = "hyderabad", radiusKm = 25, ageMin = 30, ageMax = 55, children = "any" })).EnsureSuccessStatusCode();
        await a.Http.GetAsync("/v1/discovery/today");
        await c.Http.GetAsync("/v1/discovery/today"); // A may be one of C's suggestions
        (await a.Http.PostAsync($"/v1/discovery/{c.Id}/pass", null)).EnsureSuccessStatusCode();
        (await a.Http.PostAsync($"/v1/members/{d.Id}/block", null)).EnsureSuccessStatusCode();
        var checkout = await Json(await SendWithKey(a.Http, "/v1/billing/checkout", new { plan = "plus_week", termsVersion = 1 }));
        var order = checkout.GetProperty("orderId").GetString()!;
        (await a.Http.PostAsJsonAsync("/v1/billing/confirm", new
        {
            paymentId = checkout.GetProperty("paymentId").GetGuid(), gatewayPaymentId = "pay_del",
            signature = RazorpaySignatures.Hmac(ApiFixture.RazorpayKeySecret, $"{order}|pay_del"),
        })).EnsureSuccessStatusCode();
        await a.Http.GetAsync("/v1/me/export");

        Assert.NotEmpty(await LeftoversAsync(factory, aId, a.Phone)); // the scan does find A before deletion

        // One tap.
        Assert.Equal(HttpStatusCode.Accepted, (await a.Http.DeleteAsync("/v1/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await a.Http.GetAsync("/v1/me")).StatusCode);
        var scheduler = factory.Services.GetRequiredService<RecordingJobScheduler>();
        Assert.Contains(aId, scheduler.MemberDeletions);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<MemberDeletionJob>().RunAsync(aId);
        }

        Assert.Empty(await LeftoversAsync(factory, aId, a.Phone));
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            // The paid record is kept for accounting, detached: no member id, nothing that points back to A.
            var paid = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Payments.SingleAsync(p => p.GatewayPaymentId == "pay_del");
            Assert.Null(paid.MemberId);
            Assert.NotNull(paid.DetachedAt);
            Assert.NotNull(paid.PaidAt);
        }
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<IDocumentStore>();
            foreach (var key in keys)
            {
                Assert.False(await store.ExistsAsync(key, CancellationToken.None), $"object {key} still stored");
            }
        }

        var redis = await ConnectionMultiplexer.ConnectAsync(fixture.RedisConnectionString + ",allowAdmin=true");
        var server = redis.GetServer(redis.GetEndPoints()[0]);
        Assert.Empty(server.Keys(pattern: $"*{aId}*").ToList());
        Assert.Empty(server.Keys(pattern: $"*{a.Phone}*").ToList());

        Assert.Contains(await fixture.AuditAsync("member.deleted"), x => x.Entry.Target == $"member:{aId}");
        // B's side: the match and chat with A are gone; B's own account is untouched.
        Assert.Equal(0, (await b.Http.GetFromJsonAsync<JsonElement>("/v1/matches")).GetProperty("total").GetInt32());
    }

    private static async Task<HttpResponseMessage> SendWithKey(HttpClient http, string url, object body)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        req.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        return await http.SendAsync(req);
    }

    private static async Task<List<string>> StoredKeysAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory, Guid id)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var keys = (await db.Photos.Where(p => p.MemberId == id).Select(p => new { p.ClearKey, p.BlurredKey }).ToListAsync()).SelectMany(p => new[] { p.ClearKey, p.BlurredKey }).ToList();
        keys.AddRange(await db.VerificationDocuments.Where(d => db.VerificationCases.Any(c => c.Id == d.CaseId && c.MemberId == id)).Select(d => d.StorageKey).ToListAsync());
        return keys;
    }

    /// <summary>Every uuid column equal to the id, and every text column containing the id or the phone, in every table
    /// except the append-only audit log (which keeps the random id by design) and Hangfire's own schema.</summary>
    private static async Task<List<string>> LeftoversAsync(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory, Guid id, string phone)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var conn = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetDbConnection();
        await conn.OpenAsync();
        var columns = new List<(string Schema, string Table, string Column, string Type)>();
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT c.table_schema, c.table_name, c.column_name, c.data_type FROM information_schema.columns c
                JOIN information_schema.tables t ON t.table_schema = c.table_schema AND t.table_name = c.table_name AND t.table_type = 'BASE TABLE'
                WHERE c.table_schema NOT IN ('pg_catalog', 'information_schema', 'hangfire')
                  AND c.table_name NOT IN ('audit_log', 'audit_log_ip', '__ef_migrations_history')
                  AND c.data_type IN ('uuid', 'text', 'character varying', 'ARRAY', 'jsonb')
                """;
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                columns.Add((r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3)));
            }
        }

        var digits = phone.TrimStart('+')[^10..];
        var found = new List<string>();
        foreach (var (schema, table, column, type) in columns)
        {
            await using var cmd = conn.CreateCommand();
            var col = $"\"{schema}\".\"{table}\".\"{column}\"";
            cmd.CommandText = type == "uuid"
                ? $"SELECT count(*) FROM \"{schema}\".\"{table}\" WHERE {col} = @id"
                : $"SELECT count(*) FROM \"{schema}\".\"{table}\" WHERE {col}::text LIKE @idText OR {col}::text LIKE @phone";
            Add(cmd, "id", id);
            Add(cmd, "idText", $"%{id}%");
            Add(cmd, "phone", $"%{digits}%");
            if ((long)(await cmd.ExecuteScalarAsync())! > 0)
            {
                found.Add($"{schema}.{table}.{column}");
            }
        }

        return found;
    }

    private static void Add(DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = name;
        p.Value = value;
        cmd.Parameters.Add(p);
    }
}

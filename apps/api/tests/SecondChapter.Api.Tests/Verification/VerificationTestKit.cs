using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Amazon.S3;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Tests.Auth;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Application.Staff;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Verification;

namespace SecondChapter.Api.Tests.Verification;

/// <summary>Drives a member through Clear-to-Match and a reviewer through the queue.</summary>
public sealed class VerificationTestKit(ApiFixture fixture, WebApplicationFactory<Program> factory)
{
    /// <summary>A marker that must never appear outside the encrypted object and the reviewer's download.</summary>
    public string Marker { get; } = "SECRET-DOC-CONTENT-" + Guid.NewGuid().ToString("N");

    public AuthTestClient Member { get; private set; } = default!;
    public Guid ReviewerId { get; private set; }
    public HttpClient Reviewer { get; private set; } = default!;

    public byte[] Pdf() => Encoding.ASCII.GetBytes("%PDF-1.4\n" + Marker + "\n%%EOF");

    public static byte[] Png() => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];

    public async Task<VerificationTestKit> MemberReadyAsync(string claim = "divorced")
    {
        Member = new AuthTestClient(factory);
        await Member.OnboardAsync();
        (await Member.Http.PostAsJsonAsync("/v1/me/consents", new { purpose = "verification", version = 1, language = "te" })).EnsureSuccessStatusCode();
        (await Member.Http.PostAsJsonAsync("/v1/verification/start", new { claim })).EnsureSuccessStatusCode();
        return this;
    }

    public async Task<JsonElement> IdentityAsync(string outcome = "pass")
    {
        var session = await (await Member.Http.PostAsync("/v1/verification/identity/session", null)).Content.ReadFromJsonAsync<JsonElement>();
        var r = await Member.Http.PostAsJsonAsync("/v1/verification/identity/complete",
            new { sessionId = session.GetProperty("sessionId").GetString(), fakeOutcome = outcome });
        return await AuthTestClient.Json(r);
    }

    public Task<HttpResponseMessage> UploadAsync(string kind, byte[] bytes, string contentType)
    {
        var form = new MultipartFormDataContent { { new StringContent(kind), "kind" } };
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", "upload");
        return Member.Http.PostAsync("/v1/verification/documents", form);
    }

    public async Task<JsonElement> SubmittedAsync(string claim = "divorced")
    {
        await MemberReadyAsync(claim);
        await IdentityAsync();
        (await UploadAsync(claim == "widowed" ? "death_certificate" : "decree", Pdf(), "application/pdf")).EnsureSuccessStatusCode();
        var submitted = await Member.Http.PostAsync("/v1/verification/submit", null);
        submitted.EnsureSuccessStatusCode();
        return await AuthTestClient.Json(submitted);
    }

    public async Task<HttpClient> ReviewerAsync(string role = StaffRoles.Reviewer, string ip = "203.0.113.20")
    {
        ReviewerId = await fixture.CreateStaffAsync(role);
        Reviewer = ApiFixture.AdminClient(factory, ReviewerId, ip);
        return Reviewer;
    }

    public async Task<Guid> CaseIdAsync()
    {
        var me = await Member.Http.GetFromJsonAsync<JsonElement>("/v1/me");
        _ = me;
        var queue = await Reviewer.GetFromJsonAsync<JsonElement>("/admin/v1/verifications?view=all&pageSize=100");
        var name = (await Member.Http.GetFromJsonAsync<JsonElement>("/v1/me")).GetProperty("identity").GetProperty("name").GetString();
        _ = name;
        // The member's own case id comes from its documents; find it via the detail of each queued case.
        foreach (var item in queue.GetProperty("items").EnumerateArray())
        {
            var detail = await Reviewer.GetFromJsonAsync<JsonElement>($"/admin/v1/verifications/{item.GetProperty("id").GetGuid()}");
            if (detail.GetProperty("memberId").GetGuid() == Member.MemberId)
            {
                return item.GetProperty("id").GetGuid();
            }
        }

        throw new InvalidOperationException("case not found");
    }

    public async Task RunQueuedDocumentDeletionsAsync()
    {
        var scheduler = factory.Services.GetRequiredService<RecordingJobScheduler>();
        await using var scope = factory.Services.CreateAsyncScope();
        var job = scope.ServiceProvider.GetRequiredService<VerificationDocumentJob>();
        while (scheduler.DocumentDeletions.TryDequeue(out var id))
        {
            await job.DeleteAsync(id);
        }
    }

    /// <summary>A raw S3 client, to look at storage directly (bypassing the app's encryption).</summary>
    public IAmazonS3 RawS3() => new AmazonS3Client(new Amazon.Runtime.BasicAWSCredentials("test", "test"),
        new AmazonS3Config { ServiceURL = fixture.S3Url, ForcePathStyle = true, AuthenticationRegion = "ap-south-1" });
}

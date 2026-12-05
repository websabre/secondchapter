using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Amazon.S3;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SecondChapter.Api.Tests.Auth;
using SecondChapter.Api.Tests.Infrastructure;
using SecondChapter.Application.Staff;
using SecondChapter.Infrastructure.Jobs;
using SecondChapter.Infrastructure.Persistence;
using SecondChapter.Infrastructure.Verification;
using static SecondChapter.Api.Tests.Auth.AuthTestClient;

namespace SecondChapter.Api.Tests.Verification;

/// <summary>M3 checkpoint: upload to badge, deletion proven in storage, reviewer access logged, no document content in logs.</summary>
[Collection(ApiCollection.Name)]
public class VerificationTests(ApiFixture fixture)
{
    private static readonly Dictionary<string, string> NoCooldown = new() { ["Otp:ResendCooldownSeconds"] = "0" };

    [Fact]
    public async Task Full_path_from_upload_to_badge_then_the_file_is_proven_deleted_from_storage()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0, settings: NoCooldown);
        var kit = new VerificationTestKit(fixture, factory);
        var submitted = await kit.SubmittedAsync();
        Assert.Equal("submitted", submitted.GetProperty("status").GetString());

        // Storage holds only ciphertext under a meaningless key.
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var doc = await db.VerificationDocuments.SingleAsync(d => db.VerificationCases.Any(c => c.Id == d.CaseId && c.MemberId == kit.Member.MemberId));
        using (var raw = await kit.RawS3().GetObjectAsync(ApiFixture.DocumentsBucket, doc.StorageKey))
        using (var buffer = new MemoryStream())
        {
            await raw.ResponseStream.CopyToAsync(buffer);
            var stored = buffer.ToArray();
            Assert.Equal("SCD1", Encoding.ASCII.GetString(stored, 0, 4));
            Assert.DoesNotContain(kit.Marker, Encoding.ASCII.GetString(stored));
        }

        var reviewer = await kit.ReviewerAsync(ip: "203.0.113.21");
        var queue = await reviewer.GetFromJsonAsync<JsonElement>("/admin/v1/verifications");
        var caseId = queue.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).Single(id => id == doc.CaseId);

        Assert.Equal("invalid_state", await CodeOf(await reviewer.GetAsync($"/admin/v1/verifications/{caseId}/documents/{doc.Id}"))); // claim first
        (await reviewer.PostAsync($"/admin/v1/verifications/{caseId}/claim", null)).EnsureSuccessStatusCode();
        var view = await reviewer.GetAsync($"/admin/v1/verifications/{caseId}/documents/{doc.Id}");
        Assert.Equal("application/pdf", view.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-store", view.Headers.CacheControl?.ToString());
        Assert.Equal(kit.Pdf().Length, (await view.Content.ReadAsByteArrayAsync()).Length);
        Assert.Contains(kit.Marker, Encoding.ASCII.GetString(await view.Content.ReadAsByteArrayAsync()));

        (await reviewer.PostAsync($"/admin/v1/verifications/{caseId}/approve", null)).EnsureSuccessStatusCode();

        // Badge.
        var me = await kit.Member.Http.GetFromJsonAsync<JsonElement>("/v1/me");
        Assert.True(me.GetProperty("verification").GetProperty("clearToMatch").GetBoolean());
        Assert.Equal("approved", me.GetProperty("verification").GetProperty("status").GetString());

        // Deletion, proven against storage.
        await kit.RunQueuedDocumentDeletionsAsync();
        db.ChangeTracker.Clear();
        var deleted = await db.VerificationDocuments.SingleAsync(d => d.Id == doc.Id);
        Assert.NotNull(deleted.DeletionVerifiedAt);
        var head = await Assert.ThrowsAsync<AmazonS3Exception>(() => kit.RawS3().GetObjectMetadataAsync(ApiFixture.DocumentsBucket, doc.StorageKey));
        Assert.Equal(HttpStatusCode.NotFound, head.StatusCode);
        Assert.Contains(await fixture.AuditAsync("verification.document.deleted"), a => a.Entry.Target == $"verification:{caseId}" && a.Entry.Detail!.EndsWith("verified=true"));

        // Reviewer access was logged with the reviewer's IP.
        var actor = $"staff:{kit.ReviewerId}";
        Assert.Contains(await fixture.AuditAsync("verification.document.viewed"), a => a.Entry.Actor == actor && a.Ip == "203.0.113.21");
        Assert.Contains(await fixture.AuditAsync("verification.approved"), a => a.Entry.Actor == actor && a.Ip == "203.0.113.21");

        // No document content anywhere in the logs or the audit trail.
        Assert.DoesNotContain(kit.Marker, fixture.Logs.All);
        Assert.DoesNotContain(await db.AuditLog.Select(a => a.Detail).ToListAsync(), d => d != null && d.Contains(kit.Marker));
    }

    [Fact]
    public async Task Rejection_deletes_the_documents_at_once_and_an_appeal_brings_a_fresh_copy()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0, settings: new Dictionary<string, string>(NoCooldown));
        var kit = new VerificationTestKit(fixture, factory);
        await kit.SubmittedAsync();
        await kit.ReviewerAsync();
        var caseId = await kit.CaseIdAsync();
        await kit.Reviewer.PostAsync($"/admin/v1/verifications/{caseId}/claim", null);

        Assert.Equal("invalid_reason", await CodeOf(await kit.Reviewer.PostAsJsonAsync($"/admin/v1/verifications/{caseId}/reject", new { reason = "because" })));
        (await kit.Reviewer.PostAsJsonAsync($"/admin/v1/verifications/{caseId}/reject",
            new { reason = "document_unreadable", message = "The photo is blurred. Please send a clearer one." })).EnsureSuccessStatusCode();

        var v = await kit.Member.Http.GetFromJsonAsync<JsonElement>("/v1/verification");
        Assert.Equal("rejected", v.GetProperty("status").GetString());
        Assert.Equal("document_unreadable", v.GetProperty("reasonCode").GetString());
        Assert.Equal("The photo is blurred. Please send a clearer one.", v.GetProperty("message").GetString());
        Assert.Equal(0, v.GetProperty("documents").GetArrayLength()); // gone at decision
        Assert.False(v.GetProperty("canAppeal").GetBoolean()); // until a fresh copy is added

        // The document job deletes the files straight away and checks storage.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<VerificationDocumentJob>().SweepAsync();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.All(await db.VerificationDocuments.Where(d => d.CaseId == caseId).ToListAsync(), d => Assert.NotNull(d.DeletionVerifiedAt));
        }

        Assert.Equal("invalid_state", await CodeOf(await kit.Member.Http.PostAsJsonAsync("/v1/verification/appeal", new { note = "It is the court's copy." })));
        (await kit.UploadAsync("decree", kit.Pdf(), "application/pdf")).EnsureSuccessStatusCode();
        Assert.True((await kit.Member.Http.GetFromJsonAsync<JsonElement>("/v1/verification")).GetProperty("canAppeal").GetBoolean());
        var appealed = await kit.Member.Http.PostAsJsonAsync("/v1/verification/appeal", new { note = "It is the court's original copy." });
        Assert.Equal("appealed", (await Json(appealed)).GetProperty("status").GetString());
        var queue = await kit.Reviewer.GetFromJsonAsync<JsonElement>("/admin/v1/verifications");
        Assert.Contains(queue.GetProperty("items").EnumerateArray(), i => i.GetProperty("id").GetGuid() == caseId && i.GetProperty("status").GetString() == "appealed");

        // The appeal is decided too: the fresh copy is deleted at that decision as well.
        await kit.Reviewer.PostAsync($"/admin/v1/verifications/{caseId}/claim", null);
        await kit.Reviewer.PostAsJsonAsync($"/admin/v1/verifications/{caseId}/reject", new { reason = "status_not_shown" });
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<VerificationDocumentJob>().SweepAsync();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var docs = await db.VerificationDocuments.Where(d => d.CaseId == caseId).ToListAsync();
            Assert.Equal(2, docs.Count);
            Assert.All(docs, d => Assert.NotNull(d.DeletionVerifiedAt));
        }
    }

    [Fact]
    public async Task Request_more_info_lets_the_member_replace_the_document_and_resubmit()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0, settings: NoCooldown);
        var kit = new VerificationTestKit(fixture, factory);
        await kit.SubmittedAsync();
        await kit.ReviewerAsync();
        var caseId = await kit.CaseIdAsync();
        await kit.Reviewer.PostAsync($"/admin/v1/verifications/{caseId}/claim", null);
        (await kit.Reviewer.PostAsJsonAsync($"/admin/v1/verifications/{caseId}/request-info", new { message = "Please add the last page." })).EnsureSuccessStatusCode();

        var v = await kit.Member.Http.GetFromJsonAsync<JsonElement>("/v1/verification");
        Assert.Equal("info_requested", v.GetProperty("status").GetString());
        Assert.Equal("Please add the last page.", v.GetProperty("message").GetString());

        (await kit.UploadAsync("decree", kit.Pdf(), "application/pdf")).EnsureSuccessStatusCode();
        Assert.Single(factory.Services.GetRequiredService<RecordingJobScheduler>().DocumentDeletions); // the old copy goes
        await kit.RunQueuedDocumentDeletionsAsync();
        var resubmitted = await kit.Member.Http.PostAsync("/v1/verification/submit", null);
        Assert.Equal("submitted", (await Json(resubmitted)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Failed_selfie_offers_retry_then_a_human_check_with_id_photo_and_selfie()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0, settings: NoCooldown);
        var kit = new VerificationTestKit(fixture, factory);
        await kit.MemberReadyAsync("widowed");

        var failed = await kit.IdentityAsync("fail");
        Assert.Equal("failed", failed.GetProperty("identityCheck").GetString());
        Assert.Equal(2, failed.GetProperty("identityAttemptsLeft").GetInt32());

        Assert.Equal(HttpStatusCode.OK, (await kit.Member.Http.PostAsync("/v1/verification/identity/human-review", null)).StatusCode);
        (await kit.UploadAsync("death_certificate", kit.Pdf(), "application/pdf")).EnsureSuccessStatusCode();
        var early = await kit.Member.Http.PostAsync("/v1/verification/submit", null);
        Assert.Equal("invalid_state", await CodeOf(early)); // ID photo and selfie still missing

        (await kit.UploadAsync("id_photo", VerificationTestKit.Png(), "image/png")).EnsureSuccessStatusCode();
        (await kit.UploadAsync("selfie", VerificationTestKit.Png(), "image/png")).EnsureSuccessStatusCode();
        var submitted = await kit.Member.Http.PostAsync("/v1/verification/submit", null);
        var body = await Json(submitted);
        Assert.Equal("submitted", body.GetProperty("status").GetString());
        Assert.Equal("human_review", body.GetProperty("identityCheck").GetString());
    }

    [Theory]
    [InlineData("decree", "application/pdf", "not a pdf at all")]
    [InlineData("decree", "image/gif", "GIF89a....")]
    [InlineData("passport", "application/pdf", "%PDF-1.4")]
    public async Task Only_real_jpeg_png_or_pdf_documents_are_accepted(string kind, string contentType, string content)
    {
        await using var factory = fixture.CreateFactory(internalPort: 0, settings: NoCooldown);
        var kit = new VerificationTestKit(fixture, factory);
        await kit.MemberReadyAsync();
        Assert.Equal("invalid_document", await CodeOf(await kit.UploadAsync(kind, Encoding.ASCII.GetBytes(content), contentType)));
    }

    [Fact]
    public async Task Verification_needs_its_own_consent()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0, settings: NoCooldown);
        var member = new AuthTestClient(factory);
        await member.OnboardAsync();
        Assert.Equal("consent_required", await CodeOf(await member.Http.PostAsJsonAsync("/v1/verification/start", new { claim = "divorced" })));
    }

    [Fact]
    public async Task Only_the_reviewer_handling_a_case_can_decide_it_and_support_cannot_see_the_queue()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0, settings: NoCooldown);
        var kit = new VerificationTestKit(fixture, factory);
        await kit.SubmittedAsync();
        await kit.ReviewerAsync();
        var caseId = await kit.CaseIdAsync();
        await kit.Reviewer.PostAsync($"/admin/v1/verifications/{caseId}/claim", null);

        var other = ApiFixture.AdminClient(factory, await fixture.CreateStaffAsync(StaffRoles.Reviewer));
        Assert.Equal("invalid_state", await CodeOf(await other.PostAsync($"/admin/v1/verifications/{caseId}/approve", null)));
        var support = ApiFixture.AdminClient(factory, await fixture.CreateStaffAsync(StaffRoles.Support));
        Assert.Equal(HttpStatusCode.Forbidden, (await support.GetAsync("/admin/v1/verifications")).StatusCode);

        await using var publicFactory = fixture.CreateFactory(internalPort: 8081);
        Assert.Equal(HttpStatusCode.NotFound, (await ApiFixture.AdminClient(publicFactory, kit.ReviewerId).GetAsync("/admin/v1/verifications")).StatusCode);
    }

    [Fact]
    public async Task Identity_change_after_approval_revokes_the_badge_and_support_can_revoke_on_report()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0, settings: NoCooldown);
        var kit = new VerificationTestKit(fixture, factory);
        await kit.SubmittedAsync();
        await kit.ReviewerAsync();
        var caseId = await kit.CaseIdAsync();
        await kit.Reviewer.PostAsync($"/admin/v1/verifications/{caseId}/claim", null);
        await kit.Reviewer.PostAsync($"/admin/v1/verifications/{caseId}/approve", null);

        await kit.Member.IdentityAsync("1980-05-21");
        var v = await kit.Member.Http.GetFromJsonAsync<JsonElement>("/v1/verification");
        Assert.Equal("revoked", v.GetProperty("status").GetString());
        Assert.Equal("identity_changed", v.GetProperty("reasonCode").GetString());
        Assert.False((await kit.Member.Http.GetFromJsonAsync<JsonElement>("/v1/me")).GetProperty("verification").GetProperty("clearToMatch").GetBoolean());

        // Another member: approved, then revoked by support after a report.
        var second = new VerificationTestKit(fixture, factory);
        await second.SubmittedAsync();
        await second.ReviewerAsync();
        var secondCase = await second.CaseIdAsync();
        await second.Reviewer.PostAsync($"/admin/v1/verifications/{secondCase}/claim", null);
        await second.Reviewer.PostAsync($"/admin/v1/verifications/{secondCase}/approve", null);
        var support = ApiFixture.AdminClient(factory, await fixture.CreateStaffAsync(StaffRoles.Support), "203.0.113.30");
        (await support.PostAsJsonAsync($"/admin/v1/verifications/{secondCase}/revoke", new { reason = "report" })).EnsureSuccessStatusCode();
        Assert.Equal("revoked", (await second.Member.Http.GetFromJsonAsync<JsonElement>("/v1/verification")).GetProperty("status").GetString());
        Assert.Contains(await fixture.AuditAsync("verification.revoked"), a => a.Entry.Detail == "reason=report" && a.Ip == "203.0.113.30");
    }

    [Fact]
    public async Task Deleting_the_account_erases_documents_from_storage()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0, settings: NoCooldown);
        var kit = new VerificationTestKit(fixture, factory);
        await kit.SubmittedAsync();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var key = await db.VerificationDocuments.Where(d => db.VerificationCases.Any(c => c.Id == d.CaseId && c.MemberId == kit.Member.MemberId))
            .Select(d => d.StorageKey).SingleAsync();

        await kit.Member.Http.DeleteAsync("/v1/me");
        await scope.ServiceProvider.GetRequiredService<MemberDeletionJob>().RunAsync(kit.Member.MemberId);

        var head = await Assert.ThrowsAsync<AmazonS3Exception>(() => kit.RawS3().GetObjectMetadataAsync(ApiFixture.DocumentsBucket, key));
        Assert.Equal(HttpStatusCode.NotFound, head.StatusCode);
        Assert.False(await db.VerificationCases.AnyAsync(c => c.MemberId == kit.Member.MemberId));
    }

    [Fact]
    public async Task Sweep_removes_objects_no_document_points_to()
    {
        await using var factory = fixture.CreateFactory(internalPort: 0, settings: new Dictionary<string, string> { ["Documents:OrphanGraceHours"] = "0" });
        var kit = new VerificationTestKit(fixture, factory);
        var orphanKey = $"verification/{Guid.NewGuid():N}";
        await kit.RawS3().PutObjectAsync(new Amazon.S3.Model.PutObjectRequest { BucketName = ApiFixture.DocumentsBucket, Key = orphanKey, ContentBody = "stray" });
        await Task.Delay(1100);

        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<VerificationDocumentJob>().SweepAsync();

        var head = await Assert.ThrowsAsync<AmazonS3Exception>(() => kit.RawS3().GetObjectMetadataAsync(ApiFixture.DocumentsBucket, orphanKey));
        Assert.Equal(HttpStatusCode.NotFound, head.StatusCode);
    }

    [Fact]
    public async Task Without_storage_and_a_provider_verification_says_it_is_not_available()
    {
        await using var factory = fixture.CreateFactory(settings: new Dictionary<string, string>(NoCooldown) { ["Verification:IdentityProvider"] = "none" });
        var member = new AuthTestClient(factory);
        await member.OnboardAsync();
        Assert.False((await member.Http.GetFromJsonAsync<JsonElement>("/v1/verification")).GetProperty("available").GetBoolean());
        await member.Http.PostAsJsonAsync("/v1/me/consents", new { purpose = "verification", version = 1 });
        Assert.Equal("verification_unavailable", await CodeOf(await member.Http.PostAsJsonAsync("/v1/verification/start", new { claim = "divorced" })));
    }
}

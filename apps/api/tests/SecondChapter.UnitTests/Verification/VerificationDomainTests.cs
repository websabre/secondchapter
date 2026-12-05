using System.Security.Cryptography;
using System.Text;
using SecondChapter.Domain.Verification;
using SecondChapter.Infrastructure.Documents;

namespace SecondChapter.UnitTests.Verification;

public class VerificationDomainTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
    private static readonly Guid Reviewer = Guid.NewGuid();

    private static VerificationCase Ready(MaritalClaim claim = MaritalClaim.Divorced)
    {
        var c = VerificationCase.Start(Guid.NewGuid(), claim, Now);
        c.StartIdentityCheck("s1", Now);
        c.RecordIdentityResult(passed: true, Now);
        c.AddDocument(Doc(c, VerificationCase.RequiredDocumentKind(claim)), Now);
        return c;
    }

    private static VerificationDocument Doc(VerificationCase c, string kind) => VerificationDocument.Create(c.Id, kind, "application/pdf", 1000, Now);

    private static VerificationCase InReview()
    {
        var c = Ready();
        c.Submit(Now);
        c.StartReview(Reviewer, Now);
        return c;
    }

    [Fact]
    public void Happy_path_ends_clear_to_match_with_every_document_marked_for_deletion()
    {
        var c = InReview();
        c.Approve(Reviewer, Now);

        Assert.True(c.IsClearToMatch);
        Assert.All(c.Documents, d => Assert.True(d.PendingDeletion));
    }

    [Fact]
    public void Cannot_submit_without_identity_check_or_document()
    {
        var c = VerificationCase.Start(Guid.NewGuid(), MaritalClaim.Widowed, Now);
        Assert.Throws<VerificationTransitionException>(() => c.Submit(Now));
        c.StartIdentityCheck("s", Now);
        c.RecordIdentityResult(true, Now);
        c.AddDocument(Doc(c, DocumentKinds.Decree), Now); // wrong document for a widow
        Assert.Throws<VerificationTransitionException>(() => c.Submit(Now));
        c.AddDocument(Doc(c, DocumentKinds.DeathCertificate), Now);
        c.Submit(Now);
        Assert.Equal(VerificationStatus.Submitted, c.Status);
    }

    [Fact]
    public void Identity_attempts_run_out_then_only_a_human_check_remains()
    {
        var c = VerificationCase.Start(Guid.NewGuid(), MaritalClaim.Divorced, Now);
        Assert.Throws<VerificationTransitionException>(() => c.RequestHumanIdentityReview(Now)); // only after a failure
        for (var i = 0; i < VerificationCase.MaxIdentityAttempts; i++)
        {
            c.StartIdentityCheck($"s{i}", Now);
            c.RecordIdentityResult(false, Now);
        }

        Assert.Throws<VerificationTransitionException>(() => c.StartIdentityCheck("again", Now));
        c.RequestHumanIdentityReview(Now);
        Assert.Equal(IdentityCheckStatus.HumanReview, c.IdentityCheck);
    }

    [Fact]
    public void Replacing_a_document_marks_the_old_one_for_deletion()
    {
        var c = VerificationCase.Start(Guid.NewGuid(), MaritalClaim.Divorced, Now);
        var first = Doc(c, DocumentKinds.Decree);
        c.AddDocument(first, Now);
        var replaced = c.AddDocument(Doc(c, DocumentKinds.Decree), Now);

        Assert.Equal([first], replaced);
        Assert.Single(c.LiveDocuments);
    }

    [Fact]
    public void Only_the_claiming_reviewer_decides()
    {
        var c = InReview();
        Assert.Throws<VerificationTransitionException>(() => c.Approve(Guid.NewGuid(), Now));
        Assert.Throws<VerificationTransitionException>(() => c.StartReview(Guid.NewGuid(), Now)); // already in review
    }

    [Fact]
    public void Rejection_needs_a_known_reason_then_can_be_appealed_and_reviewed_again()
    {
        var c = InReview();
        Assert.Throws<ArgumentException>(() => c.Reject(Reviewer, "nope", null, Now));
        c.Reject(Reviewer, RejectionReasons.NameMismatch, "  The name differs.  ", Now);
        Assert.Equal("The name differs.", c.MessageToMember);
        Assert.All(c.Documents, d => Assert.True(d.PendingDeletion)); // deleted at decision; only the outcome stays

        // An appeal needs a fresh copy, since the earlier one is gone.
        Assert.Throws<VerificationTransitionException>(() => c.Appeal("My name changed after marriage.", Now));
        c.AddDocument(Doc(c, DocumentKinds.Decree), Now);
        c.Appeal("My name changed after marriage.", Now);
        Assert.Equal(VerificationStatus.Appealed, c.Status);
        c.StartReview(Reviewer, Now);
        c.Approve(Reviewer, Now);
        Assert.True(c.IsClearToMatch);
    }

    [Fact]
    public void Request_info_reopens_the_case_for_the_member()
    {
        var c = InReview();
        Assert.Throws<ArgumentException>(() => c.RequestInfo(Reviewer, "  ", Now));
        c.RequestInfo(Reviewer, "Please add the last page.", Now);
        Assert.True(c.MemberCanEdit);
        c.AddDocument(Doc(c, DocumentKinds.Decree), Now);
        c.Submit(Now);
        Assert.Equal(VerificationStatus.Submitted, c.Status);
    }

    [Fact]
    public void Revoke_only_from_approved_and_needs_a_fresh_identity_check()
    {
        var c = InReview();
        Assert.Throws<VerificationTransitionException>(() => c.Revoke(RevocationReasons.Report, Now));
        c.Approve(Reviewer, Now);
        c.Revoke(RevocationReasons.IdentityChanged, Now);

        Assert.False(c.IsClearToMatch);
        Assert.Equal(IdentityCheckStatus.NotStarted, c.IdentityCheck);
        Assert.True(c.MemberCanEdit);
        Assert.Throws<VerificationTransitionException>(() => c.Submit(Now));
    }

    [Theory]
    [InlineData("decree", "image/gif", 10)]
    [InlineData("decree", "application/pdf", 0)]
    [InlineData("decree", "application/pdf", 10 * 1024 * 1024 + 1)]
    [InlineData("passport", "application/pdf", 10)]
    public void Documents_must_be_a_known_kind_type_and_size(string kind, string type, long size)
    {
        Assert.Throws<ArgumentException>(() => VerificationDocument.Create(Guid.NewGuid(), kind, type, size, Now));
    }

    [Fact]
    public void Storage_keys_are_random_and_say_nothing_about_the_member()
    {
        var a = VerificationDocument.Create(Guid.NewGuid(), DocumentKinds.Decree, "application/pdf", 10, Now);
        var b = VerificationDocument.Create(a.CaseId, DocumentKinds.Decree, "application/pdf", 10, Now);
        Assert.NotEqual(a.StorageKey, b.StorageKey);
        Assert.DoesNotContain(a.CaseId.ToString("N"), a.StorageKey);
        Assert.StartsWith("verification/", a.StorageKey);
    }

    private static DocumentCipher Cipher(string keyId = "k1", byte fill = 7) =>
        new(new Dictionary<string, byte[]> { [keyId] = Enumerable.Repeat(fill, 32).ToArray() }, keyId);

    [Fact]
    public void Cipher_round_trips_and_hides_the_content()
    {
        var plain = Encoding.UTF8.GetBytes("%PDF-1.4 decree of divorce for Lakshmi");
        var blob = Cipher().Encrypt(plain);

        Assert.Equal("SCD1", Encoding.ASCII.GetString(blob, 0, 4));
        Assert.DoesNotContain("Lakshmi", Encoding.UTF8.GetString(blob));
        Assert.Equal(plain, Cipher().Decrypt(blob));
        Assert.NotEqual(blob, Cipher().Encrypt(plain)); // fresh key and nonce every time
    }

    [Fact]
    public void Cipher_detects_tampering_and_wrong_keys()
    {
        var blob = Cipher().Encrypt([1, 2, 3, 4]);
        var tampered = (byte[])blob.Clone();
        tampered[^1] ^= 0xFF;

        Assert.ThrowsAny<CryptographicException>(() => Cipher().Decrypt(tampered));
        Assert.ThrowsAny<CryptographicException>(() => Cipher(fill: 9).Decrypt(blob));
        Assert.ThrowsAny<CryptographicException>(() => Cipher("k2").Decrypt(blob)); // unknown key id
    }

    [Fact]
    public void Old_keys_still_decrypt_after_rotation()
    {
        var old = Cipher("k1", 1).Encrypt([9, 9, 9]);
        var rotated = new DocumentCipher(new Dictionary<string, byte[]>
        {
            ["k1"] = Enumerable.Repeat((byte)1, 32).ToArray(),
            ["k2"] = Enumerable.Repeat((byte)2, 32).ToArray(),
        }, "k2");

        Assert.Equal([9, 9, 9], rotated.Decrypt(old));
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0 }, "image/jpeg", true)]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0 }, "image/png", true)]
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31 }, "application/pdf", true)]
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31 }, "image/png", false)]
    [InlineData(new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00 }, "application/pdf", false)]
    public void File_signatures_must_match_the_declared_type(byte[] bytes, string type, bool ok)
    {
        Assert.Equal(ok, DocumentCipher.LooksLike(bytes, type));
    }
}

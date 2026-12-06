using System.Buffers.Text;
using System.Security.Cryptography;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Options;
using SecondChapter.Domain.Billing;
using SecondChapter.Infrastructure.Billing.Apple;
using SecondChapter.Tests.Apple;

namespace SecondChapter.UnitTests.Billing;

/// <summary>iOS-2: Apple's signed data is trusted only when it chains to a pinned root and the signature matches.</summary>
public class AppleStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 6, 0, 0, TimeSpan.Zero);
    private static readonly Plan Month = new("plus_month", 30, true, 39900);

    private static AppleSignedData Verifier(params AppleTestSigner[] trusted) => Verifier(Environments.Development, trusted);

    private static AppleSignedData Verifier(string environment, params AppleTestSigner[] trusted) =>
        new(Options.Create(new AppleStoreOptions { ExtraRootCertificates = trusted.Select(t => t.RootBase64).ToList() }),
            new HostingEnvironment { EnvironmentName = environment });

    private static string Tx(AppleTestSigner s) =>
        s.Sign(AppleTestSigner.Transaction("2000000001", "com.secondchapter.app.plus.month", Guid.NewGuid(), Now, Now.AddDays(30)));

    [Fact]
    public void The_bundled_root_is_apples_root_g3()
    {
        using var root = AppleSignedData.LoadAppleRoot();
        Assert.Contains("CN=Apple Root CA - G3", root.Subject);
        Assert.Contains("O=Apple Inc.", root.Subject);
        Assert.Equal(AppleSignedData.AppleRootG3Sha256, Convert.ToHexString(SHA256.HashData(root.RawData)));
    }

    [Fact]
    public void A_transaction_signed_under_a_trusted_root_is_read()
    {
        using var signer = new AppleTestSigner();
        var payload = Verifier(signer).Verify(Tx(signer));
        var t = AppleTransaction.From(payload!.Value)!;
        Assert.Equal("2000000001", t.TransactionId);
        Assert.Equal("com.secondchapter.app.plus.month", t.ProductId);
        Assert.Equal(Now.AddDays(30), t.ExpiresDate);
        Assert.NotNull(t.AppAccountToken);
    }

    [Fact]
    public void Data_signed_under_any_other_root_is_refused()
    {
        using var trusted = new AppleTestSigner(name: "Trusted");
        using var stranger = new AppleTestSigner(name: "Stranger");
        Assert.Null(Verifier(trusted).Verify(Tx(stranger)));
        Assert.Null(Verifier().Verify(Tx(stranger))); // only Apple's root: a self-made chain is never enough
    }

    [Fact]
    public void A_changed_payload_or_signature_is_refused()
    {
        using var signer = new AppleTestSigner();
        var parts = Tx(signer).Split('.');
        var other = Base64Url.EncodeToString(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(
            AppleTestSigner.Transaction("2000000001", "com.secondchapter.app.plus.month", Guid.NewGuid(), Now, Now.AddYears(5))));
        Assert.Null(Verifier(signer).Verify($"{parts[0]}.{other}.{parts[2]}"));

        var sig = Base64Url.DecodeFromChars(parts[2]);
        sig[5] ^= 0xFF;
        Assert.Null(Verifier(signer).Verify($"{parts[0]}.{parts[1]}.{Base64Url.EncodeToString(sig)}"));
    }

    [Fact]
    public void Certificates_without_apples_markers_are_refused()
    {
        using var noLeaf = new AppleTestSigner(leafMarker: false);
        using var noIntermediate = new AppleTestSigner(intermediateMarker: false);
        Assert.Null(Verifier(noLeaf).Verify(Tx(noLeaf)));
        Assert.Null(Verifier(noIntermediate).Verify(Tx(noIntermediate)));
    }

    [Theory]
    [InlineData("none")]
    [InlineData("HS256")]
    public void Only_es256_is_accepted(string alg)
    {
        using var signer = new AppleTestSigner();
        Assert.Null(Verifier(signer).Verify(signer.Sign(AppleTestSigner.Transaction("1", "p", null, Now), alg)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a.b")]
    [InlineData("not.a.jws")]
    public void Malformed_input_is_refused(string? jws) => Assert.Null(Verifier().Verify(jws));

    [Fact]
    public void Production_refuses_extra_roots()
    {
        using var signer = new AppleTestSigner();
        Assert.Throws<InvalidOperationException>(() => Verifier(Environments.Production, signer));
    }

    [Theory]
    [InlineData("Production", "INR", 399000L, 39900L)]
    [InlineData("Sandbox", "INR", 399000L, 0L)]
    [InlineData("Production", "USD", 4990L, 0L)]
    public void The_amount_is_what_the_member_paid_in_paise(string environment, string currency, long priceMilli, long paise)
    {
        using var signer = new AppleTestSigner();
        var payload = Verifier(signer).Verify(signer.Sign(AppleTestSigner.Transaction("1", "p", null, Now, environment: environment, price: priceMilli,
            currency: currency)));
        Assert.Equal(paise, AppleTransaction.From(payload!.Value)!.AmountPaise);
    }

    [Fact]
    public void An_app_store_period_ends_on_apples_date_and_renewals_keep_added_days()
    {
        var p = Payment.CreateAppStore(Guid.NewGuid(), Month, "t1", "o1", 39900, "Production", Now, 1);
        Assert.Equal(PaymentStore.AppStore, p.Store);
        Assert.Equal("apple:t1", p.IdempotencyKey);
        var s = Subscription.Start(Guid.NewGuid(), Month, p.Id, "o1", Now, PaymentStore.AppStore, Now.AddDays(31));
        Assert.Equal(Now.AddDays(31), s.EndsAt);

        s.Extend(7); // reply guarantee
        s.Renew(Month, Guid.NewGuid(), Now.AddDays(31), Now.AddDays(62));
        Assert.Equal(Now.AddDays(69), s.EndsAt);

        s.Renew(Month, Guid.NewGuid(), Now.AddDays(40), Now.AddDays(50)); // a late, older renewal never shortens the period
        Assert.Equal(Now.AddDays(69), s.EndsAt);
    }

    [Fact]
    public void Turning_renewal_off_and_on_in_apples_settings_keeps_paid_days()
    {
        var s = Subscription.Start(Guid.NewGuid(), Month, Guid.NewGuid(), "o1", Now, PaymentStore.AppStore, Now.AddDays(30));
        s.Cancel(Now.AddDays(1));
        Assert.Equal(SubscriptionStatus.Cancelled, s.Status);
        Assert.True(s.IsActive(Now.AddDays(2)));
        s.ResumeRenewal(Now.AddDays(3));
        Assert.Equal(SubscriptionStatus.Active, s.Status);
        Assert.True(s.AutoRenew);
        Assert.Null(s.CancelledAt);
    }

    [Fact]
    public void When_apple_ends_a_plan_it_expires_at_its_end_not_before()
    {
        var s = Subscription.Start(Guid.NewGuid(), Month, Guid.NewGuid(), "o1", Now, PaymentStore.AppStore, Now.AddDays(30));
        s.Extend(5);
        s.StoreEnded(Now.AddDays(30));
        Assert.False(s.AutoRenew);
        Assert.Equal(SubscriptionStatus.Active, s.Status); // the 5 added days still run
        s.ExpireIfDue(Now.AddDays(35));
        Assert.Equal(SubscriptionStatus.Expired, s.Status);
    }

    [Fact]
    public void An_apple_refund_refunds_what_is_left_including_a_sandbox_purchase()
    {
        var paid = Payment.CreateAppStore(Guid.NewGuid(), Month, "t1", "o1", 39900, "Production", Now, 1);
        paid.MarkPaid("t1", Now);
        paid.RecordStoreRefund();
        Assert.Equal(PaymentStatus.Refunded, paid.Status);
        Assert.Equal(39900, paid.RefundedPaise);

        var sandbox = Payment.CreateAppStore(Guid.NewGuid(), Month, "t2", "o2", 0, "Sandbox", Now, 1);
        sandbox.MarkPaid("t2", Now);
        sandbox.RecordStoreRefund();
        Assert.Equal(PaymentStatus.Refunded, sandbox.Status);
    }

    [Fact]
    public void Product_ids_map_both_ways()
    {
        var o = new AppleStoreOptions { Products = new() { ["plus_month"] = "com.secondchapter.app.plus.month", ["plus_week"] = "" } };
        Assert.Equal("com.secondchapter.app.plus.month", o.ProductFor("plus_month"));
        Assert.Null(o.ProductFor("plus_week"));
        Assert.Equal("plus_month", o.PlanFor("com.secondchapter.app.plus.month"));
        Assert.Null(o.PlanFor("com.other.app.product"));
    }
}

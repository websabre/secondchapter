using System.Buffers.Text;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace SecondChapter.Infrastructure.Billing.Apple;

/// <summary>
/// Apple in-app purchase (iOS), owner decision 2026-12-06. See docs/ios.md and docs/billing/apple-iap.md.
/// </summary>
public sealed class AppleStoreOptions
{
    public const string SectionName = "AppleStore";

    /// <summary>Off until the App Store products exist. While off, the iOS plan screen offers nothing to buy.</summary>
    public bool Enabled { get; set; }

    /// <summary>The iOS app's bundle ID. Transactions for any other app are refused.</summary>
    public string BundleId { get; set; } = "com.secondchapter.app";

    /// <summary>
    /// Accept sandbox transactions (TestFlight testers and Apple's App Review buy in the sandbox, against the production
    /// server). They grant the plan but record no money: the amount is 0.
    /// </summary>
    public bool AcceptSandbox { get; set; } = true;

    /// <summary>Plan code → App Store product ID, e.g. plus_month → com.secondchapter.app.plus.month. TODO(owner): App Store Connect.</summary>
    public Dictionary<string, string> Products { get; set; } = new();

    /// <summary>
    /// Development and tests only: extra trusted roots (base64 DER), such as the certificate Xcode's StoreKit testing
    /// signs with, or a test root. Refused in Production, where only Apple's root is trusted.
    /// </summary>
    public List<string> ExtraRootCertificates { get; set; } = [];

    public string? ProductFor(string planCode) => Products.TryGetValue(planCode, out var id) && !string.IsNullOrWhiteSpace(id) ? id : null;

    public string? PlanFor(string? productId) => Products.FirstOrDefault(p => p.Value == productId).Key;
}

/// <summary>
/// Checks data Apple signed (a StoreKit 2 transaction, renewal info, or a server notification): a JWS with ES256 and the
/// certificate chain in its x5c header. The chain must end in Apple Root CA - G3 (pinned below), with Apple's marker
/// extensions on the leaf and intermediate certificates, and the signature must match the leaf's key. Apple publishes no
/// .NET library; this follows its App Store Server Library (Java, Python, Node, Swift) without online revocation checks.
/// </summary>
public sealed class AppleSignedData
{
    /// <summary>SHA-256 of Apple Root CA - G3, as published at https://www.apple.com/certificateauthority/.</summary>
    public const string AppleRootG3Sha256 = "63343ABFB89A6A03EBB57E9B3F5FA7BE7C4F5C756F3017B3A8C488C3653E9179";

    /// <summary>Marker on the leaf certificate (Apple's App Store receipt signing).</summary>
    public const string LeafOid = "1.2.840.113635.100.6.11.1";

    /// <summary>Marker on the intermediate certificate (Apple Worldwide Developer Relations).</summary>
    public const string IntermediateOid = "1.2.840.113635.100.6.2.1";

    private readonly X509Certificate2Collection _roots = [];

    public AppleSignedData(IOptions<AppleStoreOptions> options, IHostEnvironment env)
    {
        _roots.Add(LoadAppleRoot());
        var extra = options.Value.ExtraRootCertificates.Where(c => !string.IsNullOrWhiteSpace(c)).ToList();
        if (extra.Count > 0 && env.IsProduction())
        {
            throw new InvalidOperationException("AppleStore:ExtraRootCertificates is not allowed in Production.");
        }

        foreach (var c in extra)
        {
            _roots.Add(X509CertificateLoader.LoadCertificate(Convert.FromBase64String(c)));
        }
    }

    public static X509Certificate2 LoadAppleRoot()
    {
        using var stream = typeof(AppleSignedData).Assembly.GetManifestResourceStream("AppleRootCA-G3.cer")
            ?? throw new InvalidOperationException("Apple root certificate missing from the build.");
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        var cert = X509CertificateLoader.LoadCertificate(ms.ToArray());
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(cert.RawData)), AppleRootG3Sha256, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The bundled Apple root certificate is not Apple Root CA - G3.");
        }

        return cert;
    }

    /// <summary>The verified payload, or null when the data is malformed, not signed by Apple, or tampered with.</summary>
    public JsonElement? Verify(string? jws)
    {
        try
        {
            return VerifyCore(jws);
        }
        catch (Exception ex) when (ex is FormatException or JsonException or CryptographicException or ArgumentException or InvalidOperationException
            or KeyNotFoundException)
        {
            return null;
        }
    }

    private JsonElement? VerifyCore(string? jws)
    {
        var parts = jws?.Split('.');
        if (parts is not { Length: 3 } || parts.Any(string.IsNullOrEmpty) || jws!.Length > 64 * 1024)
        {
            return null;
        }

        using var header = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[0]));
        if (header.RootElement.GetProperty("alg").GetString() != "ES256"
            || !header.RootElement.TryGetProperty("x5c", out var x5c) || x5c.ValueKind != JsonValueKind.Array || x5c.GetArrayLength() != 3)
        {
            return null;
        }

        var certs = x5c.EnumerateArray().Select(c => X509CertificateLoader.LoadCertificate(Convert.FromBase64String(c.GetString()!))).ToArray();
        using var leaf = certs[0];
        using var intermediate = certs[1];
        certs[2].Dispose(); // the sender's copy of the root is never trusted: only the pinned roots are

        if (leaf.Extensions[LeafOid] is null || intermediate.Extensions[IntermediateOid] is null)
        {
            return null;
        }

        using var payloadDoc = JsonDocument.Parse(Base64Url.DecodeFromChars(parts[1]));
        var payload = payloadDoc.RootElement.Clone();

        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.AddRange(_roots);
        chain.ChainPolicy.ExtraStore.Add(intermediate);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        // As Apple's own libraries do when not checking online: the chain must be valid when Apple signed the data.
        if (payload.TryGetProperty("signedDate", out var signed) && signed.ValueKind == JsonValueKind.Number && signed.TryGetInt64(out var ms))
        {
            chain.ChainPolicy.VerificationTime = DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime;
        }

        if (!chain.Build(leaf) || chain.ChainElements.Count != 3
            || !_roots.Any(r => r.RawData.AsSpan().SequenceEqual(chain.ChainElements[2].Certificate.RawData))
            || !chain.ChainElements[1].Certificate.RawData.AsSpan().SequenceEqual(intermediate.RawData))
        {
            return null;
        }

        using var key = leaf.GetECDsaPublicKey();
        if (key is null)
        {
            return null;
        }

        var signature = Base64Url.DecodeFromChars(parts[2]);
        var signedBytes = Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]);
        return key.VerifyData(signedBytes, signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation) ? payload : null;
    }
}

/// <summary>The fields of a verified App Store transaction this server uses (Apple's JWSTransactionDecodedPayload).</summary>
public sealed record AppleTransaction(
    string TransactionId,
    string OriginalTransactionId,
    string BundleId,
    string ProductId,
    string Environment,
    DateTimeOffset PurchaseDate,
    DateTimeOffset? ExpiresDate,
    DateTimeOffset? RevocationDate,
    Guid? AppAccountToken,
    long? PriceMilli,
    string? Currency)
{
    public static AppleTransaction? From(JsonElement p)
    {
        string? Str(string name) => p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        long? Long(string name) => p.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) ? n : null;
        DateTimeOffset? Date(string name) => Long(name) is { } ms ? DateTimeOffset.FromUnixTimeMilliseconds(ms) : null;

        var id = Str("transactionId");
        var original = Str("originalTransactionId");
        var bundle = Str("bundleId");
        var product = Str("productId");
        var environment = Str("environment");
        var purchased = Date("purchaseDate");
        if (id is null || original is null || bundle is null || product is null || environment is null || purchased is null)
        {
            return null;
        }

        return new AppleTransaction(id, original, bundle, product, environment, purchased.Value, Date("expiresDate"), Date("revocationDate"),
            Guid.TryParse(Str("appAccountToken"), out var token) ? token : null, Long("price"), Str("currency"));
    }

    /// <summary>What the member paid, in paise: Apple's price is in thousandths of the currency. 0 in the sandbox or in another currency.</summary>
    public long AmountPaise => Environment == "Production" && Currency == "INR" && PriceMilli is { } milli ? milli / 10 : 0;
}

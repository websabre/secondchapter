using System.Buffers.Text;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using SecondChapter.Infrastructure.Billing.Apple;

namespace SecondChapter.Tests.Apple;

/// <summary>
/// Signs data the way the App Store does (JWS, ES256, x5c chain leaf → intermediate → root, Apple's marker OIDs), with a
/// test root instead of Apple's. Trust the root with AppleStore:ExtraRootCertificates. Shared by the unit and API tests.
/// </summary>
public sealed class AppleTestSigner : IDisposable
{
    private static readonly byte[] DerNull = [0x05, 0x00];

    public X509Certificate2 Root { get; }
    public X509Certificate2 Intermediate { get; }
    public X509Certificate2 Leaf { get; }
    private readonly ECDsa _leafKey;

    public string RootBase64 => Convert.ToBase64String(Root.RawData);

    public AppleTestSigner(bool leafMarker = true, bool intermediateMarker = true, string name = "Test")
    {
        var from = DateTimeOffset.UtcNow.AddYears(-1);
        var to = DateTimeOffset.UtcNow.AddYears(5);

        using var rootKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var rootReq = new CertificateRequest($"CN={name} Root CA", rootKey, HashAlgorithmName.SHA256);
        rootReq.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        rootReq.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        rootReq.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(rootReq.PublicKey, false));
        Root = rootReq.CreateSelfSigned(from, to);

        using var interKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var interReq = new CertificateRequest($"CN={name} WWDR", interKey, HashAlgorithmName.SHA256);
        interReq.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, true, 0, true));
        interReq.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        interReq.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(interReq.PublicKey, false));
        interReq.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(Root, true, false));
        if (intermediateMarker)
        {
            interReq.CertificateExtensions.Add(new X509Extension(AppleSignedData.IntermediateOid, DerNull, false));
        }

        using var interPublic = interReq.Create(Root, from, to, [1]);
        Intermediate = interPublic.CopyWithPrivateKey(interKey);

        _leafKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var leafReq = new CertificateRequest($"CN={name} StoreKit", _leafKey, HashAlgorithmName.SHA256);
        leafReq.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        leafReq.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        leafReq.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(Intermediate, true, false));
        if (leafMarker)
        {
            leafReq.CertificateExtensions.Add(new X509Extension(AppleSignedData.LeafOid, DerNull, false));
        }

        Leaf = leafReq.Create(Intermediate, from, to, [2]);
    }

    public string Sign(object payload, string alg = "ES256")
    {
        var header = new { alg, x5c = new[] { Leaf, Intermediate, Root }.Select(c => Convert.ToBase64String(c.RawData)).ToArray() };
        var h = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(header));
        var p = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(payload));
        var sig = _leafKey.SignData(Encoding.ASCII.GetBytes(h + "." + p), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return h + "." + p + "." + Base64Url.EncodeToString(sig);
    }

    /// <summary>A StoreKit 2 transaction payload with Apple's field names; dates in Unix milliseconds.</summary>
    public static Dictionary<string, object?> Transaction(string transactionId, string productId, Guid? account, DateTimeOffset purchased,
        DateTimeOffset? expires = null, string originalTransactionId = "", string environment = "Sandbox", string bundleId = "com.secondchapter.app",
        long? price = null, string? currency = "INR", DateTimeOffset? revoked = null) => new()
    {
        ["transactionId"] = transactionId,
        ["originalTransactionId"] = originalTransactionId.Length > 0 ? originalTransactionId : transactionId,
        ["bundleId"] = bundleId,
        ["productId"] = productId,
        ["purchaseDate"] = purchased.ToUnixTimeMilliseconds(),
        ["expiresDate"] = expires?.ToUnixTimeMilliseconds(),
        ["revocationDate"] = revoked?.ToUnixTimeMilliseconds(),
        ["appAccountToken"] = account?.ToString(),
        ["environment"] = environment,
        ["price"] = price,
        ["currency"] = currency,
        ["type"] = expires is null ? "Non-Renewing Subscription" : "Auto-Renewable Subscription",
        ["signedDate"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
    };

    /// <summary>An App Store Server Notification (version 2) carrying a signed transaction.</summary>
    public string Notification(string type, string? subtype, string signedTransaction, string uuid, string bundleId = "com.secondchapter.app") =>
        Sign(new Dictionary<string, object?>
        {
            ["notificationType"] = type,
            ["subtype"] = subtype,
            ["notificationUUID"] = uuid,
            ["version"] = "2.0",
            ["signedDate"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            ["data"] = new Dictionary<string, object?>
            {
                ["bundleId"] = bundleId,
                ["environment"] = "Sandbox",
                ["signedTransactionInfo"] = signedTransaction,
            },
        });

    public void Dispose()
    {
        _leafKey.Dispose();
        Leaf.Dispose();
        Intermediate.Dispose();
        Root.Dispose();
    }
}

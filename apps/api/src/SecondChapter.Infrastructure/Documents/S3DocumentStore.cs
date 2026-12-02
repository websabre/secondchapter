using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SecondChapter.Application.Abstractions;

namespace SecondChapter.Infrastructure.Documents;

public sealed class DocumentsOptions
{
    public const string SectionName = "Documents";

    /// <summary>Private bucket for verification documents. Lifecycle rule as a backstop: docs/deploy.md.</summary>
    public string Bucket { get; set; } = string.Empty;

    /// <summary>S3-compatible endpoint (provider object storage in India; S3Mock locally).</summary>
    public string ServiceUrl { get; set; } = string.Empty;

    public string Region { get; set; } = "ap-south-1";
    public string AccessKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
    public bool ForcePathStyle { get; set; } = true;

    /// <summary>Base64 32-byte master keys, by id. Secret. Keep old ids until their documents are gone.</summary>
    public Dictionary<string, string> MasterKeys { get; set; } = [];

    public string CurrentKeyId { get; set; } = "k1";

    /// <summary>Days a rejected case's documents are kept for an appeal. TODO(counsel): confirm (placeholder).</summary>
    public int RejectedRetentionDays { get; set; } = 30;

    /// <summary>Objects with no live document row are removed once older than this (upload races finish first).</summary>
    public int OrphanGraceHours { get; set; } = 24;

    /// <summary>Create the bucket at startup (local and tests only).</summary>
    public bool CreateBucket { get; set; }
}

/// <summary>Encrypts before upload and decrypts after download. Object names are random and meaningless.</summary>
internal sealed class S3DocumentStore(IAmazonS3 s3, DocumentCipher cipher, IOptions<DocumentsOptions> options, ILogger<S3DocumentStore> logger)
    : IDocumentStore
{
    private string Bucket => options.Value.Bucket;

    public async Task PutAsync(string key, byte[] plaintext, string contentType, CancellationToken cancellationToken = default)
    {
        var encrypted = cipher.Encrypt(plaintext);
        using var stream = new MemoryStream(encrypted);
        await s3.PutObjectAsync(new PutObjectRequest
        {
            BucketName = Bucket,
            Key = key,
            InputStream = stream,
            ContentType = "application/octet-stream", // the real type stays in the database, not in storage
        }, cancellationToken);
    }

    public async Task<byte[]?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            using var response = await s3.GetObjectAsync(Bucket, key, cancellationToken);
            using var buffer = new MemoryStream();
            await response.ResponseStream.CopyToAsync(buffer, cancellationToken);
            return cipher.Decrypt(buffer.ToArray());
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public async Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        await s3.DeleteObjectAsync(Bucket, key, cancellationToken);
        logger.LogInformation("Verification document object deleted");
    }

    public async Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            await s3.GetObjectMetadataAsync(Bucket, key, cancellationToken);
            return true;
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return false;
        }
    }

    public async Task<IReadOnlyList<string>> ListOlderThanAsync(string prefix, DateTimeOffset cutoff, CancellationToken cancellationToken = default)
    {
        var keys = new List<string>();
        string? token = null;
        do
        {
            var page = await s3.ListObjectsV2Async(new ListObjectsV2Request { BucketName = Bucket, Prefix = prefix, ContinuationToken = token }, cancellationToken);
            keys.AddRange((page.S3Objects ?? []).Where(o => o.LastModified is { } m && new DateTimeOffset(m.ToUniversalTime()) < cutoff).Select(o => o.Key));
            token = page.IsTruncated == true ? page.NextContinuationToken : null;
        }
        while (token is not null);

        return keys;
    }

    public static IAmazonS3 CreateClient(DocumentsOptions o) => new AmazonS3Client(
        new BasicAWSCredentials(o.AccessKey, o.SecretKey),
        new AmazonS3Config
        {
            ServiceURL = o.ServiceUrl,
            ForcePathStyle = o.ForcePathStyle,
            AuthenticationRegion = o.Region,
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        });
}

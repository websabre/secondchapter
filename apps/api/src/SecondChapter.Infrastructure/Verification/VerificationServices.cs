using Amazon.S3;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SecondChapter.Application.Abstractions;
using SecondChapter.Infrastructure.Documents;
using SecondChapter.Infrastructure.Jobs;

namespace SecondChapter.Infrastructure.Verification;

/// <summary>Whether Clear-to-Match can run here (storage, keys and an identity provider configured).</summary>
public sealed record VerificationAvailability(bool Enabled, string? Reason);

public static class VerificationServices
{
    public static IServiceCollection AddVerification(this IServiceCollection services, IConfiguration configuration, IHostEnvironment env)
    {
        services.Configure<DocumentsOptions>(configuration.GetSection(DocumentsOptions.SectionName));
        var docs = configuration.GetSection(DocumentsOptions.SectionName).Get<DocumentsOptions>() ?? new DocumentsOptions();
        var provider = configuration["Verification:IdentityProvider"] ?? "none";

        services.AddScoped<IIdentityChangeListener, VerificationIdentityListener>();
        services.AddSingleton<IDocumentOcr, NoDocumentOcr>(); // TODO(owner): OCR provider

        string? problem = null;
        if (docs.Bucket.Length == 0 || docs.ServiceUrl.Length == 0)
        {
            problem = "Document storage is not configured.";
        }
        else if (!docs.MasterKeys.TryGetValue(docs.CurrentKeyId, out var key) || Convert.FromBase64String(key).Length != 32)
        {
            problem = "Documents:MasterKeys must hold a base64 32-byte key for CurrentKeyId.";
        }
        else if (provider != "fake" || env.IsProduction())
        {
            // TODO(owner): ID/selfie-liveness provider not chosen. The fake provider is refused in Production.
            problem = "No identity-check provider is configured.";
        }

        services.AddSingleton(new VerificationAvailability(problem is null, problem));
        if (problem is not null)
        {
            // Members get a clear "not available yet" answer; nothing half-works.
            if (docs.Bucket.Length > 0 && docs.MasterKeys.Count > 0)
            {
                RegisterStorage(services, docs); // erasure and retention still work if storage exists
            }

            return services;
        }

        RegisterStorage(services, docs);
        services.AddSingleton<IIdentityCheckProvider, FakeIdentityCheckProvider>();
        return services;
    }

    private static void RegisterStorage(IServiceCollection services, DocumentsOptions docs)
    {
        var keys = docs.MasterKeys.ToDictionary(k => k.Key, k => Convert.FromBase64String(k.Value));
        services.AddSingleton(new DocumentCipher(keys, docs.CurrentKeyId));
        services.AddSingleton<IAmazonS3>(_ => S3DocumentStore.CreateClient(docs));
        services.AddSingleton<IDocumentStore, S3DocumentStore>();
        services.AddScoped<VerificationDocumentJob>();
        services.AddScoped<IMemberDataEraser, VerificationMemberEraser>();
        services.AddScoped<IMemberDataEraser, Profiles.PhotoMemberEraser>();
        if (docs.CreateBucket)
        {
            services.AddHostedService<BucketInitializer>();
        }
    }

    /// <summary>
    /// Local and tests only: creates the private bucket if missing. Storage may start after the API, so it
    /// retries for about a minute and never stops the API from starting.
    /// </summary>
    private sealed class BucketInitializer(
        IAmazonS3 s3, Microsoft.Extensions.Options.IOptions<DocumentsOptions> options,
        Microsoft.Extensions.Logging.ILogger<BucketInitializer> logger) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancellationToken)
        {
            var bucket = options.Value.Bucket;
            for (var attempt = 1; attempt <= 30; attempt++)
            {
                try
                {
                    var buckets = await s3.ListBucketsAsync(cancellationToken);
                    if (buckets.Buckets?.Any(b => b.BucketName == bucket) != true)
                    {
                        await s3.PutBucketAsync(bucket, cancellationToken);
                    }

                    return;
                }
                catch (Exception ex) when (ex is HttpRequestException or AmazonS3Exception or Amazon.Runtime.AmazonServiceException)
                {
                    Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(logger, "Document storage not ready (attempt {Attempt})", attempt);
                    await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
                }
            }

            Microsoft.Extensions.Logging.LoggerExtensions.LogError(logger, "Document storage did not become ready; verification uploads will fail");
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}

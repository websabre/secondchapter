using Hangfire;
using Hangfire.PostgreSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace SecondChapter.Infrastructure.Jobs;

/// <summary>
/// Hangfire (LGPL-3.0, named in the project stack) with PostgreSQL storage in its own "hangfire" schema.
/// The job server runs inside the API process (one deployable). Jobs:Enabled=false turns the server off
/// (tests, or a second API replica that should not run jobs).
/// </summary>
public static class BackgroundJobs
{
    public static IServiceCollection AddBackgroundJobs(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<StaffAuditOptions>(configuration.GetSection(StaffAuditOptions.SectionName));
        services.AddScoped<StaffIpRetentionJob>();
        services.AddScoped<MemberDeletionJob>();
        services.AddScoped<RequestExpiryJob>();
        services.AddScoped<SupportEscalationJob>();
        services.AddScoped<SubscriptionExpiryJob>();
        services.AddScoped<RenewalReminderJob>();
        services.AddScoped<PilotEndingJob>();
        services.AddScoped<DataRetentionJob>();
        services.Configure<RetentionOptions>(configuration.GetSection(RetentionOptions.SectionName));
        services.Configure<Messaging.SupportOptions>(configuration.GetSection(Messaging.SupportOptions.SectionName));

        if (!configuration.GetValue("Jobs:Enabled", true))
        {
            services.AddSingleton<RecordingJobScheduler>();
            services.AddSingleton<IJobScheduler>(sp => sp.GetRequiredService<RecordingJobScheduler>());
            return services;
        }

        services.AddSingleton<IJobScheduler, HangfireJobScheduler>();

        var connectionString = DependencyInjection.PostgresConnectionString(configuration, "Database:JobsMaxPoolSize", 10);
        services.AddHangfire(c => c
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(o => o.UseNpgsqlConnection(connectionString),
                new PostgreSqlStorageOptions { SchemaName = "hangfire", PrepareSchemaIfNecessary = true }));
        services.AddHangfireServer(o => o.WorkerCount = 2);
        services.AddHostedService<RecurringJobsRegistration>();
        return services;
    }
}

/// <summary>Registers (or updates) recurring jobs once the job server starts.</summary>
internal sealed class RecurringJobsRegistration(
    IRecurringJobManager jobs, Verification.VerificationAvailability verification, IServiceProvider services)
    : Microsoft.Extensions.Hosting.IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var storageRegistered = services.GetService(typeof(SecondChapter.Application.Abstractions.IDocumentStore)) is not null;
        jobs.AddOrUpdate<StaffIpRetentionJob>("staff-ip-retention", j => j.RunAsync(CancellationToken.None), Cron.Daily(2, 30));
        jobs.AddOrUpdate<MemberDeletionJob>("member-deletion-sweep", j => j.SweepAsync(CancellationToken.None), Cron.Hourly(15));
        jobs.AddOrUpdate<RequestExpiryJob>("request-expiry", j => j.RunAsync(CancellationToken.None), Cron.Daily(1, 0));
        jobs.AddOrUpdate<SupportEscalationJob>("support-escalation", j => j.RunAsync(CancellationToken.None), "*/15 * * * *");
        jobs.AddOrUpdate<Ops.AlertsJob>("alerts", j => j.RunAsync(CancellationToken.None), "*/5 * * * *");
        jobs.AddOrUpdate<Ops.HealthReportJob>("daily-health-report", j => j.RunAsync(CancellationToken.None), Cron.Daily(2, 30)); // 08:00 IST
        jobs.AddOrUpdate<DataRetentionJob>("data-retention", j => j.RunAsync(CancellationToken.None), Cron.Daily(3, 15));
        jobs.AddOrUpdate<SubscriptionExpiryJob>("subscription-expiry", j => j.RunAsync(CancellationToken.None), Cron.Hourly(5));
        jobs.AddOrUpdate<RenewalReminderJob>("renewal-reminder", j => j.RunAsync(CancellationToken.None), Cron.Hourly(20));
        jobs.AddOrUpdate<PilotEndingJob>("pilot-ending", j => j.RunAsync(CancellationToken.None), Cron.Daily(4, 30)); // 10:00 IST
        if (verification.Enabled || storageRegistered)
        {
            jobs.AddOrUpdate<Verification.VerificationDocumentJob>("verification-document-sweep", j => j.SweepAsync(CancellationToken.None), Cron.Hourly(45));
        }
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

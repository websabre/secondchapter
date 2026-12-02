using System.Collections.Concurrent;
using Hangfire;

namespace SecondChapter.Infrastructure.Jobs;

/// <summary>Queues background work. Hangfire in normal runs; an in-memory recorder when jobs are disabled.</summary>
public interface IJobScheduler
{
    void EnqueueMemberDeletion(Guid memberId);
}

internal sealed class HangfireJobScheduler(IBackgroundJobClient jobs) : IJobScheduler
{
    public void EnqueueMemberDeletion(Guid memberId) =>
        jobs.Enqueue<MemberDeletionJob>(j => j.RunAsync(memberId, CancellationToken.None));
}

/// <summary>Jobs:Enabled=false (tests): records what would have been queued; tests run the job directly.</summary>
public sealed class RecordingJobScheduler : IJobScheduler
{
    public ConcurrentQueue<Guid> MemberDeletions { get; } = new();

    public void EnqueueMemberDeletion(Guid memberId) => MemberDeletions.Enqueue(memberId);
}

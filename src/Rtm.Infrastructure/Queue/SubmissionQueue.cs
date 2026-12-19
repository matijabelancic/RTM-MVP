using Microsoft.EntityFrameworkCore;
using Rtm.Domain.Submissions;
using Rtm.Infrastructure.Persistence;

namespace Rtm.Infrastructure.Queue;

/// <summary>
/// Durable work queue on the submissions table using <c>FOR UPDATE SKIP LOCKED</c>: any number of workers can
/// claim work concurrently without double-processing, and a crashed worker's job is re-claimed after the lease.
/// Swap for a broker behind this interface if throughput requires it.
/// </summary>
public interface ISubmissionQueue
{
    Task<Submission?> ClaimNextAsync(CancellationToken ct);

    Task<QueueStatistics> GetStatisticsAsync(CancellationToken ct);
}

public sealed record QueueStatistics(int Waiting, int InProgress, TimeSpan OldestWaitingAge);

public sealed class SubmissionQueueOptions
{
    public const string Section = "Worker";

    /// <summary>How long a claim is valid before another worker may take the job over.</summary>
    public TimeSpan Lease { get; set; } = TimeSpan.FromMinutes(10);

    public int MaxAttempts { get; set; } = 3;

    public int Parallelism { get; set; } = 2;

    public TimeSpan IdleDelay { get; set; } = TimeSpan.FromSeconds(2);

    public bool Enabled { get; set; } = true;
}

public sealed class PostgresSubmissionQueue(RtmDbContext db, TimeProvider time, Microsoft.Extensions.Options.IOptions<SubmissionQueueOptions> options)
    : ISubmissionQueue
{
    public async Task<Submission?> ClaimNextAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var leaseExpired = now - options.Value.Lease;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var candidates = await db.Submissions
            .FromSql($"""
                SELECT * FROM submissions
                WHERE status = 'Received' OR (status = 'Validating' AND claimed_at < {leaseExpired})
                ORDER BY received_at
                LIMIT 1
                FOR UPDATE SKIP LOCKED
                """)
            .AsTracking()
            .ToListAsync(ct);

        var submission = candidates.FirstOrDefault();
        if (submission is null)
        {
            await tx.RollbackAsync(ct);
            return null;
        }

        submission.Claim(now);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return submission;
    }

    public async Task<QueueStatistics> GetStatisticsAsync(CancellationToken ct)
    {
        var waiting = await db.Submissions.CountAsync(s => s.Status == SubmissionStatus.Received, ct);
        var inProgress = await db.Submissions.CountAsync(s => s.Status == SubmissionStatus.Validating, ct);
        var oldest = await db.Submissions
            .Where(s => s.Status == SubmissionStatus.Received)
            .OrderBy(s => s.ReceivedAt)
            .Select(s => (DateTimeOffset?)s.ReceivedAt)
            .FirstOrDefaultAsync(ct);
        var age = oldest is null ? TimeSpan.Zero : time.GetUtcNow() - oldest.Value;
        return new QueueStatistics(waiting, inProgress, age);
    }
}

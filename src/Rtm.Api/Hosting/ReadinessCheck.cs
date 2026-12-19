using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Rtm.Api.Worker;
using Rtm.Infrastructure.Persistence;
using Rtm.Infrastructure.Queue;
using Rtm.Infrastructure.Storage;

namespace Rtm.Api.Hosting;

/// <summary>/health/ready: database reachable, blob store writable, worker loop alive.</summary>
public sealed class ReadinessCheck(
    RtmDbContext db,
    IOptions<BlobStoreOptions> blobOptions,
    IOptions<SubmissionQueueOptions> workerOptions,
    WorkerHeartbeat heartbeat) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!await db.Database.CanConnectAsync(cancellationToken))
        {
            return HealthCheckResult.Unhealthy("PostgreSQL is not reachable.");
        }

        try
        {
            var root = Path.GetFullPath(blobOptions.Value.RootPath);
            Directory.CreateDirectory(root);
            var probe = Path.Combine(root, $".probe-{Guid.NewGuid():N}");
            await File.WriteAllTextAsync(probe, "ok", cancellationToken);
            File.Delete(probe);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return HealthCheckResult.Unhealthy("Blob store is not writable.", ex);
        }

        if (workerOptions.Value.Enabled && heartbeat.SinceLastBeat > TimeSpan.FromSeconds(60))
        {
            return HealthCheckResult.Unhealthy($"Worker heartbeat is {heartbeat.SinceLastBeat.TotalSeconds:F0}s old.");
        }

        return HealthCheckResult.Healthy();
    }
}

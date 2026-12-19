using Microsoft.EntityFrameworkCore;

namespace Rtm.Infrastructure.Persistence;

/// <summary>
/// Coordinates design edits with publishing without serializing designers against each other:
/// every design edit holds a SHARE lock on the version row (many editors at once, per-table optimistic
/// concurrency decides conflicts); publishing takes an UPDATE lock, waiting for in-flight edits and blocking new ones.
/// Call inside a transaction.
/// </summary>
public static class VersionLocks
{
    public static Task ForEditAsync(this RtmDbContext db, Guid versionId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM template_versions WHERE \"Id\" = {versionId} FOR SHARE", ct);

    public static Task ForPublishAsync(this RtmDbContext db, Guid versionId, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT 1 FROM template_versions WHERE \"Id\" = {versionId} FOR UPDATE", ct);
}

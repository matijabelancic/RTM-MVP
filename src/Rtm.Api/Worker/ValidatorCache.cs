using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Rtm.Generation;
using Rtm.Infrastructure.Persistence;
using Rtm.Infrastructure.Storage;
using Rtm.Validation;

namespace Rtm.Api.Worker;

/// <summary>
/// One compiled <see cref="PackageValidator"/> per package hash. Packages are immutable, so entries never go stale.
/// The stored artefacts are re-hashed on load: a tampered or corrupted package is refused (integrity check).
/// </summary>
public sealed class ValidatorCache
{
    private readonly ConcurrentDictionary<string, Lazy<Task<PackageValidator>>> _validators = new(StringComparer.Ordinal);

    public async Task<PackageValidator> GetAsync(Guid templateVersionId, string sha256, RtmDbContext db, IBlobStore blobs, CancellationToken ct)
    {
        var lazy = _validators.GetOrAdd(sha256, _ => new Lazy<Task<PackageValidator>>(() => LoadAsync(templateVersionId, sha256, db, blobs, ct)));
        try
        {
            return await lazy.Value;
        }
        catch
        {
            _validators.TryRemove(sha256, out _); // allow a retry after a transient failure
            throw;
        }
    }

    private static async Task<PackageValidator> LoadAsync(Guid templateVersionId, string sha256, RtmDbContext db, IBlobStore blobs, CancellationToken ct)
    {
        var package = await db.Packages.AsNoTracking().FirstOrDefaultAsync(p => p.TemplateVersionId == templateVersionId, ct)
                      ?? throw new InvalidOperationException($"No published package for template version {templateVersionId}.");
        if (package.Sha256 != sha256)
        {
            throw new InvalidOperationException($"Package hash mismatch for {templateVersionId}: expected {sha256}, stored {package.Sha256}.");
        }

        var definition = await ReadAllAsync(blobs, package.DefinitionBlobKey, ct);
        var xsd = await ReadAllAsync(blobs, package.XsdBlobKey, ct);
        var actual = PackageGenerator.Hash(definition, xsd);
        if (actual != sha256)
        {
            throw new InvalidOperationException($"Package {sha256} failed its integrity check (computed {actual}).");
        }

        var version = await db.VersionGraph().AsNoTracking().FirstAsync(v => v.Id == templateVersionId, ct);
        return PackageValidator.Create(version, xsd);
    }

    private static async Task<byte[]> ReadAllAsync(IBlobStore blobs, string key, CancellationToken ct)
    {
        await using var stream = await blobs.OpenReadAsync(key, ct);
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }
}

/// <summary>Liveness of the worker loops, used by the readiness check.</summary>
public sealed class WorkerHeartbeat(TimeProvider time)
{
    private long _lastBeatTicks = time.GetUtcNow().UtcTicks;

    public void Beat() => Interlocked.Exchange(ref _lastBeatTicks, time.GetUtcNow().UtcTicks);

    public TimeSpan SinceLastBeat => time.GetUtcNow() - new DateTimeOffset(Interlocked.Read(ref _lastBeatTicks), TimeSpan.Zero);
}

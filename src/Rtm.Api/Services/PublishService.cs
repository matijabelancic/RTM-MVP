using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Rtm.Api.Observability;
using Rtm.Domain.Common;
using Rtm.Domain.Dictionary;
using Rtm.Domain.Submissions;
using Rtm.Domain.Templates;
using Rtm.Generation;
using Rtm.Infrastructure.Persistence;
using Rtm.Infrastructure.Storage;

namespace Rtm.Api.Services;

/// <summary>
/// Publish use case (design §2.3): lock → validate design → snapshot code lists → generate → store → freeze.
/// All-or-nothing on the database side (D-08). Artefacts are content-addressed, so a blob written by a
/// publish whose transaction later fails is harmless and is reused on retry.
/// </summary>
public sealed class PublishService(RtmDbContext db, IBlobStore blobs, TimeProvider time, ILogger<PublishService> logger)
{
    public async Task<PublishedPackage> PublishAsync(Guid versionId, string user, CancellationToken ct)
    {
        using var activity = RtmTelemetry.Source.StartActivity("template.publish");
        var started = Stopwatch.GetTimestamp();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.ForPublishAsync(versionId, ct);
        var version = await db.VersionGraph().FirstOrDefaultAsync(v => v.Id == versionId, ct)
                      ?? throw new KeyNotFoundException($"Template version {versionId} not found.");
        activity?.SetTag("report.code", version.ReportCode);
        activity?.SetTag("template.version", version.Number.ToString());
        version.EnsureDraft();

        var codeLists = await SnapshotCodeListsAsync(version, ct);
        GeneratedPackage generated;
        try
        {
            generated = PackageGenerator.Generate(version, codeLists);
        }
        catch (DomainException ex)
        {
            RtmTelemetry.PublishFailures.Add(1, new KeyValuePair<string, object?>("reason", "design"));
            Log.PublishRejected(logger, version.ReportCode, version.Number.ToString(), ex.Details.Count);
            throw;
        }

        var definitionKey = PublishedPackage.KeyFor(version.ReportCode, version.Major, version.Minor, generated.Sha256, "definition.xml");
        var xsdKey = PublishedPackage.KeyFor(version.ReportCode, version.Major, version.Minor, generated.Sha256, "schema.xsd");
        await PutIfMissingAsync(definitionKey, generated.DefinitionXml, ct);
        await PutIfMissingAsync(xsdKey, generated.Xsd, ct);

        var now = time.GetUtcNow();
        version.MarkPublished(generated.Sha256, user, now);
        var package = new PublishedPackage(
            version.Id, version.ReportCode, version.Major, version.Minor, generated.Sha256,
            definitionKey, generated.DefinitionXml.LongLength, xsdKey, generated.Xsd.LongLength, user, now);
        db.Packages.Add(package);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var elapsed = Stopwatch.GetElapsedTime(started);
        RtmTelemetry.PublishDuration.Record(elapsed.TotalSeconds);
        Log.PublishSucceeded(logger, version.ReportCode, version.Number.ToString(), generated.Sha256, (long)elapsed.TotalMilliseconds);
        return package;
    }

    /// <summary>Snapshots the referenced code lists at the version's ValidFrom (ADR-4).</summary>
    public async Task<IReadOnlyDictionary<string, CodeListSnapshot>> SnapshotCodeListsAsync(TemplateVersion version, CancellationToken ct)
    {
        var referenced = version.ReferencedCodeLists().ToList();
        var lists = await db.CodeLists.AsNoTracking().Where(c => referenced.Contains(c.Code)).ToListAsync(ct);
        return lists.ToDictionary(c => c.Code, c => c.SnapshotAt(version.ValidFrom), StringComparer.Ordinal);
    }

    private async Task PutIfMissingAsync(string key, byte[] content, CancellationToken ct)
    {
        if (await blobs.ExistsAsync(key, ct))
        {
            return;
        }

        using var stream = new MemoryStream(content, writable: false);
        await blobs.PutAsync(key, stream, ct);
    }
}

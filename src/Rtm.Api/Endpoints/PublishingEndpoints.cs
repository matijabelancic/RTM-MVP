using System.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Rtm.Api.Contracts;
using Rtm.Api.Hosting;
using Rtm.Api.Observability;
using Rtm.Api.Services;
using Rtm.Domain.Common;
using Rtm.Domain.Submissions;
using Rtm.Domain.Templates;
using Rtm.Infrastructure.Persistence;
using Rtm.Infrastructure.Storage;

namespace Rtm.Api.Endpoints;

public static class PublishingEndpoints
{
    public static IEndpointRouteBuilder MapPublishingEndpoints(this IEndpointRouteBuilder app, IConfiguration configuration)
    {
        var versions = app.MapGroup("/api/versions/{versionId:guid}").WithTags("Publishing");

        versions.MapPost("/publish", async (Guid versionId, PublishService publisher, HttpContext http, CancellationToken ct) =>
        {
            var package = await publisher.PublishAsync(versionId, http.User.UserName(), ct);
            return Results.Ok(package.ToDto());
        }).RequireAuthorization(Policies.Publisher)
          .WithSummary("Validate the design, generate definition XML + XSD, hash, store and freeze the version");

        versions.MapGet("/package", async (Guid versionId, RtmDbContext db, CancellationToken ct) =>
            await db.Packages.AsNoTracking().FirstOrDefaultAsync(p => p.TemplateVersionId == versionId, ct) is { } p
                ? Results.Ok(p.ToDto())
                : Results.NotFound()).RequireAuthorization(Policies.Reader);

        // Submitters download the XSD to validate locally before uploading.
        versions.MapGet("/package/xsd", (Guid versionId, RtmDbContext db, IBlobStore blobs, CancellationToken ct) =>
            Download(versionId, db, blobs, p => p.XsdBlobKey, "schema.xsd", ct)).RequireAuthorization(Policies.Reader);

        versions.MapGet("/package/definition", (Guid versionId, RtmDbContext db, IBlobStore blobs, CancellationToken ct) =>
            Download(versionId, db, blobs, p => p.DefinitionBlobKey, "definition.xml", ct)).RequireAuthorization(Policies.Reader);

        versions.MapPost("/retire", async (Guid versionId, RtmDbContext db, CancellationToken ct) =>
        {
            var version = await db.TemplateVersions.FirstOrDefaultAsync(v => v.Id == versionId, ct)
                          ?? throw new KeyNotFoundException($"Template version {versionId} not found.");
            version.Retire();
            await db.SaveChangesAsync(ct);
            return Results.Ok(version.ToSummary());
        }).RequireAuthorization(Policies.Publisher)
          .WithSummary("Stop accepting new submissions for this version (old submissions stay valid against it)");

        var maxBytes = configuration.GetValue<long>("Submissions:MaxBytes", 200L * 1024 * 1024);
        var submissions = app.MapGroup("/api").WithTags("Submissions");

        submissions.MapPost("/reports/{code}/versions/{version}/submissions", async (
            string code, string version, HttpContext http, RtmDbContext db, IBlobStore blobs, TimeProvider time,
            ILogger<Submission> logger, CancellationToken ct) =>
        {
            var number = VersionNumber.Parse(version);
            var template = await db.TemplateVersions.AsNoTracking()
                               .FirstOrDefaultAsync(v => v.ReportCode == code && v.Major == number.Major && v.Minor == number.Minor, ct)
                           ?? throw new KeyNotFoundException($"Template {code} {number} not found.");
            if (template.Status != TemplateStatus.Published)
            {
                throw new DomainException($"Template {code} {number} is {template.Status}; submissions are accepted only for published versions.");
            }

            var sizeFeature = http.Features.Get<IHttpMaxRequestBodySizeFeature>();
            if (sizeFeature is { IsReadOnly: false })
            {
                sizeFeature.MaxRequestBodySize = maxBytes;
            }

            var traceParent = Activity.Current?.Id;
            var submission = new Submission(template.Id, code, template.ContentHash!, http.User.UserName(), traceParent, time.GetUtcNow());

            // Stream straight to object storage: tens of MB are never buffered in memory.
            var size = await blobs.PutAsync(submission.BlobKey, http.Request.Body, ct);
            submission.RecordSize(size);
            db.Submissions.Add(submission);
            await db.SaveChangesAsync(ct);

            RtmTelemetry.SubmissionsReceived.Add(1, new KeyValuePair<string, object?>("report", code), new KeyValuePair<string, object?>("version", number.ToString()));
            RtmTelemetry.SubmissionSize.Record(size, new KeyValuePair<string, object?>("report", code));
            Log.SubmissionReceived(logger, submission.Id, code, number.ToString(), size);

            var location = $"/api/submissions/{submission.Id}";
            return Results.Accepted(location, new SubmissionAcceptedDto(submission.Id, submission.Status.ToString(), location));
        }).RequireAuthorization(Policies.Submitter)
          .Accepts<Stream>("application/xml", "text/xml")
          .WithSummary("Upload a report XML (request body). Validation runs asynchronously; poll the returned location.");

        submissions.MapGet("/submissions/{id:guid}", async (Guid id, RtmDbContext db, CancellationToken ct) =>
            await db.Submissions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id, ct) is { } s
                ? Results.Ok(s.ToDto())
                : Results.NotFound()).RequireAuthorization(Policies.Submitter);

        return app;
    }

    private static async Task<IResult> Download(
        Guid versionId, RtmDbContext db, IBlobStore blobs, Func<PublishedPackage, string> key, string fileName, CancellationToken ct)
    {
        var package = await db.Packages.AsNoTracking().FirstOrDefaultAsync(p => p.TemplateVersionId == versionId, ct);
        if (package is null)
        {
            return Results.NotFound();
        }

        var stream = await blobs.OpenReadAsync(key(package), ct);
        return Results.Stream(
            stream,
            "application/xml",
            $"{package.ReportCode}_{package.Major}.{package.Minor}_{fileName}",
            entityTag: new Microsoft.Net.Http.Headers.EntityTagHeaderValue($"\"{package.Sha256}\""));
    }
}

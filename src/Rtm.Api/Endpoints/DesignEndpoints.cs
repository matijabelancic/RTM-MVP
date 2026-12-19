using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Rtm.Api.Contracts;
using Rtm.Api.Hosting;
using Rtm.Api.Observability;
using Rtm.Api.Services;
using Rtm.Domain.Templates;
using Rtm.Infrastructure.Persistence;

namespace Rtm.Api.Endpoints;

/// <summary>Reports, template versions and their design (forms, fields, tables, rules).</summary>
public static class DesignEndpoints
{
    public static IEndpointRouteBuilder MapDesignEndpoints(this IEndpointRouteBuilder app)
    {
        var reports = app.MapGroup("/api/reports").WithTags("Reports").RequireAuthorization(Policies.Designer);

        reports.MapGet("/", async (RtmDbContext db, CancellationToken ct) =>
        {
            var all = await db.Reports.AsNoTracking().OrderBy(r => r.Code).ToListAsync(ct);
            var versions = await db.TemplateVersions.AsNoTracking().ToListAsync(ct);
            return all.Select(r => ToDto(r, versions.Where(v => v.ReportId == r.Id)));
        });

        reports.MapGet("/{code}", async (string code, RtmDbContext db, CancellationToken ct) =>
        {
            var report = await db.Reports.AsNoTracking().FirstOrDefaultAsync(r => r.Code == code, ct)
                         ?? throw new KeyNotFoundException($"Report {code} not found.");
            var versions = await db.TemplateVersions.AsNoTracking().Where(v => v.ReportId == report.Id).ToListAsync(ct);
            return ToDto(report, versions);
        });

        reports.MapPost("/", async (CreateReportRequest request, RtmDbContext db, CancellationToken ct) =>
        {
            var report = new Report(request.Code, request.Name, request.Frequency);
            db.Reports.Add(report);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/reports/{report.Code}", ToDto(report, []));
        });

        reports.MapGet("/{code}/applicable-version", async (string code, DateOnly periodEnd, RtmDbContext db, CancellationToken ct) =>
        {
            var versions = await db.TemplateVersions.AsNoTracking().Where(v => v.ReportCode == code).ToListAsync(ct);
            return TemplateVersion.Resolve(versions, periodEnd) is { } v
                ? Results.Ok(v.ToSummary())
                : Results.NotFound();
        }).WithSummary("Template version that applies to a reporting period (D-07)");

        reports.MapPost("/{code}/versions", async (string code, CreateVersionRequest request, RtmDbContext db, ILogger<Report> logger, CancellationToken ct) =>
        {
            var report = await db.Reports.FirstOrDefaultAsync(r => r.Code == code, ct)
                         ?? throw new KeyNotFoundException($"Report {code} not found.");
            var number = VersionNumber.Parse(request.Version);
            TemplateVersion version;
            if (request.BasedOnVersion is null)
            {
                version = TemplateVersion.CreateFirst(report, number, request.ValidFrom, request.ValidTo);
            }
            else
            {
                var basedOn = VersionNumber.Parse(request.BasedOnVersion);
                var source = await db.VersionGraph().AsNoTracking()
                                 .FirstOrDefaultAsync(v => v.ReportId == report.Id && v.Major == basedOn.Major && v.Minor == basedOn.Minor, ct)
                             ?? throw new KeyNotFoundException($"Version {basedOn} of {code} not found.");
                version = source.CopyAsDraft(report, number, request.ValidFrom, request.ValidTo);
            }

            db.TemplateVersions.Add(version);
            await db.SaveChangesAsync(ct);
            Log.VersionCreated(logger, code, number.ToString(), request.BasedOnVersion);
            return Results.Created($"/api/versions/{version.Id}", await LoadDtoAsync(db, version.Id, ct));
        });

        var versions = app.MapGroup("/api/versions/{versionId:guid}").WithTags("Template design").RequireAuthorization(Policies.Designer);

        versions.MapGet("/", (Guid versionId, RtmDbContext db, CancellationToken ct) => LoadDtoAsync(db, versionId, ct));

        versions.MapGet("/design-issues", async (Guid versionId, RtmDbContext db, PublishService publisher, CancellationToken ct) =>
        {
            var version = await LoadAsync(db, versionId, ct, tracking: false);
            var codeLists = await publisher.SnapshotCodeListsAsync(version, ct);
            var issues = version.ValidateForPublish(codeLists);
            return new DesignIssuesDto(issues.Count == 0, issues.Select(i => i.ToString()).ToList());
        }).WithSummary("Everything that blocks publishing, without publishing");

        // ---- forms ----
        versions.MapPost("/forms", (Guid versionId, AddFormRequest request, RtmDbContext db, HttpContext http, ILogger<Form> logger, CancellationToken ct) =>
            EditAsync(db, versionId, http, logger, "form", ct, v =>
            {
                var form = v.AddForm(request.Code, request.Name, request.Required, request.Order);
                return () => Results.Created($"/api/versions/{versionId}/forms/{form.Id}", ToDto(db, form));
            }));

        versions.MapPut("/forms/{formId:guid}", (Guid versionId, Guid formId, UpdateFormRequest request, [FromHeader(Name = "If-Match")] string? ifMatch,
            RtmDbContext db, HttpContext http, ILogger<Form> logger, CancellationToken ct) =>
            EditAsync(db, versionId, http, logger, "form", ct, v =>
            {
                var form = v.GetForm(formId);
                ExpectRowVersion(db, form, ifMatch);
                v.UpdateForm(formId, request.Name, request.Order, request.Required);
                v.SetFields(formId, request.Fields);
                return () => WithETag(http, db, form, ToDto(db, form));
            }));

        versions.MapDelete("/forms/{formId:guid}", (Guid versionId, Guid formId, RtmDbContext db, HttpContext http, ILogger<Form> logger, CancellationToken ct) =>
            EditAsync(db, versionId, http, logger, "form", ct, v =>
            {
                v.RemoveForm(formId);
                return () => Results.NoContent();
            }));

        // ---- tables ----
        versions.MapPost("/forms/{formId:guid}/tables", (Guid versionId, Guid formId, AddTableRequest request, RtmDbContext db, HttpContext http, ILogger<Table> logger, CancellationToken ct) =>
            EditAsync(db, versionId, http, logger, "table", ct, v =>
            {
                var table = v.AddTable(formId, request.Code, request.Name, request.Kind, request.Order);
                return () => Results.Created($"/api/versions/{versionId}/tables/{table.Id}", ToDto(db, table));
            }));

        versions.MapPut("/tables/{tableId:guid}", (Guid versionId, Guid tableId, UpdateTableRequest request, [FromHeader(Name = "If-Match")] string? ifMatch,
            RtmDbContext db, HttpContext http, ILogger<Table> logger, CancellationToken ct) =>
            EditAsync(db, versionId, http, logger, "table", ct, v =>
            {
                var table = v.GetTable(tableId);
                ExpectRowVersion(db, table, ifMatch);
                v.RenameTable(tableId, request.Name, request.Order);
                v.SetTableLayout(tableId, request.Layout);
                return () => WithETag(http, db, table, ToDto(db, table));
            })).WithSummary("Replace a table's name, order and layout (axes). Send If-Match with the table's rowVersion.");

        versions.MapDelete("/tables/{tableId:guid}", (Guid versionId, Guid tableId, RtmDbContext db, HttpContext http, ILogger<Table> logger, CancellationToken ct) =>
            EditAsync(db, versionId, http, logger, "table", ct, v =>
            {
                v.RemoveTable(tableId);
                return () => Results.NoContent();
            }));

        versions.MapGet("/tables/{tableId:guid}/cells", async (Guid versionId, Guid tableId, RtmDbContext db, CancellationToken ct) =>
        {
            var version = await LoadAsync(db, versionId, ct, tracking: false);
            return version.GetTable(tableId).Cells().Select(c => c.ToDto());
        }).WithSummary("Computed reportable cells with data-point signatures");

        // ---- rules ----
        versions.MapPost("/rules/check", async (Guid versionId, CheckRuleRequest request, RtmDbContext db, CancellationToken ct) =>
        {
            var version = await LoadAsync(db, versionId, ct, tracking: false);
            try
            {
                var compiled = version.CompileOrThrow("CHECK", request.Expression);
                return new CheckRuleResponse(true, compiled.Scope.ToString(), []);
            }
            catch (Rtm.Domain.Common.DomainException ex)
            {
                return new CheckRuleResponse(false, null, ex.Details.Count > 0 ? ex.Details : new[] { ex.Message });
            }
        }).WithSummary("Parse and type-check an expression without saving it");

        versions.MapPost("/rules", (Guid versionId, AddRuleRequest request, RtmDbContext db, HttpContext http, ILogger<ValidationRule> logger, CancellationToken ct) =>
            EditAsync(db, versionId, http, logger, "rule", ct, v =>
            {
                var rule = v.AddRule(request.Code, request.Expression, request.Severity, request.Message);
                return () => Results.Created($"/api/versions/{versionId}/rules/{rule.Code}", rule.ToDto());
            }));

        versions.MapDelete("/rules/{code}", (Guid versionId, string code, RtmDbContext db, HttpContext http, ILogger<ValidationRule> logger, CancellationToken ct) =>
            EditAsync(db, versionId, http, logger, "rule", ct, v =>
            {
                v.RemoveRule(code);
                return () => Results.NoContent();
            }));

        return app;
    }

    /// <summary>
    /// Runs one design change: SHARE-lock the version (publish cannot interleave), load the graph,
    /// apply the change through the aggregate, save. The returned factory builds the response after saving,
    /// so new row versions are included.
    /// </summary>
    private static async Task<IResult> EditAsync(
        RtmDbContext db, Guid versionId, HttpContext http, ILogger logger, string entity, CancellationToken ct,
        Func<TemplateVersion, Func<IResult>> change)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.ForEditAsync(versionId, ct);
        var version = await LoadAsync(db, versionId, ct, tracking: true);
        var respond = change(version);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        Log.DesignChanged(logger, entity, versionId, version.ReportCode, version.Number.ToString(), http.User.UserName());
        return respond();
    }

    private static async Task<TemplateVersion> LoadAsync(RtmDbContext db, Guid versionId, CancellationToken ct, bool tracking)
    {
        var query = db.VersionGraph();
        if (!tracking)
        {
            query = query.AsNoTracking();
        }

        return await query.FirstOrDefaultAsync(v => v.Id == versionId, ct)
               ?? throw new KeyNotFoundException($"Template version {versionId} not found.");
    }

    private static async Task<VersionDto> LoadDtoAsync(RtmDbContext db, Guid versionId, CancellationToken ct)
    {
        var v = await LoadAsync(db, versionId, ct, tracking: true); // tracked: row versions are read from the change tracker
        return new VersionDto(
            v.Id, v.ReportCode, v.Number.ToString(), v.ValidFrom, v.ValidTo, v.Status, v.BasedOnVersionId, v.ContentHash,
            v.PublishedAt, v.PublishedBy,
            v.Forms.OrderBy(f => f.Order).ThenBy(f => f.Code, StringComparer.Ordinal).Select(f => ToDto(db, f)).ToList(),
            v.Rules.OrderBy(r => r.Code, StringComparer.Ordinal).Select(r => r.ToDto()).ToList());
    }

    /// <summary>ADR-1: the client sends the row version it edited; a mismatch surfaces as 409 on save.</summary>
    private static void ExpectRowVersion(RtmDbContext db, object entity, string? ifMatch)
    {
        if (string.IsNullOrWhiteSpace(ifMatch))
        {
            return; // last-writer-wins when the client does not send If-Match (allowed in the MVP)
        }

        if (!uint.TryParse(ifMatch.Trim().Trim('"'), out var expected))
        {
            throw new BadHttpRequestException("If-Match must be the rowVersion number, e.g. \"1234\".");
        }

        db.Entry(entity).Property(RtmDbContext.RowVersion).OriginalValue = expected;
    }

    private static IResult WithETag(HttpContext http, RtmDbContext db, object entity, object body)
    {
        http.Response.Headers.ETag = $"\"{RowVersionOf(db, entity)}\"";
        return Results.Ok(body);
    }

    private static uint RowVersionOf(RtmDbContext db, object entity) =>
        db.Entry(entity).Property<uint>(RtmDbContext.RowVersion).CurrentValue;

    private static FormDto ToDto(RtmDbContext db, Form f) =>
        new(f.Id, f.Code, f.Name, f.Order, f.Required, f.Fields,
            f.Tables.OrderBy(t => t.Order).ThenBy(t => t.Code, StringComparer.Ordinal).Select(t => ToDto(db, t)).ToList(),
            RowVersionOf(db, f));

    private static TableDto ToDto(RtmDbContext db, Table t) =>
        new(t.Id, t.Code, t.Name, t.Kind, t.Order, t.Layout, t.Cells().Count, RowVersionOf(db, t));

    private static ReportDto ToDto(Report r, IEnumerable<TemplateVersion> versions) =>
        new(r.Id, r.Code, r.Name, r.Frequency, versions.OrderByDescending(v => v.Number).Select(v => v.ToSummary()).ToList());
}

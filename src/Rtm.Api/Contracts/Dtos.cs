using Rtm.Domain.Dictionary;
using Rtm.Domain.Submissions;
using Rtm.Domain.Templates;

namespace Rtm.Api.Contracts;

// ---- Dictionary ---------------------------------------------------------------------------------

public sealed record CodeListItemDto(string Code, string Label, DateOnly? ValidFrom = null, DateOnly? ValidTo = null);

public sealed record CreateCodeListRequest(string Code, string Name, IReadOnlyList<CodeListItemDto>? Items);

public sealed record RetireItemRequest(DateOnly LastValidDay);

public sealed record CodeListDto(Guid Id, string Code, string Name, IReadOnlyList<CodeListItem> Items);

public sealed record CreateDimensionRequest(string Code, string Name, DimensionKind Kind, string? CodeListCode, DataType? TypedDataType);

public sealed record CreateMetricRequest(string Code, string Name, DataType DataType);

// ---- Reports and versions -------------------------------------------------------------------------

public sealed record CreateReportRequest(string Code, string Name, ReportingFrequency Frequency);

public sealed record ReportDto(Guid Id, string Code, string Name, ReportingFrequency Frequency, IReadOnlyList<VersionSummaryDto> Versions);

public sealed record VersionSummaryDto(Guid Id, string Version, DateOnly ValidFrom, DateOnly? ValidTo, TemplateStatus Status, string? ContentHash);

/// <param name="Version">New version number, e.g. "3.0".</param>
/// <param name="BasedOnVersion">Copy the design of this existing version (copy-on-write); omit for an empty first version.</param>
public sealed record CreateVersionRequest(string Version, DateOnly ValidFrom, DateOnly? ValidTo, string? BasedOnVersion);

public sealed record VersionDto(
    Guid Id, string ReportCode, string Version, DateOnly ValidFrom, DateOnly? ValidTo, TemplateStatus Status,
    Guid? BasedOnVersionId, string? ContentHash, DateTimeOffset? PublishedAt, string? PublishedBy,
    IReadOnlyList<FormDto> Forms, IReadOnlyList<RuleDto> Rules);

public sealed record FormDto(Guid Id, string Code, string Name, int Order, bool Required, IReadOnlyList<Field> Fields, IReadOnlyList<TableDto> Tables, uint RowVersion);

public sealed record TableDto(Guid Id, string Code, string Name, TableKind Kind, int Order, TableLayout Layout, int CellCount, uint RowVersion);

public sealed record RuleDto(string Code, string Expression, RuleSeverity Severity, string Message);

public sealed record AddFormRequest(string Code, string Name, bool Required = false, int? Order = null);

public sealed record UpdateFormRequest(string Name, int Order, bool Required, IReadOnlyList<Field> Fields);

public sealed record AddTableRequest(string Code, string Name, TableKind Kind, int? Order = null);

public sealed record UpdateTableRequest(string Name, int Order, TableLayout Layout);

public sealed record AddRuleRequest(string Code, string Expression, RuleSeverity Severity, string Message);

public sealed record CheckRuleRequest(string Expression);

public sealed record CheckRuleResponse(bool Valid, string? Scope, IReadOnlyList<string> Errors);

public sealed record CellDto(string Code, string? Row, string Column, string? DataType, bool Required, string? Metric, string Signature);

public sealed record DesignIssuesDto(bool Publishable, IReadOnlyList<string> Issues);

public sealed record PackageDto(Guid TemplateVersionId, string ReportCode, string Version, string Sha256, long DefinitionSize, long XsdSize, DateTimeOffset PublishedAt, string PublishedBy);

// ---- Submissions ------------------------------------------------------------------------------------

public sealed record SubmissionAcceptedDto(Guid Id, string Status, string Location);

public sealed record SubmissionDto(
    Guid Id, string ReportCode, Guid TemplateVersionId, string PackageSha256, string Status, long SizeBytes,
    DateTimeOffset ReceivedAt, DateTimeOffset? CompletedAt, int Attempts, string? EntityCode, DateOnly? PeriodEnd,
    int ErrorCount, int WarningCount, bool Truncated, string? FailureReason, IReadOnlyList<SubmissionFinding> Findings);

internal static class Mapping
{
    public static VersionSummaryDto ToSummary(this TemplateVersion v) =>
        new(v.Id, v.Number.ToString(), v.ValidFrom, v.ValidTo, v.Status, v.ContentHash);

    public static RuleDto ToDto(this ValidationRule r) => new(r.Code, r.Expression, r.Severity, r.Message);

    public static CodeListDto ToDto(this CodeList c) => new(c.Id, c.Code, c.Name, c.Items);

    public static PackageDto ToDto(this PublishedPackage p) =>
        new(p.TemplateVersionId, p.ReportCode, $"{p.Major}.{p.Minor}", p.Sha256, p.DefinitionSize, p.XsdSize, p.PublishedAt, p.PublishedBy);

    public static SubmissionDto ToDto(this Submission s) =>
        new(s.Id, s.ReportCode, s.TemplateVersionId, s.PackageSha256, s.Status.ToString(), s.SizeBytes, s.ReceivedAt, s.CompletedAt,
            s.Attempts, s.EntityCode, s.PeriodEnd, s.ErrorCount, s.WarningCount, s.Truncated, s.FailureReason, s.Findings);

    public static CellDto ToDto(this CellDefinition c) =>
        new(c.Code, c.RowCode, c.ColumnCode, c.DataType?.ToString(), c.Required, c.MetricCode, c.Signature);
}

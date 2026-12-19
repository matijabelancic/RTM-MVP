namespace Rtm.Validation;

public enum FindingKind
{
    /// <summary>The XML is not well-formed or violates the XSD.</summary>
    Schema,

    /// <summary>A validation rule failed.</summary>
    Rule,

    /// <summary>The document could not be processed further (wrong namespace, malformed, too many errors).</summary>
    Fatal,
}

public enum FindingSeverity
{
    Error,
    Warning,
}

public sealed record ValidationFinding(
    FindingKind Kind,
    FindingSeverity Severity,
    string Code,
    string Message,
    int? Line = null,
    int? Column = null,
    string? Location = null);

public sealed record SubmissionHeader(string? EntityCode, DateOnly? PeriodEnd);

public sealed record ValidationStatistics(long Elements, long OpenRows, int RulesEvaluated, int RuleEvaluations);

public sealed record ValidationResult(
    IReadOnlyList<ValidationFinding> Findings,
    bool Truncated,
    SubmissionHeader Header,
    ValidationStatistics Statistics)
{
    public bool IsValid => !Findings.Any(f => f.Severity == FindingSeverity.Error);

    public int ErrorCount => Findings.Count(f => f.Severity == FindingSeverity.Error);

    public int WarningCount => Findings.Count(f => f.Severity == FindingSeverity.Warning);
}

public sealed record ValidationOptions
{
    /// <summary>Stop collecting after this many findings (the submission is then invalid and truncated).</summary>
    public int MaxFindings { get; init; } = 1000;

    /// <summary>Run business rules only when the document is schema-valid (avoids cascades of meaningless rule errors).</summary>
    public bool SkipRulesOnSchemaErrors { get; init; } = true;
}

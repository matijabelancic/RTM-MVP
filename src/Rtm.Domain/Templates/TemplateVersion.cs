using Rtm.Domain.Common;
using Rtm.Domain.Dictionary;
using Rtm.Domain.Rules;

namespace Rtm.Domain.Templates;

/// <summary>
/// Aggregate root and unit of versioning (design §1.5). Forms, tables and rules belong to exactly one version.
/// A draft is edited; a published version is immutable (D-02) and is what submissions are validated against.
/// </summary>
public sealed class TemplateVersion
{
    private TemplateVersion()
    {
        ReportCode = string.Empty;
    }

    private TemplateVersion(Report report, VersionNumber number, DateOnly validFrom, DateOnly? validTo, Guid? basedOn)
    {
        if (validTo is not null && validTo < validFrom)
        {
            throw new DomainException("ValidTo must not be before ValidFrom.");
        }

        Id = Guid.CreateVersion7();
        ReportId = report.Id;
        ReportCode = report.Code;
        Major = number.Major;
        Minor = number.Minor;
        ValidFrom = validFrom;
        ValidTo = validTo;
        Status = TemplateStatus.Draft;
        BasedOnVersionId = basedOn;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public Guid Id { get; private set; }

    public Guid ReportId { get; private set; }

    /// <summary>Denormalized: part of the XML namespace of submissions.</summary>
    public string ReportCode { get; private set; }

    public int Major { get; private set; }

    public int Minor { get; private set; }

    public VersionNumber Number => new(Major, Minor);

    public DateOnly ValidFrom { get; private set; }

    public DateOnly? ValidTo { get; private set; }

    public TemplateStatus Status { get; private set; }

    public Guid? BasedOnVersionId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public string? PublishedBy { get; private set; }

    /// <summary>SHA-256 of the published package (definition + XSD).</summary>
    public string? ContentHash { get; private set; }

    public List<Form> Forms { get; private set; } = [];

    public List<ValidationRule> Rules { get; private set; } = [];

    public bool IsDraft => Status == TemplateStatus.Draft;

    public static TemplateVersion CreateFirst(Report report, VersionNumber number, DateOnly validFrom, DateOnly? validTo = null)
    {
        ArgumentNullException.ThrowIfNull(report);
        return new TemplateVersion(report, number, validFrom, validTo, basedOn: null);
    }

    /// <summary>Copy-on-write: a new draft that deep-copies this version with new identities.</summary>
    public TemplateVersion CopyAsDraft(Report report, VersionNumber next, DateOnly validFrom, DateOnly? validTo = null)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (report.Id != ReportId)
        {
            throw new DomainException("A version can only be copied within its own report.");
        }

        if (next <= Number)
        {
            throw new DomainException($"New version {next} must be greater than {Number}.");
        }

        var copy = new TemplateVersion(report, next, validFrom, validTo, Id);
        copy.Forms = Forms.Select(f => f.DeepCopy(copy.Id)).ToList();
        copy.Rules = Rules.Select(r => r.CopyTo(copy.Id)).ToList();
        return copy;
    }

    public void EnsureDraft()
    {
        if (!IsDraft)
        {
            throw new DomainException($"Template {ReportCode} {Number} is {Status} and cannot be changed. Create a new version."); // D-02
        }
    }

    public void SetValidity(DateOnly validFrom, DateOnly? validTo)
    {
        EnsureDraft();
        if (validTo is not null && validTo < validFrom)
        {
            throw new DomainException("ValidTo must not be before ValidFrom.");
        }

        ValidFrom = validFrom;
        ValidTo = validTo;
    }

    // ---- Forms ---------------------------------------------------------------------------------

    public Form AddForm(string code, string name, bool required = false, int? order = null)
    {
        EnsureDraft();
        Codes.Ensure(code, "Form");
        Codes.EnsureUnique(Forms.Select(f => f.Code).Append(code), "form");
        var form = new Form(Id, code, name, order ?? (Forms.Count + 1) * 10, required);
        Forms.Add(form);
        return form;
    }

    public void UpdateForm(Guid formId, string name, int order, bool required)
    {
        EnsureDraft();
        GetForm(formId).Update(name, order, required);
    }

    public void SetFields(Guid formId, IReadOnlyList<Field> fields)
    {
        EnsureDraft();
        GetForm(formId).SetFields(fields);
    }

    public void RemoveForm(Guid formId)
    {
        EnsureDraft();
        var form = GetForm(formId);
        Forms.Remove(form);
    }

    public Form GetForm(Guid formId) =>
        Forms.FirstOrDefault(f => f.Id == formId) ?? throw new DomainException($"Form {formId} not found in {ReportCode} {Number}.");

    // ---- Tables --------------------------------------------------------------------------------

    public Table AddTable(Guid formId, string code, string name, TableKind kind, int? order = null)
    {
        EnsureDraft();
        var form = GetForm(formId);
        return form.AddTable(code, name, kind, order ?? (form.Tables.Count + 1) * 10);
    }

    public void SetTableLayout(Guid tableId, TableLayout layout)
    {
        EnsureDraft();
        GetTable(tableId).SetLayout(layout);
    }

    public void RenameTable(Guid tableId, string name, int order)
    {
        EnsureDraft();
        GetTable(tableId).Rename(name, order);
    }

    public void RemoveTable(Guid tableId)
    {
        EnsureDraft();
        var form = Forms.FirstOrDefault(f => f.Tables.Any(t => t.Id == tableId))
                   ?? throw new DomainException($"Table {tableId} not found.");
        form.RemoveTable(tableId);
    }

    public Table GetTable(Guid tableId) =>
        Forms.SelectMany(f => f.Tables).FirstOrDefault(t => t.Id == tableId)
        ?? throw new DomainException($"Table {tableId} not found in {ReportCode} {Number}.");

    // ---- Rules ---------------------------------------------------------------------------------

    /// <summary>Adds a rule after parsing and type-checking it against this version (ADR-5, D-06).</summary>
    public ValidationRule AddRule(string code, string expression, RuleSeverity severity, string message)
    {
        EnsureDraft();
        Codes.Ensure(code, "Rule");
        Codes.EnsureUnique(Rules.Select(r => r.Code).Append(code), "rule");
        CompileOrThrow(code, expression);
        var rule = new ValidationRule(Id, code, expression, severity, message);
        Rules.Add(rule);
        return rule;
    }

    public void RemoveRule(string code)
    {
        EnsureDraft();
        if (Rules.RemoveAll(r => r.Code == code) == 0)
        {
            throw new DomainException($"Rule {code} not found.");
        }
    }

    /// <summary>Compiles all rules; used by publishing and by the submission validator.</summary>
    public IReadOnlyList<CompiledRule> CompileRules()
    {
        var symbols = new TemplateSymbols(this);
        return Rules.OrderBy(r => r.Code, StringComparer.Ordinal)
            .Select(r => RuleCompiler.Compile(r.Code, r.Expression, symbols))
            .ToList();
    }

    public CompiledRule CompileOrThrow(string code, string expression)
    {
        try
        {
            return RuleCompiler.Compile(code, expression, new TemplateSymbols(this));
        }
        catch (RuleCompilationException ex)
        {
            throw new DomainException(ex.Message, ex.Errors);
        }
    }

    // ---- Publishing ----------------------------------------------------------------------------

    /// <summary>All design problems that block publishing (D-03…D-06). Empty = publishable.</summary>
    public IReadOnlyList<DesignIssue> ValidateForPublish(IReadOnlyDictionary<string, CodeListSnapshot> codeLists)
    {
        ArgumentNullException.ThrowIfNull(codeLists);
        var issues = new List<DesignIssue>();
        if (Forms.Count == 0)
        {
            issues.Add(new DesignIssue(ReportCode, "Template has no forms."));
        }

        issues.AddRange(Forms.SelectMany(f => f.Validate()));

        foreach (var codeList in ReferencedCodeLists())
        {
            if (!codeLists.TryGetValue(codeList, out var snapshot))
            {
                issues.Add(new DesignIssue(codeList, "Referenced code list does not exist.")); // D-05
            }
            else if (snapshot.Items.Count == 0)
            {
                issues.Add(new DesignIssue(codeList, $"Code list has no items valid on {ValidFrom:yyyy-MM-dd}."));
            }
        }

        foreach (var rule in Rules)
        {
            try
            {
                RuleCompiler.Compile(rule.Code, rule.Expression, new TemplateSymbols(this));
            }
            catch (RuleCompilationException ex)
            {
                issues.Add(new DesignIssue($"rule/{rule.Code}", ex.Message)); // D-06: layout changed after the rule was saved
            }
        }

        return issues;
    }

    /// <summary>Code lists used by enumeration fields and cells, sorted (deterministic generation).</summary>
    public IReadOnlyList<string> ReferencedCodeLists() =>
        Forms.SelectMany(f => f.Fields.Select(x => x.DataType))
            .Concat(Forms.SelectMany(f => f.Tables).SelectMany(t => t.Cells()).Select(c => c.DataType))
            .Where(t => t is { Kind: DataKind.Enumeration })
            .Select(t => t!.CodeListCode!)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(c => c, StringComparer.Ordinal)
            .ToList();

    /// <summary>Freezes the version (D-08 is coordinated by the publish use case around this call).</summary>
    public void MarkPublished(string contentHash, string publishedBy, DateTimeOffset at)
    {
        EnsureDraft();
        if (string.IsNullOrWhiteSpace(contentHash))
        {
            throw new DomainException("A content hash is required to publish.");
        }

        ContentHash = contentHash;
        PublishedBy = publishedBy;
        PublishedAt = at;
        Status = TemplateStatus.Published;
    }

    public void Retire()
    {
        if (Status != TemplateStatus.Published)
        {
            throw new DomainException("Only a published version can be retired.");
        }

        Status = TemplateStatus.Retired;
    }

    /// <summary>Whether this version applies to a reporting period ending on <paramref name="periodEnd"/>.</summary>
    public bool Covers(DateOnly periodEnd) => ValidFrom <= periodEnd && (ValidTo is null || periodEnd <= ValidTo);

    /// <summary>
    /// D-07 (version resolution): the applicable template for a period is the highest published, non-retired
    /// version whose validity covers the period end. A corrected minor version (3.1) supersedes 3.0 for new
    /// submissions; submissions already accepted under 3.0 stay valid against 3.0.
    /// </summary>
    public static TemplateVersion? Resolve(IEnumerable<TemplateVersion> versions, DateOnly periodEnd) =>
        versions.Where(v => v.Status == TemplateStatus.Published && v.Covers(periodEnd))
            .OrderByDescending(v => v.Number)
            .FirstOrDefault();
}

public enum RuleSeverity
{
    Error,
    Warning,
}

public sealed class ValidationRule
{
    private ValidationRule()
    {
        Code = string.Empty;
        Expression = string.Empty;
        Message = string.Empty;
    }

    internal ValidationRule(Guid templateVersionId, string code, string expression, RuleSeverity severity, string message)
    {
        Id = Guid.CreateVersion7();
        TemplateVersionId = templateVersionId;
        Code = code;
        Expression = expression;
        Severity = severity;
        Message = string.IsNullOrWhiteSpace(message) ? $"Rule {code} failed." : message;
    }

    public Guid Id { get; private set; }

    public Guid TemplateVersionId { get; private set; }

    public string Code { get; private set; }

    public string Expression { get; private set; }

    public RuleSeverity Severity { get; private set; }

    public string Message { get; private set; }

    internal ValidationRule CopyTo(Guid templateVersionId) => new(templateVersionId, Code, Expression, Severity, Message);
}

/// <summary>Resolves rule references against a template version.</summary>
public sealed class TemplateSymbols : IRuleSymbols
{
    private readonly Dictionary<string, DataType?> _fixed = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DataType?> _open = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DataType> _fields = new(StringComparer.Ordinal);

    public TemplateSymbols(TemplateVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        foreach (var form in version.Forms)
        {
            foreach (var field in form.Fields)
            {
                _fields[$"{form.Code}.{field.Code}"] = field.DataType;
            }

            foreach (var table in form.Tables)
            {
                foreach (var cell in table.Cells())
                {
                    if (table.Kind == TableKind.Open)
                    {
                        _open[$"{form.Code}.{table.Code}.{cell.ColumnCode}"] = cell.DataType;
                    }
                    else
                    {
                        _fixed[$"{form.Code}.{table.Code}.{cell.RowCode}.{cell.ColumnCode}"] = cell.DataType;
                    }
                }
            }
        }
    }

    public DataType? FixedCell(string form, string table, string row, string column) =>
        _fixed.GetValueOrDefault($"{form}.{table}.{row}.{column}");

    public DataType? OpenColumn(string form, string table, string column) =>
        _open.GetValueOrDefault($"{form}.{table}.{column}");

    public DataType? Field(string form, string field) => _fields.GetValueOrDefault($"{form}.{field}");
}

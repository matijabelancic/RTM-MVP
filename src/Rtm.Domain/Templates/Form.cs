using Rtm.Domain.Common;
using Rtm.Domain.Dictionary;

namespace Rtm.Domain.Templates;

/// <summary>
/// A form inside one template version. Forms are copied with the version, never shared between versions (ADR-6).
/// Mutations go through <see cref="TemplateVersion"/>, which guards that the version is a draft.
/// </summary>
public sealed class Form
{
    private Form()
    {
        Code = string.Empty;
        Name = string.Empty;
    }

    internal Form(Guid templateVersionId, string code, string name, int order, bool required)
    {
        Id = Guid.CreateVersion7();
        TemplateVersionId = templateVersionId;
        Code = Codes.Ensure(code, "Form");
        Name = Codes.EnsureName(name, "Form");
        Order = order;
        Required = required;
    }

    public Guid Id { get; private set; }

    public Guid TemplateVersionId { get; private set; }

    public string Code { get; private set; }

    public string Name { get; private set; }

    public int Order { get; private set; }

    /// <summary>Whether every submission must contain this form.</summary>
    public bool Required { get; private set; }

    /// <summary>Single-value fields (stored as one JSON document with the form).</summary>
    public List<Field> Fields { get; private set; } = [];

    public List<Table> Tables { get; private set; } = [];

    internal void Update(string name, int order, bool required)
    {
        Name = Codes.EnsureName(name, "Form");
        Order = order;
        Required = required;
    }

    internal void SetFields(IReadOnlyList<Field> fields)
    {
        foreach (var field in fields)
        {
            Codes.Ensure(field.Code, "Field");
            field.DataType.Validated();
        }

        var allCodes = fields.Select(f => f.Code).Concat(Tables.Select(t => t.Code));
        Codes.EnsureUnique(allCodes, $"field/table in form {Code}");
        Fields = [.. fields];
    }

    internal Table AddTable(string code, string name, TableKind kind, int order)
    {
        Codes.Ensure(code, "Table");
        Codes.EnsureUnique(Tables.Select(t => t.Code).Concat(Fields.Select(f => f.Code)).Append(code), $"field/table in form {Code}");
        var table = new Table(Id, code, name, kind, order);
        Tables.Add(table);
        return table;
    }

    internal void RemoveTable(Guid tableId)
    {
        var removed = Tables.RemoveAll(t => t.Id == tableId);
        if (removed == 0)
        {
            throw new DomainException($"Table {tableId} not found in form {Code}.");
        }
    }

    internal Form DeepCopy(Guid newTemplateVersionId)
    {
        var copy = new Form(newTemplateVersionId, Code, Name, Order, Required)
        {
            Fields = [.. Fields],
        };
        copy.Tables = Tables.Select(t => t.DeepCopy(copy.Id)).ToList();
        return copy;
    }

    internal IEnumerable<DesignIssue> Validate()
    {
        if (Fields.Count == 0 && Tables.Count == 0)
        {
            yield return new DesignIssue(Code, "Form has no fields and no tables.");
        }

        foreach (var issue in Tables.SelectMany(t => t.Validate(Code)))
        {
            yield return issue;
        }
    }
}

/// <summary>A single value on a form (not part of a table).</summary>
public sealed record Field
{
    public required string Code { get; init; }

    public required string Label { get; init; }

    public required DataType DataType { get; init; }

    public bool Required { get; init; }

    public string? MetricCode { get; init; }
}

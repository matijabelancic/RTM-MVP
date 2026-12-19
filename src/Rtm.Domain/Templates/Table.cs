using Rtm.Domain.Common;
using Rtm.Domain.Dictionary;

namespace Rtm.Domain.Templates;

public enum TableKind
{
    /// <summary>Both axes closed: the designer lists every row (R0010...) and column (C0010...).</summary>
    Fixed,

    /// <summary>Columns closed, rows open: the reporter supplies rows identified by key columns.</summary>
    Open,
}

/// <summary>
/// A table is a set of axes; a cell is the intersection of one ordinate per axis (section 1.3 of the design).
/// X (columns) is always closed. Y (rows) is closed for <see cref="TableKind.Fixed"/> and open for <see cref="TableKind.Open"/>.
/// The layout is stored as one JSON document so that a table is the unit of optimistic concurrency (ADR-1).
/// </summary>
public sealed class Table
{
    private Table()
    {
        Code = string.Empty;
        Name = string.Empty;
    }

    internal Table(Guid formId, string code, string name, TableKind kind, int order)
    {
        Id = Guid.CreateVersion7();
        FormId = formId;
        Code = Codes.Ensure(code, "Table");
        Name = Codes.EnsureName(name, "Table");
        Kind = kind;
        Order = order;
    }

    public Guid Id { get; private set; }

    public Guid FormId { get; private set; }

    public string Code { get; private set; }

    public string Name { get; private set; }

    public TableKind Kind { get; private set; }

    public int Order { get; private set; }

    public TableLayout Layout { get; private set; } = new();

    internal void Rename(string name, int order)
    {
        Name = Codes.EnsureName(name, "Table");
        Order = order;
    }

    /// <summary>Replaces the whole layout after checking its structure (D-03).</summary>
    internal void SetLayout(TableLayout layout)
    {
        var issues = CheckStructure(layout, Kind).ToList();
        if (issues.Count > 0)
        {
            throw new DomainException($"Table {Code} layout is invalid.", issues.Select(i => i.ToString()).ToList());
        }

        Layout = layout.Clone();
    }

    /// <summary>
    /// Every reportable cell. Fixed: rows × columns minus excluded cells, code R0010C0020.
    /// Open: one cell definition per column, code C0010, repeated for each reported row.
    /// </summary>
    public IReadOnlyList<CellDefinition> Cells()
    {
        var columns = Layout.Columns.OrderBy(c => c.Order).ThenBy(c => c.Code, StringComparer.Ordinal).ToList();
        if (Kind == TableKind.Open)
        {
            return columns
                .Select(c => new CellDefinition(
                    c.Code, null, c.Code, c.DataType, c.Required || c.IsKey, c.MetricCode, c.Coordinates, c.IsKey))
                .ToList();
        }

        var excluded = new HashSet<string>(Layout.ExcludedCells, StringComparer.Ordinal);
        var rows = Layout.Rows.OrderBy(r => r.Order).ThenBy(r => r.Code, StringComparer.Ordinal);
        var cells = new List<CellDefinition>();
        foreach (var row in rows)
        {
            foreach (var column in columns)
            {
                var code = row.Code + column.Code;
                if (excluded.Contains(code))
                {
                    continue;
                }

                var coordinates = new Dictionary<string, string>(row.Coordinates, StringComparer.Ordinal);
                foreach (var (dimension, member) in column.Coordinates)
                {
                    coordinates[dimension] = member;
                }

                cells.Add(new CellDefinition(
                    code,
                    row.Code,
                    column.Code,
                    column.DataType ?? row.DataType,
                    row.Required || column.Required,
                    column.MetricCode ?? row.MetricCode,
                    coordinates,
                    IsKey: false));
            }
        }

        return cells;
    }

    internal IEnumerable<DesignIssue> Validate(string formCode)
    {
        var path = $"{formCode}/{Code}";
        foreach (var issue in CheckStructure(Layout, Kind))
        {
            yield return issue with { Path = $"{path}/{issue.Path}".TrimEnd('/') };
        }

        foreach (var cell in Cells().Where(c => c.DataType is null))
        {
            yield return new DesignIssue($"{path}/{cell.Code}", "Cell has no data type (set it on the column or the row)."); // D-04
        }
    }

    internal Table DeepCopy(Guid newFormId) =>
        new(newFormId, Code, Name, Kind, Order) { Layout = Layout.Clone() };

    private static IEnumerable<DesignIssue> CheckStructure(TableLayout layout, TableKind kind)
    {
        foreach (var ordinate in layout.Columns.Concat(layout.Rows))
        {
            if (!Codes.IsValid(ordinate.Code))
            {
                yield return new DesignIssue(ordinate.Code, "Invalid ordinate code.");
            }

            if (ordinate.DataType is not null)
            {
                string? error = null;
                try
                {
                    ordinate.DataType.Validated();
                }
                catch (DomainException ex)
                {
                    error = ex.Message;
                }

                if (error is not null)
                {
                    yield return new DesignIssue(ordinate.Code, error);
                }
            }
        }

        foreach (var duplicate in DuplicateCodes(layout.Columns))
        {
            yield return new DesignIssue(duplicate, "Duplicate column code.");
        }

        foreach (var duplicate in DuplicateCodes(layout.Rows))
        {
            yield return new DesignIssue(duplicate, "Duplicate row code.");
        }

        if (layout.Columns.Count == 0)
        {
            yield return new DesignIssue(string.Empty, "Table needs at least one column.");
        }

        if (kind == TableKind.Fixed)
        {
            if (layout.Rows.Count == 0)
            {
                yield return new DesignIssue(string.Empty, "A fixed table needs at least one row.");
            }

            if (layout.Columns.Any(c => c.IsKey))
            {
                yield return new DesignIssue(string.Empty, "Key columns are only allowed in open tables.");
            }

            var valid = new HashSet<string>(
                layout.Rows.SelectMany(r => layout.Columns.Select(c => r.Code + c.Code)), StringComparer.Ordinal);
            foreach (var cell in layout.ExcludedCells.Where(c => !valid.Contains(c)))
            {
                yield return new DesignIssue(cell, "Excluded cell does not exist in the table.");
            }

            if (valid.Count > 0 && valid.All(c => layout.ExcludedCells.Contains(c)))
            {
                yield return new DesignIssue(string.Empty, "All cells are excluded; the table contains no cells.");
            }
        }
        else
        {
            if (layout.Rows.Count > 0)
            {
                yield return new DesignIssue(string.Empty, "An open table must not define row ordinates; rows are supplied by the reporter.");
            }

            if (!layout.Columns.Any(c => c.IsKey))
            {
                yield return new DesignIssue(string.Empty, "An open table needs at least one key column.");
            }

            if (layout.ExcludedCells.Count > 0)
            {
                yield return new DesignIssue(string.Empty, "Excluded cells are not supported in open tables.");
            }

            foreach (var column in layout.Columns.Where(c => c.DataType is null))
            {
                yield return new DesignIssue(column.Code, "Open-table columns must have a data type.");
            }
        }
    }

    private static IEnumerable<string> DuplicateCodes(IEnumerable<Ordinate> ordinates) =>
        ordinates.GroupBy(o => o.Code, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key);
}

/// <summary>The axes of a table. Persisted as JSON.</summary>
public sealed class TableLayout
{
    /// <summary>X axis (always closed).</summary>
    public List<Ordinate> Columns { get; set; } = [];

    /// <summary>Y axis ordinates (fixed tables only; empty for open tables).</summary>
    public List<Ordinate> Rows { get; set; } = [];

    /// <summary>Cell codes (e.g. R0030C0010) that are not reportable ("greyed out").</summary>
    public List<string> ExcludedCells { get; set; } = [];

    public TableLayout Clone() => new()
    {
        Columns = Columns.Select(o => o.Clone()).ToList(),
        Rows = Rows.Select(o => o.Clone()).ToList(),
        ExcludedCells = [.. ExcludedCells],
    };
}

/// <summary>One row or column header of a table.</summary>
public sealed record Ordinate
{
    /// <summary>R0010 for rows, C0010 for columns (convention, not enforced).</summary>
    public required string Code { get; init; }

    public required string Label { get; init; }

    public int Order { get; init; }

    /// <summary>Type of the cells on this ordinate. Column type wins over row type.</summary>
    public DataType? DataType { get; init; }

    public string? MetricCode { get; init; }

    /// <summary>Dimension coordinates this ordinate contributes to a cell's data-point signature.</summary>
    public Dictionary<string, string> Coordinates { get; init; } = [];

    /// <summary>Open tables: this column is part of the row key (unique per submission). Always required.</summary>
    public bool IsKey { get; init; }

    public bool Required { get; init; }

    /// <summary>Optional description printed in templates, e.g. "Elementi zbroja: 021+022".</summary>
    public string? Description { get; init; }

    public Ordinate Clone() => this with { Coordinates = new Dictionary<string, string>(Coordinates, StringComparer.Ordinal) };
}

/// <summary>A reportable cell computed from the layout.</summary>
public sealed record CellDefinition(
    string Code,
    string? RowCode,
    string ColumnCode,
    DataType? DataType,
    bool Required,
    string? MetricCode,
    IReadOnlyDictionary<string, string> Coordinates,
    bool IsKey)
{
    /// <summary>Data-point signature: metric + sorted dimension coordinates (section 1.4).</summary>
    public string Signature =>
        $"{MetricCode ?? "?"}|{string.Join(",", Coordinates.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}={c.Value}"))}";
}

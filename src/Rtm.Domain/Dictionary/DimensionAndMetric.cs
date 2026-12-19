using Rtm.Domain.Common;

namespace Rtm.Domain.Dictionary;

public enum DimensionKind
{
    /// <summary>Members come from a code list (e.g. sector, currency).</summary>
    Explicit,

    /// <summary>Members are free values of a type (e.g. ISIN in an open table).</summary>
    Typed,
}

/// <summary>A qualifying axis of a data point. Stored as a <c>D...</c> column in a warehouse.</summary>
public sealed class Dimension
{
    private Dimension()
    {
        Code = string.Empty;
        Name = string.Empty;
    }

    private Dimension(string code, string name, DimensionKind kind)
    {
        Id = Guid.CreateVersion7();
        Code = Codes.Ensure(code, "Dimension");
        Name = Codes.EnsureName(name, "Dimension");
        Kind = kind;
    }

    public Guid Id { get; private set; }

    public string Code { get; private set; }

    public string Name { get; private set; }

    public DimensionKind Kind { get; private set; }

    public string? CodeListCode { get; private set; }

    public DataType? TypedDataType { get; private set; }

    public static Dimension Explicit(string code, string name, string codeListCode) =>
        new(code, name, DimensionKind.Explicit) { CodeListCode = Codes.Ensure(codeListCode, "Code list") };

    public static Dimension Typed(string code, string name, DataType type) =>
        new(code, name, DimensionKind.Typed) { TypedDataType = type.Validated() };
}

/// <summary>What is measured, e.g. Amount. Stored as an <c>M...</c> column in a warehouse.</summary>
public sealed class Metric
{
    private Metric()
    {
        Code = string.Empty;
        Name = string.Empty;
        DataType = DataType.Decimal();
    }

    public Metric(string code, string name, DataType dataType)
    {
        Id = Guid.CreateVersion7();
        Code = Codes.Ensure(code, "Metric");
        Name = Codes.EnsureName(name, "Metric");
        DataType = dataType.Validated();
    }

    public Guid Id { get; private set; }

    public string Code { get; private set; }

    public string Name { get; private set; }

    public DataType DataType { get; private set; }
}

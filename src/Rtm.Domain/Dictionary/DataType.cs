using Rtm.Domain.Common;

namespace Rtm.Domain.Dictionary;

public enum DataKind
{
    Decimal,
    Integer,
    String,
    Date,
    Boolean,
    Enumeration,
}

/// <summary>
/// Value object describing a reportable value. Maps 1:1 to an XSD simple type.
/// Immutable; use the factory methods.
/// </summary>
public sealed record DataType
{
    public const int MaxPrecision = 38;

    public DataKind Kind { get; init; }

    /// <summary>Decimal: total digits.</summary>
    public int? Precision { get; init; }

    /// <summary>Decimal: fraction digits.</summary>
    public int? Scale { get; init; }

    /// <summary>String: maximum length.</summary>
    public int? MaxLength { get; init; }

    /// <summary>String: optional XSD regular expression.</summary>
    public string? Pattern { get; init; }

    /// <summary>Enumeration: the code list providing the allowed values.</summary>
    public string? CodeListCode { get; init; }

    public bool IsNumeric => Kind is DataKind.Decimal or DataKind.Integer;

    public static DataType Decimal(int precision = 18, int scale = 2) =>
        new DataType { Kind = DataKind.Decimal, Precision = precision, Scale = scale }.Validated();

    public static DataType Integer() => new() { Kind = DataKind.Integer };

    public static DataType String(int maxLength = 255, string? pattern = null) =>
        new DataType { Kind = DataKind.String, MaxLength = maxLength, Pattern = pattern }.Validated();

    public static DataType Date() => new() { Kind = DataKind.Date };

    public static DataType Boolean() => new() { Kind = DataKind.Boolean };

    public static DataType Enumeration(string codeListCode) =>
        new DataType { Kind = DataKind.Enumeration, CodeListCode = codeListCode }.Validated();

    /// <summary>Checks internal consistency. Call after deserializing input from the API.</summary>
    public DataType Validated()
    {
        switch (Kind)
        {
            case DataKind.Decimal:
                if (Precision is null or < 1 or > MaxPrecision)
                {
                    throw new DomainException($"Decimal precision must be 1-{MaxPrecision}.");
                }

                if (Scale is null or < 0 || Scale > Precision)
                {
                    throw new DomainException("Decimal scale must be between 0 and precision.");
                }

                break;
            case DataKind.String:
                if (MaxLength is null or < 1 or > 4000)
                {
                    throw new DomainException("String max length must be 1-4000.");
                }

                break;
            case DataKind.Enumeration:
                Codes.Ensure(CodeListCode, "Code list");
                break;
        }

        return this;
    }

    public override string ToString() => Kind switch
    {
        DataKind.Decimal => $"Decimal({Precision},{Scale})",
        DataKind.String => Pattern is null ? $"String({MaxLength})" : $"String({MaxLength},/{Pattern}/)",
        DataKind.Enumeration => $"Enum({CodeListCode})",
        _ => Kind.ToString(),
    };
}

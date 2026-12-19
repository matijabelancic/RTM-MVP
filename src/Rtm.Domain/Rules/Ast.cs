namespace Rtm.Domain.Rules;

/// <summary>Expression tree of a validation rule. See docs/design/01-domain-model.md §1.6.</summary>
public abstract record Expr;

public sealed record NumberLiteral(decimal Value) : Expr;

/// <summary><c>{FORM.TABLE.ROW.COL}</c>; Row is <c>*</c> for an open-table column.</summary>
public sealed record CellRef(string Form, string Table, string Row, string Column) : Expr
{
    public bool IsOpen => Row == "*";

    public string TableKey => $"{Form}.{Table}";

    /// <summary>Fact key, e.g. <c>MOD_IFP.T_PASIVA.R0010.C0020</c>.</summary>
    public string Key => $"{Form}.{Table}.{Row}.{Column}";

    public override string ToString() => "{" + Key + "}";
}

/// <summary><c>{FORM.FIELD}</c>.</summary>
public sealed record FieldRef(string Form, string Field) : Expr
{
    public string Key => $"{Form}.{Field}";

    public override string ToString() => "{" + Key + "}";
}

public sealed record UnaryExpr(string Operator, Expr Operand) : Expr;

public sealed record BinaryExpr(string Operator, Expr Left, Expr Right) : Expr;

public sealed record CallExpr(string Function, IReadOnlyList<Expr> Arguments) : Expr;

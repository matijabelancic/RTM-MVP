namespace Rtm.Domain.Rules;

/// <summary>Supplies values during evaluation. Missing values are returned as null.</summary>
public interface IRuleValues
{
    decimal? Cell(CellRef cell);

    decimal? Field(FieldRef field);

    decimal? Aggregate(AggregateKey key);
}

/// <summary>
/// Evaluates compiled rules. Semantics: a missing value counts as 0 in arithmetic;
/// division by zero makes the rule "not evaluable" (null) instead of failing it.
/// </summary>
public static class RuleEvaluator
{
    /// <returns>true = passed, false = failed, null = could not be evaluated.</returns>
    public static bool? Evaluate(CompiledRule rule, IRuleValues values)
    {
        ArgumentNullException.ThrowIfNull(rule);
        try
        {
            return EvalBool(rule.Expression, values);
        }
        catch (DivideByZeroException)
        {
            return null;
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    private static bool EvalBool(Expr expr, IRuleValues values) => expr switch
    {
        UnaryExpr { Operator: "not" } u => !EvalBool(u.Operand, values),
        BinaryExpr { Operator: "and" } b => EvalBool(b.Left, values) && EvalBool(b.Right, values),
        BinaryExpr { Operator: "or" } b => EvalBool(b.Left, values) || EvalBool(b.Right, values),
        BinaryExpr b => Compare(b.Operator, EvalNumber(b.Left, values), EvalNumber(b.Right, values)),
        _ => throw new InvalidOperationException($"Expression {expr} is not boolean."),
    };

    private static bool Compare(string op, decimal left, decimal right) => op switch
    {
        "=" => left == right,
        "!=" => left != right,
        "<" => left < right,
        "<=" => left <= right,
        ">" => left > right,
        ">=" => left >= right,
        _ => throw new InvalidOperationException($"Unknown comparison '{op}'."),
    };

    private static decimal EvalNumber(Expr expr, IRuleValues values) => expr switch
    {
        NumberLiteral n => n.Value,
        CellRef c => values.Cell(c) ?? 0m,
        FieldRef f => values.Field(f) ?? 0m,
        UnaryExpr { Operator: "-" } u => -EvalNumber(u.Operand, values),
        BinaryExpr { Operator: "+" } b => EvalNumber(b.Left, values) + EvalNumber(b.Right, values),
        BinaryExpr { Operator: "-" } b => EvalNumber(b.Left, values) - EvalNumber(b.Right, values),
        BinaryExpr { Operator: "*" } b => EvalNumber(b.Left, values) * EvalNumber(b.Right, values),
        BinaryExpr { Operator: "/" } b => EvalNumber(b.Left, values) / EvalNumber(b.Right, values),
        CallExpr { Function: "abs" } call => Math.Abs(EvalNumber(call.Arguments[0], values)),
        CallExpr { Arguments: [CellRef column] } call =>
            values.Aggregate(new AggregateKey(call.Function, column.TableKey, column.Column)) ?? 0m,
        _ => throw new InvalidOperationException($"Expression {expr} is not numeric."),
    };
}

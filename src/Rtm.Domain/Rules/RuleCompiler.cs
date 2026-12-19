using Rtm.Domain.Dictionary;

namespace Rtm.Domain.Rules;

/// <summary>What the compiler needs to know about a template to type-check a rule.</summary>
public interface IRuleSymbols
{
    /// <summary>Type of a fixed-table cell, or null if it does not exist.</summary>
    DataType? FixedCell(string form, string table, string row, string column);

    /// <summary>Type of an open-table column, or null if the table is not open or the column does not exist.</summary>
    DataType? OpenColumn(string form, string table, string column);

    /// <summary>Type of a form field, or null.</summary>
    DataType? Field(string form, string field);
}

public enum RuleScope
{
    /// <summary>Evaluated once per submission, after the whole document has been read.</summary>
    Global,

    /// <summary>Evaluated once per row of one open table, while streaming.</summary>
    Row,
}

/// <summary>A parsed and type-checked rule, ready for evaluation.</summary>
public sealed record CompiledRule(
    string Code,
    Expr Expression,
    RuleScope Scope,
    string? RowTableKey,
    IReadOnlyCollection<AggregateKey> Aggregates);

/// <summary>An aggregate the validator must accumulate while streaming, e.g. sum of A1.T.C0080.</summary>
public sealed record AggregateKey(string Function, string TableKey, string Column)
{
    public override string ToString() => $"{Function}({TableKey}.*.{Column})";
}

public sealed class RuleCompilationException(string message, IReadOnlyList<string> errors) : Exception(message)
{
    public IReadOnlyList<string> Errors { get; } = errors;
}

/// <summary>Type checker. Rejects bad rules at design time (ADR-5).</summary>
public static class RuleCompiler
{
    private static readonly HashSet<string> Aggregates = ["sum", "count", "min", "max"];

    public static CompiledRule Compile(string code, string expression, IRuleSymbols symbols)
    {
        Expr ast;
        try
        {
            ast = RuleParser.Parse(expression);
        }
        catch (RuleSyntaxException ex)
        {
            throw new RuleCompilationException($"Rule {code}: {ex.Message}", [ex.Message]);
        }

        var context = new Context(symbols);
        var type = context.Check(ast, insideAggregate: false);
        if (type != ValueType.Boolean && context.Errors.Count == 0)
        {
            context.Errors.Add("A rule must evaluate to true/false (use a comparison such as = or >=).");
        }

        var openTables = context.OpenRefsOutsideAggregates.Select(r => r.TableKey).Distinct(StringComparer.Ordinal).ToList();
        if (openTables.Count > 1)
        {
            context.Errors.Add(
                $"A row-scoped rule may reference only one open table; found {string.Join(", ", openTables)}. Use sum/count/min/max for the others.");
        }

        var rowScoped = openTables.Count == 1;
        if (rowScoped && (context.FixedOrFieldRefs > 0 || context.AggregateKeys.Count > 0))
        {
            context.Errors.Add(
                "A row-scoped rule may reference only columns of its open table and constants (needed for streaming validation).");
        }

        if (context.Errors.Count > 0)
        {
            throw new RuleCompilationException($"Rule {code} is invalid: {string.Join(" ", context.Errors)}", context.Errors);
        }

        return new CompiledRule(
            code,
            ast,
            rowScoped ? RuleScope.Row : RuleScope.Global,
            rowScoped ? openTables[0] : null,
            context.AggregateKeys.ToList());
    }

    private enum ValueType
    {
        Number,
        Boolean,
        Error,
    }

    private sealed class Context(IRuleSymbols symbols)
    {
        public List<string> Errors { get; } = [];

        public List<CellRef> OpenRefsOutsideAggregates { get; } = [];

        public HashSet<AggregateKey> AggregateKeys { get; } = [];

        public int FixedOrFieldRefs { get; private set; }

        public ValueType Check(Expr expr, bool insideAggregate)
        {
            switch (expr)
            {
                case NumberLiteral:
                    return ValueType.Number;

                case CellRef cell when cell.IsOpen:
                    {
                        var type = symbols.OpenColumn(cell.Form, cell.Table, cell.Column);
                        if (type is null)
                        {
                            Errors.Add($"{cell} does not exist (expected an open-table column).");
                            return ValueType.Error;
                        }

                        if (!insideAggregate)
                        {
                            OpenRefsOutsideAggregates.Add(cell);
                        }

                        return RequireNumeric(cell.ToString(), type);
                    }

                case CellRef cell:
                    {
                        var type = symbols.FixedCell(cell.Form, cell.Table, cell.Row, cell.Column);
                        if (type is null)
                        {
                            Errors.Add($"{cell} does not exist (expected a fixed-table cell).");
                            return ValueType.Error;
                        }

                        FixedOrFieldRefs++;
                        return RequireNumeric(cell.ToString(), type);
                    }

                case FieldRef field:
                    {
                        var type = symbols.Field(field.Form, field.Field);
                        if (type is null)
                        {
                            Errors.Add($"{field} does not exist.");
                            return ValueType.Error;
                        }

                        FixedOrFieldRefs++;
                        return RequireNumeric(field.ToString(), type);
                    }

                case UnaryExpr { Operator: "-" } unary:
                    return Expect(unary.Operand, ValueType.Number, insideAggregate, "'-'") ? ValueType.Number : ValueType.Error;

                case UnaryExpr { Operator: "not" } unary:
                    return Expect(unary.Operand, ValueType.Boolean, insideAggregate, "'not'") ? ValueType.Boolean : ValueType.Error;

                case BinaryExpr binary when binary.Operator is "and" or "or":
                    {
                        var ok = Expect(binary.Left, ValueType.Boolean, insideAggregate, binary.Operator)
                                 & Expect(binary.Right, ValueType.Boolean, insideAggregate, binary.Operator);
                        return ok ? ValueType.Boolean : ValueType.Error;
                    }

                case BinaryExpr binary when binary.Operator is "+" or "-" or "*" or "/":
                    {
                        var ok = Expect(binary.Left, ValueType.Number, insideAggregate, binary.Operator)
                                 & Expect(binary.Right, ValueType.Number, insideAggregate, binary.Operator);
                        return ok ? ValueType.Number : ValueType.Error;
                    }

                case BinaryExpr binary:
                    {
                        var ok = Expect(binary.Left, ValueType.Number, insideAggregate, binary.Operator)
                                 & Expect(binary.Right, ValueType.Number, insideAggregate, binary.Operator);
                        return ok ? ValueType.Boolean : ValueType.Error;
                    }

                case CallExpr call when Aggregates.Contains(call.Function):
                    {
                        if (insideAggregate)
                        {
                            Errors.Add($"{call.Function}() cannot be nested inside another aggregate.");
                            return ValueType.Error;
                        }

                        if (call.Arguments is not [CellRef { IsOpen: true } column])
                        {
                            Errors.Add($"{call.Function}() takes exactly one open-table column, e.g. {call.Function}({{FORM.TABLE.*.C0010}}).");
                            return ValueType.Error;
                        }

                        var type = Check(column, insideAggregate: true);
                        if (type == ValueType.Error)
                        {
                            return ValueType.Error;
                        }

                        AggregateKeys.Add(new AggregateKey(call.Function, column.TableKey, column.Column));
                        return ValueType.Number;
                    }

                case CallExpr { Function: "abs" } call:
                    if (call.Arguments.Count != 1)
                    {
                        Errors.Add("abs() takes one argument.");
                        return ValueType.Error;
                    }

                    return Expect(call.Arguments[0], ValueType.Number, insideAggregate, "abs()") ? ValueType.Number : ValueType.Error;

                case CallExpr call:
                    Errors.Add($"Unknown function '{call.Function}'. Supported: abs, sum, count, min, max.");
                    return ValueType.Error;

                default:
                    Errors.Add($"Unsupported expression {expr}.");
                    return ValueType.Error;
            }
        }

        private bool Expect(Expr expr, ValueType expected, bool insideAggregate, string where)
        {
            var actual = Check(expr, insideAggregate);
            if (actual == ValueType.Error)
            {
                return false;
            }

            if (actual != expected)
            {
                Errors.Add($"{where} expects {(expected == ValueType.Number ? "a number" : "true/false")}.");
                return false;
            }

            return true;
        }

        private ValueType RequireNumeric(string what, DataType type)
        {
            if (!type.IsNumeric)
            {
                Errors.Add($"{what} is {type}; the MVP rule language supports numeric cells only.");
                return ValueType.Error;
            }

            return ValueType.Number;
        }
    }
}

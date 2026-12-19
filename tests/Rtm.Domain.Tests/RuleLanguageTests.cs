using Rtm.Domain.Common;
using Rtm.Domain.Rules;
using Rtm.Domain.Templates;
using Rtm.TestKit;

namespace Rtm.Domain.Tests;

public sealed class RuleLanguageTests
{
    private static readonly TemplateVersion Template = SampleTemplates.ModT();

    [Fact]
    public void Parser_respects_precedence()
    {
        var expr = RuleParser.Parse("1 + 2 * 3 = 7 and not 1 > 2");

        var and = Assert.IsType<BinaryExpr>(expr);
        Assert.Equal("and", and.Operator);
        var eq = Assert.IsType<BinaryExpr>(and.Left);
        var plus = Assert.IsType<BinaryExpr>(eq.Left);
        Assert.Equal("+", plus.Operator);
        Assert.IsType<BinaryExpr>(plus.Right); // 2 * 3 binds tighter
        Assert.IsType<UnaryExpr>(and.Right);
    }

    [Theory]
    [InlineData("{A.B.C}", "must be")]
    [InlineData("1 +", "Unexpected end")]
    [InlineData("{A.B.R0010.C0010", "Unclosed")]
    [InlineData("1 # 2", "Unexpected character")]
    public void Parser_reports_syntax_errors(string text, string expected)
    {
        var ex = Assert.Throws<RuleSyntaxException>(() => RuleParser.Parse(text));
        Assert.Contains(expected, ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{MOD_IFP.T_PASIVA.R0099.C0020} = 0", "does not exist")]
    [InlineData("{MOD_IFP.T_PASIVA.R0030.C0010} = 0", "does not exist")] // excluded cell
    [InlineData("{MOD_IFP.ContactPerson} = 0", "numeric cells only")]
    [InlineData("{MOD_IFP.T_PASIVA.R0010.C0020} + 1", "true/false")]
    [InlineData("{A1.T.*.C0080} >= {MOD_IFP.T_PASIVA.R0010.C0020}", "row-scoped")]
    [InlineData("sum({MOD_IFP.T_PASIVA.R0010.C0020}) > 0", "open-table column")]
    [InlineData("median({A1.T.*.C0080}) > 0", "Unknown function")]
    public void Type_checker_rejects_bad_rules_at_design_time(string expression, string expected)
    {
        var ex = Assert.Throws<DomainException>(() => Template.CompileOrThrow("X", expression));
        Assert.Contains(ex.Details, d => d.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void Open_column_outside_aggregate_makes_a_row_rule()
    {
        var rule = Template.CompileOrThrow("X", "{A1.T.*.C0080} >= 0 and {A1.T.*.C0080} < 1000000");

        Assert.Equal(RuleScope.Row, rule.Scope);
        Assert.Equal("A1.T", rule.RowTableKey);
    }

    [Fact]
    public void Aggregates_are_collected_for_global_rules()
    {
        var rule = Template.CompileOrThrow("X", "sum({A1.T.*.C0080}) <= {MOD_IFP.T_PASIVA.R0010.C0020} and count({A1.T.*.C0080}) > 0");

        Assert.Equal(RuleScope.Global, rule.Scope);
        Assert.Equal(2, rule.Aggregates.Count);
    }

    [Fact]
    public void Count_over_a_text_column_is_rejected_in_the_mvp()
    {
        // The MVP language is numeric-only: count over a text key column is rejected; documented limitation.
        Assert.Throws<DomainException>(() => Template.CompileOrThrow("X", "count({A1.T.*.C0020}) > 0"));
    }

    [Fact]
    public void Missing_values_count_as_zero_and_division_by_zero_is_not_evaluable()
    {
        var sum = Template.CompileOrThrow("X", "{MOD_IFP.T_PASIVA.R0010.C0020} = {MOD_IFP.T_PASIVA.R0020.C0020} + {MOD_IFP.T_PASIVA.R0030.C0020}");
        var div = Template.CompileOrThrow("Y", "{MOD_IFP.T_PASIVA.R0010.C0020} / {MOD_IFP.T_PASIVA.R0020.C0020} > 1");
        var values = new Values(new() { ["MOD_IFP.T_PASIVA.R0010.C0020"] = 100m, ["MOD_IFP.T_PASIVA.R0020.C0020"] = 100m });

        Assert.True(RuleEvaluator.Evaluate(sum, values)); // R0030 missing → 0
        Assert.Null(RuleEvaluator.Evaluate(div, new Values(new() { ["MOD_IFP.T_PASIVA.R0010.C0020"] = 1m })));
    }

    [Fact]
    public void Tolerance_with_abs()
    {
        var rule = Template.CompileOrThrow("X", "abs({MOD_IFP.T_PASIVA.R0010.C0020} - {MOD_IFP.T_PASIVA.R0020.C0020}) <= 0.01");

        Assert.True(RuleEvaluator.Evaluate(rule, new Values(new() { ["MOD_IFP.T_PASIVA.R0010.C0020"] = 10.005m, ["MOD_IFP.T_PASIVA.R0020.C0020"] = 10m })));
        Assert.False(RuleEvaluator.Evaluate(rule, new Values(new() { ["MOD_IFP.T_PASIVA.R0010.C0020"] = 10.02m, ["MOD_IFP.T_PASIVA.R0020.C0020"] = 10m })));
    }

    private sealed class Values(Dictionary<string, decimal> cells) : IRuleValues
    {
        public decimal? Cell(CellRef cell) => cells.TryGetValue(cell.Key, out var v) ? v : null;

        public decimal? Field(FieldRef field) => null;

        public decimal? Aggregate(AggregateKey key) => null;
    }
}

using Rtm.Domain.Common;
using Rtm.Domain.Dictionary;
using Rtm.Domain.Templates;
using Rtm.TestKit;

namespace Rtm.Domain.Tests;

public sealed class TemplateTests
{
    [Theory]
    [InlineData("MOD_T", true)]
    [InlineData("_x-1", true)]
    [InlineData("1ABC", false)]
    [InlineData("A.B", false)] // dots are rule separators (D-01)
    [InlineData("", false)]
    [InlineData("has space", false)]
    public void D01_codes_must_be_xml_safe(string code, bool valid) => Assert.Equal(valid, Codes.IsValid(code));

    [Fact]
    public void Fixed_table_cells_are_rows_times_columns_minus_excluded()
    {
        var table = SampleTemplates.ModT().Forms.Single(f => f.Code == "MOD_IFP").Tables.Single();

        var cells = table.Cells();

        Assert.Equal(5, cells.Count); // 3 rows x 2 columns - 1 excluded
        Assert.DoesNotContain(cells, c => c.Code == "R0030C0010");
        var cell = Assert.Single(cells, c => c.Code == "R0010C0020");
        Assert.True(cell.Required);
        Assert.Equal(DataKind.Decimal, cell.DataType!.Kind);
        Assert.Equal("MAMOUNT|DPozicija=020", cell.Signature);
    }

    [Fact]
    public void Open_table_cells_are_columns_and_key_columns_are_required()
    {
        var table = SampleTemplates.ModT().Forms.Single(f => f.Code == "A1").Tables.Single();

        var cells = table.Cells();

        Assert.Equal(new[] { "C0010", "C0020", "C0050", "C0080" }, cells.Select(c => c.Code));
        Assert.True(cells.Single(c => c.Code == "C0020").Required);
        Assert.False(cells.Single(c => c.Code == "C0050").Required);
    }

    [Fact]
    public void D03_open_table_needs_a_key_and_no_rows()
    {
        var version = SampleTemplates.ModT();
        var table = version.Forms.Single(f => f.Code == "A1").Tables.Single();

        var ex = Assert.Throws<DomainException>(() => version.SetTableLayout(table.Id, new TableLayout
        {
            Columns = [new Ordinate { Code = "C0010", Label = "x", DataType = DataType.Integer() }],
            Rows = [new Ordinate { Code = "R0010", Label = "y" }],
        }));

        Assert.Contains(ex.Details, d => d.Contains("key column", StringComparison.Ordinal));
        Assert.Contains(ex.Details, d => d.Contains("must not define row ordinates", StringComparison.Ordinal));
    }

    [Fact]
    public void D03_fixed_table_rejects_duplicate_ordinates_and_unknown_excluded_cells()
    {
        var version = SampleTemplates.ModT();
        var table = version.Forms.Single(f => f.Code == "MOD_IFP").Tables.Single();

        var ex = Assert.Throws<DomainException>(() => version.SetTableLayout(table.Id, new TableLayout
        {
            Columns = [new Ordinate { Code = "C0010", Label = "a" }, new Ordinate { Code = "C0010", Label = "b" }],
            Rows = [new Ordinate { Code = "R0010", Label = "r" }],
            ExcludedCells = ["R9999C0010"],
        }));

        Assert.Contains(ex.Details, d => d.Contains("Duplicate column", StringComparison.Ordinal));
        Assert.Contains(ex.Details, d => d.Contains("does not exist", StringComparison.Ordinal));
    }

    [Fact]
    public void D02_published_version_is_immutable()
    {
        var version = SampleTemplates.ModT();
        version.MarkPublished("abc", "tester", DateTimeOffset.UtcNow);

        Assert.Throws<DomainException>(() => version.AddForm("NEW", "New"));
        Assert.Throws<DomainException>(() => version.AddRule("R9", "1 = 1", RuleSeverity.Error, "x"));
        Assert.Throws<DomainException>(() => version.SetTableLayout(version.Forms[0].Tables[0].Id, new TableLayout()));
    }

    [Fact]
    public void Copy_as_draft_is_a_deep_copy_with_new_identities()
    {
        var report = SampleTemplates.Report();
        var original = SampleTemplates.ModT(report);
        original.MarkPublished("abc", "tester", DateTimeOffset.UtcNow);

        var copy = original.CopyAsDraft(report, new VersionNumber(3, 1), SampleTemplates.ValidFrom);

        Assert.Equal(TemplateStatus.Draft, copy.Status);
        Assert.Equal(original.Id, copy.BasedOnVersionId);
        Assert.Equal(original.Forms.Select(f => f.Code), copy.Forms.Select(f => f.Code));
        Assert.DoesNotContain(copy.Forms, f => original.Forms.Any(o => o.Id == f.Id));
        Assert.All(copy.Forms, f => Assert.Equal(copy.Id, f.TemplateVersionId));
        Assert.Equal(original.Rules.Count, copy.Rules.Count);

        // Changing the copy leaves the published original untouched.
        var copyTable = copy.Forms.Single(f => f.Code == "A1").Tables.Single();
        var layout = copyTable.Layout.Clone();
        layout.Columns.Add(new Ordinate { Code = "C0090", Label = "Extra", Order = 50, DataType = DataType.Integer() });
        copy.SetTableLayout(copyTable.Id, layout);
        Assert.Equal(4, original.Forms.Single(f => f.Code == "A1").Tables.Single().Layout.Columns.Count);
    }

    [Fact]
    public void New_version_number_must_increase()
    {
        var report = SampleTemplates.Report();
        var original = SampleTemplates.ModT(report);

        Assert.Throws<DomainException>(() => original.CopyAsDraft(report, new VersionNumber(2, 9), SampleTemplates.ValidFrom));
    }

    [Fact]
    public void D05_missing_code_list_blocks_publishing()
    {
        var version = SampleTemplates.ModT();
        var lists = SampleTemplates.CodeLists().Where(c => c.Key != "CURRENCY").ToDictionary(c => c.Key, c => c.Value);

        var issues = version.ValidateForPublish(lists);

        Assert.Contains(issues, i => i.Path == "CURRENCY");
    }

    [Fact]
    public void Sample_template_is_publishable()
    {
        Assert.Empty(SampleTemplates.ModT().ValidateForPublish(SampleTemplates.CodeLists()));
    }

    [Fact]
    public void Retired_code_list_items_are_not_in_the_snapshot()
    {
        var snapshot = SampleTemplates.Currency().SnapshotAt(SampleTemplates.ValidFrom);

        Assert.Equal(new[] { "EUR", "USD" }, snapshot.Items.Select(i => i.Code));
    }

    [Fact]
    public void D07_resolution_picks_highest_published_version_covering_the_period()
    {
        var report = SampleTemplates.Report();
        var v30 = SampleTemplates.ModT(report);
        v30.MarkPublished("a", "t", DateTimeOffset.UtcNow);
        var v31 = v30.CopyAsDraft(report, new VersionNumber(3, 1), SampleTemplates.ValidFrom);
        v31.MarkPublished("b", "t", DateTimeOffset.UtcNow);
        var v40Draft = v31.CopyAsDraft(report, new VersionNumber(4, 0), new DateOnly(2027, 1, 1));

        Assert.Same(v31, TemplateVersion.Resolve([v30, v31, v40Draft], new DateOnly(2026, 12, 31)));
        Assert.Same(v31, TemplateVersion.Resolve([v30, v31, v40Draft], new DateOnly(2027, 12, 31))); // 4.0 is not published
        Assert.Null(TemplateVersion.Resolve([v30, v31], new DateOnly(2025, 12, 31)));
    }

    [Fact]
    public void Field_and_table_codes_are_unique_within_a_form()
    {
        var version = SampleTemplates.ModT();
        var form = version.Forms.Single(f => f.Code == "MOD_IFP");

        Assert.Throws<DomainException>(() => version.AddTable(form.Id, "Employees", "Clash", TableKind.Fixed));
    }
}

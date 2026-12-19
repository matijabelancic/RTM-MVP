using System.Diagnostics;
using System.Text;
using Rtm.Generation;
using Rtm.TestKit;

namespace Rtm.Validation.Tests;

/// <summary>Validation corpus for the reference template: each case states the expected verdict and findings.</summary>
public sealed class SubmissionValidationTests
{
    private static readonly PackageValidator Validator = CreateValidator();

    private static PackageValidator CreateValidator()
    {
        var version = SampleTemplates.ModT();
        var package = PackageGenerator.Generate(version, SampleTemplates.CodeLists());
        return PackageValidator.Create(version, package.Xsd);
    }

    private static ValidationResult Validate(SampleSubmission submission, ValidationOptions? options = null)
    {
        using var stream = submission.ToStream();
        return Validator.Validate(stream, options);
    }

    [Fact]
    public void Valid_submission_passes_with_header_and_statistics()
    {
        var result = Validate(new SampleSubmission());

        Assert.True(result.IsValid, string.Join("\n", result.Findings));
        Assert.Empty(result.Findings);
        Assert.Equal("BANK001", result.Header.EntityCode);
        Assert.Equal(new DateOnly(2026, 12, 31), result.Header.PeriodEnd);
        Assert.Equal(2, result.Statistics.OpenRows);
    }

    [Fact]
    public void Unknown_code_list_value_is_a_schema_error()
    {
        var submission = new SampleSubmission();
        submission.Securities[0] = ("XXX", "HR0000000001", "EUR", 1000m);

        var result = Validate(submission);

        Assert.False(result.IsValid);
        Assert.Contains(result.Findings, f => f.Kind == FindingKind.Schema && f.Line is not null);
    }

    [Fact]
    public void Retired_code_list_value_is_rejected()
    {
        var submission = new SampleSubmission();
        submission.Securities[0] = ("OBV", "HR0000000001", "HRK", 1000m);

        Assert.False(Validate(submission).IsValid);
    }

    [Fact]
    public void Missing_required_field_is_a_schema_error()
    {
        var result = Validate(new SampleSubmission { IncludeEmployees = false });

        Assert.Contains(result.Findings, f => f.Kind == FindingKind.Schema);
    }

    [Fact]
    public void Duplicate_open_table_key_is_rejected()
    {
        var submission = new SampleSubmission();
        submission.Securities.Add(("OBV", "HR0000000001", "USD", 10m));

        var result = Validate(submission);

        Assert.False(result.IsValid);
        Assert.Contains(result.Findings, f => f.Kind == FindingKind.Schema);
    }

    [Fact]
    public void Failing_global_rule_is_reported()
    {
        var result = Validate(new SampleSubmission { R0010 = 999m });

        var finding = Assert.Single(result.Findings);
        Assert.Equal(FindingKind.Rule, finding.Kind);
        Assert.Equal("R001", finding.Code);
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Failing_row_rule_points_to_the_row_and_its_key()
    {
        var submission = new SampleSubmission();
        submission.Securities[1] = ("KZ", "HR0000000002", null, -5m);

        var result = Validate(submission);

        var finding = Assert.Single(result.Findings);
        Assert.Equal("R002", finding.Code);
        Assert.Equal("A1.T row 2 (C0020=HR0000000002)", finding.Location);
        Assert.NotNull(finding.Line);
    }

    [Fact]
    public void Warning_rule_does_not_make_the_submission_invalid()
    {
        var submission = new SampleSubmission();
        submission.Securities[0] = ("OBV", "HR0000000001", "EUR", 5000m); // sum 5500 > 10 x 300

        var result = Validate(submission);

        var finding = Assert.Single(result.Findings);
        Assert.Equal("R003", finding.Code);
        Assert.Equal(FindingSeverity.Warning, finding.Severity);
        Assert.True(result.IsValid);
    }

    [Fact]
    public void Rules_are_skipped_when_the_document_is_schema_invalid()
    {
        var submission = new SampleSubmission { R0010 = 999m };
        submission.Securities[0] = ("XXX", "HR0000000001", "EUR", 1000m);

        var result = Validate(submission);

        Assert.DoesNotContain(result.Findings, f => f.Kind == FindingKind.Rule);
    }

    [Fact]
    public void Wrong_template_version_namespace_is_fatal()
    {
        var result = Validate(new SampleSubmission { Namespace = "urn:rtm:report:MOD_T:2.0" });

        Assert.False(result.IsValid);
        Assert.Contains(result.Findings, f => f.Code == "WRONG_DOCUMENT");
    }

    [Fact]
    public void Malformed_xml_is_fatal()
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("<Report xmlns=\"urn:rtm:report:MOD_T:3.0\"><Header>"));

        var result = Validator.Validate(stream);

        Assert.Contains(result.Findings, f => f.Code == "MALFORMED_XML");
    }

    [Fact]
    public void Findings_are_capped()
    {
        var submission = new SampleSubmission();
        submission.Securities.Clear();
        for (var i = 0; i < 20; i++)
        {
            submission.Securities.Add(("XXX", $"HR{i:D9}{i % 10}", null, 1m));
        }

        var result = Validate(submission, new ValidationOptions { MaxFindings = 5 });

        Assert.True(result.Truncated);
        Assert.Contains(result.Findings, f => f.Code == "TOO_MANY_FINDINGS");
        Assert.True(result.Findings.Count <= 6);
    }

    [Fact]
    public void Large_open_table_is_streamed()
    {
        var submission = new SampleSubmission();
        submission.Securities.Clear();
        for (var i = 1; i <= 50_000; i++)
        {
            submission.Securities.Add(("OBV", $"HR{i:D9}{i % 10}", "EUR", 0.01m));
        }

        var stopwatch = Stopwatch.StartNew();
        var result = Validate(submission);
        stopwatch.Stop();

        Assert.True(result.IsValid, string.Join("\n", result.Findings.Take(5)));
        Assert.Equal(50_000, result.Statistics.OpenRows);
        Assert.Equal(50_002, result.Statistics.RuleEvaluations); // R002 once per row + R001 + R003
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(30), $"took {stopwatch.Elapsed}");
    }
}

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using Rtm.Domain.Common;
using Rtm.TestKit;

namespace Rtm.Generation.Tests;

public sealed class GenerationTests
{
    private static readonly XNamespace Xs = "http://www.w3.org/2001/XMLSchema";

    [Fact]
    public void Generated_xsd_compiles()
    {
        var package = PackageGenerator.Generate(SampleTemplates.ModT(), SampleTemplates.CodeLists());

        var set = new XmlSchemaSet();
        using var reader = XmlReader.Create(new MemoryStream(package.Xsd));
        set.Add(null, reader);
        set.Compile(); // throws XmlSchemaException when invalid

        Assert.True(set.IsCompiled);
    }

    [Fact]
    public void Generation_is_deterministic_across_runs_and_cultures()
    {
        var first = PackageGenerator.Generate(SampleTemplates.ModT(), SampleTemplates.CodeLists());

        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("hr-HR"); // decimal comma, different collation
            var second = PackageGenerator.Generate(SampleTemplates.ModT(), SampleTemplates.CodeLists());
            Assert.Equal(first.Sha256, second.Sha256);
            Assert.Equal(first.Xsd, second.Xsd);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Xsd_has_versioned_namespace_header_fixed_and_open_tables()
    {
        var xsd = XDocument.Load(new MemoryStream(PackageGenerator.Generate(SampleTemplates.ModT(), SampleTemplates.CodeLists()).Xsd));
        var schema = xsd.Root!;

        Assert.Equal("urn:rtm:report:MOD_T:3.0", (string?)schema.Attribute("targetNamespace"));
        Assert.NotNull(Element(schema, "Header"));
        Assert.NotNull(Element(schema, "R0010"));
        Assert.Null(Element(schema, "R0030")?.Descendants(Xs + "element").FirstOrDefault(e => (string?)e.Attribute("name") == "C0010")); // excluded cell
        Assert.NotNull(Element(schema, "Row"));
        Assert.Equal("unbounded", (string?)Element(schema, "Row")!.Attribute("maxOccurs"));
        Assert.Single(schema.Descendants(Xs + "unique"));
    }

    [Fact]
    public void Enumerations_come_from_the_snapshot_without_retired_items()
    {
        var xsd = XDocument.Load(new MemoryStream(PackageGenerator.Generate(SampleTemplates.ModT(), SampleTemplates.CodeLists()).Xsd));

        var currency = xsd.Root!.Elements(Xs + "simpleType").Single(t => (string?)t.Attribute("name") == "Enum_CURRENCY");
        var values = currency.Descendants(Xs + "enumeration").Select(e => (string?)e.Attribute("value")).ToList();

        Assert.Equal(new[] { "EUR", "USD" }, values);
    }

    [Fact]
    public void Definition_contains_frozen_code_lists_forms_and_rules_but_no_timestamps()
    {
        var package = PackageGenerator.Generate(SampleTemplates.ModT(), SampleTemplates.CodeLists());
        var text = Encoding.UTF8.GetString(package.DefinitionXml);

        Assert.Contains("<CodeList code=\"CURRENCY\"", text, StringComparison.Ordinal);
        Assert.Contains("kind=\"Open\"", text, StringComparison.Ordinal);
        Assert.Contains("<Rule code=\"R002\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("publishedAt", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Unpublishable_template_is_rejected_with_all_issues()
    {
        var lists = new Dictionary<string, Rtm.Domain.Dictionary.CodeListSnapshot>();

        var ex = Assert.Throws<DomainException>(() => PackageGenerator.Generate(SampleTemplates.ModT(), lists));

        Assert.Equal(2, ex.Details.Count); // both code lists missing
    }

    [Fact]
    public void Golden_xsd_matches_approved_file() => AssertGolden("MOD_T_3.0.xsd", PackageGenerator.Generate(SampleTemplates.ModT(), SampleTemplates.CodeLists()).Xsd);

    [Fact]
    public void Golden_definition_matches_approved_file() => AssertGolden("MOD_T_3.0.definition.xml", PackageGenerator.Generate(SampleTemplates.ModT(), SampleTemplates.CodeLists()).DefinitionXml);

    private static XElement? Element(XElement schema, string name) =>
        schema.Descendants(Xs + "element").FirstOrDefault(e => (string?)e.Attribute("name") == name);

    /// <summary>
    /// Approval-style golden test. A change to generated output fails and writes *.received.* next to the golden
    /// file; review the diff and, if intended, replace the golden file with it. On a developer machine a missing
    /// golden file is created on first run (commit it after review); in CI (CI=true) a missing file fails.
    /// </summary>
    private static void AssertGolden(string fileName, byte[] actual, [CallerFilePath] string sourceFile = "")
    {
        var directory = Path.Combine(Path.GetDirectoryName(sourceFile)!, "Golden");
        var golden = Path.Combine(directory, fileName);
        var received = Path.Combine(directory, Path.GetFileNameWithoutExtension(fileName) + ".received" + Path.GetExtension(fileName));
        Directory.CreateDirectory(directory);

        if (File.Exists(golden) && File.ReadAllBytes(golden).AsSpan().SequenceEqual(actual))
        {
            if (File.Exists(received))
            {
                File.Delete(received);
            }

            return;
        }

        if (!File.Exists(golden) && !string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase))
        {
            File.WriteAllBytes(golden, actual); // first run: approve-by-review via the commit diff
            return;
        }

        File.WriteAllBytes(received, actual);
        Assert.Fail(File.Exists(golden)
            ? $"Generated output differs from {golden}. Review {received} and replace the golden file if the change is intended."
            : $"No golden file yet. Review {received} and rename it to {fileName} to approve it.");
    }
}

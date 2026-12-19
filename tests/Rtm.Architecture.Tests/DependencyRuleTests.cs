using System.Reflection;

namespace Rtm.Architecture.Tests;

/// <summary>Layers depend inward only. Domain, Generation and Validation are the regulatory contract and stay infrastructure-free.</summary>
public sealed class DependencyRuleTests
{
    private static readonly Assembly Domain = typeof(Rtm.Domain.Templates.TemplateVersion).Assembly;
    private static readonly Assembly Generation = typeof(Rtm.Generation.XsdGenerator).Assembly;
    private static readonly Assembly Validation = typeof(Rtm.Validation.PackageValidator).Assembly;
    private static readonly Assembly Infrastructure = typeof(Rtm.Infrastructure.Persistence.RtmDbContext).Assembly;

    private static string[] References(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!).ToArray();

    [Fact]
    public void Domain_references_only_the_base_class_library()
    {
        var offending = References(Domain).Where(n => !n.StartsWith("System", StringComparison.Ordinal) && n != "netstandard").ToList();

        Assert.Empty(offending);
    }

    [Theory]
    [InlineData("Generation")]
    [InlineData("Validation")]
    public void Contract_libraries_do_not_reference_infrastructure(string name)
    {
        var assembly = name == "Generation" ? Generation : Validation;
        var references = References(assembly);

        Assert.DoesNotContain(references, r => r.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
        Assert.DoesNotContain(references, r => r.StartsWith("Npgsql", StringComparison.Ordinal));
        Assert.DoesNotContain(references, r => r.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
        Assert.DoesNotContain("Rtm.Infrastructure", references);
    }

    [Fact]
    public void Infrastructure_does_not_reference_generation_or_api()
    {
        var references = References(Infrastructure);

        Assert.DoesNotContain("Rtm.Api", references);
        Assert.DoesNotContain("Rtm.Generation", references);
    }

    [Fact]
    public void Domain_entities_have_no_public_setters()
    {
        var offenders = Domain.GetTypes()
            .Where(t => t.IsClass && t.IsPublic && t.Namespace is "Rtm.Domain.Templates" or "Rtm.Domain.Dictionary" or "Rtm.Domain.Submissions")
            .Where(t => t.Name is not "TableLayout") // value-object container persisted as JSON, mutated only via Clone + SetLayout
            .Where(t => !IsRecord(t))
            .SelectMany(t => t.GetProperties().Where(p => p.SetMethod?.IsPublic == true).Select(p => $"{t.Name}.{p.Name}"))
            .ToList();

        Assert.Empty(offenders);
    }

    private static bool IsRecord(Type type) => type.GetMethod("<Clone>$") is not null;
}

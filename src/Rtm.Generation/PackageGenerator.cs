using System.Security.Cryptography;
using Rtm.Domain.Common;
using Rtm.Domain.Dictionary;
using Rtm.Domain.Templates;

namespace Rtm.Generation;

/// <summary>The immutable output of publishing a template version.</summary>
/// <param name="DefinitionXml">Self-contained XML report definition (UTF-8).</param>
/// <param name="Xsd">Schema for submissions (UTF-8).</param>
/// <param name="Sha256">Lower-case hex SHA-256 over definition and XSD (length-prefixed).</param>
/// <param name="CodeLists">The frozen code-list values embedded in the package (ADR-4).</param>
public sealed record GeneratedPackage(byte[] DefinitionXml, byte[] Xsd, string Sha256, IReadOnlyList<CodeListSnapshot> CodeLists);

public static class PackageGenerator
{
    /// <summary>
    /// Validates the design, then generates definition + XSD + hash.
    /// <paramref name="codeLists"/> are all code lists known to the dictionary, snapshotted at the version's ValidFrom.
    /// </summary>
    /// <exception cref="DomainException">The template has design issues.</exception>
    public static GeneratedPackage Generate(TemplateVersion version, IReadOnlyDictionary<string, CodeListSnapshot> codeLists)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(codeLists);

        var issues = version.ValidateForPublish(codeLists);
        if (issues.Count > 0)
        {
            throw new DomainException(
                $"Template {version.ReportCode} {version.Number} cannot be published: {issues.Count} design issue(s).",
                issues.Select(i => i.ToString()).ToList());
        }

        var used = version.ReferencedCodeLists().Select(code => codeLists[code]).ToList();
        var usedByCode = used.ToDictionary(c => c.Code, StringComparer.Ordinal);

        var definition = DefinitionGenerator.Generate(version, used);
        var xsd = XsdGenerator.Generate(version, usedByCode);
        return new GeneratedPackage(definition, xsd, Hash(definition, xsd), used);
    }

    public static string Hash(byte[] definition, byte[] xsd)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(xsd);
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(BitConverter.GetBytes((long)definition.Length));
        sha.AppendData(definition);
        sha.AppendData(BitConverter.GetBytes((long)xsd.Length));
        sha.AppendData(xsd);
        return Convert.ToHexStringLower(sha.GetHashAndReset());
    }
}

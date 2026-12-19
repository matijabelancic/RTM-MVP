using System.Text;
using System.Xml;
using Rtm.Domain.Templates;

namespace Rtm.Generation;

/// <summary>Shared settings that make generated XML byte-for-byte reproducible (ADR-9).</summary>
internal static class XmlOutput
{
    public static XmlWriterSettings Settings => new()
    {
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        Indent = true,
        IndentChars = "  ",
        NewLineChars = "\n",
        NewLineHandling = NewLineHandling.Replace,
        OmitXmlDeclaration = false,
        CloseOutput = false,
    };

    public static byte[] Write(Action<XmlWriter> body)
    {
        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, Settings))
        {
            body(writer);
        }

        return stream.ToArray();
    }
}

/// <summary>Naming conventions shared by the generator and the validator.</summary>
public static class Namespaces
{
    public const string Definition = "urn:rtm:definition:1";

    public static string ForReport(string reportCode, VersionNumber version) => $"urn:rtm:report:{reportCode}:{version}";

    public const string HeaderElement = "Header";
    public const string EntityCodeElement = "EntityCode";
    public const string PeriodEndElement = "PeriodEnd";
    public const string OpenRowElement = "Row";
    public const string RootElement = "Report";
}

internal static class Ordering
{
    public static IEnumerable<Form> Sorted(this IEnumerable<Form> forms) =>
        forms.OrderBy(f => f.Order).ThenBy(f => f.Code, StringComparer.Ordinal);

    public static IEnumerable<Table> Sorted(this IEnumerable<Table> tables) =>
        tables.OrderBy(t => t.Order).ThenBy(t => t.Code, StringComparer.Ordinal);

    public static IEnumerable<Ordinate> Sorted(this IEnumerable<Ordinate> ordinates) =>
        ordinates.OrderBy(o => o.Order).ThenBy(o => o.Code, StringComparer.Ordinal);
}

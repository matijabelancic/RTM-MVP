using System.Globalization;
using System.Xml;
using Rtm.Domain.Dictionary;
using Rtm.Domain.Templates;

namespace Rtm.Generation;

/// <summary>
/// Generates the XML report definition: a self-contained, archivable description of the template
/// including the frozen code lists. It deliberately contains no timestamps so it is reproducible.
/// </summary>
public static class DefinitionGenerator
{
    private const string Ns = Namespaces.Definition;

    public static byte[] Generate(TemplateVersion version, IReadOnlyList<CodeListSnapshot> codeLists)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(codeLists);

        return XmlOutput.Write(w =>
        {
            w.WriteStartDocument();
            w.WriteStartElement("ReportDefinition", Ns);
            w.WriteAttributeString("reportCode", version.ReportCode);
            w.WriteAttributeString("version", version.Number.ToString());
            w.WriteAttributeString("validFrom", Date(version.ValidFrom));
            if (version.ValidTo is { } validTo)
            {
                w.WriteAttributeString("validTo", Date(validTo));
            }

            w.WriteAttributeString("submissionNamespace", Namespaces.ForReport(version.ReportCode, version.Number));

            w.WriteStartElement("CodeLists", Ns);
            foreach (var list in codeLists.OrderBy(c => c.Code, StringComparer.Ordinal))
            {
                w.WriteStartElement("CodeList", Ns);
                w.WriteAttributeString("code", list.Code);
                w.WriteAttributeString("name", list.Name);
                foreach (var item in list.Items)
                {
                    w.WriteStartElement("Item", Ns);
                    w.WriteAttributeString("code", item.Code);
                    w.WriteAttributeString("label", item.Label);
                    w.WriteEndElement();
                }

                w.WriteEndElement();
            }

            w.WriteEndElement(); // CodeLists

            w.WriteStartElement("Forms", Ns);
            foreach (var form in version.Forms.Sorted())
            {
                WriteForm(w, form);
            }

            w.WriteEndElement(); // Forms

            w.WriteStartElement("Rules", Ns);
            foreach (var rule in version.Rules.OrderBy(r => r.Code, StringComparer.Ordinal))
            {
                w.WriteStartElement("Rule", Ns);
                w.WriteAttributeString("code", rule.Code);
                w.WriteAttributeString("severity", rule.Severity.ToString());
                w.WriteElementString("Expression", Ns, rule.Expression);
                w.WriteElementString("Message", Ns, rule.Message);
                w.WriteEndElement();
            }

            w.WriteEndElement(); // Rules
            w.WriteEndElement(); // ReportDefinition
            w.WriteEndDocument();
        });
    }

    private static void WriteForm(XmlWriter w, Form form)
    {
        w.WriteStartElement("Form", Ns);
        w.WriteAttributeString("code", form.Code);
        w.WriteAttributeString("name", form.Name);
        w.WriteAttributeString("required", Bool(form.Required));

        foreach (var field in form.Fields)
        {
            w.WriteStartElement("Field", Ns);
            w.WriteAttributeString("code", field.Code);
            w.WriteAttributeString("label", field.Label);
            w.WriteAttributeString("required", Bool(field.Required));
            Optional(w, "metric", field.MetricCode);
            WriteDataType(w, field.DataType);
            w.WriteEndElement();
        }

        foreach (var table in form.Tables.Sorted())
        {
            w.WriteStartElement("Table", Ns);
            w.WriteAttributeString("code", table.Code);
            w.WriteAttributeString("name", table.Name);
            w.WriteAttributeString("kind", table.Kind.ToString());

            w.WriteStartElement("Columns", Ns);
            foreach (var column in table.Layout.Columns.Sorted())
            {
                WriteOrdinate(w, column);
            }

            w.WriteEndElement();

            if (table.Kind == TableKind.Fixed)
            {
                w.WriteStartElement("Rows", Ns);
                foreach (var row in table.Layout.Rows.Sorted())
                {
                    WriteOrdinate(w, row);
                }

                w.WriteEndElement();

                if (table.Layout.ExcludedCells.Count > 0)
                {
                    w.WriteStartElement("ExcludedCells", Ns);
                    foreach (var cell in table.Layout.ExcludedCells.Order(StringComparer.Ordinal))
                    {
                        w.WriteStartElement("Cell", Ns);
                        w.WriteAttributeString("code", cell);
                        w.WriteEndElement();
                    }

                    w.WriteEndElement();
                }
            }

            w.WriteEndElement(); // Table
        }

        w.WriteEndElement(); // Form
    }

    private static void WriteOrdinate(XmlWriter w, Ordinate ordinate)
    {
        w.WriteStartElement("Ordinate", Ns);
        w.WriteAttributeString("code", ordinate.Code);
        w.WriteAttributeString("label", ordinate.Label);
        w.WriteAttributeString("order", ordinate.Order.ToString(CultureInfo.InvariantCulture));
        if (ordinate.IsKey)
        {
            w.WriteAttributeString("key", "true");
        }

        if (ordinate.Required)
        {
            w.WriteAttributeString("required", "true");
        }

        Optional(w, "metric", ordinate.MetricCode);
        Optional(w, "description", ordinate.Description);
        if (ordinate.DataType is not null)
        {
            WriteDataType(w, ordinate.DataType);
        }

        foreach (var (dimension, member) in ordinate.Coordinates.OrderBy(c => c.Key, StringComparer.Ordinal))
        {
            w.WriteStartElement("Coordinate", Ns);
            w.WriteAttributeString("dimension", dimension);
            w.WriteAttributeString("member", member);
            w.WriteEndElement();
        }

        w.WriteEndElement();
    }

    private static void WriteDataType(XmlWriter w, DataType type)
    {
        w.WriteStartElement("DataType", Ns);
        w.WriteAttributeString("kind", type.Kind.ToString());
        Optional(w, "precision", type.Precision?.ToString(CultureInfo.InvariantCulture));
        Optional(w, "scale", type.Scale?.ToString(CultureInfo.InvariantCulture));
        Optional(w, "maxLength", type.MaxLength?.ToString(CultureInfo.InvariantCulture));
        Optional(w, "pattern", type.Pattern);
        Optional(w, "codeList", type.CodeListCode);
        w.WriteEndElement();
    }

    private static void Optional(XmlWriter w, string name, string? value)
    {
        if (value is not null)
        {
            w.WriteAttributeString(name, value);
        }
    }

    private static string Bool(bool value) => value ? "true" : "false";

    private static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

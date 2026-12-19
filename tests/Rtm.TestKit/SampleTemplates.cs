using System.Globalization;
using System.Text;
using Rtm.Domain.Dictionary;
using Rtm.Domain.Templates;

namespace Rtm.TestKit;

/// <summary>
/// A small MOD_T-like reference template (see docs/11-sample-data-MOD_T.md): one fixed table (liabilities),
/// one open table (long-term debt securities), fields, code lists and three rules.
/// </summary>
public static class SampleTemplates
{
    public const string ReportCode = "MOD_T";
    public static readonly DateOnly ValidFrom = new(2026, 1, 1);

    public static CodeList Currency()
    {
        var list = new CodeList("CURRENCY", "Currency");
        list.AddItem("EUR", "Euro");
        list.AddItem("USD", "US dollar");
        list.AddItem("HRK", "Croatian kuna", validTo: new DateOnly(2022, 12, 31)); // retired: must not appear in a 2026 package
        return list;
    }

    public static CodeList SecurityType()
    {
        var list = new CodeList("HANFA_VrstaDugDuznickogVP", "Vrsta dugoročnog dužničkog vrijednosnog papira");
        list.AddItem("OBV", "Obveznica");
        list.AddItem("KZ", "Komercijalni zapis");
        return list;
    }

    public static IReadOnlyDictionary<string, CodeListSnapshot> CodeLists(DateOnly? at = null) =>
        new[] { Currency(), SecurityType() }.ToDictionary(c => c.Code, c => c.SnapshotAt(at ?? ValidFrom), StringComparer.Ordinal);

    public static Report Report() => new(ReportCode, "Godišnje izvješće mirovinskog osiguravajućeg društva", ReportingFrequency.Yearly);

    public static TemplateVersion ModT(Report? report = null)
    {
        var version = TemplateVersion.CreateFirst(report ?? Report(), new VersionNumber(3, 0), ValidFrom);

        // Form 1: statement of financial position with fields and a fixed table.
        var ifp = version.AddForm("MOD_IFP", "Izvještaj o financijskom položaju", required: true);
        version.SetFields(ifp.Id,
        [
            new Field { Code = "ContactPerson", Label = "Contact person", DataType = DataType.String(100) },
            new Field { Code = "Employees", Label = "Number of employees", DataType = DataType.Integer(), Required = true },
        ]);
        var pasiva = version.AddTable(ifp.Id, "T_PASIVA", "Pasiva", TableKind.Fixed);
        version.SetTableLayout(pasiva.Id, new TableLayout
        {
            Columns =
            [
                new Ordinate { Code = "C0010", Label = "Zadnji dan prethodne poslovne godine", Order = 10, DataType = DataType.Decimal(18, 2) },
                new Ordinate { Code = "C0020", Label = "Izvještajni datum", Order = 20, DataType = DataType.Decimal(18, 2), Required = true },
            ],
            Rows =
            [
                new Ordinate { Code = "R0010", Label = "KAPITAL I REZERVE", Order = 10, MetricCode = "MAMOUNT", Coordinates = new() { ["DPozicija"] = "020" } },
                new Ordinate { Code = "R0020", Label = "Upisani kapital", Order = 20, MetricCode = "MAMOUNT", Coordinates = new() { ["DPozicija"] = "021" } },
                new Ordinate { Code = "R0030", Label = "Rezerve kapitala", Order = 30, MetricCode = "MAMOUNT", Coordinates = new() { ["DPozicija"] = "022" } },
            ],
            ExcludedCells = ["R0030C0010"],
        });

        // Form 2: an open table of securities, rows identified by ISIN.
        var a1 = version.AddForm("A1", "Dugoročni dužnički vrijednosni papiri");
        var securities = version.AddTable(a1.Id, "T", "Dugoročni dužnički vrijednosni papiri", TableKind.Open);
        version.SetTableLayout(securities.Id, new TableLayout
        {
            Columns =
            [
                new Ordinate { Code = "C0010", Label = "Vrsta papira", Order = 10, DataType = DataType.Enumeration("HANFA_VrstaDugDuznickogVP"), Required = true },
                new Ordinate { Code = "C0020", Label = "ISIN", Order = 20, DataType = DataType.String(12, "[A-Z]{2}[A-Z0-9]{9}[0-9]"), IsKey = true },
                new Ordinate { Code = "C0050", Label = "Valuta", Order = 30, DataType = DataType.Enumeration("CURRENCY") },
                new Ordinate { Code = "C0080", Label = "Nominalna vrijednost", Order = 40, DataType = DataType.Decimal(18, 2), Required = true },
            ],
        });

        version.AddRule("R001",
            "{MOD_IFP.T_PASIVA.R0010.C0020} = {MOD_IFP.T_PASIVA.R0020.C0020} + {MOD_IFP.T_PASIVA.R0030.C0020}",
            RuleSeverity.Error, "Kapital i rezerve must equal the sum of its components.");
        version.AddRule("R002", "{A1.T.*.C0080} >= 0", RuleSeverity.Error, "Nominal value must not be negative.");
        version.AddRule("R003", "sum({A1.T.*.C0080}) <= {MOD_IFP.T_PASIVA.R0010.C0020} * 10", RuleSeverity.Warning,
            "Securities exceed ten times capital; please check.");
        return version;
    }
}

/// <summary>Builds submission XML for <see cref="SampleTemplates.ModT"/>.</summary>
public sealed class SampleSubmission
{
    public string Namespace { get; set; } = "urn:rtm:report:MOD_T:3.0";

    public decimal R0010 { get; set; } = 300m;

    public decimal R0020 { get; set; } = 100m;

    public decimal R0030 { get; set; } = 200m;

    public bool IncludeEmployees { get; set; } = true;

    public List<(string Type, string Isin, string? Currency, decimal Nominal)> Securities { get; } =
    [
        ("OBV", "HR0000000001", "EUR", 1000m),
        ("KZ", "HR0000000002", null, 500m),
    ];

    public string ToXml()
    {
        var c = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"""<?xml version="1.0" encoding="utf-8"?>""").Append('\n');
        sb.Append(c, $"""<Report xmlns="{Namespace}" reportCode="MOD_T" templateVersion="3.0">""").Append('\n');
        sb.Append("  <Header><EntityCode>BANK001</EntityCode><PeriodEnd>2026-12-31</PeriodEnd></Header>\n");
        sb.Append("  <MOD_IFP>\n    <ContactPerson>Ana</ContactPerson>\n");
        if (IncludeEmployees)
        {
            sb.Append("    <Employees>42</Employees>\n");
        }

        sb.Append("    <T_PASIVA>\n");
        sb.Append(c, $"      <R0010><C0010>250.00</C0010><C0020>{R0010}</C0020></R0010>\n");
        sb.Append(c, $"      <R0020><C0010>100.00</C0010><C0020>{R0020}</C0020></R0020>\n");
        sb.Append(c, $"      <R0030><C0020>{R0030}</C0020></R0030>\n");
        sb.Append("    </T_PASIVA>\n  </MOD_IFP>\n  <A1>\n    <T>\n");
        foreach (var (type, isin, currency, nominal) in Securities)
        {
            sb.Append(c, $"      <Row><C0010>{type}</C0010><C0020>{isin}</C0020>");
            if (currency is not null)
            {
                sb.Append(c, $"<C0050>{currency}</C0050>");
            }

            sb.Append(c, $"<C0080>{nominal}</C0080></Row>\n");
        }

        sb.Append("    </T>\n  </A1>\n</Report>\n");
        return sb.ToString();
    }

    public MemoryStream ToStream() => new(Encoding.UTF8.GetBytes(ToXml()));
}

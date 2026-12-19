using System.Globalization;
using System.Xml;
using System.Xml.Schema;
using Rtm.Domain.Rules;
using Rtm.Domain.Templates;
using Rtm.Generation;

namespace Rtm.Validation;

/// <summary>
/// Validates submissions for one published package. Create once per package (compiling the XSD is the
/// expensive part) and reuse; <see cref="Validate"/> is safe to call concurrently.
/// <para>
/// Memory is bounded: the document is read with a forward-only <see cref="XmlReader"/>. Open-table rows are
/// processed one at a time (row rules evaluated, aggregates accumulated, row discarded). Only fixed-table and
/// field values are kept until the end, and they are bounded by the template size, not by the submission size.
/// </para>
/// </summary>
public sealed class PackageValidator
{
    private readonly XmlSchemaSet _schemas;
    private readonly Dictionary<string, FormInfo> _forms;
    private readonly List<CompiledRule> _globalRules;
    private readonly Dictionary<string, List<CompiledRule>> _rowRules;
    private readonly Dictionary<string, List<AggregateKey>> _aggregatesByTable;
    private readonly Dictionary<string, ValidationRule> _ruleMeta;

    private PackageValidator(TemplateVersion version, XmlSchemaSet schemas)
    {
        _schemas = schemas;
        Namespace = Namespaces.ForReport(version.ReportCode, version.Number);
        _forms = version.Forms.ToDictionary(
            f => f.Code,
            f => new FormInfo(
                f.Fields.Select(x => x.Code).ToHashSet(StringComparer.Ordinal),
                f.Tables.ToDictionary(t => t.Code, StringComparer.Ordinal)),
            StringComparer.Ordinal);

        var compiled = version.CompileRules();
        _ruleMeta = version.Rules.ToDictionary(r => r.Code, StringComparer.Ordinal);
        _globalRules = compiled.Where(r => r.Scope == RuleScope.Global).ToList();
        _rowRules = compiled.Where(r => r.Scope == RuleScope.Row)
            .GroupBy(r => r.RowTableKey!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        _aggregatesByTable = compiled.SelectMany(r => r.Aggregates).Distinct()
            .GroupBy(a => a.TableKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
    }

    /// <summary>Target namespace that submissions for this package must use.</summary>
    public string Namespace { get; }

    /// <param name="version">The published template version the XSD was generated from.</param>
    /// <param name="xsd">The package's XSD bytes.</param>
    public static PackageValidator Create(TemplateVersion version, byte[] xsd)
    {
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(xsd);

        var schemas = new XmlSchemaSet { XmlResolver = null };
        using (var stream = new MemoryStream(xsd, writable: false))
        using (var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
        {
            schemas.Add(null, reader);
        }

        schemas.Compile();
        return new PackageValidator(version, schemas);
    }

    public ValidationResult Validate(Stream xml, ValidationOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(xml);
        var run = new Run(this, options ?? new ValidationOptions(), cancellationToken);
        return run.Execute(xml);
    }

    private sealed record FormInfo(HashSet<string> Fields, Dictionary<string, Table> Tables);

    private sealed class Accumulator
    {
        public decimal Sum { get; set; }

        public long Count { get; set; }

        public decimal? Min { get; set; }

        public decimal? Max { get; set; }

        public void Add(decimal value)
        {
            Sum += value;
            Count++;
            Min = Min is null ? value : Math.Min(Min.Value, value);
            Max = Max is null ? value : Math.Max(Max.Value, value);
        }
    }

    private sealed class TooManyFindingsException : Exception
    {
    }

    /// <summary>State of one validation run (not shared between threads).</summary>
    private sealed class Run(PackageValidator owner, ValidationOptions options, CancellationToken cancellationToken) : IRuleValues
    {
        private readonly List<ValidationFinding> _findings = [];
        private readonly List<ValidationFinding> _rowRuleFindings = [];
        private readonly Dictionary<string, decimal?> _cells = new(StringComparer.Ordinal);
        private readonly Dictionary<string, decimal?> _fields = new(StringComparer.Ordinal);
        private readonly Dictionary<AggregateKey, Accumulator> _aggregates = [];

        private bool _truncated;
        private int _schemaErrors;
        private long _elements;
        private long _openRows;
        private int _ruleEvaluations;
        private string? _entityCode;
        private DateOnly? _periodEnd;

        // Streaming position.
        private bool _inHeader;
        private string? _form;
        private Table? _table;
        private string? _fixedRow;
        private Dictionary<string, string>? _openRow;
        private long _openRowNumber;
        private int _openRowLine;

        public ValidationResult Execute(Stream xml)
        {
            var settings = new XmlReaderSettings
            {
                ValidationType = ValidationType.Schema,
                Schemas = owner._schemas,
                ValidationFlags = XmlSchemaValidationFlags.ReportValidationWarnings | XmlSchemaValidationFlags.ProcessIdentityConstraints,
                DtdProcessing = DtdProcessing.Prohibit,
                XmlResolver = null,
                IgnoreWhitespace = true,
                IgnoreComments = true,
                IgnoreProcessingInstructions = true,
            };
            settings.ValidationEventHandler += OnSchemaEvent;

            try
            {
                using var reader = XmlReader.Create(xml, settings);
                Read(reader);
                FinishRules();
            }
            catch (TooManyFindingsException)
            {
                _truncated = true;
                _findings.Add(new ValidationFinding(
                    FindingKind.Fatal, FindingSeverity.Error, "TOO_MANY_FINDINGS",
                    $"Validation stopped after {options.MaxFindings} findings."));
            }
            catch (XmlException ex)
            {
                _findings.Add(new ValidationFinding(
                    FindingKind.Fatal, FindingSeverity.Error, "MALFORMED_XML", ex.Message, ex.LineNumber, ex.LinePosition));
            }
            catch (StopException)
            {
                // A fatal finding has already been recorded.
            }

            return new ValidationResult(
                _findings,
                _truncated,
                new SubmissionHeader(_entityCode, _periodEnd),
                new ValidationStatistics(_elements, _openRows, owner._globalRules.Count + owner._rowRules.Values.Sum(r => r.Count), _ruleEvaluations));
        }

        private void OnSchemaEvent(object? sender, ValidationEventArgs e)
        {
            // Warnings are treated as errors: an undeclared element (e.g. a wrong namespace) is only a warning in System.Xml.
            _schemaErrors++;
            Add(_findings, new ValidationFinding(
                FindingKind.Schema,
                FindingSeverity.Error,
                e.Severity == XmlSeverityType.Warning ? "XSD_UNDECLARED" : "XSD",
                e.Message,
                e.Exception?.LineNumber,
                e.Exception?.LinePosition));
        }

        private void Add(List<ValidationFinding> target, ValidationFinding finding)
        {
            if (_findings.Count + _rowRuleFindings.Count >= options.MaxFindings)
            {
                throw new TooManyFindingsException();
            }

            target.Add(finding);
        }

        private void Read(XmlReader reader)
        {
            reader.MoveToContent();
            while (!reader.EOF)
            {
                if (reader.NodeType == XmlNodeType.Element)
                {
                    _elements++;
                    if (_elements % 1000 == 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                    }

                    if (OnElement(reader))
                    {
                        continue; // a leaf was consumed with ReadElementContentAsString, reader already advanced
                    }

                    if (reader.IsEmptyElement)
                    {
                        OnEnd(reader.Depth);
                    }

                    reader.Read();
                }
                else if (reader.NodeType == XmlNodeType.EndElement)
                {
                    OnEnd(reader.Depth);
                    reader.Read();
                }
                else
                {
                    reader.Read();
                }
            }
        }

        /// <returns>true when the element was a leaf and has been consumed.</returns>
        private bool OnElement(XmlReader reader)
        {
            var name = reader.LocalName;
            switch (reader.Depth)
            {
                case 0:
                    if (name != Namespaces.RootElement || reader.NamespaceURI != owner.Namespace)
                    {
                        _findings.Add(new ValidationFinding(
                            FindingKind.Fatal, FindingSeverity.Error, "WRONG_DOCUMENT",
                            $"Root element is {{{reader.NamespaceURI}}}{name}; expected {{{owner.Namespace}}}{Namespaces.RootElement}.",
                            Line(reader), Position(reader)));
                        throw new StopException();
                    }

                    return false;

                case 1:
                    _inHeader = name == Namespaces.HeaderElement;
                    _form = !_inHeader && owner._forms.ContainsKey(name) ? name : null;
                    return false;

                case 2 when _inHeader:
                    {
                        var value = reader.ReadElementContentAsString();
                        if (name == Namespaces.EntityCodeElement)
                        {
                            _entityCode = value.Trim();
                        }
                        else if (name == Namespaces.PeriodEndElement &&
                                 DateOnly.TryParseExact(value.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                        {
                            _periodEnd = date;
                        }

                        return true;
                    }

                case 2 when _form is not null:
                    {
                        var form = owner._forms[_form];
                        if (form.Fields.Contains(name))
                        {
                            _fields[$"{_form}.{name}"] = ParseNumber(reader.ReadElementContentAsString());
                            return true;
                        }

                        _table = form.Tables.GetValueOrDefault(name);
                        return false;
                    }

                case 3 when _table is not null:
                    if (_table.Kind == TableKind.Fixed)
                    {
                        _fixedRow = name;
                    }
                    else if (name == Namespaces.OpenRowElement)
                    {
                        _openRow = new Dictionary<string, string>(StringComparer.Ordinal);
                        _openRowNumber++;
                        _openRowLine = Line(reader) ?? 0;
                    }

                    return false;

                case 4 when _table is not null:
                    {
                        var value = reader.ReadElementContentAsString();
                        if (_table.Kind == TableKind.Fixed && _fixedRow is not null)
                        {
                            _cells[$"{_form}.{_table.Code}.{_fixedRow}.{name}"] = ParseNumber(value);
                        }
                        else if (_openRow is not null)
                        {
                            _openRow[name] = value;
                        }

                        return true;
                    }

                default:
                    return false;
            }
        }

        private void OnEnd(int depth)
        {
            switch (depth)
            {
                case 1:
                    _inHeader = false;
                    _form = null;
                    break;
                case 2:
                    _table = null;
                    _openRowNumber = 0;
                    break;
                case 3:
                    if (_openRow is not null)
                    {
                        CompleteOpenRow();
                    }

                    _fixedRow = null;
                    _openRow = null;
                    break;
            }
        }

        private void CompleteOpenRow()
        {
            _openRows++;
            var tableKey = $"{_form}.{_table!.Code}";

            if (owner._aggregatesByTable.TryGetValue(tableKey, out var aggregates))
            {
                foreach (var key in aggregates)
                {
                    if (!_aggregates.TryGetValue(key, out var accumulator))
                    {
                        accumulator = new Accumulator();
                        _aggregates[key] = accumulator;
                    }

                    if (_openRow!.TryGetValue(key.Column, out var raw) && ParseNumber(raw) is { } number)
                    {
                        accumulator.Add(number);
                    }
                }
            }

            if (owner._rowRules.TryGetValue(tableKey, out var rules))
            {
                var row = _openRow!;
                var values = new RowValues(row);
                foreach (var rule in rules)
                {
                    _ruleEvaluations++;
                    if (RuleEvaluator.Evaluate(rule, values) == false)
                    {
                        var keys = _table.Layout.Columns.Where(c => c.IsKey)
                            .Select(c => $"{c.Code}={row.GetValueOrDefault(c.Code)}");
                        Add(_rowRuleFindings, RuleFinding(rule, $"{tableKey} row {_openRowNumber} ({string.Join(", ", keys)})", _openRowLine));
                    }
                }
            }
        }

        private void FinishRules()
        {
            if (options.SkipRulesOnSchemaErrors && _schemaErrors > 0)
            {
                _rowRuleFindings.Clear();
                return;
            }

            _findings.AddRange(_rowRuleFindings);
            _rowRuleFindings.Clear();
            foreach (var rule in owner._globalRules)
            {
                _ruleEvaluations++;
                if (RuleEvaluator.Evaluate(rule, this) == false)
                {
                    Add(_findings, RuleFinding(rule, location: null, line: null));
                }
            }
        }

        private ValidationFinding RuleFinding(CompiledRule rule, string? location, int? line)
        {
            var meta = owner._ruleMeta[rule.Code];
            return new ValidationFinding(
                FindingKind.Rule,
                meta.Severity == RuleSeverity.Error ? FindingSeverity.Error : FindingSeverity.Warning,
                rule.Code,
                meta.Message,
                line,
                null,
                location);
        }

        // IRuleValues for global rules.
        public decimal? Cell(CellRef cell) => _cells.GetValueOrDefault(cell.Key);

        public decimal? Field(FieldRef field) => _fields.GetValueOrDefault(field.Key);

        public decimal? Aggregate(AggregateKey key)
        {
            if (!_aggregates.TryGetValue(key, out var accumulator))
            {
                return key.Function is "sum" or "count" ? 0m : null;
            }

            return key.Function switch
            {
                "sum" => accumulator.Sum,
                "count" => accumulator.Count,
                "min" => accumulator.Min,
                "max" => accumulator.Max,
                _ => null,
            };
        }

        private static int? Line(XmlReader reader) => reader is IXmlLineInfo info && info.HasLineInfo() ? info.LineNumber : null;

        private static int? Position(XmlReader reader) => reader is IXmlLineInfo info && info.HasLineInfo() ? info.LinePosition : null;
    }

    private sealed class RowValues(Dictionary<string, string> row) : IRuleValues
    {
        public decimal? Cell(CellRef cell) => row.TryGetValue(cell.Column, out var raw) ? ParseNumber(raw) : null;

        public decimal? Field(FieldRef field) => null;

        public decimal? Aggregate(AggregateKey key) => null;
    }

    private sealed class StopException : Exception
    {
    }

    private static decimal? ParseNumber(string raw) =>
        decimal.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
}

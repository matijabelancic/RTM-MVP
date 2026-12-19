# 1. Domain model

**Goal.** Business users design report templates as metadata: forms, fields, fixed tables and open tables.
From that metadata the system generates an **XML report definition** and an **XSD**, and submitted
reports are validated against both, for as long as the reports must be kept.

## 1.1 Bounded contexts

| Context | Owns | Changes |
| --- | --- | --- |
| **Dictionary** | Code lists, dimensions, metrics | Slowly. Items are validity-dated, never deleted |
| **Template design** | Reports, template versions, forms, fields, tables, axes, rules | Often, by 20–50 designers |
| **Publishing** | Immutable published packages (definition XML + XSD + hash) | Append-only |
| **Submission** | Submitted files, validation results | High volume (hundreds of entities, tens of MB each) |
| **Mapping** (post-MVP) | Cell → warehouse metric/dimension mapping | Per published version |

## 1.2 Core entities

```mermaid
erDiagram
    CODE_LIST ||--o{ CODE_LIST_ITEM : contains
    DIMENSION }o--o| CODE_LIST : "explicit: members from"
    METRIC ||--|| DATA_TYPE : "has"

    REPORT ||--o{ TEMPLATE_VERSION : "versioned as"
    TEMPLATE_VERSION ||--o{ FORM : contains
    TEMPLATE_VERSION ||--o{ VALIDATION_RULE : "cross-form rules"
    TEMPLATE_VERSION ||--o| PUBLISHED_PACKAGE : "frozen into"
    FORM ||--o{ FIELD : "single-value fields"
    FORM ||--o{ TABLE : contains
    TABLE ||--|| AXIS_X : "columns (always closed)"
    TABLE ||--|| AXIS_Y : "rows (closed = fixed, open = open)"
    AXIS_X ||--o{ ORDINATE : "C0010..."
    AXIS_Y ||--o{ ORDINATE : "R0010... (fixed only)"
    ORDINATE }o--o{ DIMENSION : "coordinates (dim = member)"
    ORDINATE }o--o| METRIC : "measures"
    TABLE ||--o{ EXCLUDED_CELL : "greyed-out cells"
    FIELD ||--|| DATA_TYPE : has
    ORDINATE ||--o| DATA_TYPE : "column/row type"

    PUBLISHED_PACKAGE ||--|{ ARTEFACT : "definition.xml, schema.xsd"
    PUBLISHED_PACKAGE ||--o{ CODE_LIST_SNAPSHOT : "frozen code list values"
    SUBMISSION }o--|| PUBLISHED_PACKAGE : "validated against"
    SUBMISSION ||--o{ VALIDATION_FINDING : produces
```

| Entity | Key attributes | Notes |
| --- | --- | --- |
| **Report** | `Code` (unique), `Name`, `Frequency` | Unlike current RTM, codes are **unique**: two reports both coded MOD_T is a source of error |
| **TemplateVersion** | `Major.Minor`, `ValidFrom`, `ValidTo?`, `Status` (Draft / Published / Retired), `BasedOnVersionId`, `ContentHash` | The unit of versioning and publishing |
| **Form** | `Code`, `Name`, `Order`, `Required` | Belongs to exactly one template version. It is copied, never shared, when a new version is drafted (see 1.5) |
| **Field** | `Code`, `Label`, `DataType`, `Required`, `MetricCode?` | A single value on a form, e.g. a contact person or a reporting basis |
| **Table** | `Code`, `Name`, `Kind` (Fixed / Open), `XAxis`, `YAxis`, `ExcludedCells` | See 1.3 |
| **Ordinate** | `Code` (R0010 / C0010), `Label`, `Order`, `DataType?`, `MetricCode?`, `Coordinates{dim→member}`, `IsKey` (open tables), `Required` | One row or column header |
| **DataType** | `Kind` (Decimal, Integer, String, Date, Boolean, Enumeration), `Precision`, `Scale`, `MaxLength`, `Pattern`, `CodeListCode` | A value object. Maps 1:1 to an XSD simple type |
| **CodeList / Item** | `Code`; items `Code`, `Label`, `ValidFrom`, `ValidTo` | Items are retired, never deleted |
| **Dimension** | `Code`, `Kind` (Explicit → code list / Typed → data type) | Gives cells their meaning. Used later for warehouse mapping |
| **Metric** | `Code`, `DataType` | What is measured (amount, count…) |
| **ValidationRule** | `Code`, `Expression`, `Severity` (Error / Warning), `Message` | Parsed and type-checked at design time (see 1.6) |
| **PublishedPackage** | `TemplateVersionId`, `DefinitionXml`, `Xsd`, `CodeListSnapshot`, `Sha256`, `PublishedAt`, `PublishedBy` | **Immutable**. This is what submissions are validated against |
| **Submission** | `Id`, `ReportCode`, `Version`, `EntityCode`, `BlobKey`, `SizeBytes`, `Status`, `Findings` | The raw XML is stored as-is in object storage |

## 1.3 Fixed tables and open tables use one axis model

Every table has **axes**, and every cell is the intersection of one ordinate from each axis. This is the
model used by EBA/EIOPA DPM and XBRL table linkbases, and it maps cleanly onto everything else the system does:

- the **designer UI**: draw the axes, get the grid
- the **XSD**: one element per Y ordinate, containing one element per X ordinate
- the **rules**: `{FORM.TABLE.ROW.COL}` addresses a cell
- the **warehouse mapping**: a cell's meaning = the union of its ordinates' dimension coordinates + the metric

| | Fixed table | Open table |
| --- | --- | --- |
| X axis (columns) | Closed: designer lists C0010, C0020… | Closed: designer lists C0010, C0020… |
| Y axis (rows) | **Closed**: designer lists R0010, R0020… | **Open**: no ordinates. Rows are supplied by the reporter |
| Row identity | The ordinate code (R0010) | The values of the **key columns** (`IsKey = true`, e.g. ISIN). Must be unique per submission |
| Cell code | `R0010C0020` | `C0020` (per row) |
| Cell data type | Column type → row type (first defined wins; metric-type fallback post-MVP) | Column type |
| Excluded cells | Supported (greyed cells are not reportable) | Not applicable |
| XSD shape | `<T_PASIVA><R0010><C0010/>…</R0010>…</T_PASIVA>` | `<T><Row><C0010/>…</Row>*</T>` plus `xs:unique` on the key columns |
| Required | Column or row marked required | Column marked required; key columns are always required |
| Typical size | Tens to hundreds of cells | Thousands of rows (e.g. a securities list) |

Why one model rather than two table classes: rules, generators and mapping all walk *cells*. With axes,
`Table.Cells()` is a single function that returns cell definitions for both kinds. The only branch is "is Y open?".
The model also leaves room for a **Z axis** (sheets, e.g. one table per currency) as a later extension
without a new table type. Z is designed in but not built in the MVP.

## 1.4 Data points and dimensions

A cell's **data-point signature** is `metric + {dimension = member}`, collected from every ordinate on its path.
Two cells with the same signature are the same fact, even on different forms. The MVP stores and exposes
the signature but does not enforce uniqueness yet. Signatures are what will later drive the warehouse mapping
automatically, replacing today's cell-by-cell Mapper clicking.

## 1.5 What is versioned, and how

```mermaid
stateDiagram-v2
    [*] --> Draft : create / copy from version N
    Draft --> Draft : edit (optimistic concurrency per form/table)
    Draft --> Published : publish (validate design, generate, hash, freeze)
    Published --> Retired : superseded or withdrawn (still used to validate old submissions)
    Published --> [*]
```

| Part | Versioned? | How |
| --- | --- | --- |
| Report | No (identity only) | Stable code. Name changes are audited |
| **TemplateVersion** and everything inside it (forms, fields, tables, axes, ordinates, rules) | **Yes, as one unit** | Copy-on-write: a new draft deep-copies the base version with new IDs. Published versions are read-only: enforced in the domain and the API in the MVP, with a DB trigger added in production hardening |
| Code lists / dimensions / metrics | **Effective-dated** | Items get `ValidFrom/ValidTo`. On publish, the code list values in use are **snapshotted into the package**, so a 2026 submission validates against 2026 values in 2035 |
| PublishedPackage | Immutable | XSD and definition stored as bytes with SHA-256. Regenerating from the same version must reproduce the same hash (deterministic generation) |
| Submission | Immutable | Raw file in object storage (WORM bucket in production), plus its validation result |

**Version numbers:** `Major.Minor`. A new major version means a new reporting period or a breaking structure change.
A minor version means a correction within the same period. The current RTM's third (patch) component adds little:
any change to a published package is a new version anyway.

**Concurrency:** 20–50 designers, several on the same report. The current RTM locks a whole form with check-in.
The new model uses **optimistic concurrency per form and per table** (a PostgreSQL `xmin` row version, sent as `If-Match`).
Two designers can edit different tables of the same form at once. A conflict returns `409` with the current state,
so the client can merge. A soft "currently editing" presence indicator can be added in the UI without locking anything.

## 1.6 Validation rules

Rules are written in a small expression language and **parsed and type-checked when saved**. A rule
that references a missing cell, or compares a date to a number, is rejected at design time rather than discovered at publish.

```
{MOD_IFP.T_PASIVA.R0010.C0020} = {MOD_IFP.T_PASIVA.R0020.C0020} + {MOD_IFP.T_PASIVA.R0030.C0020}
{A1.T.*.C0080} >= 0                                   -- row-scoped: evaluated for every row of open table T
sum({A1.T.*.C0080}) <= {MOD_IFP.T_AKTIVA.R0100.C0020}  -- aggregate over open rows
abs({F.T.R0010.C0010} - {F.T.R0010.C0020}) <= 0.01      -- tolerance
```

| Construct | Meaning |
| --- | --- |
| `{FORM.TABLE.ROW.COL}` | A fixed-table cell |
| `{FORM.TABLE.*.COL}` | An open-table column: row-scoped, or aggregated inside `sum()` / `count()` |
| `{FORM.FIELD}` | A form field |
| `+ - * /`, `= != < <= > >=`, `and or not`, `abs() sum() count() min() max()` | Operators and functions |
| Missing value | Treated as 0 in arithmetic. `count()` ignores missing values |
| Row-scope restriction | A row-scoped rule may reference only columns of **one** open table, plus constants. This lets the validator check open tables while streaming them, in constant memory. Cross-table checks use aggregates (`sum`, `count`, `min`, `max`), which are accumulated while streaming |

The grammar and semantics are kept deliberately small for the MVP and can grow (`if`, period-over-period comparisons) without breaking stored rules.

## 1.7 Invariants enforced by the domain

| ID | Invariant |
| --- | --- |
| D-01 | Codes are XML-safe names (`^[A-Za-z_][A-Za-z0-9_-]{0,63}$`, no dots because rules use `.` as a separator) and unique within their parent |
| D-02 | Only Draft versions can be changed. Published and Retired versions throw `DomainException` |
| D-03 | A fixed table needs at least one row and one column. An open table needs at least one key column and no row ordinates |
| D-04 | Every reportable cell resolves to a data type |
| D-05 | Enumeration types reference a code list that exists and is non-empty at publish time |
| D-06 | Rules parse, type-check and reference only existing cells and fields |
| D-07 | Version resolution: for a reporting period, the applicable template is the highest published, non-retired version whose validity covers the period end. Overlaps are allowed on purpose: a corrected 3.1 supersedes 3.0 for new submissions, while submissions already accepted under 3.0 stay valid against 3.0 |
| D-08 | Publishing is all-or-nothing: design validation → generate → hash → store → status change, in one transaction |

# Entity specifications

Attribute names are the labels shown on screen. `*` = marked required in the UI.

## Report (header)

| Attribute | Type / values | Example | Notes |
| --- | --- | --- | --- |
| ID | int, system | 1019 | |
| Code * | string | MOD_T | **Not unique**: 1019 and 1028 are both MOD_T |
| Name * | string | Godišnje izvješće mirovinskog osiguravajućeg društva | |
| Description | string | – | |
| Division * | lookup | Division B | Shown as "Sector" on the publish screen |
| Report administrator * | user lookup | Vedran Vetma | One per report |
| Period type * | enum | Daily (default), Yearly | Full list not captured; likely also Monthly/Quarterly/Half-yearly **(inferred)** |
| Process type * | enum | N/A (default), SI | Meaning of SI unknown |
| Allow submission for periods without working days | bool | false | |
| Reporting period – deadline * | int days + int months | 0 days, 3 months | Due date offset after period end **(inferred)** |
| Present period submission allowed | bool | No | Submitting before the period ends **(inferred)** |
| Skip Saturdays / Skip Sundays / Skip Holidays | bool ×3 | No | Deadline-counting rules **(inferred)** |
| Undertakings | multi-select | Bank 1..Bank 10 | The list can contain groups, e.g. "Group 1" ("Hold CTRL-key to multi-select") |
| Files | list of Submission file | 1 × XML | *Add file* button |

## Report version

| Attribute | Type | Example | Notes |
| --- | --- | --- | --- |
| Report version * | semver-like string | 3.0.0 | Two inputs on the form (major, then minor/patch?) **(inferred)** |
| Based on version | version ref | 2.0.0 | Source version it was copied from |
| Valid since | datetime | "Not yet published" | Set on publish |
| Reporting period – start date * | date | 01.01.2026 | Defaults to today on New report |
| Reporting period – end date | date? | empty = ∞ | |
| Status | enum | Draft / Ready for publish / Published | |
| Publish date | datetime | 28.11.2025 10:46:39 | |

## Submission file

| Attribute | Example |
| --- | --- |
| Filename | XML File |
| Format | XML |
| Repeatable | No |
| Optional | No |
| Description | No |
| Optional signatures | No |
| Required signatures | No |
| Minimum number of signatures | 0 |
| Maximum number of signatures | 0 |
| Folder1 / Folder2 / Folder3 | C:\Temp / – / – |
| Destination filename | `[reportCode]-[reportingPeriodString]-[undertakingShortName]-no_[submissionOrdinal]` |

## Undertaking

| Attribute | Example |
| --- | --- |
| ID | 1..10 |
| Name | Bank 1 |
| Active | Yes |
| Short name | used in the file-name pattern **(inferred)** |

## Form / Form version

| Attribute | Example | Notes |
| --- | --- | --- |
| ID | 1097 | Form identity |
| Code | MOD_IFP | Referenced in formulas, Mapper and Test report |
| Name | IZVJEŠTAJ O FINANCIJSKOM POLOŽAJU_1 | |
| Description | IZVJEŠTAJ O FINANCIJSKOM POLOŽAJU | |
| Version ID | 1118 | Distinct per form version |
| Version date | 16.01.2026 14:40:21 | |
| Status | Ready for publish / Published | Independent of the report version status |
| Locked | No | |
| Checked-in user | (empty) | The user holding the edit lock |
| Linked reports | "Reports: MOD_T" | Shown in the form designer header |

### Forms in MOD_T v3.0

| ID | Code | Name | Version ID | Version date | Status |
| --- | --- | --- | --- | --- | --- |
| 1097 | MOD_IFP | IZVJEŠTAJ O FINANCIJSKOM POLOŽAJU_1 | 1118 | 16.01.2026 | Ready for publish |
| 1099 | MOD_PU_DP | PREGLED ULAGANJA IMOVINE ZA POKRIĆE TEHNIČKIH PRIČUVA ZA DRUGE POSLOVE | 1120 | 30.01.2026 | Ready for publish |
| 1098 | MOD_PU_OMO | … ZA OBVEZNO MIROVINSKO OSIGURANJE | 1119 | 16.01.2026 | Ready for publish |
| 1100 | MOD_PU_KOS | PREGLED ULAGANJA IMOVINE IZ KAPITALA I OSTALIH SREDSTAVA | 1110 | 27.11.2025 | Published |
| 1101 | MOD_PU_DMO | … ZA DOBROVOLJNO MIROVINSKO OSIGURANJE | – | 27.11.2025 | – |
| 1102 | A1_DugDuzVP | Dugoročni dužnički vrijednosni papiri | 1297 | 13.12.2026 | Ready |
| 1103 | A2_InsTrzNovca | Instrumenti tržišta novca | – | 27.11.2025 | – |
| 1104 | A3_Dionice | Dionice | – | 18.12.2026 | – |
| 1105 | TP_MM_MOD | STATISTIČKI PODACI O TEHNIČKIM PRIČUVAMA | – | 28.11.2025 | – |

A system **Header form** (`[Header]`) also exists, with fields *Undertaking* and *Reporting year*.

## Table

| Attribute | Type | Example | Notes |
| --- | --- | --- | --- |
| Code * | string | T_PASIVA, RC1234, T | |
| Title * | string | Pasiva | |
| XmlCode | string | T | XML element name |
| Table type | enum | Open table (Y axis) | Other values not captured. A fixed table type must exist (Pasiva has predefined rows). |
| Required | bool | false | |
| Table comments – Bottom / Top left / Top right | text | Top right = "EUR" | |
| Equations | count | 0 | Shown as a badge |
| Internal ID | int | 1956, 1959, 10380 | Shown beside the code ("T_PASIVA - 1956") |

### Fixed table descriptive columns (MOD_IFP / Pasiva)

| Column | Meaning |
| --- | --- |
| Broj pozicije | Position number (020, 021…) |
| Elementi zbroja | Sum elements, e.g. `021+022+023+024+025` |
| Oznaka pozicije | Position label (XI, 1, 2…) |
| Opis pozicije | Position description (KAPITAL I REZERVE…) |
| (row code) | R0010, R0020… |
| C0010 | "Zadnji dan prethodne poslovne godine" (last day of the previous business year) |
| C0020 | "Izvještajni datum" (reporting date) |

### Open table example (A1_DugDuzVP, table T, 10380)

Column 1 is C0010 "Vrsta dugoročnog dužničkog vrijednosnog papira" (Enum → HANFA_VrstaDugDuznickogVP). The remaining columns are:

| # | Code | Header |
| --- | --- | --- |
| 2 | C0020 | ISIN |
| 3 | C0030 | LEI oznaka izdavatelja |
| 4 | C0040 | Izdavatelj |
| 5 | C0050 | Država izdavatelja (Enum) |
| 6 | C0060 | Oznaka izdavatelja prema evidenciji SKDD-a |
| 7 | C0070 | Kreditni rejting izdavatelja |
| 8 | C0080 | Nominalna vrijednost |
| 9 | C0090 | Jedinična cijena u… |
| 10 | C0100 | Godišnja kamatna… |

The column list continues past column 10. Each column header also shows an ordinal (1..n).

## Cell (field)

| Attribute | Type | Example |
| --- | --- | --- |
| Code * | string | R0010C0020 / C0010 |
| XmlCode | string | C0010 |
| Required | bool | No |
| Description | text | |
| Tooltip | text | |
| Base type | enum | Decimal, Enum (others not captured; likely String, Integer, Date, Boolean **(inferred)**) |
| Predefined type | enum | Custom properties |
| Dropdown * (Enum only) | domain ref | HANFA_VrstaDugDuznickogVP |
| Regex pattern | string | |
| Xsd pattern | string | |
| Row / Column | refs | R0010 \ C0020 |
| Small corner number | int | 0, probably decimal places **(inferred)** |

Cell colours in the designer: blue = sum/calculated row (R0010 "KAPITAL I REZERVE"),
yellow = conditional **(inferred)**, white = plain input. In Mapper, pink/red means unmapped.

## Rules (per form)

| Kind | Tab | Notes |
| --- | --- | --- |
| Calculated field | Calculated fields | The editor has a sub-tab per form code (MOD_IFP, MOD_PU_DP, …), so a formula may span forms **(inferred)** |
| Conditional field | Conditional fields | Same per-form sub-tabs |
| Validation rule | Validation rules | "Equation" panel; validation sub-checks mention *assertions* |

The formula syntax was **not observed**: there were no equations on the sample tables.

## Data Dictionary

### Domain

| Attribute | Example |
| --- | --- |
| Name | HANFA_PU |
| Code | [HANFA_PU] |
| Type | ENUM |
| Default value | [0] N/A |
| Usage | HANFA_DIM_PU |

Domains seen: HANFA_PU, HANFA_VrstaDugDuznickogVP, HANFA_VrstaInstrTrzistaNovca,
HANFA_VrstaPrenVlasnickogVP, HANFA_VrstaIzdavateljaDionice, HANFA_VrstaInvFonda,
HANFA_UlaganjeInvFonda, HANFA_VrstaIzdavateljaPoslUdz, HANFA_VrstaIzdavateljaDVPltn,
HANFA_VrstaIzvedenice, HANFA_ModelMjerenja, HANFA_VrstaObaveze, Code (Općenita Šifra, a generic code).

### Dimension

| Name | Code | Domain | DB field |
| --- | --- | --- | --- |
| Dimenzija PU | HANFA_DIM_PU | HANFA_PU | DPu |
| Model mjerenja | HANFA_DIM_ModelMje… | HANFA_ModelMjerenja (Modeli mjerenja osigurateljnih ugovora) | DModelMjerenja |
| Vrsta obaveze | HANFA_DIM_VrsObv | HANFA_VrstaObaveze (LIC / LRC) | DVrstaObveze |
| Šifra izvještaj | ReportCode | Code | DReportCode |
| Pozicija | HANFA_DIM_POZICIJA | Code | DPozicija |
| Stupac | HANFA_DIM_STUPAC | Code | DStupac |
| Sektor | HANFA_DIM_SEKTOR | Code | DSektor |
| Currency | CURRENCY | Code | DCurrency |

### Metric

| Name | Code | Type | DB field |
| --- | --- | --- | --- |
| Prilagodba za nefinancijski rizik (RA) | HANFA_MET_ObvezaRA | DEC | MIznosRA |
| Sadašnja vrijednost budućih novčanih tokova (PVCF) | HANFA_MET_ObvezaPVCF | DEC | MIznosPVFC |
| Marža za ugovorenu uslugu | HANFA_MET_ObvMarza | DEC | MMarza |
| Obveze – Ukupno | HANFA_MET_ObvUkupno | DEC | MIznosUkupno |
| Amount | MAMOUNT | DEC | MAmount |

## Warehouse

| Attribute | Example |
| --- | --- |
| Code | HANFA_WHS_TEHPRI |
| Name | Tehničke pričuve |
| DB Table Name | warehouse.WHS_HANFA_WHS_TEHPRI |
| Division | Division B |
| Active | toggle |
| Dimensions | list (name, code, DB field name) |
| Metrics | list (name, code, DB field name) |
| Internal Test Status | Unpublished / NotApplicable |
| Production status | Unpublished / NotApplicable |

Warehouses seen: HANFA_WHS_TEHPRI (Tehničke pričuve), HANFA_WHS_POZICIJE (inactive), JTC001,
T123, "4.", DT (inactive), GC_WHS_LOANS (GC – Loans and deposits), TEST_MM_WHS.

## Mapping (Mapper)

| Level | Attributes |
| --- | --- |
| Form ↔ Warehouse | Warehouse + Report + Form. Counter "mapped/total", e.g. MOD_T 3/9; A1_DugDuzVP 2/2 with validity 01.01.2020 – ∞ |
| Mapping period | A tab per validity period (01.01.2020 – ∞, 01.01.2026 – ∞), with a *Mapping active* toggle and icon actions (add/refresh/copy/paste **(inferred)**) |
| Cell mapping | Active toggle, Warehouse, **Aspect**, **Metric**, **Dimension(s)** |

## User rights

| Attribute | Type |
| --- | --- |
| Report | ref |
| User | ref |
| Can edit structure | bool |
| Can edit formulas | bool |

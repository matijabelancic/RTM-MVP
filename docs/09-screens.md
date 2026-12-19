# Screen inventory

The fields, columns and buttons of every screen visited, so the UI can be rebuilt.

## Global shell (EWP)

- **Top bar:** EWP logo, "Mogućnosti pristupačnosti" (accessibility options), language (HR), user name, app launcher (⋮⋮⋮).
- **Left sidebar:** 6 icons with hover labels (see `01-application-map.md`). It collapses and expands with ">".
- **Footer:** "© 2019 - IFSS.ReportTemplateManager".

## Reports (Administracija)

- Title "Reports", **+ New report** button, *Search reports* box.
- **Table:** (+) | ID | Code | Name | Version (grey badge "v 3.0") | Division | Status (colour: Draft = orange, Ready for publish = green).
- **Expanded row:** Version | Reporting Period ("01.01.2026 -> --") | Publish date | Status | Actions (blue → button).
- Paging is at the bottom right.

## New report / Edit report

- Buttons: Cancel, Save (Save is disabled until valid).
- **Section 1:** Code*, Name*, Description, Division* (select), Report administrator* (select), Period type* (select,
  default Daily), Process type* (select, default N/A), ☐ Allow submission for periods without working days,
  Reporting period – deadline* (Days [0], Months [0]), ☐ Present period submission allowed, ☐ Skip Saturdays,
  ☐ Skip Sundays, ☐ Skip Holidays.
- **Section 2:** Reporting period – start date* (defaults to today, with a clear button), Reporting period – end date (optional),
  Report version* (two inputs).
- **Section 3:** Undertakings (multi-select list, "Hold CTRL-key to multi-select", e.g. "Group 1").
- **Section 4:** Files with an **Add file** button.

## Report details

- Title "Report details", Status badge.
- Buttons: ←Back, Test report, Validation and publish management, + Edit (orange), Delete (red).
- **Header panel:** ID, Code, Name, Description, Reporting period – deadline ("0 days, 3 months"),
  Present period submission allowed, Division, Administrator, Period type, Process type, Skip Saturdays,
  Skip Sundays, Skip holidays.
- **Version panel:** Report version, Based on version, Valid since, Reporting period – start date, Reporting period – end date.
- **Forms panel:** ID (link) | NAME | DESCRIPTION | VERSION (datetime) | CHECKED-IN USER.
- **Files panel:** a file card for each file (see `03-entities.md`).
- **Undertakings panel:** ID | NAME | ACTIVE.

## Form designer

- **Header:** ← Form name, (CODE - versionId), status badge ("Ready"), "Reports: MOD_T".
- Buttons: **Recalculate fields**, **Check in**.
- Tabs: **Structure | Calculated fields | Conditional fields | Validation rules**.
- **Structure tab:** a card per table with title, code-id, "Equations: n" badge, ⚙ Edit button and a label-mode
  select ("Name"). The grid shows the descriptive columns, the row codes (dark), the column codes (dark header row),
  and cells showing their codes with a precision digit in the corner. Clicking a cell opens a tooltip (Required, Base type, Row/Column),
  and in the designer, the *Edit cell* drawer.
- **Calculated / Conditional fields tabs:** form-code sub-tabs (MOD_IFP, MOD_PU_DP, MOD_PU_OMO, MO…, "…").
  The left pane shows the table grid; the right pane shows the formula ("No data" when empty).
- **Validation rules tab:** the grid on the left, an **Equation** panel on the right.

### Edit table drawer

Code*, Title*, XmlCode, Table type (select), Required (toggle), Table comments: Bottom, Top left, Top right. Buttons: Cancel (Save when checked in).

### Edit cell drawer

Code*, XmlCode, Required (toggle), Description, Tooltip, Base type (select), Predefined type, Dropdown* (when Enum),
Regex pattern, Xsd pattern. Button: Cancel.

## Report drafts (Obrasci)

- ☐ Show published versions of the report; Search.
- **Table:** > | ID | CODE | NAME | VERSION (link) | STATUS | ADMINISTRATOR | REMARK (⚠ "Report contains older form versions").
- **Expanded row:** ID | NAME | CODE | DESCRIPTION | VERSION ID | VERSION DATE | STATUS | LOCKED.

## User rights (Prava)

- Select report (dropdown).
- **Table:** USER | CAN EDIT STRUCTURE | CAN EDIT FORMULAS. It shows "Select report" when empty.

## Mapper

- Select warehouse (searchable, "[CODE] Name") → Select report (shows "mapped/total" and a status dot) →
  Select form (shows its validity "01.01.2020 - ∞" and "mapped/total").
- Buttons: **Add form to warehouse** (blue), **Delete form from warehouse** (red), "…".
- **Period tabs** (ⓘ 01.01.2020 - ∞ ●, 01.01.2026 - ∞ ●), each with icon buttons. **Mapping active** toggle.
- The grid shows the table title, a type badge ("Open table") and cells (pink = unmapped).
- **Cell mapping dialog:** title = cell code. Fields: Active toggle ("Cell" tag), Warehouse, Aspect, Metric, Dimension. Button: Cancel.

## Warehouses

- Search, **New warehouse**.
- **Table:** Name | Code | DB Table | Division | Active (✓/✕) | Internal Test Status (badge + list icon) |
  Production status (badge + list icon) | edit | delete.
- **Edit warehouse dialog:** Code, Name, DB Table Name, Division, Active toggle, **Add dimension** (a table with Name, Code,
  DB Field Name, delete), **Add metric** (the same columns).

## Data Dictionary

- **Domain tab:** Name | Code | Type | Default value (ⓘ) | Usage (list icon) | ⓘ.
- **Dimension tab:** Name | Code | Domain | DB Field Name | Usage | ⓘ.
- **Metric tab:** Name | Code | Type | DB Field Name | Usage | ⓘ.

## Validation and publish management

See `05-validation-and-publish.md`.

## Test report

See `05-validation-and-publish.md`.

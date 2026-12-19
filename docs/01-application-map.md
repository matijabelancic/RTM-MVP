# Application map

The left sidebar has six modules, in this order. Their labels appear as tooltips on hover.

| # | Sidebar label | Screen title | Purpose | Main actions |
| --- | --- | --- | --- | --- |
| 1 | Administracija | **Reports** | Master list of reports. Expand a row to see its versions, then open one. | New report, search, sort by ID/Code/Name/Version/Division/Status, expand (+), open version (→), paging |
| 2 | Prava | **User rights** | Per-report permissions | Select report, then for each user: *Can edit structure*, *Can edit formulas* |
| 3 | Obrasci | **Report drafts** | Unpublished report versions and the forms in each | "Show published versions of the report" checkbox, search, expand (>) to see forms |
| 4 | Mapper | (no title) | Map form cells to warehouse metrics and dimensions | Select warehouse, then report, then form; *Add form to warehouse*, *Delete form from warehouse*, "…" menu; per-period tabs; *Mapping active* toggle; click a cell to open its mapping dialog |
| 5 | Warehouses | (no title) | Target DB tables | Search, *New warehouse*, edit (pencil), delete (bin), publish status per environment (list icon) |
| 6 | Data Dictionary | tabs **Domain / Dimension / Metric** | Shared vocabulary | Search, sort, *Usage* (list icon), details (ⓘ) |

## Screens reached from a report version

```
Reports list
 └─ (+) expand → version rows (Version | Reporting Period | Publish date | Status | Actions →)
      └─ (+) on a major version → its minor/patch versions
      └─ → opens REPORT DETAILS
           ├─ Back
           ├─ Test report                         → TEST REPORT screen
           ├─ Validation and publish management   → PUBLISH screen (tabs Publish | Tasks | Resources)
           ├─ Edit                                → report edit form (same fields as New report)
           ├─ Delete
           └─ Forms table → click form ID         → FORM DESIGNER
                 tabs: Structure | Calculated fields | Conditional fields | Validation rules
                 buttons: Recalculate fields, Check in
                 table "Edit"  → Edit table drawer
                 click cell    → Edit cell drawer
```

## Report list columns

`ID | Code | Name | Version | Division | Status`, with sortable columns and paging (two pages seen).

Reports seen: 1035 TEST_MM (Draft, v1.0), 6 IP_TEST_PERIODICAL (v1.1), 1019 MOD_T (v3.0),
1028 MOD_T (v1.0), 1029 Test1 (v1.2), 1030 123 (v1.1), 1031 r234rewd (v1.1), 1032 234234234 (v0.1),
1033 1 (v0.0), 1036 GC_RTM_TEST "GC - Quarterly bank report" (v2.0). All are in Division B. All except TEST_MM are *Ready for publish*.

## Version sub-table (expanded report row)

`Version | Reporting Period | Publish date | Status | Actions`. Major versions expand further to show their minor and patch versions.

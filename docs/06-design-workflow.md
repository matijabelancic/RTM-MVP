# End-to-end design workflow (user's perspective)

**Persona:** report administrator, e.g. Vedran Vetma for MOD_T.
Steps 1–2 are shared setup, usually done once per subject area **(inferred)**.

1. **Data Dictionary: define the vocabulary.**
   Create domains (ENUM code lists with a default value), dimensions built on a domain (each with a `D…` DB field),
   and metrics (DEC measures, each with an `M…` DB field).
2. **Warehouses: create the target table.**
   Set code, name, DB table name (`warehouse.WHS_<CODE>`) and division. Add dimensions and metrics, then set Active.
3. **Administracija → New report: create the report.**
   Fill in code, name, description, division, administrator, period type, process type,
   "allow submission for periods without working days", and the deadline (days + months). Set the
   present-period flag and the skip Saturdays / Sundays / holidays flags. Then set the reporting period start (and end) date and the report version, select
   undertakings (multi-select, groups allowed), add submission file(s) (format, repeatable/optional, signatures,
   folders, destination filename pattern), and Save.
4. **Prava: grant rights.** Per user: *Can edit structure*, *Can edit formulas*.
5. **Form designer: design the forms.**
   Open the form and click **Check in** to take the edit lock. On *Structure*, click *Edit* on a table to set the code, title,
   XmlCode, table type (fixed or open), required flag and comments (bottom, top-left, top-right, e.g. currency). Define
   rows (R0010…) with position number, sum elements, label and description, and columns (C0010…). Click each cell to set
   its code, XmlCode, required flag, description, tooltip, base type, predefined type, dropdown domain, regex and XSD pattern.
6. **Form designer: add the logic.**
   Add *Calculated fields* (e.g. R0010 = sum of 021..025), *Conditional fields* and *Validation rules* (equations).
   Click *Recalculate fields*, then check the form back in.
7. **Mapper: map to the warehouse.**
   Select warehouse → report → form, then *Add form to warehouse*. For each validity period tab, open each cell
   and set its metric, dimensions and aspect until no red cells remain. Set *Mapping active*.
8. **Test report: test the version.**
   Pick the Header form (undertaking, year), fill in or *Import Xml*, and run *Validate equations*. Use *Export Xml* or *Excel* to review.
9. **Validation and publish management: validate and publish.**
   Click *Validate* and fix everything listed under *Validation errors*. Then publish to internal → sandbox → production.
   On the Tasks tab, choose the optional generators. Check *Resources* for the generated XSD, JSON and XLSX files.

## Changing a live report

1. Create a new version based on the published one. Use a new **major** version if the reporting period changes.
2. Repeat steps 5–9.
3. *Obrasci / Report drafts* shows drafts and warns "Report contains older form versions" if a draft
   still points to outdated form versions.

## Swimlane summary

| Actor | Responsibilities |
| --- | --- |
| Data architect **(inferred)** | Data Dictionary, Warehouses, Mapper |
| Report administrator | Report header, forms, rules, testing, publishing |
| Rights admin | Prava |
| Undertaking (external) | Fills in and submits published reports in EWP (out of scope here) |

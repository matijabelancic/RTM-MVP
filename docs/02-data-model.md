# Data model

Read the model as two sides joined by the Mapper:

- **Design side:** Report → Report version → Form version → Table → Cell.
- **Data side:** Data Dictionary (Domain, Dimension, Metric) → Warehouse.
- **Mapper** links each cell (per validity period) to a warehouse metric plus dimensions.

```mermaid
erDiagram
    DIVISION ||--o{ REPORT : owns
    USER ||--o{ REPORT : "administers"
    REPORT ||--o{ REPORT_VERSION : "has versions"
    REPORT ||--o{ USER_REPORT_RIGHTS : "grants"
    USER ||--o{ USER_REPORT_RIGHTS : "has"
    REPORT_VERSION ||--o{ REPORT_VERSION_FORM : "bundles"
    FORM ||--o{ FORM_VERSION : "has versions"
    REPORT_VERSION_FORM }o--|| FORM_VERSION : "points to"
    REPORT_VERSION ||--o{ SUBMISSION_FILE : "defines"
    REPORT_VERSION }o--o{ UNDERTAKING : "required from"
    UNDERTAKING_GROUP ||--o{ UNDERTAKING : groups
    FORM_VERSION ||--o{ TABLE : contains
    TABLE ||--o{ TABLE_ROW : "has (fixed tables)"
    TABLE ||--o{ TABLE_COLUMN : has
    TABLE ||--o{ CELL : contains
    CELL }o--o| DOMAIN : "dropdown (Enum)"
    FORM_VERSION ||--o{ RULE : "calculated / conditional / validation"
    RULE }o--o{ CELL : references
    DOMAIN ||--o{ DOMAIN_ITEM : "code list"
    DOMAIN ||--o{ DIMENSION : "typed by"
    WAREHOUSE }o--o{ DIMENSION : stores
    WAREHOUSE }o--o{ METRIC : stores
    WAREHOUSE ||--o{ FORM_WAREHOUSE_MAPPING : "receives"
    FORM_WAREHOUSE_MAPPING }o--|| FORM : "for form"
    FORM_WAREHOUSE_MAPPING ||--o{ MAPPING_PERIOD : "per validity period"
    MAPPING_PERIOD ||--o{ CELL_MAPPING : has
    CELL_MAPPING }o--|| CELL : maps
    CELL_MAPPING }o--o| METRIC : "value goes to"
    CELL_MAPPING }o--o{ DIMENSION : "with coordinates"
    REPORT_VERSION ||--o{ VALIDATION_ISSUE : "last validation"
    REPORT_VERSION ||--o{ GENERATED_RESOURCE : "publish outputs"
    REPORT_VERSION ||--o{ ENVIRONMENT_STATUS : "internal / sandbox / production"
```

## Cardinality notes

| Relationship | Evidence | Confidence |
| --- | --- | --- |
| Report 1..n Report versions | Expandable version list | Observed |
| Report version n..n Form versions | Forms have their own version IDs and status. Drafts warn "Report contains older form versions". | Observed, join semantics **(inferred)** |
| Form version 1..n Tables | MOD_IFP has tables *Titlici* (RC1234) and *Pasiva* (T_PASIVA) | Observed |
| Table 1..n Cells | Cell codes R####C#### (fixed) or C#### (open) | Observed |
| Cell 0..1 Domain | Edit cell: *Dropdown* (required when Base type = Enum) | Observed |
| Dimension n..1 Domain | Dimension tab column *Domain* | Observed |
| Warehouse n..n Dimension / Metric | Edit warehouse: *Add dimension*, *Add metric* | Observed |
| Mapping per warehouse × report × form × period | Mapper dropdown chain plus period tabs | Observed |
| Cell mapping → Warehouse, Aspect, Metric, Dimension | Cell mapping dialog | Observed; *Aspect* meaning unknown |

## Cell addressing

- Fixed table: cell code = `R{row:0000}C{col:0000}`, e.g. `R0010C0020`.
- Open table: cell code = column code only, e.g. `C0010`. Rows are added at entry time with *+ Add*.
- Row codes step by 10 (R0010, R0020, …) and column codes step by 10 (C0010, C0020, …).
  Spacing them by 10 leaves room to insert rows later **(inferred)**.

## Database naming conventions

- Warehouse table: `warehouse.WHS_<WAREHOUSE_CODE>`, e.g. `warehouse.WHS_HANFA_WHS_TEHPRI`. Some test warehouses break the pattern.
- Dimension DB field: prefix `D`, e.g. `DPu`, `DPozicija`, `DStupac`, `DSektor`, `DCurrency`, `DReportCode`, `DModelMjerenja`, `DVrstaObveze`.
- Metric DB field: prefix `M`, e.g. `MAmount`, `MIznosRA`, `MIznosPVFC`, `MMarza`, `MIznosUkupno`.

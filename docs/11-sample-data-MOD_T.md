# Sample data: MOD_T as observed

This is the reference report captured from the demo environment. Use it as seed or test data for the rebuild.
Values marked `null` were not visible.

```json
{
  "report": {
    "id": 1019,
    "code": "MOD_T",
    "name": "Godišnje izvješće mirovinskog osiguravajućeg društva",
    "description": null,
    "division": "Division B",
    "administrator": "Vedran Vetma",
    "periodType": "Yearly",
    "processType": "SI",
    "allowSubmissionForPeriodsWithoutWorkingDays": null,
    "deadline": { "days": 0, "months": 3 },
    "presentPeriodSubmissionAllowed": false,
    "skipSaturdays": false,
    "skipSundays": false,
    "skipHolidays": false,
    "undertakings": [
      { "id": 1, "name": "Bank 1", "active": true }, { "id": 2, "name": "Bank 2", "active": true },
      { "id": 3, "name": "Bank 3", "active": true }, { "id": 4, "name": "Bank 4", "active": true },
      { "id": 5, "name": "Bank 5", "active": true }, { "id": 6, "name": "Bank 6", "active": true },
      { "id": 7, "name": "Bank 7", "active": true }, { "id": 8, "name": "Bank 8", "active": true },
      { "id": 9, "name": "Bank 9", "active": true }, { "id": 10, "name": "Bank 10", "active": true }
    ],
    "files": [
      {
        "filename": "XML File", "format": "XML", "repeatable": false, "optional": false,
        "description": false, "optionalSignatures": false, "requiredSignatures": false,
        "minSignatures": 0, "maxSignatures": 0,
        "folder1": "C:\\Temp", "folder2": null, "folder3": null,
        "destinationFilename": "[reportCode]-[reportingPeriodString]-[undertakingShortName]-no_[submissionOrdinal]"
      }
    ]
  },
  "versions": [
    { "version": "3.0.0", "basedOn": "2.0.0", "periodStart": "2026-01-01", "periodEnd": null, "published": null, "status": "ReadyForPublish", "validationStatus": "NeedsRevalidation", "validatedAt": "2026-12-17T14:06:08" },
    { "version": "2.0.1", "basedOn": null, "periodStart": null, "periodEnd": null, "published": null, "status": "ReadyForPublish" },
    { "version": "2.0.0", "basedOn": null, "periodStart": "2025-01-01", "periodEnd": null, "published": "2025-11-28T10:46:39", "status": "Published" },
    { "version": "1.0.1", "basedOn": null, "periodStart": "2020-01-01", "periodEnd": "2024-12-31", "published": "2026-12-13T22:24:23", "status": "Published" }
  ],
  "formsInV3": [
    { "id": 1097, "code": "MOD_IFP", "name": "IZVJEŠTAJ O FINANCIJSKOM POLOŽAJU_1", "versionId": 1118, "versionDate": "2026-01-16T14:40:21", "status": "ReadyForPublish", "locked": false },
    { "id": 1099, "code": "MOD_PU_DP", "name": "PREGLED ULAGANJA IMOVINE ZA POKRIĆE TEHNIČKIH PRIČUVA ZA DRUGE POSLOVE", "versionId": 1120, "versionDate": "2026-01-30T09:23:43", "status": "ReadyForPublish", "locked": false },
    { "id": 1098, "code": "MOD_PU_OMO", "name": "PREGLED ULAGANJA IMOVINE ZA POKRIĆE TEHNIČKIH PRIČUVA ZA OBVEZNO MIROVINSKO OSIGURANJE", "versionId": 1119, "versionDate": "2026-01-16T14:40:29", "status": "ReadyForPublish", "locked": false },
    { "id": 1100, "code": "MOD_PU_KOS", "name": "PREGLED ULAGANJA IMOVINE IZ KAPITALA I OSTALIH SREDSTAVA", "versionId": 1110, "versionDate": "2025-11-27T17:10:14", "status": "Published", "locked": false },
    { "id": 1101, "code": "MOD_PU_DMO", "name": "PREGLED ULAGANJA IMOVINE ZA POKRIĆE TEHNIČKIH PRIČUVA ZA DOBROVOLJNO MIROVINSKO OSIGURANJE", "versionId": null, "versionDate": "2025-11-27T17:16:40" },
    { "id": 1102, "code": "A1_DugDuzVP", "name": "Dugoročni dužnički vrijednosni papiri", "versionId": 1297, "versionDate": "2026-12-13T23:28:34", "status": "Ready" },
    { "id": 1103, "code": "A2_InsTrzNovca", "name": "Instrumenti tržišta novca", "versionId": null, "versionDate": "2025-11-27T17:49:01" },
    { "id": 1104, "code": "A3_Dionice", "name": "Dionice", "versionId": null, "versionDate": "2026-12-18T17:33:25" },
    { "id": 1105, "code": "TP_MM_MOD", "name": "STATISTIČKI PODACI O TEHNIČKIM PRIČUVAMA", "versionId": null, "versionDate": "2025-11-28T10:47:09" }
  ],
  "exampleTables": [
    {
      "form": "MOD_IFP", "code": "RC1234", "title": "Titlici", "internalId": 1959, "equations": 0
    },
    {
      "form": "MOD_IFP", "code": "T_PASIVA", "title": "Pasiva", "internalId": 1956, "type": "Fixed (name unconfirmed)",
      "descriptiveColumns": ["Broj pozicije", "Elementi zbroja", "Oznaka pozicije", "Opis pozicije"],
      "columns": [
        { "code": "C0010", "header": "Zadnji dan prethodne poslovne godine" },
        { "code": "C0020", "header": "Izvještajni datum" }
      ],
      "rows": [
        { "code": "R0010", "position": "020", "sumElements": "021+022+023+024+025", "label": "XI", "description": "KAPITAL I REZERVE", "calculated": true },
        { "code": "R0020", "position": "021", "label": "1", "description": "Upisani kapital" },
        { "code": "R0030", "position": "022", "label": "2", "description": "Rezerve kapitala (premije na emitirane dionice)", "conditional": "inferred" },
        { "code": "R0040", "position": "023", "label": "3", "description": "Revalorizacijske rezerve" },
        { "code": "R0050", "position": "024", "label": "4", "description": "Financijska rezerva iz ugovora o mirovinama" },
        { "code": "R0060", "position": "025", "label": "5", "description": "Rezerve" },
        { "code": "R0070", "position": "026", "label": "6", "description": "Zadržana dobit ili preneseni gubitak" },
        { "code": "R0080", "position": "027", "label": "7", "description": "Dobit ili gubitak tekućeg obračunskog razdoblja" }
      ],
      "cellExample": { "code": "R0010C0020", "required": false, "baseType": "Decimal", "row": "R0010", "column": "C0020" }
    },
    {
      "form": "A1_DugDuzVP", "code": "T", "xmlCode": "T", "title": "Dugoročni dužnički vrijednosni papiri", "internalId": 10380,
      "type": "Open table (Y axis)", "required": false, "comments": { "topRight": "EUR" },
      "columns": [
        { "ordinal": 1, "code": "C0010", "header": "Vrsta dugoročnog dužničkog vrijednosnog papira", "baseType": "Enum", "dropdown": "HANFA_VrstaDugDuznickogVP", "predefinedType": "Custom properties" },
        { "ordinal": 2, "code": "C0020", "header": "ISIN" },
        { "ordinal": 3, "code": "C0030", "header": "LEI oznaka izdavatelja" },
        { "ordinal": 4, "code": "C0040", "header": "Izdavatelj" },
        { "ordinal": 5, "code": "C0050", "header": "Država izdavatelja", "baseType": "Enum" },
        { "ordinal": 6, "code": "C0060", "header": "Oznaka izdavatelja prema evidenciji SKDD-a" },
        { "ordinal": 7, "code": "C0070", "header": "Kreditni rejting izdavatelja" },
        { "ordinal": 8, "code": "C0080", "header": "Nominalna vrijednost" },
        { "ordinal": 9, "code": "C0090", "header": "Jedinična cijena u…" },
        { "ordinal": 10, "code": "C0100", "header": "Godišnja kamatna…" }
      ]
    }
  ],
  "validationErrors": [
    { "category": "ReportStructureValidation", "description": "A form table contains no cells", "form": "MOD_PU_OMO", "reference": "[MOD_PU_OMO][CRT111222]", "value": null, "severity": "Error" }
  ],
  "resources": [
    { "name": "MOD_T_v3.0.json", "lastGenerated": "v3", "modified": "2026-12-17T14:06:06" },
    { "name": "MOD_T_v3.0.xsd", "lastGenerated": "v2", "modified": "2026-11-26T17:29:42" },
    { "name": "MOD_T_v3.0_input_template.xlsx", "lastGenerated": "v2", "modified": "2026-11-26T17:29:45" },
    { "name": "MOD_T_v3.0_specification.xlsx", "lastGenerated": "v2", "modified": "2026-11-26T17:29:44" },
    { "name": "MOD_T_v3.0_viewer.json", "lastGenerated": "v3", "modified": "2026-12-17T14:06:06" }
  ],
  "mapping": {
    "warehouse": "HANFA_WHS_TEHPRI",
    "reportCoverage": "3/9",
    "forms": [
      { "code": "A1_DugDuzVP", "validity": "2020-01-01..", "coverage": "2/2", "periods": ["2020-01-01..", "2026-01-01.."], "mappingActive": true },
      { "code": "A3_Dionice", "validity": "2020-01-01..", "coverage": "3/3" },
      { "code": "TP_MM_MOD", "validity": "2025-01-01..", "coverage": "2/2" }
    ]
  },
  "warehouse": {
    "code": "HANFA_WHS_TEHPRI", "name": "Tehničke pričuve", "dbTable": "warehouse.WHS_HANFA_WHS_TEHPRI",
    "division": "Division B", "active": true,
    "dimensions": [ { "code": "HANFA_DIM_PU", "dbField": "DPu" }, { "code": "HANFA_DIM_ModelMje", "dbField": "DModelMjerenja" } ],
    "metrics": [ { "code": "HANFA_MET_ObvezaRA", "dbField": "MIznosRA" }, { "code": "HANFA_MET_ObvezaPVCF", "dbField": "MIznosPVFC" } ],
    "note": "dimension and metric lists were only partly visible"
  }
}
```

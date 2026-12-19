# RTM – Report Template Manager: Overview

> Source: read-only walkthrough of the IFSS demo environment on 2026-12-19
> (user Marin Tomić). Nothing was saved, checked in, validated or published.
> Anything marked **(inferred)** is a conclusion drawn from what the screens show,
> not something they state. Confirm these points before you build on them
> (see `08-open-questions.md`).

## What RTM is

RTM (product name shown in footer: **IFSS.ReportTemplateManager**, © 2019) is the
**design-time tool for regulatory/supervisory reports**. Report administrators use it to:

1. Define the **report**: header data, reporting frequency, deadlines, which
   undertakings must submit, and the submission file package.
2. Design **forms** made of **tables**, with **rows**, **columns** and **cells** (fields).
3. Attach business logic: **calculated fields**, **conditional fields** and **validation rules**.
4. Maintain a shared **Data Dictionary** of domains (code lists), dimensions and metrics.
5. Define **warehouses**, the database tables that submitted data lands in, and
   **map** every cell to warehouse metrics and dimensions (Mapper).
6. **Version** reports (major.minor.patch) by reporting period.
7. **Test** a report with sample data, then **validate** and **publish** it to the
   internal, sandbox and production environments. Publishing generates XSD, JSON configs and Excel templates.
8. Control **who can edit structure** and **who can edit formulas**, per report.

The reporting entities (undertakings, e.g. "Bank 1..10") then fill in and submit
the published reports through the EWP portal. That runtime side was **not** part of this walkthrough.

## Environment observed

| Item | Value |
| --- | --- |
| Host portal | EWP – `https://ewp.ifss.demo.corp.crt.hr/Private/rtm` |
| RTM app (iframe) | `https://rtm.ifss.demo.corp.crt.hr/Administration/reportList` |
| Identity | Keycloak-style realm `IFSS_INTERNAL`, OIDC client `ifss-ewp`, auth code + PKCE, `response_mode=form_post` |
| Languages | UI in Croatian and English (HR language switch); data mostly Croatian |
| Regulator domain | HANFA (Croatian Financial Services Supervisory Agency): pension insurers, investment funds, banks |
| Divisions seen | Division B |

## Reference example used throughout

Report **1019 MOD_T – "Godišnje izvješće mirovinskog osiguravajućeg društva"**
(annual report of a pension insurance company). See `11-sample-data-MOD_T.md`.

## Document index

| File | Contents |
| --- | --- |
| `01-application-map.md` | Modules, navigation, what each does |
| `02-data-model.md` | Entity–relationship model (Mermaid) |
| `03-entities.md` | Every entity and attribute seen on screen |
| `04-versioning-and-status.md` | Versioning scheme and all status values |
| `05-validation-and-publish.md` | 4-step publish pipeline, task stages, generated resources, Test report |
| `06-design-workflow.md` | End-to-end user workflow |
| `07-business-rules.md` | Business rules BR-01..BR-12 with evidence |
| `08-open-questions.md` | Gaps to confirm |
| `09-screens.md` | Screen-by-screen inventory of fields, buttons, columns |
| `10-glossary.md` | Croatian / domain terms |
| `11-sample-data-MOD_T.md` | Observed MOD_T data as JSON (seed/test data) |

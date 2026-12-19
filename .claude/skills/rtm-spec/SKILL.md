---
name: rtm-spec
description: Use when designing, coding or reviewing any part of the RTM (Report Template Manager) rebuild in this repo, so that entities, rules, statuses and screens match the captured specification in docs/.
---

# RTM specification skill

This repository rebuilds RTM (IFSS.ReportTemplateManager), a tool for designing regulatory reports.
The source of truth is `docs/`. Read the relevant file before writing code. Never invent behaviour
that the docs mark as unknown.

## Where to look

| Task | Read first |
| --- | --- |
| Domain model, DB schema, entities | `docs/02-data-model.md`, `docs/03-entities.md` |
| Statuses, versioning, state transitions | `docs/04-versioning-and-status.md` |
| Validation, publishing, generated files | `docs/05-validation-and-publish.md` |
| UI screens, fields, buttons, columns | `docs/09-screens.md`, `docs/01-application-map.md` |
| Business logic / guards | `docs/07-business-rules.md` (cite BR-xx in code comments and tests) |
| End-to-end flows, acceptance scenarios | `docs/06-design-workflow.md` |
| Seed / test data | `docs/11-sample-data-MOD_T.md` |
| Croatian labels and terms | `docs/10-glossary.md` |

## The rebuild (new design, overrides the observed behaviour where they differ)

| Task | Read first |
| --- | --- |
| New domain model, fixed vs open tables, versioning, rule language | `docs/design/01-domain-model.md` |
| Architecture, ADR-1..10 (deliberate differences from current RTM) | `docs/design/02-architecture.md` |
| Tests, CI gates, logging/metrics/alerts | `docs/design/03-quality-and-observability.md` |
| MVP scope, how to run, backlog | `docs/design/04-mvp-scope.md` |

Code map: `src/Rtm.Domain` (model + rules, no dependencies) → `src/Rtm.Generation` (XSD/definition) →
`src/Rtm.Validation` (streaming validator) → `src/Rtm.Infrastructure` (EF Core/PostgreSQL, blobs, queue) → `src/Rtm.Api`.
Keep generation deterministic: any change to generated output must show up as a golden-file diff in `tests/Rtm.Generation.Tests/Golden`.

## Core model (memorise)

- Report → ReportVersion (major.minor.patch; major = reporting period) → FormVersion (versioned on its own)
  → Table (fixed or open) → Cell (code `R0010C0020`, or `C0010` in open tables).
- Rules are attached to a form version: Calculated, Conditional, Validation.
- Data Dictionary: Domain (ENUM code list) → Dimension (DB field `D…`). Metric (DEC, DB field `M…`).
- Warehouse = DB table (`warehouse.WHS_<CODE>`) holding chosen dimensions and metrics.
- Mapper: warehouse × report × form × validity period → CellMapping (metric, dimensions, aspect, active).
- Rights are per report: CanEditStructure and CanEditFormulas.
- Publishing: Validate → Internal → Sandbox → Production. Any change sets the status to Needs revalidation.

## Rules for working on this repo

1. Treat anything marked **(inferred)** as a default to confirm, and make it easy to change. Treat what is listed in
   `08-open-questions.md` as unknown. Ask the user, or isolate it behind an interface or config, rather than hard-coding a guess.
2. Keep the on-screen labels (including the Croatian ones) as display strings so the UI matches the original.
3. Each business rule implemented in code should reference its BR-id, and have a test that names it.
4. When new facts are learned, update the matching `docs/` file first, then the code. Move answered items out of
   `08-open-questions.md`.

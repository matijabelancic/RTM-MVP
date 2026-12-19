# 4. MVP: scope, layout, how to run

## What the MVP does

1. **Dictionary.** Code lists (effective-dated items, retire rather than delete), dimensions (explicit or typed), metrics.
2. **Reports and template versions.** Create version 1, copy-on-write new versions, draft → published → retired,
   and resolve the applicable version for a reporting period.
3. **Template design.**
   - Forms, fields, **fixed tables** (rows × columns, excluded cells) and **open tables** (key columns, reporter-supplied rows).
   - Computed cells with data-point signatures.
   - Optimistic concurrency per form and per table (`If-Match` / `ETag`).
4. **Rules.** A typed expression language, checked at save time (`/rules/check` lets you try one without saving).
   Supports row-scoped rules and aggregates.
5. **Publish.** Design validation, code-list snapshot, then deterministic **XML definition + XSD** with SHA-256,
   stored content-addressed. The version is frozen.
6. **Submissions.** Streaming upload to blob storage, then `202 Accepted`. A durable PostgreSQL queue (`SKIP LOCKED`)
   feeds background workers, which stream the file against the XSD and rules. Findings carry line numbers and row keys.
7. **Ops.** OpenTelemetry traces, metrics and logs; `/health/live`, `/health/ready`; ProblemDetails with trace ids;
   JWT/OIDC policies (Designer, Publisher, Submitter, Reader).

## Solution layout

```
RTM.sln
├─ src/
│  ├─ Rtm.Domain          model, invariants, rule language (no dependencies)
│  ├─ Rtm.Generation      XSD + definition XML generator, package hash
│  ├─ Rtm.Validation      streaming submission validator
│  ├─ Rtm.Infrastructure  EF Core/PostgreSQL, blob store, work queue
│  └─ Rtm.Api             minimal APIs, worker, telemetry, auth, health
└─ tests/
   ├─ Rtm.TestKit              MOD_T-like reference template + sample submissions
   ├─ Rtm.Domain.Tests         invariants, versioning, rule language
   ├─ Rtm.Generation.Tests     XSD compiles, determinism, golden files
   ├─ Rtm.Validation.Tests     validation corpus, streaming 50 000 rows
   └─ Rtm.Architecture.Tests   dependency rules
```

## Run locally

```bash
docker compose up -d                 # PostgreSQL + Aspire dashboard (http://localhost:18888)
dotnet test                          # unit, golden, validation and architecture tests
dotnet run --project src/Rtm.Api     # Development profile creates the schema; Swagger at http://localhost:5080/swagger
```

Then follow `docs/design/rtm-walkthrough.http` (VS Code REST Client, or Rider/Visual Studio `.http` support).
It creates code lists, a report, a version with a fixed and an open table plus rules, publishes it,
downloads the XSD, uploads a valid and an invalid submission, and polls the results.

**Golden files.** On the first local test run, the generation tests create `tests/Rtm.Generation.Tests/Golden/*.xsd|*.xml`.
Review and commit them. From then on, any change to generated output fails the test and writes a `*.received.*` file
for review. In CI (`CI=true`), a missing golden file fails.

## Deliberately not in the MVP

| Item | Why it can wait | Next step |
| --- | --- | --- |
| Designer UI | The API carries the full model; the UI is a separate workstream | SPA grid editor on top of the table/cell endpoints |
| EF migrations | `EnsureCreated` is enough for a disposable dev database | `dotnet ef migrations add Initial` before the first shared environment |
| Integration tests (Testcontainers) | Need Docker in CI | API + PostgreSQL: 409 on concurrent table edits, `SKIP LOCKED` with two workers, publish atomicity |
| Z axis (sheets), multi-key typed dimensions in XSD | Not needed by the observed reports | Extend `TableLayout` with `Sheets` |
| Text/date/enum comparisons in rules, `if`, period-over-period | Numeric rules cover the observed checks | Extend the type checker; stored rules stay valid |
| Warehouse mapping, derived from data-point signatures | Not needed to generate the XSD or validate | New `Mapping` context reading published definitions |
| Environment promotion (internal → sandbox → production) | One environment in the MVP | Promote packages by hash (ADR-8) |
| Audit table / change history | Logs carry design changes | Append-only `design_events` table written in `EditAsync` |
| DB trigger blocking updates to published versions | Domain and API already enforce it | Trigger on `forms` / `form_tables` / `validation_rules` |
| S3/Azure Blob storage, WORM retention | File system is enough locally | Second `IBlobStore` implementation |
| Re-validating archived submissions nightly | Needs real archives | CI job over a sample |

## Known MVP limitations

- `If-Match` is optional; without it, edits are last-writer-wins. Make it mandatory once a UI sends it.
- The worker loads the published template from the database (it is immutable). Rebuilding the validator from the archived
  definition XML alone is the long-term target, so validation never depends on live tables.
- Rules support numeric cells only. `count()` over a text column (e.g. the number of ISINs) is rejected for now.

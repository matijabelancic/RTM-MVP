# RTM – Report Template Manager (rebuild)

RTM lets business users design regulatory report templates as metadata: forms, fields, fixed tables and open tables.
The system generates a versioned **XML report definition** and **XSD** from that metadata, and validates submitted
reports against them for as long as the reports must be kept.

This repository contains:
- the **specification** of the current RTM, captured from the existing application (`docs/00…11`)
- the **solution design** for the rebuild (`docs/design/`)
- a working **.NET 10 MVP** (`src/`, `tests/`)

## Quick start

```bash
docker compose up -d                 # PostgreSQL 17 + Aspire dashboard (telemetry UI on :18888)
dotnet test                          # domain, rule language, golden XSD, validation corpus, architecture
dotnet run --project src/Rtm.Api     # http://localhost:5080/swagger
```

Then run `docs/design/rtm-walkthrough.http` end to end: design → publish → download XSD → submit → results.

## Layout

```
RTM.sln
├─ src/       Rtm.Domain · Rtm.Generation · Rtm.Validation · Rtm.Infrastructure · Rtm.Api
├─ tests/     Rtm.TestKit · *.Tests (Domain, Generation, Validation, Architecture)
├─ docs/
│  ├─ 00-overview.md … 11-sample-data-MOD_T.md   specification of the current RTM (observed)
│  ├─ presentation/                             short review docs: en/ and hr/ (PDF + Markdown)
│  └─ design/
│     ├─ 01-domain-model.md                      entities, fixed vs open tables, versioning, rule language
│     ├─ 02-architecture.md                      diagrams, flows, technology choices, ADRs
│     ├─ 03-quality-and-observability.md         tests, CI gates, logs, metrics, alerts, SLOs
│     ├─ 04-mvp-scope.md                         what is in and out of the MVP, how to run it
│     └─ rtm-walkthrough.http                    API walkthrough
├─ .claude/skills/rtm-spec/SKILL.md              guide for AI-assisted work on this repo
├─ Directory.Build.props / Directory.Packages.props (central package versions)
└─ docker-compose.yml
```

## Key design decisions

The full list is ADR-1…10 in `docs/design/02-architecture.md`. In short:
- **One axis model** for fixed and open tables. A cell is the intersection of ordinates, with a data-point signature.
- **Immutable published packages** (definition + XSD + SHA-256). Code-list values are snapshotted into each package.
- **Copy-on-write versions**, with optimistic concurrency per form and per table instead of check-in locks.
- **Typed rule language**, checked when a rule is saved.
- **Streaming validation** on background workers. A durable PostgreSQL queue (`SKIP LOCKED`) feeds them.
- **OpenTelemetry** end to end.

## Status

This is an MVP. It was written without compiling in the authoring environment, so the first `dotnet build`
on a machine with the .NET 10 SDK may surface small fixes. See `docs/design/04-mvp-scope.md` for what is
deliberately left out.

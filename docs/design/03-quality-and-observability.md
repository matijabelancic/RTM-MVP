# 3. Quality and observability

## 3.1 Quality strategy

The riskiest property of this system is **a submission's verdict changing silently**, years later or
after a library upgrade. The quality strategy is built around preventing that.

### Test pyramid

| Layer | What | Tooling | In MVP |
| --- | --- | --- | --- |
| Unit: domain | Invariants D-01…D-08, cell enumeration, copy-on-write versioning, publish guards | xUnit | ✅ `Rtm.Domain.Tests` |
| Unit: rule language | Lexer and parser, type-checker errors, evaluation incl. missing values, row scope, aggregates | xUnit, table-driven | ✅ |
| **Golden files** | Generated XSD and definition XML for reference templates (MOD_T-like) compared byte-for-byte with approved files. A diff fails the build and writes `*.received.*` for review | xUnit + approval pattern | ✅ `Rtm.Generation.Tests` |
| Determinism | Generate twice, and across cultures (hr-HR, en-US), and assert an identical SHA-256 | xUnit | ✅ |
| Schema validity | Every generated XSD compiles in `XmlSchemaSet` | xUnit | ✅ |
| **Validation corpus** | Valid and invalid sample submissions per reference template, with expected findings | xUnit | ✅ `Rtm.Validation.Tests` |
| Archive regression (post-MVP) | Nightly: re-validate a sample of archived submissions against their packages and assert the verdict is unchanged | CI job | Design |
| Property-based (post-MVP) | Random valid templates → generate → random valid XML must pass; one mutation must fail | FsCheck | Design |
| Architecture | Domain references no infrastructure; layers only depend inward | xUnit + reflection | ✅ `Rtm.Architecture.Tests` |
| Integration | API + real PostgreSQL in Testcontainers: optimistic concurrency `409`, `SKIP LOCKED` queue, publish transaction | Testcontainers, WebApplicationFactory | Design (next step) |
| Contract | The OpenAPI document is committed. A breaking diff fails the PR | `oasdiff` in CI | Design |
| Performance | 50 MB submission: memory ceiling, throughput per worker | BenchmarkDotNet + k6 | Design |

### Engineering gates

- **CI on every PR:** restore → build with `TreatWarningsAsErrors` and nullable enabled → tests → coverage (≥ 80 % on Domain/Generation/Validation) → OpenAPI diff → container scan.
- **Code review:** two reviewers on Generation and Validation changes, since those libraries are the regulatory contract.
- **Static analysis:** .NET analyzers at `latest-recommended`, plus `dotnet format --verify-no-changes`.
- **Dependency hygiene:** Central Package Management (`Directory.Packages.props`), Dependabot, and the package lock file.
- **Release:** a published package is promoted by hash across environments. It is never regenerated per environment.
- **Data safety:** EF migrations are reviewed as SQL. Published-version immutability is enforced in the domain and API (MVP), with a DB trigger added in production hardening.

## 3.2 Observability

Everything goes through **OpenTelemetry**: traces, metrics and logs. It is exported over OTLP to a collector,
which feeds Prometheus/Grafana (metrics), Tempo (traces) and Loki or OpenSearch (logs). Locally, the .NET Aspire dashboard is used.
Every log line and span carries `report.code`, `template.version`, `submission.id`, `entity.code` and `trace_id` where relevant.

### What we log

Logs are structured (JSON) and come from source-generated `LoggerMessage` methods.

| Event | Level | Fields |
| --- | --- | --- |
| Template version created / copied | Info | report, version, basedOn, user |
| Design change (form/table/rule saved) | Info (+ audit table) | entity, id, user, row version before/after |
| Concurrency conflict (409) | Warning | entity, id, user |
| Rule rejected at design time | Info | rule code, error |
| Publish started / succeeded / failed | Info / Error | version, sha256, duration, design error count |
| Submission received | Info | submission, entity, report, version, size |
| Submission validated | Info | verdict, XSD error count, rule finding count, duration |
| Submission aborted (malformed XML, too many errors, timeout) | Warning | reason |
| Unhandled exception | Error | exception, trace_id (ProblemDetails returned with trace id) |

We **do not** log submission contents or personal data; only identifiers and counts.

### What we measure

| Metric (OTel name) | Type | Labels | Purpose |
| --- | --- | --- | --- |
| `rtm.submissions.received` | Counter | report, version | Inflow |
| `rtm.submissions.validated` | Counter | report, verdict | Outcomes; % invalid per report |
| `rtm.submission.validation.duration` | Histogram (s) | report | Worker latency, p95/p99 |
| `rtm.submission.size` | Histogram (bytes) | report | Capacity planning |
| `rtm.submission.queue.depth` | Observable gauge | – | Backlog of Received submissions |
| `rtm.submission.queue.age` | Observable gauge (s) | – | Age of the oldest unclaimed submission (the key SLO signal) |
| `rtm.validation.findings` | Counter | report, severity, kind (xsd/rule) | Which templates confuse submitters |
| `rtm.publish.duration` | Histogram (s) | – | Generation cost |
| `rtm.publish.failures` | Counter | reason | Design quality |
| `rtm.design.conflicts` | Counter | entity | Contention between designers |
| ASP.NET Core / Kestrel / runtime / Npgsql built-ins | | | Request rate, errors, latency, GC, thread pool, DB pool |

### Traces

- Spans: HTTP request → EF/Npgsql command → blob put/get.
- The validation span covers the whole worker job, with child spans `xsd.compile` (cache miss), `xml.stream`, `rules.evaluate` and `result.persist`.
- The submission ID is propagated from upload to worker through a stored `traceparent`, so one trace shows the full journey.

### Alerts and SLOs

| Alert | Condition | Severity |
| --- | --- | --- |
| Submission backlog | `queue.age` > 10 min for 10 min | Page |
| Validation latency SLO | p95 `validation.duration` > 5 min (50 MB) over 30 min | Ticket, then page if it persists |
| Worker failures | Jobs ending in error (not "invalid") > 1 % over 15 min | Page |
| API errors | 5xx > 2 % over 5 min | Page |
| Publish failures | Any failed publish caused by an exception (not design errors) | Ticket |
| Invalid-rate spike | % invalid for a report doubles vs its 7-day baseline | Ticket to the template owner (possible template defect) |
| DB / storage | Connection pool exhaustion, disk > 80 %, blob write errors | Page |
| Determinism drift | Nightly regeneration hash ≠ stored hash | Page (regulatory risk) |
| Certificate / IdP | JWKS fetch failures | Page |

**Proposed SLOs:**

- 99.5 % of submissions get a verdict within 15 minutes during the reporting window.
- API availability 99.9 %.
- 0 verdict changes on archived submissions.

## 3.3 Health checks

- `/health/live`: process is up.
- `/health/ready`: PostgreSQL reachable, blob store writable, worker loop heartbeat < 60 s.

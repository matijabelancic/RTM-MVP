# 2. High-level architecture

## 2.1 Context

```mermaid
flowchart LR
    designer([Template designer<br/>20–50 internal users])
    entity([Reporting entity<br/>hundreds of banks/insurers])
    analyst([Supervisor / analyst])
    idp[[Identity provider<br/>Keycloak IFSS_INTERNAL / external realm]]
    rtm[RTM platform]
    dwh[(Analytics / DWH<br/>downstream)]

    designer -- design, test, publish --> rtm
    entity -- download XSD, upload XML --> rtm
    analyst -- read results --> rtm
    rtm -- published packages, accepted data --> dwh
    designer & entity -. OIDC .-> idp
    rtm -. validate JWT .-> idp
```

## 2.2 Containers

```mermaid
flowchart TB
    subgraph clients[Clients]
        ui[Designer UI<br/>post-MVP SPA]
        portal[EWP submission portal<br/>or entity system-to-system]
        swagger[Swagger UI<br/>MVP]
    end

    subgraph rtm[RTM platform - .NET 10]
        api[Rtm.Api<br/>ASP.NET Core minimal APIs<br/>Design, Publish, Submission endpoints]
        worker[Rtm.Worker<br/>BackgroundService<br/>streaming submission validation<br/>scales horizontally]
        gen[Rtm.Generation<br/>library: XSD + definition XML<br/>deterministic, hashed]
        val[Rtm.Validation<br/>library: XmlReader + XSD + rule engine]
        dom[Rtm.Domain<br/>library: model, invariants, rule language]
    end

    subgraph data[Data]
        pg[(PostgreSQL<br/>design metadata, packages index,<br/>submission status, work queue)]
        blob[(Object storage<br/>S3 / MinIO / Azure Blob<br/>XSD, definitions, raw submissions<br/>WORM retention)]
    end

    otel[[OpenTelemetry Collector<br/>→ Prometheus / Grafana / Loki / Tempo<br/>MVP: Aspire dashboard]]
    idp[[Keycloak]]

    ui & swagger --> api
    portal --> api
    api --> dom
    api --> gen
    api --> pg
    api --> blob
    worker --> val
    worker --> pg
    worker --> blob
    gen --> dom
    val --> dom
    api -. JWT .-> idp
    api & worker -. OTLP .-> otel
```

In the MVP, `Rtm.Worker` runs **inside the API process** as a hosted service, so there is one deployable.
It is a separate class with no API dependencies, so it can be moved to its own process
(the same image started with `--role worker`) when submission volume needs it.

## 2.3 Main flows

### Publish

```mermaid
sequenceDiagram
    actor D as Designer
    participant A as Rtm.Api
    participant Dm as Domain
    participant G as Generation
    participant P as PostgreSQL
    participant B as Object storage
    D->>A: POST /versions/{id}/publish
    A->>P: load draft + referenced code lists
    A->>Dm: version.ValidateForPublish(dictionary)
    Dm-->>A: design errors? → 422
    A->>G: Generate(version, codeListSnapshot)
    G-->>A: definition.xml, schema.xsd, sha256
    A->>B: put artefacts (content-addressed key)
    A->>P: tx: insert package, version.Status=Published
    A-->>D: 200 {hash, urls}
```

### Submission

```mermaid
sequenceDiagram
    actor E as Entity
    participant A as Rtm.Api
    participant B as Object storage
    participant P as PostgreSQL
    participant W as Worker
    E->>A: POST /submissions (XML stream, up to 200 MB)
    A->>B: stream to blob (no buffering in memory)
    A->>P: insert submission Status=Received
    A-->>E: 202 Accepted + Location
    loop poll (SELECT ... FOR UPDATE SKIP LOCKED)
        W->>P: claim next Received
    end
    W->>B: open stream
    W->>W: XmlReader + compiled XSD (cached by hash) + rule engine
    W->>P: Status=Valid/Invalid, findings (first 1 000), metrics
    E->>A: GET /submissions/{id}
```

## 2.4 Technology choices

| Concern | Choice | Why |
| --- | --- | --- |
| Runtime | .NET 10 LTS, C# 14 | Required platform. LTS support runs until Nov 2028 |
| API | ASP.NET Core minimal APIs + built-in OpenAPI + Swagger UI | Small surface, fast, OpenAPI 3.1 built in |
| Database | PostgreSQL 16+ via EF Core 10 / Npgsql | Relational metadata. `jsonb` for table layouts keeps a table as one row (a natural unit of optimistic concurrency). `SKIP LOCKED` gives a durable work queue without a broker |
| Queue | PostgreSQL table + `FOR UPDATE SKIP LOCKED` | Durable, transactional with the submission insert, no extra infrastructure. Replace with RabbitMQ / Azure Service Bus if throughput outgrows it, behind `ISubmissionQueue` |
| Large files | Object storage via `IBlobStore` (MVP: file system) | Tens-of-MB XML does not belong in the database. WORM buckets meet multi-year retention |
| XML | `System.Xml` `XmlReader` with `XmlSchemaSet`, streaming | Constant memory per submission. The compiled schema is cached per package hash |
| Auth | OIDC JWT bearer (Keycloak), policies `Designer`, `Publisher`, `Submitter` | Matches the existing IFSS realm |
| Observability | OpenTelemetry (traces, metrics, logs) over OTLP | Vendor-neutral |
| Packaging | Container image. `docker-compose` for local dev (Postgres + Aspire dashboard) | |

## 2.5 Where I would do it differently from current RTM

| # | Current RTM | New design | Why |
| --- | --- | --- | --- |
| ADR-1 | Check-in locks a whole form | Optimistic concurrency per form and per table, plus `409` with the current state | Several designers per report. Locks get forgotten and block work |
| ADR-2 | Report codes can repeat (MOD_T twice) | Unique report code. Versions carry the change | Ambiguity in URLs, files and the warehouse |
| ADR-3 | major.minor.patch | Major.Minor, and published versions are immutable | Patch adds a level without adding meaning |
| ADR-4 | Code lists are live | Code list values are **snapshotted into each published package** | Old submissions must stay valid for years even after code lists change |
| ADR-5 | Formula syntax not visible; checked late at "Validate configuration" | Typed expression language, checked at **save** time | Faster feedback. The publish step can no longer fail on rule syntax |
| ADR-6 | Forms versioned independently and referenced by report versions ("contains older form versions") | Forms live **inside** a template version and are copied on new draft | Removes a whole class of inconsistency. Storage is cheap; templates are small |
| ADR-7 | Cell-by-cell Mapper | Data-point signatures (metric + dimensions) on ordinates. Mapping is derived (post-MVP) | Thousands of data points cannot be mapped by hand reliably |
| ADR-8 | Separate internal / sandbox / production publish steps | One immutable package, **promoted** between environments by hash | What was tested is byte-for-byte what goes live |
| ADR-9 | Generators produce several artefacts on demand | Deterministic generation, content hash, regeneration check in CI | Reproducibility for audits |
| ADR-10 | Header form with Undertaking / Year | A fixed `<Header>` in every submission: entity code, period end, template version | Routing and archive keys must not depend on template design |

## 2.6 Submission XML contract (generated per package)

```xml
<Report xmlns="urn:rtm:report:MOD_T:3.0" reportCode="MOD_T" templateVersion="3.0">
  <Header>
    <EntityCode>BANK001</EntityCode>
    <PeriodEnd>2026-12-31</PeriodEnd>
  </Header>
  <MOD_IFP>                         <!-- form -->
    <ContactPerson>Ana</ContactPerson>  <!-- field -->
    <T_PASIVA>                      <!-- fixed table -->
      <R0010><C0010>100.00</C0010><C0020>120.00</C0020></R0010>
    </T_PASIVA>
  </MOD_IFP>
  <A1>
    <T>                             <!-- open table -->
      <Row><C0010>HRK</C0010><C0020>HR0000000001</C0020><C0080>15000</C0080></Row>
    </T>
  </A1>
</Report>
```

- The namespace includes report code and version, so a file cannot be validated against the wrong package by accident.
- Elements follow design order (`xs:sequence`). An optional form, row or cell may be omitted.
- Open-table keys are enforced with `xs:unique`.
- Enumerations come from the snapshotted code lists. Decimals use `totalDigits` / `fractionDigits`.

## 2.7 Scaling notes against the stated assumptions

| Assumption | Design response |
| --- | --- |
| Tens of reports, several versions per year | Small metadata (MBs). No caching needed for design |
| Dozens of forms, thousands of data points | A table layout is a single `jsonb` row. Cell enumeration is computed. XSD generation takes milliseconds to seconds |
| 20–50 concurrent designers | Optimistic concurrency at table granularity |
| Hundreds of entities, tens-of-MB files | Streamed upload to blob storage. Validation runs async on workers with `SKIP LOCKED`; scale out by adding replicas. Memory stays constant (open tables are streamed row by row; only fixed-table facts and aggregates are held) |
| Valid for many years | Immutable packages with frozen code lists and SHA-256. Raw submissions in WORM storage. The validator is backward-compatible: a library change that alters the result for an archived package is caught by regression tests over archived samples |

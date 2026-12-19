# RTM rebuild – design

Dec 19, 2026 · @Matija Belancic

Keep RTM’s core – forms as data, published as an XSD, submissions checked against it – with one service, one database and one file store.

## Domain model

*Diagram: A template version owns its whole design and is frozen when published (domain model · 11 entities)*

- **Fixed vs open table:** same model. Fixed tables list their rows; open tables let banks add rows, identified by a key column such as ISIN.
- **Versioning:** a template version is Draft until published, then frozen. A new version is a full copy.
- **Long-term validity:** each submission is checked against the exact package it was sent for.

## Architecture

*Diagram: One .NET service, one database, one file store (architecture · 1 service, 2 stores)*

- **Publish:** the designer clicks Publish, the generator creates the XSD, and the version is frozen.
- **Submit:** EWP uploads the XML, the API replies “accepted”, and the background validator checks it and stores the verdict.
- **Scale:** run more copies of the same service near deadlines. No microservices or message broker.

## Quality and observability

The one thing that must never happen: a submission’s verdict changing silently.

| Quality check | What it proves |
| --- | --- |
| Golden files | The generated XSD for a sample report matches an approved copy, byte for byte |
| Sample submissions | Good and bad XML files get the expected verdict |
| Unit tests | Tables, versioning and validation behave as designed |
| CI gate | Nothing merges unless build and tests pass |

| Observe | What |
| --- | --- |
| Logs | Template published; submission received and validated (verdict, errors, duration) |
| Metrics | Submissions per hour, % invalid, validation time, queue waiting time |
| Alerts | Queue waiting > 10 min; technical failures > 1 %; API errors > 2 % |

## Key findings

1. Fixed and open tables fit **one model**: the only difference is who supplies the rows.
2. **Freezing a published version** keeps old submissions valid for years without extra work.
3. **Copying a whole version** instead of sharing forms removes today’s “older form versions” problem.
4. **One service plus PostgreSQL** is enough for the expected load.

## Assumptions

- Tens of reports, 20–50 designers, hundreds of banks, files up to tens of MB.
- A verdict within 15 minutes of upload is acceptable.
- The team already runs .NET, PostgreSQL and a monitoring tool.

## Open questions

- [ ] Include validation rules in the first release, or start with XSD checks only?
- [ ] How many years must submissions be kept?
- [ ] Do we need sandbox and production environments from day one?
- [ ] Do existing RTM templates need to be migrated?

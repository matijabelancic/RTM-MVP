# Versioning and status lifecycle

## Version number

Format: `major.minor.patch`, e.g. 3.0.0. The UI sometimes shows a shortened form, such as "v 3.0." or "v 1.0.1".

- **Major** = a reporting period. A new major version starts a new period. 1.x ran
  01.01.2020 → 31.12.2024 and 2.x runs from 01.01.2025.
- **Minor / patch** = revisions within the same period **(inferred)**. 2.0.1 sits under 2.0 and shows "--" as its own period.
- Every new version names the version it is **Based on**, i.e. copied from.
- The reports list shows the latest version.

### MOD_T history (observed)

| Version | Reporting period | Publish date | Status |
| --- | --- | --- | --- |
| 3.0.0 | 01.01.2026 → ∞ | – | Ready for publish (based on 2.0.0) |
| 2.0.1 | -- | – | Ready for publish |
| 2.0.0 | 01.01.2025 → ∞ | 28.11.2025 10:46:39 | Published |
| 1.0.1 | 01.01.2020 → 31.12.2024 | 13.12.2026 22:24:23 | Published |

Note: 2.x has an open end date even though 3.x starts 01.01.2026. The period of an older version is probably closed implicitly when the next one starts **(inferred)**.

## Status sets

| Object | Values seen |
| --- | --- |
| Report version | Draft, Ready for publish, Published |
| Form version | Ready for publish, Published ("Ready" in the designer header) |
| Form lock | Locked: Yes/No; Checked-in user: name/empty |
| Validation status | Needs revalidation (with timestamp). Valid or invalid states are implied. |
| Environment status (×3: Internal test, Sandbox, Production) | Not published, Published **(inferred)** |
| Warehouse | Active / Inactive; Internal Test & Production status: Unpublished / NotApplicable |
| Draft remark | "Report contains older form versions" |
| Test report header | Status: Ready |

## Proposed state machine (for the rebuild)

```mermaid
stateDiagram-v2
    [*] --> Draft : New report / New version (based on X)
    Draft --> ReadyForPublish : configuration complete
    ReadyForPublish --> Draft : edited (?)
    ReadyForPublish --> Published : publish to production
    Published --> [*]

    state "Validation (orthogonal)" as V {
        [*] --> NotValidated
        NotValidated --> Valid : Validate OK
        NotValidated --> Invalid : Validate with errors
        Valid --> NeedsRevalidation : any structure/formula change
        Invalid --> NeedsRevalidation : any change
        NeedsRevalidation --> Valid : Validate OK
        NeedsRevalidation --> Invalid : Validate with errors
    }
```

Environment promotion follows a fixed order: Internal → Sandbox → Production (see `05-validation-and-publish.md`).

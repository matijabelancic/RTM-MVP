# RTM today – how it works

Dec 19, 2026 · @Matija Belancic

RTM lets report administrators describe regulatory reports as data, test them, and publish them so banks can submit against them.

## What RTM does

- **Defines reports:** code, frequency, deadline, which banks must report.
- **Designs forms:** tables of rows and columns; each cell has a type and allowed values.
- **Adds rules:** calculated fields and validation checks.
- **Tests:** enter sample data and run the rules.
- **Publishes:** generates the XSD and templates banks use to submit.

## Design workflow

*Diagram: A report passes 11 steps before banks can use it (RTM design workflow · 11 steps)*

Steps 1–2 are shared setup. Steps 3–7 are the report administrator’s daily work. Step 8 is the only quality gate before release.

## How a report is built

| Level | Example (MOD\_T) |
| --- | --- |
| Report | MOD\_T – annual report of a pension insurer |
| Version | 3.0, valid from 01.01.2026 |
| Form | MOD\_IFP – statement of financial position |
| Table | **Fixed:** rows are predefined (R0010, R0020…). **Open:** banks add one row per item, e.g. per security (ISIN) |
| Cell | R0010C0020 = row × column; holds one value |

## Key findings

1. The core is **forms as data → XSD → bank submissions checked against it**.
2. Forms have their own versions, separate from report versions, which causes mismatches (“report contains older form versions”).
3. Only one person can edit a form at a time (check-in lock).
4. Design errors are found late, only at the validate step before publishing.
5. Mapping to the warehouse is done cell by cell, by hand.

## Assumptions

- Based on a read-only walkthrough of the demo system; nothing was published or changed.
- Banks submit XML through the EWP portal, which is outside RTM.

## Open questions

- [ ] What is the formula syntax for rules?
- [ ] Who uses the internal, sandbox and production environments?
- [ ] What do “process type SI” and “Aspect” mean?
- [ ] Is the duplicate report code MOD\_T intended?

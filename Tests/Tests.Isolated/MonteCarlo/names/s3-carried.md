# Slice 3 — tests carried to a later slice

Placeholders whose behaviour a later slice builds. Each stays as named (the contract), marked
`[<Fact(Skip = "carried to slice N: ...")>]`. Slice N's test writer un-skips and writes it.

| Name | File | Slice | Why |
|---|---|---|---|
| `REQ-MC-3.3 REQ-MC-3.13 a consumer-price-indexed Floor Line's charge in a month is its today's-dollar amount grown by the Life's inflation from the as-of date to that month, not from the Retirement Date` | `Tests/Tests.Isolated/MonteCarlo/Schedules.fs` | 8 | Slice 3 holds consumer-price Floor Lines in today's dollars; the retirement month (slice 8) first inflates them by the Life's inflation from the as-of date. |
| `REQ-MC-3.3 REQ-MC-3.22 the configured age-21 benchmark marketplace premium is in the as-of date's dollars, grown by the configured medical trend over the Life's consumer-price inflation from the as-of date` | `Tests/Tests.Isolated/MonteCarlo/HouseholdConfiguration.fs` | 8 | Renamed per the ruling (the growth is REQ-MC-8.2's: the medical trend over the Life's consumer-price inflation, not inflation alone). The premium is first grown in a Life in the retirement month's outflows (slice 8). |
| `REQ-MC-3.22 the configured number of Lives is the number of Lives in each Future set` | `Tests/Tests.Isolated/MonteCarlo/HouseholdConfiguration.fs` | 11 | The Future sets are first built for the financial independence test (slice 11). |

## Behaviour built here whose tests belong to slice 6 (review AR-4)

Not placeholders of this slice: slice 6 owns these requirements and must test them, reading the month tables slice 3
builds (`RunTables`, `Schedules`).

- REQ-MC-3.5 base salary by month (`RunTables.baseSalary`, `Schedules.baseSalaryForMonth`).
- REQ-MC-3.8 bonus (`RunTables.bonus`): placed in the configured paid month every year; whether the primary Person
  still works in that month is left to the Life.
- REQ-MC-3.9 grants (`RunTables.annualGrantMonth` and the outstanding grants).
- REQ-MC-3.12 spouse income (`RunTables.spouseIncomeToday`, `spouseIncomeNominal`).

## Carried to slice 13 (the report)

- REQ-MC-2.8 (as edited 2026-12-18, review AR-5): the Run's report names each Investment Account left out of the
  Portfolio because none of its owners is the primary Person or the spouse (`HouseholdConfig.excludedAccounts`). No
  name of this slice claims the report line.

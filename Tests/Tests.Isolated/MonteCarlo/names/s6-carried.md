# Slice 6 — placeholders carried to a later slice

Each stays as named (the contract). Each is marked `[<Fact(Skip = "carried to slice N: …")>]`. Slice N's test
writer un-skips it and writes it.

| Name | File | Slice | Why |
|---|---|---|---|
| `REQ-MC-3.4 no base salary, deferral, match or other monthly contribution is paid in any month that begins on or after the Retirement Date` | WorkingLife.fs | 10 | `WorkingLife.step` is only ever called for a month before the Retirement Date; the months from it are the Retirement Life's (`Life.runRetirement`). |
| `REQ-MC-3.6 REQ-MC-3.4 a Retirement Date of January 1 still pays the annual contribution for the year before, in that year's configured month after the Retirement Date` | WorkingLife.fs | 10 | The Projection Life records the amount owed and its month at the candidate. Paying it after the Retirement Date is the Retirement Life's. No slice names this payment yet (`s6-step9-concerns.md`). |
| `REQ-MC-3.6 REQ-MC-3.4 a Retirement Date of December 1 pays no annual contribution for that year` | WorkingLife.fs | 10 | Same. |
| `REQ-MC-3.7 REQ-MC-3.4 a lump contribution dated in a month that begins on or after the Retirement Date is not contributed` | WorkingLife.fs | 10 | Months from the Retirement Date. |
| `REQ-MC-3.8 REQ-MC-3.4 no bonus is paid in a year whose Retirement Date is the 1st of the bonus month` | WorkingLife.fs | 10 | Same. |
| `REQ-MC-3.9 REQ-MC-3.4 no new grant is made in a year whose grant day falls in a month that begins on or after the Retirement Date` | WorkingLife.fs | 10 | Same. |
| `REQ-MC-3.9 a grant whose vesting month begins on the Retirement Date is forfeited and pays nothing` | WorkingLife.fs | 10 | The Projection Life works in every month, so its grants all vest. The Retirement Life starts from a state that still holds the grant (REQ-MC-6.2) and must forfeit it. |
| `REQ-MC-3.9 every grant outstanding at the Retirement Date whose vesting month begins on or after it is forfeited, including grants vesting years later` | WorkingLife.fs | 10 | Same. |

Carried with no name of its own (build lead's ruling, 2026-12-18):

| Behaviour | Where it is held | Slice | Why |
|---|---|---|---|
| The annual employer contribution still owed at the Retirement Date (earned by working in December of the year before, `LifeState.employerContributionOwed` and its paid month) is paid into the employer plan in the configured month of the next year, after the Retirement Date. | `LifeState`, set by `WorkingLife.closeYear` and `InitialState.create` | 8 | The Retirement Life's monthly step first runs in slice 8; nothing after the Retirement Date reads the amount owed yet. The two REQ-MC-3.6 names above that depend on it stay carried to slice 10. |

The positive halves of these boundaries are written in this slice, through the state the Projection Life
records at the Retirement Date: a lump contribution, a bonus or a vesting in the month before it.

## Carried here from earlier slices

- Slice 3 (`s3-carried.md`) left no skipped placeholder for slice 6. Its AR-4 note asked slice 6 to test base
  salary, bonus and grants through the month tables. That is done: REQ-MC-3.5, 3.8 and 3.9 above are read
  through `RunTables.baseSalary`, `bonus` and the grants. REQ-MC-3.12 spouse income is slice 8's.
- Slice 2 (`s2-carried.md`) listed `FutureTables.build` with no placeholder. Slice 6's tests cover the parts
  slice 6 reads, on hand-built Futures: cumulative inflation (indexed contributions, the allowance), the stock
  index (grant vesting), and the per-year rules values (deferral, catch-up and HSA limits, the wage base).
  Slice 6 does not read `cpiAtJanuary`, `wageIndexAtJanuary` or `colaByYear` (`WorkingLife` computes its own
  wage growth), so they are carried on to slice 8, whose Social Security in the retirement month first reads them.

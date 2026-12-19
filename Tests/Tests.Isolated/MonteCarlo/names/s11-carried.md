# Slice 11: placeholders carried to a later slice

Each stays as named (the contract), marked `[<Fact(Skip = "carried to slice N: ...")>]`. Slice N's test writer
un-skips and writes it. The FI test's orchestration hands every Life to an `ILifeRunner`; these names claim what the
real runner and Retirement Life (slice 10, `LifeRunner.fs`, `RetirementLife.fs`) do with a request, which a stand-in
Life cannot show.

| Name | File | Slice | Why |
|---|---|---|---|
| `REQ-MC-12.2 no two (Assumption Set, correlation value) pairs share Futures or Projection Lives: the two correlation values' Futures differ, and each set's Lives are simulated under that set's assumptions` | FiTestOrchestration.fs | 10 | The Futures are generated, and Lives simulated, by the real Life runner from the request's scope. |
| `REQ-MC-12.7 a replay's month at the candidate lives the history of the replay start month, and each later month the next month of history` | Replays.fs | 10 | The runner builds the replay Future from the request (start month, candidate). |
| `REQ-MC-12.7 a replay whose history ends before the Horizon lives as many months as history holds` | Replays.fs | 10 | How long a replay Life lives is the Retirement Life's. |
| `REQ-MC-12.7 a replay whose history runs past the Horizon stops at the Horizon` | Replays.fs | 10 | Same. |
| `REQ-MC-12.7 a replay's recorded Life continues past the window's end until history runs out or the Horizon, whichever comes first` | Replays.fs | 10 | Same. (The orchestration asks for the records Life with `stopAtWindowEnd = false`.) |
| `REQ-MC-12.7 the same replay judged under two Assumption Sets with different expected inflation gets, under each, the Funded Ratio computed at that set's expected inflation` | Replays.fs | 10 | The Funded Ratio is the Retirement Life's (the Funded Ratio of spec section 1). |

## Written here, carried from earlier slices

- `REQ-MC-3.22 the configured number of Lives is the number of Lives in each Future set` (HouseholdConfiguration.fs, from
  `s3-carried.md`): written and passing.
- `REQ-MC-7.3 the FI test counts payable benefits, so a Life that passes on scheduled benefits but not on payable ones
  fails` (SocialSecurity.fs, from `s5-carried.md`): written with stand-in Lives, the payable/scheduled distinction
  carried by the request's variant (the main search versus the scheduled-Social-Security sensitivity); passing. That
  the Life pays payable benefits under the main search is slice 10's.

## Not written here: the run-time estimate (review CR-3)

No requirement covers the run-time estimate (`Estimate.searchedVariantCount`, `Estimate.project`, the 10-hour warning,
and `FiTest.estimateSample`), and `Tests/README.md` requires every test name to start with the requirement it verifies.
By the build lead's ruling it is tested as part of the CLI slice, slice 14, where the `estimate` command that uses it
is built: what the sample asks of the Life runner (the middle candidate, Baseline only, first-correlation validation
scans and replays, one thread), the variant count (four sets, the spouse's income and one alternate set give 8;
without the spouse's income, 7), and `project`'s arithmetic on either side of 10 hours.

**Withdrawn (slice 14 ruling 1, 2026-12-19):** the run-time estimate carried above to slice 14 is withdrawn. No
requirement covers it, so it is not a tested feature; the CLI's `estimate` is an operator aid that writes nothing.
No test is written for it (recorded also in s14-name-review.md).

# Slice 6 — fresh review (CodeReviewer, then ArchReviewer)

Diff: `git diff origin/montecarlo-build...origin/montecarlo-build-s6-names` (3880079). Gate 0: `Checks/run-all.sh`
14 pass, 1 skip (traceability, off main); `dotnet build SonOfLeo.slnx -m:2` 0 warnings, 0 errors. Slice tests:
86 pass, 8 skipped (carried to slice 10), 6 fail. All six failures were already known and ruled
(`s6-failures.md` as-of-year allowance; the five step-9 placeholders in `s6-step9-concerns.md`), so they are not
reported again here.

REQ-MC-6.3 / 6.4 (one Life's state leaking into another): **none found.** Every per-Life field is in
`LifeState.values`. `ProjectionLife.run` makes a fresh state per Life (`InitialState.create`, ProjectionLife.fs:219).
Each snapshot is an `Array.copy`. `ofSnapshot` copies and `resetFrom` blits the whole array. `Context`, `RunTables`,
`FutureTables` and `ctx.grants` are only read. `sell` copies the holdings it is given. The diff adds no module-level
mutable, cache or lazy value. Numerics: the only powers go through `DeterministicMath`.

## Code review

**CR-1 — blocker — Src/Business.FinancialServices.MonteCarlo/InitialState.fs:214-232**
Problem: the annual employer contribution earned in the year before the as-of year is never paid. REQ-MC-3.6 pays it
"in the configured month of the next year", which is the as-of year. `InitialState.create` never sets
`employerContributionOwed`, so when the as-of month is on or before the paid month that payment is dropped. A probe
used the quiet exemplar as of 15 Feb 2026, with one 4% band and the paid month March. It showed March 2026 paying 0;
the first payment is March 2027 (2026's 4,800). The exemplar's as-of date is 15 December, so no test can see this.
A real Run made from January to the paid month loses a whole year's contribution.
Fix: in `create`, when `annualEmployerContribution` is `Some a` and the as-of month is on or before
`paidMonth a (asOfYear − 1)`, set the amount owed to `AnnualEmployerContribution.forYear a … (asOfYear − 1)` and its
month. Add a test using `householdOn (LocalDate(2026, 2, 15))`: March 2026 pays 4% of 2025's base salary.

**CR-2 — should-fix — Tests/Tests.Isolated/MonteCarlo/BrokerageSale.fs (whole file)**
Problem: the REQ-MC-2.9 holding-period tests use only hand-built `Lot` lists passed to `sell`. Nothing tests the code
that is actually hard: the lot ring in `LifeState` (13 entries keyed modulo 13, `addShares` rescaling,
`mergeLotsThrough`), how `InitialState.placeStartLine` maps Start State lots onto the ring, and how `sellFromState`
reads and writes the ring. Code reading and a probe found no bug, but a mistake there would pass every test.
Fix: add tests through `WorkingLife.step` with a Portfolio Lump Sum and a rising Future:
(a) shares bought in month M are short-term in a sale in M+11 and long-term in M+12;
(b) a Start State line whose lots turn long-term 13 months after the as-of month keeps its date;
(c) two sales in different months consume the oldest shares once.

**CR-3 — should-fix — Src/Business.FinancialServices.MonteCarlo/WorkingLife.fs:158, InitialState.fs:157**
Problem: the HSA "limit less employer" amount is indexed by the inflation of each month. Within a year the employer
part and the employee part then change from month to month. REQ-MC-3.7 says "the employer amount and the rest each
paid in twelve equal monthly parts". The year's total is still the limit. Every HSA test uses a flat Future, so none
can catch this.
Fix: index the employer amount once per year: to January 1 of the year, or to the as-of date in the as-of year. Add
an HSA test with inflation that asserts equal parts across one year.

**CR-4 — should-fix — Tests/Tests.Isolated/MonteCarlo/ProjectionLife.fs:186**
Problem: the name promises "the configured record followed by a figure for each completed year". The test asserts only
2026, 2027 and `wagesSoFar`. Nothing checks that the configured years before the as-of year come through.
`LS.earnings` returns NaN before the as-of year, so the state cannot show them.
Fix: assert the configured years wherever the recorded record exposes them. If the record does not carry them,
narrow the name to what is recorded.

**CR-5 — note — ProjectionLife.fs:196; WorkingLife.fs:99; Deferrals.fs:55**
Problem: the new error cases `WorkingLifeFutureTooShort` and `WorkingLifeRulesValueUnsettled` have no sad-path test.
Fix: add one test each that matches the typed case.

**CR-6 — note — Tests/Tests.Isolated/MonteCarlo/ProjectionLife.fs:87**
Problem: the record's `availableFunds`, `countableWealth` and `cumulativeInflation` arrays are checked only for
length. Their values (`ProjectionLife.availableFunds`, including the Roth contribution-basis-only rule) are not
asserted in this slice. Slice 10 rescales from them.
Fix: assert one hand-worked value of each, or name the slice-10 test that will.

**CR-7 — note — InitialState.fs:166-168 vs WorkingLife.fs:133**
Problem: the Roth catch-up test's prior-year wages are built two different ways.
- For the as-of year: base salary plus bonus, gross (no vesting proceeds, HSA not subtracted).
- For every later year: `ficaWagesSoFar` (vesting included, payroll HSA subtracted).
The test at WorkingLife.fs:541 fixes the as-of-year rule, which the spec does not state.
Fix: get a ruling. Either state the as-of-year rule in REQ-MC-3.6, or use one wage definition for both.

**CR-8 — note — spec gaps the code settles silently**
- (a) The bonus deferral earns no match (Deferrals.fs, `salaryDeferred`; asserted at WorkingLife.fs:362). REQ-MC-3.6
  says "computed on the deferrals actually made" and does not exclude the bonus deferral.
- (b) When the catch-up must be Roth and the plan has no Roth account, the catch-up is not made (Deferrals.fs:176).
  This is neither specified nor tested.
- (c) A working-life Portfolio Lump Sum sells from every asset class, least gain first (`sellFromState month None`,
  WorkingLife.fs:229). REQ-MC-2.9 orders holdings within "the asset class a sale reduces".
- (d) The payroll contributions of an HSA held by the spouse are subtracted from the primary Person's wages
  (WorkingLife.fs:189-194, `wagesSoFar`, `ficaWagesSoFar`).
Fix: get a ruling on each, then a test or a spec sentence.

## Architecture review

**AR-1 — should-fix — Src/Business.FinancialServices.MonteCarlo/LifeState.fs:268; WorkingLife.fs:137**
Problem: two doc comments cite requirement ids ("as REQ-MC-7.10 counts them", "in REQ-MC-7.1's order"). REQ
annotations in source were retired (`CompoundedLearnings/articles/architecture/no-req-annotations-in-source.md`).
These are the only two in the MonteCarlo project.
Fix: say what the comment means without the id.

**AR-2 — note — Src/Business.FinancialServices.MonteCarlo/Deferrals.fs:66**
Problem: `Deferrals.sequence` is a general fold over `Result`. It sits in the deferral-limits module and is public;
`InitialState` and `WorkingLife` call it for HSA parts. It copies `App.Utility.Result.convertListOfResultsToResultsList`,
which only fits `IAppError`.
Fix: make the App.Utility helper generic over the error type and use it. Otherwise move this one next to
`MonteCarloError`.

**AR-3 — note — InitialState.fs:24-56; LifeState.fs (`Layout.positionSlot`)**
Problem: the Run-wide working-life `Context` is declared in `InitialState`, while `WorkingLife` and `ProjectionLife`
own the behaviour that uses it. There are also two functions named `positionSlot`: one over `RunTables` in `LifeState`,
one over `Context` in `InitialState`.
Fix: consider a small module for the context, and give one of the two lookups a distinct name.

**AR-4 — note — Architecture/MonteCarlo/design.md §3.4 vs LifeState.fs:9-11**
Problem: the design describes the lot ring as "one aggregated long-term fraction plus twelve monthly fractions". The
code uses thirteen, because a Start State line without lots turns long-term up to 13 months after the as-of month.
The code's comment explains this; the design does not.
Fix: update §3.4.

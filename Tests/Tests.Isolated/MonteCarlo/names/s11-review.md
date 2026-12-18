# Slice 11: fresh-reader review (CodeReviewer, then ArchReviewer)

Diff: `git diff origin/montecarlo-build...HEAD` on `montecarlo-build-s11-names`. Gate 0: `Checks/run-all.sh` 14
passed, 0 failed, 1 skipped; `dotnet build SonOfLeo.slnx -m:2` 0 warnings, 0 errors; MonteCarlo tests 524 passed, 31
skipped, 1 failed. The failure is the replay-qualification test already ruled in `s11-failures.md`, so it is not
reported again here.

## What was checked and found right

- **Grid search.** `GridSearch.ofDecisions` gives the amount just above the highest failing grid amount: None when the
  ceiling fails, and the first amount when nothing fails. It lists every failing amount above the lowest passing one.
  `Grid.amounts` always includes the ceiling. Every grid point is decided, with none skipped.
- **Early decisions.** `PassRule.decide` returns Passes or Fails only when the remaining Lives cannot change the
  answer, and it always decides at n = N. The thresholds are ⌊rN⌋ and ⌈sN⌉, computed in decimal. Scans run Lives in
  ascending n, so the result and `livesSimulated` do not depend on scheduling.
- **Larger of the two correlations.** `Requirement.combine` takes the larger of the two, and a None under either
  makes the candidate unreachable. Both correlations use the first correlation's Projected Split.
- **Projected Split and percentile Life.** Rank is ⌈pN/100⌉ with a minimum of 1, and ties go to the lowest n.
  Wealth is deflated by each Life's own inflation. The split uses validation Lives under the first correlation, and
  locked funds are clamped at zero. When locked funds are zero, one search runs. When the split is zero, the pairs
  are wholly available.
- **Test shares.** SE = √(p(1−p)/N). A share fails when it misses its threshold by more than 2 SE under either
  correlation. Measurement covers validation and test, both correlations, at each Requirement.
- **Household path.** It uses the deciding set's test Lives under the first correlation, deflated by each Life's own
  inflation. A Life crosses at the first candidate that it meets. The share crossed is counted over all N.
- **Position check.** It uses Start State holdings with no growth, and `Availability.classify` with each owner's age
  at the candidate. The Roth employer plan's basis counts as available after the policy's rollover.
- **Present-position test.** It runs only for main groups, under both correlations, on validation and test, with
  `Unrescaled` Lives. Its replays start from the median Life's own state.
- **Approximation check.** It retires the 10th, 50th and 90th percentile Lives of the deciding set's test Lives under
  the first correlation, `Unrescaled`, on their own Future.
- **Sensitivities.** Scheduled Social Security and spouse income reuse the deciding set's Projection Lives. Alternate
  rules and parameter uncertainty each have their own group, Projection Lives and split. None of them feeds the curve.
- **Determinism (REQ-MC-6.4), by reading.**
  - Every Life's result goes to its own preallocated slot, and every reduction runs single-threaded afterwards.
  - The replay table is complete before any scan starts.
  - The failure keys are unique and totally ordered. Within a point, Lives below the least failing key form a prefix
    in ascending n that does not depend on scheduling. So the Life the Run names does not depend on thread count or
    task order.
  - None of this is shown by a test (CR-2).

## Findings

| Id | Severity | File:line | Problem | Fix |
|---|---|---|---|---|
| CR-1 | should-fix | `Src/Business.FinancialServices.MonteCarlo/PassRule.fs:23`; tests `Search.fs` (`passRuleRun`, `measuredRun`, `boundaryRun`) | No test shows that the early count-based decision matches a full evaluation. Every scan test puts its bankrupt or stressed Lives at the lowest n, so any decision is already certain when it is taken. A rule that stops passing once the counts meet the thresholds, ignoring the remaining Lives (`bankrupt <= maxBankrupt && stressFree >= minStressFree`), passes every test. So does a rule that drops the `stressFree + remaining < minStressFree` early fail. | Add scan tests with the deciding Lives at the highest n. For example: Lives 900–1,000 bankrupt (101) fails, 901–1,000 (100) passes, and one Stress-free Life short at n = 1,000 fails. Assert the verdict and `livesSimulated`. Add a direct table test of `PassRule.decide` at its boundaries. |
| CR-2 | should-fix | `FiTest.fs:184-270` (`FailureFloor`, `attempt`), `FiTest.fs:335-341` (`ProjectionRecordMissingCandidate`); tests: none | The Run's failure path has no test: the least-keyed failure named, an exception wrapped as `LifeFailedUnexpectedly`, and a Projection record missing a candidate. Every test runs at parallelism 2 with `LongestFirst`. None compares a Run at 1 thread, several threads and a `Shuffled` order (design §6, AR-14). The build plan's slice-11 "Creates" lists "parallelism and task order as parameters; the lowest-indexed failure named". | Add a stub that returns `Error` at two chosen Lives in different tasks and throws at a third. Assert the same error is named at parallelism 1, 8, and `Shuffled` with two seeds. Assert that a passing Run's `FiTestResult` is structurally equal across those settings. Add a test where a Projection record omits a candidate. |
| CR-3 | should-fix | `Src/Business.FinancialServices.MonteCarlo/Estimate.fs:15-35`; `FiTest.fs:920-936` (`prepareEstimateSample`) | The run-time estimate has no test at all: `searchedVariantCount`, `project`, the 10-hour warning, and what the sample runs (the middle candidate, Baseline only, first-correlation validation scans and replays, on one thread). | Test `searchedVariantCount` on invented inputs: four sets, spouse income, one alternate set gives 8; without spouse income, 7. Test `project`'s arithmetic on an invented sample and seconds, with `exceedsWarning` either side of 10 h. Through the stub, assert the requests the sample makes. |
| CR-4 | note | `Estimate.fs:25-29` | `secondsPerLife` averages replay-table Lives, which stop at the window's end (`stopAtWindowEnd = true`), together with full-length scan Lives. That average then prices the 8N full-length measurement Lives. The 8N also assumes two searches, but the sampled middle candidate may have one (locked funds zero). The estimate is biased low and high respectively. It is an estimate only, so this is noted for slice 14's measured check. | Time replay and scan Lives separately, or document the bias. Scale measurement by `searches split` at the sampled candidate. |
| CR-5 | note | `GridSearch.fs:26-30` (`requirement`) | `GridSearch.requirement` is unused anywhere: FiTest calls only `ofDecisions`. It is also untested. It is vestigial (ArchReviewer check 9/10). | Delete it, or test it if a caller is planned. |
| CR-6 | note | `PositionCheck.fs:26-27, 40-41`; `PathAndPosition.fs:132-173` | The position check applies its own copy of "available after the policy's rollover". Slice 10's Life will need the same rule at the Retirement Date, and the two can drift. The exemplar always rolls, so nothing tests the check with `rollRothEmployerPlanAtRetirement = false` (the Roth 401k basis then locked). Nothing tests a candidate before the year the primary turns 55 (the 401k locked). | Share one helper with slice 10's rollover. Add the two variant tests. |
| CR-7 | note | `FiTest.fs:784-790` (`presentPositionPhase` verdict) | The present-position test-set verdict uses the strict REQ-MC-12.2 rule (`passesCounts`), not REQ-MC-12.6's two-standard-error rule. This is consistent with REQ-MC-12.10 ("passes or fails by REQ-MC-12.2 … on the validation and test sets"), but a strict test-set rule fails about half the time by noise, which REQ-MC-12.6 exists to prevent. | Ask for a ruling. If kept, slice 13's report should say which rule the present-position test-set verdict uses. |
| AR-1 | note | `MonteCarloError.fs` (`LifeFailedUnexpectedly of string * string`) | Design §6 names the wrapped exception `MonteCarloError.UnexpectedFailure` with the Life's index. The Src carries a prose description and `ex.Message` instead. This is harmless, but the design and code disagree. | Align the name and payload, or amend design §6. |

ArchReviewer verdict: **CONDITIONAL**. There is no structural finding: the layering is right, the compile order is
right (new files after `Hsa.fs`, `Estimate` after `FiTest`), there is nothing in SonOfLeo's domain, no REQ annotations
in Src, and no waived ids in tests. Household figures are exemplar or invented only.

## Disposition (fixer, 2026-12-18)

| Id | Disposition |
|---|---|
| s11-failures (replay qualification) | Fixed in Src. `Replay.qualifies` now takes the Horizon and the candidate and asks for the candidate's window, cut short at the Horizon. `FiTest` keeps the qualifying start months per candidate (`Context.replayStarts`, `GroupResult.qualifyingReplayStarts`, both by candidate index), and the replay table, the replays at each Requirement, the retire-now replays and the Lives count read them per candidate. The failing 12.7 test passes. The clarification is written into REQ-MC-12.7, with REQ-MC-12.6 (each test share's own standard error) and REQ-MC-14.1 (no median Years Short, rather than zero, when no Life is bankrupt). All three are logged in `spec-edits.md` (S11-1 to 3). S11-1 is flagged in `flags.md`. Design I-16 is updated. |
| CR-1 | Fixed with tests. `Search.fs` has four scan tests with the deciding Lives at the highest n (101 bankrupt last fails at 1,000; 100 bankrupt last passes at 900; 749 Stress-free with the shortfall last fails at 1,000; 251 not Stress-free first fails at 251). Each asserts the verdict and `livesSimulated` under both correlations. A 12-case table test of `PassRule.decide` at its boundaries is also added. Both review mutations are seen to fail (`s11-seen-to-fail.md`). |
| CR-2 | Fixed with tests, citing REQ-MC-6.4, in `FiTestOrchestration.fs`. (1) A Run with every phase (retire-now, two sets, an alternate rules set, the spouse's income, replays) gives a structurally equal `FiTestResult` at 1 thread, 8 threads and `Shuffled` 11 and 29. (2) Errors at two Lives in different tasks, plus a throw at a third, name the lowest-indexed Life's error under all four schedules. (3) With that error removed, the thrown Life is named as `LifeFailedUnexpectedly` with its description and the exception message. A floor that keeps the first failure, not the least, fails (2) and (3). Not added: a Projection record missing a candidate. No requirement claims it and the rulings do not ask for it. It guards the slice 10 runner's contract, which slice 10 or 14 can test with the real runner. |
| CR-3 | Not tested here. No requirement covers the estimate and `Tests/README.md` requires REQ-led names, so by the ruling it is tested with the CLI in slice 14. This is noted in `s11-carried.md`. |
| CR-4 | Fixed in Src. `FiTest.estimateSample` (replacing `prepareEstimateSample`) takes the caller's timer and times the replay table and the scans apart. It reports the sampled candidate's number of searches (1 when the Projected Split's locked funds are zero) and its qualifying replay starts. `Estimate.project` prices scan and measurement Lives at the scan cost and replay-table Lives at the replay cost. It scales measurement by the sampled number of searches (4N Lives and the record replays per search). |
| CR-5 | Fixed. `GridSearch.requirement` is removed. |
| CR-6 | Fixed. The rollover rule moved to `Availability.rolledIntoRothIraAtRetirement` and `Availability.classifyAfterRollover`, where slice 10's Life can call it: from the Retirement Date a rolled Roth employer plan is judged as a Roth IRA. `PositionCheck` uses it. Two REQ-MC-12.9 tests are added: the rollover off (the Roth 401k basis locked: 972,700 available at 2030-07) and a candidate before the year the primary turns 55 (the 401k locked at 2029-12, available at 2030-01). |
| CR-7 | Kept as built, by the ruling. The present-position test-set verdict uses the strict REQ-MC-12.2 rule. REQ-MC-12.10 says the candidate "passes or fails by REQ-MC-12.2 … on the validation and test sets". The two-standard-error allowance belongs to REQ-MC-12.6 and covers shares at a Requirement. Slice 13's report should say which rule the retire-now test-set verdict uses. |
| AR-1 | Fixed in the design. §6 now names `MonteCarloError.LifeFailedUnexpectedly`, which carries the Life's description (scope, Future set or replay start month, n, candidate, pair) and the exception's message. |

# Speed pass: the Retirement Life month, faster with every bit unchanged

Branch `montecarlo-build-speed`, off `montecarlo-build` @966bb2a (slice 9 merged). Every change here gives the same
bits as the base: no warm start, no change to the plan's start or stopping rule, no approximation, no float operation
reordered inside a computation that feeds a result.

## 1. Method

**Benchmark** (scratch, not committed: `/tmp/speedbench`, built against the worktree; `/tmp/speedbench-base`, built
against an untouched copy of 966bb2a). It builds the exemplar household with the embedded rules data and the first
Assumption Set (lognormal, correlation −0.3, Validation stream). For each of N Futures it lives the working months with
`WorkingLife.step` up to a Retirement Date (untimed), then, timed, a Retirement-Life-like sequence to the Horizon
(2070-06), bankruptcy, or a plan that does not converge:

- the Retirement Date's month: growth, the Roth employer plan's rollover, the bucket arrangement, `AnnualPlan.make`,
  `MonthSequence.afterGrowth`;
- each January: growth, `AnnualPlan.make`, `afterGrowth`;
- every other month: `MonthSequence.month`.

This stands in for slice 10's driver, which does not exist yet.

**Hash check.** Two hashes per run, at Retirement Dates 2028-01, 2031-01, 2033-07 and 2036-06 (60 Lives each):
- *fast*: the bits of every plan's planned withdrawal, tax estimate, expected credit, bracket fill and iteration
  count, the final state, and the end month;
- *deep*: a reflection hash over the bits of every value the Life produces: every plan (all fields), every real
  month's MonthOutcome and TaxState, and the final state. The one field left out is a brokerage Sale's `holdings`, an
  echo of the after-sale holdings that the state holds itself. `sellFromState` no longer fills it, and no caller reads
  it.

Base hashes:

| Retirement Date | fast | deep |
|---|---|---|
| 2028-01 | d171f79dd1146307 | 3b4770b56dec6a75 |
| 2031-01 | 35b8b69afbfd6a4d | f39e181a51b73b54 |
| 2033-07 | b404ba08b98ad16c | 4859a8073d233ff5 |
| 2036-06 | 37eaa7cc0916877a | 833d039fcf12e452 |

After every step all eight were identical. The parallel mode (80 Lives at 2031-01 on 1 and 4 threads) also gave the
same combined hash for the base and the head (`3f7f4042b15acf1a`).

**Timing.** Release build, .NET 10, workstation GC, on this shared 4-core container. Another agent was building at the
same time, so the noise was about ±15%. Each run is 40 Lives at 2031-01 for 5 rounds. Round 1 (JIT warm-up) is
dropped, and I report the median over rounds 2–5 of 2–3 runs.
- **"ms per Life"** counts only the Lives whose plans all converged, which live to the Horizon or to bankruptcy. That
  is the cost of a real Life.
- **Allocation** is averaged over all 40 Lives, including those cut short.

**Permanent guard.** `Tests/Tests.Isolated/MonteCarlo/LifeExactness.fs` (about 3 s) lives three exemplar Lives the
same way, one at a time and then in parallel in reverse order. It hashes the bits of everything they produce and
compares that with `0xA33B293CB9C99E9D`, recorded on 966bb2a. Seen to fail: `names/speed-seen-to-fail.md`.

## 2. Finding outside the speed pass: plans that do not converge

On the exemplar, many Lives in this sequence hit `PlanDidNotConverge` (100 passes) in some year. Of 60 Lives:
- 32 at 2028-01;
- 26 at 2031-01;
- 27 at 2033-07;
- 9 at 2036-06.

The failing years are typically marketplace years (2032–2040). In a Run this would fail the Run. This is the same
self-reference recorded in `s9-failures.md` (a projected unplanned amount counted against its own room). It is slice 9's
behaviour, unchanged here, and it needs a ruling or fix before slice 10's Run can complete on the exemplar. Each failed
Life costs 100 projections of its year. The benchmark ends such a Life at the error and leaves it out of the ms-per-Life
figure.

## 3. Results by step

| Step | Commit | ms per Life (median) | µs per projected month | Allocation per Life | Hashes |
|---|---|---|---|---|---|
| Base | 966bb2a | **65** (64.1–67.9) | 18.3 | 63.8 MB | recorded |
| 1. Prototypes P1–P5 | b983796 | 38.1 | 10.6 | 33.6 MB | identical |
| 2. Per-Run/per-Life precompute, lighter funding | 76a0013, c6ce53c | **21** (20.0–21.7) | 5.6 | 19.9 MB | identical |

The last pair of back-to-back runs, base then head, gave 65.0 / 21.7 and 67.9 / 20.7 ms: **3.1–3.3× faster**.

**Step 1** (re-applied by hand to slice 9's AnnualPlan):
- `BrokerageSale.sellFromState` sells on the state's own values. It uses the same arithmetic in the same order: an
  insertion sort by (gain fraction, position), and consumption from the oldest lot.
- A Life keeps its Social Security payments by month, and the payable fraction by year, in `Retirement.socialSecurityMemo`.
  The memo is used only while the rules values read are the Life's own; it checks this by reference.
- A plan's projection keeps each projected month's two `PersonHealthcare` for its iterations
  (`Retirement.healthcareMemo`, made per plan).
- The tax-deferred and Roth orders compare field by field instead of through generic tuples.

**Step 2:**
- The Context holds values read once for the Run:
  - each account's facts (`ProjectionLife.accountFacts` now reads them);
  - each owner's 59½ month;
  - the rule-of-55 year;
  - the tax-deferred and HSA accounts;
  - the Roth conversion years (kept as a Result, so an error still surfaces in the funding);
  - the primary Person's 59½ and 65 months;
  - the tax-deferred and Roth accounts in their orders' kind-and-owner keys.

  The orders now sort by balance only within a kind and owner, which gives the same order as the full sort.
- A Life keeps each Person's PIA chain by year (`SocialSecurity.PiaChain`, the same increases in the same order) and the
  Floor's lines by month.
- `AssetClassReduction` uses arrays instead of a `Map`.

Public signatures are unchanged. The changes add record fields (`Retirement`, `Context`), which only their own
`prepare` functions construct, plus `SocialSecurity.scheduledBenefitFrom` and `PiaChain`, and
`TaxDeferredOrder.byLargerBalance` and `byBalanceWithinKindAndOwner`.

**Step 3 (array-based projection month step): not done.** After step 2, a projected month costs about 5.6 µs. Its time
is split as follows:
- funding: about 55%;
- outflows and income: about 25%;
- the TaxState record, growth and the December steps: the rest.

The remaining gain (the investigation's estimate is 1–1.5 µs per month, 3–5 ms per Life) needs a second, imperative
implementation of the month's funding and tax recording for the projection. It would have to match the Life's own month
bit for bit, and it would sit in the modules slice 10 is changing now. I judged it not worth taking on in this pass:
- two implementations of the same rules can drift apart;
- the merge with slice 10 is a risk.

If the run time below is still too long, it is the next lever. Take it after slice 10 lands, under LifeExactness's guard.

## 4. Full-Run estimate (design §12.2's configuration, 8 cores)

Design §12.3 counts ≈ 334 M forty-year-equivalent Lives. The benchmark Life runs from 2031-01 to 2070-06, 39.5 years,
so the cost per forty-year equivalent is ms × 40 / 39.5.

| | ms per 40-yr Life | core-hours = 334e6 × ms / 3.6e6 | hours on 8 cores (ideal) | at 4-thread efficiency measured here |
|---|---|---|---|---|
| Base | 65 × 1.013 = 65.8 | 6,105 | **763 h** | 763 / 0.62 ≈ 1,230 h |
| Step 1 | 38.1 × 1.013 = 38.6 | 3,581 | 448 h | ≈ 720 h |
| Step 2 (head) | 21 × 1.013 = 21.3 | 1,976 | **247 h** | ≈ 400 h |
| Design assumption | 1.0 | 93 | 11.6 h | |

**Parallel efficiency.** On 4 threads the head lived 80 Lives at 6.0–6.5 ms of wall time per Life, against 14.8–15.5
single-threaded, an efficiency of about 0.6. Server GC (`DOTNET_gcServer=1`) gave 5.8–6.0 ms. The machine was shared, so
this efficiency is a lower bound. A Run host should set `<ServerGarbageCollection>true</ServerGarbageCollection>`; that
is not done here, because the Run host is slice 10's.

**Verdict.** The estimate is still about 20× the design's 1 ms per Life, and 25–40× its 10-hour threshold (§12.4).
Exact speedups cannot close that gap. The plan's iteration count is the main multiplier: a mean of 6.2 passes, up to
100 in the non-converging years above. The escalation the earlier investigation recommended stands:
- the configuration (§12.4);
- the non-convergence (§2);
- whether the plan solver may change (REQ-MC-9.2).

## 5. Verification

- Isolated: 1,558 passed, 21 skipped, 0 failed (the base had 1,557 / 21 / 0; the new test is LifeExactness).
- Integrated: 1,872 passed, 1 skipped, 0 failed.
- `Checks/run-all.sh`: 15 passed, 1 skipped (traceability, enforced on main).
- `dotnet build SonOfLeo.slnx -m:2`: 0 warnings, 0 errors.
- No test's expectations were edited.

## 6. After the credit-cliff ruling (branch `montecarlo-build-cliff`, 2026-12-19)

The plan now holds the expected credit at zero once it comes out zero after a positive pass (REQ-MC-9.2 *Solving*,
`spec-edits.md` CL-1). The same benchmark, built against c7e212e (before) and the branch (after), 60 Lives each:

| Retirement Date | Not converged, before | Not converged, after |
|---|---|---|
| 2028-01 | 32 | 4 |
| 2031-01 | 26 | 0 |

The four left at 2028-01 are not the credit cliff:
- Three fail in 2039 with the credit already held at zero. Their tax estimate and ACA income are steady to cents (e.g.
  10,830.0–10,830.5 and about 113,326, above the cap of 106,320), but the planned withdrawal cycles without settling over
  passes 89–100: 80,104–80,821; 88,784–89,927; 71,809–72,267.
- One fails in 2068 with no ACA cap and no credit. The planned withdrawal alternates 137,760.5–137,766.7 and the tax
  estimate 30,185.6–30,189.3, pass by pass: a period-2 swing of about $5, above the $1 test.

Timing (`speedbench-time.sh`, 40 Lives at 2031-01, 2 runs × rounds 2–5, machine shared): before, 22.0 ms per converged
Life (16.2 ms over all Lives, the failing ones cut short); after, **24.0 ms per Life**, all 40 converged. The Lives that
used to fail now live to the Horizon, and allocation is 27.4 MB per Life. The figures in §4 scale by about 24/21.

LifeExactness re-recorded (`0x0E8973D549EC368F`). Life 6's 2037 and 2038 plans each pass once through a zero credit,
on a pass the damped pace started (2037 pass 4, 2038 pass 8). Before the ruling, both converged back to a positive
credit: 44,280 and 48,797. Under the ruling, both now plan the year without it, with planned withdrawals of 67,382 and
67,202 (previously 36,797 and 59,019). The hold is triggered by any zero after a positive credit, including one on a
transient pass, not only by a true back-and-forth. See `names/cliff-seen-to-fail.md`.

## 7. Round 2: the hold narrowed, and the plans that still did not converge (2026-12-19)

**The hold narrowed** (REQ-MC-9.2 *Solving*, `spec-edits.md` CL-2). The credit is now held at zero only when it comes
out zero after a positive pass for the second time (positive, zero, positive, zero). A single zero pass that the
iteration leaves again is not held. With this change, 32 of 60 Lives at 2028-01 and 28 of 60 at 2031-01 give different
bits from round 1, because their plans no longer drop a credit on a transient pass. Non-convergence is unchanged:
4 at 2028-01, 0 at 2031-01.

LifeExactness does not return to `0xA33B293CB9C99E9D`. Life 6's 2037 plan is a real flip-flop:
- the expected credit is 42,876 on pass 3, 0 on pass 4, 42,876 on pass 5 and 0 on pass 6;
- the ACA income is 102,408, 105,032, 101,115 and 104,600 on those passes, about the cap.

The plan is held from pass 6. Before any hold, the damped iteration went on to a fixed point with the credit (44,280).
The constant was re-recorded as `0x3F6C86AF2B5EEBBE` (`names/cliff-seen-to-fail.md`).

**The four plans left at 2028-01** (benchmark Lives 14, 38, 56 in 2039, Life 48 in 2068). Traced pass by pass, with
the solver's inputs and the values `next` solves from each projection:

- *Lives 14, 38, 56, 2039: the cap binds in the 59½–65 band, and the swing is carried by the previous plan.*
  - Each Life's credit is held at zero (its second drop is on pass 8). Its outflows need is far above the room
    (147,668 against a planned withdrawal of about 80,000 for Life 14). So the planned withdrawal is the withdrawal at
    the cap: `drawn + (cap − ACA income)`. That equals the cap less the year's ACA income other than tax-deferred draws.
  - The projected ACA income is pinned above the cap, whatever the planned withdrawal:
    - Life 14: 113,326 against a cap of 106,320;
    - Life 38: 114,556 against 111,200;
    - Life 56: 113,063 against 102,120.

    A month's unplanned tax-deferred draw makes up whatever the planned part leaves. So the withdrawal the step solves
    turns on how the projected months split their draws. Those months read their room from the previous plan's
    still-planned income (`acaStillPlanned`, `acaCap`).
  - The step is therefore a map of the last two passes. Its swing neither grows nor decays, a slow rotation of 8–10
    passes:
    - Life 14: 80,080–81,131;
    - Life 38: 88,120–90,323;
    - Life 56: 71,903–72,207.

    The tax estimate is steady to cents. The pace damps only along a steady ratio (Aitken) or a sharp alternation
    (midpoint), and here the ratio of successive steps wanders between those cases, so the pace mostly leaves the
    step's own value.
- *Life 48, 2068: the bracket fill from 65 swings with the tax estimate.* There is no ACA cap and no credit. The fill
  depends on the year's income without tax-deferred draws, which includes the brokerage gains sold to pay the tax
  instalments. A higher tax estimate means more sales and gains, and so less fill. The withdrawal and the tax estimate
  alternate together, with a ratio of about −0.97 per pass. The pace's midpoint moves only the withdrawal, every third
  pass, and leaves the tax estimate's alternation alone. By pass 100 the swing is still about $5 (137,761–137,766;
  30,185.8–30,188.7).

Each is a numeric overshoot, not a rule that makes W jump. Relaxing the iteration converges every one of them on a
point where the undamped step moves nothing by $1:

| Life, year | Converged on pass | Planned withdrawal | Tax estimate |
|---|---|---|---|
| 14, 2039 | 79 | 80,388.78 | 10,830.17 |
| 38, 2039 | 79 | 89,202.39 | 10,708.72 |
| 56, 2039 | 74 | 72,028.96 | 11,036.43 |
| 48, 2068 | 70 | 137,764.02 | 30,186.88 |

So case (a) applies, and no rule is responsible.

**The fix** (`AnnualPlan.solvePaced`, `relaxedFrom = 64`). A plan not converged after 64 passes is relaxed: each later
pass starts halfway between the last pass's start and its step, in both the planned withdrawal and the tax estimate.
The credit is not relaxed, and its hold is unchanged.
- A plan is still accepted only on a pass whose undamped step moves none of the three values by $1 or more.
- The 100-pass limit is unchanged.
- In the benchmark, the most passes any plan took to converge on the pace alone is 63, at 2028-01 (`solve` keeps no
  relaxation). So every plan that converged before is unchanged: per-Life fast and deep hashes are identical for all
  236 converged Lives at the four Retirement Dates, and LifeExactness keeps its constant.
- A plan that would converge on the pace alone after pass 64 would now converge on the relaxed path to a different
  point within $1. None occurs in the benchmark.
- Test: `REQ-MC-9.2 a plan whose withdrawal and tax estimate swing about their fixed point without settling is relaxed
  after 64 passes and converges on it`.

**Benchmark after round 2** (60 Lives each, `/tmp/cliff2bench`, built against this branch):

| Retirement Date | Not converged, round 1 | Not converged, round 2 | Most passes in a plan |
|---|---|---|---|
| 2028-01 | 4 | **0** | 79 |
| 2031-01 | 0 | **0** | 44 |
| 2033-07 | – | **0** | 60 |
| 2036-06 | – | **0** | 38 |

Timing (`speedbench-time.sh`, 40 Lives at 2031-01, 2 runs × rounds 2–5, machine shared): **20.3 ms per Life**, all
converged, 27.5 MB allocated per Life. That is within noise of round 1's 24.0.

## 8. Round 3: the plans the smoke Runs could not settle, and the unsettled-plan fallback (2026-12-19)

**The harvest.** Retirement Lives through the Run's own `LifeRunner` (Release build), on the exemplar: every
Assumption Set, Baseline and parameter uncertainty, correlation −0.3, Validation Lives 1–200, candidates 2028-01,
2031-01, 2033-01 and 2036-01, available amounts $1.5M, $2.5M and $4M (the Available search's pair): 19,200 Lives, about
748,000 plans. On the code before this round (ca5b713), 29 Lives failed the Run with `PlanDidNotConverge`: Vanguard 3
(Baseline) and 7 (parameter uncertainty), J.P. Morgan 1 and 0, BlackRock 1 and 2, Historical 10 and 5. Each was traced
pass by pass (W planned withdrawal, T tax estimate, X expected credit, the projection's tax-deferred draws D and ACA
income A). Four mechanisms; none is a rule that makes the step jump across its fixed point, except where the
projected year straddles the credit's cliff (M3), and that one settled too.

- *M1 (24 plans): the cap binds between 59½ and 65, and the swing is carried by the income still planned.* The year's
  ACA income is pinned above the cap, whatever W, by the unplanned tax-deferred draws (the §7 mechanism). W settles to
  a few dollars; T and D swing with a period of 2 and a ratio near −0.98 a pass, decaying too slowly. The step reads the
  last pass's income still planned and measured cap (`acaStillPlanned`, `acaCap`), which the projection's rooms read
  for the unplanned draws; round 2's relaxation moves only W and T, so it does not damp them. Vanguard, Baseline, Life
  158, 2037 (cap 110,720), passes 97–100:

  | Pass | Start W | Start T | Step W | Step T | D | A |
  |---|---|---|---|---|---|---|
  | 97 | 73,172.05 | 8,139.89 | 73,173.48 | 8,104.25 | 77,267 | 114,816 |
  | 98 | 73,172.76 | 8,122.07 | 73,171.40 | 8,155.81 | 76,943 | 114,490 |
  | 99 | 73,172.08 | 8,138.94 | 73,173.37 | 8,107.00 | 77,250 | 114,798 |
  | 100 | 73,172.73 | 8,122.97 | 73,171.51 | 8,153.21 | – | – |

  The other 23 are alike (X zero throughout), in 2035–2040: T swings by 3 to 2,200 between passes, and D by 40 to
  15,000.
- *M2 (3 plans: Life 72 in 2068, under Vanguard and BlackRock): the bracket fill from 65 swings with the tax estimate.*
  This is the §7 Life 48 mechanism: no cap and no credit. W and T alternate together, carried also by the bracket cap
  and the tax-deferred income still planned. BlackRock, Baseline, Life 72, passes 97–100: W 136,219.32 → 136,226.11,
  136,222.71 → 136,216.88, 136,219.80 → 136,225.63, 136,222.71 → 136,217.70; T 31,564–31,569.
- *M3 (1 plan: Vanguard, parameter uncertainty, Life 133, 2038, cap 106,680): the projected year straddles the
  credit's cliff.* The plan's credit is held at zero (its second drop). The projection's own year alternates on
  either side of the cliff: A is 112,361 with no credit, then 102,865 with a credit of 47,093. The passes repeat
  exactly: start (81,895.91, 9,499.66) → step (86,061.07, 8,828.32, X 46,702.65, held to 0); start (83,978.49,
  9,163.99) → step (79,813.33, 9,835.33, 0). This is a 2-cycle that round 2's halfway relaxation maps onto itself.
- *M4 (1 plan: Historical, parameter uncertainty, Life 62, 2037, cap 144,800): a slow drift.* A is pinned 14,000 above
  the cap. W falls by a ratio of about 0.97 a pass: by 60 a pass at pass 10, by 10 at pass 64, and by 7 at pass 100
  (start 61,087.86 → step 61,080.97, T 8,625.6, D 75,281). A fixed point exists: with the limit raised as an
  experiment, the fixed solver below reaches it on pass 103, at W 60,892, T 8,617.

**The fix** (`AnnualPlan.solvePaced`, `fullyRelaxedFrom = 80`). A plan not converged after 80 passes is relaxed in
every value it carries into the next projection: W, T, the bracket fill, the ACA and bracket caps, and both
income-still-planned arrays. The credit is not relaxed, and its hold is unchanged.
- The first late pass starts halfway to its step.
- Later passes go a factor λ of the way to their step. λ is the secant (Barzilai–Borwein) estimate over W and T
  together: |Δx|² / −⟨Δg, Δx⟩, where x is a pass's start and g its step's move. It is bounded to [0.05, 20], and is ½
  where the last two passes give no estimate. A swing gives λ ≈ ½, and a slow drift λ > 1.
- A plan is still accepted only on a pass whose undamped step moves none of W, T and X by $1, so an accepted plan is a
  fixed point of the step, as before.
- 80 is past every plan the benchmark saw converge on round 2's path (79, §7), so the benchmark is unchanged: per-Life
  fast and deep hashes are identical for all 240 Lives at 2028-01, 2031-01, 2033-07 and 2036-06, built at ca5b713 and
  on this branch. LifeExactness keeps its constant (its plan hash is unchanged; the test now unwraps the plan from
  `make`'s result).
- In the harvest, 7 plans of about 748,000 converged only after pass 80 on the old path (on passes 83, 84, 86, 89,
  91, 96 and 97). They now converge sooner on the late path, to a point that also passes the $1 test, so not to the same
  bits.
- In the harvest, 28 of the 29 now converge, on passes 81–97 (most on 83–88). M4 needs 103 and stays unsettled.
- With halfway relaxation alone from pass 80 (no secant factor), M3 also stays unsettled, and the rest take 81–92
  passes.

**The fallback** (REQ-MC-9.2, `spec-edits.md` CV-1, `flags.md`).
- A plan not converged after 100 iterations no longer fails the Run (`PlanDidNotConverge` is removed). It is unsettled
  and takes, among its last 20 iterations (each pass's step, its credit held where held), the one with the smallest
  expected credit, then the largest tax estimate, then the largest planned withdrawal.
- `AnnualPlan.make` returns the plan with `settled`. The Life counts its plans and unsettled plans in its outcome
  (`RetirementOutcome.plans`, `unsettledPlans`, not stored).
- The Run sums the counts by Assumption Set (`FiTestResult.unsettledPlans`) and writes one line per set to its log and
  its output: "Unsettled plans, <set>: u of p plans, in l of L Lives".
- The report is built from the stored Run alone, and the results schema is unchanged, so the counts are not in the
  report.

**Unsettled share after the fix** (the same harvest, Baseline and parameter uncertainty together):

| Assumption Set | Plans | Unsettled | Share |
|---|---|---|---|
| Vanguard | 187,022 | 0 | 0 |
| J.P. Morgan | 186,952 | 0 | 0 |
| BlackRock | 186,857 | 0 | 0 |
| Historical | 187,131 | 1 (M4) | 0.0005% |

A second sample on other Lives and pairs found none unsettled: Validation Lives 1–400, candidates 2029-07, 2032-07,
2035-01 and 2037-01, amounts $2M and $3M, both variants. It ran 25,600 Lives and about 966,000 plans: about 241,500 per
Assumption Set, none unsettled.

**A sample Run after the fix**, through `MonteCarloRoutes.runPrepared` (Release, 4 threads, the results test
database). It uses the exemplar with candidate 2031-01 only, a grid of $500,000 to $4,000,000, all four Assumption
Sets and N = 1,000. The Run completed: 66,513 Lives in 1,019 s (65 a second). Its log:

| Assumption Set | Plans | Unsettled | Share | Lives with one |
|---|---|---|---|---|
| Vanguard (deciding: sensitivities and alternate rules) | 1,108,672 | 1 | 0.00009% | 1 of 27,787 |
| J.P. Morgan | 229,435 | 0 | 0 | 0 of 5,754 |
| BlackRock | 223,228 | 0 | 0 | 0 of 5,602 |
| Historical | 294,288 | 0 | 0 | 0 of 7,370 |

**Ruled (2026-12-19, slice 14 fixer ruling CR-7).** The 7 harvest plans that converged after pass 80 on the old path
and converge elsewhere on the late path are an accepted deviation: they converge within $1 either way of the old
result, and every benchmark Life is unchanged. `fullyRelaxedFrom` stays 80 (`spec-edits.md`, the note under CV-1).

**The unsettled counts are stored** (2026-12-19, slice 14 fixer ruling AR-4): the Run writes them, per Assumption Set,
to the results store's `unsettled_plans` table (a new results migration) and the report's Run facts give one line,
"Unsettled plans", with each set's count. The paragraph above saying they are not in the report is superseded.

## 9. LifeExactness re-recorded for REQ-MC-9.14 (third build, 2026-12-20)

The LifeExactness hash changed from `0x3F6C86AF2B5EEBBE` to `0xE9FFF574E110E917`, on purpose. REQ-MC-9.14 withholds the
tax on a planned withdrawal's excess and on December's RMD top-up into household cash before the rest is reinvested,
and each plan now carries its withholding share and expected excess; Forced Equity Sales count only the equity the
bucket rule spends (§1). Every Life that draws beyond its outflows changes. In-order and parallel runs still agree.

## 10. LifeExactness re-recorded for the fourth build's rulings (2026-12-20)

The LifeExactness hash changed from `0xE9FFF574E110E917` to `0xB60598FDC49022EC`, on purpose. Each plan now carries its
59½–65 months and the 59½–65 part's share of the planned withdrawal (hashed with every plan), and the year the primary
Person turns 65 is split between the bands by months (Q4). The spousal benefit is own plus the excess (Q6), the earnings
record adds back pre-tax deferrals (Q7), the Funded Ratio takes healthcare per Person by age and Medicare month (Q8),
and the rule of 55 reaches the designated Roth account (Q11). Which of these moves which Life's bits was not separated.
In-order and parallel runs still agree.

# Slice 10 — review (fresh reader)

Diff: `origin/montecarlo-build...origin/montecarlo-build-s10-names` (the s10 implementation merged with the test
writer's names). Read against Specs/Behavioral/MonteCarlo.md (§1, 5.5, 5.9, 6.2–6.4, 7.1, 9.1, 10, 11, 12.7, 12.10,
12.12, 12.13), design.md §3.6–3.11, build-plan slice 10, the slice 10 rulings, s10-failures.md and
s10-step9-concerns.md.

**Gate 0.** `dotnet build SonOfLeo.slnx`: 0 warnings, 0 errors. Tests.Isolated, MonteCarlo filter: 1,134 pass,
1 skipped (SocialSecurity.fs:180, carried to slice 3, not this slice), 2 fail. The 2 failures are the test writer's
deliberate `Assert.Fail` names (CR-1). Every `Checks/check-*.sh` exits 0. Traceability is deferred off main, and
check-montecarlo-determinism ran for about 7.5 minutes without printing a violation. I did not run the Integrated suite:
the slice touches no database code.

**Household facts.** None found. The tests use invented names ("Example groceries", "Example Rental Duplex"),
invented birthdates and invented amounts.

---

## Code review

**CR-1 — blocker (merge gate, not Src): the suite is red on the two unreachable names.**
`FundedRatio.fs:246` (`... a price-indexed rent growing at expected inflation`) and `RetirementLife.fs:658`
(`... a policy other than the baseline makes that policy's withdrawals ...`) are `Assert.Fail`.
I agree with the test writer on both:
- REQ-MC-3.18 makes rent fixed nominal, so a price-indexed rent cannot be configured (C-1).
- REQ-MC-9.1 says version 1 implements only the baseline policy (C-2).

Neither is a Src defect, but the slice cannot merge red.
*Fix (lead's ruling):* rename the first to C-1's suggestion (`... rent reduces the Funded Ratio's present value as a
fixed nominal flow, discounted at the nominal rate`) and write it. No present test pins rent's arithmetic in the
present value: the only rent test is the fully-funded case, and its `equal` schedule is all zeros rather than rent
equal to the Floor (see CR-14). Withdraw the second name, or carry it to the version that adds a policy.

**CR-2 — should-fix: the Funded Ratio uses payable Social Security even in the scheduled sensitivity.**
`FundedRatio.fs:84` always fills `payableFraction` from the rules. `RetirementLife.fs:133` builds the annuities with
no reference to `inputs.socialSecurityPaid`. So under `ScheduledSocialSecurity` the Life receives scheduled benefits,
but its Funded Ratio, and so its Stress-free share, is judged on payable ones.

The §1 definition does say "Social Security is the payable benefit (REQ-MC-7.3)". But REQ-MC-12.12's sensitivity is
precisely "scheduled rather than payable", that is, the replacement of 7.3. Reading the cross-reference literally
gives a sensitivity whose bankruptcy share and Stress-free share rest on different benefits.
*Fix:* ask the lead to rule and log a spec edit. My recommendation: under the scheduled variant the ratio uses the
scheduled benefit (a fraction of 1). Then add a test that the two variants' ratios differ by the payable fraction.

**CR-3 — should-fix: the level of a Social Security amount that is not yet fixed reads the Future after the month,
and its timing is off.**
`FundedRatio.socialSecurityLevels` (`FundedRatio.fs:222–248`) takes the scheduled benefit for an eligibility year
after the month's year. That benefit is computed on that later year's wage index (AWI) and bend points, both projected
from this Life's own later inflation. It then divides by `wageIndex(year) / wageIndex(eligibilityYear)` from the
Life's tables, which are the Future's realised CPI × (1 + real-wage differential)^y.

The two cancel only approximately. The rules' AWI for the indexing year (eligibility − 2) and the January wage index
of the eligibility year cover different spans of realised inflation, and later nominal earnings and rounding do not
scale. The result is that the month's "level" still depends on this Future's inflation one to two years ahead. That
contradicts §1: "Only their growth from the month onward is deterministic, the same for every Future".

There is also a systematic understatement. The level is brought back to the wage level of January of the month's year
(`toMonthLevel`), but `benefitAnnuity` grows it at the wage rate from month k, not from January. A benefit measured in
month m is therefore understated by (m − 1) months of wage growth, up to about 3.5% in December at 3% + 1.2%. The
levels cache (`RetirementLife.fs:157–166`, keyed by year and December) keeps this constant through the year.
*Fix:*
1. Ask the lead to rule on what "the primary insurance amount … at its level in the month" is before it is fixed.
   My suggestion: the PIA on the AWI known at the month, projected at expected inflation plus the real-wage
   differential. Alternatively, accept the deflation as an approximation and record it in the spec or design.
2. Whichever reading is kept, grow from the January level, or deflate to the month.
3. Add a Life-level test (CR-4).

**CR-4 — should-fix: no test reaches the Social Security side of the Funded Ratio inside a Life.**
The two Social Security names (`FundedRatio.fs:250`, `:270`) hand `FR.presentValue` a hand-built
`SocialSecurityLevel`. No test calls `FundedRatio.socialSecurityLevels`, and no Life-level ratio test has a benefit
before the Horizon: the healthcare Life test notes that both claim after it. So none of these is pinned:
- the deflation;
- the cost-of-living increases to the month;
- the spousal start;
- the levels cache;
- the wiring of `payableFraction` by year inside a Life.

*Fix:* add a Life with an entitled Person, and one with a Person who becomes entitled before the Horizon, with the
expected ratio worked by hand.

**CR-5 — should-fix: a valid configuration with a short Horizon fails the runner (step-9 C-3).**
`LifeRunner.futureFor` (`LifeRunner.fs:65`) generates the Future only to the Horizon. `SocialSecurity.valueOf` then
needs the AWI for a Person's indexing year after it and fails with `InflationPathTooShort`. The configuration passes
validation (`HouseholdConfig.fs:735` asks only that the Horizon is after the as-of date). The test writer reproduces
this with the plain household at a Horizon of 60. It is rare in practice (it needs a spouse younger by more than
Horizon − 60 years), but it is an error on valid input.
*Fix:* do not compute an entitlement (or its Funded Ratio level) for a Person whose first benefit month is after the
Horizon's last month; or reject such a configuration at validation, naming the Person. Extending the Future past the
Horizon would contradict §1's "to the horizon". Add a test.

**CR-6 — should-fix: REQ annotations in Src.**
`Rescale.fs:55` ("A Retirement Life's start (REQ-MC-6.2)") and `RetirementLife.fs:305` ("A Retirement Life
(REQ-MC-6.2, 7.1, 11.1)"). REQ annotations in source were retired 2026-07-31 (CodeReviewer pass 3). These are the
only two in the core project, and both are new.
*Fix:* drop the ids from the doc comments.

**CR-7 — should-fix: FullyFunded crosses the shared contract as +∞, which the contract does not say.**
`FundedRatio.toFloat` maps `FullyFunded` to `+∞`, and `RetirementOutcome.lowestFundedRatio` and
`ReplayWindowEnd.fundedRatioAtWindowEnd` (SharedContracts.fs:66, 72) carry it.

As a reading this is right:
- §1 says "passes any minimum", and ∞ ≥ K passes in `Replay.passes` and in Stress-free.
- `lowest` starts at FullyFunded and replaces only on a strict `<`, so an all-FullyFunded Life records m0, the earliest
  (ruling 3).

But design §3.9 / AR-17 says the ratio is "never an infinite double". `ResultsRows.insertRows` fails serialisation on
an infinity, and the results side expects `StoredFundedRatio.FullyFunded`. A Life whose rent and Social Security cover
its flows (tested at `FundedRatio.fs:315`) yields ∞, and slice 14's mapping must catch it or the Run fails at the
write.
*Fix:* say so on the two contract fields: "+∞ means fully funded; map to `FullyFunded` before storing". Add a line to
slice 14's brief, or carry the DU through the contract.

**CR-8 — should-fix: the real runner's Projection-Life cache is untested for REQ-MC-6.4.**
The cache itself looks sound:
- `LifeRunner` keeps a `ConcurrentDictionary` keyed by the full Life identity (rules, set, correlation, Projection
  variant, Future set, n).
- It drops other residency groups on the first `RunProjection` of a new group.
- On a miss, it re-simulates (`LifeRunner.fs:146–188`).
- The stored values are read-only: `runRetirementOn` copies the snapshot with `Array.blit`, and `Splice` appends to
  new arrays.
- The unlocked write after `enter` can only leave extra entries, never wrong ones.

The variant mapping also matches REQ-MC-12.12: only parameter uncertainty and alternate rules have their own
Projection Lives. `ProjectionLife.run` reads neither the Social Security variant nor the spouse's income.

But this is exactly the "process-wide cache reused across Lives" hazard behind REQ-MC-6.4's *Why*. The 6.4 tests use
the stub runner. No test shows that `RunRetirement` gives the same bits when its Projection Life is:
- cached;
- evicted by another group;
- never projected (recomputed);
- run from several threads at once.

*Fix:* add one real-runner test covering those four. Note also, for slice 14, the memory the store holds: N Lives × 3
Future sets × 2 correlations × every candidate's snapshot.

**CR-9 — note: the Forced Equity Sale counts only step 5 and the true-up. I agree with this, with one gap in the
netting and two decisions untested.**
§1 counts equity reduced "to fund outflows", and the Bankrupt definition makes December's true-up an outflow. Leaving
out the arrangement (it positions buckets, made before any funding), the RMD top-up (required by law, not funding)
and the refill (made only at the Equity Peak, where the Drawdown is 0, so it can never count) is faithful.

The gap: §1 nets "equity bought in the same month" household-wide, but `equityTraded` (`RetirementLife.fs:113`) nets
only funding and true-up buys. In the Retirement Date's month the arrangement can buy equity, for example Roth bonds
or cash exchanged into stocks (design §3.8). A month whose household equity did not fall could then still record a
sale. This is an edge case and only possible in m0.

Untested:
- that an arrangement's brokerage stock sale in deep Drawdown is not a sale;
- that a true-up funded from stocks in Drawdown is one.

*Fix:* add both tests. Either net the arrangement's equity bought in m0 as well, or have the lead rule the narrower
netting.

**CR-10 — note: the Funded Ratio is measured in the bankrupt month. I accept this, with one mislabel.**
The Life lives the bankrupt month, so recording its month-end ratio fits "in any month from the Retirement Date". It
affects only the reported lowest ratio of a Life that is already not Stress-free. It is untested, so pin it with a
test.

The mislabel: a replay bankrupt inside its window records
`fundedRatioAtWindowEnd = lowest` (`RetirementLife.fs:291`), a ratio that is not at the window's end.
`Replay.passes` fails it on bankruptcy first, so no verdict changes, but the stored value misleads.
*Fix:* record the bankrupt month's own ratio, or None, and say so in the contract.

**CR-11 — note: replay Futures continue on the expected path after history ends. This is spec-consistent.**
`replayFuture` pads with the set's deterministic path. `Life.lastMonth` honours `historyEnds`, so no padded month is
lived (12.7: "for as many months as history holds"). Padded inflation can reach a lived month only through rules
values or the projected PIA of a Person not yet entitled (CR-3), and it is deterministic, so I accept it. The cash
series is the history's bill return, and the yields are the Historical set's (5.9).

C-9 (`replayWindow` None when history ends inside the window) is unreachable through 12.7's qualification. A
one-line contract comment would make that explicit.

**CR-12 — note: the lowest-ratio test takes its expected value from the code.**
`RetirementLife.fs:889` asserts `lowestFundedRatio = min` of the traced ratios. The traced ratios come from the same
`fundedRatioAt` code. This pins the selection, not the values. It is acceptable only because the values are pinned by
hand in FundedRatio.fs.

**CR-13 — note: C-6, C-7 and C-8 read correctly.** A Life that reaches the Horizon has `bankruptcy = None` (Years Short
zero). The last month is always FullyFunded. Under one set, the two correlations share stock draws.

`YearsShort.compute` counts months inclusive to the Horizon's last month and rounds half up in whole tenths. That
gives 9 months → 0.8, and it is tested.

**CR-14 — note: comment mismatch.**
`FundedRatio.fs:318`: the comment says "Rent of 1,000 a month against a fixed Floor of 1,000", but the `equal`
schedule is all zeros. Make the schedule match the comment (fixed 1,000 less rent 1,000), or reword the comment.

## Architecture review

**AR-1 — note (spec gap, for the lead): the locked amount can enter an available account.**
`Rescale.forRetirement` (`Rescale.fs:104`) deposits the locked amount into `ctx.planAccount` when locked funds are
zero, as REQ-MC-6.2 says. But when the Retirement Date is in or after the rule-of-55 year, that plan is *available*.
Take a household whose countable wealth is all in the 401k, with no IRA: after the rescale, its available funds are
the available amount plus the locked amount, and its locked funds are zero. The Life then holds a different pair
from the one tested.
*Fix:* rule. Options: deposit into a locked account (an IRA of the primary Person), or define the case away (a zero
locked side with a positive locked amount can arise only through the Projected Split's proportion).

**AR-2 — note: placement and layering are sound.**
- The six new core files sit after `AnnualPlan.fs` and before slice 11's files, in dependency order.
- No file references slices 11–14.
- No database access, nothing writing to SonOfLeo, and no platform math (`DeterministicMath` throughout).
- The runner's new errors are `MonteCarloError` cases with `toMessage` arms.
- Module `Life` in RetirementLife.fs follows build-plan's `Life.runRetirement`.
- The Roth employer plan's rollover is counted before the rescale through `InitialState.factsOf` (the rolled plan is
  judged as a Roth IRA), as §1 requires, and is tested at `Rescale.fs:446`.

## Disposition (fixer, 2026-12-19)

Merged `origin/montecarlo-build` first (the plan-stability fix; its LifeExactness constant kept).

- **CR-1 — fixed (ruling).** The rent name is now `REQ-MC-11.1 REQ-MC-3.18 rent reduces the Funded Ratio's present
  value as a fixed nominal flow, discounted at the nominal rate`, written by hand: rent of 600 against a fixed Floor of
  1,000 with prices rising, the schedule's net 400 in every month, the present value 400 × Σ (1 + d)^−j, the Life's
  own ratio, and 600 × Σ (1 + d)^−j more without the rent. The 9.1 "policy other than the baseline" name is withdrawn
  (recorded in s10-name-review.md). The suite has no `Assert.Fail` left.
- **CR-2 — fixed.** `FundedRatio.scheduleFor` takes the Life's `SocialSecurityPaid`: the payable fraction in the test,
  1 in every year in the scheduled-benefits sensitivity. Tested on the schedule and on a Life's ratio worked by hand
  (2034 and 2035, where the fractions are 0.83 and 0.834).
- **CR-3 — fixed (ruling).** A primary insurance amount not yet fixed by the month (before the December ahead of the
  Person's indexing year) is computed from each Person's earnings record (now kept on the `Retirement`) on rules
  values projected from the Life's inflation through the month and the Assumption Set's expected inflation after it,
  so each later year's wage index grows at expected inflation plus the real-wage differential. It is January of the
  eligibility year's amount, brought back to the month at the expected wage rate, from which the annuity grows it; an
  amount fixed but not yet in its eligibility year is brought back the same way. Each PIA is taken to the month's level
  before the own/spousal formula (`SocialSecurity.scheduledBenefitWith`, now public). The levels cache keys on the
  month until every PIA is fixed. Tested by hand in January and June 2027, and on a Future whose later inflation
  differs (the level does not move; the Life's own PIA does).
- **CR-4 — fixed.** `socialSecurityLevels` is tested directly (the fixed and the not-yet-fixed cases), and a Life's
  ratio with a benefit starting in July 2027, before the Horizon, is worked by hand (PIA 642.60, 665.70 after 2026's
  increase, 502 after the reduction; wage growth to July, prices after).
- **CR-5 — fixed (ruling).** `SocialSecurity.entitlementThrough`: a Person whose indexing year is after the Horizon's
  year gets a zero PIA (their first benefit month is years after the Horizon) and the Future is not extended;
  `RetirementMonth.prepare` uses it and the Funded Ratio leaves out any Person first paid after the Horizon (a spousal
  start after it adds nothing). Tested through the runner with the plain household at a Horizon of 60 (C-3's case).
- **CR-6 — fixed.** The REQ ids are gone from both doc comments.
- **CR-7 — fixed (documented).** The shared contract's two fields say +∞ means fully funded and is mapped to the
  results' `FullyFunded` before storing; design §3.9 says slice 14 maps it to the report's and the store's
  `FullyFunded`.
- **CR-8 — fixed.** A real-runner test: sixteen Retirement Lives (four Futures, two candidates, rescaled and not) give
  identical outcomes recomputed, kept, dropped by another Assumption Set's Projection Life, and four times over on
  eight threads in reverse order. The memory note is for slice 14.
- **CR-9 — tested; netting as ruled.** Only funding sales (step 5 and the true-up) count, and equity the arrangement
  buys is not netted against them. Two tests: the arrangement's brokerage sale in deep Drawdown is not a sale; a
  true-up funded from Roth stocks in Drawdown is December's sale, of the true-up less the cash left.
- **CR-10 — fixed (ruling).** The bankrupt month's ratio is measured and recorded; a replay bankrupt within its window
  records the ratio at its last lived month (the bankrupt month), no longer the lowest. The field is renamed
  `ReplayWindowEnd.fundedRatioAtEndOfLivedWindow` and documented in the contract and design §3.11 (the results-side
  `StoredReplay` field, slice 14's, is unchanged). Tested with a Life whose bankrupt month's ratio is above its lowest.
- **CR-11 — no change** (accepted by the review). C-9's unreachable case is unchanged.
- **CR-12 — fixed.** The lowest-ratio test now has a Life whose lowest month (June 2027, a 20% price jump) and ratio
  (93,800 / (1,200 a(31))) are worked by hand, with January's ratio beside it.
- **CR-13 — no change** (the readings agree).
- **CR-14 — fixed.** The comment now describes the schedules as they are (Floor less rent, net 0 and −200).
- **AR-1 — fixed (ruling).** Where locked funds are zero the locked amount enters the primary Person's employer plan
  only if it is locked at the Retirement Date, otherwise the first account locked then (the same `classifyAccounts`
  the split and the FI test's available funds use, the rule of 55 included). A positive locked amount with no locked
  account fails the Life with `RescaleLockedAmountWithoutLockedAccount` (`Rescale.forRetirement` and `Life.start` now
  return a Result). Tested: the rule-of-55 household holds the tested pair (102,000; 61,200) with the 401k empty, and
  the guard on a household past 59½. The REQ-MC-6.2 text ("the primary Person's employer plan") was not edited; design
  §3.10 records the ruling.
- **AR-2 — no change.**

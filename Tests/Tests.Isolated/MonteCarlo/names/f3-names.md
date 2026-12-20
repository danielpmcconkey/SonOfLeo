# Third build (montecarlo-build-3) — names

Named from `Specs/Behavioral/MonteCarlo.md` alone (§1 *Forced Equity Sale* as edited 2026-12-19, §12 *Sanity* REQ-MC-12.14
and 12.15, REQ-MC-13.7) and `Architecture/MonteCarlo/spec-edits.md` *Third build* F3-1 to F3-4, with
`Architecture/MonteCarlo/fes-trace.md` as background only, before any Src body or existing test body was read (module and
function names were looked up to place each test). Each name is committed as a failing placeholder
(`Assert.Fail "placeholder: not yet written"`).

| Name | File | REQ / source |
|---|---|---|
| `REQ-MC-11.1 from 65, in a month deeper in Drawdown than the configured depth, stocks the HSA sells to pay qualified medical costs are not a Forced Equity Sale` | RetirementLife.fs | §1 FES (F3-1) |
| `REQ-MC-11.1 in a month deeper in Drawdown than the configured depth in which the HSA also sells stocks, the Forced Equity Sale's amount is the stocks the bucket rule spent, net of equity bought, without the HSA's` | RetirementLife.fs | §1 FES (F3-1) |
| `REQ-MC-11.1 REQ-MC-10.4 in a month deeper in Drawdown than the configured depth, stocks the bucket rule spends because household cash, cash and bonds outside the HSA are exhausted are a Forced Equity Sale of that month and net amount` | RetirementLife.fs | §1 FES (F3-2, counts) |
| `REQ-MC-11.1 stocks the bucket rule spends because the cash and bond buckets are exhausted, in a month deeper in Drawdown than the configured depth, are a Forced Equity Sale even when the Life's countable wealth is a hundred times the year's need` | RetirementLife.fs | §1 FES (F3-2, whatever the wealth) |
| `REQ-MC-11.1 a Life whose only equity sales in months deeper in Drawdown than the configured depth are the HSA's, not bankrupt and with Funded Ratio never below K, is Stress-free` | RetirementLife.fs | §1 FES (F3-1); Stress-free Life |
| `REQ-MC-11.1 REQ-MC-10.4 in a month deeper in Drawdown than the configured depth, stocks an account pays because it holds too little of the class the bucket rule spends, with no tax-deferred account holding that class to mirror them, are not a Forced Equity Sale` | AssetClassReduction.fs | §1 FES (F3-2) |
| `REQ-MC-11.1 REQ-MC-10.4 with the bucket rule spending bonds in a month deeper in Drawdown than the configured depth, a brokerage stock sale only partly mirrored by an exchange is not a Forced Equity Sale` | AssetClassReduction.fs | §1 FES (F3-2); 10.4 |
| `REQ-MC-12.14 on adjacent grid amounts, a bankruptcy share that rises by more than two standard errors of the difference is named as a wrong-way step with both amounts, both shares and their standard errors` | Sanity.fs | 12.14 (F3-3) |
| `REQ-MC-12.14 on adjacent grid amounts, a Stress-free share that falls by more than two standard errors of the difference is named as a wrong-way step with both amounts, both shares and their standard errors` | Sanity.fs | 12.14 (F3-3) |
| `REQ-MC-12.14 a bankruptcy share that rises by two standard errors of the difference or less is not named` | Sanity.fs | 12.14 except by sampling noise |
| `REQ-MC-12.14 a Stress-free share that falls by two standard errors of the difference or less is not named` | Sanity.fs | 12.14 except by sampling noise |
| `REQ-MC-12.14 a bankruptcy share falling and a Stress-free share rising, by any amount, are not named` | Sanity.fs | 12.14 the wrong way |
| `REQ-MC-12.14 a share's standard error is the square root of p(1 − p)/n over the n Lives it was measured on, and the difference's is the square root of the sum of the two squared standard errors` | Sanity.fs | 12.14; F3-3 (the build's words) |
| `REQ-MC-12.14 REQ-MC-12.6 an amount decided early is judged on the Lives it ran: its share and standard error use that count, not the Future set's N` | Sanity.fs | 12.14; 12.6 |
| `REQ-MC-12.14 grid amounts are compared only within one candidate, Assumption Set, correlation value and Future set, and each named step carries its candidate, set, correlation value and Future set` | Sanity.fs | 12.14 on a fixed candidate, set, correlation and Future set |
| `REQ-MC-12.14 on the invented exemplar, on a fixed candidate, Assumption Set, correlation value and Future set, no adjacent pair of grid amounts moves the bankruptcy share up or the Stress-free share down by more than two standard errors of the difference` | Sanity.fs | 12.14 (brief: tested in the suite on the exemplar) |
| `REQ-MC-12.15 on the invented exemplar at a tested pair whose countable wealth is at least its first-year Net Need, grossed up by the withdrawal tax rate, divided by 3%, every candidate passes under every Assumption Set and both correlation values` | Sanity.fs | 12.15 (F3-4) |
| `REQ-MC-12.15 on the invented exemplar at a tested pair whose countable wealth is at least its first-year Net Need, grossed up by the withdrawal tax rate, divided by 3%, every Forced Equity Sale of every Retirement Life falls in a month whose household cash, cash and bonds outside the HSA are exhausted` | Sanity.fs | 12.15 (F3-4) |
| `REQ-MC-12.14 the Run's report names every wrong-way step with its candidate, Assumption Set, correlation value, Future set, the two grid amounts, both shares and their standard errors` | Report.fs | 12.14 named in the Run's report |
| `REQ-MC-12.14 the Run's report names no wrong-way step when every share moves the right way or within two standard errors of the difference` | Report.fs | 12.14 (one-sided closure) |
| `REQ-MC-12.14 REQ-MC-13.7 progress names every wrong-way step among the stored grid points with the two amounts, both shares and their standard errors, marked provisional` | MonteCarloResume.fs | 12.14; 13.7 |
| `REQ-MC-12.14 REQ-MC-13.7 progress names no wrong-way step when the stored grid points' shares move only the right way or within two standard errors of the difference` | MonteCarloResume.fs | 12.14; 13.7 (one-sided closure) |
| `REQ-MC-12.14 REQ-MC-13.7 progress --json holds the same wrong-way steps, shares and standard errors as the printed progress` | MonteCarloResume.fs | 12.14; 13.7 --json |
| `REQ-MC-12.14 the wrong-way steps a completed Run's report names are exactly those the check finds on the Run's stored grid points` | MonteCarloResume.fs | 12.14 run on the stored results of every Run |

24 names: 20 isolated, 4 integrated.
## Name review (step 7)

**Not independent.** As in the second build, this session had no tool to spawn a separate grader agent, so the grader
prompt (`Skills/TestNameReview/references/grader-prompt.md`) was applied by the test agent to its own names. An
independent pass is still owed.

Findings, and what was done:

1. *Bucket-exhausted stocks are a sale* — first drafted as "stocks spent in a deep Drawdown are a Forced Equity Sale",
   which an implementation still counting the HSA or unmirrored stocks satisfies. Now names the cause (household cash,
   cash and bonds outside the HSA exhausted) and the amount.
2. *HSA not a sale* — alone it is one-sided: a Life that stopped recording every sale passes it. Added the sibling
   "the HSA also sells stocks in the month; the sale's amount is the bucket rule's stocks without the HSA's", which
   needs a recorded sale and its amount, and the Stress-free consequence at Life level.
3. *Whatever the wealth* — "a rich Life" was vague. Now "countable wealth a hundred times the year's need".
4. *Wrong-way steps* — one-sided ("named") on its own; each direction now has a within-noise sibling (exactly two
   standard errors or less is not named, the spec's "more than") and a right-way sibling. The report and `progress`
   each have a "names no step" sibling.
5. *Standard error* — "uses the standard error" was satisfiable by any formula. Now states the formula for a share and
   for the difference (the build's words in F3-3, read as the usual root of the sum of squares; see Spec findings).
6. *Fixed candidate, set, correlation, Future set* — the check could pass by comparing across series. Named that
   comparisons stay inside one series and each step carries its series.
7. *12.15* — "passes" alone does not reach the "no Forced Equity Sale but from exhausted buckets" clause; that clause
   has its own name, stated as an observable (every recorded sale falls in a month whose cash and bond buckets are
   exhausted), not as a cause.

Clauses deliberately left unnamed (carried by existing names, which still hold under the edited §1):
- a mirrored exchange nets out: `REQ-MC-10.4 a brokerage stock sale fully mirrored by an exchange in a month deeper in
  Drawdown than the configured depth is not a Forced Equity Sale` (AssetClassReduction.fs);
- at the Equity Peak and at a shallow Drawdown: `REQ-MC-11.1 equity sold to fund outflows while the stock index is at
  its Equity Peak is not a Forced Equity Sale`, `REQ-MC-11.1 equity sold to fund outflows with Drawdown exactly at the
  configured depth is not a Forced Equity Sale` (RetirementLife.fs);
- December's true-up from exhausted buckets counts: `REQ-MC-11.1 equity sold to fund December's tax true-up with
  Drawdown deeper than the configured depth is a Forced Equity Sale` (RetirementLife.fs).

## Spec findings

- **F3-S1 (withdrawn at step 9) An existing test seemed to contradict §1.** `REQ-MC-10.4 a brokerage stock sale only
  partly mirrored in a month deeper in Drawdown than the configured depth is a Forced Equity Sale`
  (AssetClassReduction.fs) was read at step 6 as the unmirrored case F3-2 withdraws. Read at step 9, its case is the
  cash bucket exhausted part-way through the month (the IRA's 500 of cash is the household's only cash or bonds), so
  the bucket rule itself spends stocks for the rest: still a Forced Equity Sale under §1 as edited. It stands, and still
  passes.
- **F3-S2 The standard error of the difference.** F3-3 gives each share's error as √(p(1 − p)/n) and the threshold as
  "two standard errors of the difference". The names read that as √(se₁² + se₂²), the error of a difference of
  independent shares. Adjacent amounts run on the same Futures, so the two shares are positively correlated and the
  true error of the difference is smaller: this reading names fewer steps than a paired test would. It is the reading
  the build wrote; it is the more lenient one for the check, so it is flagged rather than taken silently.
- **F3-S3 Drift across steps.** Only adjacent pairs are compared. A share that moves the wrong way by just under two
  errors at every step can drift far across the grid unnamed. No name pins that either way.
- **F3-S4 Which year is "first-year".** REQ-MC-12.15's first-year Net Need differs by candidate (age, Medicare,
  Social Security start). Least favourable reading taken: the amount must satisfy the 3% bound for every candidate
  tested, so it is set by the largest first-year Net Need among them, each taken as REQ-MC-10.1's year's need (the
  twelve months from the candidate, at the Life's levels) in today's dollars.
- **F3-S5 "Portfolio" in 12.15.** The Portfolio is a Life's, not a configuration's. Read as the tested pair the
  candidate is retired on (the Retirement Lives' countable wealth at the candidate), in the Projected Split's
  proportion, as REQ-MC-12.4's Total Requirement tests it.

## Step 9 (Src read at 51b889f)

Read: `ForcedEquitySale.judge`, `Funding.fundMonth` (`withdraw`, `withdrawSpending`, `payFromHsa`, `reinvest`),
`AssetClassReduction`, `TaxDeferredOrder`, `Buckets.arrange`, `Life.live`'s use of `judge` (`equityTraded`),
`LifeRunner.RunRetirement`, `ProjectedSplit`, `PassRule`, `Replay`, `FiTest`'s result types. Nothing suggests a
committed test is aimed wrong, with one renegotiation:

- **Renamed (said out loud, not softened).** `REQ-MC-11.1 REQ-MC-10.4 with the bucket rule spending bonds in a month
  deeper in Drawdown than the configured depth, a brokerage stock sale only partly mirrored by an exchange is not a
  Forced Equity Sale` → `... a tax-deferred account's stock sale only partly mirrored by an exchange is not a Forced
  Equity Sale`. The brokerage sells a class it holds before any other (`AssetClassReduction.fromAccount`), and a
  tax-deferred account holding the spent class mirrors the sale up to its holding; so a partly mirrored sale while the
  bucket rule still has bonds to spend arises only when the seller is a tax-deferred account, the spent bonds sit in the
  brokerage (kept at the arrangement, REQ-MC-10.2), and a tax-deferred account the order may not draw holds fewer bonds
  than the sale. The claim is unchanged; only the seller named was impossible.

## Step 10: what is written, and how each stands on the Src at 51b889f

| Name | File | On 51b889f |
|---|---|---|
| HSA's stocks not a sale | RetirementLife.fs | **fails**: "no Forced Equity Sale in 2027-01" (`payFromHsa` adds the HSA's stocks to `stocksSold`; cause D) |
| amount without the HSA's | RetirementLife.fs | **fails**: Expected 1000 (the Roth IRA's sale), Actual 1902.93 (the HSA's 902.93 added) |
| bucket-exhausted stocks are a sale of that month and amount | RetirementLife.fs | passes (no sale in January or February, 500 in March, 1,000 in April) |
| a sale whatever the wealth | RetirementLife.fs | passes (countable wealth 3,000,000 against a year's need of 13,800) |
| HSA-only sales leave the Life Stress-free | RetirementLife.fs | **fails**: "Stress-free" (cause D) |
| unmirrored stocks for bonds not a sale | AssetClassReduction.fs | **fails**: "no Forced Equity Sale in 2027-01" (cause C) |
| partly mirrored tax-deferred sale not a sale | AssetClassReduction.fs | **fails**: "no Forced Equity Sale in January 2027" (cause C) |
| exemplar monotone within noise | Sanity.fs | **fails**: Stress-free .100 (se .021) at $5 M to .045 (se .015) at $6 M (Vanguard, −0.3, 2033-01, 200 Lives) |
| ample money: every candidate passes | Sanity.fs | **fails**: at $3,750,000 all 24 (set, correlation, candidate) fail on the Stress-free share (0–31 of 100, at least 75 needed); bankruptcies 0–1, every replay passes |
| ample money: sales only from exhausted buckets | Sanity.fs | **fails**: 91,336 sales; the first five found (Vanguard, −0.3, 2030-07, Life 1, 2037–2039, the primary Person 62–64, so not the HSA) leave $80k–$188k in the cash and bond buckets, consistent with cause C |
| the eight pure-check names, the two report names, the four progress/stored names | Sanity.fs, Report.fs, MonteCarloResume.fs | **placeholders**, failing "needs Src: …" (below) |

With the HSA's stocks taken out of `stocksSold` (a scratch edit, reverted), the three HSA names pass; the
AssetClassReduction and Sanity names still fail, as `fes-trace.md` predicts (causes A, B and C).

### Sizes chosen (Sanity.fs), and why

A Life costs ~15–20 ms on one core; Lives run in parallel on the runner. Measured here on 4 cores: the REQ-MC-12.14
exemplar test 25 s, the two REQ-MC-12.15 tests 70 s together (they share one computation).

- **REQ-MC-12.14 on the exemplar:** candidate 2033-01 (the trace's), the deciding set (Vanguard), the first correlation
  value (−0.3), the Validation set, the Total search's pairs from $1 M to $8 M by $1 M, 200 Lives each. A $1 M step, not
  the configured $25,000, because adjacent $25,000 steps on 200 Lives cannot separate a real fall from noise; the claim
  is about adjacent amounts of the grid the test runs.
- **REQ-MC-12.15:** every Assumption Set (Vanguard, J.P. Morgan, BlackRock, Historical) and both correlation values, as
  the spec requires; three candidates rather than all 84: the first (2030-07, the longest retirement and the
  marketplace bridge), 2033-01 and 2037-01 (near the search end); 100 Validation Lives each, judged by REQ-MC-12.2's
  thresholds at that N (PassRule), and every qualifying replay. The amount is computed, not chosen: the least multiple
  of $250,000 at which each of those 2,400 Lives' first-year Net Need × (1 + the withdrawal tax rate) (the
  arrangement's year's need) is at most 3% of its countable wealth (the tested pair, which a rescaled Life holds in its
  own dollars): $3,750,000 today. The test asserts the bound holds at that amount. The FI test's orchestration is not
  used (it would add every sensitivity, the measurement and the report's Lives); the Lives come from the real runner
  and are judged by the spec's rules.
- *Exhausted*, for the second REQ-MC-12.15 name: at the end of the sale's month, household cash and every cash and bond
  holding outside the HSA total at most $1 (a December's RMD top-up, which reaches household cash after the month's
  outflows are funded, excluded). Each sale's Life is lived again here as the runner composes it, and its sales are
  asserted equal to the runner's before its months are read.

## Needs from Src

None of these exists at 51b889f; the fourteen names that need them are failing placeholders until it does. Any
signature that gives the same information will do; this is the most natural one the Src's types suggest.

1. **The wrong-way check, pure** (for the eight Sanity.fs pure-check names), after `FiTest` (it reads `PointResult`):

   ```fsharp
   type WrongWayShare =
       | BankruptcyShare     // rose by more than two standard errors of the difference
       | StressFreeShare     // fell by more than two standard errors of the difference
   type WrongWayStep =
       { share: WrongWayShare
         lowerAmount: float<usdToday>
         higherAmount: float<usdToday>
         lowerShare: float              // p at the lower amount
         lowerStandardError: float      // √(p(1 − p)/n), n = that point's livesSimulated
         higherShare: float
         higherStandardError: float }
   /// points ascending by amount: every adjacent pair, both shares.
   val wrongWaySteps : FiTest.PointResult[] -> WrongWayStep list
   ```

2. **Over a Run's results** (for "compared only within one candidate, set, correlation value and Future set"):

   ```fsharp
   type WrongWayAt =
       { candidate: Month.Month
         scope: Scope                   // set, correlation value, search kind, variant
         futureSet: FutureSetId
         step: WrongWayStep }
   val wrongWayStepsOf : FiTest.FiTestResult -> WrongWayAt list
   ```

3. **The Run's report** (Report.fs names): a section listing each `WrongWayAt` with its candidate, set, correlation
   value, Future set, both amounts, both shares and their standard errors, and saying none when the list is empty; the
   report writer's input carrying the list.
4. **`progress`** (MonteCarloResume.fs names): the same list computed from the stored grid points of the units done,
   in the text (marked provisional) and in `--json`, e.g. a `wrongWaySteps` array of objects with `candidate`,
   `assumptionSet`, `correlation`, `futureSet`, `searchKind`, `share`, `lowerAmount`, `higherAmount`, `lowerShare`,
   `lowerStandardError`, `higherShare`, `higherStandardError`, `provisional`.
5. **On stored results** (the last MonteCarloResume.fs name): a function over a stored Run's grid-point rows
   (`MonteCarloResults.GridPoint`) giving the same list, which the report's section must equal.

## Spec findings (step 10)

- **F3-S6 The Future set in REQ-MC-12.14 is always Validation in practice.** The grid is searched on the validation set
  (REQ-MC-12.6); the test set is measured at one amount, the Requirement, so it has no adjacent pairs. "Future set" in
  the check, the report and `progress` names one value.
- **F3-S7 REQ-MC-12.15 fails on the exemplar today, by causes beyond the ruling.** At $3,750,000 (3% of countable
  wealth) the Stress-free share is 0–31% across sets and candidates, against 75% needed; bankruptcies are 0–1 in 100.
  With the HSA fixed the trace (`fes-trace.md`) expects A, B and C to remain; the first sales the test finds not from
  exhausted buckets fall before 65 with the buckets far from empty, consistent with C (unmirrored stocks paid for the bucket rule's bonds). Fixing C is in the ruling
  (F3-2); A and B wait on Dan and Hobson.

# REQ-MC-9.14 withholding

Named from `Specs/Behavioral/MonteCarlo.md` alone at 981b73d (§1 *Forced Equity Sale* as edited by F3-6, REQ-MC-9.2,
9.5, 9.9, 9.14, 10.1) and `Architecture/MonteCarlo/spec-edits.md` F3-5 and F3-6, with `fes-trace.md` as background only,
before any Src body was read (only type and function signatures, to place each test). Committed as failing
placeholders (`Assert.Fail "placeholder: not yet written"`).

| Name | File |
|---|---|
| `REQ-MC-9.14 from 65, of a month's planned part beyond its outflows, the plan's withholding share of that excess is withheld into household cash and only the rest is reinvested in the brokerage` | PlanFunding.fs |
| `REQ-MC-9.14 between 59½ and 65, of a month's planned part beyond its outflows, the plan's withholding share of that excess is withheld into household cash and only the rest is reinvested in the brokerage` | PlanFunding.fs |
| `REQ-MC-9.14 a month whose planned part is wholly used by its outflows withholds nothing: household cash keeps no withheld tax and nothing is reinvested` | PlanFunding.fs |
| `REQ-MC-9.14 of a month's planned part that exceeds its outflows, only the excess is withheld from: the withheld tax is the share times the planned part less the outflows, not the share times the whole planned part` | PlanFunding.fs |
| `REQ-MC-9.14 the withheld tax is part of the month's tax-deferred distribution, not added to it: the distribution is the planned part, whatever the withholding share` | PlanFunding.fs |
| `REQ-MC-9.14 of December's RMD top-up, the plan's withholding share is withheld into household cash and only the rest is bought into the brokerage, adding only that rest to cost basis` | PlanFunding.fs (moved at step 10 from RmdConversion.fs, which compiles before AnnualPlan.fs's harness) |
| `REQ-MC-9.14 every month's excess and December's RMD top-up in one plan year are withheld from at the same share, the plan's withholding share` | RetirementLife.fs |
| `REQ-MC-9.14 under the estimate, the withholding share is the year's estimated tax less the estimated tax of the same year without the plan's expected excess and RMD top-up, divided by that expected excess and top-up` | AnnualPlanEstimate.fs |
| `REQ-MC-9.14 under the projection, the withholding share is the year's projected tax less the projected tax of the same year without the plan's expected excess and RMD top-up, divided by that expected excess and top-up` | AnnualPlan.fs |
| `REQ-MC-9.14 under the estimate, a plan expecting no planned withdrawal beyond the outflows and no RMD top-up has a withholding share of zero` | AnnualPlanEstimate.fs |
| `REQ-MC-9.14 under the projection, a plan expecting no planned withdrawal beyond the outflows and no RMD top-up has a withholding share of zero` | AnnualPlan.fs |
| `REQ-MC-9.14 a marginal tax greater than the expected excess and top-up gives a withholding share of exactly 1` | AnnualPlan.fs |
| `REQ-MC-9.14 a marginal tax below zero gives a withholding share of exactly 0` | AnnualPlan.fs |
| `REQ-MC-9.14 REQ-MC-11.1 in a month deeper in Drawdown than the configured depth whose outflows household cash meets, a planned part's excess sold from stocks, its withheld tax and its reinvestment in brokerage stocks are not a Forced Equity Sale` | RetirementLife.fs |
| `REQ-MC-9.14 REQ-MC-11.1 in a month deeper in Drawdown than the configured depth with the cash and bond buckets exhausted, the planned move's reinvestment in brokerage stocks does not net against the stocks the bucket rule spends: the Forced Equity Sale's amount is the bucket rule's stocks alone` | RetirementLife.fs |
| `REQ-MC-9.14 REQ-MC-11.1 in a December deeper in Drawdown than the configured depth, an RMD top-up sold from stocks, its withheld tax and its reinvestment in the brokerage are not a Forced Equity Sale` | RetirementLife.fs |
| `REQ-MC-9.14 REQ-MC-11.1 in a December deeper in Drawdown than the configured depth with the cash and bond buckets exhausted, stocks sold to fund the true-up beyond the tax withheld and paid are a Forced Equity Sale of that amount` | RetirementLife.fs |
| `REQ-MC-9.14 REQ-MC-11.1 a Life whose only equity sales in months deeper in Drawdown than the configured depth are planned moves (excess or RMD top-up, withheld tax, reinvestment), not bankrupt and with Funded Ratio never below K, is Stress-free` | RetirementLife.fs |

18 names, all isolated.

## Name review (step 7), REQ-MC-9.14

**Not independent**, as before: this session had no tool to spawn a separate grader agent, so the grader prompt was
applied by the test agent to its own names. An independent pass is still owed.

1. *Withheld into household cash* — first drafted as "the excess is withheld at the plan's share", which a test
   checking only the brokerage satisfies. Now names both destinations: the share into household cash, only the rest
   reinvested.
2. *Only the excess* — a name saying the share is withheld would pass an implementation withholding from the whole
   planned part when the outflows are zero. Added the sibling with outflows using part of the planned part, stating
   the amount (share × (planned part − outflows)), and the no-excess sibling (nothing withheld, nothing reinvested).
3. *Not grossed up* — the withholding could be added on top of the distribution. Named that the distribution stays
   the planned part.
4. *The share's formula* — one name per method, parallel in shape; the zero case one name per method, parallel.
5. *Clamp* — "clamped to [0, 1]" is satisfiable by any share in range; named each bound as an exact value from a
   marginal tax outside it. Whether either is reachable from a plan is a spec finding (S-W3).
6. *Both sides* (F3-6) — "the planned move is not a Forced Equity Sale" alone is one-sided: an implementation that
   nets the reinvestment against a genuine bucket-rule sale passes it. Added the sibling asserting the sale's amount
   is the bucket rule's stocks alone in a month that also has a planned move.
7. *True-up beyond the withheld tax still counts* — names the cause (buckets exhausted) and the amount.

Clauses deliberately left unnamed:
- "into household cash, from which the year's tax is paid": household cash funds a month's outflows, the instalment
  among them, before any account (REQ-MC-9.2 *Funding a month*, already tested); a withheld dollar is household cash.
- "A December true-up beyond what was withheld and paid is funded by the order as any outflow is": the funding is
  REQ-MC-7.9's, already tested; only its Forced Equity Sale consequence is named here.
- The *Why* and the rejected options: not behaviour.

## Step 9, REQ-MC-9.14 (Src read at 981b73d)

Read: `Funding.fundMonth` (the planned part, `withdrawSpending`, `reinvest`), `Rmd.topUp`, `RetirementMonth.rmdTopUp`,
`MonthSequence.decemberBeforeSettlement`, `AnnualPlan` (`Plan`, `valuesFor`, `monthPlan`, `makeWith`'s shape),
`PlanValues`, `ForcedEquitySale.judge`, `RetirementLife.equityTraded` and `live`. Nothing suggests a committed name is
aimed wrong. What the reading changed in *how*, not *what*:

- Today the excess is sold from stocks and the same amount bought in the brokerage, so the planned move nets to zero
  in `equityTraded`, and December's top-up is not in the test at all. The planned-move Forced Equity Sale names
  therefore pass on today's Src; they are there to fail an implementation that withholds without taking the move out
  of the test (seen: below). The "both sides" name's case is the one where a half-done exclusion (the sale taken out,
  the reinvestment left in) makes the reinvestment net against the bucket rule's stocks.
- A planned-move test cannot use `stocksSold > 0` to show the excess was sold from stocks: a correct implementation
  may well leave the planned move out of `stocksSold`. The tests show it instead by construction (the IRAs hold only
  stocks) and by `plannedWithdrawalTaken` / `reinvested` / `rmdTopUp.total`.
- The RMD name moved to PlanFunding.fs: the share has to reach December through the plan, and AnnualPlan.fs's harness
  (`planAt`, `liveYear`) compiles after RmdConversion.fs.

## Step 10, REQ-MC-9.14: what is written, and how each stands on the Src at 981b73d

| Name (short) | File | On 981b73d |
|---|---|---|
| from 65, share of the excess withheld into household cash, rest reinvested | PlanFunding.fs | **placeholder**, fails "needs Src: AnnualPlan.Plan.withholdingShare, Funding.FundedMonth.withheld" |
| between 59½ and 65, likewise | PlanFunding.fs | **placeholder**, same |
| planned part wholly used by outflows: nothing withheld | PlanFunding.fs | **placeholder**, same |
| only the excess is withheld from | PlanFunding.fs | **placeholder**, same |
| the withheld tax is inside the distribution | PlanFunding.fs | **placeholder**, same |
| December's RMD top-up: share withheld, rest bought, basis only the rest | PlanFunding.fs | **placeholder**, also `Rmd.TopUp.withheld` |
| the same share every month and on the top-up | RetirementLife.fs | **placeholder**, all three fields |
| the estimate's share is the marginal tax on the expected excess and top-up | AnnualPlanEstimate.fs | **placeholder**, `withholdingShare` |
| the estimate's share is zero with nothing expected | AnnualPlanEstimate.fs | **placeholder**, `withholdingShare` |
| the projection's share is the marginal tax on the expected excess and top-up | AnnualPlan.fs | **placeholder**, `withholdingShare` |
| the projection's share is zero with nothing expected | AnnualPlan.fs | **placeholder**, `withholdingShare` |
| a marginal tax above the expected amount gives exactly 1 | AnnualPlan.fs | **placeholder**, `AnnualPlan.withholdingShareOf` |
| a negative marginal tax gives exactly 0 | AnnualPlan.fs | **placeholder**, `AnnualPlan.withholdingShareOf` |
| excess sold, tax withheld, rest reinvested in a deep Drawdown: not a Forced Equity Sale | RetirementLife.fs | passes (the move nets to zero today) |
| the reinvestment does not net against the bucket rule's stocks | RetirementLife.fs | passes (net = outflows today) |
| December's RMD top-up in a deep Drawdown: not a Forced Equity Sale | RetirementLife.fs | passes (the top-up is outside the test today) |
| true-up beyond the withheld tax, buckets exhausted: a Forced Equity Sale of that amount | RetirementLife.fs | passes (the settlement's sale counts today) |
| a Life whose only deep-Drawdown sales are planned moves is Stress-free | RetirementLife.fs | passes |

Every placeholder's full body is in the test file, commented, under its `Assert.Fail "needs Src: …"` line: delete that
line and uncomment the body (and, in PlanFunding.fs, the `share` / `withShare` helpers above them). Each body was
compiled and run against a scratch Src carrying the fields (reverted; `git status` clean under `Src/`): see
f3-seen-to-fail.md.

### The expected shares (AnnualPlan.fs, AnnualPlanEstimate.fs), by hand

Both 65 or older, no benefit, the bracket fill to the 10% bracket (W = 74,200), Floor 2,000 a month, no household
cash, IRA 1,000,000; M January's Medicare premiums for both (read from January's outflows with nothing planned). Tax by
`ordinaryTax2027` (MonteCarloRules.md, 2027: federal and North Carolina): T = tax(74,200) = 4,259.63. Need = 12 ×
(2,000 + M) + T; the expected excess E = W − need; no RMD. Share = (T − tax(need)) / E ≈ 0.0990 (against the average
rate 0.057). The same figures under both methods: under the projection each month's planned part W / 12 less its
outflows 2,000 + M + T / 12 is its excess.

## Needs from Src (REQ-MC-9.14)

None exists at 981b73d. Names as the brief gave them, plus one pure function for the clamp:

1. `AnnualPlan.Plan.withholdingShare: float` — the plan's share, 0..1, 0 when nothing is expected beyond the outflows.
   It must reach the month's funding and December's top-up from the plan (the tests set it on the plan record and
   read it through `AnnualPlan.monthPlan`, e.g. by a `PlanValues.withholdingShare` that `valuesFor` fills).
2. `Funding.FundedMonth.withheld: float<usd>` — the tax withheld that month from the planned excess. The tests take
   **`FundedMonth.reinvested` to be what is bought into the brokerage (the excess less the withheld tax)**, so that
   withheld + reinvested is the month's excess; if the developer keeps `reinvested` as the whole excess, the "same
   share" body must read the excess as `reinvested` alone.
3. `Rmd.TopUp.withheld: float<usd>` — the tax withheld from December's top-up.
4. `AnnualPlan.withholdingShareOf (taxWith: float<usd>) (taxWithout: float<usd>) (expected: float<usd>) : float` —
   (taxWith − taxWithout) / expected held to [0, 1], 0 when expected is 0. Any pure function that is the plan's own
   share calculation will do; the two clamp names need one, since no plan the tests can build reaches either bound
   (S-W3).

Tests outside this pass that will need the developer's hand when REQ-MC-9.14 lands (not edited here):

- record constructions that gain a field: `AnnualPlan.fs` `scriptedStart` (`{ planOf c with … }` is fine, but any full
  `Plan`, `PlanValues`, `FundedMonth` or `TopUp` literal in the tests will not compile);
- `PlanFunding.REQ-MC-9.5 from 65, a month's planned part beyond its outflows is reinvested in the brokerage, raising its
  balance by the excess` and `RmdConversion.REQ-MC-9.9 the part of a December distribution beyond the year's outflows is
  bought into the brokerage, adding its amount to cost basis`: both assert the whole excess / distribution is bought.
  Under REQ-MC-9.14 only the rest is, whenever the plan's share is above 0. They pass a share of 0 only if the plan
  they use (or, for `Rmd.topUp` called directly, its default) has none; otherwise they should become "the rest".
- `AssetClassReduction.REQ-MC-9.5 REQ-MC-10.4 … the excess taken from the account's stocks and reinvested as brokerage
  stocks, leaving the household's stocks unchanged` (`reinvested` 2,000, brokerage stocks 2,000): true only at share 0.
- `RetirementLife.REQ-MC-7.1 a required minimum distribution topped up in December counts toward the cash bucket that
  December's refill fills`: its expected cash bucket (target − true-up) counts household cash, which now also holds the
  withheld tax.
- **LifeExactness**: REQ-MC-9.14 changes what a Life does under both plan methods (cash withheld, less bought, a
  different Forced Equity Sale record), so the recorded hash will change. Not edited; it is the developer's to re-record
  under REQ-MC-13.3.

## Spec findings (REQ-MC-9.14)

- **S-W1 Which bands withhold.** REQ-MC-9.14 defines the excess as "what a planned withdrawal draws beyond the month's
  outflows (its excess, REQ-MC-9.5)". REQ-MC-9.2 *Funding a month* reinvests a 59½-to-65 month's unused planned part
  too. The names take the definition, not the citation: the 59½–65 excess is withheld from as well (the stricter
  reading; one name, PlanFunding.fs). If Hobson means from 65 only, that name flips to "withholds nothing".
- **S-W2 What "expected excess" is under the estimate.** The estimate has no months, only the year's need met first by
  the planned withdrawal. The tests read the expected excess as W − (the part of the year's need the planned withdrawal
  meets) and the expected top-up as the RMD the plan distributes in December (REQ-MC-9.2 *How the estimate computes
  these*). Under the projection, as the sum of the projected months' excesses and December's projected top-up. Worth a
  sentence in the spec.
- **S-W3 The clamp is unreachable from a plan, as far as the tests can see.** Removing income cannot raise the year's
  tax under these rules (no credit is part of "tax"), so a share below 0 needs a tax calculation with a cliff; above 1
  needs a marginal rate over 100%. Neither arises in the rules data. Tested as a pure function; the spec's clamp is a
  guard, and the names say so by naming a marginal tax, not a household.
- **S-W4 The projection meets itself.** Under `projection` the plan runs the Life's own rules, REQ-MC-9.14 included:
  the projected months withhold at the plan's share, which the projection is computing. Withholding moves cash, not
  income, so the year's tax should not depend on it; but the expected excess can (withheld cash pays later months'
  outflows first, so later planned parts carry more excess). The share should be fixed from the previous iteration, and
  the spec does not say which. The tests' case (household cash zero, months alike) is insensitive to it only to the
  extent the withheld cash does not change later months' excess; it does, slightly, so the projection test's 0.0005
  tolerance may need Hobson's reading. Flagged, not assumed.
- **S-W5 The planned move's sale is not observable as "stocks sold" any more.** §1 leaves the move out "on both sides";
  nothing records it elsewhere. A Life record of the planned move's stock sale and purchase (or of `withheld`, which
  this pass asks for) is the only way a test can show the move happened in a deep Drawdown without reading internals.

# REQ-MC-12.14 wrong-way check: the bodies (Src read at 70f505b)

Read: `Sanity` (`standardError`, `differenceError`, `wrongWayStepsIn`, `wrongWaySteps`, `wrongWayStepsOf`),
`MonteCarloResultsConverters` (`WrongWayStepAt`, ``convert [GridPoint list] to [WrongWayStepAt list]``,
`MonteCarloReport.wrongWaySteps`), `MonteCarloReportWriter.sanitySection`, `MonteCarloProgressWriter` (`wrongWayLine`,
`toText`, `toJson`), `MonteCarloRoutes.progress`. Nothing suggests a committed name is aimed wrong; no name changed.
How each is reached:

- The eight Sanity.fs names call the check on invented `PointResult`s (`Sanity.wrongWaySteps`) or, for "compared only
  within one candidate…", on a real `FiTestResult` made by `FiTest.run` with stand-in Lives (`FiTestStubs`), whose
  outcomes make every series flat but one, so any comparison across candidates, sets or correlation values names steps
  that are not there. Each expected share and standard error is worked by hand in the test's comment. The boundary
  names use a move of exactly two standard errors of the difference that is exact in floating point (10 → 20 bankrupt
  of 100: 0.1 = 2 × √(0.03² + 0.04²)), and a sibling one Life past it to show the line is live.
- The two Report.fs names write the report from stored grid points through the report's own reading
  (``convert [GridPoint list] to [WrongWayStepAt list]``) and read the "More money never worse" section's table.
- The four MonteCarloResume.fs names run on Runs made through the Run's routes: the shared Run whose Available
  ceiling's Lives are made bankrupt (a real wrong-way step), a Run whose first four Lives at that ceiling are made
  bankrupt (a wrong-direction move within noise), and, for the report, a Run stopped after its first unit with the
  ceiling made bankrupt and resumed to its end. The expected steps are worked in the test from the stored grid points
  by REQ-MC-12.14's formula (`Resume.wrongWayFound`), not taken from the Src's check.

| Name (short) | File | On 70f505b |
|---|---|---|
| bankruptcy share rising beyond noise is named, with amounts, shares and errors | Sanity.fs | passes |
| Stress-free share falling beyond noise is named, likewise | Sanity.fs | passes |
| bankruptcy share rising two errors or less is not named | Sanity.fs | passes |
| Stress-free share falling two errors or less is not named | Sanity.fs | passes |
| right-way moves are not named | Sanity.fs | passes |
| the standard error and the difference's | Sanity.fs | passes |
| an amount decided early is judged on its own Lives | Sanity.fs | passes |
| compared only within one series, each step carrying its series | Sanity.fs | passes |
| the report names every wrong-way step with its candidate, set, correlation, **Future set**, amounts, shares, errors | Report.fs | **fails**: the section does not name the Future set (F3-S8); the rows (month, set, search, correlation, share, both amounts, both shares and errors) pass |
| the report names no step when every share moves the right way or within noise | Report.fs | passes |
| progress names every wrong-way step, marked provisional | MonteCarloResume.fs | passes |
| progress names no step when shares move the right way or within noise | MonteCarloResume.fs | passes |
| progress --json holds the same steps as the printed progress | MonteCarloResume.fs | passes |
| a completed Run's report names exactly the steps on its stored grid points | MonteCarloResume.fs | passes |

## Renegotiated

- **`RetirementLife.REQ-MC-7.1 a required minimum distribution topped up in December counts toward the cash bucket that
  December's refill fills` → `REQ-MC-7.1 REQ-MC-9.14 a required minimum distribution topped up in December, with the
  tax withheld from it, counts toward the cash bucket that December's refill fills`.** On 70f505b it failed
  (`Expected: 0 / Actual: 15153.837328`). Worked from the code: in its case (Floor 2,000, the Persons paid about 4,034
  a month of Social Security on the earnings the harness gives the working years) the Net Need of 2039 is **zero**
  (Social Security exceeds the Floor and Medicare), so December 2038's refill target was 0 and the refill placed
  nothing; the true-up was 0. The old test passed only because household cash was empty, never because the top-up
  counted: it was vacuous. Under REQ-MC-9.14 household cash at December's end holds November's 12,129.57 (the tax
  withheld from the months' planned excesses that Social Security left unspent) + December's income 4,034.03 − the
  4,220.14 of December's outflows it paid + 1,274.56 withheld from December's excess + 1,935.82 withheld from the
  top-up = 15,153.84; the refill (target 0) never lowers the bucket. The claim is unchanged and now reached: a Floor of
  15,000, a tested pair of 2,000,000, stocks −5% in February 2038 and +6% in December (a new Peak), so the cash bucket
  is spent through the year and refilled in December, with the top-up's withheld tax (8,977.18) in household cash
  before the refill. Asserted: a top-up, tax withheld from it, a cash target above zero, a refill that places cash, and
  the bucket after the settlement = target − true-up (162,560.58). With the refill not counting household cash (a
  scratch Src edit) the bucket is target − true-up + 8,977.18, the withheld tax.
- **`MonteCarloResume.REQ-MC-13.7 progress --json writes JSON holding the same units, hours left, figures and provisional
  marks as the printed progress`: body extended, name unchanged.** On 70f505b it failed because the printed progress
  now ends with REQ-MC-12.14's line(s) ("Provisional: more money never worse: no wrong-way step", or one line per
  step) and its JSON-to-text reconstruction had no such part. The reconstruction now adds them from the JSON's
  `wrongWaySteps` (the same builder as the REQ-MC-12.14 `--json` test). Its claim is unchanged.

## Src findings (step 10, REQ-MC-12.14)

- **F3-S8 The report's wrong-way table does not name the Future set.** The name requires each step's Future set; the
  section's table has Month, Set, Search, Correlation, Share and the two amounts with their shares and errors, and its
  text never says the steps are on the validation set (`progress` does: "…, Validation: …" and `futureSet` in
  `--json`). The test fails on that clause alone. A column, or a sentence saying the grid (and so every step) is on the
  validation Future set (F3-S6), would meet it: with "each found on the validation Future set." added to the
  section's sentence (scratch, reverted) the test passes.
- **F3-S9 (observation for Hobson, on cause B) December's top-up tax is still paid from the buckets during the year.**
  In the renegotiated case the true-up after December's top-up is 0.24, with 8,977.18 withheld from the top-up: the
  year's instalments, sized from the plan's tax (which expects the top-up), had already paid the top-up's tax, monthly,
  by the order and the bucket rule. The December withholding arrives after that tax is paid; it lands in household
  cash and lowers December's refill by the same amount. For a month's excess the withheld tax pays the next month's
  instalment, so the lag is a month; for the top-up it is the whole year. If the Stress-free share still falls with
  wealth after the fixes, this is where to look: in a deep Drawdown with the buckets exhausted, the instalments that
  carry the top-up's tax are still funded by equity and counted.
- The correlation in the report's wrong-way table is written `-0.3` (ASCII hyphen), where the report's other tables
  write `−0.3`. Not asserted either way; noted for consistency.

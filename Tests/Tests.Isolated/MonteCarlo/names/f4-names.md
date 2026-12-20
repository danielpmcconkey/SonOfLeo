# Fourth build (montecarlo-build-4) — names

Named from `Specs/Behavioral/MonteCarlo.md` alone (as edited at 736e86f: §1 *Funded Ratio* and *Available funds*,
REQ-MC-3.19, 3.22, 7.2, 9.2 *Age bands* and the estimate, 9.3, 9.5, 9.11, 12.4, 12.5, 12.14, 12.15) and
`Architecture/MonteCarlo/spec-edits.md` *Fourth build* F4-1 to F4-9, before any Src body or existing test body was read
(module, file and function names and existing test-name strings were looked up to place each test). Each name is
committed as a failing placeholder (`Assert.Fail "placeholder: not yet written"`). Files are under
`Tests/Tests.Isolated/MonteCarlo/` unless marked `Tests.Integrated/`.

| Name | File | REQ / source |
|---|---|---|
| `REQ-MC-3.22 REQ-MC-12.4 with no grid bands given, the grid steps by $25,000 from zero to $1,000,000 and by $50,000 from $1,000,000 to the ceiling` | HouseholdConfiguration.fs | 3.22; 12.4 bands default (F4-1) |
| `REQ-MC-3.22 REQ-MC-12.4 given grid bands are the values used, replacing the default bands` | HouseholdConfiguration.fs | 3.22; 12.4 bands (F4-1) |
| `REQ-MC-3.22 REQ-MC-12.4 with no Available ceiling given, the Available search's ceiling is the configured ceiling` | HouseholdConfiguration.fs | 3.22; 12.4 Available ceiling default (F4-2) |
| `REQ-MC-3.1 REQ-MC-12.4 an empty list of grid bands fails the Run before any Life is simulated with an error naming the grid's bands` | HouseholdConfiguration.fs | 3.1; 12.4 fault: empty (F4-1) |
| `REQ-MC-3.1 REQ-MC-12.4 a grid band whose end is not above the end before it, or above zero for the first band, fails the Run before any Life is simulated with an error naming that band` | HouseholdConfiguration.fs | 3.1; 12.4 fault: ends not increasing from above zero (F4-1) |
| `REQ-MC-3.1 REQ-MC-12.4 a last grid band that gives an end fails the Run before any Life is simulated with an error naming the last band` | HouseholdConfiguration.fs | 3.1; 12.4 fault: last band gives an end (F4-1) |
| `REQ-MC-3.1 REQ-MC-12.4 a grid band before the last that gives no end fails the Run before any Life is simulated with an error naming that band` | HouseholdConfiguration.fs | 3.1; 12.4 fault: earlier band gives none (F4-1) |
| `REQ-MC-3.1 REQ-MC-12.4 a grid band whose step is zero or less fails the Run before any Life is simulated with an error naming that band's step` | HouseholdConfiguration.fs | 3.1; 12.4 fault: step of zero or less (F4-1) |
| `REQ-MC-12.4 the grid's amounts are zero, then for each band its start plus each multiple of its step up to and including its end, then the ceiling, and no other amount` | Search.fs | 12.4 The grid (F4-1) |
| `REQ-MC-12.4 a band starting at an end that is not a multiple of its own step takes its amounts as that start plus multiples of its step, not as multiples of its step` | Search.fs | 12.4 The grid; F4-1 build's words (start plus each multiple) |
| `REQ-MC-12.4 no grid amount but the ceiling lies at or above the ceiling and no amount appears twice, even where a band's end equals or passes the ceiling` | Search.fs | 12.4 The grid: below the ceiling, then the ceiling (F4-1) |
| `REQ-MC-12.4 with two bands, a candidate that passes at every amount from one inside the second band has as its Requirement the least such second-band amount, not a multiple of the first band's step` | Search.fs | 12.4 every rule walks these amounts (F4-1) |
| `REQ-MC-12.4 the Available search tests no grid amount above the Available ceiling, while the Total search tests every grid amount to the ceiling` | Search.fs | 12.4 The ceilings (F4-2) |
| `REQ-MC-12.4 an Available search failing at the Available ceiling reports the Available Requirement unreachable at the Available ceiling, and the candidate keeps its Total Requirement` | Search.fs | 12.4 Unreachable: the other search unaffected (F4-2) |
| `REQ-MC-12.4 a Total search failing at the ceiling reports the Total Requirement unreachable at the ceiling, and the candidate keeps its Available Requirement` | Search.fs | 12.4 Unreachable: the other search unaffected (F4-2, sibling) |
| `REQ-MC-12.4 where the Projected Split's locked funds are zero, the one search runs to the ceiling and its Requirement is the Available Requirement when at or below the Available ceiling` | Search.fs | 12.4 The ceilings: one search serves both (F4-2) |
| `REQ-MC-12.4 where the Projected Split's locked funds are zero and the one search's Requirement is above the Available ceiling, the Available Requirement is unreachable at the Available ceiling and the Total Requirement is that Requirement` | Search.fs | 12.4 The ceilings: one search serves both, above the Available ceiling (F4-2) |
| `REQ-MC-12.4 a candidate is reachable when both its Requirements are under both correlation values, and unreachable when either Requirement is unreachable under either value` | Search.fs | 12.4 reachable (F4-2) |
| `REQ-MC-12.5 no position meets a candidate whose Available Requirement alone is unreachable, however large its available funds and countable wealth` | PathAndPosition.fs | 12.5 (F4-2) |
| `REQ-MC-12.14 two grid amounts that are not neighbours are named when a share moves the wrong way between them by more than two standard errors of the difference, though every neighbouring pair moves within it` | Sanity.fs | 12.14 every pair, not only neighbours (F4-3) |
| `REQ-MC-12.14 a pair's difference is the mean, over the Lives both amounts ran, of each Life's outcome at the higher amount less its outcome at the lower, and its standard error is the square root of the mean of their squares less the squared mean, over their count` | Sanity.fs | 12.14 The difference (F4-3) |
| `REQ-MC-12.14 a wrong-way move within two independent standard errors of the difference but beyond two paired standard errors is named` | Sanity.fs | 12.14 The difference: paired, not independent (F4-3) |
| `REQ-MC-12.14 REQ-MC-12.6 a pair one of whose amounts was decided early is judged over Lives 1 to the smaller of the two Life counts, no Life beyond it counted` | Sanity.fs | 12.14 The difference; 12.6 (F4-3) |
| `REQ-MC-12.14 a pair in which either amount ran no Life is not judged and never named` | Sanity.fs | 12.14 A pair in which either amount ran no Life (F4-3) |
| `REQ-MC-12.14 the Run's report says its wrong-way check used the independent error when the stored Run holds no per-Life outcomes, and says nothing of it when it holds them` | Report.fs | 12.14 fallback: the report says so (F4-3) |
| `REQ-MC-14.1 REQ-MC-12.4 a candidate with only its Available Requirement unreachable is reported with that Requirement unreachable at the Available ceiling, naming the ceiling, beside its Total Requirement amount` | Report.fs | 14.1; 12.4 Unreachable at that ceiling (F4-2) |
| `REQ-MC-14.7 grid bands and an Available ceiling the configuration omitted are printed at their defaults, marked default` | Report.fs | 14.7; 3.22 defaults (F4-1, F4-2) |
| `REQ-MC-7.2 a Person who claims own before the worker is entitled has own reduced at the worker rate for own start month, and the excess, from the worker's start month, reduced at the spousal rate for that later month` | SocialSecurity.fs | 7.2 each part reduced for its own start month (F4-6) |
| `REQ-MC-3.19 a bonus paid before the Retirement Date adds its pre-tax deferral back into that year's earnings` | TaxSettlement.fs | 3.19 deferrals from the bonus added back (F4-7) |
| `REQ-MC-3.19 HSA contributions are not added back: while the Retirement Date's year's earnings are below the wage base, raising the HSA contribution lowers them by exactly the extra contribution` | TaxSettlement.fs | 3.19 HSA not added back (F4-7) |
| `REQ-MC-3.19 a Retirement Date's year whose wages are below the wage base but exceed it with the pre-tax deferrals added back records earnings of exactly the wage base` | TaxSettlement.fs | 3.19 capped at the wage base, after the add-back (F4-7) |
| `REQ-MC-3.19 REQ-MC-7.10 adding the pre-tax deferrals back to the earnings record leaves the Retirement Date's year's REQ-MC-7.10 taxable wages net of those deferrals, unchanged` | TaxSettlement.fs | 3.19; 7.10 income for tax unchanged (F4-7) |
| `REQ-MC-11.1 before the month a Person's Medicare begins, the Funded Ratio takes that Person's marketplace premium at full price, the month's age-21 benchmark premium times the age-curve ratio for the Person's age in each later month` | FundedRatio.fs | §1 Funded Ratio, Healthcare in the present value (F4-8) |
| `REQ-MC-11.1 from the month a Person's Medicare begins, the Funded Ratio takes that Person's Part B and Part D premiums with no surcharge and their supplemental coverage, and no marketplace premium` | FundedRatio.fs | §1 Funded Ratio, Healthcare in the present value (F4-8) |
| `REQ-MC-11.1 the Funded Ratio moves each Person to Medicare at their own Medicare month: with one Person on Medicare, it holds the other's marketplace premium only until the other's Medicare month` | FundedRatio.fs | §1 Funded Ratio, Healthcare in the present value (F4-8) |
| `REQ-MC-11.1 the Funded Ratio takes each Person's out-of-pocket costs in every month to the Horizon, before and after their Medicare month` | FundedRatio.fs | §1 Funded Ratio, Healthcare in the present value (F4-8) |
| `REQ-MC-11.1 a premium a Person does not pay yet enters the Funded Ratio at the level the Life's rules give it in the month, grown from there at expected inflation plus the medical trend` | FundedRatio.fs | §1 Funded Ratio, Healthcare in the present value (F4-8) |
| `REQ-MC-9.2 under the projection, in the year the primary Person reaches 65, the 59½-to-65 part of the planned withdrawal is the year's need times the months before 65 over the plan's months, within the ACA room` | AnnualPlan.fs | 9.2 Age bands: the 59½–65 part (F4-5) |
| `REQ-MC-9.2 under the projection, the year's need split between the bands is the projected months' required outflows less what household cash and the HSA paid of them` | AnnualPlan.fs | 9.2 Age bands: the projection's need (F4-5) |
| `REQ-MC-9.2 REQ-MC-9.5 under the projection, in the year the primary Person reaches 65, the from-65 part is what fills the bracket beyond the 59½-to-65 part, and zero when that part alone reaches the bracket's top` | AnnualPlan.fs | 9.2 Age bands; 9.5 the from-65 part (F4-5) |
| `REQ-MC-9.2 in the year the primary Person reaches 65, the 59½-to-65 part is taken in equal monthly parts over the months before 65 only, and the from-65 part in equal monthly parts over the months from 65 only` | AnnualPlan.fs | 9.2 Age bands: each part over its band's months only (F4-5) |
| `REQ-MC-9.2 REQ-MC-9.7 in the year the primary Person reaches 65 with the spouse on the marketplace, the from-65 part is held to the ACA room the 59½-to-65 part leaves` | AnnualPlan.fs | 9.2 Age bands; 9.7 the room the 59½–65 part leaves (F4-5) |
| `REQ-MC-9.2 under the estimate, in the year the primary Person reaches 65, the 59½-to-65 part of the planned withdrawal is the need times the months before 65 over the plan's months, within the ACA room` | AnnualPlanEstimate.fs | 9.2 the estimate, split by months (F4-5) |
| `REQ-MC-9.2 REQ-MC-9.5 under the estimate, in the year the primary Person reaches 65, the from-65 part is what fills the bracket beyond the 59½-to-65 part, and zero when that part alone reaches the bracket's top` | AnnualPlanEstimate.fs | 9.2; 9.5 the from-65 part (F4-5) |
| `REQ-MC-9.2 under the estimate, in the year the primary Person reaches 65, each band's share of the need is met first by that band's part, and only what that part leaves is sold from the brokerage` | AnnualPlanEstimate.fs | 9.2 How the estimate computes: each share met first by that band's part (F4-5) |
| `REQ-MC-9.11 without the rollover, under the rule of 55, the earnings part of a withdrawal before 59½ from the Roth employer plan named for the primary Person's Roth deferrals is ordinary income with no additional tax` | RothHsa.fs | 9.11 rule of 55 reaches the designated Roth account (F4-9) |
| `REQ-MC-9.11 REQ-MC-9.8 without the rollover, under the rule of 55, a Roth employer plan other than the one named for the primary Person's Roth deferrals is never drawn before its owner is 59½` | RothHsa.fs | 9.11 it reaches no other Roth account; 9.8 (F4-9) |
| `REQ-MC-9.3 REQ-MC-9.11 without the rollover, before 59½, under the rule of 55 the primary Person's designated Roth employer plan is drawn only after the brokerage, the rule-of-55 employer plan and Roth IRA contribution basis are empty, and then funds the rest` | Funding.fs | 9.3 order: after Roth contribution basis (F4-9) |
| `REQ-MC-11.1 REQ-MC-9.11 without the rollover, a Retirement Date in or after the year the primary Person turns 55, with a plan permitting partial withdrawals, counts the designated Roth employer plan's whole balance in available funds` | RetirementLife.fs | §1 Available funds; 9.11 (F4-9) |
| `REQ-MC-11.1 REQ-MC-9.11 without the rollover, a Retirement Date before the year the primary Person turns 55 counts none of the designated Roth employer plan in available funds while its owner is under 59½` | RetirementLife.fs | §1 Available funds; 9.11 (F4-9, sibling) |
| `REQ-MC-13.7 REQ-MC-12.4 progress reports an Available Requirement unreachable at the Available ceiling, naming that ceiling, beside the candidate's Total Requirement` | Tests.Integrated/MonteCarloResume.fs | 13.7; 12.4 unreachable at that ceiling (F4-2) |
| `REQ-MC-13.7 REQ-MC-12.4 progress gives as a candidate's Requirement the stored second-band grid amount at and above which every grid amount passes, when the candidate passes for good only inside the second band` | Tests.Integrated/MonteCarloResume.fs | 13.7; 12.4 `progress` walks the banded grid (F4-1) |
| `REQ-MC-12.14 REQ-MC-13.7 progress on a stored Run holding no per-Life outcomes names its wrong-way pairs judged with the independent error, and says so` | Tests.Integrated/MonteCarloResume.fs | 12.14; 13.7 fallback says so (F4-3) |
| `REQ-MC-12.14 a stored Run's grid points read back each Life's bankruptcy and Stress-free outcome, Life by Life, as written` | Tests.Integrated/ResultsStore.fs | 12.14 per-Life outcomes stored (F4-3; spec-edits F4-3 reason) |

54 names: 50 isolated, 4 integrated.

Not named: the model version's move to 3.0 (REQ-MC-13.3 is in the spec's *Unenforceable* table; the existing
`REQ-MC-13.2 a Run records the model version's major and minor numbers` carries what can be tested). The rules data's
§8.5 row and its JSON source (F4-6) changed wording only; no value changed, so no name.

## Renegotiation list

Names are a contract, so every change is listed. Renames and retirements are made at step 10, not in this commit; the
existing tests are untouched here.

**Renamed** (old → new):

1. Search.fs `REQ-MC-12.4 the grid amounts are every multiple of the configured step from zero up to the ceiling and none
   above it` → `REQ-MC-12.4 with a single grid band, the grid amounts are every multiple of its step from zero up to the
   ceiling and none above it` (F4-1: no single configured step).
2. Search.fs `REQ-MC-12.4 when the step does not divide the ceiling the ceiling itself is a grid amount` →
   `REQ-MC-12.4 when the last band's amounts do not land on the ceiling, the ceiling itself is a grid amount` (F4-1).
3. HouseholdConfiguration.fs, the `REQ-MC-3.1 REQ-MC-3.22 for each item without a default (…)` name and the
   `REQ-MC-3.22 for each item without a default (…)` name: "the grid's step and ceiling" → "the grid's ceiling". The
   bands now have a default (F4-1); naming the step as default-less contradicts REQ-MC-3.22.
4. SocialSecurity.fs `REQ-MC-7.2 a Person entitled to both who claims own early receives own plus the reduced excess,
   which is below the larger of own and spousal` → `REQ-MC-7.2 a Person entitled to both who claims own early is paid own
   reduced at the worker rate plus the excess of half the worker's primary insurance amount over own primary insurance
   amount, reduced at the spousal rate` (F4-6: the "larger of" reading is gone; the excess is over own PIA).
5. SocialSecurity.fs `REQ-MC-7.2 a Person entitled to both whose delayed own benefit is below the spousal benefit
   receives the spousal benefit, which is below own plus the excess` → `REQ-MC-7.2 a Person entitled to both who delays
   own past full retirement age is paid own with delayed credits plus the unreduced excess of half the worker's primary
   insurance amount over own primary insurance amount, more than the spousal benefit alone` (F4-6: the old claim is
   reversed; the "smaller of" reading is gone).
6. TaxSettlement.fs `REQ-MC-3.19 REQ-MC-7.10 earnings for the Retirement Date's year equal the REQ-MC-7.10 wages paid
   before the Retirement Date: base salary less pre-tax plan and HSA contributions plus bonus and vesting proceeds` →
   `REQ-MC-3.19 REQ-MC-7.10 earnings for the Retirement Date's year equal the REQ-MC-7.10 wages paid before the
   Retirement Date with the employee's pre-tax plan deferrals from salary and bonus added back` (F4-7).
7. TaxSettlement.fs `REQ-MC-3.19 REQ-MC-7.10 while the Retirement Date's year wages are below the wage base, raising the
   pre-tax deferral percentage lowers that year's earnings by exactly the extra deferral` → `… raising the pre-tax
   deferral percentage leaves that year's earnings unchanged` (F4-7 reverses the claim).
8. AnnualPlan.fs `REQ-MC-9.2 REQ-MC-9.7 in the year the primary Person reaches 65 on the marketplace, the planned
   withdrawal is cut to the ACA room when the larger of need and bracket fill exceeds it` → `REQ-MC-9.2 REQ-MC-9.7 in the
   year the primary Person reaches 65 on the marketplace, a 59½-to-65 share of the need above the ACA room gives a
   59½-to-65 part of exactly the room and a from-65 part of zero` (F4-5).
9. AnnualPlanEstimate.fs `REQ-MC-9.2 under the estimate, the planned withdrawal is taken in equal monthly parts over the
   plan's months from 59½ and none in the months before` → `REQ-MC-9.2 under the estimate, in the year the primary
   Person reaches 59½, the planned withdrawal is taken in equal monthly parts over the plan's months from 59½ and none in
   the months before` (F4-5: in the year of 65 each part runs over its own band's months only, so the unscoped claim is
   false there).
10. Sanity.fs `REQ-MC-12.14 on adjacent grid amounts, a bankruptcy share that rises …` and `… a Stress-free share that
    falls …` → `REQ-MC-12.14 on any two of a search's grid amounts, a bankruptcy share that rises by more than two standard
    errors of the difference is named as a wrong-way pair with both amounts, both shares and their standard errors, and
    the difference and its standard error`, and the same for the Stress-free share falling (F4-3).
11. Sanity.fs `REQ-MC-12.14 a share's standard error is the square root of p(1 − p)/n over the n Lives it was measured on,
    and the difference's is the square root of the sum of the two squared standard errors` → `REQ-MC-12.14 a share's
    standard error is the square root of p(1 − p)/n over the n Lives it was measured on, and for a stored Run holding no
    per-Life outcomes the difference is the two shares' and its standard error the square root of the sum of their
    squared standard errors` (F4-3: the independent error is now only the fallback; the paired error has its own name).
12. Sanity.fs `REQ-MC-12.14 grid amounts are compared only within one candidate, Assumption Set, correlation value and
    Future set, and each named step carries …` → `… within one candidate, Assumption Set, correlation value, Future set
    and search, and each named pair carries its candidate, set, correlation value, Future set and search` (F4-3: "and
    search").
13. Sanity.fs `REQ-MC-12.14 on the invented exemplar, …, no adjacent pair of grid amounts moves …` → `REQ-MC-12.14 on the
    invented exemplar, on a fixed candidate, Assumption Set, correlation value, Future set and search, no pair of grid
    amounts moves the bankruptcy share up or the Stress-free share down by more than two paired standard errors of the
    difference` (F4-3).
14. Report.fs `REQ-MC-12.14 the Run's report names every wrong-way step with its candidate, …, both shares and their
    standard errors` → `REQ-MC-12.14 the Run's report names every wrong-way pair with its candidate, Assumption Set,
    correlation value, Future set, search, the two grid amounts, both shares and their standard errors, and the
    difference and its standard error` (F4-3).
15. Tests.Integrated/MonteCarloResume.fs `REQ-MC-12.14 REQ-MC-13.7 progress names every wrong-way step among the stored grid
    points with the two amounts, both shares and their standard errors, marked provisional` → `… names every wrong-way
    pair among the stored grid points with the two amounts, both shares and their standard errors, and the difference and
    its standard error, marked provisional` (F4-3).
16. Tests.Integrated/MonteCarloResume.fs `REQ-MC-12.14 REQ-MC-13.7 progress --json holds the same wrong-way steps, shares
    and standard errors as the printed progress` → `… holds the same wrong-way pairs, shares, differences and standard
    errors as the printed progress` (F4-3).

**Retired** (superseded by the new names shown):

17. FundedRatio.fs `REQ-MC-11.1 healthcare in the Funded Ratio grows at expected inflation plus the medical trend, with no
    age-curve change and no switch to Medicare in later months` — F4-8 replaces "this month's healthcare, grown for life".
    Superseded by the five FundedRatio.fs names above.
18. AnnualPlan.fs `REQ-MC-9.2 in the year the primary Person reaches 65, the planned withdrawal is the 59½-to-65 months'
    need when that exceeds the bracket fill` and
19. AnnualPlan.fs `REQ-MC-9.2 in the year the primary Person reaches 65, the planned withdrawal is the bracket fill when
    that exceeds the 59½-to-65 months' need` — F4-5 removes "the larger of". Superseded by the AnnualPlan.fs 59½-to-65
    part, from-65 part and monthly-parts names.
20. AnnualPlanEstimate.fs `REQ-MC-9.2 under the estimate, in the year the primary Person reaches 65, the planned withdrawal
    is the larger of the 59½-to-65 months' share of the need and the bracket fill` — the same. Superseded by the
    AnnualPlanEstimate.fs names above.

**Body renegotiated, name stands:**

21. Sanity.fs `REQ-MC-12.15 on the invented exemplar at a tested pair …, every Forced Equity Sale of every Retirement Life
    falls in a month whose household cash, cash and bonds outside the HSA are exhausted` (F4-4). The body measured
    *exhausted* at the month's end. It must now judge the buckets as the bucket rule sees them when it spends the stocks:
    before the month's tax withheld under REQ-MC-9.14 and December's settlement refund and credit arrive in household
    cash, with bonds the bucket rule spent but an unmirrored trade left in the holdings counted as spent.

**Kept, checked against the edits:** the 12.14 within-noise and right-way names, the report's and `progress`'s "names no
wrong-way step" names, and "exactly those the check finds on the Run's stored grid points" (the paired error changes the
threshold, not the claims); `REQ-MC-7.2 … whose own primary insurance amount exceeds half the worker's but whose early own
benefit is below the reduced spousal benefit receives own` (the law's "never below zero"); `REQ-MC-11.1 healthcare enters
the Funded Ratio at the month's full premium and costs, with no premium tax credit and no income-related surcharge`
(the month's level still); the Search.fs and Report.fs unreachable names (a candidate is still unreachable when its
Total search fails at the ceiling, or under either correlation value), `REQ-MC-12.5 no position meets an unreachable
candidate`, `REQ-MC-13.7 progress reports a finished candidate that does not pass at the ceiling under a correlation
value as unreachable`; `REQ-MC-9.2 REQ-MC-6.5 in the year the primary Person reaches 59½, the planned withdrawal is taken
in equal monthly parts over the months from 59½ and none in the months before` (projection; still true of the 59½
year); the RothHsa.fs names on the Roth employer plan without the rule of 55; the 9.3 rule-of-55 order names.

## Name review (step 7)

**Not independent.** As in the second and third builds, this session had no tool to spawn a separate grader agent, so the
grader prompt (`Skills/TestNameReview/references/grader-prompt.md`) was applied by the test agent to its own names. An
independent pass is still owed.

Findings, and what was done:

1. *Grid amounts* — first drafted as "the grid walks the configured bands", which names machinery. Now states the amounts
   exactly and closes with "and no other amount"; the build's reading of "multiples from the band's start" has its own
   name (a band whose start is not a multiple of its step), since only that case tells the two readings apart.
2. *Band faults* — the five faults each name their trigger and what the error names. Validation is one-sided alone (an
   implementation rejecting every list passes it); closed by `given grid bands are the values used` and the default,
   which must both be accepted.
3. *Requirement on the banded grid* — "the Requirement uses the bands" was satisfiable by any even step finer than both.
   Now: a Requirement inside the second band is a second-band amount, "not a multiple of the first band's step".
4. *Two ceilings* — each search's unreachable case has a sibling for the other search ("keeps its Total Requirement" /
   "keeps its Available Requirement"), so a candidate-wide unreachable fails one of them. The one-search case has both
   sides of the Available ceiling.
5. *12.14 every pair* — "compares every pair" is untestable as a count; the observable is a non-neighbour pair named
   while every neighbouring pair is within noise. *Paired error* — the formula alone could be met by the independent
   error on outcomes that happen to agree; the name that separates them is a move within two independent errors but
   beyond two paired ones. The early-decided clause and the no-Life clause were drafted as one name (two conditions) and
   split.
6. *Fallback says so* — one-sided alone (always saying so passes); the report name closes both directions, and
   `progress`'s fallback name sits beside the renamed `progress` names for the paired case.
7. *Turning 65* — "the planned withdrawal is split by months" licensed any split. Now each part is a stated amount, and the
   monthly-parts name says each part is taken over its own band's months *only*. The from-65 part names its floor (zero
   when the 59½-to-65 part alone reaches the bracket top) in the same name: one formula, not two conditions — kept
   deliberately.
8. *Spousal* — the renamed existing names carry the formula and the delayed case; the new name pins the clause "for its
   start month", which only a Person claiming own before the worker's entitlement exercises.
9. *Earnings* — "deferrals are added back" alone allows adding the HSA too; the HSA has a sibling, the bonus deferral its
   own name, and the cap is tested where the add-back alone crosses it. Income for tax unchanged has its own name.
10. *Funded Ratio* — "healthcare follows each Person's dates" was vague. Split into the marketplace premium on the age
    curve, Medicare without surcharge and with supplemental coverage, the per-Person switch, out-of-pocket throughout, and
    the start level of a premium not yet paid.
11. *Rule of 55 and the Roth plan* — each positive claim has a negative sibling: another Roth employer plan never drawn;
    a Retirement Date before the year of 55 counts none of the plan in available funds.

Clauses deliberately left unnamed: "the report's curve" walks the grid (the chart plots Requirements, which the
Requirement names already pin to the banded grid; see S3 below for the chart's open question); the estimate and the
projection agreeing on the split (each method has its own name with the same formula); a Person with no earnings record
paid the reduced spousal benefit alone (existing `REQ-MC-3.20` and spousal-reduction names hold).

## Spec findings

- **F4-S1 The Available ceiling is unvalidated.** REQ-MC-12.4 lists the band faults but says nothing of an Available
  ceiling above the ceiling, at zero or below. Above the ceiling, where locked funds are zero, the one search runs only to
  the ceiling, so the Available ceiling could never be reached; at zero, every Available Requirement above zero is
  unreachable. No name claims either way.
- **F4-S2 Which ceiling ends the Available search's grid.** *The grid* says the amounts run "below the ceiling; then the
  ceiling itself", and *The ceilings* says both searches "take the same bands". It is not said whether the Available
  ceiling is itself a grid amount when it falls between two band amounts. The names only claim that the Available search
  tests nothing above the Available ceiling, and that unreachable is reported at it.
- **F4-S3 The chart with one Requirement unreachable.** REQ-MC-14.2 charts both Requirements; the existing name says an
  unreachable candidate has no Requirement point. Now that one search can be unreachable while the other is not, the spec
  does not say whether the reachable Requirement is still plotted. Not named.
- **F4-S4 An earlier band ending at or beyond the ceiling** is not among the faults. Read as accepted: its amounts stop
  below the ceiling and later bands give none (named in Search.fs). Flagged because a later band that can never apply
  looks like a configuration mistake the Run would pass over silently.
- **F4-S5 The projection's need in a single-band year.** F4-5 redefines the projection's year's need (required outflows
  less what household cash and the HSA paid) for every year, not only the year of 65. The existing
  `REQ-MC-9.2 between 59½ and 65 the solved planned withdrawal funds the projected outflows, the tax estimate and the
  credit-reduced premium included, within $1` may now measure against the wrong quantity; kept for step 9 to check rather
  than renamed blind.
- **F4-S6 REQ-MC-12.15 (F4-4)** changes only how *exhausted* is judged; the name stands and the body is renegotiated
  (item 21 above).

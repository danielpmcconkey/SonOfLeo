# Slice 9 name review — step 7 (independent grader's report applied, before Src was read)

Inputs: `/tmp/mc/s9-grader-report.md` (94 names graded, 7 below 80, 5 clauses uncovered), the build lead's
general rulings and the slice 9 rulings (binding where they differ from the grader).

## Rewritten (below 80, as the grader proposed)

| Score | Draft | Now |
|---|---|---|
| 60 | 9.2 a year whose income meets its outflows and owes no tax plans no withdrawal, no tax and no credit | 9.2 the first iteration starts from a zero planned withdrawal, a zero tax estimate and a zero expected credit (reached through the solver's injected step, slice ruling 1) |
| 70 | 9.2 two Futures with the same balances at the plan's start make the same plan | ... but different past and drawn returns make the same plan |
| 72 | 9.2 the plan's expected required outflows include a Lump Sum due later in the year | ... are the projected months' outflows plus each Lump Sum due in them at its scheduled amount |
| 78 | 9.2 RMDs are in the projected income and tax estimate | ... include each RMD due in the year's remaining months at its required amount |
| 78 | 9.2 a scheduled Roth conversion is in the projected income and tax estimate | ... include the year's scheduled Roth conversion at its full amount |
| 78 | 9.7 the cap applies in a year only the spouse is on the marketplace | 9.7 in a year only the spouse is on the marketplace, the planned withdrawal stops where ACA income reaches the credit cutoff less the configured margin |
| 78 | 10.2 every Roth account holds only stocks after the arrangement | 10.2 the arrangement leaves every Roth account's balance unchanged and held entirely in stocks |

## Strengthened at 80–82 (the grader's proposals, taken because they sharpen the outcome)

- 10.2 brokerage: "... the brokerage's cash and bonds equal the part of the buckets the tax-deferred accounts cannot hold".
- 9.7 non-taxable Social Security: "..., so a larger non-taxable benefit plans a smaller withdrawal by the same amount".
- 9.5 qualified dividends: "...: adding them leaves the planned withdrawal unchanged".
- 10.1 household totals: "...: cash and bonds summed across accounts equal the targets whatever their split".
- Kept as drafted: 8.6 benchmark premium (the grader's "exactly the added premium" is false where the credit rises
  with the benchmark, so the stronger form would assert something the spec does not say).

## Parallelism

- Funding order by band, one pattern "what a month lacks after household cash and its planned part comes from
  <order>": before 59½ (brokerage before any tax-deferred account), 59½–65 (tax-deferred up to the ACA room, then
  brokerage, then Roth), from 65 (tax-deferred up to the bracket room, then brokerage, then Roth; was "once the
  bracket room is used ...").
- 9.7 cap applicability: the spouse-only and neither-Person names share the outcome clause "the credit cutoff less
  the configured margin" (neither: "passes ... to fund the band's need in full").
- HSA from 65 given its before-65 twin: `REQ-MC-9.2 before 65 the HSA pays none of the month's qualified medical
  costs, household cash funding them`.

## Uncovered clauses given names

1. REQ-MC-8.6 "charged on whatever income the policy produces": `REQ-MC-8.6 the year's premium tax credit and
   Medicare surcharge are computed from the income the policy actually produced, the bracket fill and any cap
   overrun included`.
2. REQ-MC-10.1 Social Security and rent levels: `REQ-MC-10.1 the year's need takes Social Security and rent at the
   arrangement month's levels with no cost-of-living increase over the twelve months`.
3. REQ-MC-9.2 historical replay, inflation/cash/yields: `REQ-MC-9.2 in a historical replay the plan projects
   inflation, cash return and income yields at the Assumption Set's expected values, not the replayed ones`.
4. REQ-MC-9.7 brokerage sales for the buckets count against the cap: `REQ-MC-9.7 REQ-MC-10.3 between 59½ and 65 in
   a marketplace year, the arrangement's realised gains reduce the planned tax-deferred withdrawal by the same
   amount`.
5. REQ-MC-10.3 arrangement twin of the no-marketplace refill: `REQ-MC-10.3 an arrangement's brokerage sale in a
   year no Person is on the marketplace fills the targets in full, limited by no credit cutoff`.

All five clauses are of requirements slice 9 owns.

## Slice rulings and general rulings

- Ruling 1: the 100-iteration names and the "$1 or more" stopping name kept, to be reached through the plan solver
  with an injected step.
- Ruling 2: `REQ-MC-9.6 between 59½ and 65 in a marketplace year, when ACA income without any tax-deferred
  withdrawal exceeds the cap, the plan takes no tax-deferred withdrawal` dropped (9.6's cap is the bracket fill).
- Ruling 3: the 10.1 healthcare-levels name is now `REQ-MC-10.1 the year's need takes healthcare at the arrangement
  or refill month's premiums, costs and coverage for all twelve months, with no medical trend and no change of
  coverage within them`.
- Ruling 4 (slice 6's REQ-MC-3.7 expectation): applied at step 10, recorded in s9-step9-concerns.md.
- REQ-MC-6.5 added to the name on the month 59½ falls in (equal monthly parts "from 59½").
- REQ-MC-7.10 added to the three names about wages in the Retirement Date's year.

Count: 94 drafted, 1 dropped, 6 added: 99 names (AnnualPlan 50, Buckets 34, PlanFunding 15).

## Changed at step 10 (writing the tests)

- 9.7 non-taxable Social Security: the grader's strengthened clause "a larger non-taxable benefit plans a smaller
  withdrawal by the same amount" is false: ACA income counts the whole benefit, so at the cap a larger benefit plans
  a smaller withdrawal by the whole benefit, not only its non-taxable part. Now `REQ-MC-9.7 non-taxable Social
  Security counts in the ACA income the cap limits, so at the cap a larger benefit plans a smaller withdrawal by the
  whole benefit, not only its taxable part`. The count is unchanged (99).

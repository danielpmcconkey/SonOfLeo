# Slice 6 — tests failing against the Src (step 11)

| Test | Observed | Expected | Src or spec | Why |
|---|---|---|---|---|
| `REQ-MC-3.10 the as-of year's allowance is the configured allowance discounted from the as-of date back to January 1 at the as-of inflation rate` | December 2026's vesting proceeds of 15,000 put 5,000 into the brokerage: the as-of year's allowance was taken as the configured 10,000 | 5,241.26 invested: the allowance is 10,000 / 1.027^(11/12) = 9,758.74 (January 2026 is 11 months before the as-of month, at the exemplar's as-of inflation of 2.7%) | Src | Slice 6 ruling 5 (binding) says the allowance is indexed to January 1 of each year by consumer prices from the as-of date, "the as-of rate before it". `WorkingLife.allowanceForYear` uses 1.0 for any year up to the as-of year, and so does `InitialState.accumulateBeforeAsOf`. `Proceeds.allowanceForYear`'s comment says "none for the as-of year". The months are counted from the as-of month's start, the convention `WorkingLife.wageGrowthToJanuary` uses for the same discount. |

Every other written test passes against the Src.

**Fixer (2026-12-18):** fixed in Src. `WorkingLife.pricesAtJanuary` gives consumer prices at January 1 of any year,
discounting back from the as-of month at the as-of rate (`InitialState.pricesBeforeAsOf`) for a January before it; the
working months' allowance and `InitialState.accumulateBeforeAsOf` both use it. The test now passes.

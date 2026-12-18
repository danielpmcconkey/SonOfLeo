# Slice 8 — tests failing against the Src

Four tests fail. Each is left failing; no test was weakened and no Src was changed.

| Test | Observed | Expected | Src or spec, and why |
|---|---|---|---|
| `REQ-MC-7.5 a price-indexed Floor Line's charge in a month is its configured amount compounded by each month's inflation of the Future from the as-of date to that month` (RetirementMonth.fs) | 1,051.0100501 (1,000 × 1.01⁵) | 1,061.5201506 (1,000 × 1.01⁶) | **Src.** Slice 8 ruling 3: a month's Floor Line charge includes that month's own inflation (the Life's cumulative inflation through the month). `RetirementMonth.floorCharge` multiplies by `WorkingLife.inflationAt`, which is the cumulative inflation at the month's *start* (`FutureTables.cumulativeInflation[k]`, the product over months 0 … k−1), so June's own 1% is left out. |
| `REQ-MC-3.14 a Lump Sum's charge in its month is its today's-dollar amount grown by the Life's inflation from the as-of date to that month` (RetirementMonth.fs) | 21,020.201002 (20,000 × 1.01⁵) | 21,230.403012 (20,000 × 1.01⁶) | **Src.** The same ruling for Lump Sums: `RetirementMonth.lumpSumsFor` uses `inflationAt` (the month's start). The pre-retirement Lump Sum in `WorkingLife.step` (`lumpSumsPortfolioToday[ri] * inflation`, the same `inflationAt`) has the same off-by-one month; no committed name pins the pre-retirement amount under inflation, so it would be fixed with the same change. |
| `REQ-MC-9.9 an account's minimum for a year is its prior December 31 balance divided by the rules data's divisor for the age its owner reaches in the year` (RmdConversion.fs, second assertion) | 4,315.1225634 (106,152.02 / 24.6) | 4,065.0406504 (100,000 / 24.6) | **Src.** REQ-MC-9.9 says the prior December 31 balance. In the Retirement Date's year `TaxSettlement.start` stores each account's balance *at the Retirement Date* as its "prior December 31 balance" (its doc comment says so: "standing in for"), so growth (and any working-life contribution) between 1 January and the Retirement Date enters the year's minimum. The state has the 31 December balance when the Projection Life closes December (or, for an as-of-year Retirement Date, the Start State's), and should keep it. The first assertion (`Rmd.minimumFor` given the balance) passes. |
| `REQ-MC-9.10 a conversion parameter set for one year converts in that year and in no other` (RmdConversion.fs) | Not reachable: `Assert.Fail`. | A parameter set for one year converts that year only. | **Src (configuration), unless Hobson rules the spec.** REQ-MC-9.10: the engine converts "in a year when the policy's conversion parameter says so". `HouseholdConfig.Policy.rothConversions` is one boolean for every year, and `RothConversion.amountFor` converts the plan's amount whenever it is on, so no configuration can set it for one year. If the spec means "one switch, with the plan choosing the years", the name (and REQ-MC-9.10's wording) is for Hobson; otherwise the policy needs a per-year parameter. |

## Disposition (fixer, 2026-12-18)

1. **Floor Line, own month's inflation.** Fixed in Src: `WorkingLife.inflationThrough` (the cumulative inflation
   through the month, `cumulativeInflation[k + 1]`) grows every price-indexed amount charged or received in a month:
   Floor Lines, Lump Sums (the pre-retirement sale in `WorkingLife.step` too), the healthcare growth
   (`medicalGrowthAt`: marketplace premium, supplemental coverage, out-of-pocket) and the spouse's income (fixer
   ruling, review AR-2). Spec REQ-MC-3.3 and 7.5 clarified (`spec-edits.md` S8-3). Passes.
2. **Lump Sum, own month's inflation.** The same change. Passes; the pre-retirement Lump Sum has its own new test.
3. **The RMD's prior December 31 balance in the Retirement Date's year.** Fixed in Src: `LifeState` holds each
   account's prior December 31 balance (the Start State's at creation, written again at each working December's
   close); `TaxSettlement.start` reads it. Design §3.4 and §3.10 record that rescaling multiplies it by the account's
   factor (rescaling is a later slice's). Spec REQ-MC-9.9 clarified (`spec-edits.md` S8-7). Passes.
4. **A conversion parameter for one year.** Fixed in Src: `Policy.rothConversions` is a schedule, year → amount
   (configuration `policy.rothConversions`, a map; the exemplar's and the baseline's empty), and
   `RetirementMonth.convertToRoth` converts the tax year's scheduled amount. Spec REQ-MC-9.10 clarified
   (`spec-edits.md` S8-6). The test is written and passes.

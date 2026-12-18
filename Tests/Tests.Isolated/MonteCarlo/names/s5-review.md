# Slice 5 review (fresh reader): Social Security and healthcare

Diff: `git diff origin/montecarlo-build...montecarlo-build-s5-names` at 75099c6. Gate 0: Checks 14 pass,
1 skip (traceability, off main); build clean with no warnings; MonteCarlo SocialSecurity + Healthcare
tests 82 pass, 19 fail. The 19 are the 18 placeholders listed in `s5-step9-concerns.md` and the ruled
138% failure (`s5-failures.md`), so neither is reported again here.

The benefit rules were checked against rules data §8–§10 and worked by hand (Ben's AIME 1,645.96,
the 2028 bend points 1,355/8,169, the 2028 wage base 194,545.95 → 194,400, and the 60,000 credit of
12,293.61 all reproduce). These are correct and are not reported further:
- indexing to the eligibility year − 2, and face value after it;
- AIME (highest 35 over 420, rounded down) and the PIA's 90/32/15 split at the eligibility year's bend points, rounded down to $0.10;
- the first benefit month for people born on the 1st, the 2nd or later, and on January 1;
- the worker reduction (5/9, then 5/12) and delayed credits to 70;
- spousal start no earlier than the worker's, the spousal schedule (25/36, then 5/12) at the Person's own FRA, no spousal credit, and min(max(own, spousal), own + reduced excess) on the unreduced own PIA;
- the COLA from December of the eligibility year, keyed by its December year and measured October to September, each step rounded down to $0.10;
- payable-fraction interpolation;
- the prior-year poverty line, the band interpolation, and the 400% cap taken as inclusive;
- the IRMAA joint thresholds of the premium year applied to income from two years earlier, the at-threshold rule, and the top tier taken as inclusive;
- the HSA ordering (arriving costs, then the unreimbursed total, then taxable) and the 65 cut-off for the additional tax.

## Findings

### CR-1 (should-fix): `Hsa.qualifiedPayment` loses the split the unreimbursed total needs
`Src/Business.FinancialServices.MonteCarlo/Hsa.fs:37-56`. `qualifiedCostsArriving` mixes
out-of-pocket costs with Medicare Part B/D premiums, and `paysQualifiedCosts` returns one combined
figure. REQ-MC-8.7 adds only *out-of-pocket* costs paid from other money to the unreimbursed total.
When a withdrawal covers only part of the arriving costs, the caller can't tell how much of the
unpaid part was out-of-pocket and how much was premium, so it can't call `addPaidFromOtherMoney`
correctly. The placeholder "Medicare premiums paid from other money do not raise the unreimbursed
total" can't be written against this shape either. **Fix:** take out-of-pocket and Medicare as
separate inputs, fix the order in which a withdrawal pays them, and return the out-of-pocket part
paid (or left unpaid).

### CR-2 (note, spec): Medicare starts a month late under "age on the month's first day"
Placeholders at `Tests/Tests.Isolated/MonteCarlo/Healthcare.fs` (the "turning 65 on the 15th / on the
1st" names), and `Marketplace.isCovered` / `Medicare.isCovered`. Medicare Part A and Part B begin
in the month a Person *attains* 65, which is the day before the birthday (42 CFR 406.21,
407.25; rules data §8.5's "Attaining an age"). Under REQ-MC-6.5, someone born on the 15th (or the
2nd) is 64 on the 1st of their birthday month. The simulator therefore charges one extra month of
marketplace premium and starts Medicare a month late. For someone born on the 1st, law starts
Medicare in the month *before* the birthday month, but the placeholder name says "from that month".
REQ-MC-6.5 allows "except where the rules data says otherwise". **Fix:** add a rules-data row (§10)
saying Medicare begins in the month the Person attains 65, or have Dan accept the lag explicitly.
Either way, settle it before the placeholder bodies are written.

### CR-3 (note): the Medicaid line uses the prior year's poverty line
`AcaCredit.fs:69-71`. The lower limit compares income with the *coverage year's* poverty line
(the prior year's guideline). Medicaid eligibility is measured against the current year's
guideline. The rules data doesn't separate the two, so this is a modelling choice, worth one line
in §9.3. Also: the row `aca.medicaidLine.underAge` (65) is never read. This is harmless today,
because only Persons under 65 are covered.

### CR-4 (note): the band edges have no float tolerance
`AcaCredit.fs:46-48, 71`. Band edges and limits compare a raw `income / poverty` against
percent ÷ 100 floats (1.33, 1.38). An income that is exactly a band edge times the poverty line can
land on either side. 4.0 and 1.5 happen to be exact; 1.33 is not. The result is deterministic
(REQ-MC-6.3 is not at risk), but it can differ from the arithmetic done by hand. **Fix:** compare
with the same relative 10⁻⁹ tolerance `RulesProjection.roundBy` uses, or compare in cents.

### CR-5 (should-fix, test): a test that can't fail for its named claim
`SocialSecurity.fs`, the test "REQ-MC-3.19 the spouse's record is used exactly as configured, with
zero earnings for the as-of year and every later year". It only recomputes a PIA from a record it
built by hand. Nothing in the slice could add future earnings to a spouse's record, so the test
can't fail for the reason in its name. **Fix:** make it a placeholder until slice 3 or 10 builds
the spouse's record, or assert on the function that builds that record.

### CR-6 (note, test): the lookback test stops at the year arithmetic
`Healthcare.fs`, the test "the surcharge tier follows Medicare income from two years earlier". It
asserts only `lookbackYear` (year − 2). `premiumsForMonth` takes the lookback income as an input
and never calls `lookbackYear`, so nothing in the slice connects the two. That is acceptable at
this altitude, but the integration slice (8 or 10) has to cover it.

### CR-7 (note, test gaps)
- There is no test of the dual-entitlement case where own PIA is above half the worker's PIA but
  the reduced own benefit is below the reduced spousal benefit. The correct answer is own, from
  the min; a max-only bug would pay spousal.
- There is no test for `SocialSecurityClaimingAgeBelowEligibility`, `AcaTaxHouseholdSizeNotPositive`,
  or a tax household larger than 8 (the size-8 row plus the additional-person row).

### AR-1 (should-fix): `RulesValue` and `frozenValue` live in the wrong module
`SocialSecurity.fs:11, 47-51`. `RulesValue` and `frozenValue` are general rules-data helpers.
`AcaCredit`, `Medicare` and `Hsa` `open SocialSecurity` just to reach them, which makes healthcare
depend on Social Security for no domain reason. `frozenValue` is also a copy of the private
`RulesProjection.lastSetValue`. **Fix:** expose one of them in `RulesProjection` (or `RulesData`),
put `RulesValue` there, and drop the `SocialSecurity` opens.

### AR-2 (should-fix): `Marketplace` re-implements private `RulesProjection` helpers
`Marketplace.fs:8-31`. `intPow` and `twelfthRoot` are copied line for line from the private
`RulesProjection` versions. Two copies of determinism-critical arithmetic (REQ-MC-6.3) can drift
apart. **Fix:** make one shared, for example `RulesProjection.medicalGrowth`, or a small shared
module.

### AR-3 (note): the Medicare age has three sources
`Marketplace.medicareAge` is hard-wired to 65. `Medicare.isCovered` uses it.
`Hsa.qualifiedCosts` instead reads `additionalTax.hsaNonQualified.endsAtAge` as its "medicareAge",
which is a row about a different rule. **Fix:** keep one source, a rules row or one constant, for
the age Medicare starts, and use the additional-tax row only for the additional tax.

### AR-4 (note): a retired REQ annotation in source
`EarningsRecord.fs:30` has the comment "(REQ-MC-7.10, which leaves out pre-tax deferrals)". REQ
annotations in source were retired 2026-07-31. **Fix:** describe the rule without the id.

### AR-5 (note): a silent fallback in `Marketplace.ageCurveRatio`
`Marketplace.fs:41-47`. An age missing from the curve falls back silently to the first entry. The
embedded curve covers 0 to 63 plus the 64+ open band, so the fallback is unreachable today. If it
ever runs, it should be an error rather than a silent ratio.

No household facts found: the birthdates, records and incomes are all invented. Nothing writes to
SonOfLeo or reads it.

## Disposition (fixer, 2026-12-18)

- **s5-failures (138%): fixed.** `AcaCredit.forYear` withholds the credit at or below the lower
  limit. The Medicaid-expansion flag is now read from the configured state's rules
  (`StateRules.medicaidExpansion`, rules data §7.1): `forYear` takes the state's `StateRules`, not a
  bool. REQ-MC-8.2 is edited to "At or below" (`spec-edits.md` Slice 5 a) and flagged as least
  favourable (`flags.md` Slice 5 a).
- **CR-1: fixed.** `Hsa.qualifiedCosts` returns `QualifiedCosts { outOfPocket; medicarePartsBAndD }`
  (Medicare zeroed before the holder's 65th birthday). `qualifiedPayment` pays out-of-pocket first,
  then Medicare premiums, then the unreimbursed total. It returns each part paid and
  `outOfPocketUnpaid`, the amount the caller adds with `addPaidFromOtherMoney`. The placeholder
  "Medicare premiums paid from other money do not raise the unreimbursed total" is written.
  Out-of-pocket first is the less favourable order: paying premiums first would leave more
  out-of-pocket to raise the total.
- **CR-2: fixed as ruled.** `Medicare.firstMonth birthdate` is the month the Person attains 65 by
  the rules data's rule (`SocialSecurity.attainsAge`, the day before the birthday).
  `Medicare.isCovered` takes the birthdate. `Marketplace.isCovered` / `householdPremiumForMonth`
  end marketplace coverage there; each Person is given as (birthdate, age on the month's first day).
  REQ-MC-8.2 and 8.4 are edited (`spec-edits.md` Slice 5 b). The two placeholder names are
  renamed (recorded in `s5-step9-concerns.md`). They are written rather than carried, because
  their behaviour is now this slice's Src. The HSA keeps age on the month's first day.
- **CR-3: kept, noted.** One poverty line per coverage year (the prior year's) serves both the
  credit and the Medicaid line. This is noted in `AcaCredit.forYear`'s doc comment.
  `aca.medicaidLine.underAge` is still unread; it is harmless, since only Persons under 65 are
  on the marketplace.
- **CR-4: fixed.** The income-to-poverty ratio, band edges, the cap and the lower limit are compared
  rounded to 10⁻⁹. The rounded ratio also drives interpolation, so an exact edge gives the band's
  initial percentage. New tests cover exactly 138% of the two-person line (quotient
  1.3800000000000001) and exactly 133% of the one-person line (1.3299999999999998).
- **CR-5: carried.** No slice-5 function builds the spouse's record. The test is now a placeholder
  carried to slice 8 (`s5-carried.md`).
- **CR-6: fixed.** `Medicare.premiumsForMonth` takes the household's Medicare income by tax year
  and calls `lookbackYear` itself. The lookback test now checks that a 2027-only income puts
  January 2029 in the second tier and leaves January 2028 and January 2030 with no surcharge.
- **CR-7: fixed.** New tests: dual entitlement where own PIA is above half the worker's and the
  early own benefit is below the reduced spousal benefit (own, 1,099, is paid; a max-only rule
  would pay 1,283); a claiming age below 62; a tax household of 0; a tax household of 10.
- **AR-1: fixed.** `RulesValue` and the public `lastSetValue` now live in `RulesProjection`.
  `SocialSecurity.frozenValue` is gone (a private alias of `lastSetValue` stays). `AcaCredit`,
  `Medicare`, `Hsa` and `EarningsRecord` no longer open `SocialSecurity`. `Medicare` calls
  `SocialSecurity.attainsAge` for the rules data's attaining-an-age rule, a domain reason.
- **AR-2: deferred to merge.** Slice 2 (`DeterministicMath`, not yet merged) moves `intPow` and
  `twelfthRoot` out of `RulesProjection`. `Marketplace` keeps its copies, with a comment, until that
  merge; at the merge `Marketplace.medicalGrowth` switches to `DeterministicMath`.
- **AR-3: fixed.** `Medicare.eligibilityAge` (65) is the one source. `Marketplace` reaches it
  through `Medicare.isCovered`, and `Hsa.qualifiedCosts` uses it. The additional-tax row is used
  only for the additional tax. `Medicare.fs` now compiles before `Marketplace.fs`.
- **AR-4: fixed.** The REQ id is gone from `EarningsRecord.fs`; the comment keeps the reason.
- **AR-5: fixed.** `Marketplace.ageCurveRatio` returns `Error(RulesTableBandInvalid("ageCurve", ...))`
  for an age the curve lacks. `premiumForMonth` and `householdPremiumForMonth` return `Result`.

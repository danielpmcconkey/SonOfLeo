# Slice 4 — fresh review (CodeReviewer, then ArchReviewer)

Diff: `git diff origin/montecarlo-build...montecarlo-build-s4-names` at 5b0e434.

Gate 0: `Checks/run-all.sh` 14 passed, 1 skipped (traceability, off main). `dotnet build SonOfLeo.slnx`
0 warnings, 0 errors. Taxes + Rental: 53 passed, 9 failed: the 8 placeholders in
`s4-step9-concerns.md` and the net-investment-income capital-loss failure in `s4-failures.md`
(both already ruled, not re-reported).

Tax law checked against the statute and rules data, with no finding beyond those below: the 2026/2027
MFJ brackets, standard and additional deductions, 0/15/20 breakpoints; gains stacking on taxable
income; Social Security taxation 86(a)(1)/(2), including the 6,000 cap on the tier-one amount;
the order of passive loss, then 86, then AGI, then deductions (469(i)(3)(E) MAGI leaves out taxable
Social Security and the loss); the senior deduction (6,000 per person, each phased out by 6% over
150,000, zero from 2029); capital-loss netting across terms, the 3,000 limit and carryforward; NIIT
as the lesser of NII and AGI over 250,000; 72(t), rule of 55 by calendar year, the 408A(d)(3)(F)
five-year clock, 223(f)(4); 27.5-year straight line with the mid-month convention (half months at
both ends, 330 months in all); suspended losses released against profit and then under the allowance
(469(b)); the 25,000 allowance and its phase-out, frozen; NC from federal AGI less taxable Social
Security less 25,500 at the scheduled rate; `WagesAloneTax` as REQ-MC-7.10 words it (federal plus
state on the wages alone, full deductions, nothing carried in).

## Code review

### CR-1 — should-fix — 1(h)(1) cap has no test
`Src/Business.FinancialServices.MonteCarlo/FederalTax.fs:29`, `Tests/Tests.Isolated/MonteCarlo/Taxes.fs:250-283`.
**Problem.** `incomeTax` takes `min stacked (ordinaryTax … taxable)`, which law requires (26 USC
1(h)(1): the tax "shall not exceed" the stacked sum). The doc comment states it. Replacing the line
with `stacked` leaves every Taxes/Rental test passing. This was checked by mutating the line, then
reverting it. The cap binds in real years: in 2026, gains falling between 98,900 and 100,800 bear 15%
against an ordinary 12%.
**Fix.** Add a test, for example: 2026, interest 131,200 and long-term gains 1,000. Taxable income is
100,000, with an ordinary part of 99,000 (above 98,900). Stacked: 2,480 + 12% × 74,200 + 15% × 1,000
= 11,534. Ordinary on the whole: 2,480 + 12% × 75,200 = 11,504. Expect 11,504.

### CR-2 — note (class (c) for Hobson) — an allowed rental loss is kept out of net investment income
`NetInvestmentIncomeTax.fs:16`, `TaxForYear.fs:264`, test `Taxes.fs:402` ("a rental loss leaves net
investment income unchanged").
**Problem.** Law nets a rental loss allowed under 469 into NII (Form 8960 line 4a carries Schedule E's
net income or loss; Treas. Reg. 1.1411-4(f)). The design (`Architecture/MonteCarlo/design.md:354`) and the business description
say "when positive", so the code follows them, and the test fixes that reading in place. There is no
tax effect: a loss is allowed only below MAGI 150,000, and NIIT starts at AGI 250,000, which taxable
Social Security cannot bridge. The reported `netInvestmentIncome` is overstated, though, and this
ruling is the same kind as the capital-loss one in `s4-failures.md`.
**Fix.** Rule it together with the capital-loss NIIT failure. If law is followed, pass
`passive.incomeCounted` without the floor and rename the test.

### CR-3 — note — 1212(b)(2) adjusted-taxable-income limit on carryforward use
`CapitalLoss.fs:18-24`.
**Problem.** The full 3,000 deduction is always taken out of the carryforward. Law reduces the
carryforward only by the lesser of the deduction and adjusted taxable income (taxable income plus the
1211(b) deduction, floored at zero). In a low-income year where AGI is below the deductions, the
simulator uses up carryforward that law would keep. The error is conservative, and the spec does not
address it.
**Fix.** Flag to Hobson. If adopted, pass taxable income before the loss into `net`.

### CR-4 — note — Roth-conversion test duplicates the withdrawal test
`Taxes.fs:118-125` vs `110-116`.
**Problem.** The inputs and assertions are identical, so the test cannot fail independently. The
builder disclosed this. Separately, the conversion test at `Taxes.fs:452` names "before 59 and a half"
but never calls `earlyDistributionApplies`, so the age gate is unexercised there.
**Fix.** Leave the conversion-to-ordinary assertion to the funding slice, as step 9 says. Add
`earlyDistributionApplies rules (59*12+6) false = false` to the five-year test.

### CR-5 — note, for the owner of the age-65 placeholder — "65 by year end"
`Taxes.fs:212`.
**Problem.** Under Treas. Reg. 1.151-1(c)(2) / Pub. 501, a person attains an age the day before the
birthday. Someone born on 1 January is therefore 65 at the end of the previous year, for both 63(f)
and the senior deduction.
**Fix.** The slice that counts `personsAge65ByYearEnd` should use this convention and test the 1 January
birthday.

## Architecture review

### AR-1 — note — `yearRules` re-prepares on every call and only tests use it
`TaxForYear.fs:215-232`.
**Problem.** `TaxRuleIndex`'s comment says "resolved once per Run". `yearRules` calls `prepare`
(the state check plus about 28 row lookups by string) on every call, and its only callers are tests.
If a Life calls it year by year, it repeats that work millions of times.
**Fix.** Document that the Life uses `prepare` once and then `rulesFor`, or make the helper take a
`TaxRuleIndex`.

### AR-2 — note — comment style
`TaxYear.fs:5,14,43,63`; `TaxForYear.fs:36,47`.
**Problem.** Type contracts and rationale are written with `//`. The house style is `///` for
contracts and `(* *)` for rationale.
**Fix.** Convert them.

### AR-3 — note — hand-rolled `allOk`
`TaxForYear.fs:37`.
**Problem.** This duplicates `Result.convertListOfResultsToResultsList` for `MonteCarloError`. The
comment justifies it, since the core's errors are not `IAppError`. If another slice needs it too, it
belongs once in the core, not as a private copy per file.
**Fix.** None now. Hoist it on its second use.

Layering, domain ownership, compile order and visibility: no findings. The code is pure core with no
I/O and no SonOfLeo reads or writes. Household facts: none found. Every figure is invented, and the
one birth year (1971) is a rule-of-55 fixture.

## Disposition (fixer, 2026-12-18, per the build lead's slice 4 rulings)

- **s4-failures (net capital loss and NII) — fixed in Src.** `NetInvestmentIncomeTax.netInvestmentIncome`
  no longer floors the gains or rental terms; it floors the total at zero. `TaxForYear.compute` passes
  the net gains less the loss deducted under the 3,000 limit. The committed test now passes. Logged in
  `spec-edits.md` (S4-1), with "as law defines it" added to REQ-MC-7.7.
- **CR-1 — fixed.** New test `REQ-MC-7.7 federal tax with qualified dividends and long-term gains never
  exceeds the ordinary bracket tax on the whole of taxable income` (the reviewer's case, 11,504); seen
  to fail with the cap removed.
- **CR-2 — fixed.** The allowed rental loss now nets into NII (`passive.incomeCounted` unfloored). The
  test at `Taxes.fs:402` was renamed as ruled (`s4-step9-concerns.md`) and checks a wholly allowed and a
  partly allowed loss. Logged in `spec-edits.md` (S4-2).
- **CR-3 — fixed.** `CapitalLoss.carryforwardAfterIncomeLimit` uses up the carryforward only by the
  lesser of the deduction and adjusted taxable income (taxable income before the floor plus the
  deduction, never below zero), 26 USC 1212(b)(2). New test with two cases (800 used, none used).
  Logged in `spec-edits.md` (S4-3).
- **CR-4 — fixed.** `TaxYearIncome` has a `rothConversions` field counted as ordinary income; the
  conversion test uses it, so it is distinct from the withdrawal test. The NIIT test whose name
  covers conversions also checks a conversion. The five-year test now checks the 59½ gate
  (`earlyDistributionApplies` at 59y5m true, 59y6m false).
- **CR-5 — fixed in Src; the placeholder is carried.** `FederalTax.attainsAgeByYearEnd` applies the
  rules data's "attaining an age is the day before the birthday" (REQ-MC-6.5's exception), so a Person
  born on 1 January is 65 by the end of the previous year; a new test covers it. The age-for-a-year
  helper the ruling names is slice 3's `Ages` (`Ages.yearTurning`), which is not on this branch and is
  being fixed concurrently; it is left to slice 3 / the merger to use the same convention there.
  The standard-deduction placeholder is carried to slice 8 (`s4-carried.md`).
- **AR-1 — fixed (documented).** `yearRules`' doc says it prepares on every call and that a Life calls
  `prepare` once per Run and then `rulesFor`.
- **AR-2 — fixed.** The type contracts in `TaxYear.fs` and `TaxForYear.fs` are `///`; the `allOk`
  rationale is `(* *)`.
- **AR-3 — not fixed (as the review says).** Hoist `allOk` into the core on its second use.
- **Slice-1 bug (RulesProjection) — fixed.** `RulesProjection.projectYear` no longer fails for a row
  not yet in force (no value before its first set year and not derived from the wage index, e.g.
  `state.nc.constitutionalCeiling` in 2026): its entry is NaN, and `valueOf` for it still fails.
  New test `REQ-MC-4.3 projecting every row of the rules data for the as-of year 2026 succeeds …`.
- **The 8 step-9 placeholders — carried** (7 to slice 8, 1 to slice 7), listed in `s4-carried.md`.

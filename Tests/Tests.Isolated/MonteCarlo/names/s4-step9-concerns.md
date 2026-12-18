# Slice 4 — step 9 concerns

## Step 7 notes (independent name review applied before Src was read)

- The grader's rewrite of the provisional-income-above-44,000 name called the capped term "the
  second-tier amount". Rules data §1.5 calls it the tier-one amount, capped at
  ½ × (44,000 − 32,000) = 6,000. The name uses the rules data's term.
- Uncovered clause "state tax follows the rules data for the state the household configuration
  names": the rules data carries one state (§7: "v1 carries one state"; §11: "Any state but North
  Carolina" is not carried). The North Carolina names are the only testable instance of a carried
  state; the unknown-state name covers the configuration choosing the state. No name added.
- Uncovered "counted once" for conversions and HSA withdrawals: folded into the parallel
  early-withdrawal names rather than one universal name.
- Uncovered "carryforward offsets ordinary income once gains are exhausted": folded into the
  grader's rewrite of the carryforward name.
- Name dropped-or-kept choice: the joint-versus-single name was kept in the grader's "if it stays"
  form.
- No clause of another slice's requirement was found uncovered.

## Step 9 (after reading the Src)

Slice 4's Src computes a year's tax from a year's income record (`TaxYear.TaxYearIncome`: annual
totals of each kind of income, the rental's rent, tagged expenses, loan interest and depreciation as
four figures, the number of spouses 65 or older, and the two additional-tax bases). It has no month,
no Floor Line, no Loan schedule, no account kind and no birthdate. Eight committed names assert
something that happens where that record is assembled, which is a later slice's (the Life's year, the
funding order, the rental's schedules). None can be reached honestly through slice 4, so each is left
as a failing placeholder and is not softened:

- `REQ-MC-7.7 the income of every month in a calendar year is taxed together on the year's total, not
  month by month`. `TaxForYear.compute` takes annual totals; summing the months into them is the
  Life's. A test here could only sum the months itself.
- `REQ-MC-7.7 REQ-MC-6.5 the standard deduction grows by the additional 65-or-older amount for each
  spouse 65 or older by year end`. The per-spouse amount is reachable (`personsAge65ByYearEnd`), but
  the count is an input: nothing in slice 4 decides who is 65 "by year end". Writing only the
  per-spouse half would drop the age convention the name commits to.
- `REQ-MC-7.7 REQ-MC-6.5 an IRA distribution after separation in the year the owner turns 55 still
  adds 10 percent of its taxable amount to federal tax`. `AdditionalTax.earlyDistributionApplies`
  takes the rule-of-55 decision as a boolean; the Src has no account kind, so the IRA-versus-employer
  plan distinction is the caller's (funding, slice 9).
- `REQ-MC-7.8 a Floor Line not tagged to the rental does not reduce the rental's net result`. The record
  carries the tagged expenses as one figure; choosing which Floor Lines count is not in slice 4.
- `REQ-MC-7.8 the principal part of the rental Loan's payments does not reduce the rental's net result
  while the interest part does`. The record carries the Loan's interest only; the amortisation split
  is not in slice 4.
- `REQ-MC-7.8 in the Retirement Date's year the net result counts rent, tagged Floor Lines and Loan
  interest only from the Retirement Date's month`. No month in the Src.
- `REQ-MC-7.8 no rental net result, depreciation or suspended loss arises for any month before the
  Retirement Date`. Same. (The Projection Life does step before the Retirement Date, REQ-MC-6.1, so the
  name is kept.)
- `REQ-MC-7.8 each asset depreciates from its own basis and month placed in service, and the year's
  depreciation is the sum over the assets`. `Depreciation.forYear` works on one asset; summing the
  configured assets is the caller's. A test here would do the summing itself.

Two names are reached at a seam where the caller supplies part of the case, noted so the reviewer can
judge:

- `REQ-MC-7.7 a Roth conversion adds its amount to ordinary income ...`: the record has no conversion
  field; a conversion is carried as a tax-deferred distribution, so this test and the withdrawal test
  exercise the same field. That the funding slice records a conversion there is its own test's to show.
- The additional-tax names pass the base (`earlyDistributionBase`, `hsaNonQualifiedBase`) as the test
  decides from `AdditionalTax.earlyDistributionApplies` / `withinConversionPeriod` /
  `hsaNonQualifiedApplies`, which are asserted in the same test. The age in months is an input
  (REQ-MC-6.5's age on the month's first day is the caller's).

No committed name was found aimed wrong against the spec.

## Rulings applied by the fixer (2026-12-18)

- **Rename (build lead's ruling on review CR-2).** `REQ-MC-7.7 a rental loss leaves net investment
  income unchanged` became `REQ-MC-7.7 the deductible part of a rental loss reduces net investment
  income by that part`. Law nets an allowed rental loss into net investment income (Treas. Reg.
  1.1411-4(f)); the old name fixed the design's "when positive" reading. Logged in
  `Architecture/MonteCarlo/spec-edits.md` (S4-2).
- **The Roth conversion seam (CR-4).** The year's income record now carries conversions in their own
  field, so the conversion name is tested apart from the withdrawal name.
- **The eight step-9 placeholders** are carried (`s4-carried.md`), not written here.

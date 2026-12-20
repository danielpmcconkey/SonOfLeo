# Fourth build (montecarlo-build-4) — step 9 concerns

Found while fixing the compile breaks and writing the bodies of f4-names.md against the Src at 04c7cd9. No name was
reworded. Where a ruling changed an expectation of a test not on f4-names.md's renegotiation list, it is listed here
rather than changed quietly (the change was made so the test measures the ruled behaviour; each is open to a ruling).
Each "least favourable reading" is the reading under which the household's money looks worst. That is the one these
notes recommend.

## Needing a ruling

- **C-1 (name contradicts Q11): `PathAndPosition` `REQ-MC-12.9 with the policy not rolling the Roth employer plan into
  the Roth IRA, the Roth employer plan counts as locked before its owner is 59 and a half, its contribution basis
  included`.** Under Q11 (F4-9), where the rule of 55 applies (exemplar: separation in or after the year of 55, plan
  permitting partial withdrawals), the designated Roth account is available whole before 59½. At 2030-07 the Src counts
  it (1,022,700, not 972,700). The name claims "locked" with no rule-of-55 qualifier, so it cannot be written as named
  for the exemplar. **Left failing** (f4-failures.md). It was missed from the renegotiation list ("Kept" names only the
  RothHsa names). Least favourable reading: keep the account locked only where the rule of 55 does not reach it, and
  rename to "… when the rule of 55 does not apply to it" with a setup that turns the rule off. That is the same shape as
  the RothHsa name, which already says so.
- **C-2 (Q11 changed a body, name stands): `RothHsa` `REQ-MC-9.11 REQ-MC-9.8 without the rollover, before 59½, the
  Roth employer plan is never drawn when the rule of 55 does not apply to it`.** Its setup relied on slice ruling 2
  ("the rule of 55 reaches the 401k only"). Under Q11 the rule reached the Roth 401k, and the test drew it (56,000 left,
  not 60,000). The setup now turns the rule off (`noRuleOf55`: no partial withdrawals after separation), so "does not
  apply" is true again. Assertions unchanged. Ruling wanted only if the setup change is not acceptable.
- **C-3 (Q8 changed expectations of tests not on the list): FundedRatio.** In `REQ-MC-11.1 healthcare enters the
  Funded Ratio at the month's full premium and costs, with no premium tax credit and no income-related surcharge` (kept
  by name), the in-Life present value is now the marketplace premium on each Person's age curve (by month), not
  "this month's healthcare grown". The surcharge check now uses a surcharged Life with Medicare levels:
  209.40 + 41.33 + supplemental, no surcharge. In `REQ-MC-11.1 a Life's Funded Ratio counts a Person's benefit that
  starts after the month …` and `REQ-MC-12.12 in the scheduled-benefits sensitivity …`, the expected present value
  gains the primary Person's Part B and D from June 2029, the month of 65. Before, January's healthcare (none) held
  for life. Least favourable reading: the one written (more healthcare in the PV, a lower ratio).
- **C-4 (F4-2 changed report text): `Report` `REQ-MC-14.1 a candidate unreachable under an Assumption Set …` and
  `REQ-MC-14.2 an unreachable candidate has no Requirement point on the chart and keeps its percentile points`** now
  expect "unreachable at $5,000,000" where they expected
  "unreachable". Name unchanged; F4-2 makes every unreachable Requirement name its ceiling.
- **C-5 (F4-3 changed a count): `Sanity` `REQ-MC-12.14 a bankruptcy share falling and a Stress-free share rising, by
  any amount, are …`** — the reversed-order check now finds 6 pairs, not 4: every pair, not neighbours. Kept by name
  in f4-names.md ("the paired error changes the threshold, not the claims"), but every-pair changed the count.
- **C-6 (F4-3 changed fixed text):** the report's and `progress`'s "no wrong-way" sentences now read "on no pair of
  amounts" and "no wrong-way pair". The kept names `… names no wrong-way step …` still hold. Their expected strings
  were updated. The integrated harness's own wrong-way finder (MonteCarloResume.fs) was rewritten to the paired,
  every-pair formula, worked Life by Life from the stored bits. The printed line, report row and JSON now carry the
  difference, its standard error and paired/independent.
- **C-7 (F4-4 method, lenient): REQ-MC-12.15 exhausted buckets.** The renegotiated body re-lives each sale's month
  and reads the month-end non-stock holdings outside the HSA plus household cash. From that it subtracts:
  - the month's withheld tax (and the settlement's);
  - December's refund (−true-up);
  - the RMD top-up;
  - stocks sold beyond forced sales less the exchanges into stocks (unmirrored spends).

  This reconstructs the buckets "as the bucket rule saw them" from outside, so it is an approximation. Subtracting
  everything that arrived after the spend can only lower the measured buckets, so the test can pass a sale that the
  bucket rule made with money still in the buckets. A seam that records the buckets at the spend would make it exact.
  Least favourable reading: treat the measure as indicative until such a seam exists.
- **C-8 (F4-S5, checked): the projection's need in a single-band year.** `REQ-MC-9.2 between 59½ and 65 the solved
  planned withdrawal funds the projected outflows, the tax estimate and the credit-reduced premium included, within $1`
  still passes. Its case has no household cash and no HSA, so outflows equal the redefined need; it measures the right
  quantity but cannot tell the two definitions apart. The new name `… the year's need split between the bands is the
  projected months' required outflows less what household cash and the HSA paid of them` covers the difference. No
  rename needed.
- **C-9 (spec reading): the projection's household cash.** In the need test, the projection's household cash pays only
  its starting 30,000. The year lived on the solved plan pays 48,663, because REQ-MC-9.14 withholds into household
  cash once the plan is solved. The plan's need is measured on a projection made before the withholding share exists.
  The test follows the Src and the spec's "the projected months'" (Σ outflows − 30,000 − HSA, over 7). If the need was
  meant to net out what household cash pays in the year as lived, the spec should say so. Least favourable reading:
  the projection's (a larger need, a larger 59½–65 part).
- **C-10 (F4-S1/F4-S2, not named): the Available ceiling's validation and grid end.** The Src fails a Run whose
  Available ceiling is below the first step or above the ceiling (F4-S1 ruling). It ends each search's grid at its own
  ceiling (F4-S2). No f4 name covers either. They are tested only indirectly: Search's Available-ceiling names and the
  integrated $10,000 Available ceiling, whose grid is $0 and $10,000. Names are owed at the next naming step.

## Observations (no ruling needed)

- **O-1: the ample REQ-MC-12.15 test passes.** `… every candidate passes under every Assumption Set and both
  correlation values` was known failing before this build (ample money passing 19 of 24). It now passes, 24 of 24,
  against 04c7cd9.
- **O-2: both Persons get the household's health level.** `RetirementLife` gives both Persons the same
  `PersonHealthLevel` (the configured per-Person benchmark, supplemental and out-of-pocket). The schedule decides who
  pays which. This is consistent with a per-Person configuration; a per-Person surcharge or supplemental would need
  more.
- **O-3: hand-worked NIIT.** The estimate's band test (short-term gains of about 635,000) is subject to the 3.8% net
  investment income tax (MonteCarloRules.md row "Net investment income tax"). The hand computation includes it.
- **O-4: the determinism hash changed** from `0xE9FFF574E110E917` to `0xB60598FDC49022EC`. It was re-recorded, with
  the reason in speed-pass.md §10. In-order and parallel runs still agree.

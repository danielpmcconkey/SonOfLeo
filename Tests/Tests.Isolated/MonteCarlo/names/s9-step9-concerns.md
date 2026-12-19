# Slice 9 — step 9 concerns

Step 7 (the independent name review applied before the Src was read) is recorded in s9-name-review.md. These are the
concerns found writing the tests. None changed what a name asserts; where the way a test reaches its behaviour
changed, it says so.

- **C-1 (data/spec): Persons first eligible for Social Security before 2025 cannot be lived.** The rules data's
  `socialSecurity.cola` starts in 2025 (MonteCarloRules.md §8.4); `SocialSecurity.piaInMonth` applies every COLA
  from the eligibility year (62), so any month a benefit is paid to a Person who turned 62 before 2025 fails with
  "Rules row socialSecurity.cola has no value for 2023". Every Person 65 or older in 2027 is such a Person. The
  tests' 65-plus Persons (born 1961) therefore have no earnings record and claim at 70 (no benefit before 2031,
  `noPrimaryBenefit`, `claimAt70`); the taxable-benefit bracket name is lived in 2029 with a spouse born 1963; the
  RMD names are lived in 2038 by Persons born in 1963 (75 that year, the RMD age), with the 2038 chained values
  worked by hand (× 0.998^11, rounded down to $50). A real household with a Person born before 1963 would fail the
  same way: the data needs COLAs from the earliest eligibility year it accepts (or the spec a rule for earlier years).
- **C-2 (name/spec): the plan has no "expected required outflows" field.** REQ-MC-9.2's plan lists the expected
  required outflows; `AnnualPlan.Plan` has none. The name `REQ-MC-9.2 the plan's expected required outflows are the
  projected months' outflows plus each Lump Sum due in them at its scheduled amount` is reached through the planned
  withdrawal that funds them (between 59½ and 65, below the cap).
- **C-3 (carried): who makes the plans and when.** `REQ-MC-9.2 a plan is made in each January after the Retirement
  Date and in the Retirement Date's month, and in no other` stays a placeholder, carried to slice 10 (the build
  plan: "who makes the plans is slice 10's Life"); s9-carried.md.
- **C-4 (reach): "January's plan projects from the balances after January's growth".** The ordering (growth, then
  the plan) is the Life's (slice 10); the test lives January's growth through `MonthSequence.afterGrowth` and makes
  the plan from the grown state, showing the plan reads the balances it is given, not December's closing ones.
- **C-5 (ruling 4 applied): slice 6's REQ-MC-3.7 expectation.** The consumer-price-indexed contribution carries
  the month's own inflation (the build lead's ruling): December 2026 502.50 (was 500), January 2027 505.0125 (was
  502.50), June 2027 517.7646984703669 (was 515.19). Changed in WorkingLife.fs with a comment citing the ruling;
  passes; each new value seen to fail (s9-seen-to-fail.md). The name is unchanged.
- **C-6 (spec reading): the planned withdrawal in the year the primary Person reaches 65.** REQ-MC-9.2's equal
  parts go over every month whose band draws tax-deferred accounts first: 59½–65 and from 65 alike. So in the
  turning-65 year the middle-band need is spread over June to December; June draws the rest of its need unplanned,
  and the later months reinvest their unused parts. The year's tax-deferred income is June's need plus six parts
  (13W/7), and the tax in the need is on that, not on W alone. The test was first written on W alone (wrong); it now
  follows the spec, worked by hand (about 213,508), and passes. If Dan meant the middle-band need to be paid in the
  middle-band months only, the spec should say so.
- **C-7 (spec reading): the "within $1" self-consistency names.** Premiums grow month by month while the planned
  parts are equal, so the projection's later months draw a little beyond their part (unplanned), and the plan's
  ACA and ordinary income exceed W (by about 214 in the test's case). The two names (`... expected credit is within
  $1 of the credit on its planned ACA income ...`, `... the solved planned withdrawal funds the projected outflows
  ...`) are tested on the plan's own projected income, with the credit and tax worked by hand from it. A third check
  keeps W within $100 of the hand solution on W alone.
- **C-8 (spec gap): the middle band's unused planned part.** REQ-MC-9.2/9.5 say the unused part of the planned
  withdrawal is reinvested in the brokerage from 65. Between 59½ and 65 the spec is silent; the Src reinvests it in
  the brokerage too (so a month's excess does not stay in household cash for a later month). The tests rely on it
  only through C-7.
- **C-9 (spec): REQ-MC-9.7's non-taxable Social Security name corrected.** The grader's "by the same amount" is
  false: ACA income counts the whole benefit; the name now says "by the whole benefit" (s9-name-review.md).
- **C-10 (configuration): the 9.5 default.** "Default 12%" can only be met by reading a configuration without the
  item; the reader refuses it (s9-failures.md). If the item is meant to be required, the spec's "default" should go.
- **C-11 (case design): the rooms in the projection.** A test of a month's room must leave the projection no
  unplanned draw of its own within the cap (else the room's self-reference in s9-failures.md decides it). The
  bracket-room test gives the brokerage enough (1,000,000) to fund every projected month; the rule-of-55 test gives
  Roth basis enough for the year (300,000) and still fails, on the room's self-reference.

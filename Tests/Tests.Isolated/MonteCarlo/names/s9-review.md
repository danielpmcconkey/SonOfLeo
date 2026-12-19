# Slice 9 — review (fresh reader)

Diff: `origin/montecarlo-build...origin/montecarlo-build-s9-names` (Src from `montecarlo-build-s9`, tests and records
from the names branch). Read against `Specs/Behavioral/MonteCarlo.md` §9–10, design I-8 to I-10 and §3.7–3.8, the
build plan's slice 9, `/tmp/mc/s9-rulings.md`, `Specs/Data/MonteCarloRules.md` §8.

Gate 0: `Checks/run-all.sh` 15 passed, 0 failed, 1 skipped (traceability, off main). `dotnet build SonOfLeo.slnx
--no-incremental` 0 warnings, 0 errors. Tests.Isolated, MonteCarlo filter: 1,004 passed, 9 failed, 21 skipped. The
9 failures are exactly those in s9-failures.md.

## Code review (CR)

**CR-1 — blocker — `AnnualPlan.fs:66` (`rooms`): a month's room counts that month's own projected unplanned draw as
"still planned".** The room is cap − YTD − (`plannedAcaAtYearEnd` − `plannedAcaAfterGrowth[i]`). The year-end figure
includes whatever the projection drew unplanned in month i and later, so month i's draw is charged against the room
that limits it, and the room collapses to 0 (PlanFunding.fs:270 fails: 0 drawn, 5,560 expected). The bracket room
(`plannedTaxDeferredAtYearEnd`) has the same form. REQ-MC-9.2 limits the *unplanned* withdrawal by "the income still
planned"; an unplanned draw is what the room limits, not part of what is planned. Fix: have `project` record, per plan
month, the projection's unplanned capped draws (tax-deferred beyond the part) and the refill's realised gains, and
take them out of "still planned" (keep the planned parts, RMDs, conversions, dividends, interest, Social Security,
rent). Add a bracket-room twin of the PlanFunding test once fixed.

**CR-2 — blocker — `AnnualPlan.fs:116` (`projectionMonthPlan`) with `:407`: the projection's December refill room is
self-referential, so an ordinary marketplace year with a refill at the Peak fails the Run (`PlanDidNotConverge`).** The
projection's refill room is `acaCapTaxDeferred − taxDeferredDistributions`, and `acaCapTaxDeferred` is solved from
`m.tax.acaIncome`, which already contains that refill's gains. Pass by pass: room 5,560 → sale realises 5,560 → room
0 → no sale → room 5,560 … (Buckets.fs:476, :496 fail). This is not a test artefact: any Life at the Peak in a
December of a marketplace year with brokerage-held buckets can hit it and discard the whole Run. Fix: give the
projection's refill the Life's own room (`roomsAtYearEnd`: cap − additive ACA income at December after the RMD top-up),
and solve `atCap` on the projected ACA income *without* the refill's own gains (see AR-1).

**CR-3 — blocker (binding ruling 1) — `AnnualPlan.fs:205` (`make`): no seam for the iteration.** `iterate`, `project`
and `next` are local; the 100-iteration limit, the $1 test and the 100th-iteration boundary cannot be reached
(AnnualPlan.fs:794, :798, :802 fail by `Assert.Fail`). Fix: extract a public
`solve (life) (year) (step: Plan -> Result<Plan, MonteCarloError>) (initial: Plan)` that owns `iterationLimit`,
`convergence` and the `PlanDidNotConverge` failure; `make` passes its projection-and-next as the step. Keep `paced` and
the credit clamp (CR-5) out of the seam or explicit parameters, so the seam tests the stopping rule alone.

**CR-4 — blocker (binding ruling 3) — `Buckets.fs:56` (`personHealth`): coverage and age are taken month by month.**
`Marketplace.isCovered` / `Medicare.isCovered` and the age-curve age are evaluated in each of the twelve months, so a
Person moves to Medicare (or up the age curve) inside the window (Buckets.fs:149: 18,757.76 vs 25,855.06). Ruling 3
takes the arrangement/refill month's coverage, age rating and levels for all twelve months. Fix: evaluate coverage and
the age-curve age once at `levelMonth` (the rules year is already `levelMonth`'s), and count a Person in the window
only for months from the Retirement Date. Note the doc comment at Buckets.fs:21–26 describes the current behaviour and
must change with it.

**CR-5 — blocker — `Buckets.fs:42` (`socialSecurityAt`): a later year's month takes the benefit after the level
year's December COLA.** For an arrangement in May, months of the next year get December's level, which carries a COLA
the arrangement month does not (Buckets.fs:230: 24,920 vs 25,080). REQ-MC-10.1: "at the month's levels", "no further
inflation". Fix: a benefit being paid in `levelMonth` is taken at its `levelMonth` amount in every window month it is
scheduled; one first paid later in the window is taken at its first amount deflated to `levelMonth`'s COLA level (or,
simpler and spec-equivalent, its PIA with COLAs only through `levelMonth`). Rent: unchanged (already the month's
schedule).

**CR-6 — blocker (slice 3's file) — `Src/Ui.InterfaceBridge/InterfaceContracts/MonteCarloHouseholdContracts.fs:161`:
`bracketFillTopRate` is required, though REQ-MC-9.5 gives it a default (12%).** Every other defaulted item in this
contract is `option` with `Option.defaultValue` in the converter (degrees of freedom, chained-CPI gap, bonus deferral,
vest years). AnnualPlan.fs:821 fails at the reader. Fix: `bracketFillTopRate: float option`, defaulted to 0.12 in
`MonteCarloHouseholdConverters` beside the others. Agree with C-10: the spec's "default" stands.

**CR-7 — should-fix — `AnnualPlan.fs:25` (`creditFallsAfter`) and `:148` (`paced`): the solver departs from design
I-9 without a ruling.** I-9 iterates (W, T, X) ← F(W, T, X) from zero and takes the last computed values; it argues
that the start at zero reaches the smaller-credit fixed point. The Src adds (a) Aitken extrapolation and midpoint
damping of W, and (b) after 20 iterations a clamp that lets X only fall. (b) can declare convergence on a credit that is
*not* the credit of the plan's own projection (the clamped X equals the previous X while F's X is higher), i.e. it can
mask exactly the non-convergence REQ-MC-9.2 says fails the Run, and it makes the "expected credit within $1 of the
credit on its planned ACA income" name false in those cases. (a)'s comment "neither changes what the iteration
converges to" is not true at the cliff: an extrapolated step can jump to the other fixed point. Neither is tested (no
test reaches 20 iterations). Fix: take both to the build lead for a design amendment to I-9 (or remove them once CR-2
removes the oscillation that motivated them), and test each through the CR-3 seam.

**CR-8 — should-fix — tests: no ACA-cliff convergence test.** The build plan ("an ACA-cliff case whose income sits
just under the cutoff") and design I-9/AR-15 require `AnnualPlan.make` tested at a configuration whose ACA income sits
just under the cutoff, for convergence and for the smaller-credit fixed point. AnnualPlan.fs:923 (planned exactly at
cutoff − margin) is the cap holding, not the cliff case without the policy's choice (income driven to the cutoff by
outflows the cap cannot hold back). Add it.

**CR-9 — should-fix — `MonthSequence.fs:42, :72, :110`: REQ annotations in Src doc comments** ("(REQ-MC-7.1)",
"REQ-MC-7.1's order"). Base `montecarlo-build` Src has none; retired 2026-07-31
(`no-req-annotations-in-source.md`). Fix: "the month's order" / "steps 2 to 5 of the month".

**CR-10 — note — `AnnualPlan.fs:31` (`Plan`): no expected required outflows.** REQ-MC-9.2's plan "sets the expected
required outflows"; the record has none, so the test reaches it only through W (C-2). Add the field (the projection's
outflows summed, Lump Sums at their scheduled amounts) and test it directly.

**CR-11 — note — `MonteCarloError.fs:166`:** the message hard-codes "100"; `AnnualPlan.iterationLimit` is the source
of truth. Pass the limit in the case or say "within the iteration limit".

**CR-12 — note — `AnnualPlan.fs:324`:** the initial plan's `projectedTax = Unchecked.defaultof<YearTax>` is a null
record. Today every returned plan has iterated at least once, but a seam (CR-3) would expose it. Make it
`YearTax option` or compute it on the start state.

## Architecture review (AR)

**AR-1 — should-fix — `AnnualPlan.fs:116` vs `:66`/`:94`: the projection does not run the Life's own room rule.**
REQ-MC-9.2: the projection "runs the Life's own rules". The Life limits an unplanned draw by `rooms` (ACA income,
additive measure); the projection by `projectionMonthPlan` (tax-deferred distributions against `acaCapTaxDeferred`, a
cap re-solved each iteration), and its refill by the same tax-deferred measure, which ignores brokerage gains. Two
room rules can disagree on the same path; CR-2 is one result. Fix: one room function, used by both, parameterised by
the plan's "still planned" per month (after CR-1).

**AR-2 — note — `Buckets.fs:27` (`netNeed`):** re-implements the month's Floor, rent, spouse income and healthcare
outside `RetirementMonth`. The level semantics differ (levelMonth, no trend), so a separate function is justified, but
the per-line pieces (Floor at a price level, the marketplace/Medicare premium at a given growth and age) should be
shared helpers so the two cannot drift.

**AR-3 — note — `WorkingLife.fs:156`:** a slice 6 Src change inside slice 9 (`inflationAt` → `inflationThrough`).
Sanctioned by slice 9 ruling 4 and recorded (C-5); no action.

Placement, compile order (`DeterministicPath` … `AnnualPlan` after `RetirementMonth`), dependency direction and
visibility: nothing found. No SonOfLeo writes or reads; no clock reads; determinism: the solver is serial and its
per-call mutable cache (`refillTargets`) is valid, since `Buckets.refillTargets` reads only prior years' Medicare income
and the overlay's December inflation, both fixed within one `make`. Household facts: none (invented birthdates and the
exemplar only).

## The test writer's records

**s9-failures.md** — agree with all nine as Src: rows 1–3 CR-3; row 4 CR-1; rows 5–6 CR-2 (same self-reference
class, but the root is the projection's separate room rule, AR-1, not only the "still planned" term); row 7 CR-4;
row 8 CR-5; row 9 CR-6. The two reclassified "not failures" (C-6, C-7) are correctly reclassified.

**s9-step9-concerns.md**
- C-1: see below.
- C-2: agree; CR-10.
- C-3: agree; carried correctly (slice 10 makes the plans).
- C-4: agree; the test shows the plan reads the state it is given, which is all slice 9 can show.
- C-5: agree; ruling 4 applied and seen to fail.
- C-6: agree the test follows the spec's words (equal parts over every tax-deferred-first month, both bands). It
  is a real spec question: the reading pushes the year's tax-deferred income above the middle-band need (13W/7), which
  in a marketplace year spends ACA room on reinvestment. Raise to Dan via flags; no Src change now.
- C-7: agree; testing the self-consistency on the plan's own projected income is right, and the $100 hand check on W
  keeps it from being tautological.
- C-8: agree it is a spec gap; the Src's reinvestment is the reasonable reading (mirrors 9.5/9.9). Flag for the spec.
- C-9: agree (ACA income counts the whole benefit; rules data §9).
- C-10: agree; CR-6.
- C-11: agree; after CR-1 the rule-of-55 case should pass without the 300,000 Roth workaround mattering.

Tests generally: expected values are worked by hand from the spec and rules data, every assertion goes through the
perturbable `Check` (seen to fail, s9-seen-to-fail.md), and the `check.True` guards are preconditions beside an exact
assertion, not the assertion. One soft spot: Social Security amounts in the Net Need and bracket tests
(`benefitsPaid`, `benefitsOn`, AnnualPlan.fs:237, Buckets.fs:58) come from the Src's benefit computation. The
relation under test (need = Floor − benefit) is still independent, and the benefit itself is slice 5's tested
behaviour, so this is acceptable; a hand value for one case would close it.

## C-1 — Social Security COLAs before 2025

**Verdict: a data defect, not Src.** `SocialSecurity.piaInMonth` applies the COLA of each year from the eligibility
year, exactly as rules data §8 states ("Applies to the PIA from December of the eligibility year, whether or not
claimed", 20 CFR 404.271(b)). The §8.4 table and `rules-2027.1.json`'s `socialSecurity.cola` hold only 2025 and 2026,
and the `ColaSeptToSept` projection only carries values forward. So the Src correctly refuses a year it has no value
for. (The PIA itself is fine for earlier eligibility years: bend points derive from the AWI series, which goes back to
1951.)

**Fix that keeps the spec's meaning:** add the enacted COLAs to §8.4 and the JSON for every year from the earliest
eligibility year the simulator must serve — at least December 2022, 2023 and 2024, and back to the eligibility year
(62) of the oldest Person a configuration can name — each read in its source document (SSA's annual COLA notice in the
Federal Register) and marked like the other rows. Do **not** change the Src to skip missing COLAs or to project them
backwards from the Life's inflation: both give a benefit the law does not pay for years whose values are known. As a
should-fix alongside: check rules coverage when the Run starts (each Person's eligibility year against the COLA row's
first value), so an uncovered household fails before any Life with a message naming the row, rather than mid-Life at
the first benefit month. Once the data is in, the slice 9 tests' 65-plus Persons need no longer be made benefit-less
or moved to 2038 (a later clean-up, not required).

## Disposition (fixer, 2026-12-19)

- **CR-1 / CR-2 / AR-1 — fixed.** One room function, `AnnualPlan.rooms`, used by the Life's months (`monthPlan`) and
  by the plan's projection (the same `monthPlan`, with the plan's refill targets). A month's room is the cap less the
  year-to-date income and the income still planned; the plan records the still-planned income per month as the
  projection's income from that month's growth to the year's end less what the unplanned draws of that month and
  the later ones added (funding beyond the planned part, its brokerage gains, Roth earnings, and December's refill
  gains). So no month's draw is charged against its own room, and an earlier pass's unplanned draws are not reserved
  against later passes (the ruling's "excluding that month's own unplanned draw" taken with REQ-MC-9.2's "income
  still planned": an unplanned draw is never planned). `projectionMonthPlan` and `acaCapTaxDeferred` are gone; the
  projection's refill takes the Life's year-end room. The withdrawal at the cap is solved on the year without the
  refill's gains (the refill takes what room the year leaves). The rule-of-55 test and both December-refill tests
  pass. The bracket room has the same form; its existing test (PlanFunding.fs, "from 65 an unplanned tax-deferred
  withdrawal is limited to the bracket top ...") passes; no further twin was added.
- **CR-3 / CR-11 / CR-12 — fixed.** `AnnualPlan.solvePaced pace life year step initial` owns the limit, the $1 test
  and the failure; `solve` is the same with no damping; `make` passes its projection-and-next as the step. The three
  names are written through `solve` with scripted steps. `PlanDidNotConverge` carries the limit and its message uses
  it. The first plan's `projectedTax` is a zero tax record.
- **CR-4 — fixed (ruling 3).** Net Need takes each Person's coverage, age rating, medical growth and Medicare rules
  at the level month for all twelve months (one healthcare figure, counted for each window month from the Retirement
  Date). Doc comment rewritten.
- **CR-5 — fixed.** `SocialSecurity.scheduledBenefitAtLevel`: the benefit with the COLAs effective by the level month
  only; Net Need uses it for every window month. The "Social Security beginning within the twelve months" test's
  expected value follows (December 2027's COLA no longer counted): 24,000 − 10b.
- **CR-6 — fixed.** `bracketFillTopRate: float option` in the contract, defaulted to
  `HouseholdConfig.defaultBracketFillTopRate` (0.12) in the converter; design §8.1 lists the default. Two
  configuration tests (absent → 0.12, given → its value); the slice 3 lists and the two "items without a default"
  names drop the item.
- **CR-7 — fixed.** The credit clamp is removed. The damping stays as a `Pace` (`damped`): it only chooses where the
  next pass starts; acceptance is on an undamped step. Recorded in design I-9. Without the clamp every plan test
  converges, the ACA-cliff case included (no oscillation to report).
- **CR-8 — fixed.** New test: Floor 5,750, IRA only, benchmark 420; the year with the credit sits at about 85,629
  (between the cap and the cutoff), without it at about 102,800. It failed against the Src (the plan settled on the
  larger credit, 14,539.35: where the cap held W back, X was taken at the cap even when outflows forced the year past
  the cutoff). Src fixed: X is the credit on the year the next pass projects, at the cap or beyond it where forced
  draws take it there. The plan now settles on no credit, as design I-9 says.
- **CR-9 — fixed.** No REQ ids in MonthSequence.fs comments.
- **CR-10 / C-2 — fixed.** `Plan.expectedRequiredOutflows` (the projected months' outflows, Lump Sums included);
  tested directly in the existing name beside the kept indirect check.
- **AR-2 — fixed.** `RetirementMonth.floorChargeAt` and `personHealthcareAt` are the month's own Floor and healthcare
  with the price level, coverage month and growth as parameters; the month and Net Need both call them.
- **AR-3 — no action** (sanctioned, recorded).
- **C-1 — fixed (data).** §8.4 and `socialSecurity.cola` now hold the enacted COLAs effective December 2000 to 2024
  (SSA OACT, ssa.gov/oact/cola/colaseries.html, read 2026-12-19; the table's convention: the year effective with
  December's benefit). The wage index (from 1951), wage base (from 1937) and bend points (derived from the wage index)
  already reached back. `InitialState.prepare` refuses a Person whose eligibility year is before the COLA row's first
  year, or indexing year before the wage index's (`SocialSecurityYearBeforeRulesData`, naming the Person, row and
  year); two tests. spec-edits.md S9-2. The slice 9 tests' workarounds (benefit-less 1961 Persons, 2029 and 2038
  years) weaken no assertion and are kept; their comments say so.
- **C-6 — no change** (ruled; the lead raises it with Dan). **C-8 — spec edit** REQ-MC-9.2 (S9-1); the Src already
  reinvested.

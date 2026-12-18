# Slice 7 — fresh review (CodeReviewer, then ArchReviewer)

Diff: `git diff origin/montecarlo-build...HEAD` on `montecarlo-build-s7-names` (7956368). Gate 0: `Checks/run-all.sh`
15 pass, 1 skip (traceability, off main); `dotnet build SonOfLeo.slnx -m:2` 0 warnings, 0 errors. MonteCarlo tests:
712 pass, 42 skipped, 1 fail. The one failure is the known cash-mirroring test (`s7-failures.md`, ruled: cash is
mirrored like bonds), so it is not reported again here.

REQ-MC-6.3 / 6.4: no module-level mutable, cache or shared lazy value. `exchangeOrder` is a `lazy` made inside each
`fundMonth` call, and `conversions` is a fresh array. Nothing writes to SonOfLeo. The tests use invented inputs only.

These were checked and found to follow the spec:
- the bands' orders, by the primary Person's age on the month's first day (9.3, 9.4, 9.5);
- the exhausted order: the band's order with caps lifted, then other permitted tax-deferred accounts, then Roth
  without additional tax, and the HSA excluded (9.8);
- the 9.13 sort: kind, then older birthdate, then larger balance, then index;
- the per-owner 59½ for Roth (9.11);
- the HSA from the holder's 65th birthday (9.12);
- the bracket and ACA cap room used as a budget across accounts.

## Code review

**CR-1 — should-fix — Src/Business.FinancialServices.MonteCarlo/Funding.fs:298-310 (with `withdraw`, :147)**
Problem: the planned tax-deferred withdrawal goes through `withdraw`, which reduces the bucket rule's class (cash, then
bonds, below the Peak) for the whole planned amount. Then `reinvest` puts the part the outflows do not use into
brokerage stocks. So every dollar of bracket-fill excess turns cash or bonds into stocks. From 65 the bracket fill
routinely exceeds outflows (REQ-MC-9.5). There the cash and bond buckets drain each month by the full planned amount,
not by the outflows, and they refill only in a December at the Peak (REQ-MC-10.3). The excess is not an outflow, and
REQ-MC-10.4 says only outflows are funded bucket-first.
Fix: apply the bucket rule only to `plannedUsed`, and take the excess from the account's stocks, or keep the mix. One
way: split the planned draw into a used part (`withdraw`) and an excess part sold as stocks, mirrored where the account
holds none. Test (slice 9 may own it, but the code is here): below the Peak, give a planned withdrawal of 6,000 against
outflows of 4,000 from a 401k holding bonds and stocks. The household's bonds should fall by 4,000, not 6,000.

**CR-2 — should-fix — Src/Business.FinancialServices.MonteCarlo/Funding.fs:179, 228-236, 317**
Problem: `capRoom` is the room given at the month's start, and it shrinks only by this month's capped tax-deferred
draws. Before 59½ the brokerage is drawn ahead of the rule-of-55 plan. The gains that sale realises count as ACA
income, but they are not taken off `capRoom`. So the plan can then be drawn up to the stale room, which pushes the
year over the cutoff while a choice of source remained (REQ-MC-9.7: "wherever it has a choice of source"; REQ-MC-9.2:
room is the cap less year-to-date actual income). The whole credit is lost for one dollar over.
Fix: within `fundMonth`, take the month's realised brokerage gains (`sales` so far) off `capRoom` before a capped
draw. Test: before 59½, rule of 55, brokerage 1,000 holding 800 of gain, room 2,000, outflows 5,000. The 401k may pay
only 1,200 within the cap; the rest comes from Roth basis, or from the exhausted order.

**CR-3 — note — Src/Business.FinancialServices.MonteCarlo/Funding.fs:200-214 (`drawRoth`)**
Problem: `split` is computed on `got`, the sum of `withdraw`'s parts, not on `permitted`. Below the Peak, `bucketSpend`
splits an amount into cash plus (amount − cash). Their sum can exceed the amount by one ulp; a quick probe found this
in about 3% of random pairs. With `amount = basis`, an owner under 59½ then withdraws 1e-12 of earnings, and
`rothAdditionalTaxBase` is above 0. That is a withdrawal carrying additional tax (REQ-MC-9.8), in noise form. The money
is negligible, but any later invariant such as `additionalTaxBase > 0 ⇒ error` would trip at random.
Fix: clamp `got` to `amount` before splitting, or split on `min got permitted`.

**CR-4 — note — Funding.fs:355 (`orderExhausted`)**
Problem: the exhausted order runs whenever `need > 0.0<usd>`. A residual `need` of one ulp, left by `withdraw` in the
same way as CR-3, makes it draw a dust amount and set `orderExhausted = true`. Nothing reads the flag yet. Bankruptcy
itself is safe, because of `unfundedTolerance` (0.001).
Fix: gate the exhausted loop and the flag on `need > unfundedTolerance`, or remove the flag until a consumer exists.

## Tests

**CR-5 — should-fix — Tests/Tests.Isolated/MonteCarlo/RothHsa.fs:277 and :290**
Problem: both claims fall outside what `fundMonth` decides. `fundMonth` pays from the HSA only the
`outOfPocket`/`medicarePartsBAndD` inputs.
- The "pays neither supplemental coverage nor marketplace premiums" test passes zero qualified inputs, so it cannot
  fail.
- The "both Persons' Part B and D" test passes one household total, so "both Persons" is never exercised.

The step 9 concerns already say the claim is slice 8's.
Fix: carry both names to slice 8 (skip with the reason, as `s7-carried.md` does), or reword them to what is tested:
"pays the qualified Medicare total it is given" and "pays nothing of outflows outside the qualified inputs".

**CR-6 — note — no test with `plannedWithdrawal > 0`**
Problem: the build plan assigns the planned withdrawal to slice 9, so this is not a gap in slice 7's names. Still,
CR-1's path (planned draw, excess reinvested, `reinvested`, `stocksBought`) is untested anywhere. Slice 9 should
cover CR-1's case.

## Architecture review

**AR-1 — should-fix — Src/Business.FinancialServices.MonteCarlo/AdditionalTax.fs:14 vs Availability.fs:22-26**
Problem: there are now two rule-of-55 judgements:
- `AdditionalTax.ruleOf55Applies` reads `rules.ruleOf55Age`. After this change only tests call it.
- `Availability.ruleOf55` hard-codes `55`. This is the one the funding order uses.

The rules data and the engine can therefore disagree, and the rules-data one is dead in Src.
Fix: one function. `Availability.ruleOf55` should take the age from the rules data, or call `ruleOf55Applies`. Delete
or reuse the other.

**AR-2 — note — Funding.fs:344 `earlyDistributionBase = 0.0<usd>`**
Problem: this result field is constant by construction (REQ-MC-9.8). A field that can only be zero invites a consumer
to rely on it.
Fix: drop it from `FundedMonth`, and let slice 8's tax inputs use 0 with a rationale comment.

**AR-3 — note — Funding.fs:31-38, 361 (`rothConversions` in, `rothConversionsAfter` out)**
Problem: Roth contribution basis lives in `LifeState`, but conversions are threaded through the inputs and the result.
One Roth fact is kept in two places, and the caller has to carry the conversions month to month.
Fix: none needed for slice 7, since the baseline converts nothing. If a policy turns conversions on, move them into
`LifeState` beside the basis.

**AR-4 — note — Funding.fs:181-190**
Problem: the order among Roth accounts (Roth IRAs before Roth employer plans, then older owner, then larger balance)
is not in the spec. 9.13 covers only tax-deferred accounts.
Fix: flag it for the spec owner, or state it in a rationale comment.

## Disposition (fixer, 2026-12-18)

- **s7-failures (cash mirroring):** by ruling, the name was aimed wrong. Renamed to claim cash is mirrored like
  bonds (`s7-step9-concerns.md`, "Fixer rulings applied"); the Src is kept; REQ-MC-10.4 clarified (`spec-edits.md`
  S7-1). The test passes.
- **CR-1 — fixed.** `Funding.fundMonth` splits each account's planned draw: the part that funds outflows goes through
  the bucket rule (`withdraw`); the excess is sold as the account's stocks (`withdrawSpending … [Stocks, rest]`,
  mirrored where the account holds too few) and reinvested as brokerage stocks. Test: `REQ-MC-9.5 REQ-MC-10.4 below
  the Equity Peak, a planned tax-deferred withdrawal above the month's outflows reduces bonds only by the outflows …`
  (planned 6,000, outflows 4,000: household bonds fall by 4,000; household stocks unchanged). Design §3.8 notes it.
- **CR-2 — fixed.** Before each capped tax-deferred draw, gains realised by the month's brokerage sales so far (not
  yet charged) are taken off the cap room. Test: `REQ-MC-9.7 REQ-MC-9.3 before 59½, gains the brokerage realised
  earlier in the month count against the ACA cap room …` (the reviewer's case: the 401k pays 1,200, Roth basis
  2,800).
- **CR-3 — fixed.** `drawRoth` counts `min amount got`, so a split that returns a hair more than the basis never
  books earnings. Test (REQ-MC-9.8 / 9.11): a Roth IRA withdrawal of its whole basis split between cash and bonds,
  numbers chosen so the parts sum 4.5e-13 over; earnings and the additional-tax base exactly 0.
- **CR-4 — fixed.** The exhausted order runs only while `need > unfundedTolerance`, so a rounding remainder neither
  draws dust nor sets `orderExhausted`. Test (REQ-MC-9.8): an IRA meeting outflows in full whose cash/bond split
  sums 4.5e-13 under; the order is not exhausted.
- **CR-5 — fixed.** `MonthInputs.medicarePartsBAndD` is replaced by `premiums: PersonPremiums list` (each Person's
  Part B and D, supplemental coverage, marketplace); `fundMonth` gives the HSA only the Part B and D sum. The "both
  Persons'" test passes the two Persons' premiums separately (349.83 and 293.10); the "neither supplemental nor
  marketplace" test passes a Part B and D premium beside supplemental and marketplace ones and sees the HSA pay only
  the former. Both were seen to fail against a Src that pays the wrong premiums.
- **CR-6 — covered** by CR-1's test (planned withdrawal above outflows, `reinvested`, `plannedWithdrawalTaken`).
- **AR-1 — fixed.** One rule-of-55 function, `Availability.ruleOf55`, taking the rules data's age
  (`additionalTax.ruleOf55.age`). `AdditionalTax.ruleOf55Applies` is deleted. The age is read once into
  `InitialState.Context.ruleOf55Age` for the engine; `PositionCheck.positionAt`/`compute` take it, and
  `FiTest.FiTestInputs` carries it (`inputsFrom` takes it). `classify`, `classifyAfterRollover` and
  `TaxDeferredOrder.carriesAdditionalTax` take it as their first argument; test call sites pass it (the rules data's
  `ruleOf55Age` in Taxes.fs; 55 in stubs).
- **AR-2 — fixed.** `FundedMonth.earlyDistributionBase` is removed; the type's comment says why the tax inputs take
  it as zero.
- **AR-3 — noted** in design §3.8 (move conversions into `LifeState` if a policy turns them on). No code change.
- **AR-4 — fixed by spec.** The order (Roth IRAs before Roth employer plans; older owner first; larger balance) is
  written into REQ-MC-9.11 (`spec-edits.md` S7-2) and tested: three REQ-MC-9.11 tests in RothHsa.fs (kind, owner,
  balance).
- **Slice rulings:** ruling 1 noted in `s7-step9-concerns.md` (already, and restated); ruling 2's rule-of-55/Roth
  reading flagged in `flags.md` ("Slice 7 ruling 2"); rulings 3 and 4 needed no change (the 15th-of-month tests cite
  REQ-MC-6.5).

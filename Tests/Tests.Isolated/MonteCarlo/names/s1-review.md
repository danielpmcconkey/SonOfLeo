# Slice 1 — fresh review (CodeReviewer, then ArchReviewer)

Diff: `git diff origin/montecarlo-build...montecarlo-build-s1-final` at a5fbf76.

## Gate 0

- `Checks/run-all.sh`: 14 passed, 0 failed, 1 skipped (traceability, off main).
- `dotnet build SonOfLeo.slnx`: 0 warnings, 0 errors.
- `Tests.Isolated` MonteCarlo: 49 passed, 2 failed. Both failures are the known Part D base premium
  rounding (cent, not $0.10), already ruled and left to the fixer. They are not repeated below.

## Data files against the Markdown (independent spot-check)

I read these values in `MonteCarloRules.md` and `MonteCarloAssumptionSets.md` and compared them
by hand with the JSON. All of them match.

- **§1:** MFJ 22% 2027 104,050; single 37% 2027 661,375; single 32% 2026 201,775; single standard
  deduction 2027 16,600; unmarried 65+ 2026 2,050; senior deduction 6,000 Scheduled with zero from
  2029; gains MFJ 20% 2027 633,600; gains single 20% 2026 545,500; NIIT 3.8% at 250,000 / 200,000;
  §86 32,000 / 44,000 / 25,000 / 34,000.
- **§3:** deferral 25,500 (CPI, down $500, not checked); Roth catch-up 155,000 (down $5,000); HSA
  family 8,750 / 9,000 (Chained, nearest $50); catch-up 60–63 11,250 / 11,750.
- **§4:** RMD bands, including 1959 marked proposed and 75 from 1960; divisors 88 → 13.7,
  95 → 8.9, 119 → 2.3, 120+ → 2.0.
- **§7:** the NC rate schedule 3.99 / 3.49×3 / 3.24×3 / 2.99; standard deduction 25,500 / 12,750.
- **§8:** bend points 1,286 / 7,749 and 1,340 / 8,077; AWI 1977 9,779.44, 2009 40,711.61,
  2016 48,642.15, 2025 72,800.33; wage base 1966–67 6,600, 1979 22,900, 2027 192,300; COLA 2.8% and
  3.6%; FRA for 1959 is 802 months; worker, spousal and DRC monthly rates; payable fraction 2035
  83.4, 2080 66.3, 2100 65.0.
- **§9:** 2027 applicable band 200–250 runs 6.78 → 8.66; poverty guideline for size 7 in 2026 is
  50,040, plus 5,680 per additional person; age curve 15 → 0.833, 59 → 2.603, 63 → 2.952,
  64+ → 3.000.
- **§10:** Part B premium 202.90 / 209.40; Part A deductible 1,736 / 1,776; Part D deductible
  615 / 700; Part D out-of-pocket cap 2,100 / 2,400; 2027 single IRMAA thresholds
  112 / 141 / 177 / 212k and MFJ 224 / 282 / 354 / 424k; 2027 Part D surcharges 15.40 to 96.40;
  2026 Part B surcharges 81.20 to 487.00.
- **§12:** real-wage differential 1.14%; medical trend 4.5%.
- **Assumption Sets:** every number in the Summary table (four sets, 14 leaves each, 56 values),
  BlackRock marked Arithmetic and the others Geometric, and each `filledFrom` mark (current,
  Historical, Vanguard). Market history: the CSV's SHA-256 matches its version file.

## Does `check-montecarlo-data.sh` fail on drift?

I seeded each change below, ran the check, then reverted it. The tree is clean afterwards.

- **It fails (exit 1) on:**
  - a rules value (104,050 → 104,000);
  - a Markdown change, caught by both the hash and the value check;
  - an Assumption Set value, convention, `filledFrom`, `asOf`, real cash spread or version;
  - a change to either Assumption Sets file;
  - a change to `MarketHistory.md` or `MarketHistory.csv`;
  - a rounding step or mode;
  - a Scheduled after-value;
  - a rules version;
  - a payable-fraction, Uniform Lifetime, RMD-age, FRA, age-curve or applicable-percentage cell;
  - flipping a ✔-checked row to `checked: false`;
  - a source string.
- **It passes (exit 0), so the drift escapes:** CR-1 to CR-5 below.

The determinism check also fails when `Math.Pow` is seeded into a core file.

## Findings

### CR-1: should-fix. The check never compares a row's projection rule with the document

- **Where:** `Checks/check-montecarlo-data.sh:259-263`.
- **Problem:** The script reads `md.rule` and only looks for it somewhere in the section text. It
  never compares it with `projection.rule`. With each rule changed to CPI or Chained, the check
  passes:
  - `federal.ordinaryBracket.mfj.22`
  - `limits.hsa.family`
  - `limits.electiveDeferral`
  - `aca.povertyGuideline.size3`
  - `medicare.partB.premium`
  - `medicare.irmaa.threshold.mfj.2`
  - `state.nc.standardDeduction.mfj`

  The header (line 7) says the check covers the rule. The rule is the projection property that
  matters most.
- **Fix:** Fail unless `md.rule` equals `projection.rule`, or maps to it for the named row
  methods. Then check that the literal sits in that row's cell or Projection line, not just
  anywhere in the section.

### CR-2: should-fix. Derivation parameters are not compared with the document

- **Where:** `Checks/check-montecarlo-data.sh:289-297`.
- **Problem:** Each `parameters` literal is only searched for in the document. Its value is never
  compared with `baseAmount`, `awiBaseYear`, `numerator` or `denominator`. These seeds all pass:
  - bend point 2 `baseAmount` 1085 → 1086;
  - bend point 1 `awiBaseYear` 1977 → 1978;
  - wage base `baseAmount` 60600 → 60000;
  - Part D surcharge 3 `numerator` 39.5 → 39.
- **Fix:** Tag each parameter locator with the field it states, and fail when that field's value
  differs from the literal's value.

### CR-3: should-fix. `checked: true` on a "not checked" row passes

- **Where:** `Checks/check-montecarlo-data.sh:282-288`.
- **Problem:** The check only inspects `checked` when it is false. I set `limits.electiveDeferral`
  to `checked: true` and the check passed. The report would then stop naming an assumption
  (REQ-MC-14.8).
- **Fix:** Fail when a row has a `notChecked` locator but `checked` is true. Better, fail when the
  set of `checked: false` ids differs from a list in the script, taken from design §7.2.

### CR-4: should-fix. Deleting a rules row passes the check and the loader

- **Where:**
  - `Checks/check-montecarlo-data.sh:474-485`;
  - `Src/Business.FinancialServices.MonteCarlo/RulesData.fs`, `create`.
- **Problem:** The "claimed by no row" check works per Markdown row label. Another JSON row claims
  the same label, so deleting the row is not noticed. These seeds all pass:
  - `limits.hsa.catchUp` removed;
  - `limits.catchUp50` removed;
  - `federal.niit.threshold.mfj` removed.

  `RulesData.create` only checks rows that tables or other rows reference. The loss would show up
  much later, as `RulesRowNotFound` inside a Life.
- **Fix:** Claim each (row, column) or (row, value) cell, not the label. Alternatively, have the
  check compare the id set with an expected list.

### CR-5: note. Table-level flags and roundings are checked for presence only

- **Where:** `Checks/check-montecarlo-data.sh` (`table_md`, about line 300 onwards).
- **Problem:** These seeds pass:
  - `socialSecurity.piaRounding.to` 0.1 → 1;
  - `states.NC.medicaidExpansion` → false;
  - `aca.povertyGuidelineLagYears` → 0;
  - IRMAA tier 5 `atThresholdInTier` → false.
- **Fix:** Compare each value with its literal, as CR-2 does for parameters.

### CR-6: note. `Nearest` and `NearestHalfUp` behave identically

- **Where:** `Src/Business.FinancialServices.MonteCarlo/RulesProjection.fs:77-79`.
- **Problem:** Design §7.2 offers both modes, and the data uses both, but the code treats them the
  same and no test puts a tie through either one. Either one mode is redundant, or `Nearest` was
  meant to differ (ties to even?).
- **Fix:** Ask Hobson for a ruling. Then either merge the two modes or give them different code,
  with a tie test.

### CR-7: note. A REQ annotation in source

- **Where:** `Src/Business.FinancialServices.MonteCarlo/RulesProjection.fs:130`.
- **Problem:** The comment carries "(REQ-MC-4.2, 4.3)". REQ annotations in source were retired
  (`CompoundedLearnings/articles/architecture/no-req-annotations-in-source.md`).
- **Fix:** Drop the parenthesis.

### CR-8: note. The converters' refusals are neither tested nor reported as verified

- **Where:** `Src/Ui.InterfaceBridge/BoundaryConverters/MonteCarloDataConverters.fs`.
- **Problem:** None of these refusals is exercised:
  - the market-history hash mismatch, which is the run-time half of design §7.4;
  - an unexpected header;
  - a month out of sequence;
  - an unknown rule or rounding mode;
  - a missing projection parameter;
  - the Assumption Set convention, correlation and persistence checks.

  No requirement owns these, so the plan says they should be verified and reported in the slice
  report. No slice 1 file records that.
- **Fix:** Verify them and record the result in the slice report.

### CR-9: note. `settings` reads the first year of a row that should be read at its last

- **Where:** `Src/Business.FinancialServices.MonteCarlo/RulesProjection.fs:16-20`.
- **Problem:** `settings` reads the differential and trend rows at their first set year. Both rows
  have one year today. If either gains a second year, the old figure is used.
- **Fix:** Read at `RulesRow.lastYear`.

### CR-10: note. The wage base recomputes every earlier year

- **Where:** `Src/Business.FinancialServices.MonteCarlo/RulesProjection.fs`, the `WageBaseFromAwi`
  arm.
- **Problem:** `WageBaseFromAwi` calls itself for `year − 1` all the way back to 2027. So
  projecting every year of a Life costs O(years²) per Future. That is harmless now, and worth a
  look when slice 2 builds `rulesYears`.

### AR-1: note. Two deterministic-math helpers will sit apart from slice 2's module

- **Where:** `Src/Business.FinancialServices.MonteCarlo/RulesProjection.fs:41-63`.
- **Problem:** `intPow` and `twelfthRoot` are private here. Slice 2 creates `DeterministicMath.fs`
  earlier in the compile order.
- **Fix:** When slice 2 lands, move them there and reuse them, so there is one bit-stable pow and
  root.

### Other passes

- **Placement and layering:** core references `App.Utility` only, and the bridge parses with
  `Utilities.Json`. Compile order matches the plan.
- **Errors:** `MonteCarloError` has no wildcard `ToMessage`.
- **Household and database:** I found no household facts. Nothing writes to SonOfLeo or reads it.
- **Determinism:** the core uses IEEE basic operations only. `pow` and the twelfth root are done
  in-house, and there is no static mutable state.
- **Tests:**
  - Every railroad is wrapped.
  - I recomputed eight expected values independently, with decimal arithmetic. They are AWI
    2026–27, bend points 2030, wage base 2028, the 2030 Chained factor with two edges, the 2029
    Part B premium and the COLA. All match the comments.
  - No expected value is taken from the code under test.
  - No waived id is cited.

## Disposition (fixer, 2026-12-18)

Rulings from the build lead. After the fixes: `dotnet build SonOfLeo.slnx` 0 warnings; MonteCarlo
tests 52/52 pass; `Tests.Isolated` 591/591 pass; `Checks/run-all.sh` 14 passed, 0 failed,
1 skipped (traceability, off main).

**Failures 1 and 2 (`s1-failures.md`).** Src bug, fixed: `medicare.partD.basePremium` rounds to
`Nearest 0.1`, as every Medicare premium does (R3, now in the rules data's Conventions). Both
tests pass unchanged.

**Seeded changes.** Each of the reviewer's seeds was applied to the rules file one at a time, the
check run, and the file restored. Every one now fails (exit 1), with the first message shown:

- CR-1 `federal.ordinaryBracket.mfj.22` → CPI: `rule CPI but the document says "Chained" (Chained)`
- CR-1 `limits.hsa.family` → CPI: `rule CPI but the document says "Chained" (Chained)`
- CR-1 `limits.electiveDeferral` → Chained: `rule Chained but the document says "CPI" (CPI)`
- CR-1 `aca.povertyGuideline.size3` → Chained: `rule Chained but the document says "CPI" (CPI)`
- CR-1 `medicare.partB.premium` → CPI: `rule CPI but the document says "Trend" (Trend)`
- CR-1 `medicare.irmaa.threshold.mfj.2` → CPI: `rule CPI but the document says "MFJ = 2× single" (IrmaaMfjFromSingle)`
- CR-1 `state.nc.standardDeduction.mfj` → CPI: `rule CPI but the document says "Frozen" (Frozen)`
- CR-2 bend point 2 `baseAmount` 1085 → 1086: `baseAmount 1086 but the document says "1,085"`
- CR-2 bend point 1 `awiBaseYear` 1977 → 1978: `AWI(1978) is 10556.03 but the document divides by "9,779.44"`
- CR-2 wage base `baseAmount` 60600 → 60000: `baseAmount 60000 but the document says "60,600 ×"`
- CR-2 Part D surcharge 3 `numerator` 39.5 → 39: `39/25.5 but the document says "39.5/25.5"`
- CR-3 `limits.electiveDeferral` `checked: true`: `the document marks it "not checked" but checked is True`
- CR-4 `limits.hsa.catchUp` removed: `rules row limits.hsa.catchUp is missing (...)`
- CR-4 `limits.catchUp50` removed: `rules rows marked checked: false are [...], but design §7.2 lists [...]` (and the missing-row message)
- CR-4 `federal.niit.threshold.mfj` removed: `rules row federal.niit.threshold.mfj is missing (...)`
- CR-5 `socialSecurity.piaRounding.to` 0.1 → 1: `piaRounding {'mode': 'Down', 'to': 1} but the document says "rounded down to $0.10"`
- CR-5 `states.NC.medicaidExpansion` → false: `medicaidExpansion False but the document says "Yes, since 2023-12-01"`
- CR-5 `aca.povertyGuidelineLagYears` → 0: `povertyGuidelineLagYears 0 but the document says "2026 guidelines apply to 2027 coverage"`
- CR-5 IRMAA tier 5 `atThresholdInTier` → false: `atThresholdInTier False but the band below it is "< 750,000"`

- **CR-1: fixed.** Each row's rule literal now maps to the rule it means (a table in the script;
  in §8.1, §8.3 and §8.4 the literal means that section's named method), and the check fails when
  the row's `projection.rule` differs. An amount in a table with a Projection column must find its
  literal in its own row's Projection cell. Also added: an MFJ IRMAA threshold must derive from its
  own tier's single row, and a surcharge from its own part's premium.
- **CR-2: fixed.** Each parameter locator names the field it states (`baseAmount`, `awiBaseYear`,
  `awiAtBaseYear`, `ratio`), and the check compares the literal's value with that field. Each named
  method must have every field it needs covered. The second bend point gained the 9,779.44 locator,
  and the wage base's one literal was split into `60,600 ×` and `AWI(1992)`.
- **CR-3: fixed.** The check fails when a row with a `notChecked` locator is not `checked: false`,
  and when the set of `checked: false` ids differs from design §7.2's list (held in the script).
- **CR-4: fixed.** The check compares the row ids with an expected list (`EXPECTED_ROW_IDS`; a new
  rules version updates it). The loader (`RulesData.create`) now also refuses a file without
  either row the code reads by name (`RulesData.RowIds.readByName`: the real-wage differential and
  the medical-trend default), as it already did for every row a table or derivation names. Seen
  with `readRulesData` on the embedded file with one row removed: it loads intact, and is refused
  with `RulesRowNotFound` without `economic.realWageDifferential`, `medicare.medicalTrendDefault`,
  `socialSecurity.awi`, `medicare.partD.basePremium` or `state.nc.rate`.
- **CR-5: fixed.** Each table literal that states a flag, rounding or count names its field. The
  check reads the literal (a rounding's mode and step; a lag from its two years or "prior year";
  a count word; a fixed list of yes/no phrases) and compares it. Every such field of the
  social-security, ACA, IRMAA and state tables must be covered. Each IRMAA tier's
  `atThresholdInTier` is compared with the band below it ("< X" puts X in the tier, "≤ X" does
  not), and the tier count with §10.2.
- **CR-6: fixed.** `NearestHalfUp` is gone; `Nearest` rounds a half step up, the tie every
  stated rule in the rules data takes (R3, Conventions). The JSON, the converter, design §7.2 and
  three invented test rows follow. Tie test added:
  `REQ-MC-4.2 a value projected to exactly half a step under nearest rounding rounds up to the next step`,
  seen to fail with ties-to-even in the Src.
- **CR-7: fixed.** The "(REQ-MC-4.2, 4.3)" parenthesis is gone from `valueFor`'s comment; the
  description stays.
- **CR-8: not fixed now.** The converters' refusals have no test in slice 1. REQ-MC-4.4 (the
  version stored with the Run, where the loading lives) is slice 14's; the refusals are to be
  verified and reported there.
- **CR-9: fixed.** `settings` reads the differential and the trend at the row's last set year.
- **CR-10: fixed.** The wage base is carried forward once, from the last set year to the year
  asked, in one pass with no recursion through earlier years and no shared mutable state.
- **AR-1: left.** Slice 2 moves `intPow` and `twelfthRoot` into `DeterministicMath.fs`.

**Spec edits (R1–R3)** are written into `Specs/Data/MonteCarloRules.md` (§10.2, §8.4,
Conventions), logged as edits 22–24 in `Architecture/MonteCarlo/spec-edits.md`. R1 is added to
`flags.md` as a less-favourable choice. The MFJ top IRMAA row already projected from its own value;
its rounding now cites the §10.2 sentence instead of a note.


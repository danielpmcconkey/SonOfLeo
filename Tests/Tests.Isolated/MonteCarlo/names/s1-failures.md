# Slice 1 — tests failing against the Src (step 11)

## 1. Part D base premium rounded to the cent, not $0.10

- **Test:** `RulesData.fs` — `REQ-MC-4.2 each Medicare premium, deductible and the Part D cap projects from its 2027 value by F × (1 + medical trend)^t, premiums rounded to $0.10 and the rest to the cent`
- **Observed:** 2029 `medicare.partD.basePremium` = 47.92.
- **Expected:** 47.90. 41.33 × 1.0025^24 × 1.045^2 = 47.9207, to the nearest $0.10.
- **Src or spec:** Src. Ruling R3 (2026-12-18) says every Medicare premium (REQ-MC-8.4) goes to the
  nearest $0.10. `RulesData/rules-2027.1.json` gives `medicare.partB.premium` `Nearest 0.1` but
  `medicare.partD.basePremium` `Nearest 0.01`. The other five Medicare rows match the ruling.
  (The fixer has not yet written R3 into `MonteCarloRules.md` §10.1. Once that is done, the JSON
  row is out of step with the spec.)

## 2. Part D IRMAA surcharges built on the cent-rounded premium

- **Test:** `RulesData.fs` — `REQ-MC-4.3 each Part D IRMAA surcharge after 2027 is 9.5, 24.5, 39.5, 54.5 and 59.5 ÷ 25.5 × that year's projected Part D base premium`
- **Observed (2029):** 17.85 / 46.04 / 74.23 / 102.42 / 111.81.
- **Expected:** 17.85 / 46.02 / 74.20 / 102.37 / 111.77. That is n/25.5 × 47.90 to the cent.
- **Src or spec:** Src. The rule is applied correctly; the projected premium it multiplies is
  wrong (failure 1). Fixing the Part D premium row's rounding should fix this test too.

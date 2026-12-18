# Slice 13 — tests failing against the Src (step 11)

| Test | Observed | Expected | Src or spec | Why |
|---|---|---|---|---|
| `REQ-MC-14.7 a correlation the configuration overrode is printed at the overriding value the Run used, not the published one` | Each Assumption Set's table ("Forecasts (Assumption Sets)", column "Used") gives the set's published stock–bond correlation: Vanguard 0.03, J.P. Morgan 0.3, BlackRock −0.06, Historical 0.03. | The row gives as used the configuration's two values, −0.3 and +0.3, under which every set was run (REQ-MC-5.8, REQ-MC-12.2). | Src | REQ-MC-14.7 asks for every value the Run *used*. No Life in the Run drew with a set's own stock–bond correlation: the FI test ran each set under the two configured values (the exemplar overrides every set). The writer's `assumptionItems` prints `set.correlations.stockBond` in the "Used" column. The two configured values are printed in "Thresholds and parameters", so the fix is to the set table: show the overriding values as used (and, if wanted, the published one as published, outside the "Used" column). |

Not failures: the three placeholders left failing by step 9 (`s13-step9-concerns.md`).

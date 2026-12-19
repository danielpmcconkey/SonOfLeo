# Plan convergence, round 3 — seen to fail

Each perturbation was applied to Src, the Isolated tests rebuilt and run (`AnnualPlan`, `FiTestOrchestration`,
`RetirementLife`), and Src restored. Perturbations in one group touch disjoint behaviour; the one that masked another
in its group (B3) was run alone.

| Group | Perturbation (Src) | Tests that failed, with their message |
|---|---|---|
| A1 | `AnnualPlan.solvePaced`: the fallback's plan marked settled | `... does not fail the Run: it is unsettled, and no 101st iteration is made`, `... the one with the smallest expected credit`, `... it takes the largest tax estimate, then the largest planned withdrawal`, `... an iteration before an unsettled plan's last 20 is not taken ...`: "the plan is unsettled" |
| A2 | `Life.live`: each plan counted twice | `... a Retirement Life's outcome counts its plans ...`: Expected 4, Actual 8 |
| A3 | `MonteCarloRoutes.unsettledPlansLines`: comma dropped | `... the Run's log gives each Assumption Set's count ...`: Collections differ |
| A4 | `FiTest.tally`: Lives with an unsettled plan not counted | `... the Run counts, for each Assumption Set, the plans and unsettled plans ...`: Collections differ |
| B1 | `leastFavourable`: the largest credit first | `... the one with the smallest expected credit`: Expected 90, Actual 100; `... an iteration before ... last 20 is not taken ...`: Expected 81, Actual 100 |
| B2 | a converged plan marked unsettled | `... a plan that converges on its 100th iteration is settled`, `... relaxed in every value it carries after 80 passes ...`, `... drifts slowly toward its fixed point ...`, `... a year whose income crosses the lower credit limit back and forth converges instead of failing the Run`: "the plan is settled" / "the plan settled" |
| B3 (alone) | `Life.live`: a settled plan counted as unsettled | `... a Retirement Life's outcome counts its plans ...`: Expected 0, Actual 4 |
| C1 | `leastFavourable`: the smallest tax estimate first | `... it takes the largest tax estimate, then the largest planned withdrawal`: Expected 95, Actual 81 |
| C2 | `fullyRelaxedFrom = 100` (no late relaxation, the solver before the fix) | `... relaxed in every value it carries after 80 passes ...`: "the plan is settled"; `... drifts slowly toward its fixed point ...`: Expected 82, Actual 91 |
| D1 | `leastFavourable`: the smallest planned withdrawal first | `... it takes the largest tax estimate, then the largest planned withdrawal`: Expected 95, Actual 85 |
| D2 | `unsettledChoice = 25` | `... an iteration before an unsettled plan's last 20 is not taken ...`: Expected 81, Actual 80 |
| D3 | `lateFactor` always ½ (no secant factor) | `... drifts slowly toward its fixed point ...`: Expected 82, Actual 91; `... relaxed in every value it carries after 80 passes ...`: Expected 83, Actual 87 |

LifeExactness passes unchanged (its constant `0x3F6C86AF2B5EEBBE`): the test now takes the plan from `make`'s result
(`solved.plan`); the bits it hashes are the same.

# Plan convergence, round 3 — names

Named from the build lead's convergence ruling (2026-12-19) and the spec edit to REQ-MC-9.2 *Solving*
(`spec-edits.md` CV-1): a plan not converged after 100 iterations no longer fails the Run.

## Renamed

| Was | Now | File |
|---|---|---|
| `REQ-MC-9.2 a plan not converged after 100 iterations fails the Run with an error naming the Life and the year` | `REQ-MC-9.2 a plan not converged after 100 iterations does not fail the Run: it is unsettled, and no 101st iteration is made` | AnnualPlan.fs |

`PlanDidNotConverge` is removed, so no test asserts a Run that fails at 100 iterations. `REQ-MC-9.2 a plan that
converges on its 100th iteration does not fail the Run` stands as named (still true); its settledness is the new test
below. `REQ-MC-9.2 a year whose income crosses the lower credit limit back and forth converges instead of failing the
Run` stands as named, and now also checks that the plan settled.

## New

| Name | File | From |
|---|---|---|
| `REQ-MC-9.2 an unsettled plan is, among its last 20 iterations, the one with the smallest expected credit` | AnnualPlan.fs | CV-1 |
| `REQ-MC-9.2 among an unsettled plan's last 20 iterations with the smallest expected credit, it takes the largest tax estimate, then the largest planned withdrawal` | AnnualPlan.fs | CV-1 |
| `REQ-MC-9.2 an iteration before an unsettled plan's last 20 is not taken, even with a smaller expected credit` | AnnualPlan.fs | CV-1 |
| `REQ-MC-9.2 a plan that converges on its 100th iteration is settled` | AnnualPlan.fs | CV-1 |
| `REQ-MC-9.2 a Retirement Life's outcome counts its plans, one in the Retirement Date's month and one each January after, none unsettled when each converges` | RetirementLife.fs | CV-1 ("the Life is counted as having an unsettled plan") |
| `REQ-MC-9.2 the Run counts, for each Assumption Set, the plans and unsettled plans of every Retirement Life simulated under it` | FiTestOrchestration.fs | CV-1 ("the Run counts the unsettled plans in each Assumption Set") |
| `REQ-MC-9.2 the Run's log gives each Assumption Set's count of unsettled plans, of its plans, and the Lives that had one` | FiTestOrchestration.fs | CV-1 ("writes the counts to its log") |
| `REQ-MC-9.2 a plan whose swing is carried by the income it still plans is relaxed in every value it carries after 80 passes and converges on its fixed point` | AnnualPlan.fs | ruling step 2 (the solver's fix, `speed-pass.md` §8 M1) |
| `REQ-MC-9.2 after 80 passes a plan that drifts slowly toward its fixed point is carried to it by the secant factor of its last two passes` | AnnualPlan.fs | ruling step 2 (`speed-pass.md` §8 M4) |

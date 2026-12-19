# Credit cliff — seen to fail

Three tests in `AnnualPlan.fs`, named by the build lead's credit-cliff ruling (2026-12-19). Committed first as failing
placeholders (1e3489a), then Src fixed (`AnnualPlan.solvePaced` holds the expected credit at zero once it comes out
zero after a positive pass), then written.

## Against the Src before the fix

With `AnnualPlan.fs` restored to its text before the fix (the tests as written), run and restored:

| Test | Failure |
|---|---|
| `... when the expected credit is positive and then zero in a later iteration, it stays zero and the plan converges with no expected credit` | `System.Exception : The annual plan for 2027 of the Life 7 of the Vanguard set did not converge within 100 iterations.` (line 898) |
| `... a year whose income crosses the lower credit limit back and forth converges instead of failing the Run` | `The plan failed: The annual plan for 2027 of the Life 7 of the Vanguard set did not converge within 100 iterations.` (PlanDidNotConverge, line 945) |

The second test (`a plan whose credit is positive in every iteration is not held at zero`) passes before the fix, as
it should; it was seen to fail against a wrong hold: Src perturbed to hold the credit when it comes out under $1
(`stepped.expectedCredit < convergence` for `= 0.0<usd>`): `Assert.Equal() Failure`, Expected `0.9`, Actual `0`
(line 914). Restored.

## Each assertion perturbed (MC_PERTURB=n, the harness's `Check`), one build, no source edited between rounds

| Round | Test (line) | Failure |
|---|---|---|
| 1 | positive then zero (899, iterations) | `Values differ`, Expected 5 |
| 2 | positive then zero (900, credit) | `not within 6 decimal places`, Expected 1 |
| 3 | positive then zero (901, tax) | Expected 101 |
| 4 | positive then zero (902, credits given) | `passes 3 and 4 project under no credit` |
| 1 | positive every pass (913, iterations) | `Values differ`, Expected 4 |
| 2 | positive every pass (914, credit) | Expected 1.9 |
| 3 | positive every pass (915, credits given) | `each pass is given the credit the one before solved` |
| 1 | lower limit (941, the hand case straddles the limit) | `without the credit the year is over the lower limit, with it at or under` |
| 2 | lower limit (946, credit) | Expected 1 |
| 3 | lower limit (947, ACA income) | `Assert.InRange() Failure`, range 33,352.78–33,354.78 |
| 4 | lower limit (948, tax) | `Assert.InRange() Failure`, range 283.71–285.71 |

Rounds 5 and 6 passed (each test makes at most four assertions). 11 perturbations, 11 failures.

## LifeExactness

Its three Lives hit the hold: Life 6 (retiring 2036-06) in its 2037 and 2038 plans, each with one pass whose expected
credit came out zero after a positive one (2037 pass 4, 2038 pass 8). Before the fix those iterations went back to a
positive credit and converged with it (2037: credit 44,280, planned withdrawal 36,797, projected ACA income 89,700;
2038: credit 48,797, withdrawal 59,019, ACA income 95,604); now both converge with the credit held at zero (2037:
withdrawal 67,382, ACA income 103,439; 2038: withdrawal 67,202, ACA income 106,706). Lives 4 and 1 are unchanged; all
three still reach the Horizon. The constant was re-recorded: `0xA33B293CB9C99E9D` → `0x0E8973D549EC368F`.

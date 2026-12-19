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

## Round 2: the hold only on a second drop to zero (build lead, 2026-12-19)

The hold now fires only when the expected credit comes out zero after a positive pass for the second time (positive,
zero, positive, zero). The first test was renamed for that claim, and a new name was added
(`an expected credit that is zero in one iteration and positive again in the rest is not held at zero`). Both were
committed as failing placeholders (13ab2d9), then Src was changed (`solvePaced` counts drops), then they were written.

### Against the Src before round 2 (bf1ef6e, hold on the first drop), the tests as written

| Test | Failure |
|---|---|
| `... comes out zero after being positive for the second time, it stays zero ...` | `Values differ`, Expected 6, Actual 4 (line 900: held from pass 2) |
| `... zero in one iteration and positive again in the rest is not held at zero` | `Values differ`, Expected 4, Actual 3 (line 914: held from pass 2, converged on 0) |

Against the Src before any hold (c7e212e): the first fails with `The annual plan for 2027 of the Life 7 of the Vanguard
set did not converge within 100 iterations.`, and `a year whose income crosses the lower credit limit back and forth`
fails at line 958 (PlanDidNotConverge), as in round 1; the new test passes there, as it should (no hold).

### Each assertion perturbed (MC_PERTURB=n), one build

| Round | Test (line) | Failure |
|---|---|---|
| 1 | second drop (900, iterations) | Expected 7 |
| 2 | second drop (901, credit) | Expected 1 |
| 3 | second drop (902, tax) | Expected 101 |
| 4 | second drop (903, credits given) | `passes 3 and 4 are given the credit again, passes 5 and 6 none` |
| 1 | positive again (914, iterations) | Expected 5 |
| 2 | positive again (915, credit) | Expected 4,001.5 |
| 3 | positive again (916, credits given) | `each pass is given the credit the one before solved` |
| 1–4 | lower limit (955, 960, 961, 962) | as in round 1 |

Round 5 passed. The lower-limit test, unchanged, still passes under the narrowed hold.

### LifeExactness

Under the narrowed hold the constant does not return to `0xA33B293CB9C99E9D`: Life 6's 2037 plan is a real flip-flop
(expected credit 42,876 on pass 3, 0 on pass 4, 42,876 on pass 5, 0 on pass 6; ACA income 102,408 / 105,032 / 101,115 /
104,600 about the cap), so it is held from pass 6 and converges on pass 16 with withdrawal 67,382 and no credit. Before
any hold the damped iteration went on to a fixed point with the credit (44,280; withdrawal 36,797). Its 2038 plan, whose
only drop is pass 8, is no longer held and converges with the credit (about 57,052). Lives 4 and 1 have no drop. Seen to
fail: with round 1's constant the test failed, `Expected: 1047495748245796495`, `Actual: 4570175808779250622`;
re-recorded `0x0E8973D549EC368F` → `0x3F6C86AF2B5EEBBE`.

## Round 2: relaxed passes after 64 (`speed-pass.md` §7)

`REQ-MC-9.2 a plan whose withdrawal and tax estimate swing about their fixed point without settling is relaxed after 64
passes and converges on it` (named by the fixer for the round-2 solver fix; written with the fix).

| Perturbation | Failure |
|---|---|
| Src: `relaxedFrom = iterationLimit` (no relaxation, the solver before the fix) | `System.Exception : The annual plan for 2027 of the Life 7 of the Vanguard set did not converge within 100 iterations.` (line 980) |
| Src: only the tax estimate relaxed (the withdrawal from the step) | the same `did not converge within 100 iterations` (line 980) |
| MC_PERTURB=1 (981, iterations) | Expected 66 |
| MC_PERTURB=2 (982, withdrawal) | Expected 151 |
| MC_PERTURB=3 (983, tax) | Expected 101 |
| MC_PERTURB=4 (986, values given) | `passes 1 to 64 are given the step's own values, pass 65 the halfway ones` |

Round 5 passed. Src restored after each. LifeExactness is unchanged by the relaxation (its plans converge within 64
passes).

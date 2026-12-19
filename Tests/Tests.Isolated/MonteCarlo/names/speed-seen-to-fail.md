# Speed pass — seen to fail

The speed pass adds one test, in `LifeExactness.fs`:
`REQ-MC-6.4 three exemplar Retirement Lives give the same bits lived one at a time and in parallel in reverse order,
and the bits recorded before the speed pass`. It lives three exemplar Lives (Futures 4, 1 and 6 of the first Assumption
Set's Validation stream, retiring 2031-01, 2033-07 and 2036-06, each to the Horizon with every plan converged) and
hashes the bits of every plan, month outcome, tax state and final state. It runs in about 3 seconds.

The expected hash `0xA33B293CB9C99E9D` was recorded by running the test on an untouched copy of `montecarlo-build`
@966bb2a (the code before the speed pass), where it passed with that constant; it passed again on each speed-pass
commit.

Each assertion was seen to fail. Each perturbation was made, the test run, and the file restored (`git status` clean
of it after):

| Assertion (LifeExactness.fs) | Perturbation | Failure |
|---|---|---|
| line 190, one at a time = in parallel in reverse | the test's parallel list left in reverse order (`Array.rev` after `Array.Parallel.map` removed) | `Assert.Equal() Failure: Collections differ`, Expected `[16367818921344512074, 2299104347153348273, 15837095028327525601]`, Actual `[15837095028327525601, 2299104347153348273, 16367818921344512074]` |
| line 191, the recorded hash | Src: `RetirementMonth.outflows` sums the month's total with the tax instalment first (`plan.taxInstalment + floor.total + … + outOfPocket` instead of `floor.total + … + outOfPocket + plan.taxInstalment`): the same terms, another float order | `Assert.Equal() Failure: Values differ`, Expected `11762040192599957149`, Actual `10925696301328828279` |
| line 191, the recorded hash | Src: `BrokerageSale.sellFromState`'s gain times `(1.0 + 1e-15)` (a few ulps) | Expected `11762040192599957149`, Actual `2504415545825082704` |

A reorder that cannot change bits does not fail it, as it should not: swapping `floor.total` and `lumpSums` (a month
with no Lump Sum adds an exact zero either way) passed.

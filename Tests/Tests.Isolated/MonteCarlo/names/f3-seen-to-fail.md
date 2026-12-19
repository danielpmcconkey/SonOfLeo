# Third build (montecarlo-build-3) — seen to fail

Every assertion of every test written for f3-names.md was seen to fail (constraint 3), against the Src at 51b889f. No
Src change was kept: each Src perturbation below was a scratch edit, reverted before the next step
(`git status` clean under `Src/` after each).

## Tests that fail on 51b889f (the new behaviour)

| Test | First failure, unperturbed |
|---|---|
| `RetirementLife.REQ-MC-11.1 from 65, … stocks the HSA sells to pay qualified medical costs are not a Forced Equity Sale` | `no Forced Equity Sale in 2027-01` |
| `RetirementLife.REQ-MC-11.1 in a month … in which the HSA also sells stocks, the Forced Equity Sale's amount is the stocks the bucket rule spent …` | `Expected: 1000 / Actual: 1902.929924` |
| `RetirementLife.REQ-MC-11.1 a Life whose only equity sales … are the HSA's … is Stress-free` | `Stress-free` |
| `AssetClassReduction.REQ-MC-11.1 REQ-MC-10.4 … stocks an account pays because it holds too little of the class the bucket rule spends … are not a Forced Equity Sale` | `no Forced Equity Sale in 2027-01` |
| `AssetClassReduction.REQ-MC-11.1 REQ-MC-10.4 … a tax-deferred account's stock sale only partly mirrored by an exchange is not a Forced Equity Sale` | `no Forced Equity Sale in January 2027` |
| `Sanity.REQ-MC-12.14 on the invented exemplar, … no adjacent pair of grid amounts moves …` | `wrong-way steps on Vanguard, -0.3, 2033-01: Stress-free share falls 0.100 (se 0.021) at $5,000,000 to 0.045 (se 0.015) at $6,000,000` |
| `Sanity.REQ-MC-12.15 … every candidate passes under every Assumption Set and both correlation values` | `at $3,750,000 total, 24 of 24 fail: Vanguard, -0.3, 2030-07: bankrupt 0/100 (at most 10), Stress-free 14 (at least 75) …` |
| `Sanity.REQ-MC-12.15 … every Forced Equity Sale of every Retirement Life falls in a month whose household cash, cash and bonds outside the HSA are exhausted` | `91336 Forced Equity Sales at $3,750,000; not from exhausted buckets: Vanguard, -0.3, 2030-07, Life 1: a sale of 4551.68 in 2037-10 with 187690.71 still in the cash and bond buckets | …` |

The fourteen "needs Src" placeholders fail with their message; nothing in them is yet an assertion.

## MC_PERTURB rounds (the harness's `Check`: the n-th assertion's expectation perturbed)

Rounds 1–7 over the five failing Forced Equity Sale tests above: every assertion before the one that fails
unperturbed was seen to fail in its own round, with its own message:

| Test | Round | Failure |
|---|---|---|
| HSA's stocks not a sale | 1 | `the HSA pays medical costs in 2027-01` |
| HSA's stocks not a sale | 2 | `no Forced Equity Sale in 2027-01` (the condition negated: passes month 1's check, fails at month 2's: `… in 2027-02`) |
| amount without the HSA's | 1 | `the HSA pays medical costs in 2027-01` |
| amount without the HSA's | 2 | `the Roth IRA's stocks fund the rest in 2027-01` |
| amount without the HSA's | 3 | `a Forced Equity Sale in 2027-01` |
| amount without the HSA's | 4 | `Expected: 1001 … ` |
| HSA-only sales, Stress-free | 1 | `the HSA sells stocks in months deeper than the depth` |
| HSA-only sales, Stress-free | 2 | `not bankrupt` |
| HSA-only sales, Stress-free | 3 | `never below K = 1 (lowest 3.498541125247243)` |
| unmirrored, not a sale | 1 | `equity falls, net, to fund 2027-01` |
| unmirrored, not a sale | 2 | `Assert.Equal() Failure: Values differ / Expected: 1` (no exchange) |
| unmirrored, not a sale | 3 | `no Forced Equity Sale in 2027-01` negated → fails at February's: `… in 2027-02` |
| partly mirrored, not a sale | 1 | `Expected: 201 (rounded from 201)` (the 200 mirrored) |
| partly mirrored, not a sale | 2 | `equity falls, net, beyond the mirror (sold 7130, bought 5500.662166666667)` |
| partly mirrored, not a sale | 3 | `Expected: 68841.296000000002` (the household's bonds, T − 200, + 1) |
| partly mirrored, not a sale | 4 | `Assert.Equal() Failure: Values differ / Expected: 0` (the Int after the negated FES check) |

With the HSA's stocks taken out of `stocksSold` in `Funding.payFromHsa` (scratch, reverted), the three HSA tests pass,
and their final assertions were then seen to fail: round 4 `Stress-free` (Stress-free test), round 12
`no Forced Equity Sale in 2027-06` and round 13 `Assert.Equal() Failure: Values differ / Expected: 1` (the
not-a-sale test's last month and its count), round 4 and 12 `Expected: 1001` (the amount test's first and last month).

Rounds 1–5 over the two tests that pass on 51b889f:

| Test | Round | Failure |
|---|---|---|
| bucket-exhausted stocks are a sale | 1 | `sales in March and April 2027 only` |
| bucket-exhausted stocks are a sale | 2 | `Expected: 501 / Actual: 500` |
| bucket-exhausted stocks are a sale | 3 | `Expected: 1001 / Actual: 1000` |
| a sale whatever the wealth | 1 | `countable wealth 3000000 is at least a hundred times the year's need 13799.999999999998` |
| a sale whatever the wealth | 2 | `a sale in each of January to March 2027` |
| a sale whatever the wealth | 3–5 | `Expected: 1001 / Actual: 1000` (each month's amount) |

## Src perturbations

| Perturbation (reverted) | Test | Failure |
|---|---|---|
| `Life.live`: `judge` given no equity sold when the Portfolio exceeds $1,000,000 (a wealth exemption) | a sale whatever the wealth | `a sale in each of January to March 2027`; the bucket-exhausted test (a Portfolio of $102,500) still passes |
| `Funding.payFromHsa`: the HSA's stocks not added to `stocksSold` (the HSA fix) | the three HSA tests | pass (above): they fail on 51b889f for the HSA, not for something else |

## Test-side perturbations (Sanity.fs, reverted)

| Perturbation | Test | Failure |
|---|---|---|
| the amount computed at 4% instead of 3% (100 → 10 Lives, for time) | every candidate passes | `the amount $3,000,000 holds the largest first-year need at 3.70 %` |
| the expected count of verdicts + 1 (10 Lives) | every candidate passes | `Expected: 25 / Actual: 24` |

| the Life lived here given an available amount 1% higher than the runner's (10 Lives) | sales only from exhausted buckets | `Assert.Equal() Failure: Collections differ / Expected: [{ month = Month 24453 amount = 21.67408034 }, …` (the check that the Life lived here is the runner's) |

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

# REQ-MC-9.14 withholding — seen to fail

Against the Src at 981b73d. The thirteen placeholder bodies need fields Src does not have yet, so they were compiled
and run against a **scratch Src** (never committed; `git checkout -- Src` after, `git status` clean under `Src/`) that
added `AnnualPlan.Plan.withholdingShare`, `PlanValues.withholdingShare` (filled by `valuesFor`),
`FundedMonth.withheld`, `Rmd.TopUp.withheld` and `AnnualPlan.withholdingShareOf`, with switches:

- `SCRATCH_ON`: the funding withholds share × excess into household cash and reinvests the rest; December's top-up
  likewise (applied after `Rmd.topUp`, from the month's plan values);
- `SCRATCH_FES`: the planned move's sale and its reinvestment are both taken out of `stocksSold` / `stocksBought`;
- `SCRATCH_SOLD_ONLY`: only the planned move's sale is taken out (the half-done exclusion);
- `SCRATCH_TOPUP_FES`: December's top-up (after withholding) is added to the month's equity traded;
- `SCRATCH_SHARE=x`: every plan's share set to x (the scratch computes no marginal tax).

## Unperturbed

| Test (short) | Clean Src (981b73d) | Scratch, fields only (share 0, nothing withheld) | Scratch ON + FES fix, share 0.25 |
|---|---|---|---|
| from 65, share of excess withheld | needs Src | `Range: (2457.2176 - 2457.2376) Actual: 0` | passes |
| 59½–65, share of excess withheld | needs Src | `Range: (249.99 - 250.01) Actual: 0` | passes |
| wholly used: nothing withheld | needs Src | passes (nothing withheld) | passes |
| only the excess withheld from | needs Src | `Range: (2707.2176 - 2707.2376) Actual: 0` | passes |
| withheld tax inside the distribution | needs Src | `something is withheld` | passes |
| RMD top-up withheld, rest bought | needs Src | `Range: (24999.99 - 25000.01) Actual: 0` | passes |
| same share every month and top-up | needs Src | `the plan's share is above 0 and below 1 (0)` | passes (share 0.25) |
| estimate share = marginal | needs Src | `Range: (0.098524 - 0.099524) Actual: 0` | `… Actual: 0.25` (no scratch marginal) |
| projection share = marginal (rent case) | needs Src | `Range: (0.101416 - 0.102416) Actual: 0` | not run at 0.25 |
| estimate share 0 with nothing expected | needs Src | passes | `Expected: 0 … Actual: 0.25` |
| projection share 0 with nothing expected | needs Src | passes | `Expected: 0 … Actual: 0.25` |
| clamp to 1 | needs Src | passes (scratch function clamps) | passes |
| clamp to 0 | needs Src | passes | passes |
| planned move not a sale (monthly) | passes | passes | passes |
| reinvestment does not net | passes | passes | passes |
| top-up not a sale | passes | passes | passes |
| true-up beyond withheld is a sale | passes | passes | passes |
| planned moves only: Stress-free | passes | passes | passes |

The share figures (W 74,200 / 38,200, T 4,259.63) were seen to match the plan on the scratch Src (the first two
assertions of each share test pass there); the share itself can only pass once Src computes it.

## Src perturbations (the Forced Equity Sale names that pass today)

| Perturbation (share 0.25) | Test | Failure |
|---|---|---|
| `SCRATCH_ON` without `SCRATCH_FES` (withheld tax counted as equity sold) | planned move not a sale | `no Forced Equity Sale in 2027-01` |
| same | reinvestment does not net | `Range: (2868.2522 - 2868.2722) Actual: 5325.4898` |
| same | top-up not a sale | `no Forced Equity Sale in December 2038` (December's excess) |
| same | true-up beyond withheld | `December's sale alone is recorded` |
| same | planned moves only: Stress-free | `Stress-free` |
| `SCRATCH_SOLD_ONLY` (sale out, reinvestment left in) | reinvestment does not net | `Range: (2868.2522 - 2868.2722) Actual: 0` |
| same | true-up beyond withheld | `December's sale alone is recorded` |
| `SCRATCH_TOPUP_FES` with `SCRATCH_FES` (the top-up counted) | top-up not a sale | `no Forced Equity Sale in December 2038` |
| same | planned moves only: Stress-free | `Stress-free` |

## MC_PERTURB rounds (scratch ON + FES fix, share 0.25)

Rounds 1–8 over all eighteen, then the last rounds of each looping test: every assertion failed in its own round, and
the round after a test's last assertion passed (e.g. round 5 for the four-assertion PlanFunding tests, round 4 for the
top-up-not-a-sale test, round 8 for the reinvestment test, round 55 for the Stress-free test). Examples:

| Test | Round | Failure |
|---|---|---|
| from 65, share of excess withheld | 2 | `Range: (2458.3176 - 2458.3376) Actual: 2457.2276` |
| from 65, share of excess withheld | 4 | `Range: (7372.7728 - 7372.7928) Actual: 7371.6828` (brokerage) |
| RMD top-up withheld | 1 / 3 / 4 | `Actual: 100000` / `Actual: 75000` (brokerage) / `Actual: 75000` (basis) |
| withheld tax inside the distribution | 3 | `Range: (987303.917 - 987303.937) Actual: 987302.827` (the IRA) |
| estimate share = marginal | 1 / 2 | `Range: (74210 - 74212) Actual: 74200` / `Range: (4269.63 - 4271.63) Actual: 4259.63` |
| projection share = marginal (rent case, fields-only scratch) | 1 / 2 | `Actual: 38200` / `Actual: 4259.63` |
| clamp to 1 | 1 / 2 | `Expected: 2 … Actual: 1` / `Expected: 1.999 … Actual: 0.999` |
| clamp to 0 | 1 / 2 | `Expected: 1 … Actual: 0` / `Expected: 1.001 … Actual: 0.001` |
| reinvestment does not net | 1 / 3 / 7 | `… all the outflows` / `Range: (2869.352 - 2869.372) Actual: 2868.262` / `Range: (1.09 - 1.11) Actual: 0` (a month with no sale) |
| true-up beyond withheld | 13 / 14 / 15 | `the true-up (…) is beyond household cash (…)` / `December's sale alone is recorded` / `Range: (8080.935 - 8080.955) Actual: 8079.845` |
| same share | 26 / 27 | `December tops up an RMD` / `Range: (3049.870 - 3049.890) Actual: 3048.780` |
| planned moves only: Stress-free | 51 / 52 / 53 / 54 | `December 2038 tops up an RMD` / `not bankrupt` / `never below K = 1 (lowest Infinity)` / `Stress-free` |

Note on the last: the Stress-free case's lowest Funded Ratio is reported as Infinity (the Life counted fully funded in
every month; why was not traced). The K clause holds trivially there; the name's claim is the Forced Equity Sale
clause, which the Src perturbations above show failing.

# REQ-MC-12.14 wrong-way check, and the renegotiated tests — seen to fail

Against the Src at 70f505b. Every Src perturbation below was a scratch edit, reverted before the next (`git status`
clean under `Src/` after each). Every assertion goes through a `Check` (WorkingLife's in the isolated tests,
MonteCarloResume's in the integrated): MC_PERTURB=n perturbs the n-th assertion of every test.

## Unperturbed

All pass but `Report.REQ-MC-12.14 the Run's report names every wrong-way step with its candidate, Assumption Set,
correlation value, Future set, …`, which fails on its last assertion: `the section does not name the Future set: More
money never worse ⚠ On 2 pair(s) of neighbouring amounts, … 2030-08 Main 2027.1 J.P. Morgan Total 0.3 stress-free (fell)
$1,000,000 0.9000 (0.0095) $1,025,000 0.7500 (0.0217) 2030-07 Main 2027.1 Vanguard Available -0.3 ran out of money
(rose) $100,000 0.0400 (0.0062) $125,000 0.0800 (0.0086)` (F3-S8).

## MC_PERTURB rounds, isolated (rounds 1–25)

Every assertion failed in its own round; the round after each test's last assertion passed (round 9 for the two
"named" tests, 4 for the two "two errors or less", 3 for the right-way test, 12 for the standard-error test, 10 for the
decided-early test, 26 not run for the series test, whose 25th is its last; 6 for the renegotiated RetirementLife test).

| Test (short) | Round | Failure |
|---|---|---|
| bankruptcy rise named | 1 | `Expected: 2 / Actual: 1` (the count) |
| bankruptcy rise named | 2 | `the step names the BankruptcyShare, not the BankruptcyShare` (the condition negated) |
| bankruptcy rise named | 3 / 4 | `Expected: 201 / Actual: 200` / `Expected: 301 / Actual: 300` |
| bankruptcy rise named | 5 / 6 / 7 / 8 | `Range: (1.100… - 1.100…) Actual: 0.1` / `… Actual: 0.03` / `… Actual: 0.21` / `… Actual: 0.0407308237088326` |
| Stress-free fall named | 1–8 | likewise: `Expected: 2`, the share negated, `201`, `301`, `Actual: 0.9`, `0.03`, `0.79`, `0.0407308…` |
| bankruptcy rise ≤ 2 errors not named | 1 / 2 / 3 | `Expected: 1 / Actual: 0` (exactly two) / `Expected: 1 / Actual: 0` (less) / `10 → 21 bankrupt of 100 is not named (BankruptcyShare 100→200: 0.1→0.21)` |
| Stress-free fall ≤ 2 errors not named | 1 / 2 / 3 | `Expected: 1 / Actual: 0` / `Expected: 1 / Actual: 0` / `20 → 9 Stress-free of 100 is not named (StressFreeShare 100→200: 0.2→0.09)` |
| right-way not named | 1 / 2 | `a right-way step is named:` / `Expected: 5 / Actual: 4` |
| standard errors | 1–8 | `Expected: 2 / Actual: 1`, the share negated, `Expected: 101`, `201`, `Actual: 0.5`, `0.025`, `0.58`, `0.024677925358506134` |
| standard errors | 9 / 10 / 11 | `Expected: 1 / Actual: 0` (226 not named) / `Range: (1.025…) Actual: 0.025` / `Range: (1.05…) Actual: 0.05` |
| decided early | 1 / 2 | `named as if the early amount ran N Lives:` / `Expected: 2 / Actual: 1` |
| decided early | 3–9 | the share negated, `101`, `201`, `Actual: 0.1`, `0.03`, `0.2`, `0.012649110640673519` |
| compared within one series | 1 | `Expected: 3 / Actual: 2` |
| compared within one series | 2–6, 7–11 | each step's `a step outside the one series` / `outside set B` / `Expected: 1.3 Actual: 0.3` / `outside the Total search's Baseline` / `not on the Validation set`, for the bankruptcy then the Stress-free step |
| compared within one series | 12–18, 19–25 | each step's share negated, `201`, `301`, its shares and errors (`Actual: 0`, `0`, `1`, `0`) |
| RMD top-up counts (renegotiated) | 1 / 2 / 3 / 4 | `December tops up a minimum distribution` / `tax is withheld from the top-up into household cash` / `the refill's cash target is above zero` / `the refill raises the cash bucket` |
| RMD top-up counts (renegotiated) | 5 | `Expected: 162561.581693 / Actual: 162560.581693` |

## MC_PERTURB rounds, integrated (rounds 1–5; the four REQ-MC-12.14 tests and the extended REQ-MC-13.7 --json test)

Round 5 passed for all five.

| Test (short) | Round | Failure |
|---|---|---|
| progress names every step | 1 | `no bankruptcy step from $10,000 to $20,000 among the stored points: [{ wwKind = Main …` |
| progress names every step | 2 | `Collections differ / Expected: ["Provisional: more money worse: Main 2027.1 Vanguar"···] / Actual: [… two lines]` |
| progress names no step | 1 | `no share moves the wrong way from $10,000 to $20,000: [({ wwKind = Main …` |
| progress names no step | 2 / 3 / 4 | `Expected: ["perturbed"] / Actual: []` / `Expected: [… no wrong-way step, … no wrong-way step] / Actual: [one]` / `Expected: 1 / Actual: 0` |
| --json same steps | 1 / 2 / 3 | `progress --json names no wrong-way step` / `Collections differ` (one line short) / `Expected: ["perturbed"] / Actual: []` |
| report = check on stored points | 1 / 2 / 3 / 4 | `the resume failed: Ok …` / `the Run is not complete` / `no wrong-way step among the stored grid points` / `Expected: [[···]] / Actual: [[···], [···]]` |
| REQ-MC-13.7 --json (extended) | 1 / 2 / 3 | `too few lines to say anything` / `Collections differ` / `the JSON is not marked provisional` |

## Src perturbations

| Perturbation (reverted) | Test | Failure |
|---|---|---|
| `Sanity.stepsOf`: `>` → `>=` | both "two errors or less" tests | `Expected: 0 / Actual: 1` |
| same | compared within one series | `Expected: 2 / Actual: 192` (every flat pair, 0 = 2 × 0) |
| `Sanity.differenceError`: the sum of the errors, not the root of the sum of squares | standard errors | `Expected: 1 / Actual: 0` (200 → 232 not named) |
| same | both "named" tests; both "two errors or less" (their one-Life-past siblings) | `Expected: 1 / Actual: 0`; `10 → 21 bankrupt of 100 is not named ()`, `20 → 9 Stress-free of 100 is not named ()` |
| `Sanity.wrongWaySteps`: every point judged on 1,000 Lives | decided early | `named as if the early amount ran N Lives: BankruptcyShare 100→200: 0.01→0.15` |
| `Sanity.wrongWayStepsOf`: a search's points pooled across correlation values | compared within one series | `Expected: 2 / Actual: 50` (the other seven tests pass) |
| report: the lower share's error written as the higher's | report names every step | `Collections differ` (the rows) |
| report: a table written when there is no step | report names no step | `Expected: [] / Actual: [{ headers = ["Month"] …` |
| report: the no-step sentence reworded | report names no step | `Collections differ / Expected: ["More money never made a month worse: on no pair of"···]` |
| report: "each found on the validation Future set." added to the section's sentence | report names every step | passes (the F3-S8 clause can be met) |
| progress: a step's line without "Provisional:" | progress names every step; --json same steps | `Collections differ / Expected: ["Provisional: more money worse: …"] / Actual: ["more money …` |
| progress: the no-step line reworded | progress names no step; REQ-MC-13.7 --json (extended) | `Expected: ["Provisional: more money never worse: no wrong-way "···] / Actual: ["Provisional: more money never worse"]`; `Collections differ` |
| progress --json: a step marked `provisional: false` | --json same steps | `Expected: [] / Actual: ["{\"kind\":\"Main\",…"…]` |
| the report's reading keeps only the first stored step | report = check on stored points | `Expected: [[···], [···]] / Actual: [[···]]` |
| `Buckets.refill`: household cash not counted toward the cash bucket | RMD top-up counts (renegotiated) | `Expected: 162560.581693 / Actual: 171537.765704` (the difference, 8,977.18, is the tax withheld from the top-up) |

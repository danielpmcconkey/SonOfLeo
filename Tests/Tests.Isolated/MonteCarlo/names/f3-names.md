# Third build (montecarlo-build-3) — names

Named from `Specs/Behavioral/MonteCarlo.md` alone (§1 *Forced Equity Sale* as edited 2026-12-19, §12 *Sanity* REQ-MC-12.14
and 12.15, REQ-MC-13.7) and `Architecture/MonteCarlo/spec-edits.md` *Third build* F3-1 to F3-4, with
`Architecture/MonteCarlo/fes-trace.md` as background only, before any Src body or existing test body was read (module and
function names were looked up to place each test). Each name is committed as a failing placeholder
(`Assert.Fail "placeholder: not yet written"`).

| Name | File | REQ / source |
|---|---|---|
| `REQ-MC-11.1 from 65, in a month deeper in Drawdown than the configured depth, stocks the HSA sells to pay qualified medical costs are not a Forced Equity Sale` | RetirementLife.fs | §1 FES (F3-1) |
| `REQ-MC-11.1 in a month deeper in Drawdown than the configured depth in which the HSA also sells stocks, the Forced Equity Sale's amount is the stocks the bucket rule spent, net of equity bought, without the HSA's` | RetirementLife.fs | §1 FES (F3-1) |
| `REQ-MC-11.1 REQ-MC-10.4 in a month deeper in Drawdown than the configured depth, stocks the bucket rule spends because household cash, cash and bonds outside the HSA are exhausted are a Forced Equity Sale of that month and net amount` | RetirementLife.fs | §1 FES (F3-2, counts) |
| `REQ-MC-11.1 stocks the bucket rule spends because the cash and bond buckets are exhausted, in a month deeper in Drawdown than the configured depth, are a Forced Equity Sale even when the Life's countable wealth is a hundred times the year's need` | RetirementLife.fs | §1 FES (F3-2, whatever the wealth) |
| `REQ-MC-11.1 a Life whose only equity sales in months deeper in Drawdown than the configured depth are the HSA's, not bankrupt and with Funded Ratio never below K, is Stress-free` | RetirementLife.fs | §1 FES (F3-1); Stress-free Life |
| `REQ-MC-11.1 REQ-MC-10.4 in a month deeper in Drawdown than the configured depth, stocks an account pays because it holds too little of the class the bucket rule spends, with no tax-deferred account holding that class to mirror them, are not a Forced Equity Sale` | AssetClassReduction.fs | §1 FES (F3-2) |
| `REQ-MC-11.1 REQ-MC-10.4 with the bucket rule spending bonds in a month deeper in Drawdown than the configured depth, a brokerage stock sale only partly mirrored by an exchange is not a Forced Equity Sale` | AssetClassReduction.fs | §1 FES (F3-2); 10.4 |
| `REQ-MC-12.14 on adjacent grid amounts, a bankruptcy share that rises by more than two standard errors of the difference is named as a wrong-way step with both amounts, both shares and their standard errors` | Sanity.fs | 12.14 (F3-3) |
| `REQ-MC-12.14 on adjacent grid amounts, a Stress-free share that falls by more than two standard errors of the difference is named as a wrong-way step with both amounts, both shares and their standard errors` | Sanity.fs | 12.14 (F3-3) |
| `REQ-MC-12.14 a bankruptcy share that rises by two standard errors of the difference or less is not named` | Sanity.fs | 12.14 except by sampling noise |
| `REQ-MC-12.14 a Stress-free share that falls by two standard errors of the difference or less is not named` | Sanity.fs | 12.14 except by sampling noise |
| `REQ-MC-12.14 a bankruptcy share falling and a Stress-free share rising, by any amount, are not named` | Sanity.fs | 12.14 the wrong way |
| `REQ-MC-12.14 a share's standard error is the square root of p(1 − p)/n over the n Lives it was measured on, and the difference's is the square root of the sum of the two squared standard errors` | Sanity.fs | 12.14; F3-3 (the build's words) |
| `REQ-MC-12.14 REQ-MC-12.6 an amount decided early is judged on the Lives it ran: its share and standard error use that count, not the Future set's N` | Sanity.fs | 12.14; 12.6 |
| `REQ-MC-12.14 grid amounts are compared only within one candidate, Assumption Set, correlation value and Future set, and each named step carries its candidate, set, correlation value and Future set` | Sanity.fs | 12.14 on a fixed candidate, set, correlation and Future set |
| `REQ-MC-12.14 on the invented exemplar, on a fixed candidate, Assumption Set, correlation value and Future set, no adjacent pair of grid amounts moves the bankruptcy share up or the Stress-free share down by more than two standard errors of the difference` | Sanity.fs | 12.14 (brief: tested in the suite on the exemplar) |
| `REQ-MC-12.15 on the invented exemplar at a tested pair whose countable wealth is at least its first-year Net Need, grossed up by the withdrawal tax rate, divided by 3%, every candidate passes under every Assumption Set and both correlation values` | Sanity.fs | 12.15 (F3-4) |
| `REQ-MC-12.15 on the invented exemplar at a tested pair whose countable wealth is at least its first-year Net Need, grossed up by the withdrawal tax rate, divided by 3%, every Forced Equity Sale of every Retirement Life falls in a month whose household cash, cash and bonds outside the HSA are exhausted` | Sanity.fs | 12.15 (F3-4) |
| `REQ-MC-12.14 the Run's report names every wrong-way step with its candidate, Assumption Set, correlation value, Future set, the two grid amounts, both shares and their standard errors` | Report.fs | 12.14 named in the Run's report |
| `REQ-MC-12.14 the Run's report names no wrong-way step when every share moves the right way or within two standard errors of the difference` | Report.fs | 12.14 (one-sided closure) |
| `REQ-MC-12.14 REQ-MC-13.7 progress names every wrong-way step among the stored grid points with the two amounts, both shares and their standard errors, marked provisional` | MonteCarloResume.fs | 12.14; 13.7 |
| `REQ-MC-12.14 REQ-MC-13.7 progress names no wrong-way step when the stored grid points' shares move only the right way or within two standard errors of the difference` | MonteCarloResume.fs | 12.14; 13.7 (one-sided closure) |
| `REQ-MC-12.14 REQ-MC-13.7 progress --json holds the same wrong-way steps, shares and standard errors as the printed progress` | MonteCarloResume.fs | 12.14; 13.7 --json |
| `REQ-MC-12.14 the wrong-way steps a completed Run's report names are exactly those the check finds on the Run's stored grid points` | MonteCarloResume.fs | 12.14 run on the stored results of every Run |

24 names: 20 isolated, 4 integrated.
## Name review (step 7)

**Not independent.** As in the second build, this session had no tool to spawn a separate grader agent, so the grader
prompt (`Skills/TestNameReview/references/grader-prompt.md`) was applied by the test agent to its own names. An
independent pass is still owed.

Findings, and what was done:

1. *Bucket-exhausted stocks are a sale* — first drafted as "stocks spent in a deep Drawdown are a Forced Equity Sale",
   which an implementation still counting the HSA or unmirrored stocks satisfies. Now names the cause (household cash,
   cash and bonds outside the HSA exhausted) and the amount.
2. *HSA not a sale* — alone it is one-sided: a Life that stopped recording every sale passes it. Added the sibling
   "the HSA also sells stocks in the month; the sale's amount is the bucket rule's stocks without the HSA's", which
   needs a recorded sale and its amount, and the Stress-free consequence at Life level.
3. *Whatever the wealth* — "a rich Life" was vague. Now "countable wealth a hundred times the year's need".
4. *Wrong-way steps* — one-sided ("named") on its own; each direction now has a within-noise sibling (exactly two
   standard errors or less is not named, the spec's "more than") and a right-way sibling. The report and `progress`
   each have a "names no step" sibling.
5. *Standard error* — "uses the standard error" was satisfiable by any formula. Now states the formula for a share and
   for the difference (the build's words in F3-3, read as the usual root of the sum of squares; see Spec findings).
6. *Fixed candidate, set, correlation, Future set* — the check could pass by comparing across series. Named that
   comparisons stay inside one series and each step carries its series.
7. *12.15* — "passes" alone does not reach the "no Forced Equity Sale but from exhausted buckets" clause; that clause
   has its own name, stated as an observable (every recorded sale falls in a month whose cash and bond buckets are
   exhausted), not as a cause.

Clauses deliberately left unnamed (carried by existing names, which still hold under the edited §1):
- a mirrored exchange nets out: `REQ-MC-10.4 a brokerage stock sale fully mirrored by an exchange in a month deeper in
  Drawdown than the configured depth is not a Forced Equity Sale` (AssetClassReduction.fs);
- at the Equity Peak and at a shallow Drawdown: `REQ-MC-11.1 equity sold to fund outflows while the stock index is at
  its Equity Peak is not a Forced Equity Sale`, `REQ-MC-11.1 equity sold to fund outflows with Drawdown exactly at the
  configured depth is not a Forced Equity Sale` (RetirementLife.fs);
- December's true-up from exhausted buckets counts: `REQ-MC-11.1 equity sold to fund December's tax true-up with
  Drawdown deeper than the configured depth is a Forced Equity Sale` (RetirementLife.fs).

## Spec findings

- **F3-S1 An existing test now contradicts §1.** `REQ-MC-10.4 a brokerage stock sale only partly mirrored in a month
  deeper in Drawdown than the configured depth is a Forced Equity Sale` (AssetClassReduction.fs) asserts what F3-2
  withdraws when the bucket rule spent bonds: the unmirrored part is now "equity sold for any other reason". The new
  name `... a brokerage stock sale only partly mirrored by an exchange is not a Forced Equity Sale` asserts the
  opposite. The old test is left untouched (committed names are a contract); Hobson to rule whether it is withdrawn or
  renamed to a case that still counts (bonds exhausted part-way through the month).
- **F3-S2 The standard error of the difference.** F3-3 gives each share's error as √(p(1 − p)/n) and the threshold as
  "two standard errors of the difference". The names read that as √(se₁² + se₂²), the error of a difference of
  independent shares. Adjacent amounts run on the same Futures, so the two shares are positively correlated and the
  true error of the difference is smaller: this reading names fewer steps than a paired test would. It is the reading
  the build wrote; it is the more lenient one for the check, so it is flagged rather than taken silently.
- **F3-S3 Drift across steps.** Only adjacent pairs are compared. A share that moves the wrong way by just under two
  errors at every step can drift far across the grid unnamed. No name pins that either way.
- **F3-S4 Which year is "first-year".** REQ-MC-12.15's first-year Net Need differs by candidate (age, Medicare,
  Social Security start). Least favourable reading taken: the amount must satisfy the 3% bound for every candidate
  tested, so it is set by the largest first-year Net Need among them, each taken as REQ-MC-10.1's year's need (the
  twelve months from the candidate, at the Life's levels) in today's dollars.
- **F3-S5 "Portfolio" in 12.15.** The Portfolio is a Life's, not a configuration's. Read as the tested pair the
  candidate is retired on (the Retirement Lives' countable wealth at the candidate), in the Projected Split's
  proportion, as REQ-MC-12.4's Total Requirement tests it.

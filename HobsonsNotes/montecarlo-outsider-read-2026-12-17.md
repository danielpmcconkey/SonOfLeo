# Monte Carlo spec — outsider read, 2026-12-17

A fresh reader with only the repository (branch `montecarlo-spec` at `7d03156`) read
`Specs/Behavioral/MonteCarlo.md` and `Specs/Data/*`, as the cloud build team will. 40 findings.
Below: each finding and Hobson's ruling (PO authority), to apply in one spec pass. "Dan" marks
the items waiting on him.

## Rulings to apply

| # | Finding | Ruling |
|---|---|---|
| 1 | No exemplar configuration or schema in the repo | Reword §3: the build designs the configuration format and writes the invented exemplar as part of the build; the spec lists what it must contain |
| 2 | Chained-CPI gap has no value | Add to REQ-MC-3.22 as configuration with a sourced default (find a CBO or BLS figure; don't assert one unsourced) |
| 3 | Projection windows straddle the as-of date; Futures hold no past CPI | Rule: a value for a year law has set is used as is; for a later year Y, value(Y) = last known value × the Life's cumulative inflation (or wage index) from the as-of date to the start of Y, then rounded |
| 4 | Parameter uncertainty and fat tails undefined | Define minimally: Student-t with configured degrees of freedom (default 5), scaled to the set's variance; parameter uncertainty = each Future draws its stock and bond expected returns once from a normal with configured standard deviations |
| 5 | Account kinds (brokerage, employer plan, IRA, Roth IRA, Roth employer plan, HSA) not mapped | Configuration maps each account to a kind; all Taxable accounts form one brokerage |
| 6 | Monthly conversion of inflation, cash spread, yields | Inflation and cash spread: (1+r)^(1/12)−1; yields: ÷12 |
| 7 | AR(1) start inflation unsourced | Configuration item; default the latest published 12-month CPI-U change before the as-of date |
| 8 | Funded Ratio PV not computable as written | Deterministic: flows projected at the set's expected inflation; healthcare at expected inflation + medical trend, full premium (no credit, no IRMAA); payable SS as a price-indexed flow |
| 9 | Two correlation overrides → which Lives give the Projected Split, crossings, percentiles | Requirement = the larger of the two least passing amounts; Projected Split, replay Life, crossings and percentile Lives from the first configured correlation value |
| 10 | Median / percentile Life selection | Nearest rank, lower on ties |
| 11 | REQ-MC-7.2 vs 3.20 on SS start month | 7.2 defers to 3.20 and rules data §8.5 |
| 12 | Annual employer contribution vs "stops at Retirement Date" | The contribution earned by working in December is paid in its configured month even after the Retirement Date |
| 13 | HSA in REQ-MC-9.8 | HSA excluded from 9.8 (Dan: HSA not counted as available) |
| 14 | "Investable wealth" clashes with Reporting REQ-RPT-8.4; self-contradictory | Rename in MonteCarlo.md (e.g. "Portfolio"): investment accounts, household cash, HSA. No property |
| 15 | Positions lots exist but aren't read | REQ-MC-2.1 reads reported lots; used when present, else REQ-MC-2.6's rule |
| 16 | 59½ per Person; order among accounts and owners | A tax-deferred account is available by its owner's age (or rule of 55). Order: employer plan, then IRAs; older owner first |
| 17 | Sale lot selection | Average cost for basis; holding period first-in first-out |
| 18 | Household cash in the order; partial-withdrawal condition missing in 9.3 | Household cash funds first; 9.3 adds the plan-permits condition |
| 19 | Pre-retirement Portfolio Lump Sum larger than the brokerage | The shortfall is earnings' (not modelled) |
| 20 | Bankrupt timing with instalments | A month is judged on its outflows including that month's instalment; December's true-up is a December outflow |
| 21 | Retirement-year instalments; tax on wages alone | Instalments over the remaining months; wage tax = federal + state on the wages alone with the full standard deduction |
| 22 | When the policy spends dividends | Brokerage income goes to household cash and funds outflows first |
| 23 | RMD month | December |
| 24 | IRMAA lookback into working years | Working-year MAGI = configured base salary + bonus for that year (top of the lookback only matters if retiring after 63) |
| 25 | Medical trend nominal or real; supplemental, Part D, deductibles, rounding | Trend is over CPI everywhere; supplemental coverage and every Medicare amount use the configured medical trend (default Part B's); premiums round to $0.10 |
| 26 | Spouse-income sensitivity; spouse's SS earnings | The stream offsets Net Need and is taxed as wages; the spouse's earnings record is as configured, with no future earnings |
| 27 | New grants' vesting | Configured cliff years (default 3) |
| 28 | Replay pass minimum; yields and cash in replays | Minimum is K; replay cash from the history file; income split by the Historical set's yields |
| 29 | Rescaling when a bucket is zero; "holding" | When a Projection Life's available (or locked) funds are zero, the tested amount enters as the brokerage's (or tax-deferred account's) target mix; "holding" is a line |
| 30 | Liabilities neither settled nor loans; Balance Accounts | An unclassified liability fails the Run, like cash. Balance Accounts not read in v1 |
| 31 | Lives count and minimum; standard error | One configured number with a floor; SE = √(p(1−p)/N) |
| 32 | REQ-MC-14.5 when half never cross | Deciding set; if half never cross, the last candidate, flagged |
| 33 | REQ-MC-13.3, 13.5 untestable | Move to Unenforceable with reasons |
| 34 | Tolerance unstated; reproducibility across machines | State tolerance (4 standard errors of the estimate); name that the generator and normal algorithm are fixed and recorded, with golden-value tests |
| 35 | Report format, results schema | Layer 2 decisions; say so |
| 36 | Waiver approval dates; §3 privacy rule has no REQ id | Dan approves the waivers; give the §3 rule an id |
| 37 | Market history derivation outside the repo | Stands (Dan, 2026-12-17: source files stay out). Note it in MarketHistory.md |
| 38 | Rows marked "not checked" | Verify the Roth employer-plan rule and §469(b) in source; the rest are rounding rules, printed as assumptions |
| — | Minor: "filled (current)" vs REQ-MC-5.2; correlation matrix validity; Years Short rounding | REQ-MC-5.2 allows a named outside source; check the matrix is positive semidefinite after override; round half up |

## For Dan — ruled 2026-12-17: both stay

Dan, 2026-12-17: "I'm fine with both of those in the repo. My linked in profile gives away more
than that and I've been very public about seeking an early retirement"

- **39** The rules data carries one state's law, which reveals the household's state. Other repo
  files already name it.
- **40** The spec quotes Dan on qualitative household facts: account types held, employer stock
  grants, a rental, an HSA, retirement intentions; REQ-MC-3.6 mirrors one employer's plan
  design. No figures.

## Applied 2026-12-17 (session c)

All 38 rulings and the minor items applied to `Specs/Behavioral/MonteCarlo.md`, with
`Specs/Data/MonteCarloRules.md` and `MarketHistory.md`. Committed 2026-12-18.

Sources found (researcher subagents, Cornell LII and BLS; not re-read by Hobson):
- **#2** chained-CPI gap default 0.2 pt/yr: BLS C-CPI-U FAQ Q8 (Dec–Dec average 2001–2023,
  "approximately 0.2 percentage points"). CBO blocks automated fetches; no projection figure.
- **#38** Roth employer plan non-qualified distribution: 402A(d)(4) + 26 CFR 1.402A-1 Q&A-3
  (separate contract, split under 72(e)(8)) — confirmed. 469(b) carryforward — confirmed.
  408A(d)(2) and 402A(d)(2) five-year rules — confirmed, rows rewritten. Also verified M42's
  "Hobson from memory" rollover rule: 1.408A-10 Q&A-3(a) (basis becomes regular Roth IRA
  contributions), Q&A-4(a) (Roth IRA five-year clock independent of the plan's).
- Still "not checked", now printed as assumptions (REQ-MC-14.8): deferral/catch-up rounding,
  1.36B-3(g) linear interpolation.

Hobson's calls beyond the rulings (Dan may overrule):
- **#3 refined:** the projection period is the Y − L years ending Jan 1 of Y, with any part before
  the as-of date grown at the configured start inflation. The ruling as written (as-of → Y)
  understated every projected threshold by up to a year's inflation when the as-of date falls
  late in a year law has already set.
- **#31:** the Lives floor is 1,000 (SE of a 10% share ≈ 0.95 pt).
- **#29:** zero locked funds → the locked amount enters the primary Person's employer plan.
- **#36:** privacy rule is REQ-MC-3.23 (new "Privacy" subsection); added to Waived (code review).
- Percentile Life defined in §1 (nearest rank ⌈pN/100⌉); median Life = 50th.
- New REQ-MC-2.8 (account kinds), 2.9 (average cost, FIFO holding period), 9.13 (tax-deferred
  order).

Waiting on Dan: Approved column for Waived (2.3, 13.1, 3.23) and Unenforceable (13.3, 13.5).

## Second outsider read, 2026-12-17 (session c) — 24 findings, Hobson's rulings, applied 2026-12-18

Fresh reader, repo only, working tree after the 38 rulings. Rulings below to apply in one pass.

| # | Finding | Ruling |
|---|---|---|
| 1 | 5.3 variance formula needs arithmetic A; three sets are geometric | For a geometric G, solve (1+A) = (1+G)·e^{s²/2} and s² = ln(1+σ²/(1+A)²) jointly by iteration to 1e-12; state it, golden-value test |
| 2 | 12.13 "judged by 12.2" meaningless for one Life | Each percentile Life is retired on its own Future only; report bankrupt (Years Short) and Stress-free for it, beside whether it meets the Requirement. Drop "judged by 12.2" |
| 3 | Annual plan uncomputable (bracket fill beyond outflows, spreading, estimate, circularity, cap tracking) | Plan = deterministic projection of the year at the set's expected returns, yields, inflation from January balances; SS, rent, Floor known. Bracket fill (65+) withdraws the planned amount even beyond outflows; excess to brokerage (as RMD). Planned withdrawal in equal monthly parts over the plan's months. Tax estimate and withdrawal solved by iteration to $1. Unplanned withdrawals in a month respect cap room = cap − (year-to-date actual income + remaining planned income) |
| 4 | No Assumption Set named for Projection Lives / Projected Split / replay Life / path; replay Funded Ratio's inflation | Every Assumption Set has its own Futures, Projection Lives, Projected Split and replay starting Life. The path (12.8) and the charts are the deciding set's. In a replay the Funded Ratio uses the set under test's expected inflation |
| 5 | December order: refill after tax settled | December step 6: RMD top-up, then refill, then tax settlement (which includes both) |
| 6 | "after their tax" under instalments | An unplanned withdrawal's tax is left to the December true-up; not grossed up in the month |
| 7 | ACA credit timing | Monthly outflow = premium net of the credit the plan estimated; difference reconciled in the December true-up |
| 8 | Earnings-funded Lump Sum after Retirement Date | From the Retirement Date every Lump Sum is Portfolio-funded. Lump Sums are out of Net Need (buckets) and in the Funded Ratio's PV |
| 9 | 3.20 contradicts rules §8.5 (throughout vs attained at/after FRA) | Rules data wins; 3.20 and 7.2 point at §8.5 |
| 10 | Rules rows (COLA window, wage base/bend points from AWI, IRMAA MFJ = 2× single, surcharges as premium multiples) contradict 4.3 | Amend 4.3: a row whose projection states its own method follows the row; the general rule covers the rest. "Never derived" becomes "derived only where law derives it and the row says so". Fix the Conventions bullet I wrote |
| 11 | Funded Ratio "same for every Future" unclear | Starting levels come from the Life's state in the month (current Floor lines; SS PIA, projected for a Person not yet entitled at expected inflation + real-wage differential); only the growth path is deterministic |
| 12 | Deferral limit cut order; match; Roth catch-up | Contributions count against the limit in date order; within a pay period pre-tax before Roth; bonus deferral counts when paid. Match on deferrals actually made. Catch-ups are Roth when prior-year wages exceed the rules data threshold |
| 13 | Brokerage sale choice outside ACA years; brokerage's starting bonds/cash at arrangement | Least-gain-first everywhere (9.7's rule always). Brokerage's own bonds and cash are kept at the arrangement and count toward the buckets |
| 14 | Mirroring exchange impossible | Exchange as far as tax-deferred holdings allow; the rest is not mirrored and the mix moves as actually sold |
| 15 | 9.13 priority | Kind first (employer plans, then IRAs), then older owner; tie on kind and owner: larger balance first |
| 16 | 12.9 available funds judged when | With the candidate as Retirement Date, ages at the candidate, Start State holdings, no growth |
| 17 | Null reported cost basis | Fails the Run, naming the line (loud, no spec'd fallback) |
| 18 | 12.6/14.5 correlation for the test set | Test set measured under both correlations; a test share fails if either does. 14.5: test set, deciding set, first correlation |
| 19 | Retirement Date month order | Growth, then the Roth plan rollover, then the bucket arrangement, then the first plan, then 7.1 steps 2 on |
| 20 | Config items missing from 3.22 | Add all listed: drawdown depth, K, bucket years, ACA margin, ordinary bracket, HSA tier, service start date, benchmark premium (in today's dollars), real-wage differential override |
| 21 | Depreciation method | Straight-line, mid-month convention, as law sets for residential rental (rules data row; verify 168(b)(3)(B), 168(c), 168(d)(2) in source before writing) |
| 22 | SS earnings in partial years | As-of year at the configured level; Retirement Date's year = that year's modelled wages (REQ-MC-7.10), capped at the wage base |
| 23 | 4.3 pre-as-of rule for wage/chained | The configured inflation rate replaces the consumer-price component only; gap and differential still apply |
| 24 | Untestable items missing from tables | Waive 5.7 (single interface) and 4.1 (no hard-coded constants): code review. 8.6 stays testable (a policy run with healthcare zeroed takes the same withdrawals) |

## Applied 2026-12-18 (session a) — all 24 second-read rulings

Applied to `Specs/Behavioral/MonteCarlo.md` and `Specs/Data/MonteCarloRules.md`. Committed with
the third read's rulings.

Source for #21 (researcher subagent, Cornell LII, 26 USC 168; not re-read by Hobson):
168(b)(3)(B) straight line for residential rental property; 168(c) 27.5 years; 168(d)(2)
mid-month convention; 168(d)(4)(B) defines it. Added as the first row of rules data §6 (renamed
"Rental real estate: depreciation and passive activity losses"). REQ-MC-7.8: configuration now
gives only basis and placed-in-service month per asset.

Where each went: #1 5.3 · #2 12.13 · #3 9.2, 9.5 · #4 12.2, 12.3, 12.7, 12.8 · #5 7.1 · #6 §1
Bankrupt, 9.2 · #7 8.3 · #8 3.14, §1 Net Need, §1 Funded Ratio · #9 3.20, 7.2 · #10 4.3, rules
Conventions · #11 §1 Funded Ratio · #12 3.6 · #13 2.9 (moved out of 9.7), 10.2 · #14 10.4 · #15
9.13 · #16 12.9 · #17 2.6 · #18 12.6, 14.5 · #19 7.1 · #20 3.22 · #21 7.8, 4.1, rules §6 · #22
3.19 · #23 4.3 · #24 Waived table (5.7, 4.1); 8.6 unchanged.

Hobson's calls beyond the rulings (Dan may overrule):
- **#13:** "least gain" is unrealised gain as a fraction of the holding's value (gain per dollar
  sold), within the asset class the bucket rule reduces.
- **#2, #4:** the percentile-Life check (12.13) and the 14.5 chart are the deciding set's, first
  correlation value, like the path.
- **#3:** the bracket-fill planned withdrawal beyond outflows goes to the brokerage; the
  unplanned-withdrawal cap room applies to both the ACA cap and the bracket fill.
- **#7:** the estimated credit is spread equally over the plan's months, netted from each month's
  premium.
- **#12:** "catch-up" means the age-based part of the limit; the whole of it goes Roth when the
  wage test is met.
- **#22:** the Retirement Date year's Social Security earnings use REQ-MC-7.10's wages, which
  exclude pre-tax deferrals; FICA wages would include them. That understates the year slightly,
  in one year of 35. Left as ruled.

Still waiting on Dan: the Approved column for Waived (2.3, 13.1, 3.23, 5.7, 4.1) and
Unenforceable (13.3, 13.5).

## Third outsider read (narrow: §9, §12), 2026-12-18 (session a) — 13 findings, Hobson's rulings, applied 2026-12-18

Fresh reader, repo only, working tree after the 24. Verdict: §12 buildable; §9 not yet (1, 3, 6).

| # | Finding | Ruling |
|---|---|---|
| 1 | Retirement month: bucket arrangement needs the plan's tax estimate and ACA room; the plan needs the arrangement's gains (circular) | Bucket targets stop using the plan: target = bucket years × the next twelve months' Net Need × (1 + the configured tax rate on withdrawal). Arrangement stays before the plan; its brokerage sales are limited to the ACA cap less year-to-date income; the plan then counts them as year-to-date income |
| 2 | "Current year's Net Need" in a part year, and at the December refill | Net Need for sizing = the twelve months beginning with the arrangement's month, or the January after a December refill, at the Life's current levels with no further inflation; Social Security and rent as scheduled in those months; healthcare at full premium, no credit |
| 3 | From 65, tax-deferred capped but not empty; 9.8 never fires; Life bankrupt with an IRA intact | 9.8 fires when every source the band permits is empty or at its cap. Caps (bracket fill, ACA) yield to outflows; only additional tax is never permitted. 9.6 governs the planned withdrawal only |
| 4 | Age band changes mid-year | Bands are by the primary Person's age. The plan projects each month under that month's band; the planned withdrawal is spread equally over the months whose band draws tax-deferred first |
| 5 | Plan's projection inputs underspecified | Set under test (also in replays); geometric expected returns, monthly (1+G)^(1/12)−1 (G from 5.3 when the set gives A); the set's values, not a Future's drawn ones; the projection runs the Life's own rules (§7–§10) on that deterministic path; January's plan is made after step (1) |
| 6 | December true-up funding and its own tax (circular) | Funded like any outflow, by the band's order (caps yielding, per #3). Tax and credit changes arising from withdrawals made to fund it carry to January as a required outflow in the next year's plan; unpaid at the Horizon, ignored |
| 7 | Household cash first vs HSA pays from 65 | 9.12 governs: from 65, qualified medical costs are paid by the HSA, while it holds money, before household cash |
| 8 | Expected credit not in the iteration; no non-convergence rule | Tax estimate, planned withdrawal and expected credit are solved together; no convergence in 100 iterations fails the Run, naming the Life and year |
| 9 | Bankrupt Life Stress-free vacuously | A bankrupt Life is never Stress-free |
| 10 | 12.10 replays and sets unstated | 12.10 runs under every Assumption Set and both correlations; its replays start from the median Life's own state at the candidate, not rescaled |
| 11 | Parameter-uncertainty sensitivity's Projected Split | Its own Projection Lives and Projected Split, the full 12.2–12.7 search, both correlations |
| 12 | 14.5: bankrupt Lives, unreachable last candidate, Portfolio vs countable wealth | Bankrupt Lives count as zero thereafter; fallback is the latest reachable candidate (none: no chart, said so); 11.1 also records countable wealth at each year end |
| 13 | 14.1 validation shares under two correlations; which Requirement | Report both correlations' shares, at both the Available and the Total Requirement |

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

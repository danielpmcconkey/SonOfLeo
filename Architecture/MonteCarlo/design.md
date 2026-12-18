# Monte Carlo — Layer 2 design, version 1 (the financial independence test)

**Status:** proposed, for review against `Skills/ArchReviewer`. Written 2026-12-18 on branch
`montecarlo-build`.

**Authority:** `Specs/Behavioral/MonteCarlo.md` (the spec) wins over this file wherever they
differ. This file decides only what the spec leaves to Layer 2 (§3 configuration format, §13
results schema, §14 report format) and how the build computes what the spec defines. Where the
spec is unclear, §1 says how this design reads it and why. Nothing here changes a threshold, a
policy rule, a tax treatment or the definition of bankruptcy, stress or passing; points that would
need such a change are listed as **ESCALATION** candidates (§1.4).

**Words.** Spec terms (Life, Future, Projection Life, Retirement Life, Candidate, Available
funds, Requirement, …) are used as the spec defines them. *REQ-MC-x.y* cites the spec. A
**scope** is one (search kind of the Run, Assumption Set, correlation value): the main test has
eight (four sets × two correlations); the sensitivities add more (§11). A **task** is one
(scope, candidate, search) scan of the grid.

Contents:
1. Interpretation notes
2. Project layout
3. Simulation core and numeric types
4. Future generators
5. Random numbers and distributions
6. Parallelism and determinism
7. Rules data, Assumption Sets and market history as files
8. Household configuration, the exemplar, and the Start State for tests
9. Results database
10. The report
11. The FI test orchestration
12. Run-time estimate
13. Model version and code version
14. Testable seams, by spec area

---

## 1. Interpretation notes

Each note gives the point, the class, and the resolution. Classes:

- **(a)** resolved from the spec's own text;
- **(b)** a computability decision the build makes; the proposed spec clarification is quoted;
- **(c)** tax law, benefit or finance in the spec looks wrong; the build takes the reading least
  favourable to retiring early and flags it.

### 1.1 The search and its cost

**I-1. "Every grid amount that fails above a passing one is reported" needs the whole grid. (a)**
The Requirement is the least grid amount L at and above which every grid amount passes. Certifying
L needs every amount from L to the ceiling; reporting every failing amount that has a passing one
below it needs every amount below L too. So every grid point of every task is decided pass or fail.
"Above a passing one" means above *any* lower passing amount, not only an adjacent one. A point
may be decided before all N Lives are simulated when the counts already fix the answer (§11.4);
that saves time without changing any answer. The listing is made per correlation value.

**I-2. The Requirement's shares are measured on fully simulated points. (a)** A point decided
early has no complete shares. At each Requirement the validation set (both correlations) and the
test set (both correlations) are simulated in full (REQ-MC-12.6: shares, standard errors, median
Years Short).

**I-3. One grid for both searches. (a)** REQ-MC-3.22 gives one step and one ceiling. The Available
search therefore scans to the same ceiling as the Total search, which is most of the run time
spent above its answer (§12). A per-search ceiling would need a spec change (ESCALATION E-1).

**I-4. When the Projected Split's locked funds are zero, one search is run. (a)** REQ-MC-12.4
says the two Requirements are then equal. When the Split's available *and* locked funds are both
zero the Total search's proportion is undefined. **(b)** It is taken as all available, so the two
searches again coincide. Proposed clarification: *"When the Projected Split is zero, the Total
Requirement's tested pairs are wholly available."*

**I-5. Integer thresholds. (b)** A share passes when bankrupt count ≤ ⌊maxFailure × N⌋ and
stress-free count ≥ ⌈minStressFree × N⌉, computed in `decimal` from the configured values so that
no floating-point rounding moves a threshold by one Life. This is the spec's inequality stated in
counts. Proposed clarification: none needed; recorded so the test writer knows.

### 1.2 Lives, state and the plan

**I-6. Projection Life state per candidate (memory). (b)** A Projection Life records, at the first
of each candidate month (before that month's step 1), a fixed-layout snapshot (§3.4): every holding
slot's value, cost basis and lot fractions, household cash, each Roth account's contribution
basis, HSA unreimbursed total, outstanding grants, the working-life accumulators of the year so far
(wages, deferrals, bonus and vesting proceeds, the spending allowance used, prior-year wages, any
annual employer contribution owed) and the earnings record to date. Index, inflation and Equity Peak
are properties of the Future and are not copied (I-13). About 4.5 KB a snapshot; 84 candidates ×
1,000 Lives ≈ 380 MB per (scope, Future set). Scopes are processed one Futures group at a time
(§6), so peak memory stays near 1–2 GB. Proposed clarification: none; REQ-MC-6.1 is met.

**I-7. Partly available accounts (Roth IRA basis and earnings). (a)** REQ-MC-6.2 settles it: a Roth
IRA's contribution basis (capped at its balance) is available and the rest locked. Rescaling
multiplies the basis part by the available factor and the rest by the locked factor; every Roth IRA
holding is then multiplied by the account's new-to-old balance ratio, so the mix is kept, and the
new basis is min(scaled basis, new balance). "Available funds are counted after any rollover the
policy makes at the Retirement Date" (§1): under the baseline policy the Roth employer plan's basis
is counted as Roth IRA contribution basis (available) and its earnings as locked, both before and
after the rollover. Each tax-deferred account is available when its owner is 59½ on the Retirement
Date, or by the rule of 55 for the named last employer plan. The HSA is neither (not countable).
Grants outstanding are not funds; they are forfeited at the Retirement Date (REQ-MC-3.9: the
primary Person does not work in the Retirement Date's month).

**I-8. The annual plan's projection: bankruptcy, RMDs, the HSA. (b)** The projection runs the
Life's own month rules (§3.6) on a scratch copy of the state, with deterministic returns:
- an outflow the projection cannot fund is left unfunded and the projection continues; it is never
  bankruptcy, which is judged only in the Life's real months;
- required minimum distributions are part of the plan: the planned tax-deferred withdrawal is at
  least the year's remaining minimums, and the projection's December performs the RMD top-up;
- from the account holder's 65th birthday the HSA pays qualified medical costs in the projection
  exactly as in the Life;
- the projection's December performs the bucket refill when the deterministic index, continued
  from the Life's index, is at the Life's Equity Peak in December; the refill's brokerage gains then
  enter the year's projected income;
- the carried amount from last December (REQ-MC-7.9) is a January outflow in the projection.
Proposed clarification: *"The plan's projection never makes a Life bankrupt: an outflow it cannot
fund is left unfunded, and the projection continues."*

**I-9. Solving the plan, and the 100-iteration failure. (b)** The unknowns are the planned
tax-deferred withdrawal W, the tax estimate T and the expected credit X. Iteration starts at
W = T = X = 0 and repeats (W, T, X) ← F(W, T, X) (one projection per iteration, §3.7) until each
changes by less than $1; the last computed values are the plan. Starting from zero makes T and W
rise and X fall monotonically in the ordinary case, so the ACA cliff cannot make the iteration
alternate between two fixed points: from X = 0 it reaches the fixed point with the smaller credit
first, which is also the reading least favourable to retiring early. A plan that has not converged
after 100 iterations fails the Run naming the Life (scope, Future set, n, candidate, tested pair)
and the year, as REQ-MC-9.2 says — but that discards the whole overnight Run (ESCALATION E-2).
Proposed clarification: *"The plan's iteration starts from no withdrawal, no tax and no credit."*

**I-10. How the planned withdrawal is set in each band. (b)** In months of the 59½–65 band the
planned withdrawal is what the outflows of those months still need after household cash and income,
up to the ACA room for the year. In months of the 65-and-over band it is the bracket-fill amount
(the tax-deferred income at which the year's ordinary taxable income, with taxable Social Security
responding, reaches the top of the configured bracket), even beyond the outflows, capped by the ACA
room in a year either Person is on the marketplace; it is zero beyond RMDs when the year's ordinary
taxable income without it already exceeds the cap (REQ-MC-9.6). A year that holds months of both
bands plans max(need of its 59½–65 months, bracket fill), capped by the ACA room. The planned amount
is never below the year's remaining RMDs. Before 59½ nothing is planned. Proposed clarification:
*"In a year that holds months of both bands, the planned withdrawal is the larger of the 59½–65
months' need and the bracket fill, within the ACA room."*

**I-11. Ages within a month. (b)** A Person is a given age in a month when they are that age on the
month's first day (59½ is attained six months after the 59th birthday, to the day). So the 59½ and
65 bands, the rule of 55's year aside, start in the first month that begins on or after the date.
Exceptions follow the rules data where it states its own rule: Social Security's first benefit
month (rules data §8.5), the contribution-limit age (reached by December 31), the RMD year. The
marketplace age-curve ratio uses the age on the month's first day (re-rated monthly), which is
higher than practice's once-a-year rating and so less favourable. Proposed clarification: *"A
Person's age in a month is their age on its first day, except where the rules data says
otherwise."*

**I-12. The as-of month and the as-of year's wages. (a)/(b)** The Projection Life's first step is
the as-of date's month, simulated whole (REQ-MC-6.1 "from the as-of date's month"): its growth and
contributions are applied in full. **(b)** The working-life accumulators for the as-of year start
as if base salary had been paid at the configured level (on its effective date and raise) from
January 1 of that year, and the bonus counted if its configured month precedes the as-of month.
They feed REQ-MC-7.10's wages (tax, ACA and Medicare income in a Retirement Date year that is the
as-of year), the deferral limit and the Roth catch-up wage test. This counts income the model
cannot see, which is the least favourable reading (a mid-year retirement keeps its wages). Proposed
clarification: *"For the as-of year, wages before the as-of date are taken at the configured salary
and bonus."*

### 1.3 Futures, replays, Social Security

**I-13. Equity Peak across Projection and Retirement Lives. (a)** The stock total-return index is a
property of the Future: it starts at 1 at the as-of month's start, the Peak includes that 1, and a
Retirement Life on Future n lives the same Future from its candidate, so its index history is the
Projection Life's by construction. "At its Equity Peak" means the month's index (after step 1)
equals the running maximum. In a historical replay the index continues from the starting Projection
Life's index at the candidate, multiplied by history's returns, and the Peak continues from that
Life's Peak.

**I-14. Student-t with non-integer degrees of freedom. (a)/(b)** The chi-square variate W with ν
degrees of freedom is 2 × Gamma(ν/2, 1), which needs no integer ν (§5.4). The scaling
√((ν − 2)/W) makes the variance equal the normal draw's only for ν > 2. **(b)** A configuration with
ν ≤ 2 fails the Run before any Life is simulated, naming the item. Proposed clarification: *"The
fat-tail degrees of freedom must exceed 2."*

**I-15. Seeds and the three Future sets. (a)** REQ-MC-5.4 makes the seed a function of the Future
set and n alone. So the Assumption Set, the correlation value and the switches do not enter the
seed: every scope uses the same random draws for the same (set, n), and its own parameters turn them
into its own Futures (REQ-MC-12.2's "own Futures"). This is common random numbers: differences
between Assumption Sets and correlations are not blurred by different luck. Each Future draws from
three independent streams (monthly shocks, chi-square, parameter draws), so switching fat tails or
parameter uncertainty on leaves the monthly normal draws unchanged. Disjointness: §5.6. The training
set is reserved and unused in version 1 (the search uses validation, measurement uses test).

**I-16. A replay whose history ends before the Horizon. (a)/(b)** REQ-MC-12.7: the replay Life lives
"for as many months as history holds or until the Horizon"; it stops at the earlier, and nothing is
simulated after. **(b)** "The window" is that lived span: the replay passes when it is not bankrupt
in any month of it and its Funded Ratio at its last month's end is at least K. The other reading
(the window is the configured minimum, judged inside a longer life) differs only for long histories.
Proposed clarification: *"A replay's window runs from the candidate to the earlier of the end of
history and the Horizon."*

**I-17. Replays do not depend on the correlation value. (a)** A replay's Future is history, its
starting Life is the first correlation's validation median Life, its plan and Funded Ratio use the
Assumption Set's expected values. So a replay's result for (scope kind, Assumption Set, candidate,
tested pair) is the same under both correlation values and is computed once.

**I-18. Earnings record years before the as-of year. (a)/(b)** The configured record is the
primary Person's taxed earnings for years before the as-of year (a year absent from it is a zero, as
in the AIME's 35 years). Years from the as-of year to the year before the Retirement Date's are at
the configured future-earnings level, the Retirement Date's year at REQ-MC-7.10's wages capped at
the wage base. **(b)** A configured entry for the as-of year or later is an item the simulator does
not recognise (REQ-MC-3.1) and fails the Run naming it, rather than being silently overridden. The
spouse's record is used as configured, whatever its years. Proposed clarification: *"The primary
Person's configured earnings record ends with the year before the as-of year."*

**I-19. The future-earnings level. (b)** "The configured level (default: the wage base each year)"
is either `WageBase` or an amount in today's dollars grown by the Life's wage index, capped at each
year's wage base. Proposed clarification: *"The configured level is the wage base, or an amount in
today's dollars indexed by the wage index and capped at the wage base."*

### 1.4 Other readings

**I-20. Ranking Lives "by countable wealth". (b)** Percentile Lives (Projected Split, replays,
REQ-MC-12.13) rank by countable wealth in today's dollars, each Life deflated by its own cumulative
inflation, because every amount the ranking feeds is in today's dollars. Proposed clarification:
*"Lives are ranked by countable wealth in today's dollars."*

**I-21. The Funded Ratio's healthcare and its timing. (b)** The present value takes each future
month's healthcare as the Life's rules give it for that month — the marketplace age curve before
65, the Medicare base premiums, Part D and supplemental coverage from 65, out-of-pocket throughout —
with the price level set by the month's levels in the Life and grown at expected inflation plus the
medical trend; full premium, no credit, no surcharge. Leaving out the age curve and the switch to
Medicare would undervalue the costs before 65. The ratio is measured at each month's end (after
December's settlement), on the flows from the next month to the Horizon. The nominal discount rate
becomes monthly as (1 + d)^(1/12) − 1. Proposed clarification: *"Healthcare in the Funded Ratio
follows the age curve and Medicare entry; only its price growth is deterministic. The ratio is
measured at each month's end."*

**I-22. Which months a Life lives. (b)** A Life simulates every month whose first day is before
the Horizon date. Years Short = (number of those months from the bankrupt month to the last,
inclusive) ÷ 12, rounded half up to one decimal. Proposed clarification: *"The last month simulated
is the one in which the Horizon birthday falls."*

**I-23. Withdrawals when the order is exhausted (REQ-MC-9.8). (b)** The spec does not order the
sources 9.8 reaches. The build uses: the band's own order with its caps lifted, then the other
tax-deferred accounts available by their owner's age in REQ-MC-9.13's order, then Roth money
withdrawable without additional tax (Roth IRA basis, then conversions past five years, then
earnings when the owner is 59½). Proposed clarification: *"When the order is exhausted, sources are
drawn in the band's order with caps lifted, then other permitted tax-deferred accounts in REQ-MC-9.13
order, then Roth."*

**I-24. New money's Securities. (b)** A target mix is by asset class. In the brokerage, new money of
a class buys one synthetic holding per class ("new stocks", "new bonds", "new cash"), with its own
cost basis and lots, so average cost and least-gain selection stay per holding. Bracket-fill and RMD
excess reinvested in the brokerage buy stocks (the brokerage holds stocks, REQ-MC-10.2). In other
accounts each asset class is one position (their holdings of a class are interchangeable: same
return, no basis). Proposed clarification: *"New money in the brokerage buys a holding per asset
class."*

**I-25. Bucket arrangement mechanics (REQ-MC-10.1–10.4). (b)** Pinned algorithm in §3.8: household
cash and the brokerage's own bonds and cash count first; Roth bonds and cash are exchanged to
stocks; the remainder of each target is placed by exchange in the rule-of-55 plan, then other
tax-deferred accounts in REQ-MC-9.13 order; what they cannot hold is bought in the brokerage by
selling stocks least-gain first, within the ACA room. A refill only raises cash and bonds to their
targets. Proposed clarification: the §3.8 algorithm, if Hobson wants it in the spec.

**I-26. Start State reads are separate route calls. (b)** Each existing read route opens its own
context, so the Start State is read in about six calls, not one transaction. The Run is meant to
start after the weekly books are updated, and the Start State is stored whole (REQ-MC-2.2), so a
Run is explained by what it read. No change is proposed.

**I-27. An active Investment Account with no snapshot on or before the as-of date. (b)**
`Holding FetchAsOf` omits it. The CLI also reads `InvestmentAccount List`; such an account
contributes nothing and the report names it among the values the Start State lacked (REQ-MC-14.8).
Proposed clarification: *"An active Investment Account with no snapshot is counted at zero and
named in the report."*

**I-28. The rental Property named by the configuration. (b)** It must be in the Start State with
use Rental and owned on the as-of date; otherwise the configuration item fails the Run naming it
(REQ-MC-3.1's spirit: an item that names nothing). Same for a Loan's ledger liability code and each
named cash account.

**I-29. RMDs before the Retirement Date. (b)** RMDs are taken only after the Retirement Date
(REQ-MC-7.1 step 6). A spouse reaching RMD age while the primary Person still works is not modelled
(working life). Proposed clarification: *"RMDs begin at the Retirement Date."*

**I-30. Other Social Security income before the Retirement Date. (a)** A spouse's benefit claimed
while the primary Person works is working life's and is not modelled (REQ-MC-3.4).

**I-31. Capital loss carryforward's character. (b)** The configured carryforward is one figure. It
is taken as long-term, which offsets lower-taxed gains first — the less favourable reading.

**I-32. Per-Life records. (b)** REQ-MC-11.1's records are what the Life function returns (a pure
value, tested directly). The Run persists them for the Lives the report and re-running need (§9.3),
and aggregates for the rest: a Run simulates several hundred million Retirement Lives, and storing
each one's yearly figures would be terabytes. Proposed clarification: *"The results database keeps
each Life's record where the report uses it, and aggregates elsewhere."*

**I-33. Sensitivities' Projection Lives. (b)** Scheduled Social Security and the spouse's income
change nothing before the Retirement Date, so they reuse the deciding set's Futures, Projection Lives
and Projected Split. An alternate rules set changes working-life rules (limits, wage base), so it
gets its own Projection Lives and Projected Split, like parameter uncertainty (REQ-MC-12.12).
Proposed clarification: *"The alternate-rules sensitivity has its own Projection Lives and Projected
Split."*

**I-34. Roth earnings and the five-year rule. (c)** Rules data §5 makes a Roth distribution
qualified only five years after the first Roth contribution, but the configuration (§3) carries no
such year. The build takes the least favourable reading: Roth earnings are never qualified; they are
ordinary income when withdrawn, and carry additional tax before 59½. Under the baseline Roth comes
last, so this rarely binds. **ESCALATION E-3.**

**I-35. The spousal benefit. (c)** Rules data §8.5 says a dually entitled Person "receives the
larger of own and spousal". Law pays own benefit plus the reduced excess of half the worker's PIA
over the Person's own PIA, each reduced for its own start month; the two differ in both directions
depending on claiming ages. The build computes both and pays the smaller. **ESCALATION E-4.**

**I-36. Net investment income. (a)** Computed as law defines it: interest, dividends, net capital
gains (after the loss limit, not below zero) and the rental's net income when positive; tax-deferred
and Roth distributions are not investment income.

### 1.5 ESCALATION candidates

None is resolved by this design; each is Dan's call.

- **E-1. Run time.** At an illustrative configuration (84 candidates, N = 1,000, $25,000 step,
  $5,000,000 ceiling, four Assumption Sets, four sensitivities) the estimate is about 11–12 hours,
  over the 10-hour target (§12). The cost is linear in (ceiling − Requirement) ÷ step. Options, all
  Dan's: a ceiling nearer the expected Total Requirement (1.5× gives ≈ 7.5 h), a coarser step,
  running some sensitivities on alternate weeks, or a separate ceiling for the Available search
  (a spec change to REQ-MC-3.22/12.4; saves about 30%).
- **E-2. One non-converging plan discards the whole Run** (REQ-MC-9.2). Mitigated (I-9), not
  removed. An alternative — record the Life as failed and continue — would change what fails.
- **E-3. Roth five-year start years are not in the configuration** (I-34). Proposed: add each
  Person's first Roth IRA contribution year and the Roth employer plan's first designated Roth
  contribution year to §3.
- **E-4. Spousal benefit rule** (I-35): rules data's plain-language rule versus 42 USC 402(b), (k);
  the build pays the smaller until Hobson rules.
- **E-5. Social Security earnings in the Retirement Date's year exclude pre-tax deferrals**
  (REQ-MC-3.19 via 7.10); FICA wages include them. Understates one year's earnings (least
  favourable). Already noted by Hobson; listed so it stays visible.

---

## 2. Project layout

The layering is App ← Business ← Ui ("Dependencies Build From the Base Up"). The simulator is a new
business concept that uses no other concept's types; it sits after classification in "Domains Build
Upward". **Hobson to add "retirement simulation" to that principle in the archimate model.**

### 2.1 Projects

| Project | Tier | References | Holds |
|---|---|---|---|
| `Src/Business.FinancialServices.MonteCarlo` | Business | `App.Utility` only | The pure simulation core: numeric types, rules projection, generators, tax/benefit/healthcare functions, the Life, the FI test orchestration. No database, no I/O, no SonOfLeo domain types, no clock. The canonical data files (§7) as embedded resources, exposed as raw text. |
| `Src/Business.FinancialServices.MonteCarloResults` | Business | the core, `App.DataAccessLayer`, `App.Session`, `App.Operation` | The results store: one entity module per results table (`persist`, `fetchByRunId`, …), its error DU and auditable action as the container's foundations, and the report read. |
| `Src/Ui.InterfaceBridge` (additions) | Ui | unchanged | `InterfaceContracts/MonteCarloContracts.fs` (household configuration, rules data, Assumption Set and stored-Start-State contracts), `BoundaryConverters/MonteCarloConverters.fs` (route returns → Start State; configuration contract → core configuration with REQ-MC-3.1 strictness; data files → core types), `ReportWriters/MonteCarloReportWriter.fs`. Placed after the classification files in each layer. |
| `Src/Ui.MonteCarloCli` | Ui (interface) | `Ui.InterfaceBridge`, the core, the results store | `MonteCarloCliError.fs`, `StartStateRead.fs` (calls existing route handlers in process), `Program.fs`. Commands: `run`, `rerun <runId>`, `report <runId>`, `validate`, `estimate`. |

Why two Business projects: the project boundary makes the core's purity a compile-time fact (it
cannot see the data access layer), which is what lets every REQ area be tested as a pure function.

### 2.2 Additive changes outside the new projects (for Dan's approval)

1. **`App.DataAccessLayer`:** a second lazily built data source from the configuration key
   `SimulationResultsConnectionStringEnvVar` (the name of an environment variable, as with the
   existing key), and `DbTransaction.createSimulationResultsDbTransaction`. Results-store functions
   run inside a context created with `ExistingTransaction` on that transaction. Existing functions
   are unchanged. (The execute functions resolve the existing data source before using the given
   transaction, so the CLI and the results-store tests need both variables set; they do anyway.)
   Two new `DalError` cases for the missing setting. Npgsql stays inside this project
   (`Checks/check-npgsql.sh`).
2. **`DbMigration`:** results scripts in `DbMigration/MonteCarloScripts/`; the Migrator gains a
   target family choice (SonOfLeo or simulation results), the latter with environments 4–6 and its
   own connection strings in `appsettings.json`. SonOfLeo's scripts and history are untouched.
3. **A new interface side.** The CLI calls the operator routes' read verbs (§2.3). The "UI Layers
   Build Upward" principle names two sides (report and operator); the simulator is a third that
   uses operator read routes, as Dan's constraint requires. Hobson to record it in the archimate
   model.
4. **`Checks/check-montecarlo-data.sh`** (§7.4).

### 2.3 Reading the Start State (REQ-MC-2.1) — existing routes only

The CLI calls route handlers in process (from the command-route tables, by domain and verb), with
the payload JSON the route takes, and keeps each returned JSON string verbatim for the Run header
(REQ-MC-2.2). Every call is read-only (`FetchOnly`, no transaction).

| Start State item | Route (domain / verb) | Payload | Fields used |
|---|---|---|---|
| Persons: name, birthdate | `Person / List` | none | `personName`, `birthdate` |
| Every active Investment Account with its latest snapshot on or before the date: tax treatment, owners, each line's Security, Benchmark, investment type, market value, reported cost basis; the account's contribution basis; each line's reported lots | `Holding / FetchAsOf` | `{ asOf }` | `accountName`, `taxTreatment`, `owners`, `snapshotDate`, `contributionBasis`; per line `securityName`, `dimensionValues` (the `Benchmark` and `InvestmentType` entries), `marketValue`, `reportedCostBasis`, `lots` (`acquiredDate`, `quantity`, `reportedCostBasis`) |
| Active accounts that have no snapshot (I-27) | `InvestmentAccount / List` | none | `accountName`, `activeBegin`, `activeEnd`, `taxTreatment` |
| Which ledger accounts are cash accounts and liabilities, active on the date | `Account / FetchAll` | `{ activeOnly: false }` | `code`, `name`, `accountTypeSt`, `subType`, `activeBegin`, `activeEnd`; cash = Asset with subtype Cash; liability = type Liability; active per REQ-AC-1.48 against the as-of date (the route's own `activeOnly` uses today, so it is not used) |
| Each cash account's and liability's balance | `Account / FetchBalances` | `{ codes, asOf }` | `netBalance` (normal-balance direction: held for cash, owed for a liability) |
| Each Property's use | `Property / List` | none | `propertyName`, `propertyUse`, `acquisitionDate`, `disposalDate` (owned on the date) |

**No new route is needed.** Balance Accounts are not read (REQ-MC-2.1).

The as-of date is the `run` argument, defaulting to the date of the CLI context's initiation
instant (`Calendar.dateFromInstant`, `Checks/check-clock.sh`). The Run's start instant is that same
instant.

### 2.4 Tests

| What | Where | Form |
|---|---|---|
| Core functions (every seam in §14), converters from contracts to core types, report writer on a stored-result value | `Tests/Tests.Isolated/MonteCarlo/` | 1 |
| The invented exemplar configuration and Start State builders | `Tests/Tests.Helpers/MonteCarlo/` (`household.exemplar.json` as an `EmbeddedResource`, so isolated tests touch no file system; `MonteCarloExemplar.fs` loads it and builds the invented Start State) | — |
| Results store (write and read back on the results test database) | `Tests/Tests.Integrated/MonteCarlo/` | 3 (test-owned transaction on the results database, rolled back) |
| Start State read from the SonOfLeo test fixture; a whole small Run through the CLI | `Tests/Tests.Integrated/MonteCarlo/` | 2 and 5 |

The traceability script scans every git-tracked `Tests/*.fs` and counts IDs only inside backtick test
names, so either project is seen. Integrated tests may not hard-wire a near-present date
(`check-hardwired-dates.sh`) and may not create database objects (`check-test-ddl.sh`): the results
test database is built by the migrations. A Run with N ≥ 1,000 is never needed by isolated tests:
the N floor is one `confirm` at Run validation, and every inner function takes N as an argument
(§14). The form-5 test uses a configuration with one candidate and a coarse grid (a few minutes).

---

## 3. Simulation core and numeric types

### 3.1 Numbers

- Amounts are `float` (IEEE double) with F# units of measure: `float<usd>` for nominal dollars of
  the simulated month, `float<usdToday>` for as-of dollars. Converting between them needs a
  cumulative-inflation factor (`float<usd/usdToday>`), so the compiler rejects mixing them. Zero
  run-time cost. This is the simulator's own Money type the Definitions file anticipates; Money,
  Quantity and Price are not touched.
- Rates and shares are plain `float`. Months are `[<Struct>] Month of int` (absolute,
  year × 12 + month − 1). Dates from the boundary (NodaTime `LocalDate`) are converted once.
- Conversion happens only in `MonteCarloConverters`: route `decimal`s become `float<usdToday>`
  (exactly representable in practice; stored raw anyway); results go to the database as
  `double precision`.
- Every transcendental function the core uses goes through `DeterministicMath` (§5.2) so results do
  not depend on the platform's math library. `sqrt`, `+ − × ÷` are IEEE-exact.

### 3.2 Run tables (immutable, built once per Run)

Built by the core from the validated configuration, Start State and rules data, before any Life:

- **Accounts:** index, kind, owner (primary/spouse), flags (named last employer plan, permits
  partial withdrawal, Roth IRA group per Person).
- **Holding slots:** for the brokerage, one slot per Start State line plus three new-money slots;
  for every other account, one slot per asset class. Each slot: account, asset class.
- **Schedules by month (as-of month to Horizon), configuration-only:** price-indexed Floor total in
  today's dollars and nominal Floor total, each split into rental-tagged and other, with the
  Retirement Date-relative lines kept as separate start/end masks; Lump Sums; Loan payment, interest
  and principal (each Loan's amortisation is fixed by its terms); rent; base salary; bonus month;
  grant grant/vest months; each Person's age in months; the age band; each Person's Social Security
  claim month; spouse income (sensitivity).
- **Per year:** depreciation by asset (straight line, 27.5 years, mid-month), payable fraction.
- **Per (Assumption Set, candidate):** the Funded Ratio annuity vectors (§3.9).

### 3.3 Future-derived tables (immutable, built once per Future)

For each Future (and each replay splice, §4.4), before its Lives run: cumulative inflation at the
start of each month, the stock index after each month, the running Peak and an at-Peak flag, the
CPI and wage index at each January 1, each year's COLA (twelve months to September, rounded to
0.1%, never below zero), and **every rules-data value projected for every year** (§7.2). All of
these are functions of the Future, the rules data and configuration only, identical for every Life
on that Future — computing them once is exact, and they are read-only. (This is not the previous
simulator's fault, which reused one Life's own figures in another.)

### 3.4 Life state (struct of arrays, mutable, one per worker)

`LifeState` is a class of preallocated arrays and scalars, one instance per task, reused for each
Life the task runs (§6):

- per holding slot: `value`, `costBasis`, and for brokerage slots a lot ring: one aggregated
  long-term fraction plus twelve monthly fractions (shares acquired in each of the last twelve
  months). Fractions of the slot's shares; a sale consumes them oldest first (REQ-MC-2.9). Lots
  older than twelve months merge into the long-term fraction (they are taxed alike), so a slot never
  needs more than thirteen;
- household cash;
- per Roth IRA group: contribution basis, conversions (year, remaining taxable amount); Roth
  employer plan basis;
- HSA unreimbursed total;
- grants outstanding (value at grant or as-of date, index at that month, vest month);
- working-life accumulators (I-6);
- the tax year (§3.5) and carried tax state: capital loss carryforward, suspended passive loss,
  Medicare MAGI by year (two years back), ACA income for the year, prior December 31 balance of each
  tax-deferred account, each account's withdrawals this year;
- the plan: planned withdrawal per tax-deferred-first month, tax instalment, credit share, months
  remaining, income still planned;
- bucket targets;
- outcome accumulators (REQ-MC-11.1).

A **snapshot** is the same state flattened into one `float[]` with a per-Run layout; restoring is one
array copy. Projection Lives write one snapshot per candidate into a preallocated
`float[candidates][lives][layout]` block.

### 3.5 Tax-year accumulators

Reset each January (and carried through the Retirement Date's year from working life): wages
(REQ-MC-7.10), tax-deferred distributions and conversions (with the additional-tax base),
Roth earnings withdrawn (taxable, additional-tax base), HSA non-qualified withdrawals, interest
(household and brokerage cash, bond income), qualified dividends, short- and long-term realised
gains, Social Security received per Person, spouse wages (sensitivity), rent, rental-tagged expenses
other than principal, rental loan interest, marketplace months and benchmark premium per covered
Person, Medicare premiums, HSA qualified payments, instalments paid, the plan's tax estimate and
credit estimate, the carried-in amount. The December settlement computes `TaxForYear` (federal,
state, NIIT, capital loss limit and carryforward, passive loss allowance and suspension, additional
taxes) and `AcaCredit.forYear` from these, subtracts the wages-alone tax in the Retirement Date's
year, and posts the true-up.

### 3.6 One month (REQ-MC-7.1)

**Before the Retirement Date** (Projection Life, and nothing else):
1. growth: each slot by its class's total return (in the brokerage the income yield is reinvested
   and added to basis, REQ-MC-7.4); household cash by the cash return;
2. salary contributions (pre-tax, Roth, match, other monthly contributions, HSA), the bonus in its
   month, vesting proceeds, each net and allowance-adjusted, bought at the account's target mix;
   the annual employer contribution in its paid month;
3. — (income before the Retirement Date is working life's);
4. outflows: Portfolio Lump Sums due;
5. sold from the brokerage least-gain first; any shortfall is earnings' (REQ-MC-3.14).

**From the Retirement Date** (Retirement Life):
1. growth; brokerage income split into yield (to household cash) and price return;
   - in the Retirement Date's month only: the Roth employer plan rollover, the bucket arrangement
     (§3.8), the first plan (§3.7);
   - in January: the year's plan;
2. the annual employer contribution if still owed, in its month;
3. income: rent, Social Security (payable or scheduled), spouse income (sensitivity), household cash
   interest;
4. required outflows: Floor Lines due, Lump Sums, healthcare premiums net of the plan's credit
   share, out-of-pocket, the instalment, the carried-in amount in January;
5. funding (§3.8, §9 of the spec): the HSA pays qualified costs from 65; household cash; the planned
   withdrawal part; the band's order within caps; REQ-MC-9.8's sources (I-23); otherwise bankrupt;
6. December: RMD top-up, refill if at Peak, tax settlement and true-up (funded as an outflow by the
   same order; the tax on those withdrawals carried to January);
then the month's Funded Ratio, Forced Equity Sale check, and in December the year-end record.

### 3.7 The annual plan

`AnnualPlan.make` takes the state at the plan's start and the deterministic path of the Assumption
Set under test: stock and bond monthly return (1 + G)^(1/12) − 1 (G geometric; for an arithmetic set
G = e^μ − 1 with μ from REQ-MC-5.3), inflation and cash as REQ-MC-5.3 converts them, the set's
yields; under parameter uncertainty the set's values, not the Future's draws. One iteration copies
the state to a scratch `LifeState`, runs the remaining months with the current (W, T, X), and reads
off the year's projected income to compute T′ (the year's tax less, in the Retirement Date's year,
the wages-alone tax), X′ (the credit on the projected ACA income) and W′ (I-10). Iteration per I-9.
The plan also records the income still planned per remaining month, which sets the cap room an
unplanned withdrawal may use (REQ-MC-9.2).

### 3.8 Funding, buckets, sales

- **Which account** is §9's (order by band; REQ-MC-9.13 among tax-deferred accounts).
- **Which asset class** is the bucket rule's (REQ-MC-10.4): the cash class first, then bonds, then
  stocks — or stocks first when the index is at its Peak. When the chosen account lacks that class,
  it sells what it holds and an equal value of the bucket's class is exchanged into stocks inside
  tax-deferred accounts (rule-of-55 plan first, then REQ-MC-9.13 order), as far as their holdings of
  that class allow.
- **A brokerage sale** chooses, within the class, the slot with the least unrealised gain per dollar
  of value; basis out is average cost × fraction sold; the holding period comes from the lot ring,
  oldest first; gains go to the tax year and to ACA income.
- **Arrangement** (Retirement Date month) and **refill** (December at Peak): targets are years ×
  the twelve months' Net Need × (1 + the withdrawal tax rate) (REQ-MC-10.1). Household cash and the
  brokerage's own bonds and cash count first; Roth bonds and cash are exchanged into stocks; the
  rest of each target is exchanged into place in the rule-of-55 plan, then the other tax-deferred
  accounts in REQ-MC-9.13 order; what they cannot hold is bought in the brokerage with stock sales,
  least gain first, within the ACA room (the arrangement's room is the cap less year-to-date
  income). A refill only raises cash and bonds.
- **Forced Equity Sale:** in each month after the Retirement Date, equity sold to fund outflows
  less equity bought that month (exchanges that leave equity unchanged excluded); a positive net
  while the Drawdown is deeper than the configured depth records (month, amount).

### 3.9 Funded Ratio in constant time per month

Every flow in the present value is "level in the Life this month × a deterministic schedule", so
PV(m) = Σ over flow categories of level(m) × A_cat(m), where A_cat(m) = Σ_{j>m} mask_cat(j) ×
shape_cat(j) × ((1 + g_cat) / (1 + d))^(j − m), computed once per (Assumption Set, candidate) by
backward recursion. Categories: price-indexed Floor, fixed nominal Floor (with Loans), Lump Sums,
rent (subtracted), each Person's healthcare (shape = age curve before 65, Medicare items after),
each Person's Social Security (subtracted; shape = payable fraction by year; a Person not yet
entitled has their PIA grown at expected inflation plus the real-wage differential to entitlement).
Monthly cost: a dozen multiplications.

### 3.10 Rescaling a Projection Life (REQ-MC-6.2)

`Rescale.forRetirement` takes a snapshot, the candidate, the tested pair (today's dollars) and the
policy. It classifies every slot and Roth part as available or locked (`Availability.classify`, the
same function the Projection Life records, the position check and the crossings use), converts the
pair by the Life's cumulative inflation to the candidate, and multiplies by the two factors (I-7).
Zero available funds: the amount enters the brokerage's new-money slots at its target mix, basis
equal to cost, lots acquired in the candidate month. Zero locked funds: it enters the primary
Person's employer plan at its target mix. The HSA is unchanged.

---

## 4. Future generators

### 4.1 One interface

```fsharp
type Future = { firstMonth: Month; months: int
                stockTotal: float[]; bondTotal: float[]; cash: float[]; inflation: float[]
                stockYield: float; bondYield: float }      // monthly income yields for the split
type IFutureGenerator =
    abstract Identity : string                             // recorded with the Run
    abstract Generate : futureSet: FutureSetId -> n: int -> months: int -> Future
```

Implementations: `LognormalGenerator(assumptionSet, correlationOverride, fatTails, parameterUncertainty)`
and `HistoricalReplayGenerator(history, startMonth, historicalSet)` (n ignored; one Future, as long as
history holds).

### 4.2 Monthly parameters (REQ-MC-5.3) — `ParameterConversion`

- Arithmetic A, volatility σ: s² = ln(1 + σ²/(1 + A)²), μ = ln(1 + A) − s²/2.
- Geometric G: start A₀ = G; repeat s² = ln(1 + σ²/(1 + Aₖ)²), Aₖ₊₁ = (1 + G)·e^{s²/2} − 1, until
  |Aₖ₊₁ − Aₖ| < 10⁻¹² and |s²ₖ₊₁ − s²ₖ| < 10⁻¹² (cap 1,000 iterations; it converges in a handful);
  μ = ln(1 + G).
- Monthly log mean μ/12, log variance s²/12.
- Inflation mean μπ = (1 + r)^(1/12) − 1; stationary deviation variance
  v = σ² / (12 + 2·Σ_{k=1..11} (12 − k)·φ^k); shock variance v(1 − φ²).
- Cash spread c = (1 + cash − r)^(1/12) − 1. Yields ÷ 12.
- Initial deviation d₀ = ((1 + π₀)^(1/12) − 1) − μπ, π₀ the configured inflation at the as-of date.

### 4.3 The lognormal path

Covariance of the monthly shocks (stock log, bond log, inflation) = D·R·D with
D = diag(√(s²_stock/12), √(s²_bond/12), √(v(1 − φ²))) and R the set's correlations with stock–bond
replaced by the scope's value. Cholesky factor L (§5.5). Month t:

```
z  = (z1, z2, z3) from the monthly stream          e = L·z
if fat tails: e = e · √((ν − 2) / W),  W = chi-square(ν) from the chi-square stream
stock_t = exp(μs/12 + e1) − 1      bond_t = exp(μb/12 + e2) − 1
d_t = φ·d_{t−1} + e3               inflation_t = μπ + d_t        cash_t = inflation_t + c
```

Parameter uncertainty: at the Future's start, two normals from the parameter stream give the stock
and bond expected annual returns (set value + sd × z, in the set's own convention), converted by
§4.2 for this Future; volatility is unchanged.

### 4.4 Historical replay

The CSV's rows from the start month: stock and bond total returns, bill return as cash, CPI change as
inflation; income split by the Historical set's yields (2.95% and 5.61% a year, ÷ 12). For a replay
Life the core builds a **splice**: the starting Projection Life's Future up to the candidate, history
after it; §3.3's tables are computed on the splice (index and Peak continuous, I-13; rules values
projected on the Life's actual inflation path).

---

## 5. Random numbers and distributions (REQ-MC-5.4, pinned)

### 5.1 Generator

**xoshiro256\*\*** (Blackman and Vigna, 2018), state initialised with four successive outputs of
**SplitMix64** from a 64-bit seed. `next()` as the reference C code: `result = rotl(s1 × 5, 7) × 9;
t = s1 << 17; s2 ^= s0; s3 ^= s1; s1 ^= s2; s0 ^= s3; s2 ^= t; s3 = rotl(s3, 45)`. Uniform in [0, 1):
`(next() >>> 11) × 2⁻⁵³`.

### 5.2 Deterministic math

`DeterministicMath.log` and `.exp` are line-for-line ports of fdlibm 5.3 `e_log.c` and `e_exp.c`
(only IEEE `+ − × ÷` and bit manipulation). `pow x y` = `exp(y × log x)` for non-integer y; integer
powers by repeated squaring. .NET does not contract `a × b + c` into fused multiply-add, so the
results are identical on every x64 and ARM64 machine. `sqrt` is `Math.Sqrt` (correctly rounded).

### 5.3 Normal

**Marsaglia polar**: u = 2U₁ − 1, v = 2U₂ − 1, s = u² + v²; reject and redraw both when s ≥ 1 or
s = 0; f = √(−2·log(s)/s); return u·f, and keep v·f as the stream's next normal. Both outputs are
used, in that order.

### 5.4 Gamma and chi-square

**Marsaglia–Tsang (2000)** for shape a ≥ 1 (ν > 2 makes a = ν/2 > 1): d = a − 1/3, c = 1/√(9d);
loop: x = normal (from the chi-square stream's own polar generator), t = 1 + c·x; if t ≤ 0 redraw;
v = t³; U uniform; accept d·v if U < 1 − 0.0331·x⁴, or if log U < x²/2 + d·(1 − v + log v).
Chi-square(ν) = 2 × Gamma(ν/2). Student-t vector: e·√((ν − 2)/W), one W per month for all three
series, which keeps the correlations.

### 5.5 Multivariate scaling

Cholesky–Banachiewicz on the 3×3 covariance. A pivot below −10⁻¹² × (largest diagonal) means the
matrix is not positive semidefinite: the Run fails before any Life, naming the set and the override
(REQ-MC-5.2). A pivot within ±10⁻¹² × diagonal is set to zero and its column below it to zero
(semidefinite, singular). The check runs at validation for every (set, correlation value) of the Run.

### 5.6 Seeds and disjoint sets (REQ-MC-5.6)

```
seed = (setCode <<< 60) ||| (streamCode <<< 52) ||| n        n < 2⁵²
setCode: training 1, validation 2, test 3       streamCode: monthly 1, chi-square 2, parameter 3
```

The map from (set, stream, n) to seed is injective, so no seed is in two sets. A seed depends on the
set and n alone (I-15).

### 5.7 Identity

`GeneratorIdentity = "xoshiro256starstar+splitmix64/polar-pair/marsaglia-tsang/fdlibm53/seedv1"`, a
constant in the core, part of the code version (§13). Changing any piece changes the string and
raises the model version's major number (the Futures change).

---

## 6. Parallelism and determinism (REQ-MC-6.3, 6.4)

- **Unit of parallel work:** a task — one (scope, candidate, search kind) scan of the grid — plus
  the measurement, replay and check tasks of §11. Within a task, Lives run one after another in
  ascending n; the task owns its `LifeState` and scratch plan state. Projection Lives run in parallel
  over n, each writing its own slots of the snapshot block.
- **Shared data is immutable:** run tables, Future arrays and Future-derived tables, snapshots once
  written. No locks, no caches written during simulation, no static mutable state.
- **Results are written to preallocated slots** indexed by (task, grid point) or n. All reductions
  (counts, shares, percentiles, sums) run afterwards, single-threaded, in index order, so
  floating-point sums are the same on any number of threads.
- **Early termination** (§11.4) depends only on the counts of Lives 1..k in a fixed order, so a
  point's pass/fail, and even how many Lives it evaluated, are the same however tasks are scheduled.
- **Order of work:** one Futures group at a time (the Futures and Projection Lives of an (Assumption
  Set, correlation, switch, rules) combination, validation and test sets), its tasks queued
  longest-first to `Parallel.ForEach` with the machine's processor count. Memory stays near 1–2 GB.
- The first correlation's groups run before the second's, so each set's Projected Split and replay
  starting Lives (which come from the first) exist before they are needed.

---

## 7. Rules data, Assumption Sets and market history as files

### 7.1 Where

Embedded resources of the core project, exposed as raw text with their versions; parsing is in the
bridge converters (contracts → core types):

- `RulesData/rules-2027.1.json`, derived from `Specs/Data/MonteCarloRules.md`;
- `AssumptionSets/assumption-sets-2026-09-30.1.json`, from `Specs/Data/MonteCarloAssumptionSets.md`;
- `Specs/Data/MarketHistory.csv`, linked as is (one copy in the repository), with
  `MarketHistory/market-history.version.json` = `{ "version": "2023-06.1", "csvSha256": "…" }`.

An alternate rules set (REQ-MC-4.5) is a file of the same schema supplied by `--alternate-rules
<path>` (repeatable).

### 7.2 Rules data schema

```json
{ "version": "2027.1",
  "derivedFrom": { "file": "Specs/Data/MonteCarloRules.md", "sha256": "…" },
  "rows": [
    { "id": "federal.ordinaryBracket.mfj.22",
      "values": { "2026": 100800, "2027": 104050 },
      "projection": { "rule": "Chained", "rounding": { "mode": "Down", "to": 50 } },
      "source": "Rev. Proc. 2025-32 §4.01; Rev. Proc. 2026-35 §3.01",
      "checked": true } ],
  "tables": { "uniformLifetime": {…}, "rmdAge": […], "fullRetirementAge": […], "ageCurve": {…},
              "awi": {…}, "wageBase": {…}, "payableFraction": […], "applicablePercentage": {…},
              "povertyGuidelines": {…}, "irmaa": {…}, "states": { "NC": {…} } } }
```

- `rule` is one of `CPI`, `Chained`, `Wage`, `Frozen`, `Scheduled` (with the value after the last
  scheduled year), `Trend` (naming the configured trend), or a named row method: `ColaSeptToSept`,
  `BendPointsFromAwi`, `WageBaseFromAwi`, `IrmaaMfjFromSingle`, `IrmaaSurchargeMultiple`
  (REQ-MC-4.3's rows that state their own method).
- `rounding.mode` is `Down`, `Nearest` or `NearestHalfUp`, `to` a dollar step (0.01 for "to the
  cent", 0.10 for Medicare premiums).
- **Projection (REQ-MC-4.2, 4.3):** for a year Y after the last set year L, value(Y) =
  round(value(L) × F), F = the growth of the rule's index over the Y − L years ending January 1 of
  Y. The CPI factor over that period is the Life's index ratio, with any part before the as-of
  month at the configured as-of inflation, (1 + π₀)^(months/12); Chained divides by
  (1 + gap)^t, Wage multiplies by (1 + differential)^t, Trend by (1 + trend)^t, t = Y − L. Rounded
  once. Computed per Future for every year (§3.3) by `RulesProjection.valueFor`, a pure function.
- **"Not checked" rows** carry `"checked": false` and the Conventions note; the report names them
  (REQ-MC-14.8). In version 2027.1: the deferral and catch-up rounding, the Roth catch-up threshold
  rounding, and the applicable-percentage linear interpolation (1.36B-3(g)).
- **Version check:** the loader refuses a file whose `version` is absent; the version string is
  stored with the Run (REQ-MC-4.4).

### 7.3 Assumption Sets schema

Each set: `name`, `source`, `asOf`, and for stocks and bonds `{ "return": {"value", "convention":
"Geometric"|"Arithmetic"}, "volatility", "incomeYield" }`, cash `return`, inflation `rate`,
`volatility`, `persistence`, and `correlations` (stock–bond, stock–inflation, bond–inflation).
Every numeric leaf is `{ "value": 1.11, "filledFrom": "…" }` with `filledFrom` absent for a published
value; the report names every filled value (REQ-MC-14.8). The set's own stock–bond correlation is
reported, not used (REQ-MC-5.8).

### 7.4 Keeping the files honest

`Checks/check-montecarlo-data.sh` fails when the SHA-256 of `MonteCarloRules.md`,
`MonteCarloAssumptionSets.md` or `MarketHistory.csv` differs from the hash recorded in its derived
file, or when the version strings differ from the Markdown headers. So a change to a data document
cannot land without re-deriving the machine-readable file. At run time the CSV's hash is checked
against its version file before the version is recorded.

---

## 8. Household configuration, the exemplar, and the Start State for tests

### 8.1 Format

One JSON file, read from the path given by `--household <path>` or the environment variable
`SONOFLEO_MC_HOUSEHOLD` (REQ-MC-3.23; never logged except as "read from the given path"). Shape (all
amounts that the spec gives "in today's dollars" carry the suffix `Today`):

```json
{ "formatVersion": 1,
  "persons": { "primary": "<Person name>", "spouse": "<Person name>" },
  "horizonAge": 95, "state": "NC",
  "accounts": [ { "account": "<Investment Account name>",
                  "kind": "Brokerage|EmployerPlan|Ira|RothIra|RothEmployerPlan|Hsa",
                  "targetMix": { "stocks": 0.9, "bonds": 0.1, "cash": 0 },
                  "monthlyContribution": { "amountToday": 500, "indexation": "ConsumerPrices|FixedNominal" },
                  "lumpContributions": [ { "month": "YYYY-MM", "amount": 6000 } ],
                  "hsaContribution": { "mode": "LimitLessEmployer", "employerAnnualToday": 1000 } } ],
  "assetClassMapping": { "byBenchmark": { "<value>": "Stocks|Bonds|Cash" },
                         "byInvestmentType": { "<value>": "Stocks|Bonds|Cash" } },
  "ledger": { "householdCash": ["<code>"], "excludedCash": ["<code>"],
              "settledLiabilities": ["<code>"], "excludedLiabilities": ["<code>"] },
  "employment": {
    "baseSalary": { "annual": 0, "effective": "YYYY-MM-DD", "annualRaise": 0.03 },
    "serviceStart": "YYYY-MM-DD", "takeHomeRate": 0.6, "spendingAllowanceToday": 0,
    "employerPlan": { "account": "<name>", "rothAccount": "<name>",
                      "permitsPartialWithdrawalsAfterSeparation": true,
                      "pretaxDeferralPercent": 0.1, "rothDeferralPercent": 0, "bonusDeferralPercent": 0,
                      "match": [ { "deferralAtLeast": 0.06, "employerPercent": 0.05 } ],
                      "annualEmployerContribution": { "payCap": 0, "paidMonth": 3,
                        "bands": [ { "agePlusServiceAtLeast": 0, "percent": 0.03 } ] } },
    "bonus": { "percentOfPriorYearBase": 0.1, "paidMonth": 3 },
    "grants": { "outstanding": [ { "grantDate": "…", "valueOnAsOf": 0, "vestingDate": "…" } ],
                "annual": { "valueNominal": 0, "monthDay": "03-15", "vestYears": 3 } } },
  "spouseIncome": { "monthlyToday": 0, "indexation": "ConsumerPrices", "end": "YYYY-MM" },
  "floor": [ { "name": "…", "monthlyToday": 0, "indexation": "ConsumerPrices|FixedNominal",
               "start": "RetirementDate|YYYY-MM", "end": "None|RetirementDate|YYYY-MM",
               "rentalExpenseOf": "<Property name>" } ],
  "lumpSums": [ { "name": "…", "amountToday": 0, "month": "YYYY-MM", "funding": "Earnings|Portfolio" } ],
  "loans": [ { "name": "…", "balance": 0, "annualRate": 0.05, "monthlyPayment": 0,
               "nextPaymentMonth": "YYYY-MM", "financesRental": "<Property name>",
               "ledgerLiability": "<code>" } ],
  "loanBalanceTolerance": 50,
  "rental": { "property": "<Property name>", "rent": [ { "from": "YYYY-MM", "monthly": 0 } ],
              "depreciationAssets": [ { "name": "…", "basis": 0, "placedInService": "YYYY-MM" } ] },
  "socialSecurity": {
    "primary": { "earningsRecord": { "YYYY": 0 }, "futureEarnings": "WageBase",
                 "claimingAge": { "years": 67, "months": 0 } },
    "spouse":  { "earningsRecord": { }, "claimingAge": { "years": 67, "months": 0 } } },
  "carriedFromWorkingLife": { "suspendedRentalLosses": 0, "capitalLossCarryforward": 0,
                              "hsaUnreimbursedExpenses": 0 },
  "healthcare": { "benchmarkPremiumAge21Today": 0, "hsaCoverage": "SelfOnly|Family",
                  "outOfPocketPerPersonYearToday": 0, "supplementalPerPersonMonthlyToday": 0,
                  "acaTaxHouseholdByYear": { "YYYY": 2 } },
  "policy": { "name": "baseline", "cashBucketYears": 1, "bondBucketYears": 4,
              "acaCapMargin": 0, "bracketFillTopRate": 0.12,
              "rothConversions": false, "rollRothEmployerPlanAtRetirement": true },
  "test": { "maxFailureRate": 0.10, "minStressFreeShare": 0.75,
            "correlations": [ -0.3, 0.3 ], "decidingAssumptionSet": "Vanguard",
            "assumptionSets": [ "Vanguard", "J.P. Morgan", "BlackRock", "Historical" ],
            "searchStart": "YYYY-MM", "searchEnd": "YYYY-MM",
            "gridStep": 25000, "gridCeiling": 5000000, "lives": 1000,
            "replays": { "startMonths": [ "1966-01" ], "minimumWindowYears": 30 },
            "realDiscountRate": 0.02, "withdrawalTaxRate": 0.15,
            "drawdownDepth": 0.2, "fundedRatioMinimum": 1.0,
            "fatTails": false, "degreesOfFreedom": 5,
            "parameterUncertaintySd": { "stocks": 0.015, "bonds": 0.005 } },
  "economy": { "inflationAtAsOf": 0.027, "chainedCpiGap": 0.002,
               "medicalTrendOverCpi": 0.045, "realWageDifferential": null } }
```

The values shown are placeholders for shape. Optional items and their defaults are those the spec
gives (bonus deferral 0, vest years 3, carried items 0, chained gap 0.2 points, degrees of freedom
5, medical trend = Part B's, search start = the first of the month on or after the 55th birthday,
tax household = the two Persons, real-wage differential = the rules data's). An option set to `null`
takes its default.

### 8.2 Strict reading (REQ-MC-3.1)

The converter walks the JSON document against the contract records by reflection before
deserialising: every property must name a field of its record (else "unrecognised item", with its
JSON path), every non-option field must be present (else "missing item", with its path). Then
`Json.fromJson` deserialises (the shared options are not changed). Then each value is validated and
turned into core types (`HouseholdConfig.create`, returning every error named); with the Start State
it checks REQ-MC-2.4 to 2.8, 3.2, 3.17, the state carried by the rules data (REQ-MC-7.7), I-14,
I-18, I-28, N ≥ 1,000, positive semidefinite correlations. All before any Life.

### 8.3 The exemplar (`Tests/Tests.Helpers/MonteCarlo/household.exemplar.json`)

An invented household, every name, date and figure made up, that exercises every part of §3:

- **Persons** "Avery Example" (primary) and "Jordan Example" (spouse, three years younger, so the
  spouse is under 59½ for the primary's first bands); horizon age 95; state NC.
- **Accounts:** a brokerage made of two taxable accounts (one line with reported lots, one without;
  one line mapped by Benchmark, one by investment type, a money-market line as cash, a bond fund);
  the primary's current employer plan with a Roth employer plan part, permitting partial withdrawals
  after separation (rule of 55); the primary's rollover IRA from an earlier employer; the spouse's
  IRA; the primary's Roth IRA with a contribution basis; the spouse's Roth IRA without one (so the
  report's REQ-MC-2.7 line appears); an HSA, family coverage, contribution given as limit less an
  employer amount.
- **Ledger:** two household cash accounts, one excluded cash account (rental operating cash), a
  credit card settled at the start, a primary-residence mortgage and a rental mortgage named by
  Loans (one with a ledger liability inside the tolerance), one excluded liability.
- **Working life:** base salary with a raise, pre-tax and Roth deferrals, a match schedule, the
  annual employer contribution with age-plus-service bands and a pay cap, a bonus with a deferral,
  two outstanding grants and annual grants vesting after three years, a take-home rate and spending
  allowance.
- **Floor:** price-indexed lines, a fixed-nominal line, a line ending at a date, rental-tagged
  expenses; Lump Sums of both fundings (one before and one after the search range).
- **Rental:** rent schedule with a step, two depreciation assets (one fully depreciated before the
  search), suspended losses carried in.
- **Social Security:** earnings records for both (the spouse's shorter), claiming at 67 and 70.
- **Spouse income** for the sensitivity; **policy and test parameters** at the spec's defaults where
  it has them; a search range of 84 months from the 55th birthday.

The CLI form-5 test copies it in memory, aligns names and the as-of date with the SonOfLeo test
fixture, narrows the search to one candidate and the grid to a few points, and writes it to a
temporary file.

### 8.4 The Start State for tests

The core takes `StartState` (core types): as-of date; Persons (name, birthdate); investment accounts
(name, tax treatment, owners, contribution basis option, lines: Security name, Benchmark option,
investment type option, market value, reported cost basis option, lots); cash accounts and
liabilities (code, name, balance); Properties (name, use, owned). Tests build it directly through
`MonteCarloExemplar.startState` (invented, matching the exemplar). The CLI builds the same type from
the routes' JSON with `` convert [StartStateRouteReads] to [StartState] `` (a pure converter, tested
isolated on invented contract records). The stored form (REQ-MC-2.2) is the routes' JSON as read, so
`rerun` re-converts exactly what the original Run converted.

---

## 9. Results database

### 9.1 Database and connection

A separate Postgres database per environment (`sonofleo_montecarlo_dev`, `_test`, `_prod`), schema
`montecarlo`, created by `DbMigration/MonteCarloScripts/`. Connection from the environment variable
named by `SimulationResultsConnectionStringEnvVar` (REQ-MC-13.1, waived: enforced by this
configuration). Every table hangs off `run` with `on delete cascade`, so results can be truncated
and regenerated (REQ-MC-13.5).

### 9.2 Tables

| Table (alias) | Key | Columns |
|---|---|---|
| `run` (`mcr`) | `run_id` uuid | `started_at` timestamptz, `completed_at`, `status` (`Running`, `Completed`, `Failed`), `failure_message`, `as_of_date` date, `start_state` jsonb (the routes' JSON as read), `household_config` jsonb (as read, verbatim), `rules_data_version` text, `alternate_rules_versions` text[], `assumption_sets` jsonb (every value used), `market_history_version` text, `future_sets` jsonb (names and N), `policy` jsonb (name, version, parameters), `code_version` text, `model_major` int, `model_minor` int |
| `run_scope` (`mcs`) | `scope_id` | `run_id`, `kind` (`Main`, `ScheduledSocialSecurity`, `SpouseIncome`, `AlternateRules`, `ParameterUncertainty`), `rules_version`, `assumption_set`, `correlation`, `correlation_ordinal` |
| `projection_life` (`mcpl`) | (`scope_id`, `future_set`, `n`) | `available_today` float8[], `countable_today` float8[], `cumulative_inflation` float8[] — one element per candidate (REQ-MC-11.1); kept for scopes with their own Projection Lives |
| `projected_split` (`mcps`) | (`run_id`, `kind`, `assumption_set`, `candidate`) | `available_today`, `locked_today`, `median_n` |
| `grid_point` (`mcgp`) | (`scope_id`, `candidate`, `search`, `amount_today`) | `passed`, `decided_by` (`Replay`, `Counts`, `Full`), `lives_evaluated`, `bankrupt_count`, `stress_free_count` |
| `requirement` (`mcrq`) | (`run_id`, `kind`, `assumption_set`, `candidate`, `search`) | `amount_today` (null when unreachable), `least_passing_by_correlation` float8[2] |
| `requirement_measure` (`mcrm`) | (`requirement` key, `correlation`, `future_set`) | `bankrupt_share`, `bankrupt_se`, `stress_free_share`, `stress_free_se`, `median_years_short`, `test_failing` |
| `replay_result` (`mcrr`) | (`run_id`, `kind`, `assumption_set`, `candidate`, `search`, `amount_today`, `start_month`) | `passed`, `bankrupt_month`, `years_short`, `window_months`, `funded_ratio_at_end` (only for the Requirement amounts and the present-position test) |
| `retirement_life` (`mcrl`) | `retirement_life_id` | `run_id`, `purpose` (`TotalRequirementChart`, `ApproximationCheck`), `scope_id`, `future_set`, `n`, `candidate`, `available_today`, `locked_today`, `bankrupt`, `bankrupt_month`, `years_short`, `lowest_funded_ratio`, `lowest_funded_ratio_month`, `stress_free`, `forced_equity_sales` jsonb, `year_end_portfolio`, `year_end_countable`, `year_end_cumulative_inflation`, `year_taxes`, `year_healthcare`, `year_credit` (float8[]) |
| `present_position` (`mcpp`) | (`run_id`, `assumption_set`, `correlation`, `future_set`) | `bankrupt_share`, `stress_free_share`, `replays_passed`, `passed` |
| `position_check` (`mcpc`) | (`run_id`, `candidate`) | `available_today`, `countable_today`, `meets` |
| `household_path` (`mchp`) | (`run_id`, `candidate`) | `share_crossed` |

Aliases are new and unique across the codebase (SrcDeveloper table). Amounts are `double precision`,
nominal where named so and `_today` where deflated.

### 9.3 Volume and what is kept

Per Run, with the §12 configuration: `grid_point` ≈ 16 scopes × 84 × 2 × 200 ≈ 540,000 rows
(≈ 45 MB), `projection_life` ≈ 24,000 rows (≈ 50 MB), `retirement_life` ≈ 1,250 rows, the rest
small. Per-Life records are kept for the REQ-MC-14.5 chart's Lives (1,000) and the REQ-MC-12.13
Lives (3 per candidate). Everything else the report shows is an aggregate computed from in-memory
records before they are dropped (I-32). A `--keep-lives` switch persists the full per-Life record of
every measurement Life for diagnosis (tens of millions of rows; off by default).

Bulk writes use the existing data access layer: rows are sent in chunks of 5,000 as one `Jsonb`
parameter and inserted with `jsonb_to_recordset` (doubles serialise shortest-round-trip, so values
are exact). No new data-access function is needed for this.

### 9.4 Writing a Run

The header row is written with status `Running` before any Life; results are written when the
computation is complete, in one transaction; the header is then marked `Completed` (or `Failed` with
the error's message). Re-running a stored Run (`rerun <runId>`) reads the stored inputs, re-converts
them and writes a new Run; under the same model and code version its results are identical
(REQ-MC-13.4).

---

## 10. The report

One self-contained HTML file, written by `MonteCarloReportWriter` from the stored Run (read back
through the results store), into the directory given by `--report-dir` (the CLI refuses a directory
inside the repository's working tree). It reuses `HtmlComponents` and `BaseCssDeclarations`; charts
are inline SVG with no script. All amounts in today's dollars (deflated by each Life's own
inflation where a Life's figure).

| Spec | Section of the report |
|---|---|
| REQ-MC-14.2 | **The curve.** Line chart over candidates: Available and Total Requirement (deciding set; gaps where unreachable) and the test set Projection Lives' available funds and countable wealth at the 10th–90th percentiles as bands. |
| REQ-MC-14.3 | **The household's path.** Step chart of the share crossed by each candidate; the candidates by which a quarter, half and three quarters have crossed. |
| REQ-MC-14.4 | **Where the household stands.** The position check's earliest candidate met; the present-position test (REQ-MC-12.10) pass or fail by set and correlation, validation and test. |
| REQ-MC-14.1 | **Requirements by candidate.** One table per Assumption Set (deciding set first): Available and Total Requirement or "unreachable", the Projected Split, and at each Requirement under each correlation: bankruptcy share ± SE, Stress-free share, median Years Short, each replay's result, validation and test figures, test failures flagged. Failing amounts above a passing one listed per correlation. Sensitivities' Requirements beside the deciding set's. The Start State's Portfolio by tax treatment. Long tables in `<details>`. |
| REQ-MC-12.13 | **Checking the approximation.** Per candidate, the 10th, 50th, 90th percentile Lives: bankrupt (Years Short), Stress-free, meets the Requirement; disagreements highlighted. |
| REQ-MC-14.5 | **One retirement.** Fan chart of countable wealth at each year end (10th–90th percentiles, bankrupt Lives at zero from bankruptcy), for the candidate by which half have crossed, or the stated fallback. |
| REQ-MC-14.7 | **Everything the Run used.** Every configuration value, threshold, Assumption Set value, the rules data and market history versions, policy and parameters, code and model version. |
| REQ-MC-14.8 | **What was filled or assumed.** Start State gaps (REQ-MC-2.7; I-27), every filled Assumption Set value, every "not checked" rules row. |

Percentiles of values use PERCENTILE.INC (REQ-MC-14.6): for sorted x₁..x_N and p in [0, 1],
h = (N − 1)p, result = x_⌊h⌋₊₁ + (h − ⌊h⌋)(x_⌊h⌋₊₂ − x_⌊h⌋₊₁).

---

## 11. The FI test orchestration

### 11.1 Scopes

- **Main:** each Assumption Set A × correlation c ∈ (c₁, c₂).
- **Sensitivities** (deciding set D, both correlations each): scheduled Social Security and spouse
  income (reusing Main(D, c)'s Futures and Projection Lives, I-33); each alternate rules set (own
  Projection Lives, same Futures); parameter uncertainty (own Futures and Projection Lives).

### 11.2 Steps

1. **Validate** everything (§8.2). Build run tables.
2. **For each Futures group, first correlation first:** generate N validation and N test Futures
   (as-of month to Horizon) and their derived tables; run the Projection Lives (as-of month to the
   search end), storing snapshots and the per-candidate available funds, countable wealth and
   cumulative inflation (REQ-MC-6.1, 11.1).
3. **Projected Split** (REQ-MC-12.3) per (kind, A, candidate) from the first correlation's
   validation Projection Lives: the median Life by countable wealth in today's dollars (rank
   ⌈N/2⌉, ties by n); its available and locked funds. That Life is also the replays' starting Life.
4. **Grid:** gₖ = k × step, k = 0..⌊ceiling/step⌋, in today's dollars. Available search pairs
   (g, L*); Total search pairs g × (A*, L*)/(A* + L*) (I-4).
5. **Scan every task** (§11.3); the scope's least passing amount Lᶜ and failing-above-passing list.
6. **Requirement** = max(L^c₁, L^c₂); unreachable when either is none (REQ-MC-12.4).
7. **Measure** each Requirement in full on validation and test sets under both correlations; replays
   at the Requirement; test failures by the two-standard-error rule (REQ-MC-12.6).
8. **Household path** (REQ-MC-12.8): deciding set, first correlation, test Projection Lives; each
   Life crosses at the first candidate whose Requirement its available funds and countable wealth
   (today's dollars) both meet; shares by candidate.
9. **Position check** (REQ-MC-12.9): Start State holdings, no growth, each candidate as the
   Retirement Date (`Availability.classify` with ages at the candidate).
10. **Present position** (REQ-MC-12.10), when the first of the month after the as-of date is a
    candidate: every Main scope, validation and test, Lives from their own state unrescaled, full N;
    replays from the median Life's own state.
11. **Approximation check** (REQ-MC-12.13): deciding set, first correlation, test set; 10th, 50th,
    90th percentile Lives by countable wealth at each candidate, retired unrescaled on their own
    Future.
12. **Chart Lives** (REQ-MC-14.5): the test-set measurement Lives of step 7 at the chosen
    candidate's Total Requirement, first correlation — already simulated; their records are kept.
13. Persist, then render the report from the stored Run.

### 11.3 Scanning one task (exact)

```
for each grid amount g (any order; descending is used):
    replays ← cached result for (kind, A, candidate, search, g), else simulate every qualifying replay
    if any replay fails: point fails (decided by Replay, 0 Lives)
    else
        bankrupt ← 0; stressFree ← 0
        for n in 1..N:
            outcome ← RetirementLife(scope, n, candidate, pair(g))
            update counts
            remaining ← N − n
            if bankrupt > maxB                                   → fail (Counts)
            if stressFree + remaining < minSF                    → fail (Counts)
            if bankrupt + remaining ≤ maxB and stressFree ≥ minSF → pass (Counts)
        (falls through only at n = N: pass iff bankrupt ≤ maxB and stressFree ≥ minSF)
L ← least g such that every g′ ≥ g passed (none if the ceiling failed)
failingAbovePassing ← { g failed : some g′ < g passed }
```

Every rule is a consequence of the final counts, so the answer is the one full evaluation would
give.

### 11.4 Exact speedups

1. **Replays first.** A point with a failing replay fails without any Monte Carlo Life.
2. **Count-based early decision** (§11.3). Failing points stop as soon as they are certain;
   passing points can stop at most ⌊maxFailure × N⌋ Lives early.
3. **Bankrupt Lives stop** (spec).
4. **Replay results shared** across the two correlations (I-17). (Each sensitivity computes its
   own replays: its rules change the replay Life.)
5. **Shared Futures and Projection Lives** for the scheduled-Social-Security and spouse-income
   sensitivities.
6. **Future-level precomputation** (§3.3): indices, Peaks, COLAs and every projected rules value
   once per Future instead of once per Life.
7. **Constant-time Funded Ratio** (§3.9).
8. **One search when the Split's locked funds are zero** (I-4).

Not used, because they would change answers: bisection (assumes monotone passing), a warm-started
plan (changes the fixed point reached), fewer Lives at early grid points.

---

## 12. Run-time estimate

### 12.1 Per-Life cost

A throwaway prototype (`/tmp`, not committed) ran a Retirement Life of 480 months with 14 holding
slots, least-gain sale selection, a December tax function with brackets, Social Security taxation,
NIIT, state and ACA credit, a constant-time Funded Ratio, and an annual plan of k projection
iterations, in F# on .NET 10, Release. Measured on the build container (4 cores):

| Plan iterations | Single-thread ms per 40-year Life |
|---|---|
| 1 | 0.11 |
| 5 | 0.27 |
| 10 | 0.44 |

The real Life does more per month (buckets, mirrored exchanges, Roth ordering, RMDs per account,
two Persons' healthcare and Social Security, lots) and per plan iteration. **Assumed: 1.0 core-ms per
40-year Life** (3.7× the prototype at 5 iterations), with a plausible range 0.6–2.0 ms.

### 12.2 Assumed configuration

84 candidates (seven years monthly), N = 1,000, four Assumption Sets, two correlations, grid step
$25,000, ceiling $5,000,000; sensitivities: scheduled Social Security, spouse income, one alternate
rules set, parameter uncertainty (each under both correlations); average Available Requirement
$1.2 M and Total $2.5 M; horizon age 95 (Retirement Lives average 36.5 years, factor 0.91);
points below a Requirement cost a quarter of a full point on average (most fail on a replay or
within a few hundred Lives).

### 12.3 Arithmetic

Per (scope, candidate), in units of N full Lives:
- above the Requirements (all pass, ≈ 8% saved by early decision): (5.0 − 1.2)/0.025 + (5.0 − 2.5)/0.025
  = 152 + 100 = 252 → 232;
- below: (48 + 100) × 0.25 = 37;
- full measurement at the Requirements (validation and test, two searches): 4;
- total ≈ 273.

Lives ≈ 16 scopes × 84 × 273 × 1,000 ≈ 367 M, × 0.91 ≈ 334 M forty-year equivalents. At 1.0 core-ms:
334,000 core-seconds = 93 core-hours. Futures, Projection Lives, database writes and the report add
under ten minutes.

**One line: about 11.5 hours on 8 cores at the assumed configuration (range 7–23 h for 0.6–2.0 ms per
Life), half of it the sensitivities; about 7.5 hours if the ceiling is 1.5× the expected Total
Requirement ($3.75 M).** Simultaneous multithreading, if the desktop has it, may take 15–25% off.

The CLI's `estimate` command runs the deciding set's first-correlation scans for one candidate after
building its Projection Lives, times them, and prints the projected duration of the full Run, so the
configuration can be checked before an overnight run.

### 12.4 Verdict

The exact speedups of §11.4 are already counted. At the assumed configuration the Run is over the
10-hour target; whether to narrow the grid's ceiling, coarsen its step, run some sensitivities on
alternate weeks or split the ceiling by search is **ESCALATION E-1**, Dan's call.

---

## 13. Model version and code version (REQ-MC-13.2, 13.3)

- **Model version:** `ModelVersion.current = { major = 1; minor = 0 }`, a constant in the core's
  `ModelVersion.fs`, beside `PolicyId = { name = "baseline"; version = 1 }` and
  `GeneratorIdentity` (§5.7). Raising the major number when a change alters what a Life does is the
  people's judgment (REQ-MC-13.3, unenforceable). A change to `GeneratorIdentity`, the rules-projection
  arithmetic or any month rule is a major change; a report or storage change is minor.
- **Code version:** the core assembly's `AssemblyInformationalVersion`, which the .NET SDK stamps with
  the git commit (`1.0.0+<sha>`), followed by `; generator=<GeneratorIdentity>`. The CLI records it
  in the Run header and prints it in the report. A build from a working tree with uncommitted changes
  is marked by an MSBuild property (`SourceRevisionId` suffixed `-dirty` when `git status
  --porcelain` is non-empty).
- Results are compared only within a major model version; the report prints both numbers.

---

## 14. Testable seams, by spec area

Every function below is pure (inputs in, value out, no I/O, no clock), so a test can call it on
plain invented inputs. Names are indicative; the implementing agent may refine them.

| Spec area | Seam |
|---|---|
| §2 Start State, 2.4–2.9 | `` convert [StartStateRouteReads] to [StartState] ``; `StartState.create` (each REQ-MC-2.x failure named); `AssetClassMapping.classify`; `BrokerageSale.sell` (average cost, FIFO period, least-gain order) |
| §3 configuration, 3.1 | `MonteCarloConverters.readHouseholdConfig` (unknown and missing items named); `HouseholdConfig.create` |
| §3 working life, 3.4–3.12 | `WorkingLife.step` (one pre-retirement month on a `LifeState`); `Deferrals.forMonth` (limit, order, match, Roth catch-up); `AnnualEmployerContribution.forYear`; `Grants.vest`; `Proceeds.netAfterAllowance` |
| §3 Floor, Loans, rent | `Schedules.floorByMonth`; `Loan.amortisation`; `Schedules.rentByMonth` |
| §4 rules data | `RulesProjection.valueFor rules row year cpiPath`; each named row method |
| §5 Futures | `ParameterConversion.monthly` (5.3 golden value); `ParameterConversion.inflationShockVariance`; `Cholesky.factor` (PSD failure); `LognormalGenerator.Generate`; `HistoricalReplayGenerator.Generate`; `Rng.seed`, `Rng.next`, `Normal.next`, `Gamma.next`, `StudentT.scale` (golden values) |
| §6 a Life | `Life.runProjection`; `Availability.classify`; `Rescale.forRetirement`; `Life.runRetirement` returning the REQ-MC-11.1 record |
| §7 one month, taxes | `RetirementMonth.step`; `TaxForYear.compute` (federal, NIIT, capital loss, additional taxes); `StateTax.forYear`; `SocialSecurityTaxation.taxable`; `Depreciation.forYear`; `PassiveLoss.apply`; `WagesAloneTax.compute` |
| §7 Social Security | `SocialSecurity.primaryInsuranceAmount`; `SocialSecurity.firstBenefitMonth`; `SocialSecurity.monthlyBenefit` (reductions, credits, spousal, COLA, payable fraction) |
| §8 healthcare | `AcaCredit.forYear`; `Marketplace.premiumForMonth`; `Medicare.premiumsForMonth` (IRMAA tier, rounding); `Hsa.qualifiedPayment` |
| §9 policy | `AnnualPlan.make` (convergence, failure after 100); `Funding.fundMonth` (each band's order, caps, REQ-MC-9.8, bankruptcy); `Rmd.minimumFor`; `RothWithdrawal.split` |
| §10 buckets | `Buckets.targets`; `Buckets.arrange`; `Buckets.refill`; `Buckets.assetClassToReduce`; `ForcedEquitySale.check` |
| §1 Funded Ratio | `FundedRatio.annuityVectors`; `FundedRatio.compute` |
| §11 outcomes | the `Life.runRetirement` record; `YearsShort.compute` |
| §12 the test | `PassRule.decide` (counts, early decision); `GridSearch.requirement amounts passOracle` → (least amount, failing above passing); `Requirement.combine` (larger of two, unreachable); `PercentileLife.rank`; `ProjectedSplit.compute`; `Replay.window` and `Replay.passes`; `HouseholdPath.crossings`; `PositionCheck.compute`; `TestShare.failing` (two standard errors) |
| §12 orchestration | `FiTest.run inputs lifeRunner`: the orchestration takes the Retirement Life function as an argument, so tests can drive it with a stub whose outcomes are chosen per (n, candidate, amount) and N small |
| §13 | `ModelVersion.current`, `GeneratorIdentity`; the results store's round trip (integrated) |
| §14 | `Percentile.inclusive`; `MonteCarloReportWriter.write` on a stored-Run value |

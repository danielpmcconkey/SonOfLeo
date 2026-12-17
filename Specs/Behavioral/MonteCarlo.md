# Monte Carlo — Financial Independence Test

Behavioral specs for the retirement simulator, version 1: the **financial independence test**.
Given the household's position on a date, it answers, for every month the primary Person might
stop earning, permanently: *how much money must the household be able to reach then, and how
much must it hold in all, not to run out before the horizon?* The answer is a curve over time,
the **Requirement** (§12). Against it the simulator draws the household's own projected path —
the chance of being over the curve by each month — and tests the household's present position
(§12). It simulates many possible futures, month by month, under one withdrawal policy (the
**baseline policy**, §9), and gives a curve for each forecast it is given.

**Design note — a curve, not a date.** A single earliest date mixes two questions: how much is
enough to retire in a given month, and whether the markets deliver that much by then. The second
is luck the household learns as it goes. A date that averages it away can keep the household at
work long after its own path has crossed the line. (Dan, 2026-12-17: "Just a date without a
number may be misleading." "the curve needs to be an x axis of time and a y axis of available
funds.")

**Design note — run time.** The simulator runs overnight, once a week, after the books are
updated. Run time is not a requirement. (Dan, 2026-12-17: "I don't need it to be terribly fast or
efficient. this thing can run overnight for all I care.")

Optimisation — breeding withdrawal strategies, choosing among them — is a later version. This
one is built so that version can arrive without a rebuild: the policy is a parameter (REQ-MC-9.1),
futures are reproducible and shared across policies (§5), and every result is tagged with the
model version that produced it (§13).

**Design note — why a rebuild.** The previous simulator (a separate C# repository, now frozen)
mixed real failures into its results: a process-wide cache shared between parallel lives, a
"mid-term" asset that was half the stock market rather than a bond, price-only stock history
without dividends, tax law frozen at one year's constants, no ACA, and an objective function the
thing it judged could game. Each requirement below that looks fussy exists because its absence
was found there. Dan, 2026-11-04: "I never fully trusted its output though. I never had second
set of eyeballs on my assumptions and business logic."

**Design note — working life is not modelled.** Before the Retirement Date the household's
spending, its taxes, rent and the rental's costs belong to working life and are not modelled. Only
what reaches the investment accounts is: contributions, the invested part of bonus and vesting
proceeds, and portfolio-funded Lump Sums. What working life hands to retirement — unused rental
losses, a capital loss carryforward, the HSA's unreimbursed expenses — arrives as a figure in the
household configuration. Loans amortise on schedule throughout. (Dan, 2026-12-17: "IMO, we
shouldn't be modelling anything pre-retirement other than the contributions to retirement
accounts. maybe also debt paydowns. but my current financial life is too complex to model I
think.")

**Design note — one-way flow.** The simulator reads the household's position from SonOfLeo and
writes only to its own results database. A human reads the results and, if they act, records
what they did through the ordinary write paths. Nothing simulated, projected or derived ever
reaches the ledger or Positions. (2026-07-26)

**Design note — household facts live outside the repository.** Every figure about the household —
birthdates' consequences, spending, income, loans, earnings records, thresholds Dan has chosen —
arrives in the **household configuration** (§3), a file supplied at run time from outside the
repository. This spec names what that file must say, never what it says. Public-law values (tax
brackets, benefit formulas) are **rules data** (§4), which carries no household fact.

**Design note — nominal dollars.** The engine computes in nominal dollars throughout. Every
threshold that law indexes is indexed inside each simulated life by that life's own inflation
(§4). Reports deflate to today's dollars (§14). (2026-12-13)

**Design note — the simulator's own numbers.** The simulator computes in its own numeric types,
chosen for speed, and converts at its boundary. Money, Quantity and Price (Money.md,
QuantityAndPrice.md) are not loosened, given rounding constructors, or bypassed for it.
(2026-07-26)

**Design note — naming.** Identifiers in this spec name domain concepts for readability. They do
not prescribe variable, function, property or table names.

## 1. Terms

Used exactly as defined here throughout this spec.

- **Run.** One execution of the financial independence test: one Start State, one household
  configuration, one rules data version, one or more Assumption Sets, and the results.
- **Start State.** The household's position on the **as-of date**, read from SonOfLeo (§2).
- **Future.** One simulated monthly path of stock return, bond return, cash return and inflation
  from the as-of date to the horizon (§5). A Future is economic weather only; it knows nothing
  about the household.
- **Life.** A Projection Life or a Retirement Life (§6).
- **Projection Life.** One Future lived from the as-of date with the Start State, the primary
  Person working in every month of the search range (REQ-MC-6.1).
- **Retirement Life.** One Future lived under one policy from a Retirement Date to the Horizon,
  starting from a Projection Life's state on that date with its holdings set to a tested amount
  (REQ-MC-6.2).
- **Retirement Date.** The first day of the month in which the primary Person stops earning,
  permanently. No later earnings of any kind are modelled. (Dan, 2026-11-04: "Model my FI number
  as if I *don't* get a new job. … Don't model any "fallback" options.")
- **Horizon.** The primary Person's configured horizon birthday (an age in the household
  configuration). Both Persons are alive and filing jointly until then. (2026-11-04)
- **Bankrupt.** A Retirement Life is bankrupt in the first month the household cannot meet that
  month's required outflows (REQ-MC-7.6) from the withdrawals REQ-MC-9.8 permits, after their
  tax. No withdrawal carrying additional tax is ever permitted. A bankrupt Life stops.
- **Years Short.** For a bankrupt Life: the time from the month it became bankrupt to the
  Horizon, in years to one decimal. Zero for a Life that reaches the Horizon.
- **Floor.** The household's required spending, as scheduled Floor Lines and Lump Sums (§3).
- **Net Need.** For a year: the Floor plus healthcare costs (§8), less rent and Social Security
  receivable in that year. Never negative.
- **Equity Peak.** In a Life, the highest value the cumulative stock-return index has reached in
  any month from the as-of date up to and including the current one. A Retirement Life carries
  the index history of the Projection Life it starts from.
- **Drawdown.** In a month, the fall of the cumulative stock-return index below its Equity Peak,
  as a fraction of the Peak.
- **Forced Equity Sale.** A month after the Retirement Date in which the household's total equity
  holdings are reduced, net of equity bought in the same month, to fund outflows, while the
  Drawdown is deeper than the configured drawdown depth. An exchange inside a tax-deferred
  account that keeps the household's equity unchanged is not a sale of equity (REQ-MC-10.4).
- **Funded Ratio.** In a month: investable wealth, with each tax-deferred balance reduced by the
  configured tax rate on withdrawal, divided by the present value of the remaining Floor and
  healthcare costs to the Horizon, less rent and Social Security. Flows indexed to prices are
  discounted at the configured real discount rate; fixed nominal flows at that rate plus the
  Assumption Set's expected inflation. When the present value is zero or less, the Life is fully
  funded and passes any minimum. (2026-12-17)
  - *Why:* a ratio that leaves out healthcare and tax, and counts tax-deferred money at face value,
    is easiest to pass in the marketplace years, when it should be hardest. (2026-12-17)
- **Stress-free Life.** A Life with no Forced Equity Sale and whose Funded Ratio is never below
  the configured minimum (K) in any month from the Retirement Date to the Horizon.
- **Investable wealth.** Every asset the Life holds except the primary residence: investment
  accounts, cash, and the HSA.
- **Countable wealth.** Investable wealth except the HSA. (Dan, 2026-12-17: "Don't count HSA as
  available")
- **Available funds.** On a date, for a Retirement Date: the part of countable wealth that can be
  withdrawn on that date with no additional tax on early withdrawal — household cash; the
  brokerage; the employer plan the configuration names as the primary Person's last (REQ-MC-3.6),
  when the Retirement Date falls in or after the calendar year that Person turns 55 and the plan
  permits partial withdrawals after separation; Roth IRA contribution basis; and every account of
  a Person who has reached 59½. Available funds are counted after any rollover the policy makes at
  the Retirement Date. (Dan, 2026-12-17: "at age 55, the only available funds are my brokerage
  account, my current 401(k), and the principle in my Roth IRA. At 59.5, everything is
  available.")
- **Locked funds.** Countable wealth that is not available funds.
- **Requirement.** For a candidate Retirement Date: its Available Requirement and Total
  Requirement (REQ-MC-12.4).

## 2. Start State

- **REQ-MC-2.1** The Start State is read from SonOfLeo as of a given date through its existing
  read routes, and only those: the Persons, every active Investment Account with its latest
  snapshot on or before the date (tax treatment, owners, each line's Security, Benchmark,
  investment type, market value and reported cost basis, the account's contribution basis), the
  balance of each ledger cash account and each ledger liability, and each Property's use.
  (2026-12-14)
- **REQ-MC-2.2** The Start State is stored whole, as read, with the Run (§13). A Run is explained
  by the Start State it stored, never by re-reading SonOfLeo for its as-of date.
  - *Why:* an as-of read is not repeatable. Snapshots are re-recorded and journal entries are
    back-dated, so the same date can read differently a week later. (2026-12-14)
- **REQ-MC-2.3** Reading the Start State changes nothing in SonOfLeo.
- **REQ-MC-2.4** Every Investment Account line maps to one asset class — stocks, bonds or cash —
  by the household configuration's mapping: by Benchmark, and for a line whose Security has no
  Benchmark, by investment type. A line that maps to nothing fails the Run before any Life is
  simulated, with an error naming the account and Security. (2026-12-14)
- **REQ-MC-2.5** Which ledger cash accounts count as household cash, and which liabilities are
  settled from it at the start, are named in the household configuration. A ledger cash account
  that is neither counted nor explicitly excluded fails the Run, naming the account.
  - *Why:* cash held for the rental, or in transit, is not money the household can spend. A new
    account must be classified, not silently counted or dropped. (2026-12-14)
- **REQ-MC-2.6** A taxable line's cost basis is its reported cost basis. Shares held at the start
  are treated as held long-term from twelve months after the as-of date, unless the household
  configuration supplies lots for the line.
- **REQ-MC-2.7** A Roth account's contribution basis is the account's contribution basis in the
  Start State. When it is absent, the Roth account's contribution basis is zero and the Run's
  report says so, naming the account.

## 3. Household configuration

The household configuration is a file read at run time. Its location is supplied to the run by
the operator, as an argument or environment variable; no path to it, and no value from it, is
written in source, configuration committed to the repository, or tests. Every value in it is
stored with the Run (§13).

The repository carries an anonymised exemplar configuration — invented Persons, balances, income
and spending — which documents the format and is what tests use. The real configuration is never
available to the build.

### General

- **REQ-MC-3.1** A household configuration that is missing a required item, or carries an item the
  simulator does not recognise, fails the Run before any Life is simulated, naming the item.
- **REQ-MC-3.2** The household configuration names the primary Person and the spouse, by Person
  name. Each must exist in the Start State; their birthdates come from SonOfLeo, never from the
  configuration.
- **REQ-MC-3.3** Amounts given "in today's dollars" are in the as-of date's dollars.

### Income and saving while working

- **REQ-MC-3.4** Before the Retirement Date, the household's spending is not modelled: it is paid
  from earnings. What is modelled is what earnings put into the investment accounts
  (REQ-MC-3.5 to 3.10). The primary Person **works** in a month when the month begins before the
  Retirement Date. Salary, contributions, bonuses and grants stop at the Retirement Date.
  (2026-12-14)
- **REQ-MC-3.5** Base salary is an annual amount with its effective date and an annual raise,
  applied each January after it. It is paid in twelve equal monthly parts.
- **REQ-MC-3.6** The configuration names the primary Person's employer plan and whether it permits
  partial withdrawals after separation. Contributions to it are: employee deferrals as
  percentages of base salary, pre-tax and Roth; a bonus deferral percentage (default zero),
  deducted from the bonus and contributed pre-tax; an employer match, a schedule from the
  employee's deferral percentage to an employer percentage of the same pay; and an annual
  employer contribution, a percentage of the year's base salary up to a configured pay cap, the
  percentage chosen by configured bands of the Person's age plus years of service on January 1,
  paid in the configured month of the next year when the Person works in December of the year. A
  Person's employee contributions in a calendar year stop at the rules data's deferral limit for
  that Person's age. (2026-12-17)
- **REQ-MC-3.7** Other contributions are given per account as a monthly amount with an indexation
  (fixed nominal, or consumer prices), and as dated lump contributions. An HSA's contribution may
  instead be given as the rules data's annual limit for the household's coverage and the account
  holder's age, less a configured annual employer amount, the employer amount and the rest each
  paid in twelve equal monthly parts.
- **REQ-MC-3.8** The bonus is a percentage of the previous calendar year's base salary, paid in the
  configured month of each year in which the primary Person works in that month.
- **REQ-MC-3.9** A stock grant has a grant date, a value at grant, and a vesting date; it is cashed
  out on its vesting date. Grants outstanding at the as-of date are listed with their value on the
  as-of date; a further grant of the configured value (fixed nominal) is made on the configured
  day of each year while the primary Person works. A grant's value at vesting is its value at
  grant (or on the as-of date) multiplied by the growth of the Future's stock total-return index
  over the time between. A grant vests only when the primary Person works in its vesting month;
  otherwise it is forfeited. (Dan, 2026-12-17: "Assume it all goes poof when I quit.")
- **REQ-MC-3.10** Bonus and vesting proceeds, after any bonus deferral (REQ-MC-3.6), are taken net
  at the configured take-home rate. In each
  calendar year, the configured spending allowance (in today's dollars, indexed by consumer
  prices) is kept back from the year's net proceeds in the order they arrive; the rest is
  contributed to the brokerage in the month received. A year's proceeds below the allowance
  contribute nothing. The take-home rate is net of the household's final tax on the proceeds, not of
  withholding. (2026-12-17)
- **REQ-MC-3.11** New money while working buys each account's configured target mix. No holding is
  sold to rebalance while working. (2026-12-14)
- **REQ-MC-3.12** The spouse's income is excluded from the test. The configuration may give it as
  an income stream for the spouse-income sensitivity (REQ-MC-12.12) only. (Dan, 2026-11-04: "I don't
  really want to rely on it.")

### The Floor

- **REQ-MC-3.13** A Floor Line has a name, a monthly amount in today's dollars, an indexation
  (consumer prices or fixed nominal), a start (a date, or the Retirement Date) and an end (a
  date, the Retirement Date, or none). It is charged in every month from its start to its end,
  inclusive, that falls on or after the Retirement Date. (2026-11-04)
  - *Why:* fixed nominal is for payments set by contract, which inflation does not move; every
    other cost rises with prices. (2026-11-04)
- **REQ-MC-3.14** A Lump Sum has a name, an amount in today's dollars indexed by consumer prices, a
  month, and a funding: 'Earnings' (not modelled) or 'Portfolio' (withdrawn by the policy in its
  month, whether before or after the Retirement Date). Before the Retirement Date a Portfolio Lump
  Sum is sold from the brokerage, and the tax on its gains is working life's. (2026-12-17)
- **REQ-MC-3.15** A Floor Line may be tagged as an expense of a rental Property, for the rental's
  tax treatment (REQ-MC-7.8).
- **REQ-MC-3.16** A Loan has a name, a balance, an annual interest rate, a monthly payment, the
  month of its next payment, and optionally the rental Property it finances. Its payment is a
  fixed nominal Floor Line ending with the payment that pays it off; its interest each month is
  the amortisation schedule's. (2026-12-14)
- **REQ-MC-3.17** When a Loan names a ledger liability, a Loan whose balance differs from that
  liability's Start State balance by more than the configured tolerance fails the Run, naming the
  loan and both balances.
  - *Why:* the configuration is typed by hand; the ledger is reconciled weekly. (2026-12-14)

### Rent

- **REQ-MC-3.18** Rent is a schedule of monthly amounts, each fixed nominal from its start month,
  received in every month from the Retirement Date. Before it, rent and the rental's costs are
  working life's. (Dan, 2026-11-04: "no inflation adjustment. I don't want to assume a full tenant
  roster all the time.")

### Social Security

- **REQ-MC-3.19** Each Person's earnings record (taxed Social Security earnings by year) is in the
  configuration. For the years from the as-of date to the Retirement Date, the primary Person's
  earnings are assumed at the configured level (default: the wage base each year); after the
  Retirement Date they are zero. (2026-11-04)
- **REQ-MC-3.20** Each Person's claiming age is configured. A Person's benefit begins in the first
  month throughout which the Person is that age, as the rules data counts age. A Person with no
  earnings record receives the spousal benefit only.

### Carried from working life

- **REQ-MC-3.21** The configuration gives, as of the Retirement Date: the rental's unused suspended
  losses, the capital loss carryforward, and the HSA's unreimbursed qualified expenses. Each
  defaults to zero. (2026-12-17)

### Policy and test parameters

- **REQ-MC-3.22** The FI test's thresholds (REQ-MC-12.2), the policy's parameters (§9), the search
  range (REQ-MC-12.1), the search's grid step and ceiling (REQ-MC-12.4), the number of Lives per
  Future set and its minimum (REQ-MC-12.6), the replay start months and minimum window
  (REQ-MC-12.7), the real discount rate and the tax rate on withdrawal used by the Funded Ratio,
  and the take-home rate (REQ-MC-3.10) are configuration, not code. (Dan, 2026-11-04: "those
  need all be config that I can change. I don't want to marry any of them now.")

## 4. Rules data

Public law as year-keyed data, with the rule that carries each value forward into simulated years.
Version 1's rules data, with a source for every value, is `Specs/Data/MonteCarloRules.md`.

- **REQ-MC-4.1** Every tax, benefit and premium parameter the simulator uses (federal brackets,
  deductions, capital-gains brackets, the net investment income tax, Social Security taxation
  thresholds, state rate and deduction, Social Security bend points, wage base, cost-of-living
  rule and claiming adjustments, RMD age and divisors, early-withdrawal rules, plan deferral and HSA contribution limits, ACA applicable
  percentages and poverty line, the benchmark premium's age curve, Medicare premiums and IRMAA
  tiers, and the Trustees' payable-benefit fractions) is
  rules data: a value per year for the years law has set, and a projection rule for the years
  after.
- **REQ-MC-4.2** A projection rule is one of: indexed by the Life's consumer-price inflation;
  indexed by consumer-price inflation less a configured gap (for chained-CPI indexing); indexed by
  the Life's wage index (its consumer-price inflation plus the rules data's real-wage differential,
  since a Future carries no wage series); frozen at its last value; a scheduled value per year set in law; or grown
  at a configured trend over inflation. Each carries its rounding rule. (2026-12-13)
  - *Why:* law indexes each threshold differently, and some it never indexes. Inflating everything
    by one factor was the previous simulator's approximation, and it is wrong at exactly the
    thresholds that matter (Social Security taxation, the investment income tax). (2026-12-13)
- **REQ-MC-4.3** A threshold is projected from its own last known value, never derived from
  another threshold.
- **REQ-MC-4.4** Rules data carries a version, and the version is stored with the Run.
- **REQ-MC-4.5** A Run may name an alternate rules set to run beside the current one, for a
  what-if (REQ-MC-12.12). The Requirement always uses the current rules set.

## 5. Futures

- **REQ-MC-5.1** A Future is a monthly path of four series: stock total return, bond total return,
  cash return and inflation. Each month, the stock and bond log returns and the inflation shock are
  drawn jointly from a multivariate normal distribution parameterised by an Assumption Set
  (REQ-MC-5.2); the correlations apply to these draws. A month's inflation is its mean plus the
  persistence times the previous month's deviation from the mean, plus the month's shock, starting
  from the configured inflation rate at the as-of date. A month's cash return is the month's
  inflation plus the Assumption Set's real cash spread. (2026-12-17)
  - *Why:* Treasury bill yields follow inflation. Cash drawn around a fixed nominal mean would pay
    1970s savers a normal rate through a decade of high inflation. (2026-12-17)
- **REQ-MC-5.2** An Assumption Set names its source and date and gives: for stocks and bonds, an
  expected annual return (stating whether geometric or arithmetic), an annual volatility and an
  income yield; for cash, an expected annual return; for inflation, an expected annual rate, its
  annual volatility (the volatility of a year's inflation, as forecasters publish it) and its
  monthly persistence; and the correlations among the stock,
  bond and inflation draws. The real cash spread is cash's expected return less inflation's. A
  value the source does not publish is filled from a named other set and marked as filled.
  (2026-12-17)
- **REQ-MC-5.3** Annual parameters become monthly ones as follows, with A an arithmetic annual mean,
  G a geometric annual mean and σ the annual volatility: the annual log variance is
  s² = ln(1 + σ²/(1 + A)²); the annual log mean is ln(1 + A) − s²/2, or ln(1 + G) for a geometric
  mean; the monthly log mean and log variance are the annual ones divided by 12. Inflation's
  monthly deviation has the stationary variance that makes a year's inflation (the sum of twelve
  monthly rates) have the annual variance: with φ the persistence and σ the annual volatility,
  v = σ² / (12 + 2·Σ_{k=1..11} (12 − k)·φ^k); the monthly shock variance is v·(1 − φ²).
  - *Why:* persistent monthly deviations add up within a year. Treating the published annual
    figure as twelve independent months would make simulated years' inflation swing about
    1.7 times as much as the forecast says at historical persistence. (2026-12-17)
  A test generates enough months to measure each series' monthly log mean and log variance within
  a stated tolerance. (2026-12-17)
- **REQ-MC-5.4** Future *n* of a Future set is generated from a seed determined by the set and
  *n* alone. The same set, *n* and Assumption Set give the identical Future on every run, on every
  machine, whatever else the Run contains. (2026-11-04)
- **REQ-MC-5.5** Every Life simulated against Future *n* of a set — whatever its Retirement Date,
  policy or rules set — experiences the identical Future. (Dan, 2026-11-04: "I had all models run
  against the same fabricated years. Model A's 2043 was the same as model B's.")
- **REQ-MC-5.6** There are three disjoint Future sets: training, validation and test. No seed is in
  two sets. (2026-11-04)
- **REQ-MC-5.7** The generator is one of several behind a single interface. Version 1 has the
  lognormal generator and the historical replay (REQ-MC-5.9). Fat tails (Student-t draws) and parameter
  uncertainty (each Future drawing its own expected returns) are switches, off by default.
  (2026-12-13)
- **REQ-MC-5.8** A Run may override the stock–bond correlation. The FI test is run under the two
  configured values, one negative and one positive (REQ-MC-12.2). (2026-12-13)
  - *Why:* stocks and bonds fell together in 2022 and through the 1970s, and hedged each other
    from about 2000 to 2021. Which regime holds over a retirement is unknowable, so the date must
    survive both. (2026-12-13)
- **REQ-MC-5.9** A historical replay is a single Future taken from monthly market history (stock
  total return, government bond total return, Treasury bill return, consumer prices; version 1's is
  `Specs/Data/MarketHistory.csv`)
  starting in a configured month. Market history is an input file versioned with the Run.
  (Dan, 2026-12-14: "the sim can keep its own input file")

## 6. A Life

- **REQ-MC-6.1** A Projection Life steps month by month from the as-of date's month to the end of
  the search range, the primary Person working in every month. At the first of each candidate
  month it records its state: every holding with its cost basis, cash, each Roth account's
  contribution basis, outstanding grants, and the Social Security earnings record to date.
- **REQ-MC-6.2** A Retirement Life for Future *n*, Retirement Date *m* and a tested pair (an
  available amount and a locked amount, in today's dollars) starts from the state of Projection
  Life *n* at *m*. Each available holding is multiplied by one factor, so that available funds
  equal the available amount, and each locked holding by another, so that locked funds equal the
  locked amount; each amount is first converted from today's dollars by Projection Life *n*'s
  cumulative inflation to *m*. A holding's cost basis and contribution basis are multiplied with
  it; a Roth account's contribution basis is available and the rest of it locked, each scaled by
  its own factor, the basis never above the balance. The HSA is not rescaled. The Life then steps from *m* to the Horizon, or until it is
  bankrupt.
  - *Why:* the tested money is what the curve asks about. Everything else about the household on
    the date — cost basis, grants, the year's salary — comes from the same Future the money
    then lives through. (2026-12-17)
- **REQ-MC-6.3** A Life is a pure function of its Start State, household configuration, rules data,
  Future, and, for a Retirement Life, its policy, Retirement Date and tested pair. Simulating the
  same inputs twice gives identical results.
- **REQ-MC-6.4** Lives are independent. The results of a Run are identical whether its Lives are
  simulated one at a time or in parallel, in any order, on any number of threads.
  - *Why:* the previous simulator cached one Life's figures process-wide and reused them in
    others when run in parallel. (2026-07-26)
- **REQ-MC-6.5** Each Person's age-dependent rules (59½, 65, claiming age, RMD age) apply by that
  Person's own birthdate and own accounts.

## 7. Each month

### Order

- **REQ-MC-7.1** Within a month, in this order: (1) every holding grows by its asset class's return
  for the month; (2) before the Retirement Date, salary contributions, bonus and vesting proceeds arrive (§3); (3) income arrives (rent,
  Social Security, interest and dividends); (4) required outflows are computed (REQ-MC-7.6); (5) the
  policy funds them (§9); (6) in December, the year's taxes are settled (REQ-MC-7.9) and the buckets
  are refilled if the refill condition holds (REQ-MC-10.3).

### Income

- **REQ-MC-7.2** Social Security for each Person begins in the month the Person reaches their
  claiming age. Its amount follows the rules data: indexed earnings, the primary insurance amount
  at eligibility, the claiming-age adjustment, the spousal benefit where larger, and
  cost-of-living increases from the Life's inflation. A spousal benefit begins no earlier than the
  worker's own, is reduced for early claiming by the rules data's spousal schedule, and earns no
  credit for delay.
- **REQ-MC-7.3** The FI test uses **payable** benefits: scheduled benefits multiplied by the
  rules data's payable-fraction schedule by year (from the latest Trustees Report). Scheduled
  benefits are reported beside them (REQ-MC-12.12). (Hobson's proposal; Dan, 2026-12-13: "Sure")
- **REQ-MC-7.4** The Future's stock and bond series are total returns. In the brokerage, each
  asset class's monthly return is split into its income yield (REQ-MC-5.2) and a price return,
  the total return less the yield: stock income is qualified dividends, bond income is ordinary
  income, and both are taxable in the year and reinvested, adding to cost basis, unless the
  policy spends them. Cash held outside tax-advantaged accounts earns the Future's cash return,
  taxable as ordinary income. Returns inside tax-advantaged accounts are untaxed. Before the
  Retirement Date, the tax on this income is working life's. (2026-12-17)
  - *Why:* paying a dividend yield on top of a total return counts the dividends twice. (2026-12-17)

### Spending

- **REQ-MC-7.5** Floor Lines indexed to prices are inflated monthly by the Life's inflation from
  the as-of date. Fixed nominal lines are not.

### Required outflows

- **REQ-MC-7.6** A month's required outflows, after the Retirement Date, are: the Floor Lines due,
  Lump Sums funded from the portfolio, healthcare premiums and out-of-pocket costs (§8), and the
  month's tax instalment (REQ-MC-7.9). Before the Retirement Date, only Lump Sums funded from the portfolio. Tax on income before the
  Retirement Date is paid from earnings (but see REQ-MC-7.10).

### Taxes — what is computed

- **REQ-MC-7.7** Each calendar year, the household's federal and state income tax is computed
  under that year's rules data, filing jointly: ordinary income (tax-deferred withdrawals and
  conversions, taxable Social Security, interest, the rental's net result, and any penalties'
  bases — the additional tax on an early withdrawal is computed on income already counted, never
  added to it), qualified dividends and long-term gains stacked above ordinary income, short-term gains
  as ordinary income, the net investment income tax, the capital loss limit and carryforward, and
  additional taxes on early withdrawals. State tax follows the rules data for the state the
  household configuration names; a state the rules data does not carry fails the Run, naming it.
- **REQ-MC-7.8** From the Retirement Date, the rental Property's net result each year is rent less its
  tagged Floor Lines (REQ-MC-3.15) other than loan principal, less its Loan's interest, less the
  year's depreciation. Depreciation is a configured schedule per asset — basis, start month and
  recovery period, ending when the period ends. The household is taken to participate actively.
  A loss is deductible against other income only as far as the rules data's passive-loss
  allowance permits at that year's income as the passive-loss rule defines it (which excludes
  taxable Social Security and the loss itself); the allowance and its phase-out are not indexed.
  The rest is suspended and carried forward, starting from the configured suspended losses
  (REQ-MC-3.21), and released against later rental profit or as the allowance permits.
  (2026-12-17)

### Taxes — when they are paid

- **REQ-MC-7.9** In January the policy estimates the year's tax from its plan for the year (REQ-MC-9.2)
  and pays it in twelve equal monthly instalments. In December the actual tax is computed and the
  difference is paid or refunded.
  - *Why:* a retiree with no paycheck withholding pays quarterly estimates during the year to avoid
    the underpayment penalty, and settles only the remainder the following April. Monthly
    instalments with a December true-up approximate that; moving the remainder to April would carry
    a tax debt into the next year's plan for a few months' difference in timing. (2026-12-14)
- **REQ-MC-7.10** In the Retirement Date's calendar year, the primary Person's wages before the
  Retirement Date — base salary less employee pre-tax plan and HSA contributions, plus the bonus
  and vesting proceeds paid in the year, gross — count in the year's income for tax, ACA income
  and Medicare income, together with the investment income from the Retirement Date on. The tax the Life pays
  for that year is the year's whole tax less the tax on those wages alone, which is taken as
  already withheld.
  - *Why:* a mid-year retirement's salary can put that year over the ACA cutoff on its own. Leaving
    it out would hand the first year a credit it would never receive. (2026-12-14)

## 8. Healthcare

- **REQ-MC-8.1** Before the Retirement Date, healthcare is the employer's and is not modelled.
- **REQ-MC-8.2** From the Retirement Date until a Person reaches 65, that Person is covered on the
  ACA marketplace. The household's premium is, for each covered Person, the configured age-21
  benchmark premium for the household's rating area times the rules data's age-curve ratio for the
  Person's age, grown by the configured medical trend. (The premium varies by county, so it is the
  household's, not public law's.) The
  premium tax credit is computed from the year's ACA income (MAGI as the rules data defines it,
  which includes non-taxable Social Security), the year's applicable percentages, and the poverty
  line the rules data applies to that coverage year (the prior year's), for the tax household the
  configuration gives by year (default: the two Persons). Above the rules data's income cap there
  is no credit. Below the rules data's lower limit (in a Medicaid expansion state, Medicaid
  eligibility) there is no credit either: Medicaid is not modelled, and the household pays the
  full premium. (2026-12-17)
  - *Why Medicaid is not modelled:* the household would not arrange its income to qualify. (Dan,
    2026-12-17: "I wouldn't be trying to seek out the 138% poverty line just to save a few bucks
    on health care.")
- **REQ-MC-8.3** The credit is computed on the year's actual income. There is no advance-payment
  lag and, as current law has it, no cap on repaying an excess. (2026-12-13)
- **REQ-MC-8.4** From 65, a Person is on Medicare: Part B and Part D premiums from the rules data,
  each with the income-related surcharge for the tier of the household's Medicare income (modified
  adjusted gross income as the rules data defines it for the surcharge) from two years earlier,
  plus configured supplemental coverage. (2026-11-04)
- **REQ-MC-8.5** Out-of-pocket healthcare is a configured amount per Person per year, in today's
  dollars, grown by the medical trend.
- **REQ-MC-8.6** Healthcare is charged on whatever income the policy produces. Except for the ACA
  cap (REQ-MC-9.7), healthcare cost does not steer the baseline policy. (2026-12-13)
- **REQ-MC-8.7** An HSA withdrawal is tax-free when it pays qualified medical costs as they arrive —
  out-of-pocket costs at any age, and, from the account holder's 65th birthday, the household's
  Medicare Part B and Part D premiums with their surcharges, but not supplemental coverage or
  marketplace premiums — or when it is within the unreimbursed total: the configured unreimbursed
  qualified expenses (REQ-MC-3.21) plus qualified out-of-pocket costs the Life has paid from other
  money since, less what the HSA has reimbursed. Any other withdrawal before the account holder's 65th
  birthday carries ordinary tax and the rules data's additional tax; from 65, ordinary tax only.
  When the HSA is drawn is the policy's (REQ-MC-9.12).

## 9. The baseline policy

### Policies

- **REQ-MC-9.1** A policy is a named, versioned set of rules and parameters that decides, each year
  and each month, which accounts to withdraw from, how much tax-deferred income to take, whether to
  convert to Roth, and how to hold the buckets. Version 1 implements the baseline policy below.
  Every Life records the policy and parameters it ran under. (2026-11-04)

### The annual plan

- **REQ-MC-9.2** Each January after the Retirement Date (and in the Retirement Date's month for its
  first year), the policy plans the year: the year's expected required outflows, the planned
  tax-deferred withdrawal (REQ-MC-9.4 to 9.7), any required minimum distributions (REQ-MC-9.9), any Roth conversion (REQ-MC-9.10), and the tax estimate (REQ-MC-7.9). Months then follow the plan; a month's shortfall
  is funded by the order in REQ-MC-9.3 to 9.8.

### Before the primary Person is 59½

- **REQ-MC-9.3** The brokerage funds outflows first. When it is empty: the employer plan under the
  rule of 55, if the primary Person separated in or after the calendar year they turned 55 and the
  plan was not rolled to an IRA; then Roth contribution basis (REQ-MC-9.11). (Dan, 2026-12-13: "100% brokerage until age 59.5". Fallback order: Hobson's, agreed 2026-12-13.)
  - *Why:* in ordinary futures the brokerage covers the bridge alone. The fallback exists for the
    bad futures, which are the ones that decide the test. (2026-12-13)

### From 59½ until 65

- **REQ-MC-9.4** Tax-deferred accounts fund outflows first, up to the ACA cap (REQ-MC-9.7); then
  the brokerage; then Roth.

### From 65

- **REQ-MC-9.5** Tax-deferred accounts fund outflows first, until the year's ordinary taxable income
  (taxable income less qualified dividends and long-term gains) reaches the top of the configured
  ordinary bracket (default: the 12% bracket) under that year's rules data; then the brokerage;
  then Roth. Taxable Social Security counts against the cap. (Dan, 2026-12-13: "pull from tax deferred accounts first until I reach the
  maximum of the 12% tax bracket … Spend it consistently and have no big RMDs later down.")
- **REQ-MC-9.6** When the household's taxable income would exceed the cap without any tax-deferred
  withdrawal, none is taken beyond required minimum distributions.

### The ACA cap

- **REQ-MC-9.7** In any year in which either Person is on the marketplace, the policy keeps the
  year's ACA income at or below the rules data's credit cutoff less a configured margin, wherever
  it has a choice of source: it takes no tax-deferred withdrawal beyond that, and it prefers
  holdings with less unrealised gain when selling in the brokerage. Brokerage sales for the
  buckets count against the cap (REQ-MC-10.3). Where outflows cannot be met otherwise, it exceeds
  the cap and the Life loses the credit. In a year whose wages (REQ-MC-7.10) alone exceed the
  cutoff, there is no cap. (2026-12-17)
  - *Why:* above the cutoff the whole credit is lost for one dollar over, with no repayment cap.
    Under the original plan to fill the 12% bracket from 59½, that cost a couple in their early
    sixties most of their marketplace premium each year. The bracket fill starts at 65 instead,
    leaving the years from 65 to the RMD age to draw tax-deferred money down. (Dan, 2026-12-13:
    "Sure. … I'm expecting the old ACA to come back but I'm not counting on it")

### When the order is exhausted

- **REQ-MC-9.8** When every source the age band permits is empty, the policy withdraws from any
  remaining account whose withdrawal carries no additional tax. It never takes a withdrawal that
  carries additional tax; when outflows still cannot be met, the Life is bankrupt. (Dan,
  2026-12-17: "realizing a 10% penalty is a level of bad planning that I'll not contemplate." "So
  model this assuming I *can't* pull those levers")
  - *Why:* a fallback the test may draw on lets the bridge be paid from locked money, so the
    Available Requirement would measure almost nothing. Real-world fallbacks stay outside the
    model. (2026-12-17)

### Required minimum distributions

- **REQ-MC-9.9** From each Person's RMD age, each of that Person's tax-deferred accounts distributes
  at least its prior December 31 balance divided by the rules data's divisor for the Person's age,
  in the year. The RMD age comes from the rules data by the Person's year of birth. A distribution beyond the year's outflows is taxed and reinvested in the brokerage.
  Roth accounts have no required distributions.

### Roth conversions

- **REQ-MC-9.10** The engine converts a planned amount from tax-deferred to Roth in a year when the
  policy's conversion parameter says so, taxing it as ordinary income and starting its own
  five-year clock: a withdrawal of a conversion's taxable amount within five years of it, before
  59½, carries the rules data's additional tax. The baseline policy's conversion parameter is off. (Dan, 2026-12-13: "No Roth
  conversions needed.")

### Roth access

- **REQ-MC-9.11** Withdrawals from a Roth IRA come out in the rules data's ordering: contribution
  basis, then conversions oldest first, then earnings. Contribution basis is free of tax and
  additional tax at any age. A withdrawal from a Roth employer plan before 59½ is part basis and
  part earnings in proportion; the earnings are taxable, and carry additional tax unless the rule
  of 55 applies. The policy may roll a Roth employer plan into the Roth IRA at the Retirement
  Date, carrying its basis across as contribution basis; the baseline policy does. (2026-12-14)

### The HSA

- **REQ-MC-9.12** The baseline policy draws nothing from the HSA before the account holder's 65th
  birthday. From 65, the HSA pays the household's qualified medical costs as they arrive, while it
  holds money. The baseline never spends the unreimbursed total. (Dan, 2026-12-17, proposing it:
  "if I assume that I just never touch my HSA until age 65 and use it exclusively for medicare
  and any qualified expense incurred after that point, I'd never pay tax on it")

## 10. Buckets

- **REQ-MC-10.1** At the Retirement Date the household's investable wealth is arranged into three
  buckets: cash, the configured number of years of the current year's Net Need plus its tax
  estimate; bonds, the configured number of years of the same; and stocks, the rest. The targets
  are recomputed at each refill. Buckets are household targets, not per account. (Dan,
  2026-12-14: "1 year cash (HYSA or similar), 4 years bonds, remaining equities, selling equities
  only in up years to top off the other buckets.")
- **REQ-MC-10.2** Asset location: the cash and bond buckets are held in the employer plan available
  under the rule of 55 first, then in other tax-deferred accounts, then in the brokerage only for
  what the tax-deferred accounts cannot hold. Roth accounts hold only stocks; the brokerage holds
  stocks. (Dan, 2026-12-17: "I'd allocate bonds into the 401(k). They should be in a short-term
  spending bucket, allowing equities to grow.")
- **REQ-MC-10.3** The arrangement at the Retirement Date and every refill are made by exchanges
  inside tax-deferred accounts, untaxed. Only what they cannot hold is sold in the brokerage; a
  brokerage sale realises its gains, is taxed in the year, and is limited to the room left under
  the ACA cap (REQ-MC-9.7), the rest waiting for a later refill. In December, when the stock index
  is at its Equity Peak, the cash and bond buckets are refilled to their targets from stocks;
  otherwise they are not refilled. (Dan, 2026-12-14: "yes 'back to previous high' is what I
  meant"; Dan, 2026-12-17: "Yes, rebalance needs to happen in tax deferred accounts where I only
  pay on disbursement.")
- **REQ-MC-10.4** Outflows are funded from the cash bucket first, then bonds, then stocks, except
  when the stock index is at its Equity Peak, when they are funded from stocks. Which account a
  withdrawal comes from is the tax policy's choice (§9); which asset class is reduced is the
  bucket's. Where the two differ — the tax policy draws from the brokerage while the bucket rule
  spends bonds — the brokerage sells stocks and an equal value of bonds is exchanged for stocks
  inside a tax-deferred account, so the household's mix moves as if bonds were spent. The exchange
  is untaxed and is not a withdrawal. (2026-12-14)

## 11. Outcomes of a Life

- **REQ-MC-11.1** Every Projection Life records its available funds, countable wealth and
  cumulative inflation at the first of each candidate month. Every Retirement Life records: whether it was bankrupt, and if so its month and Years Short;
  every Forced Equity Sale's month and amount; its lowest Funded Ratio and that month; whether it
  was a Stress-free Life; investable wealth at each year end; and the year's taxes, healthcare
  costs and credit received.
- **REQ-MC-11.2** Year-end values are recorded in nominal dollars with the Life's cumulative
  inflation, so any can be deflated to today's dollars.

## 12. The financial independence test

### Candidates

- **REQ-MC-12.1** Candidate Retirement Dates are the first of each month from the configured search
  start to the configured search end. (Search start default: the first of the month on or after
  the primary Person's 55th birthday, Dan, 2026-12-13.)

### Passing

- **REQ-MC-12.2** A candidate **passes** at a tested pair under an Assumption Set when, across the
  Retirement Lives of a Future set for that candidate and pair: the share of bankrupt Lives is at
  most the configured maximum failure rate, and the share of Stress-free Lives is at least the
  configured stress-free share — under both stock–bond correlation values (REQ-MC-5.8) — and every
  historical replay passes (REQ-MC-12.7). (Dan, 2026-11-04: "I'd be comfortable with a strategy
  that produced 10% bankruptcies as long as the 25% percentile was relatively stress free.")

### The Requirement

- **REQ-MC-12.3** For each candidate, the **Projected Split** is the available funds and locked funds,
  in today's dollars, of the validation set's Projection Life whose countable wealth at that
  candidate is the median (on a tie, the lowest *n*).
- **REQ-MC-12.4** For each candidate, under an Assumption Set:
  - the **Available Requirement** is the least available amount at which the candidate passes,
    with the locked amount held at the Projected Split's locked funds;
  - the **Total Requirement** is the least total at which the candidate passes, with available and
    locked amounts in the Projected Split's proportion.

  Where the Projected Split's locked funds are zero, the two are equal. Each is the least amount
  on a grid of the configured step, from zero to the configured ceiling, at and above which every
  grid amount passes. A candidate that does not pass at the ceiling has no Requirement and is
  reported as unreachable. Every grid amount that fails above a passing one is reported.
  - *Why a grid:* more money does not always pass — a cliff in the ACA credit, a surcharge tier
    or the passive-loss phase-out can make a larger amount fail. A search that assumes otherwise
    can stop on the wrong side of one. (2026-12-17)
  - *Why two figures:* before 59½ the bridge years can be paid only from available funds; the rest
    of retirement is paid from everything. Money locked in an IRA does not carry the bridge, and a
    large bridge fund does not make up for thin IRAs. One line would pass the second case.
    (2026-12-17)
- **REQ-MC-12.5** A household position **meets** a candidate's Requirement when its available funds
  are at least the Available Requirement and its countable wealth at least the Total Requirement,
  in today's dollars.
  - *Why:* meeting both lines approximates passing; it does not prove it for a split unlike the
    Projected Split. The position test (REQ-MC-12.10) simulates the household's actual split.
    (2026-12-17)
- **REQ-MC-12.6** The Requirement is searched on the validation Future set, of at least the configured
  number of Lives. At each Requirement the bankruptcy and Stress-free shares are measured once on
  the test Future set and reported with their standard errors beside the validation figures. A
  test share is reported as failing only when it misses its threshold by more than two standard
  errors.
  - *Why:* the search stops at the least passing amount, so the validation shares sit at their
    thresholds by construction. Fresh Futures would miss them about half the time by chance alone;
    that is noise, not a finding. (2026-12-17)

### Historical replays

- **REQ-MC-12.7** For each candidate and tested pair, each configured replay start month whose
  history covers at least the configured minimum window gives one Retirement Life. It starts from the state at the candidate of the validation set's Projection
  Life whose countable wealth there is the median (on a tie, the lowest *n*), rescaled as in
  REQ-MC-6.2, and from the candidate onward lives the historical Future beginning at the replay
  start month, for as many months as history holds or until the Horizon. A replay passes when the
  Life is not bankrupt within the window and its Funded Ratio at the window's end is at least the
  configured minimum. (2026-12-13)

### The household's path

- **REQ-MC-12.8** Each Projection Life of the test Future set **crosses** at the first candidate at
  which its own available funds and countable wealth, deflated by its own inflation, meet that
  candidate's Requirement (REQ-MC-12.5); a Life that meets none does not cross. The share of Lives
  that have crossed by each candidate is the household's chance of being over the curve by then.
  - *Why the test set:* the Requirement and the Projected Split come from the validation set; the
    path is measured on Futures they never saw. (2026-12-17)

### The position check

- **REQ-MC-12.9** The Start State's available funds and countable wealth, in today's dollars, are
  compared with every candidate's Requirement. The report names the earliest candidate whose
  Requirement they already meet, with no further growth or saving.
- **REQ-MC-12.10** When the first of the month after the as-of date is a candidate, the Run also
  tests retiring on it as the household stands: Retirement Lives start there from each Projection
  Life's own state, not rescaled, and the candidate passes or fails by REQ-MC-12.2, reported on
  the validation and test sets. (Dan, 2026-12-17: "If, every saturday night, after updating my
  finances for the week, I run it and check the new curve in the morning, that suffices.")

### Which forecast decides

- **REQ-MC-12.11** The curve is the Requirement found under the Assumption Set the configuration
  names as deciding (the most cautious). Every other Assumption Set in the Run is searched the
  same way and its Requirement reported beside it. (Hobson's proposal; Dan, 2026-12-13: "That's
  fine")

### Sensitivities

- **REQ-MC-12.12** Under the deciding set, the report also gives the Requirement: with scheduled
  rather than payable Social Security; with the spouse's income stream included; and under each
  alternate rules set (REQ-MC-4.5); and with parameter uncertainty on (REQ-MC-5.7). None of these
  changes the curve.

### Checking the approximation

- **REQ-MC-12.13** For each candidate, the test set's Projection Lives at the 10th, 50th and 90th
  percentiles of countable wealth there are retired on it from their own state, not rescaled,
  and judged by REQ-MC-12.2. Each result is reported beside whether that Life meets the
  Requirement (REQ-MC-12.5), so any disagreement between the two shows. (2026-12-17)

## 13. Runs and results

- **REQ-MC-13.1** Results are written to a database separate from SonOfLeo's. Nothing a Run writes
  goes to SonOfLeo's database. (2026-07-26)
- **REQ-MC-13.2** Every Run records a header: its start instant, the as-of date, the stored Start
  State, the household configuration, the rules data version, each Assumption Set, the market
  history file's version, the Future sets and the number of Lives in each, the policy and its
  parameters, the code version, and the model version (REQ-MC-13.3). (2026-07-26)
- **REQ-MC-13.3** The model version has a major and a minor number. A change to the rules the model
  applies (what a Life does) raises the major number; anything else, the minor. Results are
  compared only within a major version. A policy from an earlier major version is never trusted on
  its old score; it may only be re-scored. (2026-11-04)
- **REQ-MC-13.4** Re-running a recorded Run's inputs under the same model version reproduces its
  results exactly.
- **REQ-MC-13.5** Results may be truncated and regenerated; they carry no history the system
  depends on.

## 14. The report

All amounts are in today's dollars.

- **REQ-MC-14.1** For each candidate, under the deciding Assumption Set and each other set: the
  Available Requirement and Total Requirement, or that the candidate is unreachable; the Projected
  Split; and, at the Requirement, the bankruptcy share with its standard error, the Stress-free
  share, the median Years Short among bankrupt Lives, each replay's result, and the validation and
  test figures. The sensitivities (REQ-MC-12.12). The Start State's investable wealth by tax
  treatment.
- **REQ-MC-14.2** A chart over the candidates, under the deciding set: the Available Requirement and
  the Total Requirement, and the test set Projection Lives' available funds and countable wealth
  at the 10th, 25th, 50th, 75th and 90th percentiles.
- **REQ-MC-14.3** The household's path (REQ-MC-12.8): the share of Lives crossed by each candidate,
  and the candidates by which a quarter, half and three quarters have crossed.
- **REQ-MC-14.4** The position check (REQ-MC-12.9, REQ-MC-12.10).
- **REQ-MC-14.5** For the candidate by which half the Projection Lives have crossed, a chart of the
  Retirement Lives' countable wealth at each year end at the 10th, 25th, 50th, 75th and 90th
  percentiles, at that candidate's Total Requirement.
- **REQ-MC-14.6** Percentiles are computed as an inclusive linear interpolation (the definition
  spreadsheets call PERCENTILE.INC).
- **REQ-MC-14.7** Every threshold, parameter and Assumption Set value the Run used is printed in the
  report. (Dan, 2026-11-04: "those need all be config that I can change.")
- **REQ-MC-14.8** Every value the Start State lacked and the Run filled (REQ-MC-2.7) and every
  Assumption Set value filled from another set (REQ-MC-5.2) is named in the report.

## Waived from testing

| ID | Reason | Approved |
|---|---|---|
| REQ-MC-2.3 | The simulator calls only read routes; enforced by code review. | |
| REQ-MC-13.1 | Enforced by configuration: the results database's connection is a separate environment variable from SonOfLeo's. | |

## Unenforceable

| ID | Why | Approved |
|---|---|---|

## Withdrawn

| ID | Text | Reason |
|---|---|---|

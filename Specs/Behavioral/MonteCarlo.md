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
writes only to its own results schema, `montecarlo`. A human reads the results and, if they act, records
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
  configuration). Both Persons are alive and filing jointly until then. (2026-11-04) A Life's
  last month is the last that begins before the Horizon birthday. (2026-12-18)
- **Bankrupt.** A Retirement Life is bankrupt in the first month the household cannot meet that
  month's required outflows (REQ-MC-7.6) from the withdrawals REQ-MC-9.8 permits. A month is
  judged on its outflows including that month's tax instalment; December's true-up
  (REQ-MC-7.9), when owed, is a December outflow. The tax on a withdrawal the annual plan did not
  foresee is not grossed up in its month: it falls to December's true-up. No withdrawal carrying
  additional tax is ever permitted. A bankrupt Life stops.
- **Years Short.** For a bankrupt Life: the time from the month it became bankrupt to the
  Horizon, in years, rounded half up to one decimal. Zero for a Life that reaches the Horizon.
- **Floor.** The household's required spending, as scheduled Floor Lines and Lump Sums (§3).
- **Net Need.** For a year: the Floor Lines plus healthcare costs (§8), less rent and Social
  Security receivable in that year. Lump Sums are not part of it. Never negative.
- **Equity Peak.** In a Life, the highest value the cumulative stock-return index has reached in
  any month from the as-of date up to and including the current one. A Retirement Life carries
  the index history of the Projection Life it starts from.
- **Drawdown.** In a month, the fall of the cumulative stock-return index below its Equity Peak,
  as a fraction of the Peak.
- **Forced Equity Sale.** A month after the Retirement Date in which the household's total equity
  holdings are reduced, net of equity bought in the same month, to fund outflows, while the
  Drawdown is deeper than the configured drawdown depth. An exchange inside a tax-deferred
  account that keeps the household's equity unchanged is not a sale of equity (REQ-MC-10.4).
  Only equity in the Portfolio less the HSA counts, and only equity the bucket rule spends
  (REQ-MC-10.4): stocks it spends because the cash and bond buckets cannot fund the outflow.
  Equity sold for any other reason is not a Forced Equity Sale: the HSA's payments, and the
  part of a withdrawal that an account pays in stocks because it holds too little of the class
  the bucket rule spends and that no exchange mirrors. A sale because the cash and bond buckets
  ran dry counts, whatever the household's wealth. Nor is the tax withheld from a planned
  withdrawal's excess or an RMD top-up (REQ-MC-9.14): it is part of a self-funded planned move,
  not equity sold to fund outflows, and that move's stock sale and reinvestment are left out of
  the test on both sides. (Hobson, under Dan's ruling, 2026-12-19: the
  HSA is outside the buckets by design (REQ-MC-10.1), and the Forced Equity Sale exists to catch
  the buckets failing. Dan, 2026-12-19, of a household failing on equity sales at a liquid
  amount well above any plausible Requirement: "Automatic W".)
- **Funded Ratio.** In a month: the Portfolio, with each tax-deferred balance reduced by the
  configured tax rate on withdrawal, divided by the present value of the remaining Floor Lines,
  Lump Sums and healthcare costs to the Horizon, less rent and Social Security. The flows start
  at their levels in the Life in that month: the Floor Lines and Lump Sums as the Life has
  inflated them, healthcare as below, and each Person's Social Security
  benefit — for a Person not yet entitled, the primary insurance amount projected to entitlement
  at the Assumption Set's expected inflation plus the real-wage differential. Only their growth
  from the month onward is deterministic, the same for every Future: flows indexed to prices
  grow at the Assumption Set's expected inflation; healthcare grows at expected inflation plus
  the medical trend and is taken at full premium, with no premium tax credit and no
  income-related surcharge; Social Security is the payable benefit (REQ-MC-7.3; the scheduled benefit in the
  scheduled-benefits sensitivity, REQ-MC-12.12, 2026-12-19) as a flow indexed
  to prices; fixed nominal flows stay fixed. Every flow is discounted at the nominal rate
  (1 + real discount rate) × (1 + expected inflation) − 1. When the present value is zero or
  less, the Life is fully funded and passes any minimum. (2026-12-17) The ratio is measured at
  each month's end, on the flows of the months after it; the nominal rate is applied monthly as
  (1 + rate)^(1/12) − 1. (2026-12-18)
  - *Healthcare in the present value*, for each Person on their own dates: before the month the
    Person's Medicare begins (REQ-MC-8.4), the marketplace premium at full price, the Life's
    age-21 benchmark premium in the month times the rules data's age-curve ratio for the Person's
    age in each later month (as REQ-MC-8.2 rates it); from that month, the Medicare Part B and
    Part D premiums with no surcharge and the Person's supplemental coverage; and the Person's
    out-of-pocket costs throughout. Each starts at its level in the Life in the month (a premium
    the Person does not pay yet at the level the Life's rules give it in the month) and grows from
    there at expected inflation plus the medical trend. (Hobson, 2026-12-20, answering build report
    §7 Q8; replaces "this month's healthcare, grown for life".)
  - *Why:* a ratio that leaves out healthcare and tax, and counts tax-deferred money at face value,
    is easiest to pass in the marketplace years, when it should be hardest. (2026-12-17)
- **Stress-free Life.** A Life that is not bankrupt, with no Forced Equity Sale, and whose Funded
  Ratio is never below
  the configured minimum (K) in any month from the Retirement Date to the Horizon.
- **Portfolio.** The Life's investment accounts, household cash (REQ-MC-2.5), and the HSA. No
  property. (Named so as not to be confused with SonOfLeo's investable wealth, Reporting
  REQ-RPT-8.4, which is net worth less the residence's equity.)
- **Countable wealth.** The Portfolio except the HSA. (Dan, 2026-12-17: "Don't count HSA as
  available")
- **Holding.** One line of an Investment Account: a Security, its quantity and value, and its
  cost basis.
- **Account kind.** Each Investment Account's kind, from the household configuration
  (REQ-MC-2.8): brokerage, employer plan, IRA, Roth IRA, Roth employer plan, or HSA.
  Tax-deferred accounts are the employer plans and IRAs.
- **Available funds.** On a date, for a Retirement Date: the part of countable wealth that can be
  withdrawn on that date with no additional tax on early withdrawal — household cash; the
  brokerage; the employer plan the configuration names as the primary Person's last (REQ-MC-3.6),
  and the designated Roth account in that same plan (the Roth employer plan the configuration names
  for the primary Person's Roth deferrals), when the Retirement Date falls in or after the calendar
  year that Person turns 55 and the plan permits partial withdrawals after separation (the rule of
  55, which reaches nothing else; REQ-MC-9.11); Roth IRA contribution basis; and every account
  whose owner has reached 59½. Each account is judged by its own owner's age. Available funds are
  counted after any rollover the policy makes at the Retirement Date. (Dan, 2026-12-17: "at age 55,
  the only available funds are my brokerage account, my current 401(k), and the principle in my
  Roth IRA. At 59.5, everything is available.")
- **Locked funds.** Countable wealth that is not available funds.
- **Requirement.** For a candidate Retirement Date: its Available Requirement and Total
  Requirement (REQ-MC-12.4).
- **Percentile Life.** Of a set of Lives ranked by a value at a candidate, ascending, the *p*th
  percentile Life is the one at rank ⌈*p* × N / 100⌉ (rank 1 at least), N the number of Lives.
  Lives with equal values rank by *n*, lowest first. The **median Life** is the 50th percentile
  Life. (Percentiles of values, as opposed to the choice of a Life, follow REQ-MC-14.6.) Lives
  are ranked by countable wealth in today's dollars, each deflated by its own inflation. (2026-12-18)

## 2. Start State

- **REQ-MC-2.1** The Start State is read from SonOfLeo as of a given date through its existing
  read routes, and only those: the Persons, every active Investment Account with its latest
  snapshot on or before the date (tax treatment, owners, each line's Security, Benchmark,
  investment type, market value and reported cost basis, the account's contribution basis, and
  the line's reported lots where the snapshot has them), the balance of each ledger cash account
  and each ledger liability, and each Property's use. Balance Accounts are not read in version 1.
  (2026-12-14) An active Investment Account with no snapshot on or before the date is counted at
  zero, and the report names it. (2026-12-18)
- **REQ-MC-2.2** The Start State is stored whole, as read, with the Run (§13). A Run is explained
  by the Start State it stored, never by re-reading SonOfLeo for its as-of date.
  - *Why:* an as-of read is not repeatable. Snapshots are re-recorded and journal entries are
    back-dated, so the same date can read differently a week later. (2026-12-14)
- **REQ-MC-2.3** Reading the Start State changes nothing in SonOfLeo.
- **REQ-MC-2.4** Every Investment Account line maps to one asset class — stocks, bonds or cash —
  by the household configuration's mapping: by Benchmark, and for a line whose Security has no
  Benchmark, by investment type. A line that maps to nothing fails the Run before any Life is
  simulated, with an error naming the account and Security. (2026-12-14)
- **REQ-MC-2.5** Which ledger cash accounts count as household cash, and which ledger liabilities
  are settled from it at the start, are named in the household configuration. Every other ledger
  liability must be named by a Loan (REQ-MC-3.16) or explicitly excluded. A ledger cash account or
  liability that is not classified fails the Run, naming the account.
  - *Why:* cash held for the rental, or in transit, is not money the household can spend, and a
    debt nobody classified is a debt nobody pays. A new account must be classified, not silently
    counted or dropped. (2026-12-14)
- **REQ-MC-2.6** A taxable line's cost basis is its reported cost basis. A taxable line with no
  reported cost basis fails the Run before any Life is simulated, naming the account and
  Security, except a line that maps to cash, whose cost basis is then its market value: a
  money-market fund holds its price, and institutions report no basis for it. (Hobson,
  2026-12-20, on the first real-data validate.) Its holding period comes
  from its reported lots when the Start State has them. Without lots, shares held at the start are
  treated as held long-term from twelve months after the as-of date.
- **REQ-MC-2.7** A Roth account's contribution basis is the account's contribution basis in the
  Start State. When it is absent, the Roth account's contribution basis is zero and the Run's
  report says so, naming the account.
- **REQ-MC-2.8** The household configuration gives each Investment Account's kind (§1). Every
  account whose SonOfLeo tax treatment is taxable is of kind brokerage, and all of them together
  are the **brokerage**: one account for the policy, the buckets and tax. An account with no kind,
  or a kind at odds with its tax treatment, fails the Run before any Life is simulated, naming the
  account. An Investment Account none of whose owners is the primary Person or the spouse is not
  the household's money: it is left out of the Portfolio, needs no kind, and the Run's report names
  it. (2026-12-18)
- **REQ-MC-2.9** A brokerage sale's cost basis is the holding's average cost per share (cost basis
  over quantity). Its holding period is first in, first out: the shares sold are the oldest held.
  Among the brokerage's holdings of the asset class a sale reduces (§10), the holding with the
  least unrealised gain as a fraction of its value is sold first, in every year.
  - *Why average cost:* it is the basis fund holdings report. Choosing which lots to sell is an
    optimisation for a later version. (2026-12-14)

## 3. Household configuration

The household configuration is a file read at run time. Every value in it is stored with the Run
(§13). This section lists what it must say; its format is the build's to design.

The build designs the format and writes, as part of the build, an exemplar configuration with
invented Persons, balances, income and spending, which documents the format and is what tests
use. The real configuration is never available to the build. (2026-12-17)

### General

- **REQ-MC-3.1** A household configuration that is missing a required item, or carries an item the
  simulator does not recognise, fails the Run before any Life is simulated, naming the item.
- **REQ-MC-3.2** The household configuration names the primary Person and the spouse, by Person
  name. Each must exist in the Start State; their birthdates come from SonOfLeo, never from the
  configuration.
- **REQ-MC-3.3** Amounts given "in today's dollars" are in the as-of date's dollars. A
  price-indexed amount charged or received in a month (a Floor Line, a Lump Sum before or after the
  Retirement Date, a healthcare premium, supplemental coverage or out-of-pocket cost, the spouse's
  income) is grown by the Life's cumulative inflation from the as-of date through that month, the
  month's own inflation included. (2026-12-18)

### Income and saving while working

- **REQ-MC-3.4** Before the Retirement Date, the household's spending is not modelled: it is paid
  from earnings. What is modelled is what earnings put into the investment accounts
  (REQ-MC-3.5 to 3.10). The primary Person **works** in a month when the month begins before the
  Retirement Date. Salary, contributions, bonuses and grants stop at the Retirement Date, except
  the annual employer contribution earned by working in December (REQ-MC-3.6). (2026-12-14)
- **REQ-MC-3.5** Base salary is an annual amount with its effective date and an annual raise,
  applied each January after it. It is paid in twelve equal monthly parts. Before its effective
  date, base salary is the configured amount: no raise is applied backwards. (2026-12-18)
- **REQ-MC-3.6** The configuration names the primary Person's employer plan and whether it permits
  partial withdrawals after separation. Contributions to it are: employee deferrals as
  percentages of base salary, pre-tax and Roth; a bonus deferral percentage (default zero),
  deducted from the bonus and contributed pre-tax; an employer match, a schedule from the
  employee's deferral percentage to an employer percentage of the same pay; and an annual
  employer contribution, a percentage of the year's base salary up to a configured pay cap, the
  percentage chosen by configured bands of the Person's age plus years of service on January 1,
  paid in the configured month of the next year when the Person works in December of the year —
  even when the Retirement Date falls before that month. A
  Person's employee contributions in a calendar year stop at the rules data's deferral limit for
  that Person's age. Contributions count against the limit in date order; within a pay period,
  pre-tax before Roth; a bonus deferral counts when the bonus is paid. The match is computed on
  the deferrals actually made. A catch-up contribution (the part of the limit the rules data
  allows for age) is Roth when the Person's prior-year wages exceed the rules data's Roth
  catch-up wage threshold. (2026-12-17) Roth deferrals go to the Roth employer plan the
  configuration names and add to its contribution basis. The match schedule is steps: a deferral
  percentage earns the employer percentage of the highest schedule point at or below it; the bonus
  deferral earns no match. An age-plus-service band includes its lower bound and excludes its
  upper bound; age and service count completed whole years on January 1. In the bonus month the
  month's salary deferrals count against the limit before the bonus deferral. Prior-year wages for
  the Roth catch-up test are the base salary paid in that year plus that year's bonus and vesting
  proceeds, gross; for the year before the as-of year, the configured base salary in force for that
  year plus that year's bonus. A catch-up that must be Roth when the employer plan has no Roth
  account is not made. (2026-12-18) In the as-of year, the deferrals made before the as-of date count against
  that year's limit: each month of the year before the as-of month (the as-of month is simulated
  whole, REQ-MC-6.1) is taken as paid at the configured base salary in force, with the configured
  pre-tax, Roth and bonus deferral percentages, in date order as above. (2026-12-18)
- **REQ-MC-3.7** Other contributions are given per account as a monthly amount with an indexation
  (fixed nominal, or consumer prices), and as dated lump contributions. An HSA's contribution may
  instead be given as the rules data's annual limit for the household's coverage and the account
  holder's age, less a configured annual employer amount, the employer amount and the rest each
  paid in twelve equal monthly parts. The employer amount is in today's dollars, indexed by
  consumer prices to January 1 of each year after the as-of year (the as-of year's is the configured
  amount), and fixed within the year. (2026-12-18)
- **REQ-MC-3.8** The bonus is a percentage of the previous calendar year's base salary, paid in the
  configured month of each year in which the primary Person works in that month.
- **REQ-MC-3.9** A stock grant has a grant date, a value at grant, and a vesting date; it is cashed
  out on its vesting date. Grants outstanding at the as-of date are listed with their value on the
  as-of date; a further grant of the configured value (fixed nominal) is made on the configured
  day of each year while the primary Person works, vesting on the same day after the configured
  number of years (default 3), all at once. A grant's value at vesting is its value at
  grant (or on the as-of date) multiplied by the growth of the Future's stock total-return index
  over the time between. A grant vests only when the primary Person works in its vesting month;
  otherwise it is forfeited. (Dan, 2026-12-17: "Assume it all goes poof when I quit.")
- **REQ-MC-3.10** Bonus and vesting proceeds, after any bonus deferral (REQ-MC-3.6), are taken net
  at the configured take-home rate. In each
  calendar year, the configured spending allowance (in today's dollars, indexed by consumer
  prices) is kept back from the year's net proceeds in the order they arrive; the rest is
  contributed to the brokerage in the month received. A year's proceeds below the allowance
  contribute nothing. The take-home rate is net of the household's final tax on the proceeds, not of
  withholding. (2026-12-17) The allowance is indexed to January 1 of each year by consumer prices from
  the as-of date; for the as-of year, by the as-of inflation rate back from the as-of date. Proceeds
  paid in the as-of year before the as-of date count against that year's allowance. (2026-12-18)
- **REQ-MC-3.11** New money while working buys each account's configured target mix. No holding is
  sold to rebalance while working. (2026-12-14) New money in the brokerage buys a holding per asset
  class. (2026-12-18)
- **REQ-MC-3.12** The spouse's income is excluded from the test. The configuration may give it as
  an income stream for the spouse-income sensitivity (REQ-MC-12.12) only: a monthly amount with
  an indexation and an end. In that sensitivity it offsets Net Need and is taxed as wages. (Dan,
  2026-11-04: "I don't really want to rely on it.") The amount is in today's dollars (REQ-MC-3.3),
  indexed as configured from the as-of date. (2026-12-18)

### The Floor

- **REQ-MC-3.13** A Floor Line has a name, a monthly amount in today's dollars, an indexation
  (consumer prices or fixed nominal), a start (a date, or the Retirement Date) and an end (a
  date, the Retirement Date, or none). It is charged in every month from its start to its end,
  inclusive, that falls on or after the Retirement Date. (2026-11-04)
  - *Why:* fixed nominal is for payments set by contract, which inflation does not move; every
    other cost rises with prices. (2026-11-04)
- **REQ-MC-3.14** A Lump Sum has a name, an amount in today's dollars indexed by consumer prices, a
  month, and a funding: 'Earnings' (not modelled) or 'Portfolio' (withdrawn by the policy in its
  month). Before the Retirement Date a Portfolio Lump Sum is sold from the brokerage, and the tax
  on its gains is working life's; whatever the brokerage cannot cover is paid from earnings (not
  modelled). From the Retirement Date every Lump Sum is Portfolio-funded, whatever its
  configured funding, since there are no earnings. Lump Sums are not part of Net Need, so they
  do not size the buckets; they are part of the Funded Ratio's present value. (2026-12-17)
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
  configuration. The primary Person's earnings for the as-of year, and for each later year
  before the Retirement Date's year, are assumed at the configured level (default: the wage base
  each year). For the Retirement Date's year they are that year's wages modelled before the
  Retirement Date (REQ-MC-7.10) with the employee's pre-tax plan deferrals (from salary and from
  the bonus) added back, capped at the year's wage base; after it, zero. The spouse's
  record is as configured, with no future earnings. (2026-11-04) The primary Person's configured
  earnings record ends with the year before the as-of year. The configured level is the wage base,
  or an amount in today's dollars indexed by the wage index and capped at the wage base. (2026-12-18)
  Wherever this requirement takes the primary Person's earnings from modelled wages, pre-tax plan
  deferrals are added back: they are covered wages (42 USC 409(i)(1) keeps in wages "any employer
  contribution under a qualified cash or deferred arrangement (as defined in section 401(k))",
  which an elective deferral is, IRC 402(e)(3)). Contributions to the Person's own HSA are not
  added back. REQ-MC-7.10's income for tax is unchanged. (Hobson, 2026-12-20, answering build
  report §7 Q7.)
- **REQ-MC-3.20** Each Person's claiming age is configured. A Person's benefit begins in the month
  the rules data's claiming-age rules give for that age (rules data §8.5). A Person with no
  earnings record receives the spousal benefit only.

### Carried from working life

- **REQ-MC-3.21** The configuration gives, as of the Retirement Date: the rental's unused suspended
  losses, the capital loss carryforward, and the HSA's unreimbursed qualified expenses. Each
  defaults to zero. (2026-12-17)

### Policy and test parameters

- **REQ-MC-3.22** The following are configuration, not code. (Dan, 2026-11-04: "those need all be
  config that I can change. I don't want to marry any of them now.")
  - the FI test's thresholds (REQ-MC-12.2) and the two stock–bond correlation values
    (REQ-MC-5.8);
  - the deciding Assumption Set (REQ-MC-12.11);
  - the policy's parameters (§9);
  - the search range and the candidate months (REQ-MC-12.1); the grid's bands (default: a $25,000
    step up to $1,000,000, then a $50,000 step to the ceiling), its ceiling, and the Available
    search's ceiling (default: the ceiling) (REQ-MC-12.4);
  - the search's confirmation count, a whole number of zero or more (default 2) (REQ-MC-12.4);
  - the annual plan's method (REQ-MC-9.2);
  - the number of Lives in each Future set (REQ-MC-12.6);
  - the replay start months and minimum window (REQ-MC-12.7);
  - the real discount rate and the tax rate on withdrawal used by the Funded Ratio;
  - the take-home rate (REQ-MC-3.10);
  - the medical trend over consumer prices (default: the rules data's Part B trend, §10.1);
  - the chained-CPI gap (REQ-MC-4.2): default 0.2 percentage points a year, the average
    difference between December-to-December changes in CPI-U and chained CPI-U, 2001–2023
    (Bureau of Labor Statistics, "Frequently Asked Questions about the Chained Consumer Price
    Index for All Urban Consumers (C-CPI-U)", question 8);
  - the inflation rate at the as-of date (REQ-MC-5.1): default the latest published 12-month
    change in CPI-U (not seasonally adjusted) for a month before the as-of date;
  - the fat-tail degrees of freedom (default 5), which must exceed 2 (2026-12-18), and the
    parameter-uncertainty standard deviations (REQ-MC-5.7);
  - the drawdown depth (§1, Forced Equity Sale) and the Funded Ratio minimum K (§1, Stress-free
    Life);
  - the cash and bond buckets' years (REQ-MC-10.1);
  - the ACA cap's margin (REQ-MC-9.7) and the ordinary bracket the bracket fill reaches
    (REQ-MC-9.5);
  - the household's HSA coverage tier, self-only or family (REQ-MC-3.7);
  - the primary Person's service start date with the employer, for the annual employer
    contribution's years of service (REQ-MC-3.6);
  - the age-21 benchmark marketplace premium for the household's rating area, in today's dollars
    (REQ-MC-8.2);
  - optionally, a real-wage differential overriding the rules data's (REQ-MC-4.2).

### Privacy

- **REQ-MC-3.23** The household configuration's location is supplied to the Run by the operator,
  as an argument or environment variable. No path to it, and no value from it, is written in
  source, in configuration committed to the repository, or in tests.

## 4. Rules data

Public law as year-keyed data, with the rule that carries each value forward into simulated years.
Version 1's rules data, with a source for every value, is `Specs/Data/MonteCarloRules.md`.

- **REQ-MC-4.1** Every tax, benefit and premium parameter the simulator uses (federal brackets,
  deductions, capital-gains brackets, the net investment income tax, Social Security taxation
  thresholds, state rate and deduction, Social Security bend points, wage base, cost-of-living
  rule and claiming adjustments, RMD age and divisors, early-withdrawal rules, plan deferral and
  HSA contribution limits, rental depreciation, ACA applicable
  percentages and poverty line, the benchmark premium's age curve, Medicare premiums and IRMAA
  tiers, and the Trustees' payable-benefit fractions) is
  rules data: a value per year for the years law has set, and a projection rule for the years
  after.
- **REQ-MC-4.2** A projection rule is one of: indexed by the Life's consumer-price inflation;
  indexed by consumer-price inflation less a configured gap (for chained-CPI indexing); indexed by
  the Life's wage index (its consumer-price inflation plus the rules data's real-wage differential,
  since a Future carries no wage series); frozen at its last value; a scheduled value per year set in law; or grown
  at a configured trend over inflation. Each carries its rounding rule. Over a period of *t*
  years in which the Life's consumer-price index grows by a factor F, the chained index grows by
  F ÷ (1 + gap)^*t*, the wage index by F × (1 + differential)^*t*, and a trend by
  F × (1 + trend)^*t*. (2026-12-13)
  - *Why:* law indexes each threshold differently, and some it never indexes. Inflating everything
    by one factor was the previous simulator's approximation, and it is wrong at exactly the
    thresholds that matter (Social Security taxation, the investment income tax). (2026-12-13)
- **REQ-MC-4.3** A threshold is projected from its own last known value. It is derived from
  another value only where law derives it and the rules data's row says so (for example, Social
  Security's bend points and wage base from the wage index, the married IRMAA thresholds from
  the single ones, IRMAA surcharges as multiples of the premium). A row whose projection states
  its own method or period (the cost-of-living adjustment, for one) follows the row. For every
  other row: a value for a year law has set is used as it stands; for a later year *Y*, with *L*
  the last year law has set, the value is the year-*L* value times the growth of the rule's
  index over the *Y* − *L* years ending on January 1 of *Y*, rounded once by the rule's
  rounding. For any part of that period before the as-of date, the configured inflation rate at
  the as-of date (REQ-MC-3.22) stands in for the Life's consumer-price inflation, since a Future
  holds no past prices; the chained gap, the real-wage differential or the trend still applies
  to it. (2026-12-17)
  - *Why from the last known value, rounded once:* law indexes each year's amount from a fixed base
    and rounds the result; rounding a rounded value year after year drifts. (2026-12-17)
- **REQ-MC-4.4** Rules data carries a version, and the version is stored with the Run.
- **REQ-MC-4.5** A Run may name an alternate rules set to run beside the current one, for a
  what-if (REQ-MC-12.12). The Requirement always uses the current rules set.

## 5. Futures

- **REQ-MC-5.1** A Future is a monthly path of four series: stock total return, bond total return,
  cash return and inflation. Each month, the stock and bond log returns and the inflation shock are
  drawn jointly from a multivariate normal distribution parameterised by an Assumption Set
  (REQ-MC-5.2); the correlations apply to these draws. A month's inflation is its mean plus the
  persistence times the previous month's deviation from the mean, plus the month's shock. The
  deviation before the first month is the configured inflation rate at the as-of date (REQ-MC-3.22)
  less the expected rate, each converted to a monthly rate (REQ-MC-5.3). A month's cash return is
  the month's inflation plus the Assumption Set's monthly real cash spread. (2026-12-17)
  - *Why:* Treasury bill yields follow inflation. Cash drawn around a fixed nominal mean would pay
    1970s savers a normal rate through a decade of high inflation. (2026-12-17)
- **REQ-MC-5.2** An Assumption Set names its source and date and gives: for stocks and bonds, an
  expected annual return (stating whether geometric or arithmetic), an annual volatility and an
  income yield; for cash, an expected annual return; for inflation, an expected annual rate, its
  annual volatility (the volatility of a year's inflation, as forecasters publish it) and its
  monthly persistence; and the correlations among the stock,
  bond and inflation draws. The real cash spread is cash's expected return less inflation's. A
  value the source does not publish is filled from a named other set or a named outside source
  and marked as filled. After any override (REQ-MC-5.8), the correlation matrix must be positive
  semidefinite; one that is not fails the Run before any Life is simulated, naming the set and the
  override. (2026-12-17)
- **REQ-MC-5.3** Annual parameters become monthly ones as follows, with A an arithmetic annual mean,
  G a geometric annual mean and σ the annual volatility: the annual log variance is
  s² = ln(1 + σ²/(1 + A)²); the annual log mean is ln(1 + A) − s²/2. For a geometric mean, A is
  not given: A and s² are solved together from (1 + A) = (1 + G)·e^(s²/2) and
  s² = ln(1 + σ²/(1 + A)²), by iteration until both change by less than 10⁻¹², and the annual
  log mean is then ln(1 + G). The monthly log mean and log variance are the annual ones divided
  by 12. A golden-value test pins the solution for a stated G and σ. Inflation's
  monthly deviation has the stationary variance that makes a year's inflation (the sum of twelve
  monthly rates) have the annual variance: with φ the persistence and σ the annual volatility,
  v = σ² / (12 + 2·Σ_{k=1..11} (12 − k)·φ^k); the monthly shock variance is v·(1 − φ²).
  - *Why:* persistent monthly deviations add up within a year. Treating the published annual
    figure as twelve independent months would make simulated years' inflation swing about
    1.7 times as much as the forecast says at historical persistence. (2026-12-17)

  Inflation's expected annual rate r, and the real cash spread, become monthly rates as
  (1 + r)^(1/12) − 1. An income yield becomes monthly as the annual yield ÷ 12. A test generates
  enough months to measure each series' monthly log mean and log variance, and its pairwise
  correlations, within four standard errors of each estimate. (2026-12-17)
- **REQ-MC-5.4** Future *n* of a Future set is generated from a seed determined by the set and
  *n* alone. The same set, *n* and Assumption Set give the identical Future on every run, on every
  machine, whatever else the Run contains. The random number generator and the algorithm that
  turns its output into normal (and Student-t) draws are fixed by the build, named in the code
  version, and pinned by golden-value tests: a stated seed gives stated draws. (2026-11-04)
- **REQ-MC-5.5** Every Life simulated against Future *n* of a set — whatever its Retirement Date,
  policy or rules set — experiences the identical Future. (Dan, 2026-11-04: "I had all models run
  against the same fabricated years. Model A's 2043 was the same as model B's.")
- **REQ-MC-5.6** There are three disjoint Future sets: training, validation and test. No seed is in
  two sets. (2026-11-04)
- **REQ-MC-5.7** The generator is one of several behind a single interface. Version 1 has the
  lognormal generator and the historical replay (REQ-MC-5.9). Two switches, off by default:
  - **Fat tails:** the joint draw is multivariate Student-t with the configured degrees of freedom
    (default 5), scaled so that each series' variance and the correlations equal the normal
    draw's.
  - **Parameter uncertainty:** each Future draws its stock and bond expected annual returns once,
    at its start, each from a normal distribution centred on the Assumption Set's value with the
    configured standard deviation; the Future then uses them throughout.

  (2026-12-13)
- **REQ-MC-5.8** A Run may override the stock–bond correlation. The FI test is run under the two
  configured values, one negative and one positive (REQ-MC-12.2). (2026-12-13)
  - *Why:* stocks and bonds fell together in 2022 and through the 1970s, and hedged each other
    from about 2000 to 2021. Which regime holds over a retirement is unknowable, so the date must
    survive both. (2026-12-13)
- **REQ-MC-5.9** A historical replay is a single Future taken from monthly market history (stock
  total return, government bond total return, Treasury bill return, consumer prices; version 1's is
  `Specs/Data/MarketHistory.csv`)
  starting in a configured month. Cash earns the history's bill return, not inflation plus a
  spread. The brokerage's income is split from total return (REQ-MC-7.4) by the Historical
  Assumption Set's income yields. Market history is an input file versioned with the Run.
  (Dan, 2026-12-14: "the sim can keep its own input file")

## 6. A Life

- **REQ-MC-6.1** A Projection Life steps month by month from the as-of date's month to the end of
  the search range, the primary Person working in every month. At the first of each candidate
  month it records its state: every holding with its cost basis, cash, each Roth account's
  contribution basis, outstanding grants, and the Social Security earnings record to date: every
  completed year and the current year's wages so far. The as-of month is simulated whole.
  (2026-12-18)
- **REQ-MC-6.2** A Retirement Life for Future *n*, Retirement Date *m* and a tested pair (an
  available amount and a locked amount, in today's dollars) starts from the state of Projection
  Life *n* at *m*. Each available holding is multiplied by one factor, so that available funds
  equal the available amount, and each locked holding by another, so that locked funds equal the
  locked amount; each amount is first converted from today's dollars by Projection Life *n*'s
  cumulative inflation to *m*. A holding's cost basis and contribution basis are multiplied with
  it; a Roth account's contribution basis is available and the rest of it locked, each scaled by
  its own factor, the basis never above the balance. The HSA is not rescaled. Where the Projection
  Life's available funds at *m* are zero, the available amount enters the brokerage at its
  configured target mix, with cost basis equal to the amount; where its locked funds are zero,
  the locked amount enters the primary Person's employer plan at its configured target mix if that
  plan is locked at *m*, otherwise the first locked account (2026-12-19). The
  Life then steps from *m* to the Horizon, or until it is bankrupt.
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
  Person's own birthdate and own accounts. A Person's age in a month is their age on its first
  day, except where the rules data says otherwise. (2026-12-18)

## 7. Each month

### Order

- **REQ-MC-7.1** Within a month, in this order: (1) every holding grows by its asset class's return
  for the month; (2) before the Retirement Date, salary contributions, bonus and vesting proceeds arrive (§3); (3) income arrives (rent,
  Social Security, interest and dividends); (4) required outflows are computed (REQ-MC-7.6); (5) the
  policy funds them (§9); (6) in December, after the Retirement Date: the required minimum
  distributions are topped up (REQ-MC-9.9), then the buckets are refilled if the refill condition
  holds (REQ-MC-10.3), then the year's taxes are settled (REQ-MC-7.9), including the tax on both.

  In the Retirement Date's month, step (1) is followed by: the Roth employer plan's rollover, if
  the policy makes it (REQ-MC-9.11); the bucket arrangement (REQ-MC-10.1 to 10.3); the year's
  first plan (REQ-MC-9.2); then steps (2) onward.

### Income

- **REQ-MC-7.2** Social Security for each Person begins in the month REQ-MC-3.20 gives (rules
  data §8.5). Its amount follows the rules data: indexed earnings, the primary insurance amount
  at eligibility, the claiming-age adjustment, the spousal benefit, and
  cost-of-living increases from the Life's inflation. A spousal benefit begins no earlier than the
  worker's own, is reduced for early claiming by the rules data's spousal schedule, and earns no
  credit for delay. A Person entitled to both is paid their own benefit, reduced at the worker
  rate for its start month (42 USC 402(q)(1)), plus the excess of the spousal benefit (half the
  worker's primary insurance amount) over their own primary insurance amount, reduced at the
  spousal rate for the excess's start month (402(q)(3)(B)), never below zero (402(k)(3)(A)).
  A Person with no earnings record has a primary insurance amount of zero, so is paid the reduced
  spousal benefit alone. (Hobson, 2026-12-20, answering build report §7 Q6: the law's reading.)
- **REQ-MC-7.3** The FI test uses **payable** benefits: scheduled benefits multiplied by the
  rules data's payable-fraction schedule by year (from the latest Trustees Report). Scheduled
  benefits are reported beside them (REQ-MC-12.12). (Hobson's proposal; Dan, 2026-12-13: "Sure")
- **REQ-MC-7.4** The Future's stock and bond series are total returns. In the brokerage, each
  asset class's monthly return is split into its income yield (REQ-MC-5.2) and a price return,
  the total return less the yield: stock income is qualified dividends, bond income is ordinary
  income, and both are taxable in the year. Before the Retirement Date the income is reinvested in
  the holding, adding to cost basis. From the Retirement Date it is paid to household cash, which
  funds outflows before any withdrawal (REQ-MC-9.2). Cash held outside tax-advantaged accounts
  earns the Future's cash return, taxable as ordinary income. Returns inside tax-advantaged accounts are untaxed. Before the
  Retirement Date, the tax on this income is working life's. (2026-12-17)
  - *Why:* paying a dividend yield on top of a total return counts the dividends twice. (2026-12-17)

### Spending

- **REQ-MC-7.5** Floor Lines indexed to prices are inflated monthly by the Life's inflation from
  the as-of date, through the month charged (REQ-MC-3.3). (2026-12-18) Fixed nominal lines are not.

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
  as ordinary income, the net investment income tax (on net investment income as law defines it),
  the capital loss limit and carryforward, and additional taxes on early withdrawals. State tax
  follows the rules data for the state the household configuration names; a state the rules data
  does not carry fails the Run, naming it. (2026-12-18)
- **REQ-MC-7.8** From the Retirement Date, the rental Property's net result each year is rent less its
  tagged Floor Lines (REQ-MC-3.15) other than loan principal, less its Loan's interest, less the
  year's depreciation. Depreciation is per asset: the configuration gives each asset's basis and
  the month it was placed in service; the method, recovery period and convention are the rules
  data's for residential rental property (rules data §6), and depreciation ends when the period
  ends. The household is taken to participate actively.
  A loss is deductible against other income only as far as the rules data's passive-loss
  allowance permits at that year's income as the passive-loss rule defines it (which excludes
  taxable Social Security and the loss itself); the allowance and its phase-out are not indexed.
  The rest is suspended and carried forward, starting from the configured suspended losses
  (REQ-MC-3.21), and released against later rental profit or as the allowance permits.
  (2026-12-17)

### Taxes — when they are paid

- **REQ-MC-7.9** In January the policy estimates the year's tax from its plan for the year (REQ-MC-9.2)
  and pays it in twelve equal monthly instalments; in the Retirement Date's year, the estimate is
  made in the Retirement Date's month and paid in equal instalments over the year's remaining
  months, that month included. In December the actual tax is computed and the difference is paid
  or refunded. A true-up owed is funded like any outflow, by the age band's order (REQ-MC-9.2 to
  9.8). The further tax, and any change in the premium tax credit, arising from withdrawals made
  to fund it are carried into the next January as a required outflow, in that year's plan. An
  amount still carried at the Horizon is ignored.
  - *Why:* a retiree with no paycheck withholding pays quarterly estimates during the year to avoid
    the underpayment penalty, and settles only the remainder the following April. Monthly
    instalments with a December true-up approximate that; moving the remainder to April would carry
    a tax debt into the next year's plan for a few months' difference in timing. (2026-12-14)
- **REQ-MC-7.10** In the Retirement Date's calendar year, the primary Person's wages before the
  Retirement Date — base salary less employee pre-tax plan contributions and contributions to the
  primary Person's own HSA, plus the bonus
  and vesting proceeds paid in the year, gross — count in the year's income for tax, ACA income
  and Medicare income, together with the investment income from the Retirement Date on. The tax the Life pays
  for that year is the year's whole tax less the tax on those wages alone, which is taken as
  already withheld. The tax on the wages alone is the federal and state income tax on them as
  the year's only income, with the full standard deductions. For the as-of year, wages before the
  as-of date are the configured base salary less the modelled pre-tax plan and HSA deferrals, plus
  any bonus paid in those months; vesting before the as-of date is not known and is not counted.
  (2026-12-18)
  - *Why:* a mid-year retirement's salary can put that year over the ACA cutoff on its own. Leaving
    it out would hand the first year a credit it would never receive. (2026-12-14)

## 8. Healthcare

- **REQ-MC-8.1** Before the Retirement Date, healthcare is the employer's and is not modelled.
- **REQ-MC-8.2** From the Retirement Date until the month a Person's Medicare begins (REQ-MC-8.4),
  that Person is covered on the ACA marketplace. The household's premium is, for each covered Person, the configured age-21
  benchmark premium for the household's rating area times the rules data's age-curve ratio for the
  Person's age, grown by the configured medical trend over the Life's consumer-price inflation
  (REQ-MC-4.2). (The premium varies by county, so it is the household's, not public law's.) The
  premium tax credit is computed from the year's ACA income (MAGI as the rules data defines it,
  which includes non-taxable Social Security), the year's applicable percentages, and the poverty
  line the rules data applies to that coverage year (the prior year's), for the tax household the
  configuration gives by year (default: the two Persons). Above the rules data's income cap there
  is no credit. At or below the rules data's lower limit (in a state the rules data records as a
  Medicaid expansion state, Medicaid eligibility) there is no credit either: Medicaid is not
  modelled, and the household pays the full premium. (2026-12-17; 2026-12-18)
  - *Why Medicaid is not modelled:* the household would not arrange its income to qualify. (Dan,
    2026-12-17: "I wouldn't be trying to seek out the 138% poverty line just to save a few bucks
    on health care.")
- **REQ-MC-8.3** Each month's marketplace outflow is the month's premium less an equal share,
  over the plan's months, of the credit the year's plan estimated (REQ-MC-9.2). In December the credit is computed on the
  year's actual income, and the difference from the estimate is paid or refunded in the
  December true-up (REQ-MC-7.9) — as current law has it, with no cap on repaying an excess.
  (2026-12-17)
- **REQ-MC-8.4** From the month a Person attains 65 by the rules data's rule (the day before the
  65th birthday: for a Person born on the 1st, the month before the birthday month; otherwise the
  birthday month), a Person is on Medicare (2026-12-18): Part B and Part D premiums from the rules data,
  each with the income-related surcharge for the tier of the household's Medicare income (modified
  adjusted gross income as the rules data defines it for the surcharge) from two years earlier,
  plus configured supplemental coverage per Person, in today's dollars. For a year wholly before
  the Retirement Date's year, that income is the configured base salary plus the bonus for the
  year (REQ-MC-3.5, 3.8); for the Retirement Date's year it is as REQ-MC-7.10 computes it.
  Supplemental coverage and every Medicare premium and surcharge grow by the configured medical
  trend over the Life's consumer-price inflation; Medicare premiums are rounded to $0.10.
  (2026-11-04)
- **REQ-MC-8.5** Out-of-pocket healthcare is a configured amount per Person per year, in today's
  dollars, grown by the medical trend over the Life's consumer-price inflation.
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
  first year), the policy plans the year's remaining months. January's plan is made after the
  month's growth (REQ-MC-7.1 step 1). It sets: the expected required outflows; the planned
  tax-deferred withdrawal (REQ-MC-9.4 to 9.7); any required minimum distributions (REQ-MC-9.9);
  any Roth conversion (REQ-MC-9.10); the expected premium tax credit (REQ-MC-8.3); and the tax
  estimate (REQ-MC-7.9).
  - *Method.* The plan's method is configured: `estimate` (the default) or `projection`.
    Everything else in this requirement (what the plan sets, the age bands, the solving rule,
    funding a month, the room rule) applies under both methods. (Dan, 2026-12-19: "let's have the
    damned thing simplify the tax prep. Though, we may want to leave the complicated prep in as a
    feature flag. For monte carlo, this is overkill.")
    - *Why:* the plan is only a forecast. The real months stay exact and December's true-up
      settles every dollar of actual tax and credit. The projection is kept for a later
      single-path withdrawal advisor, where its cost is trivial. (2026-12-19)
  - *The estimate* (method `estimate`). The plan works on the year's totals over its remaining
    months, at the same expected values the projection uses, with no month-by-month rehearsal.
    Each iteration of the solve is one calculation of the year's tax, credit and planned
    withdrawal:
    - **outflows:** the sum of the remaining months' required outflows as the month rules give
      them on the expected path (Floor Lines, Loan payments, Lump Sums due, healthcare premiums
      before credit and out-of-pocket costs, any carried true-up), and the bucket refill the
      December step would make if it were made at the plan's start;
    - **income:** Social Security and rent as known; investment income as each account's balance
      at the plan's start times the Assumption Set's income yield, for the months remaining;
    - **brokerage sales:** what the outflows and refill need after income, household cash and the
      planned withdrawal, by the age band's order; their gains are the sales times the
      brokerage's unrealised gain fraction at the plan's start, short- and long-term in the
      proportion of its unrealised short- and long-term gains;
    - **the year's income** for tax, ACA and the bracket fill: the year-to-date actual plus these
      estimates; the caps (REQ-MC-9.5, 9.7) and the RMD (REQ-MC-9.9) apply to it as they do to
      the projection's;
    - in a year that spans two age bands, the year's need is split between them by their months,
      as under the projection (*Age bands*, below).

    How the estimate computes these (2026-12-19):
    - The remaining months are the plan's months; the expected path is the projection's (its
      inflation grows the Floor Lines, Lump Sums and healthcare as the month rules do).
      Healthcare is each Person's marketplace premium before any credit, Medicare premiums and
      out-of-pocket costs; nothing the HSA would pay from 65 (REQ-MC-9.12) is taken off. The
      outflows also hold the tax estimate, paid in its instalments, and are not reduced by the
      expected credit. The Floor's rental lines and the rental's depreciation are the year's
      rental expenses as the month rules record them.
    - Investment income is earned in the months after the plan's first, whose growth has
      happened: the brokerage's stocks at their income yield (qualified dividends), its bonds at
      theirs and its cash at the expected cash return (interest), and household cash at the
      expected cash return (interest). Tax-advantaged accounts' income is not income of the
      year. The spouse's income, in its sensitivity, is wages as known.
    - The need is the outflows less the year's income paid to household cash, household cash at
      the plan's start, and, in January, any refund carried from December. Each band's share of it
      is the need times that band's months over the plan's months. Each share in months whose
      band draws tax-deferred accounts first is met first by that band's part of the planned
      withdrawal; the rest, and the whole share of months before 59½, is sold from the
      brokerage. What the brokerage's balance at the plan's start cannot meet is counted as a
      tax-deferred distribution (ordinary income, with no additional tax, since the order never
      takes a withdrawal that carries it, REQ-MC-9.8), the least favourable source the order may take.
    - The refill is made, on a copy of the state at the plan's start with December's targets,
      only when the expected path's stock index is at its Equity Peak in December. Its sale is
      limited to the room the ACA cap leaves after the year's other estimated income, and its
      gains are those that sale realises. They are income of the year for the tax estimate and
      the credit; the room under the ACA cap for the planned withdrawal is figured on the year
      without them, as under the projection.
    - Required minimum distributions not met by the year's estimated tax-deferred draws (the
      planned withdrawal and any draw beyond the brokerage) are distributed in December; a Roth conversion is taken at the plan's start, as under the projection.
    - The income still planned for the year's remaining months, seen from each month (the room
      rule), is each month's own share of the estimated planned income: Social Security, rent
      less the rental's expenses, the spouse's income and the planned withdrawal's parts in the
      month and every later one, investment income in every later month, and any RMD still due
      in December. Brokerage sales and draws beyond the planned withdrawal are not planned
      income.
    - The year's marketplace benchmark premiums, which the credit is figured on, are those of the
      remaining months the projection would record.
  - *The projection* (method `projection`). The plan is a deterministic projection of the remaining months from the
    balances at the plan's start. It runs the Life's own rules (§7 to §10) on a deterministic
    path at the expected values of the Assumption Set under test — in a historical replay as
    well: each month's stock and bond return is (1 + G)^(1/12) − 1, with G the geometric
    expected return (from REQ-MC-5.3 when the set gives an arithmetic one); inflation and cash
    as REQ-MC-5.3 converts them; the set's income yields. Under parameter uncertainty it uses the
    set's expected returns, not the Future's drawn ones. Social Security, rent, the Floor Lines
    and the Lump Sums due are taken as known. The plan's projection never makes a Life bankrupt:
    an outflow it cannot fund is left unfunded, and the projection continues. (2026-12-18)
  - *Age bands.* The bands (REQ-MC-9.3 to 9.5) are by the primary Person's age. Each month
    follows its own band. The planned tax-deferred withdrawal has a part for each band that draws
    tax-deferred accounts first, each taken in equal monthly parts over that band's months only:
    - the 59½–65 part is that band's share of the year's need, within the ACA room;
    - the from-65 part is what fills the bracket (REQ-MC-9.5) beyond the 59½–65 part, within
      what ACA room the 59½–65 part leaves.

    In a year that spans two bands, the year's need is split between them by their months: each
    band's share is the need times its months over the plan's months, under both methods. Under
    the projection the year's need is the projected months' required outflows less what household
    cash and the HSA paid of them. So in the year the primary Person turns 65 the 59½–65 need is
    paid only in the months before 65, and the months from 65 follow the from-65 rule. (Hobson,
    2026-12-20, answering build report §7 Q4; F2-2's split by months, applied to the projection
    too, so both methods agree. Replaces "the larger of the 59½–65 months' need and the bracket
    fill", spread over every month from 59½.)
  - *Solving.* The tax estimate, the planned withdrawal and the expected credit depend on one
    another; they are solved together by iteration until none changes by $1 or more. A plan that
    has not converged after 100 iterations does not fail the Run: it takes, among its last 20
    iterations, the one with the smallest expected credit, then the largest tax estimate, then the
    largest planned withdrawal, and the Life is counted as having an unsettled plan. The Run counts
    the unsettled plans in each Assumption Set and writes the counts to its log. (2026-12-19) The
    plan's iteration starts from no withdrawal, no tax and no credit. (2026-12-18) If the expected
    credit comes out zero after being positive for the second time (positive, zero, positive, zero:
    the year's income crossing a limit of REQ-MC-8.2 back and forth), it is held at zero for the
    rest of the iteration; a single zero iteration followed by a positive credit again is not held.
    (2026-12-19)
  - *Funding a month.* In every age band, household cash (which receives income, REQ-MC-7.4)
    funds a month's outflows before any account is drawn, except the qualified medical costs the
    HSA pays from 65 (REQ-MC-9.12), which the HSA pays first. What a month still lacks after the
    planned withdrawal is funded by the age band's order (REQ-MC-9.3 to 9.8). Among tax-deferred
    accounts the order is REQ-MC-9.13's. Between 59½ and 65, as from 65 (REQ-MC-9.5), what the
    outflows do not use of a month's planned part is reinvested in the brokerage. (2026-12-18)
  - An unplanned tax-deferred withdrawal in a month is limited, wherever a cap applies (the ACA
    cap, REQ-MC-9.7; the bracket fill, REQ-MC-9.5), to the room left under it: the cap less the
    year-to-date actual income and the income still planned for the year's remaining months. Its
    tax is not grossed up in the month; it falls to the December true-up.

### Before the primary Person is 59½

- **REQ-MC-9.3** After household cash, the brokerage funds outflows. When it is empty: the
  employer plan under the rule of 55, if the primary Person separated in or after the calendar
  year they turned 55, the plan permits partial withdrawals after separation (REQ-MC-3.6), and the
  plan was not rolled to an IRA; then Roth contribution basis (REQ-MC-9.11); then the Roth
  employer plan the rule of 55 reaches (REQ-MC-9.11), if it was not rolled into the Roth IRA. (Dan, 2026-12-13: "100% brokerage until age 59.5". Fallback order: Hobson's, agreed 2026-12-13.)
  - *Why:* in ordinary futures the brokerage covers the bridge alone. The fallback exists for the
    bad futures, which are the ones that decide the test. (2026-12-13)

### From 59½ until 65

- **REQ-MC-9.4** Tax-deferred accounts fund outflows first, up to the ACA cap (REQ-MC-9.7); then
  the brokerage; then Roth.

### From 65

- **REQ-MC-9.5** Tax-deferred accounts fund outflows first, until the year's ordinary taxable income
  (taxable income less qualified dividends and long-term gains) reaches the top of the configured
  ordinary bracket (default: the 12% bracket) under that year's rules data; then the brokerage;
  then Roth. Taxable Social Security counts against the cap. The planned tax-deferred withdrawal
  is the amount that fills the bracket in the plan's projection, even where it exceeds the
  outflows (in the year the primary Person turns 65, what fills it beyond the months before 65's
  part, REQ-MC-9.2); what the outflows do not use is reinvested in the brokerage, as an RMD's excess is
  (REQ-MC-9.9). (Dan, 2026-12-13: "pull from tax deferred accounts first until I reach the
  maximum of the 12% tax bracket … Spend it consistently and have no big RMDs later down.")
- **REQ-MC-9.6** When the household's taxable income would exceed the cap without any tax-deferred
  withdrawal, none is planned beyond required minimum distributions. This governs the plan
  only; a month's outflows that no other source can meet are funded as REQ-MC-9.8 says.

### The ACA cap

- **REQ-MC-9.7** In any year in which either Person is on the marketplace, the policy keeps the
  year's ACA income at or below the rules data's credit cutoff less a configured margin, wherever
  it has a choice of source: it takes no tax-deferred withdrawal beyond that. Brokerage sales for the
  buckets count against the cap (REQ-MC-10.3). Where outflows cannot be met otherwise, it exceeds
  the cap and the Life loses the credit. In a year whose wages (REQ-MC-7.10) alone exceed the
  cutoff, there is no cap. (2026-12-17)
  - *Why:* above the cutoff the whole credit is lost for one dollar over, with no repayment cap.
    Under the original plan to fill the 12% bracket from 59½, that cost a couple in their early
    sixties most of their marketplace premium each year. The bracket fill starts at 65 instead,
    leaving the years from 65 to the RMD age to draw tax-deferred money down. (Dan, 2026-12-13:
    "Sure. … I'm expecting the old ACA to come back but I'm not counting on it")

### When the order is exhausted

- **REQ-MC-9.8** When every source the age band permits is empty or at its cap (the ACA cap,
  REQ-MC-9.7; the bracket fill, REQ-MC-9.5), the policy withdraws, beyond any cap, from any
  remaining account other than the HSA whose withdrawal carries no additional tax, capped
  tax-deferred accounts included. Caps yield to outflows; additional tax never does. The HSA pays
  only what REQ-MC-9.12 permits. It never takes a withdrawal that
  carries additional tax; when outflows still cannot be met, the Life is bankrupt. (Dan,
  2026-12-17: "realizing a 10% penalty is a level of bad planning that I'll not contemplate." "So
  model this assuming I *can't* pull those levers") When the order is exhausted, sources are drawn
  in the band's order with caps lifted, then other permitted tax-deferred accounts in REQ-MC-9.13
  order, then Roth. (2026-12-18)
  - *Why:* a fallback the test may draw on lets the bridge be paid from locked money, so the
    Available Requirement would measure almost nothing. Real-world fallbacks stay outside the
    model. (2026-12-17)

### Required minimum distributions

- **REQ-MC-9.9** From each Person's RMD age, each of that Person's tax-deferred accounts distributes
  at least its prior December 31 balance divided by the rules data's divisor for the Person's age,
  in the year. The RMD age comes from the rules data by the Person's year of birth. Whatever of an
  account's minimum the year's withdrawals from it have not met is distributed in December. A
  distribution beyond the year's outflows is taxed and reinvested in the brokerage.
  Roth accounts have no required distributions. RMDs begin at the Retirement Date. (2026-12-18) A
  Person reaches the RMD age, and each year's age for the divisor, on the birthday itself (as the
  IRS counts it, not the day before). In the Retirement Date's year the prior December 31 balance
  is the Projection Life's, multiplied by the account's rescaling factor (REQ-MC-6.2). (2026-12-18)

### Roth conversions

- **REQ-MC-9.10** The engine converts a planned amount from tax-deferred to Roth in a year when the
  policy's conversion parameter says so, taxing it as ordinary income and starting its own
  five-year clock: a withdrawal of a conversion's taxable amount within the five taxable years
  beginning with the conversion year (rules data §2) (2026-12-18), before 59½, is judged to carry
  the rules data's additional tax, so REQ-MC-9.8 never takes it (2026-12-18). The conversion
  parameter is a schedule by year: for each year it names, the amount to convert that year, in
  that year's dollars; a year it does not name converts nothing. (2026-12-18) The baseline
  policy's conversion parameter is off (its schedule names no year). (Dan, 2026-12-13: "No Roth
  conversions needed.")

### Roth access

- **REQ-MC-9.11** Withdrawals from a Roth IRA come out in the rules data's ordering: contribution
  basis, then conversions oldest first, then earnings. Contribution basis is free of tax and
  additional tax at any age. A withdrawal from a Roth employer plan before 59½ is part basis and
  part earnings in proportion; the earnings are taxable, and carry additional tax unless the rule
  of 55 applies. The rule of 55 reaches only the designated Roth account in the employer plan it
  covers: the Roth employer plan the configuration names for the primary Person's Roth deferrals,
  when that Person separated in or after the calendar year they turned 55 and the plan permits
  partial withdrawals after separation (§1, Available funds). Its earnings are then taxable and
  carry no additional tax. It reaches no other Roth account. Under the baseline policy that plan
  is rolled into the Roth IRA at the Retirement Date, so the case arises only under another
  policy. (Hobson, 2026-12-20, answering build report §7 Q11.) The policy may roll a Roth employer plan into the Roth IRA at the Retirement
  Date, carrying its basis across as contribution basis; the baseline policy does. (2026-12-14)
  Roth earnings are never treated as qualified: earnings withdrawn are ordinary income and carry
  additional tax before 59½ (from a Roth employer plan, unless the rule of 55 applies). (2026-12-18)
  Among Roth accounts the order draws Roth IRAs before Roth employer plans; within a kind, the
  older owner's accounts before the younger's; within a kind and owner, the larger balance first.
  (2026-12-18)
  - *Why:* the configuration holds no first-contribution year, so the five-year clock cannot be
    computed; never qualified is the least favourable reading, taken pending Dan's ruling
    (`flags.md` 1). (2026-12-18)

### The HSA

- **REQ-MC-9.12** The baseline policy draws nothing from the HSA before the account holder's 65th
  birthday. From 65, the HSA pays the household's qualified medical costs as they arrive, while it
  holds money. The baseline never spends the unreimbursed total. (Dan, 2026-12-17, proposing it:
  "if I assume that I just never touch my HSA until age 65 and use it exclusively for medicare
  and any qualified expense incurred after that point, I'd never pay tax on it")

### Order among tax-deferred accounts

- **REQ-MC-9.13** Wherever the order draws on tax-deferred accounts, it draws only on accounts
  available by their owner's age or the rule of 55 (§1, Available funds), in this priority: by
  kind, employer plans before IRAs; within a kind, the older owner's accounts before the
  younger's; within a kind and owner, the larger balance first.

- **REQ-MC-9.14** The tax on what a planned withdrawal draws beyond the month's outflows (its
  excess, REQ-MC-9.5) and on December's RMD top-up (REQ-MC-9.9) is withheld from that withdrawal
  into household cash, from which the year's tax is paid, before the rest is reinvested in the
  brokerage. The withheld share is the plan's: the year's estimated tax less the estimated tax on
  the same year without the plan's expected excess and top-up, divided by that expected excess
  and top-up (none when it is zero; never below 0 or above 1), from the plan's own tax
  calculation. The same share is withheld from each month's excess and from the top-up. A
  December true-up beyond what was withheld and paid is funded by the order as any outflow is.
  (Hobson, under Dan's ruling, 2026-12-19: "Paying tax on an RMD or a bracket fill is not the
  stress the test exists to catch"; without it the buckets, sized for Net Need × (1 + the
  withdrawal tax rate) (REQ-MC-10.1), paid the tax on money reinvested in stocks, and a richer
  household drained them faster. Holding the tax in the buckets instead was rejected: it would
  have a rich household hold years of tax in bonds to pay tax on money reinvested in stocks.)
## 10. Buckets

- **REQ-MC-10.1** At the Retirement Date the Portfolio, less the HSA, is arranged into three
  buckets: cash, the configured number of years of the year's need; bonds, the configured number
  of years of the same; and stocks, the rest. The year's need is the Net Need of the twelve
  months beginning with the arrangement's month (or, at a refill, the January after it), times
  (1 + the configured tax rate on withdrawal used by the Funded Ratio). For it, Floor Lines and
  healthcare are taken at the Life's levels in the month, with no further inflation, and
  healthcare at full premium with no premium tax credit; Social Security and rent are as
  scheduled in those twelve months, at the month's levels. The targets are recomputed at each
  refill. Buckets are household targets, not per account.
  - *Why not the plan's tax estimate:* the arrangement comes before the first plan
    (REQ-MC-7.1), and its brokerage sales feed that plan; sizing the buckets from the plan would
    make each wait on the other. (2026-12-18) (Dan,
  2026-12-14: "1 year cash (HYSA or similar), 4 years bonds, remaining equities, selling equities
  only in up years to top off the other buckets.")
- **REQ-MC-10.2** Asset location: the cash and bond buckets are held in the employer plan available
  under the rule of 55 first, then in other tax-deferred accounts, then in the brokerage only for
  what the tax-deferred accounts cannot hold. Roth accounts hold only stocks; the brokerage holds
  stocks, except that the bonds and cash it holds at the Retirement Date are kept, not sold, and
  count toward the cash and bond buckets. (Dan, 2026-12-17: "I'd allocate bonds into the 401(k). They should be in a short-term
  spending bucket, allowing equities to grow.")
- **REQ-MC-10.3** The arrangement at the Retirement Date and every refill are made by exchanges
  inside tax-deferred accounts, untaxed. Only what they cannot hold is sold in the brokerage; a
  brokerage sale realises its gains, is taxed in the year, and is limited to the room left under
  the ACA cap (REQ-MC-9.7), the rest waiting for a later refill. At the arrangement, that room is
  the cap less the year-to-date income, since no plan has been made yet; the first plan then
  counts the arrangement's gains as year-to-date income. In December, when the stock index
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
  is untaxed and is not a withdrawal. It is made only as far as the tax-deferred accounts' bond
  holdings allow; the rest is not mirrored, and the household's mix moves as actually sold.
  (2026-12-14) Which asset class is reduced is the bucket's whatever class it spends: while the bucket
  rule spends cash, an equal value of cash is exchanged for stocks in the same way, as far as the
  tax-deferred accounts' cash holdings allow. (2026-12-18)

## 11. Outcomes of a Life

- **REQ-MC-11.1** Every Projection Life records its available funds, countable wealth and
  cumulative inflation at the first of each candidate month. Every Retirement Life records: whether it was bankrupt, and if so its month and Years Short;
  every Forced Equity Sale's month and amount; its lowest Funded Ratio and that month; whether it
  was a Stress-free Life; the Portfolio and countable wealth at each year end; and the year's taxes, healthcare
  costs and credit received. The results schema keeps each Life's record where the report uses
  it, and aggregates elsewhere. (2026-12-18)
- **REQ-MC-11.2** Year-end values are recorded in nominal dollars with the Life's cumulative
  inflation, so any can be deflated to today's dollars.

## 12. The financial independence test

### Candidates

- **REQ-MC-12.1** Candidate Retirement Dates are the first of each month from the configured search
  start to the configured search end whose month of the year is in the configured candidate
  months (default: all twelve). (Search start default: the first of the month on or after
  the primary Person's 55th birthday, Dan, 2026-12-13.) Every rule that speaks of the candidates
  speaks of these; where a rule needs the first candidate at or after another, or adjacent
  candidates (REQ-MC-12.8), it takes the configured ones in date order. The candidate months are
  at least one month number from 1 to 12, none twice; a search range holding no configured month
  fails the Run before any Life. (2026-12-19)
  - *Why configurable:* a full Run each quarter and a shorter one each week, the weekly Run's
    months chosen from the full Run's results. (Dan, 2026-12-19: "maybe we only model Feb 1, May
    1, and Aug 1. … If I get to Aug 1 in any given year, it'd be stupid to not wait for the
    bonus")

### Passing

- **REQ-MC-12.2** A candidate **passes** at a tested pair under an Assumption Set when, across the
  Retirement Lives of a Future set for that candidate and pair: the share of bankrupt Lives is at
  most the configured maximum failure rate, and the share of Stress-free Lives is at least the
  configured stress-free share, and every historical replay passes (REQ-MC-12.7). The test is
  run once under each of the two configured stock–bond correlation values (REQ-MC-5.8). Each
  Assumption Set, under each correlation value, has its own Futures and Projection Lives. (Dan, 2026-11-04: "I'd be comfortable with a strategy
  that produced 10% bankruptcies as long as the 25% percentile was relatively stress free.")

### The Requirement

- **REQ-MC-12.3** For each candidate, under each Assumption Set, the **Projected Split** is the
  available funds and locked funds, in today's dollars, of that set's validation median Life by
  countable wealth at that candidate (§1, Percentile Life), under the first configured
  correlation value. Locked funds under half a cent are zero: they are rounding left by taking
  available funds from countable wealth, and no account holds them. (Hobson, 2026-12-21, on the
  first full real-data Run, stopped at a candidate after 59½ by a locked amount of 5e-10.)
  - *Which Lives:* every Assumption Set has its own Projected Split and replays' starting Life
    (REQ-MC-12.7). These, the household's path (REQ-MC-12.8) and the percentile Lives
    (REQ-MC-12.13, §14) all come from the Projection Lives under the first configured correlation
    value, so that the curve and the path are drawn from one set of Lives. The path, the
    percentile Lives and the charts are the deciding set's. (2026-12-17)
- **REQ-MC-12.4** For each candidate, under an Assumption Set:
  - the **Available Requirement** is the least available amount at which the candidate passes,
    with the locked amount held at the Projected Split's locked funds;
  - the **Total Requirement** is the least total at which the candidate passes, with available and
    locked amounts in the Projected Split's proportion.

  Where the Projected Split's locked funds are zero, the two are equal. When the Projected Split
  is zero, the Total Requirement's tested pairs are wholly available. (2026-12-18) Each is the least amount
  on its search's grid, from zero to its search's ceiling, that passes, found by bisection and
  confirmed above (*The search*, below): the amount *The search* gives. Where a confirmation fails,
  that is above a lower amount that passed.
  - *The grid.* The grid is configured as an ordered list of **bands**, each a step and the
    amount up to which it applies; the last band runs to the ceiling. A band starts where the one
    before it ends (the first at zero). The grid's amounts are zero; then, band by band, the
    band's start plus each multiple of its step, up to and including the band's end and below the
    ceiling; then the ceiling itself. Each search's grid ends at its own ceiling, which is always
    one of its amounts. A band that ends at or beyond a ceiling is cut there, and the bands after
    it give that search no amounts. Every rule about grid amounts (this one, the failing amounts
    above a passing one, REQ-MC-12.14, the report, `progress`) is about these amounts, and reads
    only those the search tested; nothing assumes an even step. The bands' steps are the search's resolution: a coarser step
    tests fewer amounts. A configuration whose bands are empty, whose band ends are not
    increasing from above zero, whose last band gives an end or an earlier band none, or that has a
    step of zero or less, fails the Run before any Life, naming the fault. The default is a $25,000
    step up to $1,000,000, then a $50,000 step to the ceiling. (Dan, 2026-12-20: "keep at 25k
    increments below a certain point, and then jump to 100k above it. There's a lot more meaning I
    feel between 600 and 625 than there would be between 1MM and 1.025MM"; "this value should be
    parameterized in the route or externalized in config"; he chose $50k, not $100k, above the
    break.)
  - *The ceilings.* The Total Requirement's search runs to the configured ceiling. The Available
    Requirement's search runs to its own configured ceiling, the Available ceiling, which defaults
    to the ceiling. Both take the same bands. A ceiling below the first band's step, or an Available
    ceiling above the ceiling, fails the Run before any Life, naming it. Where the Projected Split's locked funds are zero and
    one search serves both Requirements, it runs to the ceiling, and the Available Requirement is
    its Requirement when that is at or below the Available ceiling. (2026-12-20; design I-3)
  - *The search.* The search treats more money as never failing (REQ-MC-12.14 checks the
    results for any amount that does). It tests the ceiling first; if that fails, the search is
    unreachable (below) and tests nothing else. Otherwise it holds the least amount known to pass
    (the ceiling) and the greatest known to fail (none yet, below zero), and tests the grid amount
    midway between them by grid position (the lower of two middles), keeping whichever half still
    holds the boundary, until no grid amount lies between them. The least known passing amount is
    then confirmed: the configured confirmation count of grid amounts directly above it are
    tested (fewer where the ceiling comes first; the ceiling itself has passed). If all pass, it
    is the Requirement. If any fails, the greatest failing confirmation amount becomes the
    greatest known to fail and the search resumes between it and the ceiling, as before. An amount
    the search comes to again (a confirmation the bisection already tested, a resumed search's
    middle) keeps its result, is not simulated again, and counts among the confirmations. A
    confirmation count of zero confirms nothing; one below zero, or not a whole number, fails the
    Run before any Life, naming it. Only the amounts the search tests are simulated,
    stored and reported; an amount it does not test has no shares.
    - *Example:* bands of $50,000 to a $3,000,000 ceiling, confirmation count 2. The ceiling
      passes; $1,450,000 (the lower middle of the sixty amounts below it, zero among them) fails;
      $2,200,000 passes; $1,800,000 fails; $2,000,000 passes; $1,900,000 and $1,950,000 fail, and
      no amount lies between $1,950,000 and $2,000,000. $2,050,000 and $2,100,000 are tested; both
      pass, so the Requirement is $2,000,000, from nine amounts instead of sixty-one.
  - *Unreachable.* A search that does not pass at its ceiling gives no Requirement: that
    Requirement is reported as unreachable at that ceiling, and the other search is unaffected. A
    candidate is **reachable** when both its Requirements are. Every tested amount that fails above a
    passing one is reported. The search runs under each correlation value, the tested pairs taking
    the one Projected Split; each Requirement is the larger of the two. A Requirement unreachable
    under either value is unreachable.
  - *Agreement.* The value whose search gave the smaller amount may never have tested the larger.
    It then tests it, as one more confirmation. If it passes, that value has passed at the
    Requirement. If it fails, that value's search resumes above it, as after a failing
    confirmation, and the Requirement is again the larger of the two values' amounts. This repeats
    until each value's search has passed at the Requirement, or either is unreachable. An amount
    already tested keeps its result, as above. A candidate's Available and Total Requirements agree
    separately, each where it is reachable under both values. A resumed search confirms the amount
    it finds before the other value tests it; a value that passes at the other's amount tests
    nothing above it. The one test is made whatever the confirmation count, zero included. So every Requirement has passed on the validation
    Future set under both correlation values. (Dan, 2026-12-23, agreeing with Hobson's
    recommendation on the sixth build's question 20: "I agree with both". Hobson's reason: a
    failure above a passing amount is what the confirmations exist to catch, and the walk over
    every amount, which tested both values everywhere, moved the Requirement above any such
    failure.)
  - *Why bisection, not every amount:* Dan, 2026-12-22: "it's never a bad thing to have too
    much money. those cliffs come about due to mismanagement in real life. the simulator is dumb
    and can't project things like large RMDs or IRMAA penalties very well. But you and I can when
    we're actually withdrawing money. That said, I'm fine with testing the next N money conditions
    up to make sure we don't have something wonky to ferret out of our code, but N should be a low
    number. If I survive at 1.1MM available, I don't need to test if I'll also survive at 2.1MM
    available." And on the search: "you know you don't have to test $900k available because $1MM
    already failed". This replaces the reason of 2026-12-17 for testing every amount (a cliff in
    the ACA credit, a surcharge tier or the passive-loss phase-out); a confirmation amount that
    fails is reported, so a defect in the code still shows.
    - *Resolution:* finer steps than about $25,000 to $50,000 are noise at 1,000 Futures: near
      a threshold the Stress-free share moves a few points per $50,000, about two of its standard
      errors. Dan, 2026-12-22, on $25,000: "$25k is an interesting news day". (Hobson's figures,
      from the first full real-data Run.)
  - *Why two figures:* before 59½ the bridge years can be paid only from available funds; the rest
    of retirement is paid from everything. Money locked in an IRA does not carry the bridge, and a
    large bridge fund does not make up for thin IRAs. One line would pass the second case.
    (2026-12-17)
- **REQ-MC-12.5** A household position **meets** a candidate's Requirement when its available funds
  are at least the Available Requirement and its countable wealth at least the Total Requirement,
  in today's dollars. No position meets a candidate that is not reachable (REQ-MC-12.4).
  - *Why:* meeting both lines approximates passing; it does not prove it for a split unlike the
    Projected Split. The position test (REQ-MC-12.10) simulates the household's actual split.
    (2026-12-17)
- **REQ-MC-12.6** Each Future set has the configured number N of Futures, and so of Lives for each
  candidate and pair; N below 1,000 fails the Run before any Life is simulated. The Requirement
  is searched on the validation Future set. At each Requirement every Life of the validation set is
  run under both correlation values, and the
  bankruptcy and Stress-free shares are measured once on the test Future set and reported beside the validation figures, each
  share *p* with its standard error √(*p*(1 − *p*)/N). The
  test shares are measured under both correlation values. A test share is reported as failing
  when, under either, it misses its threshold by more than two of its own standard errors (*p* the
  test share). (2026-12-18)
  - *Why:* the search stops at the least passing amount, so the validation shares sit at their
    thresholds by construction. Fresh Futures would miss them about half the time by chance alone;
    that is noise, not a finding. (2026-12-17)

### Historical replays

- **REQ-MC-12.7** For each candidate and tested pair, each configured replay start month whose
  history covers at least that candidate's window (below) gives one Retirement Life under each
  Assumption Set. It starts from the state at the candidate of that set's validation median Life
  by countable wealth there (REQ-MC-12.3), rescaled as in REQ-MC-6.2, and from the candidate onward lives the historical Future beginning at the replay
  start month, for as many months as history holds or until the Horizon. A replay passes when the
  Life is not bankrupt within the window and its Funded Ratio at the window's end is at least the
  configured Funded Ratio minimum, K (the Stress-free Life's). A replay's Funded Ratio uses the
  expected inflation of the Assumption Set under test. (2026-12-13) The window is the configured
  minimum window, from the candidate; it ends at the Horizon if that comes first. The Life lives
  on past it for the records, but passes or fails on the window. (2026-12-18) A start month
  qualifies per candidate: its history need cover only the window as cut short at the Horizon.
  (2026-12-18)

### The household's path

- **REQ-MC-12.8** Each of the deciding set's Projection Lives on the test Future set, under the
  first configured correlation value, **crosses** at the first candidate at
  which its own available funds and countable wealth, deflated by its own inflation, meet that
  candidate's Requirement (REQ-MC-12.5); a Life that meets none does not cross. The share of Lives
  that have crossed by each candidate is the household's chance of being over the curve by then.
  - *Why the test set:* the Requirement and the Projected Split come from the validation set; the
    path is measured on Futures they never saw. (2026-12-17)

### The position check

- **REQ-MC-12.9** The Start State's available funds and countable wealth, in today's dollars, are
  compared with every candidate's Requirement. For each candidate they are judged with that
  candidate as the Retirement Date: the Start State's holdings, with no growth or saving, and
  each owner's age at the candidate. The report names the earliest candidate whose Requirement
  they already meet.
- **REQ-MC-12.10** When the first of the month after the as-of date is a candidate, the Run also
  tests retiring on it as the household stands: Retirement Lives start there from each Projection
  Life's own state, not rescaled, and the candidate passes or fails by REQ-MC-12.2, reported on
  the validation and test sets. The test runs under every Assumption Set and both correlation
  values; its replays (REQ-MC-12.7) start from the median Life's own state at the candidate, not
  rescaled. (Dan, 2026-12-17: "If, every saturday night, after updating my
  finances for the week, I run it and check the new curve in the morning, that suffices.")

### Which forecast decides

- **REQ-MC-12.11** The curve is the Requirement found under the Assumption Set the configuration
  names as deciding (the most cautious). Every other Assumption Set in the Run is searched the
  same way and its Requirement reported beside it. (Hobson's proposal; Dan, 2026-12-13: "That's
  fine")

### Sensitivities

- **REQ-MC-12.12** Under the deciding set, the report also gives the Requirement: with scheduled
  rather than payable Social Security; with the spouse's income stream included; and under each
  alternate rules set (REQ-MC-4.5); and with parameter uncertainty on (REQ-MC-5.7). The
  parameter-uncertainty sensitivity has its own Projection Lives and Projected Split and runs the
  whole search (REQ-MC-12.2 to 12.7) under both correlation values. None of these changes the
  curve. The alternate-rules sensitivity has its own Projection Lives and Projected Split. (2026-12-18)

### Checking the approximation

- **REQ-MC-12.13** For each candidate, the 10th, 50th and 90th percentile Lives by countable
  wealth there (§1) of the deciding set's Projection Lives on the test Future set, under the
  first configured correlation value, are each retired on it from their own state, not
  rescaled, on their own Future only. For each, the report gives whether it was bankrupt (with
  its Years Short) and whether it was a Stress-free Life, beside whether that Life meets the
  Requirement (REQ-MC-12.5), so any disagreement between the two shows. (2026-12-17)

### Sanity

- **REQ-MC-12.14** More money never makes a candidate worse. On a fixed candidate, Assumption
  Set, correlation value, Future set and search, as the grid amount rises the bankruptcy share
  does not rise and the Stress-free share does not fall, except by sampling noise. Every pair of
  that search's tested amounts, not only neighbours, on which either share moves the wrong way by
  more than two standard errors of the difference is named in the Run's report and in `progress`
  (REQ-MC-13.7), with the two shares and their standard errors, and the difference and its
  standard error. (Dan, 2026-12-19: "Automatic W".)
  - *The shares.* A share's standard error is √(p(1 − p)/n) over the n Lives it was measured on;
    an amount decided early (REQ-MC-12.6) is measured on the Lives it ran.
  - *The difference.* The two amounts share their Futures, so the difference is paired. It is
    taken over the Lives both amounts ran (Lives 1 to the smaller of their counts, m of them): for
    each such Life, its outcome at the higher amount less its outcome at the lower (1 for
    bankrupt or Stress-free, 0 for not); the difference is the mean of these, d, and its standard
    error is √(v/m), v the mean of their squares less d². A pair in which either amount ran no
    Life is not judged. A stored Run that holds no per-Life outcomes for its grid amounts (one
    stored before they were kept) is judged with the independent error instead, the difference
    the two shares' and its error √(se₁² + se₂²), and the report and `progress` say so.
  - The check is run on the stored results of every Run, so it costs no simulation time.
    (Dan, 2026-12-20, answering build report §10.7 Q19: the paired error, every pair.)
- **REQ-MC-12.15** A household with ample money passes. On the invented exemplar, at a Portfolio
  whose first-year Net Need, grossed up by the withdrawal tax rate, is at most 3% of countable
  wealth, every candidate passes under every Assumption Set and both correlation values, and no
  Life in it has a Forced Equity Sale caused by anything but exhausted cash and bond buckets.
  Whether the buckets are exhausted is judged as the bucket rule sees them when it spends the
  stocks: before the month's tax withheld under REQ-MC-9.14 and December's settlement refund and
  credit arrive in household cash; bonds the bucket rule has spent, but that an unmirrored trade
  left in the holdings (§1, Forced Equity Sale), count as spent. (Dan, 2026-12-20, answering build
  report §10.7 Q17.)
  - *Why:* Dan, 2026-12-19: "Automatic W". A model that fails a household this well off is
    wrong, whatever its tests say.

## 13. Runs and results

The results tables are a Layer 2 decision, not this spec's. (2026-12-17)

- **REQ-MC-13.1** Results are written only to the `montecarlo` schema of SonOfLeo's database. Nothing a Run
  writes goes to any other schema. (2026-07-26; a schema, not a separate database: Dan, 2026-12-20, "I can't
  fathom why this would be anything but a separate schema in the same database.")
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
- **REQ-MC-13.6** A Run stores its results as it goes, in units no larger than one candidate under
  one Assumption Set and correlation value (a sensitivity counts as its own set). Its header
  records it as incomplete until its last unit is stored. An interrupted Run (power loss, a killed
  process) is resumed by its id: the resumed Run simulates only the units not stored, and its
  stored results and report are identical to those of the same Run uninterrupted. A resume is
  refused when the inputs or code version differ from the stored Run's. The report is written only
  when the Run is complete. (Dan, 2026-12-19: "we also want it to save as you go")
  - A candidate's measurement at its Requirement (REQ-MC-12.6) under one correlation value (under
    the first value, with its replays at the Requirement, which run once), and the present-position
    test (REQ-MC-12.10) under one correlation value are units of their own. (Replays with the
    first value's measurement: 2026-12-19) A candidate's agreement (REQ-MC-12.4) spans both
    correlation values; it is a unit of its own, stored before the candidate's measurements. Every
    candidate has one under each set, also where there is nothing to test.
    (2026-12-23) A set's Projected Split and stored Projection Lives are stored
    with its first unit. Results that span candidates (the household's path, the position check,
    the percentile Lives, the chart's Lives, the counts of unsettled plans) are the Run's last
    unit, computed after every other from stored values and values regenerated from the Run's
    inputs; the header records the Run complete when it is stored. A resume keeps the
    Run's id, reads its inputs from the stored Run as a re-run does (REQ-MC-13.4), reads nothing
    from SonOfLeo, and refuses when the stored inputs no longer match the fingerprint the header
    recorded for them. A resume of an id with no stored Run, or of a Run already complete or
    failed, is refused. (2026-12-19)
- **REQ-MC-13.7** The stored units of an incomplete Run can be read while it runs, for a
  provisional view of the trend. A `progress <run-id>` command prints, from what is stored: the
  units done and remaining with the projected hours left; for each finished candidate, under each
  set and correlation done, its Available and Total Requirements (or unreachable), the bankruptcy
  and Stress-free shares at them, and every tested grid amount that failed above a passing one; and the
  Projected Split. Every figure is marked provisional. With `--json` it writes the same as JSON,
  for a script to read. It only reads; it never slows or changes the Run.
  - Under one correlation value alone, a candidate's Requirement is the amount that value's
    search gave (its least tested amount at and above which every tested amount passes), and its
    shares are those its grid point's
    Lives gave (a point decided early counts only the Lives it ran). Once both values are done
    the Requirement is the larger of their two amounts; a value whose search did not test it has
    no shares there, and `progress` says so. Once the candidate's agreement is stored the
    Requirement is REQ-MC-12.4's, with each value's shares from its own Lives there, and once it is
    measured its shares are the measurement's. (Agreement: 2026-12-23)
    The hours left are the remaining units' Lives at the seconds per Life the stored units took.
    (2026-12-19) A remaining unit's Lives are not known until it runs, so they are estimated: its
    Retirement Lives as the mean of the stored units of its kind (candidate, agreement,
    measurement, present position, last; of every stored unit when none of its kind is), plus 2 × 2 × N
    Projection Lives for each set whose Projection Lives have not yet run (the sensitivities that
    reuse the deciding set's share its). Each set's Projected Split is reported at every candidate
    once its first unit is stored. (2026-12-19)
- **REQ-MC-13.8** Units run in an order that sketches the whole curve early: the deciding
  Assumption Set under the first correlation value first; within it, candidates coarse to fine
  (every 12th candidate across the search range, then the 6th, then the 3rd, then the rest); then
  the deciding set's other correlation value, then the other sets, then the sensitivities. The
  order never changes a result (REQ-MC-13.6's identity holds under any order).
  - *Why:* a Run of several days should show the shape of the curve within its first day, so a
    wrong input or a surprise is seen without waiting for the end. (Dan, 2026-12-19: "I would like
    it if the 'save as you go' artifact provided you with info that you could give me preliminary
    results (as trends)")
  - Coarse to fine counts the configured candidates in date order from the first (the first is
    the 1st): each pass takes, in date order, those not yet taken. The other sets run in their
    configured order; the sensitivities in REQ-MC-12.12's order (scheduled Social Security, the
    spouse's income, each alternate rules set as configured, parameter uncertainty); each set or
    sensitivity runs under the first correlation value, then the second, its candidates coarse to
    fine as above. A candidate's
    agreement runs as soon as both its correlation values' units are stored, and its measurement
    as soon as the agreement is; a present-position
    unit runs after its set's candidate units under that correlation value. (2026-12-19)
- **REQ-MC-13.9** A Run keeps its configured threads busy. The Lives at one tested amount (and a
  measurement's, and the Projection Lives) are simulated in parallel across the threads, not one
  after another. The decision at an amount is still made on Lives 1 to *k* in ascending *n*, as on
  one thread: a Life simulated beyond the one that decides it is discarded, and is not counted,
  stored or reported, nor in the counts of unsettled plans. A discarded Life never fails the Run;
  a failing Run names the Life one thread would have named. Every stored result and report,
  including the Lives each tested amount counted, is identical on any number of threads
  (REQ-MC-6.4, REQ-MC-13.4).
  - *Why:* a candidate's unit holds at most two searches, and each search ran its Lives one after
    another, so a Run kept at most two threads busy (sixth build, §13.5). The first full
    real-data Run averaged 1.6 of 8 cores over 43 hours (Hobson's measurement, 2026-12-23). Dan,
    2026-12-23, agreeing with Hobson's recommendation on the sixth build's question 21: "I agree
    with both".
  - *The Life named.* One thread runs the units in REQ-MC-13.8's order; within a candidate's unit
    or its agreement, the Available search before the Total, each search's amounts in the order it
    tests them, and at each amount the replays in the configured order and then Lives in ascending
    *n*. The replays at one amount run in parallel in the same way: those past the first that
    fails are discarded. A measurement's Lives go by Future set (validation, then test), then *n*,
    then the search. (2026-12-23)

## 14. The report

All amounts are in today's dollars. This section says what the report contains; its format is a
Layer 2 decision. (2026-12-17)

- **REQ-MC-14.1** For each candidate, under the deciding Assumption Set and each other set: the
  Available Requirement and Total Requirement, or that the candidate is unreachable; the Projected
  Split; and, at the Available Requirement and at the Total Requirement, under each correlation
  value: the bankruptcy share with its standard error, the Stress-free share, the median Years
  Short among bankrupt Lives (none, not zero, when no Life is bankrupt) (2026-12-18), each replay's result, and the validation and test figures. How the Requirement was found (by
  bisection, confirmed on up to the configured number of amounts above it, the search going on above any that failed, and the two correlation values made to agree on it), and
  every tested amount that failed above a passing one (REQ-MC-12.4). The sensitivities (REQ-MC-12.12). The Start State's Portfolio by tax
  treatment.
- **REQ-MC-14.2** A chart over the candidates, under the deciding set: the Available Requirement and
  the Total Requirement (each plotted at the candidates where it is reachable, even where the other
  is not), and the test set Projection Lives' available funds and countable wealth
  at the 10th, 25th, 50th, 75th and 90th percentiles.
- **REQ-MC-14.3** The household's path (REQ-MC-12.8): the share of Lives crossed by each candidate,
  and the candidates by which a quarter, half and three quarters have crossed.
- **REQ-MC-14.4** The position check (REQ-MC-12.9, REQ-MC-12.10).
- **REQ-MC-14.5** Under the deciding set, for the candidate by which half the Projection Lives have
  crossed (REQ-MC-12.8), a chart of the test Future set's Retirement Lives', under the first
  configured correlation value, countable wealth at each year end at the 10th, 25th, 50th, 75th
  and 90th percentiles, at that candidate's Total Requirement. A bankrupt Life counts as zero
  from its bankruptcy on. When half never cross, the chart is for the latest reachable
  candidate, and the report says so; when no candidate is reachable, there is no chart, and the
  report says so.
- **REQ-MC-14.6** Percentiles are computed as an inclusive linear interpolation (the definition
  spreadsheets call PERCENTILE.INC).
- **REQ-MC-14.7** Every threshold, parameter and Assumption Set value the Run used is printed in the
  report. (Dan, 2026-11-04: "those need all be config that I can change.")
- **REQ-MC-14.8** Every value the Start State lacked and the Run filled (REQ-MC-2.7), every
  Assumption Set value filled from another set or source (REQ-MC-5.2), and every rules data row
  marked as an assumption (rules data, Conventions) is named in the report.

## Waived from testing

| ID | Reason | Approved |
|---|---|---|
| REQ-MC-2.3 | The simulator calls only read routes; enforced by code review. | Dan, 2026-12-18 |
| REQ-MC-13.1 | Enforced by type and check: the results store reaches the database only through `ResultsTransaction`, on its own connection setting (the same database's connection string), and touches only `montecarlo.*` (`Checks/check-results-isolation.sh`). | Dan, 2026-12-18; schema, Dan, 2026-12-20 |
| REQ-MC-3.23 | A rule about what is committed, not about behaviour; enforced by code review and the pre-commit scan for household facts. | Dan, 2026-12-18 |
| REQ-MC-5.7 | That the generators sit behind a single interface is a property of the code's structure; enforced by code review. The two switches are tested. | Dan, 2026-12-18 |
| REQ-MC-4.1 | That no tax, benefit or premium parameter is a constant in code is a property of the code; enforced by code review. The rules data's values are tested where used. | Dan, 2026-12-18 |

## Unenforceable

| ID | Why | Approved |
|---|---|---|
| REQ-MC-13.3 | Binds the people who change the model: whether a change alters what a Life does is a judgment made when the version is raised. No test can tell a code change that should have raised the major number from one that should not. | Dan, 2026-12-18 |
| REQ-MC-13.5 | States a property of the design (nothing depends on results' history), not a behaviour. A test can truncate and regenerate, but cannot show that no future reader depends on history. | Dan, 2026-12-18 |

## Withdrawn

| ID | Text | Reason |
|---|---|---|

# Monte Carlo — build plan (version 1, the financial independence test)

**Written** 2026-12-18 on `montecarlo-build`, from `design.md` (revised), `design-rulings.md`,
`spec-edits.md` and `flags.md`. The spec (`Specs/Behavioral/MonteCarlo.md`) is the authority.

This plan is README step 3 for the Monte Carlo build: twelve slices, each one implementing agent's
session, each naming the requirements its tests will hold to account. Every `REQ-MC` id in the spec
is in exactly one slice or in the spec's Waived or Unenforceable tables (coverage table at the end,
checked mechanically).

## How the slices are run

- **Branches.** Each slice is built on its own branch off `montecarlo-build`
  (`montecarlo-build-s<k>-<name>`) and merged back into `montecarlo-build` when its tests pass. Never
  `main`. Pull with `--rebase` before every commit.
- **The loop per slice** is README's: implement (step 4) → Hobson briefs the test agent with the
  slice's **business description** below, not the design (step 5) → names from the spec and the
  description alone, committed as failing placeholders (steps 6–8) → read the Src (step 9) →
  tests, each assertion seen to fail (step 10).
- **Invented inputs only.** Tests use the exemplar configuration
  (`Tests/Tests.Helpers/MonteCarlo/household.exemplar.json`, made in slice 3), invented Start
  States, hand-built Futures, and the public rules data. The real household configuration is never
  available to the build and is never read, named or approximated in a test (REQ-MC-3.23's rule,
  enforced by review).
- **Test layers.** Pure core functions, converters and the report writer: `Tests/Tests.Isolated/MonteCarlo/`
  (form 1; module-level `let` bindings). Anything that touches a database or the CLI process:
  `Tests/Tests.Integrated/MonteCarlo/` (forms 2, 3, 5; class members, serial). Within the
  Integrated layers, the lowest that holds the behaviour (Tests/README hierarchy).
- **Test names** begin with the REQ ids they verify, then the claim:
  ``REQ-MC-9.13 among tax-deferred accounts an employer plan is drawn before an IRA of the same
  owner``. Never cite a waived or unenforceable id (REQ-MC-2.3, 3.23, 4.1, 5.7, 13.1, 13.3, 13.5),
  not even in a comment: the traceability audit reads that as a stale waiver. Terms of spec §1
  (Funded Ratio, Stress-free Life, Forced Equity Sale, Equity Peak, Available funds, Percentile Life)
  have no id; their tests cite the requirement that uses the term, as each slice says.
- **Shared files.** Slices add files to the same project files. Each `<Compile Include>` goes at its
  place in the order below (never appended blindly, `Src/README.md`); on a rebase conflict in a
  project file keep both sides' entries in this order.

### Compile order of the core (`Src/Business.FinancialServices.MonteCarlo`)

| Slice | Files, in order |
|---|---|
| 1 | `MonteCarloError.fs`, `Units.fs`, `Month.fs`, `ModelVersion.fs`, `RulesData.fs`, `AssumptionSet.fs`, `MarketHistory.fs`, `SharedContracts.fs`, `EmbeddedData.fs`, `RulesProjection.fs` |
| 2 | `DeterministicMath.fs`, `Rng.fs`, `Normal.fs`, `Gamma.fs`, `StudentT.fs`, `Cholesky.fs`, `ParameterConversion.fs`, `FutureGenerators.fs`, `HistoricalReplayGenerator.fs`, `FutureTables.fs`, `Splice.fs` |
| 3 | `HouseholdConfig.fs`, `StartState.fs`, `AssetClassMapping.fs`, `Ages.fs`, `Availability.fs`, `Loan.fs`, `Schedules.fs`, `RunTables.fs` |
| 4 | `TaxYear.fs`, `FederalTax.fs`, `CapitalLoss.fs`, `NetInvestmentIncomeTax.fs`, `SocialSecurityTaxation.fs`, `AdditionalTax.fs`, `Depreciation.fs`, `PassiveLoss.fs`, `StateTax.fs`, `TaxForYear.fs`, `WagesAloneTax.fs` |
| 5 | `SocialSecurity.fs`, `EarningsRecord.fs`, `Marketplace.fs`, `AcaCredit.fs`, `Medicare.fs`, `OutOfPocket.fs`, `Hsa.fs` |
| 6 | `LifeState.fs`, `InitialState.fs`, `BrokerageSale.fs`, `Deferrals.fs`, `AnnualEmployerContribution.fs`, `Grants.fs`, `Proceeds.fs`, `WorkingLife.fs`, `ProjectionLife.fs` |
| 7 | `PlanValues.fs`, `TaxDeferredOrder.fs`, `RothWithdrawal.fs`, `RothConversion.fs`, `Rmd.fs`, `HsaPolicy.fs`, `AssetClassReduction.fs`, `Funding.fs`, `TaxSettlement.fs`, `Rollover.fs`, `RetirementMonth.fs` |
| 8 | `DeterministicPath.fs`, `AcaCap.fs`, `BracketFill.fs`, `Buckets.fs`, `AnnualPlan.fs` |
| 9 | `FundedRatio.fs`, `ForcedEquitySale.fs`, `YearsShort.fs`, `Rescale.fs`, `RetirementLife.fs`, `LifeRunner.fs` |
| 10 | `Percentile.fs`, `Grid.fs`, `PassRule.fs`, `GridSearch.fs`, `Requirement.fs`, `PercentileLife.fs`, `ProjectedSplit.fs`, `Replay.fs`, `TestShare.fs`, `HouseholdPath.fs`, `PositionCheck.fs`, `Scopes.fs`, `FiTest.fs`, `Estimate.fs` |

Slice 10's files sit after slice 9's in the list but reference none of slices 4–9's; if slice 10
merges first, it leaves slice 9's place empty. In `Ui.InterfaceBridge`: contracts
`MonteCarloDataContracts.fs` (1), `MonteCarloHouseholdContracts.fs` (3); converters
`MonteCarloDataConverters.fs` (1), `MonteCarloHouseholdConverters.fs` (3),
`MonteCarloStartStateConverters.fs` (3), `MonteCarloResultsConverters.fs` (12); report writer
`MonteCarloReportWriter.fs` (12); routes `MonteCarloStartStateRead.fs` (3), `MonteCarloRoutes.fs`
(12), after the existing routes — each after the classification files of its layer.

## Dependencies and parallel groups

| Slice | Depends on |
|---|---|
| 1 Foundation and data files | — |
| 2 Futures and random numbers | 1 |
| 3 Household configuration and Start State | 1 |
| 4 Taxes | 1 |
| 5 Social Security and healthcare | 1 |
| 6 Working life and the Projection Life | 1, 2, 3 |
| 7 The retirement month and the funding order | 4, 5, 6 |
| 8 The annual plan and the buckets | 7 |
| 9 The Retirement Life and its outcomes | 2, 8 |
| 10 The financial independence test | 1, 2, 3 |
| 11 The results database | 1 |
| 12 The Run route, the CLI, the report, end to end | 9, 10, 11 |

**Parallel groups** (slices in one group are independent of one another and can run at once on
their own branches):

- **A:** 1.
- **B** (after 1): 2, 3, 4, 5, 11.
- **C** (after 2 and 3): 6, 10. Slices 4, 5 and 11 of group B may still be running.
- **D:** 7 (after 4, 5, 6).
- **E:** 8.
- **F:** 9.
- **G:** 12 (after 9, 10, 11).

The critical path is 1 → 3 → 6 → 7 → 8 → 9 → 12. Slice 10 is off it because the orchestration takes
the Life functions as an argument and is tested with a stub; slice 12 wires the real ones.

---

## Slice 1 — Foundation and data files

**Requirements (3):** REQ-MC-4.2, 4.3, 4.4.

**Creates.** The core project `Src/Business.FinancialServices.MonteCarlo` (referencing `App.Utility`
only), added to `SonOfLeo.slnx`, with its foundations: `MonteCarloError` (implements `IAppError`, no
wildcard `ToMessage`), units of measure, `Month`, `ModelVersion` (with `PolicyId` and
`GeneratorIdentity`), the shared contracts of design §3.11, the core types of rules data,
Assumption Sets and market history, `EmbeddedData` (raw text and versions) and `RulesProjection`
(design §7.2, every named row method). Embedded resources: `RulesData/rules-2027.1.json` derived
from `Specs/Data/MonteCarloRules.md` (every row, table, source and `checked` flag),
`AssumptionSets/assumption-sets-2026-09-30.1.json` derived from `MonteCarloAssumptionSets.md` (with
`filledFrom` marks), `MarketHistory/market-history.version.json` and the linked
`Specs/Data/MarketHistory.csv`. In the bridge: the project reference to the core,
`MonteCarloDataContracts.fs` and `MonteCarloDataConverters.fs`. `Checks/check-montecarlo-data.sh`
and `Checks/check-montecarlo-determinism.sh` (design §7.4, §5.2).

**Depends on:** nothing.

**Testable alone through:** `RulesProjection.valueFor` with an invented rules row and an invented
monthly inflation path; each named row method (COLA, bend points and wage base from the wage index,
married IRMAA thresholds, IRMAA surcharges) on invented inputs; the data converters on the embedded
files (version present, a file without a version refused) and on invented JSON. Expected values are
computed by hand from the spec's arithmetic and the Markdown data files, never by the code under
test.

**Business description.** Public law — tax brackets, deductions, contribution limits, the benefit
formula's figures, premiums, thresholds — is held as a value per year for the years law has set,
and each value carries a rule for carrying it into later simulated years. The rules are: grows with
the simulated life's consumer prices; grows with consumer prices less a configured gap (chained
CPI, default 0.2 points a year); grows with wages (consumer prices plus a real-wage differential);
frozen at its last value; a schedule law has set year by year; or grown at a configured trend over
consumer prices. Over *t* years in which prices grow by a factor F, the chained index grows by
F ÷ (1 + gap)^t, the wage index by F × (1 + differential)^t, a trend by F × (1 + trend)^t. A value for
a year law has set is used as it stands. For a later year Y, with L the last year law set, the value
is the year-L value times the growth of the rule's index over the Y − L years ending January 1 of
Y, rounded once by the row's own rounding (for example down to a multiple of $50) — never
re-rounded year by year. Any part of that span before the as-of date uses the configured as-of
inflation rate in place of simulated prices, with the gap, differential or trend still applied. A
threshold is projected from its own last value, except where law derives it from another and the
row says so (bend points and wage base from the wage index; the married surcharge thresholds from
the single ones; surcharges as multiples of the premium); a row that states its own method (the
cost-of-living adjustment) follows it. The rules data carries a version; a rules file without one is
refused, and the version is what a Run records.

**Tests:** `Tests.Isolated/MonteCarlo/RulesProjection.fs`, `RulesData.fs` (form 1).

---

## Slice 2 — Futures and random numbers

**Requirements (8):** REQ-MC-5.1, 5.2, 5.3, 5.4, 5.5, 5.6, 5.8, 5.9.

**Creates.** `DeterministicMath` (fdlibm ports), the seeded generator and seed map, the normal,
gamma and Student-t draws, the Cholesky factor with its positive-semidefinite check, the parameter
conversion, the lognormal generator (with both switches) and the historical replay generator behind
one interface, the Future-derived tables (cumulative inflation, the stock index and its Equity Peak,
CPI and wage index by January 1, the cost-of-living adjustment by year, every rules value projected
per year) and the replay splice (design §4, §5, §3.3).

**Depends on:** slice 1.

**Testable alone through:** `Rng`, `Normal`, `Gamma`, `StudentT` (golden values for stated seeds);
`ParameterConversion.monthly` (a stated G and σ); `Cholesky.factor`; the two generators; the
Future-derived tables on a hand-built Future. Invented inputs: an invented Assumption Set (stated
returns, volatilities, persistence, correlations), correlation overrides including one that makes
the matrix not positive semidefinite, and the real `MarketHistory.csv` with the Historical set.

**Business description.** A Future is economic weather only: a monthly path of stock total return,
bond total return, cash return and inflation from the as-of date to the horizon. Each month the
stock and bond log returns and an inflation shock are drawn together from a multivariate normal set
by an Assumption Set, with the set's correlations except the stock–bond one, which the Run sets: the
test runs once under each of two configured values, one negative and one positive. A month's
inflation is its mean plus the persistence times last month's deviation from the mean, plus the
shock; the deviation before the first month is the configured as-of inflation less the expected
rate, both as monthly rates. A month's cash return is its inflation plus the set's real cash spread.
Annual figures become monthly as the spec's §5.3 states (log variance s² = ln(1 + σ²/(1 + A)²);
for a geometric mean, A and s² solved together to 10⁻¹²; monthly = annual ÷ 12; inflation's monthly
deviation variance v = σ² / (12 + 2·Σ(12 − k)φ^k) and shock variance v(1 − φ²); rates via
(1 + r)^(1/12) − 1; yields ÷ 12). Over enough months, each series' monthly log mean and variance and
the pairwise correlations measure within four standard errors of what was asked. An Assumption Set
whose correlations, after the override, are not positive semidefinite fails the Run before any Life,
naming the set and the override; values a source did not publish are marked as filled, with where
from. Future *n* of a Future set comes from a seed fixed by the set and *n* alone, so the same set,
*n* and Assumption Set give the identical Future on every run and machine, whatever else the Run
holds or how far it is generated; stated seeds give stated draws. The three Future sets (training,
validation, test) never share a seed. Every Life on Future *n* sees the same Future, the same
cumulative inflation and the same stock index and Equity Peak (the index starts at 1 at the as-of
month; the Peak is its running maximum, that 1 included). With fat tails on, the joint draw is
Student-t with the configured degrees of freedom, scaled so each series' variance and the
correlations equal the normal draw's; with parameter uncertainty on, each Future draws its stock
and bond expected returns once from normals centred on the set's values. A historical replay is one
Future read from monthly market history from a configured start month: stock and bond total
returns, bill return as cash (not inflation plus a spread), consumer prices as inflation; the
brokerage's income is split by the Historical set's yields. The market history file carries a
version the Run records.

**Note for the test agent:** the two switches are tested, but the requirement that lists them is
waived; cite REQ-MC-5.4 (stated seeds give stated Student-t and parameter draws) and REQ-MC-5.3 (the
four-standard-error measurement holds with fat tails on).

**Tests:** `Tests.Isolated/MonteCarlo/RandomNumbers.fs`, `Futures.fs`, `HistoricalReplay.fs`
(form 1).

---

## Slice 3 — Household configuration and Start State

**Requirements (16):** REQ-MC-2.1, 2.4, 2.5, 2.6, 2.7, 2.8, 3.1, 3.2, 3.3, 3.13, 3.15, 3.16, 3.17,
3.18, 3.21, 3.22.

**Creates.** Core: `HouseholdConfig` (types and validation, every error named), `StartState`,
`AssetClassMapping`, `Ages` (a Person's age in a month), `Availability.classify` (spec §1, Available
funds), `Loan` (amortisation), `Schedules` (Floor Lines, Lump Sums, Loans, rent by month) and
`RunTables` (design §3.2). Bridge: `MonteCarloHouseholdContracts.fs`, `MonteCarloHouseholdConverters.fs`
(the strict reader, design §8.2), `MonteCarloStartStateConverters.fs` (route JSON → Start State),
`Routes/MonteCarloStartStateRead.fs` (calls the existing read routes, design §2.3). Test helpers:
`Tests/Tests.Helpers/MonteCarlo/household.exemplar.json` (an embedded resource; invented household
per design §8.3) and `MonteCarloExemplar.fs` (loads it; builds a matching invented Start State).

**Depends on:** slice 1.

**Testable alone through:** the strict reader on the exemplar and on invented variants (an item
removed, an unknown item added); `HouseholdConfig.create` with an invented Start State;
`StartState` conversion from invented route-contract records; `AssetClassMapping.classify`;
`Schedules` and `Loan.amortisation` on invented lines and loans; `Availability.classify` on invented
accounts, owners and dates. The route read is tested once against the SonOfLeo test fixture
(Integrated, form 2): it returns the fixture's Persons, accounts with their latest snapshot on or
before the date, cash and liability balances, Property uses.

**Business description.** The Run starts from the household's position on the as-of date, read from
SonOfLeo through its existing read routes only: the Persons; every active Investment Account with its
latest snapshot on or before the date (tax treatment, owners, each line's Security, Benchmark,
investment type, value, reported cost basis and reported lots where present, and the account's
contribution basis); each ledger cash account's and liability's balance; each Property's use.
Balance Accounts are not read. An active Investment Account with no snapshot on or before the date
counts as zero and is named in the report. The household configuration is a file supplied at run
time; a missing required item, or an item the simulator does not recognise, fails the Run before any
Life, naming the item. It names the primary Person and the spouse by Person name; both must exist in
the Start State, and their birthdates come from SonOfLeo, never from the file. Amounts "in today's
dollars" are in the as-of date's dollars. Every Investment Account line maps to stocks, bonds or cash
by the configured mapping — by Benchmark, or by investment type when the Security has no Benchmark;
an unmapped line fails the Run naming the account and Security. The configuration says which ledger
cash accounts are household cash and which liabilities are settled from it at the start; every
other liability must be named by a Loan or explicitly excluded; an unclassified cash account or
liability fails the Run naming it. A taxable line needs a reported cost basis (else the Run fails,
naming account and Security); its holding period comes from its reported lots, or without lots its
shares count as long-term from twelve months after the as-of date. A Roth account's contribution
basis is the Start State's; when absent it is zero and the report names the account. Each Investment
Account has a configured kind (brokerage, employer plan, IRA, Roth IRA, Roth employer plan, HSA);
every taxable account is a brokerage and all of them together are the one brokerage; a missing kind
or one at odds with the tax treatment fails the Run naming the account. A Floor Line (name, monthly
amount in today's dollars, indexation, start — a date or the Retirement Date — and end — a date, the
Retirement Date or none) is charged in every month from start to end inclusive that falls on or
after the Retirement Date; a line may be tagged as a rental Property's expense. A Loan (balance,
rate, payment, next payment month, optionally the rental it finances) is a fixed-nominal Floor Line
ending with the payment that pays it off, its interest each month the amortisation schedule's; a Loan
naming a ledger liability whose Start State balance differs by more than the configured tolerance
fails the Run, naming the loan and both balances. Rent is a schedule of fixed-nominal monthly amounts
from their start months, received from the Retirement Date. The rental's suspended losses, the
capital loss carryforward and the HSA's unreimbursed expenses, as of the Retirement Date, each
default to zero. The thresholds, correlations, deciding set, policy parameters, search range, grid,
N, replay months and window, discount and withdrawal tax rates, take-home rate, medical trend
(default: Part B's), chained gap (default 0.2 points), as-of inflation, fat-tail degrees of freedom
(default 5; it must exceed 2, else the Run fails naming it), parameter-uncertainty deviations,
drawdown depth, K, bucket years, ACA margin, bracket, HSA tier, service start, age-21 benchmark
premium and an optional real-wage differential are all read from the configuration, with those
defaults.

**Tests:** `Tests.Isolated/MonteCarlo/HouseholdConfiguration.fs`, `StartState.fs`, `Schedules.fs`
(form 1); `Tests.Integrated/MonteCarlo/StartStateRead.fs` (form 2, `[<Collection("SharedTestData")>]`).

---

## Slice 4 — Taxes

**Requirements (2):** REQ-MC-7.7, 7.8.

**Creates.** The year's tax record and the pure tax functions: federal (brackets, standard
deduction, qualified dividends and long-term gains stacked above ordinary income), capital loss limit
and carryforward, net investment income tax, Social Security taxation, additional tax on early
withdrawals, rental depreciation per asset, the passive-loss allowance and suspension, state tax for
the rules data's states, `TaxForYear`, and `WagesAloneTax` (used by slice 7).

**Depends on:** slice 1.

**Testable alone through:** `TaxForYear.compute` and each component on an invented year's income
(wages, distributions, interest, dividends, gains, Social Security, rent, expenses, depreciation
assets) with the rules values of a year law has set (2026 or 2027), so expected figures are worked by
hand from `Specs/Data/MonteCarloRules.md`.

**Business description.** Each calendar year the household's federal and state income tax is
computed under that year's rules, filing jointly. Ordinary income is tax-deferred withdrawals and
conversions, taxable Social Security, interest, the rental's net result, and short-term gains;
qualified dividends and long-term gains stack above ordinary income at their own rates. The net
investment income tax applies as law defines that income (interest, dividends, net gains after the
loss limit, the rental's net income when positive; never retirement-account distributions). Net
capital losses offset ordinary income up to the annual limit, and the rest carries forward. The
capital loss carryforward from working life is taken as wholly long-term, so it offsets long-term
gains first (a flagged least-favourable reading). The additional tax on an early withdrawal is
computed on income already counted, never added to income. State tax follows the rules data for the
configured state; a state the rules data does not carry fails the Run, naming it. From the Retirement
Date the rental's net result each year is rent, less its tagged Floor Lines other than loan principal,
less its Loan's interest, less the year's depreciation; depreciation is per asset, from its basis
and the month placed in service, by the rules data's method, period and convention for residential
rental property, and ends with the period. The household participates actively. A rental loss is
deductible only as far as the passive-loss allowance permits at that year's income as the rule
defines it (which leaves out taxable Social Security and the loss itself); the allowance and its
phase-out are not indexed; the rest is suspended, added to the configured suspended losses, and
released against later rental profit or as the allowance permits.

**Tests:** `Tests.Isolated/MonteCarlo/Taxes.fs`, `Rental.fs` (form 1).

---

## Slice 5 — Social Security and healthcare

**Requirements (9):** REQ-MC-3.19, 3.20, 7.2, 7.3, 8.2, 8.3, 8.4, 8.5, 8.7.

**Creates.** `SocialSecurity` (indexed earnings, AIME, PIA from bend points, first benefit month,
claiming reductions and delayed credits, the spousal benefit as flagged, cost-of-living increases,
payable fraction), `EarningsRecord`, `Marketplace` (premium by age), `AcaCredit`, `Medicare`
(premiums, surcharge tiers, $0.10 rounding), `OutOfPocket`, `Hsa` (which withdrawals are tax-free).

**Depends on:** slice 1.

**Testable alone through:** each function on invented birthdates, earnings records, claiming ages,
cost-of-living factors, incomes and household sizes, with rules values for years law has set, so the
expected figures are worked by hand from the rules data.

**Business description.** Each Person's earnings record is in the configuration; the primary
Person's configured record ends with the year before the as-of year (an entry for the as-of year or
later is an unrecognised item). From the as-of year to the year before the Retirement Date's, the
primary Person's earnings are the configured level — the wage base each year by default, or an
amount in today's dollars grown by the wage index and capped at the wage base; in the Retirement
Date's year they are that year's wages before the Retirement Date as income tax counts them (base
salary less pre-tax plan and HSA contributions, plus bonus and vesting proceeds), capped at the wage
base; after it, zero. That excludes pre-tax deferrals that Social Security wages would include (a
flagged least-favourable reading). The spouse's record is as configured, with no future earnings.
Each Person's benefit begins in the month the rules data's claiming-age rules give for the
configured claiming age; a Person with no earnings record receives the spousal benefit only. The
amount follows the rules data: indexed earnings, the primary insurance amount at eligibility, the
claiming-age reduction or credit, the spousal benefit, and cost-of-living increases from the Life's
inflation. A spousal benefit begins no earlier than the worker's own, is reduced for early claiming by
the spousal schedule, and earns no credit for delay. For a Person entitled to both, the build computes
the rules data's "larger of own and spousal" and law's "own plus the reduced excess of half the
worker's amount over own", and pays the smaller (a flagged least-favourable reading). The test uses
payable benefits: scheduled benefits times the payable fraction for the year; scheduled benefits are
also reported. From the Retirement Date until 65 a Person is on the marketplace: the premium is the
configured age-21 benchmark premium times the age-curve ratio for the Person's age (their age on the
month's first day), grown by the medical trend over the Life's inflation. The premium tax credit
comes from the year's ACA income (which includes non-taxable Social Security), the year's applicable
percentages and the prior year's poverty line, for the configured tax household (default the two
Persons); none above the income cap, none below the lower limit (Medicaid is not modelled; the full
premium is paid). Each month's marketplace outflow is the premium less an equal share of the credit
the year's plan estimated; in December the credit on actual income replaces the estimate and the
difference is paid or refunded, with no cap on repaying an excess. From 65 a Person is on Medicare:
Part B and Part D premiums with the surcharge for the tier of the household's Medicare income from
two years earlier (for a year wholly before the Retirement Date's year, the configured base salary
plus bonus; for the Retirement Date's year, as the wages-in-that-year rule computes it), plus
configured supplemental coverage; all grow by the medical trend over inflation, and Medicare
premiums round to $0.10. Out-of-pocket is a configured amount per Person per year, grown the same
way. An HSA withdrawal is tax-free when it pays qualified costs as they arrive (out-of-pocket at any
age; from the holder's 65th birthday, Medicare Part B and D premiums and surcharges, not
supplemental or marketplace premiums) or is within the unreimbursed total (the configured amount,
plus qualified out-of-pocket paid from other money since, less what the HSA reimbursed); any other
withdrawal is ordinary income, with the additional tax before 65.

**Tests:** `Tests.Isolated/MonteCarlo/SocialSecurity.fs`, `Healthcare.fs` (form 1).

---

## Slice 6 — Working life and the Projection Life

**Requirements (11):** REQ-MC-2.9, 3.4, 3.5, 3.6, 3.7, 3.8, 3.9, 3.10, 3.11, 6.1, 8.1.

**Creates.** `LifeState` (one backing array, reset whole from a snapshot, design §3.4),
`InitialState` (Start State and configuration → the as-of state, lots included), `BrokerageSale`,
`Deferrals`, `AnnualEmployerContribution`, `Grants`, `Proceeds`, `WorkingLife.step` (one month
before the Retirement Date) and `ProjectionLife` (as-of month to the search end, a snapshot and the
recorded figures at the first of each candidate month).

**Depends on:** slices 1, 2, 3.

**Testable alone through:** `WorkingLife.step`, `Deferrals.forMonth`,
`AnnualEmployerContribution.forYear`, `Grants.vest`, `Proceeds.netAfterAllowance`,
`BrokerageSale.sell`, `Life.runProjection` on the exemplar configuration and an invented Start State,
with hand-built Futures (for example stocks +1% a month, bonds and cash 0, inflation 0) so balances
can be worked by hand.

**Business description.** Before the Retirement Date the household's spending, taxes, rent and
healthcare belong to working life and are not modelled; what is modelled is what earnings put into
the investment accounts. The primary Person works in every month that begins before the Retirement
Date. Base salary is an annual amount from its effective date, raised each January after it by the
configured raise, paid in twelve equal parts. Into the named employer plan go: pre-tax and Roth
deferrals as percentages of base salary; a bonus deferral (default zero) taken from the bonus and
contributed pre-tax; an employer match from a schedule of the deferral percentage to an employer
percentage of the same pay, computed on deferrals actually made; and an annual employer
contribution, a percentage of the year's base salary up to a pay cap, the percentage chosen by bands
of age plus years of service on January 1, paid in the configured month of the next year when the
Person worked that December — even when the Retirement Date comes before that month. A Person's
employee contributions in a year stop at the deferral limit for their age, counted in date order,
pre-tax before Roth within a pay period, a bonus deferral when the bonus is paid; the catch-up part is
Roth when the prior year's wages exceed the Roth catch-up threshold. For the as-of year, wages before
the as-of date count as if paid at the configured salary and bonus. Other contributions are a
monthly amount per account (fixed or indexed to prices) and dated lump contributions; an HSA's may
instead be the year's limit for the coverage tier and holder's age less a configured employer
amount, both paid in twelve equal parts. The bonus is a percentage of the previous year's base
salary, paid in its month in each year the Person works that month. A stock grant is worth its value
at grant (or on the as-of date) grown by the stock index until it vests; a new grant of the
configured nominal value is made each year on its day while the Person works, vesting after the
configured years (default 3); a grant vests only if the Person works in its vesting month, else it
is forfeited. Bonus and vesting proceeds, after any bonus deferral, are taken net at the take-home
rate; each year the spending allowance (today's dollars, indexed to prices) is kept back from the
net proceeds in the order they arrive, and the rest goes to the brokerage in the month received.
New money buys each account's target mix (in the brokerage, a holding per asset class); nothing is
sold to rebalance while working. A brokerage sale's basis is the holding's average cost; its holding
period is first in, first out; within the asset class being reduced, the holding with the least
unrealised gain as a fraction of its value is sold first. The Projection Life steps from the as-of
date's month to the end of the search range with the Person working throughout, and at the first of
each candidate month records its state: every holding with its basis, cash, each Roth account's
contribution basis, the outstanding grants and the earnings record to date.

**Tests:** `Tests.Isolated/MonteCarlo/WorkingLife.fs`, `BrokerageSale.fs`, `ProjectionLife.fs`
(form 1).

---

## Slice 7 — The retirement month and the funding order

**Requirements (18):** REQ-MC-3.12, 3.14, 6.5, 7.1, 7.4, 7.5, 7.6, 7.9, 7.10, 9.3, 9.4, 9.8, 9.9,
9.10, 9.11, 9.12, 9.13, 10.4.

**Creates.** `PlanValues` (the plan as a month uses it, so this slice is testable before slice 8
builds plans), `TaxDeferredOrder`, `RothWithdrawal`, `RothConversion`, `Rmd`, `HsaPolicy`,
`AssetClassReduction` (which class a withdrawal reduces, and the mirrored exchange), `Funding.fundMonth`
(each band's order, caps as room, the exhausted order, bankruptcy), `TaxSettlement` (instalments,
December true-up, the carried amount, the Retirement Date year's wages-alone subtraction),
`Rollover` (the Roth employer plan at the Retirement Date) and `RetirementMonth.step`.

**Depends on:** slices 4, 5, 6.

**Testable alone through:** `RetirementMonth.step` and `Funding.fundMonth` on an invented state, an
invented plan (planned withdrawal, instalment, credit share, room under a cap) and a hand-built
Future; `Rmd.minimumFor`; `RothWithdrawal.split`; `TaxSettlement.december`; the pre-retirement Lump
Sum through slice 6's `WorkingLife.step`.

**Business description.** Within a month after the Retirement Date, in order: holdings grow by their
asset class's return; income arrives (rent, Social Security, interest and dividends); the required
outflows are computed; the policy funds them; and in December the required minimum distributions
are topped up, then the buckets are refilled if the stock index is at its Equity Peak, then the
year's taxes are settled, including the tax on both. In the Retirement Date's month, growth is
followed by the Roth employer plan's rollover into the Roth IRA (its basis becoming contribution
basis), the bucket arrangement and the year's first plan. In the brokerage each class's total return
is split into its income yield and a price return: stock income is qualified dividends, bond income
ordinary, both taxable in the year; before the Retirement Date the income is reinvested and adds to
basis, from it the income goes to household cash. Household cash outside tax-advantaged accounts earns
the cash return, taxed as ordinary interest; returns inside tax-advantaged accounts are untaxed.
Floor Lines indexed to prices are inflated monthly by the Life's inflation from the as-of date; fixed
lines are not. A month's required outflows are the Floor Lines due, Lump Sums, healthcare premiums
(net of the plan's credit share) and out-of-pocket costs, and the month's tax instalment; before the
Retirement Date only Portfolio Lump Sums, sold from the brokerage, with any shortfall paid from
earnings (not modelled). From the Retirement Date every Lump Sum is Portfolio-funded whatever its
configured funding; Lump Sums are not part of Net Need. The spouse's income is left out of the test;
in its sensitivity it offsets Net Need and is taxed as wages. Tax is estimated by the year's plan and
paid in equal monthly instalments (in the Retirement Date's year, over the months from that month);
in December the actual tax is computed and the difference paid or refunded; a true-up owed is
funded like any outflow, and the further tax and credit change from those withdrawals are carried to
January as a required outflow; anything still carried at the Horizon is ignored. In the Retirement
Date's year, the wages before it (base salary less pre-tax plan and HSA contributions, plus bonus
and vesting proceeds, gross) count in the year's income for tax, ACA and Medicare, and the Life pays
the year's whole tax less the tax on those wages alone (federal and state, as the only income, full
standard deductions); for an as-of year those wages are taken at the configured salary and bonus.
Each Person's age-dependent rules (59½, 65, claiming age, RMD age) go by their own birthdate and own
accounts; a Person's age in a month is their age on its first day unless the rules data says
otherwise. Funding: household cash first (except qualified medical costs the HSA pays from 65), then
the planned tax-deferred withdrawal, then the band's order. Before the primary Person is 59½: the
brokerage; when it is empty, the employer plan under the rule of 55 (separated in or after the year
they turned 55, plan permits partial withdrawals, not rolled to an IRA); then Roth contribution
basis. From 59½ to 65: tax-deferred accounts up to the ACA cap's room, then the brokerage, then Roth.
When every permitted source is empty or at its cap, the policy withdraws beyond any cap from any
remaining account other than the HSA whose withdrawal carries no additional tax — in the band's order
with caps lifted, then other permitted tax-deferred accounts, then Roth — and never takes a
withdrawal carrying additional tax; when outflows still cannot be met the Life is bankrupt and stops.
Among tax-deferred accounts only those available by their owner's age or the rule of 55 are drawn:
employer plans before IRAs, the older owner's first, the larger balance first. From each Person's RMD
age (by birth year) each of their tax-deferred accounts distributes at least its prior December 31
balance over the divisor for their age; what the year's withdrawals have not met is distributed in
December; a distribution beyond the outflows is taxed and reinvested in the brokerage; Roth accounts
have none; RMDs begin at the Retirement Date. A Roth conversion, when the policy's parameter says so
(the baseline's is off), is taxed as ordinary income and starts its own five-year clock. Roth IRA
withdrawals come out basis, then conversions oldest first, then earnings; basis is free of tax at any
age; a Roth employer plan withdrawal before 59½ is basis and earnings in proportion; Roth earnings
are treated as never qualified (a flagged least-favourable reading). The HSA pays nothing before the
holder's 65th birthday; from 65 it pays the household's qualified medical costs as they arrive while
it holds money; the unreimbursed total is never spent. Which asset class a withdrawal reduces is the
bucket rule's: cash first, then bonds, then stocks — or stocks when the index is at its Equity Peak.
When the account drawn lacks that class, it sells what it holds and an equal value of the bucket's
class is exchanged into stocks inside tax-deferred accounts (untaxed, not a withdrawal), as far as
their holdings allow.

**Tests:** `Tests.Isolated/MonteCarlo/RetirementMonth.fs`, `Funding.fs`, `TaxSettlement.fs`,
`RmdRothHsa.fs` (form 1).

---

## Slice 8 — The annual plan and the buckets

**Requirements (9):** REQ-MC-8.6, 9.1, 9.2, 9.5, 9.6, 9.7, 10.1, 10.2, 10.3.

**Creates.** `DeterministicPath` (the Assumption Set's expected path), `AcaCap` (the cap, its room,
the no-cap year), `BracketFill`, `Buckets` (targets, arrangement, refill) and `AnnualPlan.make` (the
projection on a scratch state, the iteration from zero, the 100-iteration failure), with the policy's
name, version and parameters recorded per Life.

**Depends on:** slice 7.

**Testable alone through:** `AnnualPlan.make` on an invented state at a plan's start (including an
ACA-cliff case whose income sits just under the cutoff, and a case built not to converge);
`BracketFill`; `AcaCap`; `Buckets.targets`, `.arrange`, `.refill` on invented holdings across
brokerage, employer plan, IRAs and Roth.

**Business description.** A policy is a named, versioned set of rules and parameters; version 1 has
the baseline, and every Life records the policy and parameters it ran under. Each January after the
Retirement Date (and in the Retirement Date's month for its first year, after that month's growth)
the policy plans the year's remaining months: the expected outflows, the planned tax-deferred
withdrawal, the RMDs, any Roth conversion, the expected premium tax credit and the tax estimate. The
plan is a deterministic projection of the remaining months from the balances at its start, under the
Life's own rules, at the expected values of the Assumption Set under test (also in a historical
replay, and under parameter uncertainty the set's values, not the Future's draws): monthly stock and
bond returns (1 + G)^(1/12) − 1 with G the geometric expected return; Social Security, rent, Floor
Lines and Lump Sums taken as known. The projection never makes a Life bankrupt: an outflow it cannot
fund is left unfunded and the projection continues. The bands go by the primary Person's age; the
planned withdrawal is taken in equal monthly parts over the months whose band draws tax-deferred
accounts first; in a year with months of both bands it is the larger of the 59½–65 months' need and
the bracket fill, within the ACA room. Tax estimate, planned withdrawal and expected credit depend on
one another and are solved together, starting from no withdrawal, no tax and no credit, until none
changes by $1 or more; a plan not converged after 100 iterations fails the Run, naming the Life and
the year. An unplanned tax-deferred withdrawal is limited, where a cap applies, to the room left: the
cap less year-to-date income and the income still planned. From 65, tax-deferred accounts fund
outflows first until the year's ordinary taxable income (taxable Social Security counted) reaches the
top of the configured bracket (default 12%), then the brokerage, then Roth; the planned withdrawal is
the amount that fills the bracket even beyond the outflows, the unused part reinvested in the
brokerage; when ordinary taxable income would exceed the bracket without any tax-deferred
withdrawal, none is planned beyond RMDs. In any year either Person is on the marketplace the policy
keeps ACA income at or below the credit cutoff less the configured margin wherever it has a choice,
counting brokerage sales for the buckets; where outflows cannot be met otherwise it exceeds the cap
and loses the credit; in a year whose wages alone exceed the cutoff there is no cap. Healthcare cost
does not otherwise steer the policy. At the Retirement Date the Portfolio less the HSA is arranged
into three household buckets: cash, the configured years of the year's need; bonds, the configured
years of the same; stocks, the rest. The year's need is the Net Need of the twelve months from the
arrangement (at a refill, from the next January) at the month's levels with no further inflation and
healthcare at full premium with no credit, times (1 + the withdrawal tax rate). Cash and bonds are
held in the rule-of-55 employer plan first, then other tax-deferred accounts, then the brokerage only
for what those cannot hold; Roth holds only stocks; the brokerage holds stocks except that its own
bonds and cash at the Retirement Date are kept and count toward the buckets. Arrangement and refills
are exchanges inside tax-deferred accounts, untaxed; only what they cannot hold is sold in the
brokerage, realising gains taxed in the year and limited to the room under the ACA cap (at the
arrangement, the cap less year-to-date income; the first plan then counts those gains). In
December, when the stock index is at its Equity Peak, cash and bonds are refilled to their targets
from stocks; otherwise not.

**Tests:** `Tests.Isolated/MonteCarlo/AnnualPlan.fs`, `Buckets.fs` (form 1).

---

## Slice 9 — The Retirement Life and its outcomes

**Requirements (4):** REQ-MC-6.2, 6.3, 11.1, 11.2.

**Creates.** `FundedRatio` (annuity vectors per Assumption Set and candidate; the ratio, with its
fully-funded case), `ForcedEquitySale`, `YearsShort`, `Rescale.forRetirement`, `RetirementLife`
(`Life.runRetirement` returning the outcome record) and `LifeRunner` (the real `ILifeRunner`,
including replay Lives on splices and the window-end stop).

**Depends on:** slices 2 and 8.

**Testable alone through:** `Rescale.forRetirement` on an invented snapshot; `FundedRatio.compute`
on invented levels and schedules; `Life.runRetirement` on the exemplar with hand-built Futures; the
reuse test (Life n after Life m on one state equals Life n alone).

**Business description.** A Retirement Life for Future *n*, Retirement Date *m* and a tested pair
(available amount, locked amount, in today's dollars) starts from Projection Life *n*'s state at *m*.
Each amount is converted to that month's dollars by the Life's own cumulative inflation; every
available holding is multiplied by one factor so available funds equal the available amount, every
locked holding by another so locked funds equal the locked amount; cost basis and contribution basis
move with their holdings; a Roth account's contribution basis is available and the rest of the
account locked, each scaled by its own factor, the basis never above the balance; the HSA is not
rescaled. If the Projection Life had no available funds, the available amount enters the brokerage
at its target mix with basis equal to the amount; if no locked funds, the locked amount enters the
primary Person's employer plan at its target mix. Available funds are household cash, the brokerage,
the named last employer plan when the Retirement Date is in or after the year the primary Person
turns 55 and the plan permits partial withdrawals, Roth IRA contribution basis, and every account
whose owner has reached 59½, each by its own owner's age, counted after the policy's rollover. The
Life then steps to the Horizon (its last month is the last that begins before the Horizon birthday)
or until bankrupt. A Life is a pure function of its inputs: the same inputs give identical results,
including when Lives are run one after another on reused working storage. Every Projection Life
records its available funds, countable wealth and cumulative inflation at the first of each
candidate month. Every Retirement Life records whether it was bankrupt (month and Years Short,
rounded half up to one decimal), each Forced Equity Sale (a month after the Retirement Date in which
equity held is reduced, net of equity bought, to fund outflows while the index is further below its
Peak than the configured depth; exchanges that keep equity unchanged are not sales), its lowest
Funded Ratio and that month, whether it was Stress-free (not bankrupt, no Forced Equity Sale, Funded
Ratio never below K), the Portfolio and countable wealth at each year end, and the year's taxes,
healthcare and credit; year-end values are nominal with the Life's cumulative inflation, so any can
be deflated. The Funded Ratio, measured at each month's end, is the Portfolio (tax-deferred balances
reduced by the withdrawal tax rate) over the present value of the remaining Floor Lines, Lump Sums
and healthcare less rent and Social Security to the Horizon: flows start at their levels in the Life
that month and only grow deterministically from there (prices at expected inflation; healthcare at
expected inflation plus the medical trend, at full premium with no credit and no surcharge, and with
no age curve or switch to Medicare — the spec's literal words, flagged; Social Security payable,
indexed to prices, a not-yet-entitled Person's amount projected to entitlement; fixed flows fixed),
discounted at (1 + real rate)(1 + expected inflation) − 1 applied monthly; a present value of zero or
less is fully funded and passes any minimum. The results database keeps each Life's record where the
report uses it and aggregates elsewhere. Tests of the Funded Ratio, Stress-free Life and Forced Equity
Sale cite REQ-MC-11.1, which records them.

**Tests:** `Tests.Isolated/MonteCarlo/Rescale.fs`, `FundedRatio.fs`, `RetirementLife.fs` (form 1).

---

## Slice 10 — The financial independence test

**Requirements (15):** REQ-MC-4.5, 12.1, 12.2, 12.3, 12.4, 12.5, 12.6, 12.7, 12.8, 12.9, 12.10,
12.11, 12.12, 12.13, 14.6.

**Creates.** `Percentile.inclusive`, `Grid`, `PassRule`, `GridSearch`, `Requirement`,
`PercentileLife`, `ProjectedSplit`, `Replay` (qualifies, window, passes, the replay table),
`TestShare`, `HouseholdPath`, `PositionCheck`, `Scopes` (main and sensitivities), `FiTest.run`
(residency groups, the replay phase, scans with early decision, measurement, path, chart Lives,
approximation check, present position, position check; parallelism and task order as parameters;
the lowest-indexed failure named) and `Estimate`.

**Depends on:** slices 1, 2, 3. Not on 4–9: the orchestration takes the Life functions as an argument.

**Testable alone through:** the pure pieces on invented numbers (`PassRule.decide` on counts,
`GridSearch` with an invented pass oracle, `PercentileLife.rank` with ties, `TestShare.failing`,
`HouseholdPath.crossings`, `Replay.window` near the Horizon, `Percentile.inclusive` at p = 0, 1 and
in between), and `FiTest.run` with a stub `ILifeRunner` whose outcomes are chosen per (Future set,
n, candidate, amount), small N and a few candidates.

**Business description.** Candidate Retirement Dates are the first of each month from the
configured search start (default the first of the month on or after the primary Person's 55th
birthday) to the search end. A candidate passes at a tested pair under an Assumption Set when, across
the Retirement Lives of a Future set: the share of bankrupt Lives is at most the maximum failure
rate, the share of Stress-free Lives is at least the configured share, and every historical replay
passes. This is run once under each of the two stock–bond correlation values; each Assumption Set
under each value has its own Futures and Projection Lives. For each candidate and set, the Projected
Split is the available and locked funds, in today's dollars, of the validation set's median Life by
countable wealth there under the first correlation (Lives ranked in today's dollars; the pth
percentile Life is rank ⌈p × N / 100⌉, rank 1 at least, ties by lowest n). The Available Requirement
is the least available amount that passes with locked funds held at the Split's; the Total
Requirement the least total that passes in the Split's proportion (when the Split's locked funds are
zero the two are equal; when the Split is zero the Total's pairs are wholly available). Each is the
least amount on a grid from zero to the ceiling in the configured step (the ceiling always tested) at
and above which every grid amount passes; a candidate that fails at the ceiling is unreachable; every
grid amount failing above a passing one is reported. The search runs under each correlation with the
one Projected Split, and each Requirement is the larger of the two; unreachable under either is
unreachable. A position meets a Requirement when its available funds reach the Available
Requirement and its countable wealth the Total, in today's dollars. Each Future set has N Futures
(N below 1,000 fails the Run before any Life); the search uses the validation set; at each
Requirement the bankruptcy and Stress-free shares are measured on the test set under both
correlations and reported beside validation, each with standard error √(p(1 − p)/N); a test share
failing its threshold by more than two standard errors under either is reported as failing. Each
configured replay start month whose history covers the configured minimum window gives one
Retirement Life per candidate, pair and set, starting from that set's validation median Life
rescaled, living the history from the start month; it passes when not bankrupt within the window and
its Funded Ratio at the window's end is at least K. The window runs from the candidate for the
configured length, ending at the Horizon if sooner; the Life lives on past it for the records. A
replay's Funded Ratio uses the set's expected inflation. The household's path: each of the deciding
set's test-set Projection Lives under the first correlation crosses at the first candidate where its
own available funds and countable wealth, deflated by its own inflation, meet the Requirement; the
share crossed by each candidate is reported. The position check compares the Start State's available
funds and countable wealth (no growth, each owner's age at the candidate) with every candidate's
Requirement and names the earliest met. When the first of the month after the as-of date is a
candidate, the Run also tests retiring then as the household stands — Lives from their own state,
not rescaled, every set and both correlations, validation and test, replays from the median Life's
own state. The curve is the deciding set's; every other set is searched the same way and reported.
Under the deciding set the Requirement is also found with scheduled Social Security, with the
spouse's income, under each alternate rules set (each with its own Projection Lives and Projected
Split; the curve always uses the current rules), and with parameter uncertainty (own Projection
Lives and Split, both correlations); none changes the curve. For each candidate the 10th, 50th and
90th percentile Lives of the deciding set's test Projection Lives are retired unrescaled on their
own Future, and whether each was bankrupt (Years Short) and Stress-free is set beside whether it
meets the Requirement. Percentiles of values are inclusive linear interpolation (PERCENTILE.INC).

**Tests:** `Tests.Isolated/MonteCarlo/Search.fs`, `Replays.fs`, `PathAndPosition.fs`,
`FiTestOrchestration.fs`, `Percentile.fs` (form 1).

---

## Slice 11 — The results database

**Requirements (2):** REQ-MC-2.2, 13.2.

**Creates.** In `App.DataAccessLayer`: `SimulationResults.fs` (the results data source,
`ResultsTransaction`, results-only execute functions) and two `DalError` cases. The results project
`Src/Business.FinancialServices.MonteCarloResults`: `ResultsContext`, its error DU, one entity module
per table of design §9.2 (`persist`, `persistBatch`, `fetchByRunId`), `Run.markCompleted`, the report
read. `DbMigration/MonteCarloScripts/` and the Migrator's `--target results` family (existing
invocation unchanged — verified by running it, reported in the slice report, since no requirement
covers the migration tool). The results test database's connection in the integrated tests'
settings and the throwaway-database setup.

**Depends on:** slice 1.

**Testable alone through:** the store's round trip on the results test database (form 3: a
test-owned `ResultsTransaction`, rolled back) with invented rows — a Run header with an invented
Start State JSON, configuration JSON and data-file contents; scopes, grid points, Requirements,
replay results, Lives (one fully funded).

**Business description.** Every Run records a header: its start instant, the as-of date, the Start
State exactly as it was read, the household configuration exactly as read, the rules data version
(and the rules data itself), each alternate rules set, each Assumption Set and every value used, the
market history file's version (and content), the Future sets and the number of Lives in each, the
policy with its parameters, the code version and the model version (major and minor). The Start
State is stored whole as read, so a Run is always explained from what it stored, never by reading
SonOfLeo again for its date; what is written reads back identical. Results live in their own
database, separate from SonOfLeo's.

**Tests:** `Tests.Integrated/MonteCarlo/ResultsStore.fs` (form 3; serial; its own collection class,
since it uses the results database, not the SonOfLeo fixture).

---

## Slice 12 — The Run route, the CLI, the report, end to end

**Requirements (9):** REQ-MC-6.4, 13.4, 14.1, 14.2, 14.3, 14.4, 14.5, 14.7, 14.8.

**Creates.** `Ui.InterfaceBridge/Routes/MonteCarloRoutes.fs` (`run`, `rerun`, `report`, `validate`,
`estimate`: read → validate → simulate → persist → report, the over-10-hours warning, the
code-version refusals), `BoundaryConverters/MonteCarloResultsConverters.fs`,
`ReportWriters/MonteCarloReportWriter.fs` (design §10, including the flagged readings), the bridge's
reference to the results store; `Src/Ui.MonteCarloCli` (thin dispatcher, `MonteCarloCliError.fs`,
`Program.fs`, settings) added to the solution and to the test helpers' references; the code-version
stamp (design §13). The end-to-end measurement of per-Life cost and the projected full-Run duration
at the reasonable configuration, for the build report (E-1).

**Depends on:** slices 9, 10, 11.

**Testable alone through:** `MonteCarloReportWriter.write` on an invented stored-Run value (form 1);
`FiTest.run` with the real Life runner on the exemplar at small N, at parallelism 1, at n and in
shuffled orders (form 1); the CLI as a process on the exemplar aligned to the SonOfLeo test fixture,
one candidate, a coarse grid, one Assumption Set: `run`, then `rerun` of it, then `report` (form 5,
deleting its Runs by id in `finally`).

**Business description.** The operator runs the test from the command line with the household
configuration's location, optionally an as-of date (default today) and alternate rules sets; the Run
reads the Start State, validates everything, simulates, stores the results and writes the report.
Results are identical whether Lives run one at a time or in parallel, in any order, on any number of
threads. Re-running a recorded Run's stored inputs under the same model and code version reproduces
its results exactly; re-running under a different code version is refused and names the version to
check out. The report, in today's dollars, gives: for each candidate, under the deciding set and each
other set, the Available and Total Requirement or "unreachable", the Projected Split, and at each
Requirement under each correlation the bankruptcy share with its standard error, the Stress-free
share, the median Years Short among bankrupt Lives, each replay's result, and validation and test
figures; the failing amounts above a passing one; the sensitivities; the Start State's Portfolio by
tax treatment. A chart over the candidates of the deciding set's Available and Total Requirements
and the test-set Projection Lives' available funds and countable wealth at the 10th, 25th, 50th,
75th and 90th percentiles. The household's path: the share crossed by each candidate and the
candidates by which a quarter, half and three quarters have crossed. The position check and the
present-position test. For the candidate by which half have crossed, a chart of the deciding set's
test-set Retirement Lives' countable wealth at each year end at those five percentiles at that
candidate's Total Requirement, a bankrupt Life counting zero from its bankruptcy; when half never
cross, the latest reachable candidate, said so; when none is reachable, no chart, said so. Every
threshold, parameter and Assumption Set value the Run used. Every value the Start State lacked and
the Run filled, every Assumption Set value filled from elsewhere, every rules row marked as an
assumption, and the least-favourable readings the build takes.

**Tests:** `Tests.Isolated/MonteCarlo/Report.fs`, `Determinism.fs` (form 1);
`Tests.Integrated/MonteCarlo/MonteCarloCli.fs` (form 5).

---

## Waived and unenforceable — no slice

| ID | State | Note for the build |
|---|---|---|
| REQ-MC-2.3 | Waived | The Start State read calls only read routes (slice 3); review checks it. |
| REQ-MC-3.23 | Waived | No household path or value in source, committed configuration or tests; review and the pre-commit scan. |
| REQ-MC-4.1 | Waived | No tax, benefit or premium parameter as a constant in code (slices 4, 5, 7, 8); review. |
| REQ-MC-5.7 | Waived | The generators sit behind one interface (slice 2); the switches are tested under REQ-MC-5.3 and 5.4. |
| REQ-MC-13.1 | Waived | The separate results database is enforced by configuration and, now, by type (`ResultsTransaction`, slice 11). |
| REQ-MC-13.3 | Unenforceable | Raising the model version's major number is a judgment; `flags.md` notes which changes would. |
| REQ-MC-13.5 | Unenforceable | Results carry no history; the schema cascades from `run` (slice 11). |

## Coverage — every requirement to its slice

Generated from this plan's slice headings and checked against every `**REQ-MC-x.y**` in the spec:
113 ids in the spec; 106 in slices, each exactly once; 7 waived or unenforceable; none missing, none
extra.

| REQ | Slice |
|---|---|
| REQ-MC-2.1 | 3 — Household configuration and Start State |
| REQ-MC-2.2 | 11 — The results database |
| REQ-MC-2.3 | waived — no slice |
| REQ-MC-2.4 | 3 — Household configuration and Start State |
| REQ-MC-2.5 | 3 — Household configuration and Start State |
| REQ-MC-2.6 | 3 — Household configuration and Start State |
| REQ-MC-2.7 | 3 — Household configuration and Start State |
| REQ-MC-2.8 | 3 — Household configuration and Start State |
| REQ-MC-2.9 | 6 — Working life and the Projection Life |
| REQ-MC-3.1 | 3 — Household configuration and Start State |
| REQ-MC-3.2 | 3 — Household configuration and Start State |
| REQ-MC-3.3 | 3 — Household configuration and Start State |
| REQ-MC-3.4 | 6 — Working life and the Projection Life |
| REQ-MC-3.5 | 6 — Working life and the Projection Life |
| REQ-MC-3.6 | 6 — Working life and the Projection Life |
| REQ-MC-3.7 | 6 — Working life and the Projection Life |
| REQ-MC-3.8 | 6 — Working life and the Projection Life |
| REQ-MC-3.9 | 6 — Working life and the Projection Life |
| REQ-MC-3.10 | 6 — Working life and the Projection Life |
| REQ-MC-3.11 | 6 — Working life and the Projection Life |
| REQ-MC-3.12 | 7 — The retirement month and the funding order |
| REQ-MC-3.13 | 3 — Household configuration and Start State |
| REQ-MC-3.14 | 7 — The retirement month and the funding order |
| REQ-MC-3.15 | 3 — Household configuration and Start State |
| REQ-MC-3.16 | 3 — Household configuration and Start State |
| REQ-MC-3.17 | 3 — Household configuration and Start State |
| REQ-MC-3.18 | 3 — Household configuration and Start State |
| REQ-MC-3.19 | 5 — Social Security and healthcare |
| REQ-MC-3.20 | 5 — Social Security and healthcare |
| REQ-MC-3.21 | 3 — Household configuration and Start State |
| REQ-MC-3.22 | 3 — Household configuration and Start State |
| REQ-MC-3.23 | waived — no slice |
| REQ-MC-4.1 | waived — no slice |
| REQ-MC-4.2 | 1 — Foundation and data files |
| REQ-MC-4.3 | 1 — Foundation and data files |
| REQ-MC-4.4 | 1 — Foundation and data files |
| REQ-MC-4.5 | 10 — The financial independence test |
| REQ-MC-5.1 | 2 — Futures and random numbers |
| REQ-MC-5.2 | 2 — Futures and random numbers |
| REQ-MC-5.3 | 2 — Futures and random numbers |
| REQ-MC-5.4 | 2 — Futures and random numbers |
| REQ-MC-5.5 | 2 — Futures and random numbers |
| REQ-MC-5.6 | 2 — Futures and random numbers |
| REQ-MC-5.7 | waived — no slice |
| REQ-MC-5.8 | 2 — Futures and random numbers |
| REQ-MC-5.9 | 2 — Futures and random numbers |
| REQ-MC-6.1 | 6 — Working life and the Projection Life |
| REQ-MC-6.2 | 9 — The Retirement Life and its outcomes |
| REQ-MC-6.3 | 9 — The Retirement Life and its outcomes |
| REQ-MC-6.4 | 12 — The Run route, the CLI, the report, end to end |
| REQ-MC-6.5 | 7 — The retirement month and the funding order |
| REQ-MC-7.1 | 7 — The retirement month and the funding order |
| REQ-MC-7.2 | 5 — Social Security and healthcare |
| REQ-MC-7.3 | 5 — Social Security and healthcare |
| REQ-MC-7.4 | 7 — The retirement month and the funding order |
| REQ-MC-7.5 | 7 — The retirement month and the funding order |
| REQ-MC-7.6 | 7 — The retirement month and the funding order |
| REQ-MC-7.7 | 4 — Taxes |
| REQ-MC-7.8 | 4 — Taxes |
| REQ-MC-7.9 | 7 — The retirement month and the funding order |
| REQ-MC-7.10 | 7 — The retirement month and the funding order |
| REQ-MC-8.1 | 6 — Working life and the Projection Life |
| REQ-MC-8.2 | 5 — Social Security and healthcare |
| REQ-MC-8.3 | 5 — Social Security and healthcare |
| REQ-MC-8.4 | 5 — Social Security and healthcare |
| REQ-MC-8.5 | 5 — Social Security and healthcare |
| REQ-MC-8.6 | 8 — The annual plan and the buckets |
| REQ-MC-8.7 | 5 — Social Security and healthcare |
| REQ-MC-9.1 | 8 — The annual plan and the buckets |
| REQ-MC-9.2 | 8 — The annual plan and the buckets |
| REQ-MC-9.3 | 7 — The retirement month and the funding order |
| REQ-MC-9.4 | 7 — The retirement month and the funding order |
| REQ-MC-9.5 | 8 — The annual plan and the buckets |
| REQ-MC-9.6 | 8 — The annual plan and the buckets |
| REQ-MC-9.7 | 8 — The annual plan and the buckets |
| REQ-MC-9.8 | 7 — The retirement month and the funding order |
| REQ-MC-9.9 | 7 — The retirement month and the funding order |
| REQ-MC-9.10 | 7 — The retirement month and the funding order |
| REQ-MC-9.11 | 7 — The retirement month and the funding order |
| REQ-MC-9.12 | 7 — The retirement month and the funding order |
| REQ-MC-9.13 | 7 — The retirement month and the funding order |
| REQ-MC-10.1 | 8 — The annual plan and the buckets |
| REQ-MC-10.2 | 8 — The annual plan and the buckets |
| REQ-MC-10.3 | 8 — The annual plan and the buckets |
| REQ-MC-10.4 | 7 — The retirement month and the funding order |
| REQ-MC-11.1 | 9 — The Retirement Life and its outcomes |
| REQ-MC-11.2 | 9 — The Retirement Life and its outcomes |
| REQ-MC-12.1 | 10 — The financial independence test |
| REQ-MC-12.2 | 10 — The financial independence test |
| REQ-MC-12.3 | 10 — The financial independence test |
| REQ-MC-12.4 | 10 — The financial independence test |
| REQ-MC-12.5 | 10 — The financial independence test |
| REQ-MC-12.6 | 10 — The financial independence test |
| REQ-MC-12.7 | 10 — The financial independence test |
| REQ-MC-12.8 | 10 — The financial independence test |
| REQ-MC-12.9 | 10 — The financial independence test |
| REQ-MC-12.10 | 10 — The financial independence test |
| REQ-MC-12.11 | 10 — The financial independence test |
| REQ-MC-12.12 | 10 — The financial independence test |
| REQ-MC-12.13 | 10 — The financial independence test |
| REQ-MC-13.1 | waived — no slice |
| REQ-MC-13.2 | 11 — The results database |
| REQ-MC-13.3 | unenforceable — no slice |
| REQ-MC-13.4 | 12 — The Run route, the CLI, the report, end to end |
| REQ-MC-13.5 | unenforceable — no slice |
| REQ-MC-14.1 | 12 — The Run route, the CLI, the report, end to end |
| REQ-MC-14.2 | 12 — The Run route, the CLI, the report, end to end |
| REQ-MC-14.3 | 12 — The Run route, the CLI, the report, end to end |
| REQ-MC-14.4 | 12 — The Run route, the CLI, the report, end to end |
| REQ-MC-14.5 | 12 — The Run route, the CLI, the report, end to end |
| REQ-MC-14.6 | 10 — The financial independence test |
| REQ-MC-14.7 | 12 — The Run route, the CLI, the report, end to end |
| REQ-MC-14.8 | 12 — The Run route, the CLI, the report, end to end |

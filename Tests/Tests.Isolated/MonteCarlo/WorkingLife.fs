module Tests.Isolated.MonteCarlo.WorkingLife

open Xunit
open NodaTime
open App.Utility.IAppError
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.RunTables
open Ui.InterfaceBridge.BoundaryConverters

module Exemplar = Tests.Helpers.MonteCarloExemplar
module Projection = Business.FinancialServices.MonteCarlo.RulesProjection
module LS = Business.FinancialServices.MonteCarlo.LifeState
module Ctx = Business.FinancialServices.MonteCarlo.InitialState

// Earnings while working: what salary, deferrals, employer money, other contributions, the bonus,
// stock grants and their net proceeds put into the investment accounts before the Retirement Date.
//
// Each test lives the exemplar household (as of 15 December 2026) through WorkingLife.step, month by
// month from the as-of month, on a hand-built Future. The usual Future is flat: every return and
// every month's inflation is zero, so an account's balance changes in a month by exactly what was
// contributed to it, and the change is read off the balances. The usual configuration is `quiet`:
// the exemplar with every working-life flow switched off (no deferrals, match, employer
// contribution, bonus, grants, other contributions, Lump Sums or spending allowance; a 120,000 base
// salary effective 1 January 2026 with no raise; take-home rate 0.5), each test switching on only
// what it is about. Limits are the rules data's published 2026 and 2027 rows (MonteCarloRules.md §3):
// elective deferral 24,500 / 25,500, age-50 catch-up 8,000 / 8,500, ages 60–63 catch-up 11,250 /
// 11,750, Roth catch-up wage threshold 150,000 / 155,000, HSA self-only 4,500 and family 9,000 in
// 2027, HSA catch-up 1,000. Every expected figure is worked by hand beside it.

// ---------------------------------------------------------------------------------------------
// Harness (also used by BrokerageSale.fs and ProjectionLife.fs)
// ---------------------------------------------------------------------------------------------

let orFail (r: Result<'a, MonteCarloError>) : 'a =
    match r with
    | Ok x -> x
    | Error e -> failwith ((toAppError e).ToMessage())

let orFailApp (r: Result<'a, IAppError>) : 'a =
    match r with
    | Ok x -> x
    | Error e -> failwith (e.ToMessage())

let rules =
    lazy (MonteCarloDataConverters.embeddedRulesData () |> orFailApp)

let settings =
    lazy (Projection.settings rules.Value None None None |> orFail)

let m (year: int) (month: int) = Month.create year month

let near (expected: float) (actual: float) = Assert.Equal(expected, actual, 6)

let sameInt (expected: int) (actual: int) = Assert.Equal(expected, actual)

let isTrue (message: string) (condition: bool) = Assert.True(condition, message)

let exemplarConfig = lazy (Exemplar.configuration () |> orFailApp)

let exemplarPrimaryBirth = LocalDate(1975, 6, 14)

// A primary Person with no catch-up before 2040 (age 37 in 2027).
let young = LocalDate(1990, 5, 10)

/// The exemplar with every working-life flow off.
let quietOf (c: Configuration) : Configuration =
    let e = c.employment
    { c with
        accounts =
            c.accounts
            |> List.map (fun a ->
                { a with
                    monthlyContribution = None
                    lumpContributions = []
                    hsaContribution = None })
        lumpSums = []
        employment =
            { e with
                baseSalary =
                    { annual = 120000.0<usd>
                      effective = LocalDate(2026, 1, 1)
                      annualRaise = 0.0 }
                takeHomeRate = 0.5
                spendingAllowanceToday = 0.0<usdToday>
                employerPlan =
                    { e.employerPlan with
                        pretaxDeferralPercent = 0.0
                        rothDeferralPercent = 0.0
                        bonusDeferralPercent = 0.0
                        matchSchedule = []
                        annualEmployerContribution = None }
                bonus = None
                grants = None }
        test =
            { c.test with
                searchStart = Some(m 2027 1)
                searchEnd = m 2031 12 } }

let quiet () = quietOf exemplarConfig.Value

let withPlan (f: EmployerPlan -> EmployerPlan) (c: Configuration) =
    { c with employment = { c.employment with employerPlan = f c.employment.employerPlan } }

let withEmployment (f: Employment -> Employment) (c: Configuration) = { c with employment = f c.employment }

let withAccount (name: string) (f: AccountConfig -> AccountConfig) (c: Configuration) =
    { c with accounts = c.accounts |> List.map (fun a -> if a.account = name then f a else a) }

let salary (annual: float) (effective: LocalDate) (raise: float) : BaseSalary =
    { annual = annual * 1.0<usd>
      effective = effective
      annualRaise = raise }

/// The exemplar household on the as-of date given, its Investment Accounts given.
let householdWith (investmentAccounts: StartState.InvestmentAccount list) (asOf: LocalDate) (primaryBirth: LocalDate) (c: Configuration) : HouseholdConfig =
    let persons =
        Exemplar.persons
        |> List.map (fun p -> if p.name = Exemplar.primaryName then { p with birthdate = primaryBirth } else p)
    let start =
        StartState.create asOf persons investmentAccounts Exemplar.cashAccounts Exemplar.liabilities Exemplar.properties
        |> Result.defaultWith (fun ps -> failwith ((toAppError (StartStateInvalid ps)).ToMessage()))
    HouseholdConfig.create start c
    |> Result.defaultWith (fun ps -> failwith ((toAppError (HouseholdConfigurationInvalid ps)).ToMessage()))

let householdOn (asOf: LocalDate) (primaryBirth: LocalDate) (c: Configuration) : HouseholdConfig =
    householdWith Exemplar.investmentAccounts asOf primaryBirth c

let household (primaryBirth: LocalDate) (c: Configuration) = householdOn Exemplar.asOf primaryBirth c

type Rates =
    { stocks: float
      bonds: float
      cash: float
      inflation: float }

let flat =
    { stocks = 0.0
      bonds = 0.0
      cash = 0.0
      inflation = 0.0 }

/// A Future from the month given with the same rates every month and no income yield.
let futureFrom (first: Month.Month) (rates: Rates) (months: int) : Future =
    { firstMonth = first
      months = months
      stockTotal = Array.create months rates.stocks
      bondTotal = Array.create months rates.bonds
      cash = Array.create months rates.cash
      inflation = Array.create months rates.inflation
      stockYield = 0.0
      bondYield = 0.0 }

/// A Future from the exemplar's as-of month.
let futureOf (rates: Rates) (months: int) : Future = futureFrom (Month.ofDate Exemplar.asOf) rates months

type Lived =
    { ctx: Ctx.Context
      tables: FutureTables
      initial: float[]
      steps: (WorkingLife.WorkingMonth * float[]) list }

let tablesFor (h: HouseholdConfig) (future: Future) : FutureTables =
    FutureTables.build settings.Value rules.Value (configuration h).economy.inflationAtAsOf future |> orFail

/// The household lived on the Future from the as-of month through the given month, the state kept after each month.
let liveFuture (future: Future) (h: HouseholdConfig) (through: Month.Month) : Lived =
    let ctx = Ctx.prepare h rules.Value settings.Value |> orFail
    let first = firstMonth h
    let tables = tablesFor h future
    let s = Ctx.create ctx tables.rulesYears[0] |> orFail
    let initial = LS.snapshot s
    let rec go (month: Month.Month) acc =
        if month > through then
            List.rev acc
        else
            let w = WorkingLife.step ctx future tables month s |> orFail
            go (month |> Month.addMonths 1) ((w, LS.snapshot s) :: acc)
    { ctx = ctx
      tables = tables
      initial = initial
      steps = go first [] }

/// The household lived from the as-of month through the given month, the state kept after each month.
let liveOn (rates: Rates) (h: HouseholdConfig) (through: Month.Month) : Lived =
    liveFuture (futureFrom (firstMonth h) rates (Month.monthsFrom (firstMonth h) through + 13)) h through

let live (h: HouseholdConfig) (through: Month.Month) = liveOn flat h through

let accountIndex (l: Lived) (name: string) : int =
    l.ctx.runTables.accounts |> Array.find (fun a -> a.memberAccounts |> List.contains name) |> _.index

let stateAfter (l: Lived) (month: Month.Month) : LS.LifeState =
    l.steps |> List.find (fun (w, _) -> w.month = month) |> snd |> LS.ofSnapshot l.ctx.layout

let stateBefore (l: Lived) (month: Month.Month) : LS.LifeState =
    if month = (fst l.steps.Head).month then
        LS.ofSnapshot l.ctx.layout l.initial
    else
        stateAfter l (month |> Month.addMonths -1)

let worked (l: Lived) (month: Month.Month) : WorkingLife.WorkingMonth =
    l.steps |> List.find (fun (w, _) -> w.month = month) |> fst

let balanceIn (l: Lived) (name: string) (s: LS.LifeState) : float = LS.accountBalance (accountIndex l name) s |> float

/// What an account gained in the month.
let added (l: Lived) (name: string) (month: Month.Month) : float =
    balanceIn l name (stateAfter l month) - balanceIn l name (stateBefore l month)

let plan = "Example 401k"
let rothPlan = "Example Roth 401k"
let brokerage = "Example Joint Brokerage"
let hsa = "Example HSA"

let monthsOf (year: int) = [ 1..12 ] |> List.map (m year)


// ---------------------------------------------------------------------------------------------
// The Retirement Life after the working months (the names carried here to slice 10)
// ---------------------------------------------------------------------------------------------
//
// The household is lived through WorkingLife.step to the month before the Retirement Date, as above. Then its money is
// replaced by household cash alone (the test's amount; every holding and contribution basis emptied), so nothing in
// the Retirement Life can realise a gain or owe a tax on it; the Floor, Lump Sums, Loans, rental, spouse income and
// healthcare cost are switched off and the policy keeps no cash or bond bucket, so nothing is charged or withdrawn.
// The Life (Life.runRetirementOn, not rescaled: the pair Unrescaled) is then lived on the same flat Future, cut at
// each month in turn. With every return zero, the household's money (every account's balance plus household cash)
// can change in a Retirement Life's month only by what is paid in, so a constant total shows that nothing was paid.

/// Assertions numbered in the order a test makes them. With MC_PERTURB=n in the environment the n-th assertion of every
/// test has its expected value perturbed, so each assertion is seen to fail (s10-seen-to-fail.md). Unset, it does
/// nothing. Used by slice 10's tests (Rescale.fs and the files after it) and the names carried to slice 10.
type Check() =
    let perturbAt =
        match System.Environment.GetEnvironmentVariable "MC_PERTURB" with
        | null
        | "" -> 0
        | s -> int s
    let mutable n = 0
    let next () =
        n <- n + 1
        n = perturbAt
    member _.Near(expected: float, actual: float) =
        let e = if next () then expected + 1.0 else expected
        Assert.Equal(e, actual, 6)
    member _.Within(tolerance: float, expected: float, actual: float) =
        let e = if next () then expected + 10.0 * tolerance + 1.0 else expected
        Assert.InRange(actual, e - tolerance, e + tolerance)
    member _.Int(expected: int, actual: int) =
        let e = if next () then expected + 1 else expected
        Assert.Equal(e, actual)
    member _.True(message: string, condition: bool) =
        let c = if next () then not condition else condition
        Assert.True(c, message)

/// The configuration with nothing charged in a Retirement Life and no bucket kept.
let private retiringQuietly (c: Configuration) : Configuration =
    { c with
        floor = []
        lumpSums = []
        loans = []
        ledger = { c.ledger with excludedLiabilities = c.ledger.excludedLiabilities @ [ "X-2100" ] }
        rental = None
        spouseIncome = None
        carriedFromWorkingLife = noneCarried
        healthcare =
            { c.healthcare with
                benchmarkPremiumAge21Today = 0.0<usdToday>
                outOfPocketPerPersonYearToday = 0.0<usdToday>
                supplementalPerPersonMonthlyToday = 0.0<usdToday> }
        policy =
            { c.policy with
                cashBucketYears = 0.0
                bondBucketYears = 0.0 } }

type private Retired =
    { lived: Lived
      /// The state at the Retirement Date (the working months' state with its money replaced).
      atRetirement: float[]
      inputs: Life.RetirementInputs }

/// The household lived on a flat Future through the month before the Retirement Date, its money replaced by household
/// cash; the primary Person's earnings of years not lived taken as 100,000 (they enter only Social Security, paid to
/// no one before 2050 here).
let private retireAt (retirementDate: Month.Month) (cash: float) (c: Configuration) : Retired =
    let h = household young (retiringQuietly c)
    let future = futureOf flat 720
    let l = liveFuture future h (retirementDate |> Month.addMonths -1)
    let s = stateAfter l (retirementDate |> Month.addMonths -1)
    for slot in 0 .. s.layout.slotCount - 1 do
        LS.setSlotValue slot 0.0<usd> s
        LS.setSlotBasis slot 0.0<usd> s
    for a in 0 .. l.ctx.runTables.accounts.Length - 1 do
        LS.setContributionBasis a 0.0<usd> s
    LS.setHsaUnreimbursed 0.0<usd> s
    LS.setHouseholdCash (cash * 1.0<usd>) s
    for year in Month.year (firstMonth h) .. Month.year retirementDate - 1 do
        if System.Double.IsNaN(float (LS.earnings year s)) then
            LS.setEarnings year 100000.0<usd> s
    let inputs: Life.RetirementInputs =
        { ctx = l.ctx
          future = future
          tables = l.tables
          path =
            { stock = 0.0
              bond = 0.0
              inflation = 0.0
              cash = 0.0
              stockYield = 0.0
              bondYield = 0.0 }
          fundedRatioRates =
            FundedRatio.rates 0.0 (configuration h).test.realDiscountRate l.ctx.settings.medicalTrend l.ctx.settings.realWageDifferential
          retirementDate = retirementDate
          socialSecurityPaid = RetirementMonth.Payable
          spouseIncomeCounted = false
          replayWindowEnd = None
          stopAtWindowEnd = false
          historyEnds = None
          life = "Life 1 of the test set" }
    { lived = l
      atRetirement = LS.snapshot s
      inputs = inputs }

/// The Retirement Life's state after the month given (the Life cut there).
let private retiredThrough (r: Retired) (month: Month.Month) : LS.LifeState =
    let s = LS.ofSnapshot r.lived.ctx.layout r.atRetirement
    Life.runRetirementOn s { r.inputs with historyEnds = Some month } r.atRetirement Unrescaled |> orFail |> ignore
    s

/// Every account's balance plus household cash.
let private moneyIn (r: Retired) (s: LS.LifeState) : float =
    float (LS.householdCash s)
    + (r.lived.ctx.runTables.accounts |> Array.sumBy (fun a -> float (LS.accountBalance a.index s)))

/// The household's money after each Retirement Life month from the Retirement Date through the month given.
let private moneyByMonth (r: Retired) (through: Month.Month) : (Month.Month * float) list =
    [ 0 .. Month.monthsFrom r.inputs.retirementDate through ]
    |> List.map (fun k ->
        let month = r.inputs.retirementDate |> Month.addMonths k
        month, moneyIn r (retiredThrough r month))

/// The annual employer contribution each Retirement Life month paid, from the Life's trace through the month given.
let private employerPaid (r: Retired) (through: Month.Month) : (Month.Month * float) list =
    (Life.traceRetirement { r.inputs with historyEnds = Some through } r.atRetirement Unrescaled |> orFail).months
    |> List.map (fun record -> record.month, float record.outcome.funded.employerContribution)

/// Every grant's value in a state.
let private grantValues (r: Retired) (s: LS.LifeState) : float list =
    [ 0 .. s.layout.grantCount - 1 ] |> List.map (fun g -> float (LS.grantValue g s))

// =============================================================================
// When the primary Person works
// =============================================================================

[<Fact>]
let ``REQ-MC-3.4 no base salary, deferral, match or other monthly contribution is paid in any month that begins on or after the Retirement Date`` () =
    let check = Check()
    // Salary 120,000 (10,000 a month); pre-tax 6% and Roth 4% deferrals with a 3% match on 6% or more; 250 a month to
    // the spouse IRA; the HSA at the family limit. Retirement Date 1 January 2027: December 2026, the last working
    // month, pays 600 + 300 match into the 401k and 400 into the Roth 401k. From January 2027 the Retirement Life,
    // starting from household cash 10,000 alone, holds 10,000 after every month to December 2027: nothing is paid in.
    let c =
        quiet ()
        |> withPlan (fun p ->
            { p with
                pretaxDeferralPercent = 0.06
                rothDeferralPercent = 0.04
                matchSchedule = [ { deferralAtLeast = 0.06; employerPercent = 0.03 } ] })
        |> withAccount "Example Spouse IRA" (fun a ->
            { a with monthlyContribution = Some { amountToday = 250.0<usdToday>; indexation = FixedNominal } })
        |> withAccount hsa (fun a -> { a with hsaContribution = Some(LimitLessEmployer 0.0<usdToday>) })
        |> fun c -> { c with healthcare = { c.healthcare with hsaCoverage = Family } }
    let r = retireAt (m 2027 1) 10000.0 c
    check.Near(900.0, added r.lived plan (m 2026 12))
    check.Near(400.0, added r.lived rothPlan (m 2026 12))
    check.Near(250.0, added r.lived "Example Spouse IRA" (m 2026 12))
    for month, money in moneyByMonth r (m 2027 12) do
        check.Near(10000.0, money)

// =============================================================================
// Base salary
// =============================================================================

// Base salary is observed through a 10% pre-tax deferral: the employer plan gains a tenth of the
// month's base salary (a young primary Person, far below the 25,500 limit).
let private tenPercent (pay: BaseSalary) =
    quiet ()
    |> withEmployment (fun e -> { e with baseSalary = pay })
    |> withPlan (fun p -> { p with pretaxDeferralPercent = 0.1 })
    |> household young

[<Fact>]
let ``REQ-MC-3.5 each working month's base salary is one twelfth of the annual amount in force that month`` () =
    // 120,000 effective 1 Jan 2026, raised 3% each January after: 123,600 in force through 2027,
    // a twelfth is 10,300, a tenth of that 1,030 in every month of 2027.
    let l = live (tenPercent (salary 120000.0 (LocalDate(2026, 1, 1)) 0.03)) (m 2027 12)
    for month in monthsOf 2027 do
        near 1030.0 (added l plan month)

[<Fact>]
let ``REQ-MC-3.5 a salary effective in July is first raised in the next January, by exactly the configured raise`` () =
    // 120,000 effective 1 Jul 2027, raise 5%: December 2027 pays 10,000 (deferral 1,000), January
    // 2028 pays 126,000 / 12 = 10,500 (deferral 1,050).
    let l = live (tenPercent (salary 120000.0 (LocalDate(2027, 7, 1)) 0.05)) (m 2028 1)
    near 1000.0 (added l plan (m 2027 12))
    near 1050.0 (added l plan (m 2028 1))

[<Fact>]
let ``REQ-MC-3.5 a salary effective on January 1 is not raised in that same January`` () =
    // 120,000 effective 1 Jan 2027, raise 5%: January 2027 pays 10,000, not 10,500.
    let l = live (tenPercent (salary 120000.0 (LocalDate(2027, 1, 1)) 0.05)) (m 2027 1)
    near 1000.0 (added l plan (m 2027 1))

[<Fact>]
let ``REQ-MC-3.5 the raise compounds: N Januaries after the effective date the annual amount is the configured amount times (1 + raise) to the power N`` () =
    // 120,000 effective 1 Mar 2026, raise 4%; January 2029 is the third January after it:
    // 120,000 × 1.04³ = 120,000 × 1.124864 = 134,983.68; a twelfth 11,248.64; a tenth 1,124.864.
    let l = live (tenPercent (salary 120000.0 (LocalDate(2026, 3, 1)) 0.04)) (m 2029 1)
    near 1124.864 (added l plan (m 2029 1))

[<Fact>]
let ``REQ-MC-3.5 before its effective date the base salary is the configured amount, with no raise applied backwards`` () =
    // 120,000 effective 1 Jul 2027, raise 5%: January 2027, before the effective date, pays the
    // configured 10,000 (not 120,000 / 1.05 / 12 = 9,523.81): deferral 1,000.
    let l = live (tenPercent (salary 120000.0 (LocalDate(2027, 7, 1)) 0.05)) (m 2027 1)
    near 1000.0 (added l plan (m 2027 1))

// =============================================================================
// The employer plan
// =============================================================================

// A young primary Person on the quiet configuration with the plan edited.
let private planned (f: EmployerPlan -> EmployerPlan) = quiet () |> withPlan f |> household young

let private withBonus (paidMonth: int) (c: Configuration) =
    c
    |> withEmployment (fun e ->
        { e with
            bonus =
                Some
                    { percentOfPriorYearBase = 0.15
                      paidMonth = paidMonth } })

[<Fact>]
let ``REQ-MC-3.6 a working month's pre-tax deferral is the pre-tax percentage of that month's base salary and is contributed to the named employer plan`` () =
    // 6% of 10,000 = 600 into the 401k; nothing into the Roth 401k.
    let l = live (planned (fun p -> { p with pretaxDeferralPercent = 0.06 })) (m 2027 1)
    near 600.0 (added l plan (m 2027 1))
    near 0.0 (added l rothPlan (m 2027 1))

[<Fact>]
let ``REQ-MC-3.6 a working month's Roth deferral is the Roth percentage of that month's base salary, contributed to the configured Roth employer plan, whose contribution basis rises by the same amount, and not to the pre-tax balance`` () =
    // 5% of 10,000 = 500 into the Roth 401k, whose contribution basis rises by 500; the 401k gains nothing.
    let l = live (planned (fun p -> { p with rothDeferralPercent = 0.05 })) (m 2027 1)
    let roth = accountIndex l rothPlan
    near 500.0 (added l rothPlan (m 2027 1))
    near 500.0 (float (LS.contributionBasis roth (stateAfter l (m 2027 1)) - LS.contributionBasis roth (stateBefore l (m 2027 1))))
    near 0.0 (added l plan (m 2027 1))

[<Fact>]
let ``REQ-MC-3.6 with no bonus deferral configured, nothing of the bonus reaches the employer plan`` () =
    // 5% pre-tax of 10,000 = 500 in every month; the March bonus (15% of 120,000 = 18,000) adds nothing.
    let c = quiet () |> withBonus 3 |> withPlan (fun p -> { p with pretaxDeferralPercent = 0.05 })
    let l = live (household young c) (m 2027 3)
    near 500.0 (added l plan (m 2027 3))

[<Fact>]
let ``REQ-MC-3.6 a configured bonus deferral contributes its percentage of the bonus to the employer plan pre-tax in the bonus month`` () =
    // Bonus 18,000 in March; 10% of it, 1,800, joins March's 500 salary deferral: 2,300. February: 500.
    // The Roth 401k gains nothing.
    let c =
        quiet ()
        |> withBonus 3
        |> withPlan (fun p -> { p with pretaxDeferralPercent = 0.05; bonusDeferralPercent = 0.1 })
    let l = live (household young c) (m 2027 3)
    near 2300.0 (added l plan (m 2027 3))
    near 500.0 (added l plan (m 2027 2))
    near 0.0 (added l rothPlan (m 2027 3))

[<Fact>]
let ``REQ-MC-3.6 the employer match in a month is the schedule's employer percentage for the combined pre-tax and Roth deferral percentage, times that month's base salary`` () =
    // Pre-tax 4% + Roth 2% = 6% combined; schedule 3% → 1.5%, 6% → 3%: match 3% × 10,000 = 300.
    // The 401k gains 400 + 300 = 700 (on pre-tax alone the match would be 150).
    let l =
        live
            (planned (fun p ->
                { p with
                    pretaxDeferralPercent = 0.04
                    rothDeferralPercent = 0.02
                    matchSchedule =
                        [ { deferralAtLeast = 0.03; employerPercent = 0.015 }
                          { deferralAtLeast = 0.06; employerPercent = 0.03 } ] }))
            (m 2027 1)
    near 700.0 (added l plan (m 2027 1))

[<Fact>]
let ``REQ-MC-3.6 a deferral percentage between two schedule points earns the employer percentage of the highest point at or below it`` () =
    // Deferral 5% between the points 2% → 1% and 6% → 4%: the 2% point's 1%, 100. 401k: 500 + 100.
    let l =
        live
            (planned (fun p ->
                { p with
                    pretaxDeferralPercent = 0.05
                    matchSchedule =
                        [ { deferralAtLeast = 0.02; employerPercent = 0.01 }
                          { deferralAtLeast = 0.06; employerPercent = 0.04 } ] }))
            (m 2027 1)
    near 600.0 (added l plan (m 2027 1))

[<Fact>]
let ``REQ-MC-3.6 a bonus deferral earns no employer match`` () =
    // March: salary deferral 500 (5%), its match 5% × 10,000 = 500, bonus deferral 10% × 18,000 =
    // 1,800 with no match on it: 2,800 (a match on the bonus would add 900).
    let c =
        quiet ()
        |> withBonus 3
        |> withPlan (fun p ->
            { p with
                pretaxDeferralPercent = 0.05
                bonusDeferralPercent = 0.1
                matchSchedule = [ { deferralAtLeast = 0.05; employerPercent = 0.05 } ] })
    let l = live (household young c) (m 2027 3)
    near 2800.0 (added l plan (m 2027 3))

// 30% pre-tax of 10,000 = 3,000 a month against the 2027 limit of 25,500: January to August defer
// 24,000, September the remaining 1,500, October to December nothing.
let private atLimit (schedule: MatchTier list) =
    planned (fun p -> { p with pretaxDeferralPercent = 0.3; matchSchedule = schedule })

[<Fact>]
let ``REQ-MC-3.6 in the month deferrals reach the year's limit, the match is computed on the part actually deferred, not on the configured percentage`` () =
    // September defers 1,500, 15% of pay: the 10% point's 5%, 500 (on the configured 30%, 1,000).
    // The 401k gains 1,500 + 500 = 2,000.
    let l =
        live
            (atLimit
                [ { deferralAtLeast = 0.1; employerPercent = 0.05 }
                  { deferralAtLeast = 0.3; employerPercent = 0.1 } ])
            (m 2027 9)
    near 2000.0 (added l plan (m 2027 9))

[<Fact>]
let ``REQ-MC-3.6 in the months of a year after deferrals reached the limit, the match is zero`` () =
    let l =
        live
            (atLimit
                [ { deferralAtLeast = 0.1; employerPercent = 0.05 }
                  { deferralAtLeast = 0.3; employerPercent = 0.1 } ])
            (m 2027 12)
    for month in [ m 2027 10; m 2027 11; m 2027 12 ] do
        near 0.0 (added l plan month)

[<Fact>]
let ``REQ-MC-3.6 a Person's deferrals in a year stop at the deferral limit: the month that reaches it defers only the remainder and later months of the year defer nothing`` () =
    let l = live (atLimit []) (m 2027 12)
    near 3000.0 (added l plan (m 2027 8))
    near 1500.0 (added l plan (m 2027 9))
    for month in [ m 2027 10; m 2027 11; m 2027 12 ] do
        near 0.0 (added l plan month)

[<Fact>]
let ``REQ-MC-3.6 deferrals stopped by the limit resume at the full percentages in the next January`` () =
    let l = live (atLimit []) (m 2028 1)
    near 0.0 (added l plan (m 2027 12))
    near 3000.0 (added l plan (m 2028 1))

[<Fact>]
let ``REQ-MC-3.6 within the pay period that reaches the limit, pre-tax is deferred before Roth, so the Roth deferral is only what the pre-tax deferral leaves of the limit`` () =
    // Pre-tax 10% (1,000) and Roth 20% (2,000): 3,000 a month, 24,000 by August. September's
    // remaining 1,500: pre-tax 1,000 whole, Roth the 500 left.
    let l = live (planned (fun p -> { p with pretaxDeferralPercent = 0.1; rothDeferralPercent = 0.2 })) (m 2027 9)
    near 1000.0 (added l plan (m 2027 9))
    near 500.0 (added l rothPlan (m 2027 9))

[<Fact>]
let ``REQ-MC-3.6 a bonus deferral counts against the limit when the bonus is paid, so salary deferrals later in the year stop sooner by exactly its amount`` () =
    // 3,000 a month of salary deferral. Without a bonus deferral: August 3,000, September 1,500.
    // With March's bonus deferral of 1,800 (10% of 18,000): 25,800 would be reached in August, so
    // August defers 2,700 and September nothing: the salary deferrals lose (300 + 1,500) = 1,800.
    let c (bonusPercent: float) =
        quiet ()
        |> withBonus 3
        |> withPlan (fun p -> { p with pretaxDeferralPercent = 0.3; bonusDeferralPercent = bonusPercent })
        |> household young
    let without = live (c 0.0) (m 2027 9)
    let withDeferral = live (c 0.1) (m 2027 9)
    near 3000.0 (added without plan (m 2027 8))
    near 1500.0 (added without plan (m 2027 9))
    near 2700.0 (added withDeferral plan (m 2027 8))
    near 0.0 (added withDeferral plan (m 2027 9))

[<Fact>]
let ``REQ-MC-3.6 a bonus deferral larger than what remains of the year's limit defers only the remainder, and the rest of the bonus is proceeds`` () =
    // Pre-tax 20% (2,000 a month), bonus in December. January to November 22,000; December's salary
    // 2,000 leaves 1,500; the bonus deferral wanted is 10% × 18,000 = 1,800, so 1,500 is deferred.
    // The 401k gains 3,500; the rest of the bonus, 16,500, at take-home 0.5 is 8,250 to the brokerage.
    let c =
        quiet ()
        |> withBonus 12
        |> withPlan (fun p -> { p with pretaxDeferralPercent = 0.2; bonusDeferralPercent = 0.1 })
    let l = live (household young c) (m 2027 12)
    near 3500.0 (added l plan (m 2027 12))
    near 8250.0 (added l brokerage (m 2027 12))

[<Fact>]
let ``REQ-MC-3.6 in the bonus month the month's salary deferrals count against the limit before the bonus deferral`` () =
    // Pre-tax 22% (2,200 a month), bonus in December: January to November 24,200, 1,300 left. The
    // salary deferral takes the 1,300 and the bonus deferral nothing, so the whole 18,000 bonus is
    // proceeds: 9,000 to the brokerage (bonus first would defer 1,300 of it: 8,350).
    let c =
        quiet ()
        |> withBonus 12
        |> withPlan (fun p -> { p with pretaxDeferralPercent = 0.22; bonusDeferralPercent = 0.1 })
    let l = live (household young c) (m 2027 12)
    near 1300.0 (added l plan (m 2027 12))
    near 9000.0 (added l brokerage (m 2027 12))

[<Fact>]
let ``REQ-MC-3.6 REQ-MC-7.10 in the as-of year, the months before the as-of date count against the limit as deferrals at the configured salary and percentages`` () =
    // As of 15 Dec 2026, pre-tax 22% of 10,000: January to November 2026 count 11 × 2,200 = 24,200
    // against 2026's 24,500, so December 2026 defers only 300.
    let l = live (planned (fun p -> { p with pretaxDeferralPercent = 0.22 })) (m 2026 12)
    near 300.0 (added l plan (m 2026 12))

[<Fact>]
let ``REQ-MC-3.6 in the as-of year, the Roth deferrals of the months before the as-of date count against the limit as well as the pre-tax ones`` () =
    // As of 15 Dec 2026, pre-tax 12% and Roth 10% of 10,000: January to November 2026 count
    // 11 × (1,200 + 1,000) = 24,200 against 2026's 24,500, so December defers 300 pre-tax and no Roth.
    // (Counting only the pre-tax months, 13,200, December would defer 1,200 pre-tax and 1,000 Roth.)
    let l = live (planned (fun p -> { p with pretaxDeferralPercent = 0.12; rothDeferralPercent = 0.1 })) (m 2026 12)
    near 300.0 (added l plan (m 2026 12))
    near 0.0 (added l rothPlan (m 2026 12))

// 40% pre-tax of 10,000 = 4,000 a month; prior-year wages 120,000 are below every Roth threshold.
let private ageCase (birth: LocalDate) =
    quiet () |> withPlan (fun p -> { p with pretaxDeferralPercent = 0.4 }) |> household birth

[<Fact>]
let ``REQ-MC-3.6 REQ-MC-6.5 a Person who turns 50 in December of the year has the age-50 catch-up in that whole year's limit, and one who turns 50 the next year does not`` () =
    // Born 20 Dec 1977 (50 in 2027): limit 25,500 + 8,500 = 34,000, so July and August defer 4,000
    // and September 2,000. Born 10 Jan 1978 (50 in 2028): 25,500, so July defers 1,500, August nothing.
    let fifty = live (ageCase (LocalDate(1977, 12, 20))) (m 2027 9)
    let fortyNine = live (ageCase (LocalDate(1978, 1, 10))) (m 2027 9)
    near 4000.0 (added fifty plan (m 2027 7))
    near 4000.0 (added fifty plan (m 2027 8))
    near 2000.0 (added fifty plan (m 2027 9))
    near 1500.0 (added fortyNine plan (m 2027 7))
    near 0.0 (added fortyNine plan (m 2027 8))

[<Fact>]
let ``REQ-MC-3.6 REQ-MC-6.5 for a Person who turns 60 in the year, the 60-to-63 catch-up replaces the age-50 catch-up in the limit`` () =
    // Born 1 May 1967 (60 in 2027): 25,500 + 11,750 = 37,250: September 4,000 (36,000), October
    // 1,250, November nothing. (With 8,500 added as well, 45,750; with the age-50 amount, 34,000.)
    let l = live (ageCase (LocalDate(1967, 5, 1))) (m 2027 11)
    near 4000.0 (added l plan (m 2027 9))
    near 1250.0 (added l plan (m 2027 10))
    near 0.0 (added l plan (m 2027 11))

[<Fact>]
let ``REQ-MC-3.6 REQ-MC-6.5 for a Person who turns 64 in the year, the limit carries the age-50 catch-up, not the 60-to-63 one`` () =
    // Born 1 May 1963 (64 in 2027): 25,500 + 8,500 = 34,000: August 4,000 (32,000), September 2,000,
    // October nothing.
    let l = live (ageCase (LocalDate(1963, 5, 1))) (m 2027 10)
    near 4000.0 (added l plan (m 2027 8))
    near 2000.0 (added l plan (m 2027 9))
    near 0.0 (added l plan (m 2027 10))

[<Fact>]
let ``REQ-MC-3.6 REQ-MC-6.5 a Person born on January 1 attains an age on December 31 of the year before, so the age-50 catch-up is in the limit of the year before their fiftieth birthday`` () =
    // Born 1 Jan 1978: attains 50 on 31 Dec 2027, so 2027's limit is 25,500 + 8,500 = 34,000 at 40% of
    // 10,000: July and August defer 4,000 and September 2,000. (By birthday year alone, 49 in 2027:
    // 25,500, so July 1,500 and August nothing.)
    let l = live (ageCase (LocalDate(1978, 1, 1))) (m 2027 9)
    near 4000.0 (added l plan (m 2027 7))
    near 4000.0 (added l plan (m 2027 8))
    near 2000.0 (added l plan (m 2027 9))

[<Fact>]
let ``REQ-MC-3.6 when the prior year's wages exceed the Roth catch-up threshold, the deferrals above the base limit are Roth even though the configured deferral is pre-tax`` () =
    // Exemplar primary (52 in 2027, limit 34,000). Base salary 240,000 from 1 Jan 2026: 2026 wages
    // 240,000 > 155,000. Pre-tax 50% of 20,000 = 10,000 a month: January and February 20,000; March
    // 5,500 pre-tax to the base 25,500 and 4,500 Roth; April 4,000 Roth (34,000); May nothing.
    let c =
        quiet ()
        |> withEmployment (fun e -> { e with baseSalary = salary 240000.0 (LocalDate(2026, 1, 1)) 0.0 })
        |> withPlan (fun p -> { p with pretaxDeferralPercent = 0.5 })
    let l = live (household exemplarPrimaryBirth c) (m 2027 5)
    near 5500.0 (added l plan (m 2027 3))
    near 4500.0 (added l rothPlan (m 2027 3))
    near 0.0 (added l plan (m 2027 4))
    near 4000.0 (added l rothPlan (m 2027 4))
    near 0.0 (added l rothPlan (m 2027 5))

[<Fact>]
let ``REQ-MC-3.6 when the prior year's wages equal the Roth catch-up threshold, the catch-up deferrals stay pre-tax as configured`` () =
    // Base salary 155,000 from 1 Jan 2026 with no raise: 2026 wages are 155,000, the 2027 threshold,
    // not above it. Pre-tax 50% reaches the 34,000 limit in June; every deferral of 2027 goes to the
    // 401k (34,000 in all) and none to the Roth 401k.
    let c =
        quiet ()
        |> withEmployment (fun e -> { e with baseSalary = salary 155000.0 (LocalDate(2026, 1, 1)) 0.0 })
        |> withPlan (fun p -> { p with pretaxDeferralPercent = 0.5 })
    let l = live (household exemplarPrimaryBirth c) (m 2027 12)
    for month in monthsOf 2027 do
        near 0.0 (added l rothPlan month)
    near 34000.0 (monthsOf 2027 |> List.sumBy (added l plan))

[<Fact>]
let ``REQ-MC-3.6 in the as-of year the Roth catch-up test's prior-year wages are the configured base salary in force for the prior year plus the bonus paid in it`` () =
    // As of 15 Dec 2026, exemplar primary (51 in 2026: limit 24,500 + 8,000). Base salary 140,000
    // effective 1 Mar 2026, so 140,000 in 2025 too; the bonus paid in March 2025 is 15% × 140,000 =
    // 21,000: 2025 wages 161,000 > 150,000. Pre-tax 20% of 11,666.67 = 2,333.33 a month: January to
    // November 25,666.67, past the base 24,500, so December's 2,333.33 is catch-up and goes Roth.
    // (On base salary alone, 140,000, it would stay pre-tax.)
    let c =
        quiet ()
        |> withBonus 3
        |> withEmployment (fun e -> { e with baseSalary = salary 140000.0 (LocalDate(2026, 3, 1)) 0.0 })
        |> withPlan (fun p -> { p with pretaxDeferralPercent = 0.2 })
    let l = live (household exemplarPrimaryBirth c) (m 2026 12)
    near (140000.0 / 12.0 * 0.2) (added l rothPlan (m 2026 12))
    near 0.0 (added l plan (m 2026 12))

[<Fact>]
let ``REQ-MC-3.6 after the as-of year the Roth catch-up test's prior-year wages are the base salary, bonus and vesting proceeds paid in that year, gross: vesting proceeds count and HSA contributions do not reduce them`` () =
    // Exemplar primary (52 in 2027: limit 25,500 + 8,500), pre-tax 30%. 2027's threshold is 155,000.
    // (1) Base salary 140,000 from 1 Jan 2026 and a grant of 30,000 vesting 20 Dec 2026: 2026 wages
    //     170,000 > 155,000. 3,500 a month: January to July 24,500, so August's 3,500 is 1,000
    //     pre-tax and 2,500 catch-up, Roth. Without the grant (140,000) August's 3,500 stays pre-tax.
    // (2) Base salary 160,000 from 1 Jan 2026 and the HSA at the 2026 family limit, 8,750, paid from
    //     pay: 2026 wages 160,000 > 155,000 (less the HSA, 151,250, they would not be). 4,000 a month:
    //     January to June 24,000, so July's 4,000 is 1,500 pre-tax and 2,500 Roth.
    let withSalary (annualPay: float) (c: Configuration) =
        c
        |> withEmployment (fun e -> { e with baseSalary = salary annualPay (LocalDate(2026, 1, 1)) 0.0 })
        |> withPlan (fun p -> { p with pretaxDeferralPercent = 0.3 })
    let vestingGrant =
        { grantDate = LocalDate(2024, 3, 15)
          valueOnAsOf = 30000.0<usd>
          vestingDate = LocalDate(2026, 12, 20) }
    let vesting =
        quiet ()
        |> withSalary 140000.0
        |> withEmployment (fun e -> { e with grants = Some { outstanding = [ vestingGrant ]; annual = None } })
    let l = live (household exemplarPrimaryBirth vesting) (m 2027 8)
    near 1000.0 (added l plan (m 2027 8))
    near 2500.0 (added l rothPlan (m 2027 8))
    let noGrant = live (household exemplarPrimaryBirth (quiet () |> withSalary 140000.0)) (m 2027 8)
    near 3500.0 (added noGrant plan (m 2027 8))
    near 0.0 (added noGrant rothPlan (m 2027 8))
    let withHsa =
        quiet ()
        |> withSalary 160000.0
        |> withAccount hsa (fun a -> { a with hsaContribution = Some(LimitLessEmployer 0.0<usdToday>) })
        |> fun c -> { c with healthcare = { c.healthcare with hsaCoverage = Family } }
    let h = live (household exemplarPrimaryBirth withHsa) (m 2027 7)
    near 1500.0 (added h plan (m 2027 7))
    near 2500.0 (added h rothPlan (m 2027 7))

[<Fact>]
let ``REQ-MC-3.6 when a catch-up must be Roth and the employer plan has no Roth account, no catch-up is made`` () =
    // As the prior-year-wages test above (52 in 2027, base salary 240,000, 2026 wages over 155,000,
    // pre-tax 50% = 10,000 a month) with no Roth account named: January and February 20,000, March
    // 5,500 to the base limit 25,500, April nothing (with the catch-up, 34,000, April would defer 4,000).
    let c =
        quiet ()
        |> withEmployment (fun e -> { e with baseSalary = salary 240000.0 (LocalDate(2026, 1, 1)) 0.0 })
        |> withPlan (fun p -> { p with pretaxDeferralPercent = 0.5; rothAccount = None })
    let l = live (household exemplarPrimaryBirth c) (m 2027 4)
    near 10000.0 (added l plan (m 2027 2))
    near 5500.0 (added l plan (m 2027 3))
    near 0.0 (added l plan (m 2027 4))
    for month in [ m 2027 1; m 2027 2; m 2027 3; m 2027 4 ] do
        near 0.0 (added l rothPlan month)

[<Fact>]
let ``REQ-MC-3.6 a working month whose year has no settled deferral limit fails with WorkingLifeRulesValueUnsettled naming the row and the year`` () =
    // The 2027 elective deferral limit blanked out of the Future's rules values: December 2026 steps,
    // January 2027 fails naming limits.electiveDeferral and 2027.
    let h = household young (quiet ())
    let ctx = Ctx.prepare h rules.Value settings.Value |> orFail
    let future = futureOf flat 30
    let tables = tablesFor h future
    let row = rules.Value |> RulesData.indexOf "limits.electiveDeferral" |> orFail
    let blank (y: RulesYear) =
        if y.year = 2027 then { y with values = y.values |> Array.mapi (fun i v -> if i = row then nan else v) } else y
    let unsettled = { tables with rulesYears = tables.rulesYears |> Array.map blank }
    let s = Ctx.create ctx unsettled.rulesYears[0] |> orFail
    WorkingLife.step ctx future unsettled (m 2026 12) s |> orFail |> ignore
    match WorkingLife.step ctx future unsettled (m 2027 1) s with
    | Error(WorkingLifeRulesValueUnsettled(rowId, year)) ->
        isTrue $"row {rowId}" (rowId = "limits.electiveDeferral")
        sameInt 2027 year
    | Error e -> failwith $"another error: {(toAppError e).ToMessage()}"
    | Ok _ -> failwith "January 2027 stepped"

// The annual employer contribution alone, its bands given; serviceStart edited per test.
let private annualOn (asOf: LocalDate) (bands: AgePlusServiceBand list) (payCap: float) (serviceStart: LocalDate) (pay: BaseSalary) =
    quiet ()
    |> withEmployment (fun e -> { e with baseSalary = pay; serviceStart = serviceStart })
    |> withPlan (fun p ->
        { p with
            annualEmployerContribution =
                Some
                    { payCap = payCap * 1.0<usd>
                      paidMonth = 3
                      bands = bands } })
    |> householdOn asOf exemplarPrimaryBirth

let private annual = annualOn Exemplar.asOf

/// One band, 4%, of a pay cap of 1,000,000, paid in March; service from 1 August 2012.
let private annualConfig (pay: BaseSalary) =
    quiet ()
    |> withEmployment (fun e -> { e with baseSalary = pay; serviceStart = LocalDate(2012, 8, 1) })
    |> withPlan (fun p ->
        { p with
            annualEmployerContribution =
                Some
                    { payCap = 1000000.0<usd>
                      paidMonth = 3
                      bands = [ { agePlusServiceAtLeast = 0.0; percent = 0.04 } ] } })

let private band (atLeast: float) (percent: float) =
    { agePlusServiceAtLeast = atLeast
      percent = percent }

[<Fact>]
let ``REQ-MC-3.6 the annual employer contribution is the band's percentage of the year's base salary, paid in the configured month of the next year and in no other month`` () =
    // One band, 4%. Base 120,000 in 2026, raised 5% to 126,000 in 2027. 2026's 4,800 is paid in March
    // 2027 and 2027's 4% × 126,000 = 5,040 in March 2028; the 401k gains nothing in any other month.
    let l = live (annual [ band 0.0 0.04 ] 1000000.0 (LocalDate(2012, 8, 1)) (salary 120000.0 (LocalDate(2026, 1, 1)) 0.05)) (m 2028 12)
    near 5040.0 (added l plan (m 2028 3))
    near 4800.0 (added l plan (m 2027 3))
    for month in monthsOf 2027 @ monthsOf 2028 do
        if Month.monthOfYear month <> 3 then
            near 0.0 (added l plan month)

[<Fact>]
let ``REQ-MC-3.6 base salary above the configured pay cap earns no annual employer contribution`` () =
    // Pay cap 100,000 on a 120,000 salary: 4% × 100,000 = 4,000 for 2027, paid March 2028.
    let l = live (annual [ band 0.0 0.04 ] 100000.0 (LocalDate(2012, 8, 1)) (salary 120000.0 (LocalDate(2026, 1, 1)) 0.0)) (m 2028 3)
    near 4000.0 (added l plan (m 2028 3))

[<Fact>]
let ``REQ-MC-3.6 the annual contribution's band is chosen by age plus years of service on January 1, so a birthday later in the year that crosses into a higher band does not change that year's percentage`` () =
    // Born 14 Jun 1975: 51 on 1 Jan 2027. Service from 1 Aug 2008: 18 whole years. 69 points: the
    // 3% band (70 and above is 5%), though the June birthday makes 70. 3% × 120,000 = 3,600, March 2028.
    let l = live (annual [ band 0.0 0.03; band 70.0 0.05 ] 1000000.0 (LocalDate(2008, 8, 1)) (salary 120000.0 (LocalDate(2026, 1, 1)) 0.0)) (m 2028 3)
    near 3600.0 (added l plan (m 2028 3))

[<Fact>]
let ``REQ-MC-3.6 years of service count from the configured service start date: a later start date puts a Person whose sum was at a band's lower bound in the band below`` () =
    // 51 on 1 Jan 2027. Service from 1 Aug 2007: 19 years, 70 points, the 5% band: 6,000. From
    // 1 Aug 2008: 18 years, 69 points, the 3% band: 3,600.
    let at70 = live (annual [ band 0.0 0.03; band 70.0 0.05 ] 1000000.0 (LocalDate(2007, 8, 1)) (salary 120000.0 (LocalDate(2026, 1, 1)) 0.0)) (m 2028 3)
    let later = live (annual [ band 0.0 0.03; band 70.0 0.05 ] 1000000.0 (LocalDate(2008, 8, 1)) (salary 120000.0 (LocalDate(2026, 1, 1)) 0.0)) (m 2028 3)
    near 6000.0 (added at70 plan (m 2028 3))
    near 3600.0 (added later plan (m 2028 3))

[<Fact>]
let ``REQ-MC-3.6 a band includes its lower bound and excludes its upper bound`` () =
    // Bands 0 → 3%, 60 → 4%, 70 → 5%. 51 on 1 Jan 2027. Service from 1 Aug 2017 (9 years): 60
    // points, in the 60 band: 4,800. Service from 1 Aug 2007 (19 years): 70 points, the 60 band's
    // upper bound, so the 70 band: 6,000.
    let bands = [ band 0.0 0.03; band 60.0 0.04; band 70.0 0.05 ]
    let at60 = live (annual bands 1000000.0 (LocalDate(2017, 8, 1)) (salary 120000.0 (LocalDate(2026, 1, 1)) 0.0)) (m 2028 3)
    let at70 = live (annual bands 1000000.0 (LocalDate(2007, 8, 1)) (salary 120000.0 (LocalDate(2026, 1, 1)) 0.0)) (m 2028 3)
    near 4800.0 (added at60 plan (m 2028 3))
    near 6000.0 (added at70 plan (m 2028 3))

[<Fact>]
let ``REQ-MC-3.6 age and years of service count completed whole years on January 1: a service start date of January 2 counts one year fewer than one of January 1`` () =
    // 51 on 1 Jan 2027. Service from 1 Jan 2012: 15 whole years, 66 points, the 66 band's 5%: 6,000.
    // From 2 Jan 2012: 14, 65 points, 3%: 3,600.
    let bands = [ band 0.0 0.03; band 66.0 0.05 ]
    let first = live (annual bands 1000000.0 (LocalDate(2012, 1, 1)) (salary 120000.0 (LocalDate(2026, 1, 1)) 0.0)) (m 2028 3)
    let second = live (annual bands 1000000.0 (LocalDate(2012, 1, 2)) (salary 120000.0 (LocalDate(2026, 1, 1)) 0.0)) (m 2028 3)
    near 6000.0 (added first plan (m 2028 3))
    near 3600.0 (added second plan (m 2028 3))

[<Fact>]
let ``REQ-MC-3.6 the annual employer contribution earned in the year before the as-of year is paid in its configured month of the as-of year when that month is not before the as-of month`` () =
    // One band, 4%, paid in March. Base salary 120,000 from 1 Jan 2025, raised 5% to 126,000 in 2026.
    // 2025's 4% × 120,000 = 4,800 is owed in March 2026.
    // As of 15 Feb 2026: February adds nothing to the 401k, March 4,800.
    // As of 15 Mar 2026 (the as-of month is simulated whole): March 4,800.
    // As of 15 Apr 2026 (paid before the as-of date): nothing from April 2026 to February 2027, and
    // March 2027 pays 2026's 4% × 126,000 = 5,040.
    let on (asOf: LocalDate) = annualOn asOf [ band 0.0 0.04 ] 1000000.0 (LocalDate(2012, 8, 1)) (salary 120000.0 (LocalDate(2025, 1, 1)) 0.05)
    let february = live (on (LocalDate(2026, 2, 15))) (m 2026 3)
    near 0.0 (added february plan (m 2026 2))
    near 4800.0 (added february plan (m 2026 3))
    let march = live (on (LocalDate(2026, 3, 15))) (m 2026 3)
    near 4800.0 (added march plan (m 2026 3))
    let april = live (on (LocalDate(2026, 4, 15))) (m 2027 3)
    for (w, _) in april.steps do
        near (if w.month = m 2027 3 then 5040.0 else 0.0) (added april plan w.month)

[<Fact>]
let ``REQ-MC-3.6 REQ-MC-3.4 a Retirement Date of January 1 still pays the annual contribution for the year before, in that year's configured month after the Retirement Date`` () =
    let check = Check()
    // One band, 4%, paid in March; base salary 120,000 from 1 January 2026, no raise. Retirement Date 1 January 2028:
    // 2027 was worked whole, so its 4% × 120,000 = 4,800 is owed, and the Retirement Life pays it into the 401k in
    // March 2028 and in no other month. From household cash 10,000: 10,000 after January and February, 14,800 after
    // March to December.
    let r = retireAt (m 2028 1) 10000.0 (annualConfig (salary 120000.0 (LocalDate(2026, 1, 1)) 0.0))
    for month, paid in employerPaid r (m 2028 12) do
        check.Near((if month = m 2028 3 then 4800.0 else 0.0), paid)
    for month, money in moneyByMonth r (m 2028 12) do
        check.Near((if month < m 2028 3 then 10000.0 else 14800.0), money)

[<Fact>]
let ``REQ-MC-3.6 REQ-MC-3.4 a Retirement Date of December 1 pays no annual contribution for that year`` () =
    let check = Check()
    // One band, 4%, paid in March; base salary 120,000 from 1 January 2026. Retirement Date 1 December 2027: 2026's
    // 4,800 was paid in March 2027 while working; 2027 is not worked to its end, so nothing is owed for it and March
    // 2028 pays nothing. The Retirement Life (household cash 200,000 at the Retirement Date) pays no employer
    // contribution in any month to December 2028, and its money after each month of 2028 is what it held after
    // December 2027 (that December settles 2027's tax on the eleven months' wages).
    let r = retireAt (m 2027 12) 200000.0 (annualConfig (salary 120000.0 (LocalDate(2026, 1, 1)) 0.0))
    check.Near(4800.0, added r.lived plan (m 2027 3))
    for _, paid in employerPaid r (m 2028 12) do
        check.Near(0.0, paid)
    let afterDecember = moneyIn r (retiredThrough r (m 2027 12))
    for month, money in moneyByMonth r (m 2028 12) do
        if month >= m 2028 1 then
            check.Near(afterDecember, money)

// =============================================================================
// Other contributions
// =============================================================================

let private inflating = { flat with inflation = 0.005 }

[<Fact>]
let ``REQ-MC-3.7 a fixed-nominal monthly contribution is the configured amount in every working month whatever the Life's inflation`` () =
    // 250 a month, fixed nominal, to the spouse IRA, with inflation of 0.5% every month.
    let c =
        quiet ()
        |> withAccount "Example Spouse IRA" (fun a ->
            { a with monthlyContribution = Some { amountToday = 250.0<usdToday>; indexation = FixedNominal } })
    let l = liveOn inflating (household young c) (m 2027 12)
    for month in m 2026 12 :: monthsOf 2027 do
        near 250.0 (added l "Example Spouse IRA" month)

[<Fact>]
let ``REQ-MC-3.7 a consumer-price-indexed monthly contribution is its today's-dollar amount grown by the Life's inflation from the as-of date to the month`` () =
    // 500 today's dollars a month to the brokerage, inflation 0.5% a month from the as-of month. Build lead's
    // ruling (slice 9 ruling 4): every price-indexed monthly amount, contributions included, carries the Life's
    // cumulative inflation through the month, the month's own included: December 2026 500 × 1.005 = 502.50;
    // January 2027 500 × 1.005² = 505.0125; June 2027 500 × 1.005⁷ = 517.7647. (Was 500 / 502.50 / 515.19, the
    // inflation to the month's start.)
    let c =
        quiet ()
        |> withAccount brokerage (fun a ->
            { a with monthlyContribution = Some { amountToday = 500.0<usdToday>; indexation = ConsumerPrices } })
    let l = liveOn inflating (household young c) (m 2027 6)
    near 502.5 (added l brokerage (m 2026 12))
    near 505.0125 (added l brokerage (m 2027 1))
    near 517.7646984703669 (added l brokerage (m 2027 6))

[<Fact>]
let ``REQ-MC-3.7 a dated lump contribution enters its account in its own month and in no other`` () =
    // 7,000 dated April 2027 to the Roth IRA: April gains 7,000, every other month nothing.
    let c =
        quiet ()
        |> withAccount "Example Roth IRA" (fun a -> { a with lumpContributions = [ { month = m 2027 4; amount = 7000.0<usd> } ] })
    let l = live (household young c) (m 2027 12)
    for month in m 2026 12 :: monthsOf 2027 do
        near (if month = m 2027 4 then 7000.0 else 0.0) (added l "Example Roth IRA" month)

[<Fact>]
let ``REQ-MC-3.7 REQ-MC-3.4 a lump contribution dated in a month that begins on or after the Retirement Date is not contributed`` () =
    let check = Check()
    // Lump contributions to the Roth IRA: 3,000 dated February 2027, 7,000 March 2027 and 5,000 June 2027. Retirement
    // Date 1 March 2027: February's is contributed while working (the Roth IRA gains 3,000); the Retirement Life,
    // from household cash 10,000, holds 10,000 after every month from March to November 2027 (December settles the
    // year's tax on January's and February's wages): neither March's nor June's is contributed.
    let c =
        quiet ()
        |> withAccount "Example Roth IRA" (fun a ->
            { a with
                lumpContributions =
                    [ { month = m 2027 2; amount = 3000.0<usd> }
                      { month = m 2027 3; amount = 7000.0<usd> }
                      { month = m 2027 6; amount = 5000.0<usd> } ] })
    let r = retireAt (m 2027 3) 10000.0 c
    check.Near(3000.0, added r.lived "Example Roth IRA" (m 2027 2))
    for _, money in moneyByMonth r (m 2027 11) do
        check.Near(10000.0, money)

[<Fact>]
let ``REQ-MC-3.7 REQ-MC-3.4 a lump contribution dated in the month before the Retirement Date's month is contributed`` () =
    // A Retirement Life starts from the Projection Life's state at its Retirement Date (REQ-MC-6.2).
    // 7,000 dated April 2027 to the Roth IRA (90,000 at the start): the state recorded for a
    // Retirement Date of 1 May 2027 holds 97,000 in it.
    let c =
        quiet ()
        |> withAccount "Example Roth IRA" (fun a -> { a with lumpContributions = [ { month = m 2027 4; amount = 7000.0<usd> } ] })
    let l = live (household young c) (m 2027 4)
    near 97000.0 (balanceIn l "Example Roth IRA" (stateBefore l (m 2027 5)))

// The HSA given as the limit less the employer amount, the coverage given.
let private hsaCase (coverage: HsaCoverage) (employer: float) (birth: LocalDate) =
    quiet ()
    |> withAccount hsa (fun a -> { a with hsaContribution = Some(LimitLessEmployer(employer * 1.0<usdToday>)) })
    |> fun c -> { c with healthcare = { c.healthcare with hsaCoverage = coverage } }
    |> household birth

[<Fact>]
let ``REQ-MC-3.7 an HSA contribution given as the limit pays each month one twelfth of the year's limit less the employer amount, and one twelfth of the employer amount`` () =
    // Family 2027: 9,000; employer 1,200: employee (9,000 − 1,200) / 12 = 650 and employer 100 a
    // month, the HSA gaining 750.
    let l = live (hsaCase Family 1200.0 exemplarPrimaryBirth) (m 2027 2)
    for month in [ m 2027 1; m 2027 2 ] do
        near 650.0 (float (worked l month).hsaEmployee)
        near 100.0 (float (worked l month).hsaEmployer)
        near 750.0 (added l hsa month)

[<Fact>]
let ``REQ-MC-3.7 an HSA limit for family coverage uses the family limit, not the self-only one`` () =
    // 9,000 / 12 = 750 a month (self-only would be 375).
    let l = live (hsaCase Family 0.0 exemplarPrimaryBirth) (m 2027 1)
    near 750.0 (added l hsa (m 2027 1))

[<Fact>]
let ``REQ-MC-3.7 an HSA limit for self-only coverage uses the self-only limit, not the family one`` () =
    // 4,500 / 12 = 375 a month (family would be 750).
    let l = live (hsaCase SelfOnly 0.0 exemplarPrimaryBirth) (m 2027 1)
    near 375.0 (added l hsa (m 2027 1))

[<Fact>]
let ``REQ-MC-3.7 REQ-MC-6.5 an HSA holder who turns 55 in the year has the HSA catch-up in that year's limit, and one who turns 55 the next year does not`` () =
    // Born 20 Nov 1972 (55 in 2027): (9,000 + 1,000) / 12 = 833.33 from January. Born 10 Jan 1973
    // (55 in 2028): 750.
    let fiftyFive = live (hsaCase Family 0.0 (LocalDate(1972, 11, 20))) (m 2027 1)
    let fiftyFour = live (hsaCase Family 0.0 (LocalDate(1973, 1, 10))) (m 2027 1)
    near (10000.0 / 12.0) (added fiftyFive hsa (m 2027 1))
    near 750.0 (added fiftyFour hsa (m 2027 1))

[<Fact>]
let ``REQ-MC-3.7 under the Life's inflation an HSA contribution given as the limit pays the same employer part and the same rest in every month of a year, the employer amount indexed to January 1 of the year`` () =
    // Family; employer 1,200 today; inflation 0.5% a month from the as-of month. 2027's employer
    // amount is 1,200 × 1.005 (December 2026 to January 2027) = 1,206: 100.50 a month, and the rest
    // (9,000 − 1,206) / 12 = 649.50 a month, in every month of 2027. The as-of year's employer amount
    // is the configured 1,200 (as-of date dollars): December 2026 pays 100 and (8,750 − 1,200) / 12.
    let l = liveOn inflating (hsaCase Family 1200.0 exemplarPrimaryBirth) (m 2027 12)
    near 100.0 (float (worked l (m 2026 12)).hsaEmployer)
    near (7550.0 / 12.0) (float (worked l (m 2026 12)).hsaEmployee)
    for month in monthsOf 2027 do
        near 100.5 (float (worked l month).hsaEmployer)
        near 649.5 (float (worked l month).hsaEmployee)

// =============================================================================
// The bonus
// =============================================================================

// The bonus seen through its proceeds: take-home 0.5, no allowance, nothing else into the brokerage.
let private bonusCase (pay: BaseSalary) =
    quiet () |> withBonus 3 |> withEmployment (fun e -> { e with baseSalary = pay }) |> household young

[<Fact>]
let ``REQ-MC-3.8 the bonus is the configured percentage of the previous calendar year's base salary, not the current year's raised salary`` () =
    // 120,000 in 2026, 126,000 in 2027 (raise 5%): the 2027 bonus is 15% × 120,000 = 18,000 (not
    // 18,900); the brokerage gains half, 9,000.
    let l = live (bonusCase (salary 120000.0 (LocalDate(2026, 1, 1)) 0.05)) (m 2027 3)
    near 9000.0 (added l brokerage (m 2027 3))

[<Fact>]
let ``REQ-MC-3.8 the bonus is paid in the configured month and in no other month of the year`` () =
    let l = live (bonusCase (salary 120000.0 (LocalDate(2026, 1, 1)) 0.0)) (m 2027 12)
    for month in monthsOf 2027 do
        near (if month = m 2027 3 then 9000.0 else 0.0) (added l brokerage month)

[<Fact>]
let ``REQ-MC-3.8 REQ-MC-3.4 no bonus is paid in a year whose Retirement Date is the 1st of the bonus month`` () =
    let check = Check()
    // A 15% bonus paid in March; base salary 120,000 from 1 January 2026 (a worked March would pay 18,000, half of it,
    // 9,000, into the brokerage). Retirement Date 1 March 2027: the Retirement Life, from household cash 10,000, holds
    // 10,000 after every month from March to November 2027 (December settles the year's tax): no bonus is paid.
    let r = retireAt (m 2027 3) 10000.0 (quiet () |> withBonus 3)
    for _, money in moneyByMonth r (m 2027 11) do
        check.Near(10000.0, money)

[<Fact>]
let ``REQ-MC-3.8 REQ-MC-3.4 a bonus is paid in the year when the Retirement Date is the 1st of the month after the bonus month`` () =
    // The state at a Retirement Date of 1 April 2027 (REQ-MC-6.2) holds March's bonus proceeds:
    // the brokerage is its starting 370,000 plus 9,000.
    let l = live (bonusCase (salary 120000.0 (LocalDate(2026, 1, 1)) 0.0)) (m 2027 3)
    near 379000.0 (balanceIn l brokerage (stateBefore l (m 2027 4)))

// =============================================================================
// Stock grants
// =============================================================================

let private grantsCase (grants: Grants) =
    quiet () |> withEmployment (fun e -> { e with grants = Some grants })

let private outstanding (value: float) (vesting: LocalDate) : OutstandingGrant =
    { grantDate = LocalDate(2024, 3, 15)
      valueOnAsOf = value * 1.0<usd>
      vestingDate = vesting }

let private annualGrant (years: int) : AnnualGrant =
    { valueNominal = 40000.0<usd>
      monthOfYear = 3
      dayOfMonth = 15
      vestYears = years }

let private rising = { flat with stocks = 0.01 }

let private vestedIn (l: Lived) (month: Month.Month) = float (worked l month).vested

[<Fact>]
let ``REQ-MC-3.9 an outstanding grant vests at its as-of value times the growth of the Future's stock total-return index from the as-of date to its vesting date`` () =
    // 30,000 on the as-of date, vesting 15 Mar 2027; stocks +1% in December, January and February:
    // 30,000 × 1.01³ = 30,909.03.
    let l = liveOn rising (household young (grantsCase { outstanding = [ outstanding 30000.0 (LocalDate(2027, 3, 15)) ]; annual = None })) (m 2027 3)
    near 30909.03 (vestedIn l (m 2027 3))

[<Fact>]
let ``REQ-MC-3.9 a new grant of the configured value is made on the configured day of each year the primary Person works on that day`` () =
    // 40,000 on 15 March each year: granted in March 2027 and March 2028, in no other month.
    let l = live (household young (grantsCase { outstanding = []; annual = Some(annualGrant 3) })) (m 2028 12)
    for month in monthsOf 2027 @ monthsOf 2028 do
        near (if Month.monthOfYear month = 3 then 40000.0 else 0.0) (float (worked l month).granted)

[<Fact>]
let ``REQ-MC-3.9 a new grant vests at its grant value times the stock total-return index growth from grant date to vesting date`` () =
    // Granted 15 Mar 2027 for 40,000, vesting 15 Mar 2028 (one year configured); stocks +1% in each
    // of the twelve months between: 40,000 × 1.01¹² = 45,073.0012053.
    let l = liveOn rising (household young (grantsCase { outstanding = []; annual = Some(annualGrant 1) })) (m 2028 3)
    near 45073.00120527879 (vestedIn l (m 2028 3))

[<Fact>]
let ``REQ-MC-3.9 with no vesting period configured, a new grant vests on its grant day three years later`` () =
    // The exemplar's annual grant with its vestYears removed, read from the file: the March 2027
    // grant vests (40,000, flat Future) in March 2030 and nothing vests before.
    let read =
        HouseholdConfiguration.edited [ HouseholdConfiguration.remove "employment.grants.annual.vestYears" ]
        |> MonteCarloHouseholdConverters.readHouseholdConfiguration
        |> orFailApp
    let c = grantsCase { outstanding = []; annual = read.employment.grants |> Option.bind _.annual }
    let l = live (household young c) (m 2030 3)
    near 40000.0 (vestedIn l (m 2030 3))
    for (w, _) in l.steps do
        if w.month < m 2030 3 then
            near 0.0 (float w.vested)

[<Fact>]
let ``REQ-MC-3.9 a new grant vests on its grant day the configured number of years later`` () =
    // Two years configured: the March 2027 grant vests (40,000) in March 2029 and nothing vests before.
    let l = live (household young (grantsCase { outstanding = []; annual = Some(annualGrant 2) })) (m 2029 3)
    near 40000.0 (vestedIn l (m 2029 3))
    for (w, _) in l.steps do
        if w.month < m 2029 3 then
            near 0.0 (float w.vested)

[<Fact>]
let ``REQ-MC-3.9 the configured grant value is fixed nominal: a grant made in a later year has the same value at grant whatever the Life's inflation`` () =
    // Inflation 0.5% a month: the March 2029 grant is still 40,000.
    let l = liveOn inflating (household young (grantsCase { outstanding = []; annual = Some(annualGrant 3) })) (m 2029 3)
    near 40000.0 (float (worked l (m 2029 3)).granted)

[<Fact>]
let ``REQ-MC-3.9 a grant vests all at once: its whole value is proceeds in its vesting month and nothing of it arrives in any other month`` () =
    // 30,000 vesting 15 Mar 2027, flat Future, take-home 0.5: the brokerage gains 15,000 in March and
    // nothing in any other month.
    let l = live (household young (grantsCase { outstanding = [ outstanding 30000.0 (LocalDate(2027, 3, 15)) ]; annual = None })) (m 2027 12)
    for month in m 2026 12 :: monthsOf 2027 do
        near (if month = m 2027 3 then 15000.0 else 0.0) (added l brokerage month)

[<Fact>]
let ``REQ-MC-3.9 REQ-MC-3.4 no new grant is made in a year whose grant day falls in a month that begins on or after the Retirement Date`` () =
    let check = Check()
    // A 40,000 grant on 15 March each year, vesting one year later. Retirement Date 1 March 2027: no grant is made in
    // March 2027, so every grant's value is zero after each month from March 2027 to June 2028 (a March 2027 grant
    // would be 40,000 until it vested in March 2028), and nothing vests into the household's money (10,000 after
    // each month to November 2027).
    let r = retireAt (m 2027 3) 10000.0 (grantsCase { outstanding = []; annual = Some(annualGrant 1) })
    for k in 0..15 do
        let s = retiredThrough r (m 2027 3 |> Month.addMonths k)
        check.Near(0.0, grantValues r s |> List.sum)
    for _, money in moneyByMonth r (m 2027 11) do
        check.Near(10000.0, money)

[<Fact>]
let ``REQ-MC-3.9 a grant whose vesting month begins on the Retirement Date is forfeited and pays nothing`` () =
    let check = Check()
    // A grant of 30,000 on the as-of date vesting 15 March 2027 (flat Future: still 30,000 at the Retirement Date of
    // 1 March 2027, so its vesting would put 15,000 into the brokerage). The Retirement Life forfeits it: its value is
    // zero after March 2027, and the household's money (household cash 10,000) is 10,000 after each month from March
    // to November 2027.
    let r = retireAt (m 2027 3) 10000.0 (grantsCase { outstanding = [ outstanding 30000.0 (LocalDate(2027, 3, 15)) ]; annual = None })
    check.Near(30000.0, grantValues r (LS.ofSnapshot r.lived.ctx.layout r.atRetirement) |> List.sum)
    check.Near(0.0, grantValues r (retiredThrough r (m 2027 3)) |> List.sum)
    for _, money in moneyByMonth r (m 2027 11) do
        check.Near(10000.0, money)

[<Fact>]
let ``REQ-MC-3.9 a grant whose vesting month begins before the Retirement Date pays its full vesting value`` () =
    // The state at a Retirement Date of 1 April 2027 (REQ-MC-6.2) holds the March vesting's proceeds:
    // the brokerage is 370,000 + 30,000 × 0.5.
    let l = live (household young (grantsCase { outstanding = [ outstanding 30000.0 (LocalDate(2027, 3, 15)) ]; annual = None })) (m 2027 3)
    near 385000.0 (balanceIn l brokerage (stateBefore l (m 2027 4)))

[<Fact>]
let ``REQ-MC-3.9 every grant outstanding at the Retirement Date whose vesting month begins on or after it is forfeited, including grants vesting years later`` () =
    let check = Check()
    // Grants of 30,000 vesting 15 June 2027 and 20,000 vesting 15 March 2030 (flat Future: still 30,000 and 20,000 at
    // the Retirement Date of 1 March 2027). The Retirement Life forfeits both: every grant's value is zero after
    // March 2027, and from household cash 200,000 nothing vests into the household's money: after each month from
    // March to November 2027 it is 200,000, and after each month from January 2028 to June 2030 it is what it was
    // after December 2027 (which settles 2027's tax on January's and February's wages).
    let grants =
        [ outstanding 30000.0 (LocalDate(2027, 6, 15))
          outstanding 20000.0 (LocalDate(2030, 3, 15)) ]
    let r = retireAt (m 2027 3) 200000.0 (grantsCase { outstanding = grants; annual = None })
    check.Near(50000.0, grantValues r (LS.ofSnapshot r.lived.ctx.layout r.atRetirement) |> List.sum)
    check.Near(0.0, grantValues r (retiredThrough r (m 2027 3)) |> List.sum)
    let afterDecember = moneyIn r (retiredThrough r (m 2027 12))
    for month, money in moneyByMonth r (m 2030 6) do
        if month <= m 2027 11 then check.Near(200000.0, money)
        elif month >= m 2028 1 then check.Near(afterDecember, money)

// =============================================================================
// Net proceeds and the spending allowance
// =============================================================================

let private proceedsCase (allowance: float) (grants: OutstandingGrant list) (c: Configuration) =
    c
    |> withBonus 3
    |> withPlan (fun p -> { p with bonusDeferralPercent = 0.1 })
    |> withEmployment (fun e ->
        { e with
            takeHomeRate = 0.62
            spendingAllowanceToday = allowance * 1.0<usdToday>
            grants = if grants.IsEmpty then None else Some { outstanding = grants; annual = None } })

[<Fact>]
let ``REQ-MC-3.10 bonus proceeds are the bonus less its deferral, times the take-home rate`` () =
    // (18,000 − 1,800) × 0.62 = 10,044 to the brokerage in March.
    let l = live (quiet () |> proceedsCase 0.0 [] |> household young) (m 2027 3)
    near 10044.0 (added l brokerage (m 2027 3))

[<Fact>]
let ``REQ-MC-3.10 vesting proceeds are the vesting value times the take-home rate`` () =
    // No bonus: 30,000 vesting in March × 0.62 = 18,600.
    let c =
        quiet ()
        |> withEmployment (fun e ->
            { e with
                takeHomeRate = 0.62
                grants = Some { outstanding = [ outstanding 30000.0 (LocalDate(2027, 3, 15)) ]; annual = None } })
    let l = live (household young c) (m 2027 3)
    near 18600.0 (added l brokerage (m 2027 3))

[<Fact>]
let ``REQ-MC-3.10 the year's spending allowance is kept back from the first net proceeds of the year and only their excess goes to the brokerage, in the month received`` () =
    // Allowance 5,000 (flat Future: 5,000 in 2027). March's 10,044: 5,000 kept, 5,044 invested in March.
    let l = live (quiet () |> proceedsCase 5000.0 [] |> household young) (m 2027 3)
    near 0.0 (added l brokerage (m 2027 2))
    near 5044.0 (added l brokerage (m 2027 3))

[<Fact>]
let ``REQ-MC-3.10 once the year's allowance has been kept back, later net proceeds of the year go whole to the brokerage in their month`` () =
    // March's 10,044 uses the 5,000 allowance; June's vesting of 30,000 × 0.62 = 18,600 goes whole.
    let l = live (quiet () |> proceedsCase 5000.0 [ outstanding 30000.0 (LocalDate(2027, 6, 15)) ] |> household young) (m 2027 6)
    near 18600.0 (added l brokerage (m 2027 6))

[<Fact>]
let ``REQ-MC-3.10 a year's net proceeds below the allowance contribute nothing to the brokerage`` () =
    // Allowance 20,000 against 2027's only proceeds, 10,044.
    let l = live (quiet () |> proceedsCase 20000.0 [] |> household young) (m 2027 12)
    for month in monthsOf 2027 do
        near 0.0 (added l brokerage month)

[<Fact>]
let ``REQ-MC-3.10 each year keeps back a fresh allowance: an allowance a year did not use does not reduce the next year's`` () =
    // Allowance 12,000. 2027: 10,044 kept, 1,956 unused. 2028: March's 10,044 kept again (brokerage
    // nothing), June's vesting 18,600 has 1,956 of the allowance left to fill: 16,644 invested.
    let l = live (quiet () |> proceedsCase 12000.0 [ outstanding 30000.0 (LocalDate(2028, 6, 15)) ] |> household young) (m 2028 6)
    near 0.0 (added l brokerage (m 2028 3))
    near 16644.0 (added l brokerage (m 2028 6))

[<Fact>]
let ``REQ-MC-3.10 each year keeps back the configured allowance grown by the Life's consumer prices from the as-of date to January 1 of that year`` () =
    // Allowance 5,000 today, inflation 0.5% a month from the as-of month: 2028's is
    // 5,000 × 1.005¹³ = 5,334.9310046 (December 2026 to January 2028). March 2028's 10,044 less it:
    // 4,709.0689954 invested.
    let l = liveOn inflating (quiet () |> proceedsCase 5000.0 [] |> household young) (m 2028 3)
    near 4709.068995380897 (added l brokerage (m 2028 3))

[<Fact>]
let ``REQ-MC-3.10 the as-of year's allowance is the configured allowance discounted from the as-of date back to January 1 at the as-of inflation rate`` () =
    // As of December 2026 at the exemplar's as-of inflation of 2.7% a year; the Life's months start at
    // the as-of month, so January 2026 is 11 months before it: 10,000 / 1.027^(11/12) = 9,758.7402852.
    // A grant of 30,000 vesting 20 Dec 2026 nets 15,000 (take-home 0.5) and is the year's only
    // proceeds after the as-of date (no bonus): 15,000 − 9,758.7402852 = 5,241.2597148 invested.
    let c =
        quiet ()
        |> withEmployment (fun e ->
            { e with
                spendingAllowanceToday = 10000.0<usdToday>
                grants = Some { outstanding = [ outstanding 30000.0 (LocalDate(2026, 12, 20)) ]; annual = None } })
    let l = live (household young c) (m 2026 12)
    near 5241.259714757964 (added l brokerage (m 2026 12))

[<Fact>]
let ``REQ-MC-3.10 proceeds paid in the as-of year before the as-of date count against that year's allowance`` () =
    // As-of inflation 0 (so the as-of year's allowance is the configured 10,000). The bonus paid in
    // March 2026, before the as-of date, nets 18,000 × 0.5 = 9,000 of it; December's vesting of 30,000
    // nets 15,000, of which the 1,000 left is kept: 14,000 invested.
    let c =
        quiet ()
        |> withBonus 3
        |> withEmployment (fun e ->
            { e with
                spendingAllowanceToday = 10000.0<usdToday>
                grants = Some { outstanding = [ outstanding 30000.0 (LocalDate(2026, 12, 20)) ]; annual = None } })
        |> fun c -> { c with economy = { c.economy with inflationAtAsOf = 0.0 } }
    let l = live (household young c) (m 2026 12)
    near 14000.0 (added l brokerage (m 2026 12))

// =============================================================================
// New money
// =============================================================================

let slotsOf (l: Lived) (name: string) : HoldingSlot list =
    let a = accountIndex l name
    l.ctx.runTables.slots |> Array.filter (fun s -> s.account = a) |> List.ofArray

let classValue (l: Lived) (name: string) (c: AssetClass) (s: LS.LifeState) : float =
    slotsOf l name |> List.filter (fun x -> x.assetClass = c) |> List.sumBy (fun x -> float (LS.slotValue x.index s))

[<Fact>]
let ``REQ-MC-3.11 new money in an account buys its configured target mix: each asset class receives its target fraction of the amount`` () =
    // 250 a month to the spouse IRA, target 60% stocks / 40% bonds: stocks +150, bonds +100, cash 0.
    let c =
        quiet ()
        |> withAccount "Example Spouse IRA" (fun a ->
            { a with monthlyContribution = Some { amountToday = 250.0<usdToday>; indexation = FixedNominal } })
    let l = live (household young c) (m 2027 1)
    let before, after = stateBefore l (m 2027 1), stateAfter l (m 2027 1)
    let gain c = classValue l "Example Spouse IRA" c after - classValue l "Example Spouse IRA" c before
    near 150.0 (gain Stocks)
    near 100.0 (gain Bonds)
    near 0.0 (gain Cash)

[<Fact>]
let ``REQ-MC-3.11 with an account's holdings off its target mix, no holding's quantity falls in a working month`` () =
    // The spouse IRA holds 48,000 stocks and 32,000 bonds but its target is all bonds; the HSA holds
    // half cash but targets all stocks. With 250 a month to the IRA, the HSA's limit contribution, the
    // exemplar's lump contributions and a flat Future (prices fixed, so value is quantity), no holding
    // of any account is lower after any month than before it.
    let c =
        exemplarConfig.Value
        |> quietOf
        |> withAccount "Example Spouse IRA" (fun a ->
            { a with
                targetMix = { stocks = 0.0; bonds = 1.0; cash = 0.0 }
                monthlyContribution = Some { amountToday = 250.0<usdToday>; indexation = FixedNominal } })
        |> withAccount hsa (fun a ->
            { a with
                targetMix = { stocks = 1.0; bonds = 0.0; cash = 0.0 }
                hsaContribution = Some(LimitLessEmployer 1000.0<usdToday>) })
        |> withAccount "Example Roth IRA" (fun a -> { a with lumpContributions = [ { month = m 2027 1; amount = 7000.0<usd> } ] })
        |> withPlan (fun p -> { p with pretaxDeferralPercent = 0.08; rothDeferralPercent = 0.04 })
    let l = live (household young c) (m 2027 12)
    let mutable rises = 0
    for (w, _) in l.steps do
        let before, after = stateBefore l w.month, stateAfter l w.month
        for slot in l.ctx.runTables.slots do
            let b, a = float (LS.slotValue slot.index before), float (LS.slotValue slot.index after)
            isTrue $"slot {slot.index} fell in {Month.toString w.month}: {b} to {a}" (a >= b)
            if a > b then rises <- rises + 1
    // The months did buy: the spouse IRA's bonds rose in all 13 months at least.
    isTrue $"only {rises} rises" (rises >= 13)

[<Fact>]
let ``REQ-MC-3.11 new money in the brokerage buys exactly one holding per asset class, raising that holding's cost basis by the amount bought`` () =
    // 500 a month fixed to the brokerage, target 90/10: one stock holding gains 450 of value and of
    // basis, one bond holding 50; every other brokerage holding is unchanged.
    let c =
        quiet ()
        |> withAccount brokerage (fun a ->
            { a with monthlyContribution = Some { amountToday = 500.0<usdToday>; indexation = FixedNominal } })
    let l = live (household young c) (m 2027 1)
    let before, after = stateBefore l (m 2027 1), stateAfter l (m 2027 1)
    let changed =
        slotsOf l brokerage
        |> List.filter (fun s -> LS.slotValue s.index after <> LS.slotValue s.index before)
    let one (c: AssetClass) = changed |> List.filter (fun s -> s.assetClass = c)
    sameInt 1 (one Stocks).Length
    sameInt 1 (one Bonds).Length
    sameInt 2 changed.Length
    let gained (s: HoldingSlot) = float (LS.slotValue s.index after - LS.slotValue s.index before)
    let basisGained (s: HoldingSlot) = float (LS.slotBasis s.index after - LS.slotBasis s.index before)
    near 450.0 (gained (one Stocks).Head)
    near 450.0 (basisGained (one Stocks).Head)
    near 50.0 (gained (one Bonds).Head)
    near 50.0 (basisGained (one Bonds).Head)

// =============================================================================
// Wages
// =============================================================================

[<Fact>]
let ``REQ-MC-7.10 only contributions to the primary Person's own HSA reduce the primary Person's wages: contributions to an HSA the spouse holds do not`` () =
    // 500 a month, fixed nominal, to the HSA. Base salary 10,000 a month. 2027's wages after March:
    // 30,000 less the 1,500 paid into the primary Person's HSA, 28,500; with the HSA held by the
    // spouse, 30,000.
    let c =
        quiet ()
        |> withAccount hsa (fun a ->
            { a with monthlyContribution = Some { amountToday = 500.0<usdToday>; indexation = FixedNominal } })
    let spouseHolds =
        Exemplar.investmentAccounts
        |> List.map (fun a -> if a.accountName = hsa then { a with owners = [ Exemplar.spouseName ] } else a)
    let primarys = live (household young c) (m 2027 3)
    let spouses = live (householdWith spouseHolds Exemplar.asOf young c) (m 2027 3)
    near 1500.0 (added primarys hsa (m 2027 1) + added primarys hsa (m 2027 2) + added primarys hsa (m 2027 3))
    near 1500.0 (added spouses hsa (m 2027 1) + added spouses hsa (m 2027 2) + added spouses hsa (m 2027 3))
    near 28500.0 (float (LS.wagesSoFar (stateAfter primarys (m 2027 3))))
    near 30000.0 (float (LS.wagesSoFar (stateAfter spouses (m 2027 3))))

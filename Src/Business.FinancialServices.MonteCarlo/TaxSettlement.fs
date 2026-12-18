module Business.FinancialServices.MonteCarlo.TaxSettlement

open System
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.TaxYear
open Business.FinancialServices.MonteCarlo.LifeState
open Business.FinancialServices.MonteCarlo.InitialState
open Business.FinancialServices.MonteCarlo.PlanValues
open Business.FinancialServices.MonteCarlo.RothWithdrawal
open Business.FinancialServices.MonteCarlo.Funding

/// What a Retirement Life's taxes read that is fixed for the Life.
type Settings =
    { ctx: Context
      tables: FutureTables
      retirementDate: Month.Month
      taxIndex: TaxForYear.TaxRuleIndex
      stateRules: StateRules
      valueOf: RulesProjection.RulesValue }

/// A rules value for a year on the Future's path: the Future's tables where they settle it (the COLA from its table),
/// otherwise projected on the Future's inflation, which fails for what the Future cannot settle.
let private rulesValue (ctx: Context) (future: Future) (tables: FutureTables) : RulesProjection.RulesValue =
    let path =
        RulesProjection.IndexPath.create future.firstMonth (configuration ctx.household).economy.inflationAtAsOf future.inflation
    let colaRow = RulesData.rows ctx.rules |> Array.tryFindIndex (fun r -> RulesRow.rule r = ColaSeptToSept)
    fun year rowId ->
        let y = year - tables.firstYear
        match RulesData.indexOf rowId ctx.rules with
        | Ok i when y >= 0 && y < tables.rulesYears.Length ->
            let v = if Some i = colaRow then tables.colaByYear[y] else tables.rulesYears[y].values[i]
            if Double.IsNaN v then RulesProjection.valueOf ctx.settings ctx.rules path year rowId else Ok v
        | _ -> RulesProjection.valueOf ctx.settings ctx.rules path year rowId

let prepare (ctx: Context) (future: Future) (tables: FutureTables) (retirementDate: Month.Month) : Result<Settings, MonteCarloError> =
    let state = (configuration ctx.household).state
    result {
        let! taxIndex = TaxForYear.prepare state ctx.rules
        let! stateRules = StateTax.check state ctx.rules
        return
            { ctx = ctx
              tables = tables
              retirementDate = retirementDate
              taxIndex = taxIndex
              stateRules = stateRules
              valueOf = rulesValue ctx future tables }
    }

/// The tax year so far and what the Life carries between years. Arrays are by account index and are never written
/// in place: each change makes a new state.
type TaxState =
    { year: int
      income: TaxYearIncome
      // The primary Person's wages before the Retirement Date, in the Retirement Date's year only.
      retirementYearWages: float<usd> option
      // The household's benchmark premium in each month someone was on the marketplace, newest first.
      marketplaceBenchmark: float<usd> list
      creditAdvanced: float<usd>
      instalmentsPaid: float<usd>
      withdrawnByAccount: float<usd>[]
      priorDecember31: float<usd>[]
      carriedTax: CarriedTaxState
      carriedToJanuary: float<usd>
      medicareIncome: Map<int, float<usd>>
      rothConversions: Conversion list[]
      taxesPaid: float<usd>
      healthcare: float<usd> }

let private personsAge65ByYearEnd (ctx: Context) (year: int) : int =
    [ primary ctx.household; spouse ctx.household ]
    |> List.filter (fun p -> Ages.attainsAgeByYearEnd p.birthdate Medicare.eligibilityAge year)
    |> List.length

let private balances (ctx: Context) (s: LifeState) : float<usd>[] =
    Array.init ctx.runTables.accounts.Length (fun a -> accountBalance a s)

/// The tax state at the Retirement Date: the year's wages before it (as the Retirement Date's year counts them for
/// tax), the configured carryforward and suspended losses, and each account's prior December 31 balance as the Life
/// recorded it.
let start (ctx: Context) (retirementDate: Month.Month) (s: LifeState) : TaxState =
    let c = configuration ctx.household
    let year = Month.year retirementDate
    let wages = if accumulatorYear s = year then wagesSoFar s else 0.0<usd>
    let accountCount = ctx.runTables.accounts.Length
    { year = year
      income =
        { noIncome with
            wages = wages
            personsAge65ByYearEnd = personsAge65ByYearEnd ctx year }
      retirementYearWages = Some wages
      marketplaceBenchmark = []
      creditAdvanced = 0.0<usd>
      instalmentsPaid = 0.0<usd>
      withdrawnByAccount = Array.create accountCount 0.0<usd>
      priorDecember31 = Array.init accountCount (fun a -> priorDecember31Balance a s)
      carriedTax =
        { capitalLossCarryforward = c.carriedFromWorkingLife.capitalLossCarryforward
          suspendedPassiveLoss = c.carriedFromWorkingLife.suspendedRentalLosses }
      carriedToJanuary = 0.0<usd>
      medicareIncome = Map.empty
      rothConversions = Array.create accountCount []
      taxesPaid = 0.0<usd>
      healthcare = 0.0<usd> }

/// The monthly instalment of a plan's tax estimate: equal parts over the plan's months, from its first to December.
let instalment (estimate: float<usd>) (planStart: Month.Month) : float<usd> =
    estimate / float (13 - Month.monthOfYear planStart)

/// Adds a funded month's withdrawals and sales to the year: tax-deferred distributions, Roth earnings, non-qualified
/// HSA withdrawals, realised gains, and each account's withdrawals for its RMD.
let recordFunding (funded: FundedMonth) (t: TaxState) : TaxState =
    let hsaOrdinary = funded.hsaWithdrawals |> List.sumBy (fun (_, w) -> w.ordinaryIncome)
    let hsaBase = funded.hsaWithdrawals |> List.sumBy (fun (_, w) -> w.additionalTaxBase)
    let i = t.income
    // The order never takes a tax-deferred withdrawal that carries additional tax, so no early-distribution base
    // arises from one; only a Roth withdrawal's base could, and the order takes none either.
    { t with
        income =
            { i with
                taxDeferredDistributions = i.taxDeferredDistributions + funded.taxDeferredDistributions
                rothEarningsWithdrawn = i.rothEarningsWithdrawn + funded.rothEarningsWithdrawn
                hsaNonQualifiedWithdrawals = i.hsaNonQualifiedWithdrawals + hsaOrdinary
                hsaNonQualifiedBase = i.hsaNonQualifiedBase + hsaBase
                shortTermGains = i.shortTermGains + funded.shortTermGain
                longTermGains = i.longTermGains + funded.longTermGain
                earlyDistributionBase = i.earlyDistributionBase + funded.rothAdditionalTaxBase }
        withdrawnByAccount = Array.map2 (+) t.withdrawnByAccount funded.withdrawnByAccount
        rothConversions = funded.rothConversionsAfter }

/// Adds RMD top-up distributions (by account) to the year's income and to each account's withdrawals.
let recordDistributions (byAccount: (int * float<usd>) list) (t: TaxState) : TaxState =
    let withdrawn = Array.copy t.withdrawnByAccount
    for account, amount in byAccount do
        withdrawn[account] <- withdrawn[account] + amount
    { t with
        income =
            { t.income with
                taxDeferredDistributions = t.income.taxDeferredDistributions + List.sumBy snd byAccount }
        withdrawnByAccount = withdrawn }

/// Adds a Roth conversion to the year's ordinary income.
let recordConversion (converted: RothConversion.ConversionResult) (t: TaxState) : TaxState =
    { t with
        income = { t.income with rothConversions = t.income.rothConversions + converted.total }
        rothConversions = converted.rothConversionsAfter }

/// The year's tax on its income so far. lifeTax is what the Life pays: the whole tax less, in the Retirement Date's
/// year, the tax on the wages before it alone, taken as withheld.
type YearTax =
    { result: TaxYearResult
      wagesAloneTax: float<usd>
      lifeTax: float<usd>
      acaIncome: float<usd>
      medicareIncome: float<usd>
      credit: float<usd>
      creditDetail: AcaCredit.CreditForYear option }

let private taxHouseholdSize (ctx: Context) (year: int) : int =
    (configuration ctx.household).healthcare.acaTaxHouseholdByYear
    |> Map.tryFind year
    |> Option.defaultValue defaultTaxHouseholdSize

/// The year's whole tax and credit on the income recorded in the state: every month's income taxed together.
let yearTax (settings: Settings) (t: TaxState) : Result<YearTax, MonteCarloError> =
    let ctx = settings.ctx
    let rules = TaxForYear.rulesFor settings.taxIndex (WorkingLife.rulesYearOf settings.tables t.year)
    let taxed = TaxForYear.compute rules t.carriedTax t.income
    let wagesAlone =
        match t.retirementYearWages with
        | Some wages -> WagesAloneTax.compute rules t.income.personsAge65ByYearEnd wages
        | None -> 0.0<usd>
    let nonTaxableSocialSecurity = t.income.socialSecurityBenefits - taxed.taxableSocialSecurity
    let acaIncome = AcaCredit.householdIncome taxed.adjustedGrossIncome 0.0<usd> nonTaxableSocialSecurity
    let credit =
        match t.marketplaceBenchmark with
        | [] -> Ok None
        | benchmark ->
            AcaCredit.forYear
                ctx.rules
                settings.valueOf
                settings.stateRules
                (taxHouseholdSize ctx t.year)
                t.year
                acaIncome
                (List.rev benchmark)
            |> Result.map Some
    credit
    |> Result.map (fun credit ->
        { result = taxed
          wagesAloneTax = wagesAlone
          lifeTax = taxed.totalTax - wagesAlone
          acaIncome = acaIncome
          medicareIncome = Medicare.householdIncome taxed.adjustedGrossIncome 0.0<usd>
          credit = credit |> Option.map _.credit |> Option.defaultValue 0.0<usd>
          creditDetail = credit })

/// December's settlement. trueUp is the actual tax less the instalments paid, plus the credit advanced less the
/// actual credit: owed when positive, refunded to household cash when negative. carriedToJanuary is the further tax
/// and credit lost from the withdrawals that funded the true-up.
type Settlement =
    { actual: YearTax
      trueUp: float<usd>
      creditReconciliation: float<usd>
      funded: FundedMonth option
      after: YearTax
      carriedToJanuary: float<usd>
      bankrupt: bool
      closing: TaxState }

/// The next year's tax state: nothing yet earned, each account's balance now as its prior December 31 balance, and
/// what the closing year carries.
let private nextYear (ctx: Context) (closing: TaxState) (after: YearTax) (carriedToJanuary: float<usd>) (s: LifeState) : TaxState =
    let year = closing.year + 1
    let accountCount = ctx.runTables.accounts.Length
    { year = year
      income = { noIncome with personsAge65ByYearEnd = personsAge65ByYearEnd ctx year }
      retirementYearWages = None
      marketplaceBenchmark = []
      creditAdvanced = 0.0<usd>
      instalmentsPaid = 0.0<usd>
      withdrawnByAccount = Array.create accountCount 0.0<usd>
      priorDecember31 = balances ctx s
      carriedTax = after.result.carriedOut
      carriedToJanuary = carriedToJanuary
      medicareIncome = closing.medicareIncome |> Map.add closing.year after.medicareIncome
      rothConversions = closing.rothConversions
      taxesPaid = 0.0<usd>
      healthcare = 0.0<usd> }

/// Settles the year in December: the actual tax and credit on the year's income; a true-up owed is funded like any
/// outflow, by the age band's order within capRoom (the room left under the month's cap), and the tax and credit
/// change those withdrawals cause is carried to January; a refund goes to household cash. Returns the settlement
/// and the next year's tax state.
let december
    (settings: Settings)
    (capRoom: float<usd> option)
    (t: TaxState)
    (s: LifeState)
    : Result<Settlement * TaxState, MonteCarloError> =
    let month = Month.create t.year 12
    result {
        let! actual = yearTax settings t
        let reconciliation = AcaCredit.reconciliation t.creditAdvanced actual.credit
        let trueUp = actual.lifeTax - t.instalmentsPaid + reconciliation
        let! funded =
            if trueUp > 0.0<usd> then
                Funding.fundMonth
                    settings.ctx
                    settings.tables
                    { month = month
                      retirementDate = settings.retirementDate
                      outflows = trueUp
                      outOfPocket = 0.0<usd>
                      premiums = []
                      plan = { nothingPlanned with capRoom = capRoom }
                      rothConversions = t.rothConversions }
                    s
                |> Result.map Some
            else
                setHouseholdCash (householdCash s - trueUp) s
                Ok None
        let closing =
            match funded with
            | Some f -> recordFunding f t
            | None -> t
        let closing = { closing with taxesPaid = closing.taxesPaid + trueUp }
        let! after = if funded.IsSome then yearTax settings closing else Ok actual
        let carried = (after.lifeTax - actual.lifeTax) + (actual.credit - after.credit)
        let settlement =
            { actual = actual
              trueUp = trueUp
              creditReconciliation = reconciliation
              funded = funded
              after = after
              carriedToJanuary = carried
              bankrupt = funded |> Option.exists _.bankrupt
              closing = closing }
        return settlement, nextYear settings.ctx closing after carried s
    }

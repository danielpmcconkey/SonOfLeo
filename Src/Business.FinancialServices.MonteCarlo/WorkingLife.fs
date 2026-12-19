module Business.FinancialServices.MonteCarlo.WorkingLife

open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.RunTables
open Business.FinancialServices.MonteCarlo.LifeState
open Business.FinancialServices.MonteCarlo.InitialState

// What one working month did, for the caller to inspect; the state holds the result.
type WorkingMonth =
    { month: Month.Month
      salary: float<usd>
      bonus: float<usd>
      deferrals: Deferrals.DeferralMonth
      hsaEmployee: float<usd>
      hsaEmployer: float<usd>
      otherContributions: float<usd>
      vested: float<usd>
      granted: float<usd>
      bonusProceeds: Proceeds.NetProceeds
      vestingProceeds: Proceeds.NetProceeds
      employerContributionPaid: float<usd>
      employerContributionEarned: float<usd>
      lumpSum: float<usd>
      lumpSumSale: BrokerageSale.Sale option
      lumpSumFromEarnings: float<usd> }

/// The Life's consumer-price growth from the as-of month's start to the month's start.
let inflationAt (tables: FutureTables) (month: Month.Month) : float<usd/usdToday> =
    tables.cumulativeInflation[Month.monthsFrom tables.firstMonth month] * 1.0<usd/usdToday>

/// The Life's consumer-price growth from the as-of month's start through the month's end, the month's own inflation
/// included: what a price-indexed amount charged or received in the month is grown by.
let inflationThrough (tables: FutureTables) (month: Month.Month) : float<usd/usdToday> =
    tables.cumulativeInflation[Month.monthsFrom tables.firstMonth month + 1] * 1.0<usd/usdToday>

let rulesYearOf (tables: FutureTables) (year: int) : RulesYear = tables.rulesYears[year - tables.firstYear]

/// Buys the account's target mix with new money: in the brokerage a holding per asset class at cost, its shares
/// long-term twelve months on.
let deposit (ctx: Context) (month: Month.Month) (account: int) (amount: float<usd>) (s: LifeState) : unit =
    if amount > 0.0<usd> && account >= 0 then
        let mix = ctx.targetMix[account]
        for c in AssetClass.all do
            let part = amount * mixWeight mix c
            if part > 0.0<usd> then
                let slot = positionSlot ctx account c
                setSlotValue slot (slotValue slot s + part) s
                if hasLots slot s then
                    setSlotBasis slot (slotBasis slot s + part) s
                    addShares slot (month |> Month.addMonths 12) part s

let private addBasis (ctx: Context) (account: int) (amount: float<usd>) (s: LifeState) =
    match ctx.runTables.accounts[account].kind with
    | RothIra
    | RothEmployerPlan -> setContributionBasis account (contributionBasis account s + amount) s
    | _ -> ()

/// Step 1 before the Retirement Date: every holding grows by its class's return; in the brokerage the income yield
/// (a cash holding's whole positive return) is reinvested, adding to basis as shares bought in the month. Household
/// cash earns the cash return.
let grow (future: Future) (month: Month.Month) (s: LifeState) : unit =
    let i = Month.monthsFrom future.firstMonth month
    mergeLotsThrough month s
    for slot in 0 .. s.layout.slotCount - 1 do
        let v = slotValue slot s
        if v <> 0.0<usd> then
            let c = s.layout.slotClass[slot]
            let r =
                match c with
                | Stocks -> future.stockTotal[i]
                | Bonds -> future.bondTotal[i]
                | Cash -> future.cash[i]
            let grown = v * (1.0 + r)
            setSlotValue slot grown s
            if hasLots slot s then
                let income =
                    match c with
                    | Stocks -> v * future.stockYield
                    | Bonds -> v * future.bondYield
                    | Cash -> v * max 0.0 r
                let income = max 0.0<usd> (min income grown)
                setSlotBasis slot (slotBasis slot s + income) s
                addShares slot (month |> Month.addMonths 12) income s
    setHouseholdCash (householdCash s * (1.0 + future.cash[i])) s

/// Consumer prices at January 1 of the year relative to the as-of month's start: the Life's cumulative inflation, or
/// for a January before the as-of month the as-of rate discounted back.
let pricesAtJanuary (ctx: Context) (tables: FutureTables) (year: int) : float<usd/usdToday> =
    let k = Month.monthsFrom tables.firstMonth (Month.january year)
    if k >= 0 then inflationAt tables (Month.january year) else pricesBeforeAsOf ctx -k

let private wageGrowthToJanuary (ctx: Context) (tables: FutureTables) (year: int) : float<usd/usdToday> =
    let k = Month.monthsFrom tables.firstMonth (Month.january year)
    pricesAtJanuary ctx tables year * DeterministicMath.pow (1.0 + ctx.settings.realWageDifferential) (float k / 12.0)

/// The primary Person's Social Security earnings for a working year at the configured level.
let earningsForYear (ctx: Context) (tables: FutureTables) (year: int) : Result<float<usd>, MonteCarloError> =
    let wageBase = (rulesYearOf tables year).values[ctx.wageBaseRow]
    if System.Double.IsNaN wageBase then
        Error(WorkingLifeRulesValueUnsettled(EarningsRecord.wageBaseRow, year))
    else
        let level =
            match (configuration ctx.household).socialSecurity.primaryFutureEarnings with
            | WageBase -> EarningsRecord.WageBase
            | AmountToday amount -> EarningsRecord.TodayAmount amount
        Ok(EarningsRecord.configuredLevel level (wageGrowthToJanuary ctx tables year) (wageBase * 1.0<usd>))

let private allowanceForYear (ctx: Context) (tables: FutureTables) (year: int) : float<usd> =
    Proceeds.allowanceForYear (configuration ctx.household).employment.spendingAllowanceToday (pricesAtJanuary ctx tables year)

/// The index of a year's HSA employer amount: to January 1 of the year, or to the as-of date in the as-of year.
let private hsaEmployerIndex (ctx: Context) (tables: FutureTables) (year: int) : float<usd/usdToday> =
    if year <= Month.year tables.firstMonth then 1.0<usd/usdToday> else pricesAtJanuary ctx tables year

// December's close: the annual employer contribution earned by working in December, the year's earnings, its wages
// as next year's prior-year wages, each account's December 31 balance, and fresh accumulators.
let private closeYear (ctx: Context) (tables: FutureTables) (year: int) (s: LifeState) : Result<float<usd>, MonteCarloError> =
    let e = (configuration ctx.household).employment
    let earned =
        match e.employerPlan.annualEmployerContribution with
        | Some a ->
            let amount =
                AnnualEmployerContribution.forYear
                    a
                    (primary ctx.household).birthdate
                    e.serviceStart
                    (Schedules.baseSalaryForYear e.baseSalary year)
                    year
            setEmployerContributionOwed amount (AnnualEmployerContribution.paidMonth a year) s
            amount
        | None -> 0.0<usd>
    earningsForYear ctx tables year
    |> Result.map (fun earnings ->
        setEarnings year earnings s
        setPriorYearWages (grossWagesSoFar s) s
        recordDecember31Balances s
        resetAccumulators (year + 1) s
        earned)

/// One month before the Retirement Date, in the order of the monthly step: growth; salary deferrals and match, other
/// contributions, the bonus, grants vesting and made, the proceeds after the allowance, the annual employer
/// contribution in its paid month; Portfolio Lump Sums sold from the brokerage, least gain first, any shortfall
/// paid from earnings; in December, the year's close.
let step (ctx: Context) (future: Future) (tables: FutureTables) (month: Month.Month) (s: LifeState) : Result<WorkingMonth, MonteCarloError> =
    let c = configuration ctx.household
    let e = c.employment
    let year = Month.year month
    let ri = RunTables.monthIndex ctx.runTables month
    let rulesYear = rulesYearOf tables year
    // A price-indexed monthly contribution is grown, like every price-indexed monthly amount, by the Life's inflation
    // from the as-of date through the month.
    let inflation = inflationThrough tables month
    let hsaIndex = hsaEmployerIndex ctx tables year
    grow future month s
    let salary = ctx.runTables.baseSalary[ri]
    let bonus = ctx.runTables.bonus[ri]
    let noHsa: Deferrals.HsaMonth = { employee = 0.0<usd>; employer = 0.0<usd> }
    result {
        let! limits = Deferrals.limitsFor ctx.limitRows ctx.rules (primary ctx.household).birthdate rulesYear
        let! hsaParts =
            ctx.contributions
            |> List.map (fun a ->
                match a.configuration.hsaContribution with
                | Some(LimitLessEmployer employer) -> hsaForMonth ctx rulesYear a.holder employer hsaIndex
                | None -> Ok noHsa)
            |> sequenceResults
        return limits, hsaParts
    }
    |> Result.bind (fun (limits, hsaParts) ->
        let d = Deferrals.forMonth ctx.election limits (priorYearWages s) (employeeContributions s) salary bonus
        deposit ctx month ctx.planAccount (d.salaryPretax + d.bonusPretax + d.employerMatch) s
        match ctx.rothPlanAccount with
        | Some roth ->
            deposit ctx month roth (d.salaryRoth + d.bonusRoth) s
            addBasis ctx roth (d.salaryRoth + d.bonusRoth) s
        | None -> ()
        addBaseSalaryPaid salary s
        addBonusPaid bonus s
        addPretaxDeferrals (d.salaryPretax + d.bonusPretax) s
        addRothDeferrals (d.salaryRoth + d.bonusRoth) s
        setEmployeeContributions d.contributedThisYear s
        let mutable hsaEmployee = 0.0<usd>
        let mutable primarysHsaEmployee = 0.0<usd>
        let mutable hsaEmployer = 0.0<usd>
        let mutable other = 0.0<usd>
        for a, limitLess in List.zip ctx.contributions hsaParts do
            let monthly =
                match a.configuration.monthlyContribution with
                | Some m when m.indexation = ConsumerPrices -> m.amountToday * inflation
                | Some m -> m.amountToday * 1.0<usd/usdToday>
                | None -> 0.0<usd>
            let lumps = a.configuration.lumpContributions |> List.filter (fun l -> l.month = month) |> List.sumBy _.amount
            let own = monthly + lumps + limitLess.employee
            deposit ctx month a.account (own + limitLess.employer) s
            addBasis ctx a.account own s
            if ctx.runTables.accounts[a.account].kind = Hsa then
                hsaEmployee <- hsaEmployee + own
                hsaEmployer <- hsaEmployer + limitLess.employer
                if isPrimarysHsa ctx a then
                    primarysHsaEmployee <- primarysHsaEmployee + own
            else
                other <- other + own
        addHsaEmployeeContributions primarysHsaEmployee s
        let indexNow = Grants.indexAtStart tables month
        let mutable vested = 0.0<usd>
        let mutable granted = 0.0<usd>
        for g in 0 .. ctx.grants.Length - 1 do
            let slot = ctx.grants[g]
            let value = grantValue g s
            if slot.vestMonth = month && value > 0.0<usd> then
                match Grants.vest true value (grantReferenceIndex g s) indexNow with
                | Grants.Vested v -> vested <- vested + v
                | Grants.Forfeited -> ()
                setGrantValue g 0.0<usd> s
            if slot.grantMonth = Some month then
                setGrantValue g slot.grantValue s
                setGrantReferenceIndex g indexNow s
                granted <- granted + slot.grantValue
        addVestingPaid vested s
        let allowanceLeft = allowanceForYear ctx tables year - allowanceKept s
        let bonusProceeds = Proceeds.netAfterAllowance e.takeHomeRate allowanceLeft bonus (d.bonusPretax + d.bonusRoth)
        let vestingProceeds = Proceeds.netAfterAllowance e.takeHomeRate bonusProceeds.allowanceLeft vested 0.0<usd>
        addNetProceeds (bonusProceeds.net + vestingProceeds.net) s
        addAllowanceKept (bonusProceeds.keptBack + vestingProceeds.keptBack) s
        ctx.layout.brokerage
        |> Option.iter (fun b -> deposit ctx month b (bonusProceeds.invested + vestingProceeds.invested) s)
        let owed = employerContributionOwed s
        let paid =
            if owed > 0.0<usd> && employerContributionPaidMonth s = month then
                deposit ctx month ctx.planAccount owed s
                setEmployerContributionOwed 0.0<usd> (Month.Month 0) s
                owed
            else
                0.0<usd>
        let lumpSum = ctx.runTables.lumpSumsPortfolioToday[ri] * inflationThrough tables month
        let sale =
            if lumpSum > 0.0<usd> then
                Some(BrokerageSale.sellFromState month None lumpSum s)
            else
                None
        let hsaEmployee, hsaEmployer, other, vested, granted = hsaEmployee, hsaEmployer, other, vested, granted
        let earned = if Month.monthOfYear month = 12 then closeYear ctx tables year s else Ok 0.0<usd>
        earned
        |> Result.map (fun earned ->
            { month = month
              salary = salary
              bonus = bonus
              deferrals = d
              hsaEmployee = hsaEmployee
              hsaEmployer = hsaEmployer
              otherContributions = other
              vested = vested
              granted = granted
              bonusProceeds = bonusProceeds
              vestingProceeds = vestingProceeds
              employerContributionPaid = paid
              employerContributionEarned = earned
              lumpSum = lumpSum
              lumpSumSale = sale
              lumpSumFromEarnings = sale |> Option.map _.unmet |> Option.defaultValue 0.0<usd> }))

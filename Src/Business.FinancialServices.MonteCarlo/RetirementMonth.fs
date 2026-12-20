module Business.FinancialServices.MonteCarlo.RetirementMonth

open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.RunTables
open Business.FinancialServices.MonteCarlo.LifeState
open Business.FinancialServices.MonteCarlo.InitialState
open Business.FinancialServices.MonteCarlo.PlanValues
open Business.FinancialServices.MonteCarlo.Funding
open Business.FinancialServices.MonteCarlo.TaxSettlement

type SocialSecurityPaid =
    | Payable
    | Scheduled

type SocialSecurityMonth = { scheduled: float<usd>; paid: float<usd> }

/// One Person's healthcare in a month from the Retirement Date: the marketplace benchmark premium rated by their age
/// on the month's first day until Medicare begins; from it Part B and D with surcharges and supplemental coverage;
/// and a twelfth of the yearly out-of-pocket amount.
type PersonHealthcare =
    { marketplace: float<usd>
      medicare: Medicare.MonthlyPremiums option
      outOfPocket: float<usd> }

/// Values by month from `first` for `count` months, each kept from its first computation. Belongs to one Life (or one
/// of its plans), never shared between Lives.
[<Sealed>]
type MonthMemo<'T>(first: Month.Month, count: int) =
    let values: 'T[] = Array.zeroCreate (max 0 count)
    let filled: bool[] = Array.zeroCreate (max 0 count)
    /// The month's position, or −1 outside the months kept.
    member _.Position(month: Month.Month) : int =
        let k = Month.monthsFrom first month
        if k >= 0 && k < count then k else -1
    member _.Has(position: int) : bool = position >= 0 && filled[position]
    member _.Value(position: int) : 'T = values[position]
    member _.Keep(position: int, value: 'T) =
        if position >= 0 then
            values[position] <- value
            filled[position] <- true

/// A Life's Social Security payments by month, both Persons', for the rules values it was made with: the Life's own
/// months and its plans' projections read the same rules values (a plan overlays the Future and its tables only), so
/// each month's payments are computed once in the Life, each Person's PIA kept by year as its increases are applied.
[<Sealed>]
type SocialSecurityMemo
    (
        rules: RulesData,
        valueOf: RulesProjection.RulesValue,
        primary: SocialSecurity.Entitlement,
        spouse: SocialSecurity.Entitlement,
        first: Month.Month,
        count: int
    ) =
    let months = MonthMemo<struct (SocialSecurityMonth * SocialSecurityMonth)>(first, count)
    let primaryPia = SocialSecurity.PiaChain(rules, valueOf, primary.eligibilityYear, primary.piaAtEligibility)
    let spousePia = SocialSecurity.PiaChain(rules, valueOf, spouse.eligibilityYear, spouse.piaAtEligibility)
    let firstYear = Month.year first
    let years = max 0 (Month.year (first |> Month.addMonths (count - 1)) - firstYear + 1)
    let payable: float[] = Array.zeroCreate years
    let payableKept: bool[] = Array.zeroCreate years
    /// Whether the memo holds payments under these rules values.
    member _.Serves(rulesValues: RulesProjection.RulesValue) : bool = obj.ReferenceEquals(valueOf, rulesValues)
    member _.Months = months
    member _.PrimaryPia = primaryPia
    member _.SpousePia = spousePia
    /// The Trustees' payable fraction for the year (RulesProjection.payableFraction), kept by year.
    member _.PayableFraction(rules: RulesData, year: int) : float =
        let k = year - firstYear
        if k < 0 || k >= years then
            RulesProjection.payableFraction rules year
        elif payableKept[k] then
            payable[k]
        else
            let fraction = RulesProjection.payableFraction rules year
            payable[k] <- fraction
            payableKept[k] <- true
            fraction

/// What a Retirement Life's months read that is fixed for the Life: its Future, its Retirement Date, which Social
/// Security it is paid (payable in the test, scheduled in that sensitivity), whether the spouse's income is counted
/// (only in that sensitivity), and each Person's Social Security entitlement. socialSecurityMemo keeps the Life's
/// Social Security payments as they are computed and floorMemo its Floor's lines by month; healthcareMemo, only in a plan's projection, keeps each projected
/// month's healthcare, which no plan value changes (the projection settles no year, so the Medicare income look-back
/// it reads stays as at the plan's start).
type Retirement =
    { settings: Settings
      future: Future
      socialSecurityPaid: SocialSecurityPaid
      spouseIncomeCounted: bool
      primaryEntitlement: SocialSecurity.Entitlement
      spouseEntitlement: SocialSecurity.Entitlement
      // Each Person's earnings record as it stands at the Retirement Date, nothing earned after it.
      primaryEarnings: Map<int, float<usd>>
      spouseEarnings: Map<int, float<usd>>
      depreciationRecoveryMonths: int
      socialSecurityMemo: SocialSecurityMemo
      floorMemo: MonthMemo<Schedules.FloorMonth>
      healthcareMemo: MonthMemo<struct (PersonHealthcare * PersonHealthcare)> option }

let private ctxOf (r: Retirement) = r.settings.ctx
let private tablesOf (r: Retirement) = r.settings.tables

/// The primary Person's earnings record at the Retirement Date: the configured years before the as-of year, each
/// working year the Projection Life closed, and the Retirement Date's year at its wages before the date (as tax counts
/// them, with pre-tax plan deferrals added back, REQ-MC-3.19) capped at that year's wage base; nothing after.
let primaryEarningsRecord
    (ctx: Context)
    (valueOf: RulesProjection.RulesValue)
    (retirementDate: Month.Month)
    (s: LifeState)
    : Result<Map<int, float<usd>>, MonteCarloError> =
    let configured = (configuration ctx.household).socialSecurity.primary.earningsRecord
    let asOfYear = Month.year (firstMonth ctx.household)
    let retirementYear = Month.year retirementDate
    let wages = if accumulatorYear s = retirementYear then socialSecurityWagesSoFar s else 0.0<usd>
    result {
        do! EarningsRecord.confirmConfiguredYears asOfYear configured
        let! wageBase = valueOf retirementYear EarningsRecord.wageBaseRow
        let working =
            [ asOfYear .. retirementYear - 1 ]
            |> List.fold (fun (record: Map<int, float<usd>>) year -> record |> Map.add year (earnings year s)) configured
        return working |> Map.add retirementYear (EarningsRecord.retirementYearEarnings wages (wageBase * 1.0<usd>))
    }

let private claimingAge (age: HouseholdConfig.ClaimingAge) : SocialSecurity.ClaimingAge =
    { years = age.years; months = age.months }

let prepare
    (ctx: Context)
    (future: Future)
    (tables: FutureTables)
    (retirementDate: Month.Month)
    (socialSecurityPaid: SocialSecurityPaid)
    (spouseIncomeCounted: bool)
    (s: LifeState)
    : Result<Retirement, MonteCarloError> =
    let ss = (configuration ctx.household).socialSecurity
    result {
        let! settings = TaxSettlement.prepare ctx future tables retirementDate
        let! record = primaryEarningsRecord ctx settings.valueOf retirementDate s
        // A Person whose indexing year is after the Horizon's is paid nothing in the Life; the Life's Future, which
        // ends at the Horizon, cannot settle that year's wage index.
        let lastYear = Month.year ctx.runTables.lastMonth
        let! primaryEntitlement =
            SocialSecurity.entitlementThrough
                lastYear
                ctx.rules
                settings.valueOf
                (claimingAge ss.primary.claimingAge)
                record
                (primary ctx.household).birthdate
        let! spouseEntitlement =
            SocialSecurity.entitlementThrough
                lastYear
                ctx.rules
                settings.valueOf
                (claimingAge ss.spouse.claimingAge)
                ss.spouse.earningsRecord
                (spouse ctx.household).birthdate
        let! recoveryYears = RulesProjection.lastSetValue TaxForYear.TaxRowIds.depreciationRecoveryYears ctx.rules
        let lifeMonths = Month.monthsFrom retirementDate ctx.runTables.lastMonth + 1
        return
            { settings = settings
              future = future
              socialSecurityPaid = socialSecurityPaid
              spouseIncomeCounted = spouseIncomeCounted
              primaryEntitlement = primaryEntitlement
              spouseEntitlement = spouseEntitlement
              primaryEarnings = record
              spouseEarnings = ss.spouse.earningsRecord
              depreciationRecoveryMonths = Depreciation.recoveryMonths recoveryYears
              socialSecurityMemo =
                SocialSecurityMemo(
                    ctx.rules,
                    settings.valueOf,
                    primaryEntitlement,
                    spouseEntitlement,
                    retirementDate,
                    lifeMonths
                )
              floorMemo = MonthMemo(retirementDate, lifeMonths)
              healthcareMemo = None }
    }

// ---------------------------------------------------------------------------------------------------------------------
// Growth
// ---------------------------------------------------------------------------------------------------------------------

/// The income growth paid to household cash: the brokerage's yields (stock income as qualified dividends, bond income
/// and a cash holding's return as interest) and household cash's own return.
type Growth =
    { qualifiedDividends: float<usd>
      interest: float<usd> }

/// Step 1 from the Retirement Date: every holding grows by its class's total return. In the brokerage each class's
/// income yield (a cash holding's whole positive return) is paid to household cash and only the price return stays in
/// the holding, its basis unchanged. Household cash earns the cash return, recorded as the month's interest even when
/// negative, so the year's interest is the net of its months. Returns inside tax-advantaged accounts are untaxed.
let grow (future: Future) (month: Month.Month) (s: LifeState) : Growth =
    let i = Month.monthsFrom future.firstMonth month
    mergeLotsThrough month s
    let mutable dividends = 0.0<usd>
    let mutable interest = 0.0<usd>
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
            if hasLots slot s then
                let income =
                    match c with
                    | Stocks -> v * future.stockYield
                    | Bonds -> v * future.bondYield
                    | Cash -> v * max 0.0 r
                let income = max 0.0<usd> (min income grown)
                setSlotValue slot (grown - income) s
                if c = Stocks then dividends <- dividends + income else interest <- interest + income
            else
                setSlotValue slot grown s
    let cash = householdCash s
    let cashReturn = cash * future.cash[i]
    setHouseholdCash (cash + cashReturn + dividends + interest) s
    { qualifiedDividends = dividends
      interest = interest + cashReturn }

/// Adds the month's growth income to the year's.
let recordGrowth (g: Growth) (t: TaxState) : TaxState =
    { t with
        income =
            { t.income with
                qualifiedDividends = t.income.qualifiedDividends + g.qualifiedDividends
                interest = t.income.interest + g.interest } }

let growStep (r: Retirement) (month: Month.Month) (t: TaxState) (s: LifeState) : Growth * TaxState =
    let g = grow r.future month s
    g, recordGrowth g t

// ---------------------------------------------------------------------------------------------------------------------
// The annual employer contribution still owed
// ---------------------------------------------------------------------------------------------------------------------

/// The annual employer contribution earned by working in December of the year before the Retirement Date's, paid into
/// the employer plan in its configured month of the next year, after the Retirement Date.
let payEmployerContribution (ctx: Context) (month: Month.Month) (s: LifeState) : float<usd> =
    let owed = employerContributionOwed s
    if owed > 0.0<usd> && employerContributionPaidMonth s = month then
        WorkingLife.deposit ctx month ctx.planAccount owed s
        setEmployerContributionOwed 0.0<usd> (Month.Month 0) s
        owed
    else
        0.0<usd>

// ---------------------------------------------------------------------------------------------------------------------
// Income
// ---------------------------------------------------------------------------------------------------------------------

type MonthIncome =
    { rent: float<usd>
      primarySocialSecurity: SocialSecurityMonth
      spouseSocialSecurity: SocialSecurityMonth
      spouseIncome: float<usd> }

// With `chains` (the memo serves the rules values read), each PIA is read from the Persons' PiaChains.
let private socialSecurityFor
    (r: Retirement)
    (chains: (SocialSecurity.PiaChain * SocialSecurity.PiaChain) option)
    (person: SocialSecurity.Entitlement)
    (worker: SocialSecurity.Entitlement)
    (month: Month.Month)
    : Result<SocialSecurityMonth, MonteCarloError> =
    let rules = (ctxOf r).rules
    match chains with
    | Some(personPia, workerPia) -> SocialSecurity.scheduledBenefitFrom rules personPia workerPia person worker month
    | None -> SocialSecurity.scheduledBenefit rules r.settings.valueOf person worker month
    |> Result.map (fun scheduled ->
        { scheduled = scheduled
          paid =
            match r.socialSecurityPaid with
            | Payable -> scheduled * r.socialSecurityMemo.PayableFraction(rules, Month.year month)
            | Scheduled -> scheduled })

// Both Persons' payments in the month, from the Life's memo when it serves the rules values read.
let private socialSecurityBoth (r: Retirement) (month: Month.Month) =
    let memo = r.socialSecurityMemo
    let serves = memo.Serves r.settings.valueOf
    let compute () =
        let primaryChains = if serves then Some(memo.PrimaryPia, memo.SpousePia) else None
        let spouseChains = if serves then Some(memo.SpousePia, memo.PrimaryPia) else None
        match socialSecurityFor r primaryChains r.primaryEntitlement r.spouseEntitlement month with
        | Error e -> Error e
        | Ok primarySs ->
            match socialSecurityFor r spouseChains r.spouseEntitlement r.primaryEntitlement month with
            | Error e -> Error e
            | Ok spouseSs -> Ok(struct (primarySs, spouseSs))
    if serves then
        let months = memo.Months
        let k = months.Position month
        if months.Has k then
            Ok(months.Value k)
        else
            let both = compute ()
            match both with
            | Ok pair -> months.Keep(k, pair)
            | Error _ -> ()
            both
    else
        compute ()

/// The spouse's income in the month, in the sensitivity that counts it.
let spouseIncomeFor (r: Retirement) (month: Month.Month) : float<usd> =
    if r.spouseIncomeCounted then
        let t = (ctxOf r).runTables
        let i = monthIndex t month
        t.spouseIncomeToday[i] * WorkingLife.inflationThrough (tablesOf r) month + t.spouseIncomeNominal[i]
    else
        0.0<usd>

/// Step 3: rent, each Person's Social Security and, in its sensitivity, the spouse's income, all to household cash.
let income (r: Retirement) (month: Month.Month) (s: LifeState) : Result<MonthIncome, MonteCarloError> =
    let rent = rentFor (ctxOf r).runTables r.settings.retirementDate month
    result {
        let! struct (primarySs, spouseSs) = socialSecurityBoth r month
        let spouseIncome = spouseIncomeFor r month
        setHouseholdCash (householdCash s + rent + primarySs.paid + spouseSs.paid + spouseIncome) s
        return
            { rent = rent
              primarySocialSecurity = primarySs
              spouseSocialSecurity = spouseSs
              spouseIncome = spouseIncome }
    }

// ---------------------------------------------------------------------------------------------------------------------
// Required outflows
// ---------------------------------------------------------------------------------------------------------------------

/// The Floor charged in the month: price-indexed lines inflated by the Life's inflation from the as-of date, fixed
/// nominal lines and Loan payments as they stand. rentalExpenses is the rental's tagged lines other than its Loan's
/// payments; rentalLoanInterest the interest part of those payments.
type FloorCharge =
    { total: float<usd>
      rentalExpenses: float<usd>
      rentalLoanInterest: float<usd> }

// The Floor charged in the month from its lines (RunTables.floorFor) at the price level given.
let private floorChargeOf
    (ctx: Context)
    (f: Schedules.FloorMonth)
    (retirementDate: Month.Month)
    (month: Month.Month)
    (inflation: float<usd/usdToday>)
    : FloorCharge =
    let t = ctx.runTables
    let rentalLoan, rentalInterest =
        if month < retirementDate then
            0.0<usd>, 0.0<usd>
        else
            let i = monthIndex t month
            t.loanPaymentRental[i], t.loanInterestRental[i]
    { total = (f.priceIndexedToday + f.priceIndexedRentalToday) * inflation + f.fixedNominal + f.fixedNominalRental
      rentalExpenses = f.priceIndexedRentalToday * inflation + f.fixedNominalRental - rentalLoan
      rentalLoanInterest = rentalInterest }

/// The Floor charged in the month with its price-indexed lines at the price level given.
let floorChargeAt (ctx: Context) (retirementDate: Month.Month) (month: Month.Month) (inflation: float<usd/usdToday>) : FloorCharge =
    floorChargeOf ctx (floorFor ctx.runTables retirementDate month) retirementDate month inflation

let floorCharge (ctx: Context) (tables: FutureTables) (retirementDate: Month.Month) (month: Month.Month) : FloorCharge =
    floorChargeAt ctx retirementDate month (WorkingLife.inflationThrough tables month)

/// Every Lump Sum of the month from the Retirement Date, whatever its configured funding, inflated from the as-of date.
let lumpSumsFor (ctx: Context) (tables: FutureTables) (retirementDate: Month.Month) (month: Month.Month) : float<usd> =
    if month < retirementDate then
        0.0<usd>
    else
        let t = ctx.runTables
        let i = monthIndex t month
        (t.lumpSumsPortfolioToday[i] + t.lumpSumsEarningsToday[i]) * WorkingLife.inflationThrough tables month

/// The growth of a healthcare amount in today's dollars to the month: the Life's inflation from the as-of date through
/// the month times the medical trend over the months from the as-of month to it.
let medicalGrowthAt (ctx: Context) (tables: FutureTables) (month: Month.Month) : float<usd/usdToday> =
    let k = Month.monthsFrom tables.firstMonth month
    Marketplace.medicalGrowth (float (WorkingLife.inflationThrough tables month)) ctx.settings.medicalTrend k

/// The household's Medicare income for a tax year: the configured base salary plus bonus for a year wholly before the
/// Retirement Date's, and the income the Life recorded at each December from it.
let medicareIncomeOf (ctx: Context) (retirementDate: Month.Month) (t: TaxState) (taxYear: int) : float<usd> =
    let e = (configuration ctx.household).employment
    let salaryPlusBonus (year: int) =
        Schedules.baseSalaryForYear e.baseSalary year
        + (e.bonus |> Option.map (fun b -> Schedules.bonusForYear e.baseSalary b year) |> Option.defaultValue 0.0<usd>)
    Medicare.incomeOfTaxYear
        (Month.year retirementDate)
        salaryPlusBonus
        (fun year -> t.medicareIncome |> Map.tryFind year |> Option.defaultValue 0.0<usd>)
        taxYear

/// One Person's healthcare as it stands in `month` (coverage, age rating and Medicare's rules year), with healthcare
/// amounts grown by `growth`.
let personHealthcareAt
    (ctx: Context)
    (valueOf: RulesProjection.RulesValue)
    (retirementDate: Month.Month)
    (t: TaxState)
    (birthdate: NodaTime.LocalDate)
    (month: Month.Month)
    (growth: float<usd/usdToday>)
    : Result<PersonHealthcare, MonteCarloError> =
    let h = (configuration ctx.household).healthcare
    let age = Ages.ageInMonths birthdate month / 12
    result {
        if month < retirementDate then
            return
                { marketplace = 0.0<usd>
                  medicare = None
                  outOfPocket = 0.0<usd> }
        else
        let! marketplace =
            if Marketplace.isCovered retirementDate month birthdate then
                Marketplace.premiumForMonth (RulesData.tables ctx.rules).ageCurve h.benchmarkPremiumAge21Today growth age
            else
                Ok 0.0<usd>
        let! medicare =
            if Medicare.isCovered birthdate month then
                Medicare.premiumsForMonth
                    ctx.rules
                    valueOf
                    h.supplementalPerPersonMonthlyToday
                    growth
                    (medicareIncomeOf ctx retirementDate t)
                    month
                |> Result.map Some
            else
                Ok None
        return
            { marketplace = marketplace
              medicare = medicare
              outOfPocket = OutOfPocket.forMonth h.outOfPocketPerPersonYearToday growth }
    }

let personHealthcare
    (ctx: Context)
    (tables: FutureTables)
    (valueOf: RulesProjection.RulesValue)
    (retirementDate: Month.Month)
    (t: TaxState)
    (birthdate: NodaTime.LocalDate)
    (month: Month.Month)
    : Result<PersonHealthcare, MonteCarloError> =
    personHealthcareAt ctx valueOf retirementDate t birthdate month (medicalGrowthAt ctx tables month)

/// Step 4: the month's required outflows. The marketplace premium is net of the plan's credit share (never more than
/// the premium); the carried amount from last December is a January outflow, a negative one refunded to household
/// cash.
type MonthOutflows =
    { floor: FloorCharge
      lumpSums: float<usd>
      primaryHealthcare: PersonHealthcare
      spouseHealthcare: PersonHealthcare
      marketplacePremium: float<usd>
      creditShare: float<usd>
      medicarePremiums: float<usd>
      outOfPocket: float<usd>
      taxInstalment: float<usd>
      carriedIn: float<usd>
      total: float<usd> }

let outflows (r: Retirement) (month: Month.Month) (plan: PlanValues) (t: TaxState) : Result<MonthOutflows, MonteCarloError> =
    let ctx = ctxOf r
    let tables = tablesOf r
    let retirementDate = r.settings.retirementDate
    let health (p: StartState.Person) = personHealthcare ctx tables r.settings.valueOf retirementDate t p.birthdate month
    let bothHealth () =
        match health (primary ctx.household) with
        | Error e -> Error e
        | Ok primaryHealth ->
            match health (spouse ctx.household) with
            | Error e -> Error e
            | Ok spouseHealth -> Ok(struct (primaryHealth, spouseHealth))
    result {
        let! struct (primaryHealth, spouseHealth) =
            match r.healthcareMemo with
            | None -> bothHealth ()
            | Some memo ->
                let k = memo.Position month
                if memo.Has k then
                    Ok(memo.Value k)
                else
                    let both = bothHealth ()
                    match both with
                    | Ok pair -> memo.Keep(k, pair)
                    | Error _ -> ()
                    both
        let floor =
            let memo = r.floorMemo
            let k = memo.Position month
            let lines =
                if memo.Has k then
                    memo.Value k
                else
                    let lines = floorFor ctx.runTables retirementDate month
                    memo.Keep(k, lines)
                    lines
            floorChargeOf ctx lines retirementDate month (WorkingLife.inflationThrough tables month)
        let lumpSums = lumpSumsFor ctx tables retirementDate month
        let marketplace = primaryHealth.marketplace + spouseHealth.marketplace
        let creditShare = if marketplace > 0.0<usd> then min (max 0.0<usd> plan.creditShare) marketplace else 0.0<usd>
        let medicareOf (p: PersonHealthcare) =
            match p.medicare with
            | Some premiums -> Medicare.total premiums
            | None -> 0.0<usd>
        // As List.sumBy over the two Persons: from zero, the primary Person first.
        let medicare = 0.0<usd> + medicareOf primaryHealth + medicareOf spouseHealth
        let outOfPocket = primaryHealth.outOfPocket + spouseHealth.outOfPocket
        let carriedIn = if Month.monthOfYear month = 1 then t.carriedToJanuary else 0.0<usd>
        return
            { floor = floor
              lumpSums = lumpSums
              primaryHealthcare = primaryHealth
              spouseHealthcare = spouseHealth
              marketplacePremium = marketplace
              creditShare = creditShare
              medicarePremiums = medicare
              outOfPocket = outOfPocket
              taxInstalment = plan.taxInstalment
              carriedIn = carriedIn
              total =
                floor.total
                + lumpSums
                + marketplace
                - creditShare
                + medicare
                + outOfPocket
                + plan.taxInstalment
                + max 0.0<usd> carriedIn }
    }

let private premiumsOf (h: PersonHealthcare) : PersonPremiums =
    { medicarePartsBAndD = h.medicare |> Option.map Medicare.partsBAndD |> Option.defaultValue 0.0<usd>
      supplementalCoverage = h.medicare |> Option.map _.supplemental |> Option.defaultValue 0.0<usd>
      marketplace = h.marketplace }

// ---------------------------------------------------------------------------------------------------------------------
// One month: steps 2 to 5
// ---------------------------------------------------------------------------------------------------------------------

/// The rental's depreciation in the month, summed over its configured assets.
let depreciationFor (r: Retirement) (month: Month.Month) : float<usd> =
    if month < r.settings.retirementDate then
        0.0<usd>
    else
        (configuration (ctxOf r).household).rental
        |> Option.map (fun rental ->
            rental.depreciationAssets
            |> List.sumBy (fun a ->
                Depreciation.forMonth
                    r.depreciationRecoveryMonths
                    month
                    { basis = a.basis
                      placedInService = a.placedInService }))
        |> Option.defaultValue 0.0<usd>

type MonthResult =
    { month: Month.Month
      employerContribution: float<usd>
      income: MonthIncome
      outflows: MonthOutflows
      funded: FundedMonth }

/// Steps 2 to 5 after the month's growth: the annual employer contribution still owed, in its month; income to
/// household cash; the required outflows; and their funding by the age band's order. The month's income, outflows
/// and withdrawals are added to the tax year.
let fundStep
    (r: Retirement)
    (month: Month.Month)
    (plan: PlanValues)
    (t: TaxState)
    (s: LifeState)
    : Result<MonthResult * TaxState, MonteCarloError> =
    let ctx = ctxOf r
    let employer = payEmployerContribution ctx month s
    result {
        let! income = income r month s
        let! out = outflows r month plan t
        setHouseholdCash (householdCash s - min 0.0<usd> out.carriedIn) s
        let! funded =
            Funding.fundMonth
                ctx
                (tablesOf r)
                { month = month
                  retirementDate = r.settings.retirementDate
                  outflows = out.total
                  outOfPocket = out.outOfPocket
                  premiums = [ premiumsOf out.primaryHealthcare; premiumsOf out.spouseHealthcare ]
                  plan = plan
                  rothConversions = t.rothConversions }
                s
        let i = t.income
        let recorded =
            { t with
                income =
                    { i with
                        wages = i.wages + income.spouseIncome
                        socialSecurityBenefits =
                            i.socialSecurityBenefits + income.primarySocialSecurity.paid + income.spouseSocialSecurity.paid
                        rent = i.rent + income.rent
                        rentalExpenses = i.rentalExpenses + out.floor.rentalExpenses
                        rentalLoanInterest = i.rentalLoanInterest + out.floor.rentalLoanInterest
                        rentalDepreciation = i.rentalDepreciation + depreciationFor r month }
                marketplaceBenchmark =
                    if out.marketplacePremium > 0.0<usd> then
                        out.marketplacePremium :: t.marketplaceBenchmark
                    else
                        t.marketplaceBenchmark
                creditAdvanced = t.creditAdvanced + out.creditShare
                instalmentsPaid = t.instalmentsPaid + out.taxInstalment
                carriedToJanuary = if Month.monthOfYear month = 1 then 0.0<usd> else t.carriedToJanuary
                taxesPaid = t.taxesPaid + out.taxInstalment + out.carriedIn
                healthcare = t.healthcare + out.marketplacePremium + out.medicarePremiums + out.outOfPocket }
            |> recordFunding funded
        return
            { month = month
              employerContribution = employer
              income = income
              outflows = out
              funded = funded },
            recorded
    }

/// Steps 1 to 5 of a month with nothing between growth and the rest.
let step
    (r: Retirement)
    (month: Month.Month)
    (plan: PlanValues)
    (t: TaxState)
    (s: LifeState)
    : Result<Growth * MonthResult * TaxState, MonteCarloError> =
    let g, grown = growStep r month t s
    fundStep r month plan grown s |> Result.map (fun (m, t) -> g, m, t)

// ---------------------------------------------------------------------------------------------------------------------
// December
// ---------------------------------------------------------------------------------------------------------------------

/// December's RMD top-up: whatever of each tax-deferred account's minimum the year's withdrawals have not met is
/// distributed, taxed in the year, the plan's withholding share of it withheld into household cash and the rest
/// reinvested in the brokerage.
let rmdTopUpWithholding (withholdingShare: float) (r: Retirement) (month: Month.Month) (t: TaxState) (s: LifeState) : Result<Rmd.TopUp * TaxState, MonteCarloError> =
    let tables = tablesOf r
    let atPeak = tables.atPeak[Month.monthsFrom tables.firstMonth month]
    Rmd.topUpWithholding withholdingShare (ctxOf r) r.settings.retirementDate month atPeak t.priorDecember31 t.withdrawnByAccount s
    |> Result.map (fun top ->
        let byAccount = top.distributions |> List.map (fun d -> d.account, d.distributed)
        top, recordDistributions byAccount t)

/// December's RMD top-up with nothing withheld.
let rmdTopUp (r: Retirement) (month: Month.Month) (t: TaxState) (s: LifeState) : Result<Rmd.TopUp * TaxState, MonteCarloError> =
    rmdTopUpWithholding 0.0 r month t s

/// December's tax settlement (after the RMD top-up and any refill).
let settle
    (r: Retirement)
    (capRoom: float<usd> option)
    (t: TaxState)
    (s: LifeState)
    : Result<Settlement * TaxState, MonteCarloError> =
    TaxSettlement.december r.settings capRoom t s

/// The Roth conversion of the tax year's amount under the policy's conversion parameter (none in a year it does not
/// name), taxed in the year as ordinary income.
let convertToRoth (r: Retirement) (t: TaxState) (s: LifeState) : RothConversion.ConversionResult * TaxState =
    let ctx = ctxOf r
    let amount = RothConversion.amountFor (configuration ctx.household).policy t.year
    let converted = RothConversion.convert ctx t.year amount t.rothConversions s
    converted, recordConversion converted t

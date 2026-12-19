module Business.FinancialServices.MonteCarlo.FundedRatio

open System
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.RunTables
open Business.FinancialServices.MonteCarlo.LifeState
open Business.FinancialServices.MonteCarlo.InitialState
open Business.FinancialServices.MonteCarlo.RetirementMonth

/// A month's Funded Ratio. FullyFunded (a present value of zero or less) passes any minimum and is never the lowest
/// ratio while a finite one exists.
type Value =
    | Ratio of float
    | FullyFunded

/// The ratio as a number for the Life's outcome: FullyFunded is positive infinity.
let toFloat (v: Value) : float =
    match v with
    | Ratio r -> r
    | FullyFunded -> Double.PositiveInfinity

let ofFloat (x: float) : Value =
    if Double.IsPositiveInfinity x then FullyFunded else Ratio x

/// The ratio of the weighted Portfolio to the present value; FullyFunded when the present value is zero or less.
let ratio (assets: float<usd>) (presentValue: float<usd>) : Value =
    if presentValue <= 0.0<usd> then FullyFunded else Ratio(float (assets / presentValue))

/// The deterministic monthly rates of the Assumption Set the Life is judged under: prices grow at expected inflation,
/// healthcare at expected inflation plus the medical trend, a Person's benefit before entitlement at expected
/// inflation plus the real-wage differential, and every flow is discounted at (1 + real rate)(1 + expected inflation)
/// − 1, each annual rate applied monthly as (1 + rate)^(1/12) − 1.
type Rates =
    { prices: float
      healthcare: float
      wages: float
      discount: float
      // The annual rate the benefit before entitlement grows at, for years past the Life's wage index.
      annualWages: float }

let rates (expectedInflation: float) (realDiscountRate: float) (medicalTrend: float) (realWageDifferential: float) : Rates =
    let prices = DeterministicMath.monthlyRate expectedInflation
    let annualWages = (1.0 + expectedInflation) * (1.0 + realWageDifferential) - 1.0
    { prices = prices
      healthcare = (1.0 + prices) * DeterministicMath.twelfthRoot (1.0 + medicalTrend) - 1.0
      wages = DeterministicMath.monthlyRate annualWages
      discount = DeterministicMath.monthlyRate ((1.0 + realDiscountRate) * (1.0 + expectedInflation) - 1.0)
      annualWages = annualWages }

/// The Life's flows by month from `first` to `last` (the Horizon's last month): the price-indexed Floor Lines and every
/// Lump Sum in today's dollars; the fixed nominal Floor Lines and Loan payments less rent; and the payable fraction of
/// Social Security.
type Schedule =
    { first: Month.Month
      last: Month.Month
      priceIndexedToday: float<usdToday>[]
      fixedNominal: float<usd>[]
      payableFraction: float[] }

let scheduleFor (ctx: Context) (retirementDate: Month.Month) : Schedule =
    let t = ctx.runTables
    let first = retirementDate
    let last = t.lastMonth
    let count = max 0 (Month.monthsFrom first last + 1)
    let monthAt k = first |> Month.addMonths k
    { first = first
      last = last
      priceIndexedToday =
        Array.init count (fun k ->
            let month = monthAt k
            let f = floorFor t retirementDate month
            let i = monthIndex t month
            f.priceIndexedToday + f.priceIndexedRentalToday + t.lumpSumsPortfolioToday[i] + t.lumpSumsEarningsToday[i])
      fixedNominal =
        Array.init count (fun k ->
            let month = monthAt k
            let f = floorFor t retirementDate month
            f.fixedNominal + f.fixedNominalRental - rentFor t retirementDate month)
      payableFraction = Array.init count (fun k -> RulesProjection.payableFraction ctx.rules (Month.year (monthAt k))) }

/// What the present value of the flows after each month is, per unit of each flow's level in that month, by backward
/// recursion over the schedule: each a sum over the months after the month, discounted to its end.
type Annuities =
    { schedule: Schedule
      rates: Rates
      priceIndexed: float<usdToday>[]
      fixedNominal: float<usd>[]
      healthcare: float[]
      // Suffix sums of the payable fraction, growing at prices and at wages: from month j, Σ payable(i) r^(i − j).
      payableAtPrices: float[]
      payableAtWages: float[] }

let annuities (rates: Rates) (schedule: Schedule) : Annuities =
    let n = schedule.priceIndexedToday.Length
    let rp = (1.0 + rates.prices) / (1.0 + rates.discount)
    let rd = 1.0 / (1.0 + rates.discount)
    let rh = (1.0 + rates.healthcare) / (1.0 + rates.discount)
    let rw = (1.0 + rates.wages) / (1.0 + rates.discount)
    let priceIndexed = Array.zeroCreate n
    let fixedNominal = Array.zeroCreate n
    let healthcare = Array.zeroCreate n
    for k in n - 2 .. -1 .. 0 do
        priceIndexed[k] <- rp * (schedule.priceIndexedToday[k + 1] + priceIndexed[k + 1])
        fixedNominal[k] <- rd * (schedule.fixedNominal[k + 1] + fixedNominal[k + 1])
        healthcare[k] <- rh * (1.0 + healthcare[k + 1])
    let prices = Array.zeroCreate (n + 1)
    let wages = Array.zeroCreate (n + 1)
    for j in n - 1 .. -1 .. 0 do
        prices[j] <- schedule.payableFraction[j] + rp * prices[j + 1]
        wages[j] <- schedule.payableFraction[j] + rw * wages[j + 1]
    { schedule = schedule
      rates = rates
      priceIndexed = priceIndexed
      fixedNominal = fixedNominal
      healthcare = healthcare
      payableAtPrices = prices
      payableAtWages = wages }

/// One Person's benefit at a month's level: their own benefit from their first benefit month, and the benefit with the
/// spousal part from the spousal start (the same month when there is none to add). Before the first benefit month the
/// benefit grows at the wage rate; after it, at prices.
type SocialSecurityLevel =
    { ownBenefit: float<usd>
      combinedBenefit: float<usd>
      firstBenefitMonth: Month.Month
      spousalStart: Month.Month }

/// The flows' levels in the month: the price level the Life has reached by the month's end, the household's healthcare
/// charged in the month at full premium, and each Person's benefit.
type Levels =
    { prices: float<usd/usdToday>
      healthcare: float<usd>
      socialSecurity: SocialSecurityLevel list }

let private pow (x: float) (n: int) = DeterministicMath.intPow x (max 0 n)

// The present value at month k's end of a benefit of 1 at k's level, paid from month `start` (or k + 1 if later) to
// the Horizon at the payable fraction, growing at the wage rate before `entitled` and at prices from it.
let private benefitAnnuity (a: Annuities) (k: int) (start: int) (entitled: int) : float =
    let n = a.schedule.payableFraction.Length
    let rp = (1.0 + a.rates.prices) / (1.0 + a.rates.discount)
    let rw = (1.0 + a.rates.wages) / (1.0 + a.rates.discount)
    let j0 = max start (k + 1)
    if j0 >= n then
        0.0
    elif k >= entitled then
        pow rp (j0 - k) * a.payableAtPrices[j0]
    else
        let e = min entitled n
        if j0 >= e then
            pow rw (e - k) * pow rp (j0 - e) * a.payableAtPrices[j0]
        else
            pow rw (j0 - k) * (a.payableAtWages[j0] - pow rw (e - j0) * a.payableAtWages[e])
            + pow rw (e - k) * a.payableAtPrices[e]

/// The present value, at the month's end, of the Floor Lines, Lump Sums and healthcare of the months after it to the
/// Horizon, less their rent and Social Security, from the flows' levels in the month.
let presentValue (a: Annuities) (month: Month.Month) (levels: Levels) : float<usd> =
    let k = Month.monthsFrom a.schedule.first month
    let n = a.priceIndexed.Length
    if k < 0 || k >= n then
        0.0<usd>
    else
        let socialSecurity =
            levels.socialSecurity
            |> List.sumBy (fun p ->
                let first = Month.monthsFrom a.schedule.first p.firstBenefitMonth
                let spousal = Month.monthsFrom a.schedule.first p.spousalStart
                let combined = benefitAnnuity a k spousal first
                let own = if spousal > first then benefitAnnuity a k first first - combined else 0.0
                p.ownBenefit * own + p.combinedBenefit * combined)
        levels.prices * a.priceIndexed[k] + a.fixedNominal[k] + levels.healthcare * a.healthcare[k] - socialSecurity

/// The Funded Ratio at the month's end.
let compute (a: Annuities) (month: Month.Month) (levels: Levels) (assets: float<usd>) : Value =
    ratio assets (presentValue a month levels)

/// The Portfolio with each tax-deferred balance reduced by the configured tax rate on withdrawal.
let assets (withdrawalTaxRate: float) (s: LifeState) : float<usd> =
    let mutable total = householdCash s
    for slot in 0 .. s.layout.slotCount - 1 do
        let v = slotValue slot s
        if AccountKind.isTaxDeferred s.layout.accountKind[s.layout.slotAccount[slot]] then
            total <- total + v * (1.0 - withdrawalTaxRate)
        else
            total <- total + v
    total

/// One Person's healthcare in the month at full premium: the marketplace premium with no credit, or Medicare Part B
/// and Part D with no surcharge and the supplemental coverage, and the month's out-of-pocket.
let healthcareLevel (h: PersonHealthcare) : float<usd> =
    let medicare =
        h.medicare
        |> Option.map (fun p -> p.partB + p.partD + p.supplemental)
        |> Option.defaultValue 0.0<usd>
    h.marketplace + medicare + h.outOfPocket

// The Life's wage index at January 1 of a year, continued past its tables at the expected wage rate.
let private wageIndex (tables: FutureTables) (rates: Rates) (year: int) : float =
    let valid =
        tables.wageIndexAtJanuary
        |> Array.tryFindIndexBack (fun w -> not (Double.IsNaN w))
        |> Option.defaultValue -1
    let y = year - tables.firstYear
    if y >= 0 && y <= valid then
        tables.wageIndexAtJanuary[y]
    elif valid < 0 then
        DeterministicMath.intPow (1.0 + rates.annualWages) (max 0 y)
    elif y > valid then
        tables.wageIndexAtJanuary[valid] * DeterministicMath.intPow (1.0 + rates.annualWages) (y - valid)
    else
        tables.wageIndexAtJanuary[0] / DeterministicMath.intPow (1.0 + rates.annualWages) -y

/// Each Person's benefit at the month's level: the scheduled benefit with the cost-of-living increases effective by the
/// month. A benefit whose primary insurance amounts are not yet fixed by the month's year (an eligibility year after
/// it) is brought back to the month's wage level by the Life's wage index.
let socialSecurityLevels (r: Retirement) (rates: Rates) (month: Month.Month) : Result<SocialSecurityLevel list, MonteCarloError> =
    let ctx = r.settings.ctx
    let tables = r.settings.tables
    let year = Month.year month
    let toMonthLevel (eligibilityYear: int) =
        if year < eligibilityYear then
            wageIndex tables rates year / wageIndex tables rates eligibilityYear
        else
            1.0
    let level (person: SocialSecurity.Entitlement) (worker: SocialSecurity.Entitlement) =
        let start = SocialSecurity.spousalStart person worker
        let at (benefitMonth: Month.Month) =
            SocialSecurity.scheduledBenefitAtLevel ctx.rules r.settings.valueOf person worker month benefitMonth
        result {
            let! own = at person.firstBenefitMonth
            let! combined = at start
            return
                { ownBenefit = own * toMonthLevel person.eligibilityYear
                  combinedBenefit = combined * toMonthLevel (max person.eligibilityYear worker.eligibilityYear)
                  firstBenefitMonth = person.firstBenefitMonth
                  spousalStart = start }
        }
    result {
        let! primary = level r.primaryEntitlement r.spouseEntitlement
        let! spouse = level r.spouseEntitlement r.primaryEntitlement
        return [ primary; spouse ]
    }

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

/// One Person's healthcare in the present value, by month (REQ-MC-11.1, the Funded Ratio): the marketplace age curve's
/// ratio for their age on the month's first day before their Medicare month (0 from it), and 1 in each month they are on
/// Medicare (0 before).
type PersonHealthSchedule =
    { marketplaceRatio: float[]
      onMedicare: float[] }

/// The Life's flows by month from `first` to `last` (the Horizon's last month): the price-indexed Floor Lines and every
/// Lump Sum in today's dollars; the fixed nominal Floor Lines and Loan payments less rent; the fraction of each
/// scheduled Social Security benefit the Life is paid: the payable fraction, or 1 in the scheduled-benefits
/// sensitivity, whose Lives are judged on the benefits they are paid; and each Person's healthcare schedule, the
/// primary Person's then the spouse's.
type Schedule =
    { first: Month.Month
      last: Month.Month
      priceIndexedToday: float<usdToday>[]
      fixedNominal: float<usd>[]
      payableFraction: float[]
      persons: PersonHealthSchedule list }

let scheduleFor (ctx: Context) (retirementDate: Month.Month) (paid: SocialSecurityPaid) : Result<Schedule, MonteCarloError> =
    let t = ctx.runTables
    let first = retirementDate
    let last = t.lastMonth
    let count = max 0 (Month.monthsFrom first last + 1)
    let monthAt k = first |> Month.addMonths k
    let curve = (RulesData.tables ctx.rules).ageCurve
    let personSchedule (birthdate: NodaTime.LocalDate) : Result<PersonHealthSchedule, MonteCarloError> =
        let ratios = Array.zeroCreate count
        let medicare = Array.zeroCreate count
        let rec fill (k: int) =
            if k = count then
                Ok { marketplaceRatio = ratios; onMedicare = medicare }
            else
                let month = monthAt k
                if Medicare.isCovered birthdate month then
                    medicare[k] <- 1.0
                    fill (k + 1)
                else
                    match Marketplace.ageCurveRatio curve (Ages.ageInMonths birthdate month / 12) with
                    | Error e -> Error e
                    | Ok ratio ->
                        ratios[k] <- ratio
                        fill (k + 1)
        fill 0
    result {
        let! primarySchedule = personSchedule (primary ctx.household).birthdate
        let! spouseSchedule = personSchedule (spouse ctx.household).birthdate
        return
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
              payableFraction =
                Array.init count (fun k ->
                    match paid with
                    | Payable -> RulesProjection.payableFraction ctx.rules (Month.year (monthAt k))
                    | Scheduled -> 1.0)
              persons = [ primarySchedule; spouseSchedule ] }
    }

/// What the present value of the flows after each month is, per unit of each flow's level in that month, by backward
/// recursion over the schedule: each a sum over the months after the month, discounted to its end.
type Annuities =
    { schedule: Schedule
      rates: Rates
      priceIndexed: float<usdToday>[]
      fixedNominal: float<usd>[]
      healthcare: float[]
      // By Person (the schedule's order): Σ over the months after k of the marketplace ratio, and of the Medicare
      // months, each growing at the healthcare rate and discounted.
      marketplace: float[] list
      medicare: float[] list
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
    let ahead (weights: float[]) =
        let a = Array.zeroCreate n
        for k in n - 2 .. -1 .. 0 do
            a[k] <- rh * (weights[k + 1] + a[k + 1])
        a
    { schedule = schedule
      rates = rates
      priceIndexed = priceIndexed
      fixedNominal = fixedNominal
      healthcare = healthcare
      marketplace = schedule.persons |> List.map (fun p -> ahead p.marketplaceRatio)
      medicare = schedule.persons |> List.map (fun p -> ahead p.onMedicare)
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

/// One Person's healthcare levels in the month, at full premium, as the Life's rules give them in the month whether or
/// not the Person pays them yet: the age-21 benchmark marketplace premium, Medicare Part B and Part D with no surcharge
/// plus the supplemental coverage, and the out-of-pocket cost.
type PersonHealthLevel =
    { benchmarkAge21: float<usd>
      medicare: float<usd>
      outOfPocket: float<usd> }

/// The flows' levels in the month: the price level the Life has reached by the month's end, each Person's healthcare
/// levels (the schedule's order), and each Person's benefit.
type Levels =
    { prices: float<usd/usdToday>
      healthcare: PersonHealthLevel list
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
        let healthcare =
            List.zip3 levels.healthcare a.marketplace a.medicare
            |> List.sumBy (fun (h, marketplace, medicare) ->
                h.benchmarkAge21 * marketplace[k] + h.medicare * medicare[k] + h.outOfPocket * a.healthcare[k])
        levels.prices * a.priceIndexed[k] + a.fixedNominal[k] + healthcare - socialSecurity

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

/// One Person's healthcare levels in the month (PersonHealthLevel): the configured age-21 benchmark premium,
/// supplemental coverage and out-of-pocket grown by the medical trend over the Life's inflation to the month, and the
/// rules data's Part B and Part D premiums for the month's year.
let personHealthLevel (r: Retirement) (month: Month.Month) : Result<PersonHealthLevel, MonteCarloError> =
    let ctx = r.settings.ctx
    let h = (configuration ctx.household).healthcare
    let growth = medicalGrowthAt ctx r.settings.tables month
    let year = Month.year month
    result {
        let! partB = r.settings.valueOf year Medicare.partBPremiumRow
        let! partD = r.settings.valueOf year Medicare.partDBasePremiumRow
        return
            { benchmarkAge21 = h.benchmarkPremiumAge21Today * growth
              medicare = (partB + partD) * 1.0<usd> + h.supplementalPerPersonMonthlyToday * growth
              outOfPocket = OutOfPocket.forMonth h.outOfPocketPerPersonYearToday growth }
    }

// The first month from whose end a Person's primary insurance amount is fixed: the December before their indexing year,
// by whose end the Life has lived all the inflation the indexing year's wage index (and so the eligibility year's bend
// points) is projected on.
let private piaFixedFrom rules (e: SocialSecurity.Entitlement) : Result<Month.Month, MonteCarloError> =
    SocialSecurity.indexingYear rules e.birthdate |> Result.map (fun indexing -> Month.create (indexing - 1) 12)

/// The first month from which the levels of every Person paid before the Horizon change only with the year and its
/// cost-of-living increases (December): before it a primary insurance amount is not yet fixed and is projected anew
/// each month.
let levelsFixedFrom (r: Retirement) : Result<Month.Month, MonteCarloError> =
    let rules = r.settings.ctx.rules
    let last = r.settings.ctx.runTables.lastMonth
    [ r.primaryEntitlement; r.spouseEntitlement ]
    |> List.filter (fun e -> e.firstBenefitMonth <= last)
    |> List.fold
        (fun acc e ->
            match acc, piaFixedFrom rules e with
            | Error x, _
            | _, Error x -> Error x
            | Ok a, Ok b -> Ok(if b > a then b else a))
        (Ok r.future.firstMonth)

/// Each Person's benefit at the month's level, from what the Life knows at the month's end and nothing after: the
/// scheduled benefit with the cost-of-living increases effective by the month. A primary insurance amount not yet
/// fixed (the month before the December ahead of the Person's indexing year) is computed on the Life's own inflation
/// through the month and the Assumption Set's expected inflation after it, the wage index of each later year so
/// projected at expected inflation plus the real-wage differential; it is the amount of January of the eligibility
/// year and is brought back to the month at that same expected wage rate, from which the present value grows it. A
/// Person paid nothing before the Horizon is left out.
let socialSecurityLevels (r: Retirement) (rates: Rates) (month: Month.Month) : Result<SocialSecurityLevel list, MonteCarloError> =
    let ctx = r.settings.ctx
    let rules = ctx.rules
    let year = Month.year month
    let last = ctx.runTables.lastMonth
    // The rules values on the Life's inflation through the month and the expected inflation after it.
    let known =
        lazy
            (let through = Month.monthsFrom r.future.firstMonth month
             let inflation = Array.init r.future.months (fun i -> if i <= through then r.future.inflation[i] else rates.prices)
             let path =
                 RulesProjection.IndexPath.create
                     r.future.firstMonth
                     (configuration ctx.household).economy.inflationAtAsOf
                     inflation
             RulesProjection.valueOf ctx.settings rules path)
    let earningsOf (e: SocialSecurity.Entitlement) =
        if obj.ReferenceEquals(e, r.primaryEntitlement) then r.primaryEarnings else r.spouseEarnings
    let piaOf (e: SocialSecurity.Entitlement) (_: Month.Month) : Result<float<usd>, MonteCarloError> =
        result {
            let! fixedFrom = piaFixedFrom rules e
            if year >= e.eligibilityYear then
                return! SocialSecurity.piaInMonth rules r.settings.valueOf e.eligibilityYear e.piaAtEligibility month
            elif month >= fixedFrom then
                return e.piaAtEligibility / DeterministicMath.intPow (1.0 + rates.wages) (Month.monthsFrom month (Month.january e.eligibilityYear))
            else
                let! pia = SocialSecurity.primaryInsuranceAmount rules known.Value e.birthdate (earningsOf e)
                return pia / DeterministicMath.intPow (1.0 + rates.wages) (Month.monthsFrom month (Month.january e.eligibilityYear))
        }
    let level (person: SocialSecurity.Entitlement) (worker: SocialSecurity.Entitlement) =
        let start = SocialSecurity.spousalStart person worker
        let at (benefitMonth: Month.Month) =
            SocialSecurity.scheduledBenefitWith rules piaOf person worker month benefitMonth
        result {
            let! own = at person.firstBenefitMonth
            // A spousal start after the Horizon adds nothing; the worker's amount is not needed.
            let! combined = if start <= last then at start else Ok own
            return
                { ownBenefit = own
                  combinedBenefit = combined
                  firstBenefitMonth = person.firstBenefitMonth
                  spousalStart = start }
        }
    [ r.primaryEntitlement, r.spouseEntitlement; r.spouseEntitlement, r.primaryEntitlement ]
    |> List.filter (fun (person, _) -> person.firstBenefitMonth <= last)
    |> List.fold
        (fun acc (person, worker) ->
            match acc with
            | Error e -> Error e
            | Ok levels -> level person worker |> Result.map (fun l -> levels @ [ l ]))
        (Ok [])

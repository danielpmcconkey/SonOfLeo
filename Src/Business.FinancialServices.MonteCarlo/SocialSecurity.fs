module Business.FinancialServices.MonteCarlo.SocialSecurity

open NodaTime
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData

type ClaimingAge = { years: int; months: int }

// Everything about one Person's own benefit that is fixed once the earnings record is.
type Entitlement =
    { birthdate: LocalDate
      eligibilityYear: int
      piaAtEligibility: float<usd>
      firstBenefitMonth: Month.Month
      fullRetirementMonth: Month.Month
      ownFactor: float }

module private Rows =
    let eligibilityAge = "socialSecurity.eligibilityAge"
    let indexingYearOffset = "socialSecurity.indexingYearOffset"
    let aimeYears = "socialSecurity.aime.years"
    let aimeDivisorMonths = "socialSecurity.aime.divisorMonths"
    let piaFirstRate = "socialSecurity.pia.firstRate"
    let piaSecondRate = "socialSecurity.pia.secondRate"
    let piaThirdRate = "socialSecurity.pia.thirdRate"
    let bendPointFirst = "socialSecurity.bendPoint.first"
    let bendPointSecond = "socialSecurity.bendPoint.second"
    let awi = "socialSecurity.awi"
    let cola = "socialSecurity.cola"
    let workerFirstMonthsRate = "socialSecurity.workerReduction.firstMonthsRate"
    let workerFirstMonths = "socialSecurity.workerReduction.firstMonths"
    let workerFurtherMonthsRate = "socialSecurity.workerReduction.furtherMonthsRate"
    let delayedCreditRate = "socialSecurity.delayedCredit.monthlyRate"
    let delayedCreditEndAge = "socialSecurity.delayedCredit.endAge"
    let delayedCreditBornFromYear = "socialSecurity.delayedCredit.bornFromYear"
    let spousalFraction = "socialSecurity.spousal.fractionOfWorkerPia"
    let spousalFirstMonthsRate = "socialSecurity.spousalReduction.firstMonthsRate"
    let spousalFirstMonths = "socialSecurity.spousalReduction.firstMonths"
    let spousalFurtherMonthsRate = "socialSecurity.spousalReduction.furtherMonthsRate"

let private frozenValue = RulesProjection.lastSetValue

let private usd (x: float) : float<usd> = x * 1.0<usd>

let private round (rounding: Rounding) (x: float) : float = RulesProjection.roundBy rounding x

let private socialSecurityTables (rules: RulesData) = (RulesData.tables rules).socialSecurity

/// The date a Person attains an age: the day before the birthday anniversary (20 CFR 404.2(c)(4)).
let attainsAge (years: int) (months: int) (birthdate: LocalDate) : LocalDate =
    birthdate.PlusYears(years).PlusMonths(months).PlusDays(-1)

let fullRetirementAgeMonths (rules: RulesData) (birthdate: LocalDate) : Result<int, MonteCarloError> =
    let table = (RulesData.tables rules).fullRetirementAge
    let birthYear =
        if table.bornOnJanuaryFirstTakesPreviousYear && birthdate.Month = 1 && birthdate.Day = 1 then
            birthdate.Year - 1
        else
            birthdate.Year
    let inBand (b: FullRetirementAgeBand) =
        (b.bornFromYear |> Option.forall (fun y -> birthYear >= y)) && (b.bornToYear |> Option.forall (fun y -> birthYear <= y))
    match table.bands |> List.tryFind inBand with
    | Some b -> Ok b.ageMonths
    | None -> Error(RulesTableYearMissing("fullRetirementAge", birthYear))

/// The month the Person attains full retirement age.
let fullRetirementMonth (rules: RulesData) (birthdate: LocalDate) : Result<Month.Month, MonteCarloError> =
    fullRetirementAgeMonths rules birthdate
    |> Result.map (fun fra -> birthdate |> attainsAge (fra / 12) (fra % 12) |> Month.ofDate)

/// The year the Person attains the eligibility age (62).
let eligibilityYear (rules: RulesData) (birthdate: LocalDate) : Result<int, MonteCarloError> =
    rules |> frozenValue Rows.eligibilityAge |> Result.map (fun age -> (birthdate |> attainsAge (int age) 0).Year)

/// Whether the rules data reaches back to the years a Person's benefit reads: the cost-of-living adjustments from the
/// eligibility year, the wage index from the indexing year. A Person whose year comes before a series' first year is
/// refused when the Run starts, naming the Person, the series and the year, rather than failing a Life at the first
/// month a benefit is paid.
let dataCoverage (rules: RulesData) (person: string) (birthdate: LocalDate) : Result<unit, MonteCarloError> =
    let firstOf (rowId: string) = rules |> RulesData.row rowId |> Result.map RulesRow.firstYear
    result {
        let! eligibility = eligibilityYear rules birthdate
        let! offset = frozenValue Rows.indexingYearOffset rules
        let! colaFirst = firstOf Rows.cola
        let! awiFirst = firstOf Rows.awi
        let indexing = eligibility - int offset
        if eligibility < colaFirst then
            return! Error(SocialSecurityYearBeforeRulesData(person, Rows.cola, eligibility, colaFirst))
        elif indexing < awiFirst then
            return! Error(SocialSecurityYearBeforeRulesData(person, Rows.awi, indexing, awiFirst))
        else
            return ()
    }

/// Before full retirement age, the first month the Person is the claiming age throughout; at or after it, the
/// month the age is attained (rules data §8.5).
let firstBenefitMonth (rules: RulesData) (claimingAge: ClaimingAge) (birthdate: LocalDate) : Result<Month.Month, MonteCarloError> =
    result {
        let! eligibilityAge = frozenValue Rows.eligibilityAge rules
        let! fra = fullRetirementAgeMonths rules birthdate
        let claimMonths = claimingAge.years * 12 + claimingAge.months
        let attained = birthdate |> attainsAge claimingAge.years claimingAge.months
        let attainedMonth = Month.ofDate attained
        return!
            if claimMonths < int eligibilityAge * 12 then
                Error(SocialSecurityClaimingAgeBelowEligibility(claimingAge.years, claimingAge.months, int eligibilityAge))
            elif claimMonths >= fra || attained.Day = 1 then
                Ok attainedMonth
            else
                Ok(attainedMonth |> Month.addMonths 1)
    }

/// Each year's taxed earnings indexed to the indexing year (eligibility year − 2) by the wage index, to the cent;
/// years after the indexing year at face value.
let indexedEarnings
    (rules: RulesData)
    (valueOf: RulesProjection.RulesValue)
    (birthdate: LocalDate)
    (earnings: Map<int, float<usd>>)
    : Result<(int * float<usd>) list, MonteCarloError> =
    let rounding = (socialSecurityTables rules).indexedEarningsRounding
    let indexOne (indexingYear: int) (year: int, amount: float<usd>) : Result<int * float<usd>, MonteCarloError> =
        if year > indexingYear then
            Ok(year, amount)
        else
            result {
                let! awiIndexing = valueOf indexingYear Rows.awi
                let! awiYear = valueOf year Rows.awi
                return year, usd (round rounding (float amount * awiIndexing / awiYear))
            }
    let rec indexAll (indexingYear: int) (acc: (int * float<usd>) list) (rest: (int * float<usd>) list) =
        match rest with
        | [] -> Ok(List.rev acc)
        | item :: tail ->
            match indexOne indexingYear item with
            | Ok indexed -> indexAll indexingYear (indexed :: acc) tail
            | Error e -> Error e
    result {
        let! eligibility = eligibilityYear rules birthdate
        let! offset = frozenValue Rows.indexingYearOffset rules
        return! indexAll (eligibility - int offset) [] (Map.toList earnings)
    }

/// The highest 35 years of indexed earnings (missing years are zeros) over 420 months, rounded down to the dollar.
let averageIndexedMonthlyEarnings
    (rules: RulesData)
    (valueOf: RulesProjection.RulesValue)
    (birthdate: LocalDate)
    (earnings: Map<int, float<usd>>)
    : Result<float<usd>, MonteCarloError> =
    result {
        let! indexed = indexedEarnings rules valueOf birthdate earnings
        let! years = frozenValue Rows.aimeYears rules
        let! divisor = frozenValue Rows.aimeDivisorMonths rules
        let total =
            indexed
            |> List.map (fun (_, amount) -> float amount)
            |> List.sortDescending
            |> List.truncate (int years)
            |> List.sum
        return usd (round (socialSecurityTables rules).aimeRounding (total / divisor))
    }

/// The primary insurance amount at eligibility: 90%, 32% and 15% of AIME across the eligibility year's bend
/// points, rounded down to $0.10.
let primaryInsuranceAmount
    (rules: RulesData)
    (valueOf: RulesProjection.RulesValue)
    (birthdate: LocalDate)
    (earnings: Map<int, float<usd>>)
    : Result<float<usd>, MonteCarloError> =
    result {
        let! year = eligibilityYear rules birthdate
        let! aime = averageIndexedMonthlyEarnings rules valueOf birthdate earnings
        let! first = frozenValue Rows.piaFirstRate rules
        let! second = frozenValue Rows.piaSecondRate rules
        let! third = frozenValue Rows.piaThirdRate rules
        let! b1 = valueOf year Rows.bendPointFirst
        let! b2 = valueOf year Rows.bendPointSecond
        let a = float aime
        let pia = first * min a b1 + second * max 0.0 (min a b2 - b1) + third * max 0.0 (a - b2)
        return usd (round (socialSecurityTables rules).piaRounding pia)
    }

/// The PIA with every cost-of-living increase effective by the month: the COLA of year Y applies from December
/// of Y, from the eligibility year on, each rounded down to $0.10.
let piaInMonth
    (rules: RulesData)
    (valueOf: RulesProjection.RulesValue)
    (eligibilityYear: int)
    (piaAtEligibility: float<usd>)
    (month: Month.Month)
    : Result<float<usd>, MonteCarloError> =
    let lastColaYear = if Month.monthOfYear month = 12 then Month.year month else Month.year month - 1
    let rounding = (socialSecurityTables rules).piaRounding
    let rec go (pia: float) (year: int) =
        if year > lastColaYear then
            Ok(usd pia)
        else
            match valueOf year Rows.cola with
            | Error e -> Error e
            | Ok cola -> go (round rounding (pia * (1.0 + cola))) (year + 1)
    go (float piaAtEligibility) eligibilityYear

/// One Person's PIA with the cost-of-living increases through each year, kept as computed: piaInMonth's chain, each
/// year's increase applied once, the same steps in the same order. Belongs to one Life.
[<Sealed>]
type PiaChain(rules: RulesData, valueOf: RulesProjection.RulesValue, eligibilityYear: int, piaAtEligibility: float<usd>) =
    let rounding = (socialSecurityTables rules).piaRounding
    // chain[k]: the PIA with the increases of the k years from the eligibility year.
    let chain = ResizeArray<float>([ float piaAtEligibility ])
    /// piaInMonth for the Person.
    member _.InMonth(month: Month.Month) : Result<float<usd>, MonteCarloError> =
        let lastColaYear = if Month.monthOfYear month = 12 then Month.year month else Month.year month - 1
        let steps = max 0 (lastColaYear - eligibilityYear + 1)
        let mutable error = None
        while error.IsNone && chain.Count <= steps do
            let year = eligibilityYear + chain.Count - 1
            match valueOf year Rows.cola with
            | Error e -> error <- Some e
            | Ok cola -> chain.Add(round rounding (chain[chain.Count - 1] * (1.0 + cola)))
        match error with
        | Some e -> Error e
        | None -> Ok(usd chain[steps])

// Months early: the first rate for the first block of months, the further rate after it.
let private reduction (firstRate: float) (firstMonths: float) (furtherRate: float) (monthsEarly: int) : float =
    let m = float monthsEarly
    if m <= firstMonths then m * firstRate else firstMonths * firstRate + (m - firstMonths) * furtherRate

/// The worker's own benefit factor for a first benefit month: the early-claiming reduction before full retirement
/// age, or delayed credits from it to 70.
let ownFactor (rules: RulesData) (birthdate: LocalDate) (firstBenefitMonth: Month.Month) : Result<float, MonteCarloError> =
    result {
        let! firstRate = frozenValue Rows.workerFirstMonthsRate rules
        let! firstMonths = frozenValue Rows.workerFirstMonths rules
        let! furtherRate = frozenValue Rows.workerFurtherMonthsRate rules
        let! creditRate = frozenValue Rows.delayedCreditRate rules
        let! creditEndAge = frozenValue Rows.delayedCreditEndAge rules
        let! creditBornFrom = frozenValue Rows.delayedCreditBornFromYear rules
        let! fraMonth = fullRetirementMonth rules birthdate
        let fra = Month.index fraMonth
        let start = Month.index firstBenefitMonth
        let creditEnd = birthdate |> attainsAge (int creditEndAge) 0 |> Month.ofDate |> Month.index
        return
            if start < fra then 1.0 - reduction firstRate firstMonths furtherRate (fra - start)
            elif birthdate.Year >= int creditBornFrom then 1.0 + creditRate * float (min start creditEnd - fra)
            else 1.0
    }

/// The spousal benefit factor for its first month: the spousal schedule's reduction before the Person's full
/// retirement age; no credit for delay.
let spousalFactor (rules: RulesData) (birthdate: LocalDate) (spousalStart: Month.Month) : Result<float, MonteCarloError> =
    result {
        let! firstRate = frozenValue Rows.spousalFirstMonthsRate rules
        let! firstMonths = frozenValue Rows.spousalFirstMonths rules
        let! furtherRate = frozenValue Rows.spousalFurtherMonthsRate rules
        let! fraMonth = fullRetirementMonth rules birthdate
        let monthsEarly = max 0 (Month.index fraMonth - Month.index spousalStart)
        return 1.0 - reduction firstRate firstMonths furtherRate monthsEarly
    }

/// One Person's own entitlement from their full earnings record and configured claiming age. An empty record gives
/// a PIA of zero, so the Person receives the spousal benefit only.
let entitlement
    (rules: RulesData)
    (valueOf: RulesProjection.RulesValue)
    (claimingAge: ClaimingAge)
    (earnings: Map<int, float<usd>>)
    (birthdate: LocalDate)
    : Result<Entitlement, MonteCarloError> =
    result {
        let! eligibility = eligibilityYear rules birthdate
        let! pia = primaryInsuranceAmount rules valueOf birthdate earnings
        let! first = firstBenefitMonth rules claimingAge birthdate
        let! fra = fullRetirementMonth rules birthdate
        let! factor = ownFactor rules birthdate first
        return
            { birthdate = birthdate
              eligibilityYear = eligibility
              piaAtEligibility = pia
              firstBenefitMonth = first
              fullRetirementMonth = fra
              ownFactor = factor }
    }

/// The indexing year of a Person's earnings: the eligibility year less the rules data's offset (two years).
let indexingYear (rules: RulesData) (birthdate: LocalDate) : Result<int, MonteCarloError> =
    result {
        let! eligibility = eligibilityYear rules birthdate
        let! offset = frozenValue Rows.indexingYearOffset rules
        return eligibility - int offset
    }

/// `entitlement` for a Life whose rules values reach no further than `lastYear` (its Horizon's year). A Person whose
/// indexing year is after it is paid nothing before the Horizon (the first benefit month falls years after it), so
/// the primary insurance amount, which the Life's values cannot settle, is not computed and is taken as zero.
let entitlementThrough
    (lastYear: int)
    (rules: RulesData)
    (valueOf: RulesProjection.RulesValue)
    (claimingAge: ClaimingAge)
    (earnings: Map<int, float<usd>>)
    (birthdate: LocalDate)
    : Result<Entitlement, MonteCarloError> =
    result {
        let! indexing = indexingYear rules birthdate
        if indexing <= lastYear then
            return! entitlement rules valueOf claimingAge earnings birthdate
        else
            let! eligibility = eligibilityYear rules birthdate
            let! first = firstBenefitMonth rules claimingAge birthdate
            let! fra = fullRetirementMonth rules birthdate
            let! factor = ownFactor rules birthdate first
            return
                { birthdate = birthdate
                  eligibilityYear = eligibility
                  piaAtEligibility = 0.0<usd>
                  firstBenefitMonth = first
                  fullRetirementMonth = fra
                  ownFactor = factor }
    }

/// The month a Person's spousal benefit on the worker's record begins: their own first benefit month, but no
/// earlier than the worker's.
let spousalStart (person: Entitlement) (worker: Entitlement) : Month.Month =
    if Month.index worker.firstBenefitMonth > Month.index person.firstBenefitMonth then
        worker.firstBenefitMonth
    else
        person.firstBenefitMonth

/// The Person's scheduled benefit for the month with each PIA as `piaOf` gives it at `levelMonth`: as
/// scheduledBenefit, the PIAs taken at levelMonth's level (the year's need holds a benefit at its arrangement or
/// refill month's level; the Funded Ratio, at the level the Life knows in its month).
let scheduledBenefitWith
    (rules: RulesData)
    (piaOf: Entitlement -> Month.Month -> Result<float<usd>, MonteCarloError>)
    (person: Entitlement)
    (worker: Entitlement)
    (levelMonth: Month.Month)
    (month: Month.Month)
    : Result<float<usd>, MonteCarloError> =
    let benefitRounding = (socialSecurityTables rules).monthlyBenefitRounding
    let dollars (x: float) = usd (round benefitRounding x)
    let start = spousalStart person worker
    result {
        if Month.index month < Month.index person.firstBenefitMonth then
            return 0.0<usd>
        else
            let! ownPia = piaOf person levelMonth
            let own = dollars (float ownPia * person.ownFactor)
            if Month.index month < Month.index start then
                return own
            else
                let! workerPia = piaOf worker levelMonth
                let! fraction = frozenValue Rows.spousalFraction rules
                let! factor = spousalFactor rules person.birthdate start
                // 42 USC 402(k)(3)(A), 402(q)(1), 402(q)(3)(B): own benefit, reduced at the worker rate, plus the
                // excess of the spousal benefit over own PIA, reduced at the spousal rate, never below zero.
                let half = fraction * float workerPia
                let excess = dollars (max 0.0 (half - float ownPia) * factor)
                return own + excess
    }

let scheduledBenefitAtLevel
    (rules: RulesData)
    (valueOf: RulesProjection.RulesValue)
    (person: Entitlement)
    (worker: Entitlement)
    (levelMonth: Month.Month)
    (month: Month.Month)
    : Result<float<usd>, MonteCarloError> =
    let piaOf (e: Entitlement) (m: Month.Month) = piaInMonth rules valueOf e.eligibilityYear e.piaAtEligibility m
    scheduledBenefitWith rules piaOf person worker levelMonth month

/// scheduledBenefit with each Person's PIA in a month (piaInMonth under the Life's rules values) read from their
/// PiaChain: the person's, then the worker's.
let scheduledBenefitFrom
    (rules: RulesData)
    (personPia: PiaChain)
    (workerPia: PiaChain)
    (person: Entitlement)
    (worker: Entitlement)
    (month: Month.Month)
    : Result<float<usd>, MonteCarloError> =
    let piaOf (e: Entitlement) (m: Month.Month) =
        if obj.ReferenceEquals(e, person) then personPia.InMonth m else workerPia.InMonth m
    scheduledBenefitWith rules piaOf person worker month month

/// The Person's scheduled benefit for the month, on their own record and the worker's (the other Person). From the
/// spousal start, own benefit plus the excess of half the worker's PIA over own PIA, reduced at the spousal rate for
/// the spousal start, never below zero (the law's reading). Each monthly amount is rounded down to the dollar after reductions.
let scheduledBenefit
    (rules: RulesData)
    (valueOf: RulesProjection.RulesValue)
    (person: Entitlement)
    (worker: Entitlement)
    (month: Month.Month)
    : Result<float<usd>, MonteCarloError> =
    scheduledBenefitAtLevel rules valueOf person worker month month

/// The payable benefit: the scheduled benefit times the Trustees' payable fraction for the year.
let payableBenefit (rules: RulesData) (year: int) (scheduled: float<usd>) : float<usd> =
    scheduled * RulesProjection.payableFraction rules year

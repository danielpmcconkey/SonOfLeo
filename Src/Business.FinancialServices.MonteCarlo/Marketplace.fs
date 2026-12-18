module Business.FinancialServices.MonteCarlo.Marketplace

open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData

// intPow and twelfthRoot repeat RulesProjection's until slice 2's DeterministicMath merges; then both use that.
let private intPow (x: float) (n: int) : float =
    let mutable result = 1.0
    let mutable b = x
    let mutable e = n
    while e > 0 do
        if e &&& 1 = 1 then
            result <- result * b
        b <- b * b
        e <- e >>> 1
    result

// Newton's method on x¹² = a in IEEE arithmetic only, so every machine gives the same bits.
let private twelfthRoot (a: float) : float =
    let mutable x = 1.0 + (a - 1.0) / 12.0
    let mutable i = 0
    let mutable moving = true
    while moving && i < 100 do
        let x11 = intPow x 11
        let next = x - (x11 * x - a) / (12.0 * x11)
        moving <- next <> x
        x <- next
        i <- i + 1
    x

/// Growth of a healthcare amount in today's dollars over the months from the as-of month: the Life's consumer-price
/// growth over them times the medical trend over consumer prices, (1 + trend)^(months/12).
let medicalGrowth (cpiGrowth: float) (trend: float) (months: int) : float<usd/usdToday> =
    let whole = intPow (1.0 + trend) (abs months / 12)
    let part = intPow (twelfthRoot (1.0 + trend)) (abs months % 12)
    let trendGrowth = if months >= 0 then whole * part else 1.0 / (whole * part)
    cpiGrowth * trendGrowth * 1.0<usd/usdToday>

/// The age curve's ratio for an age; an age the curve does not list fails.
let ageCurveRatio (curve: AgeCurve) (age: int) : Result<float, MonteCarloError> =
    if age >= curve.openFrom then
        Ok curve.openRatio
    else
        match curve.ratios |> Map.tryFind age with
        | Some ratio -> Ok ratio
        | None -> Error(RulesTableBandInvalid("ageCurve", $"no ratio for age {age}"))

/// A Person is on the marketplace from the Retirement Date's month until the month before Medicare begins.
let isCovered (retirementDate: Month.Month) (month: Month.Month) (birthdate: LocalDate) : bool =
    Month.index month >= Month.index retirementDate && not (Medicare.isCovered birthdate month)

/// One covered Person's benchmark premium for the month: the configured age-21 premium times the age-curve ratio
/// for their age, grown by the medical trend over the Life's inflation.
let premiumForMonth
    (curve: AgeCurve)
    (benchmarkAge21: float<usdToday>)
    (growth: float<usd/usdToday>)
    (age: int)
    : Result<float<usd>, MonteCarloError> =
    ageCurveRatio curve age |> Result.map (fun ratio -> benchmarkAge21 * ratio * growth)

/// The household's benchmark premium for the month, over the Persons covered in it. Each Person is given by
/// birthdate (which decides coverage) and age on the month's first day (which rates the premium).
let householdPremiumForMonth
    (curve: AgeCurve)
    (benchmarkAge21: float<usdToday>)
    (growth: float<usd/usdToday>)
    (retirementDate: Month.Month)
    (month: Month.Month)
    (persons: (LocalDate * int) list)
    : Result<float<usd>, MonteCarloError> =
    let rec sum (total: float<usd>) (rest: (LocalDate * int) list) =
        match rest with
        | [] -> Ok total
        | (birthdate, _) :: tail when not (isCovered retirementDate month birthdate) -> sum total tail
        | (_, age) :: tail ->
            match premiumForMonth curve benchmarkAge21 growth age with
            | Ok premium -> sum (total + premium) tail
            | Error e -> Error e
    sum 0.0<usd> persons

/// The month's marketplace outflow: the premium less an equal share, over the plan's months, of the credit the
/// year's plan estimated.
let outflowForMonth (estimatedCredit: float<usd>) (planMonths: int) (premium: float<usd>) : float<usd> =
    premium - estimatedCredit / float planMonths

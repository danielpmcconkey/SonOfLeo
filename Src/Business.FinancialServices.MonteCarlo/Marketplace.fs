module Business.FinancialServices.MonteCarlo.Marketplace

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData

let medicareAge = 65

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

let ageCurveRatio (curve: AgeCurve) (age: int) : float =
    if age >= curve.openFrom then
        curve.openRatio
    else
        match curve.ratios |> Map.tryFind age with
        | Some ratio -> ratio
        | None -> curve.ratios |> Map.toList |> List.head |> snd

/// A Person is on the marketplace from the Retirement Date until 65 (their age on the month's first day).
let isCovered (retirementDate: Month.Month) (month: Month.Month) (age: int) : bool =
    Month.index month >= Month.index retirementDate && age < medicareAge

/// One covered Person's benchmark premium for the month: the configured age-21 premium times the age-curve ratio
/// for their age, grown by the medical trend over the Life's inflation.
let premiumForMonth (curve: AgeCurve) (benchmarkAge21: float<usdToday>) (growth: float<usd/usdToday>) (age: int) : float<usd> =
    benchmarkAge21 * ageCurveRatio curve age * growth

/// The household's benchmark premium for the month, over the Persons covered in it.
let householdPremiumForMonth
    (curve: AgeCurve)
    (benchmarkAge21: float<usdToday>)
    (growth: float<usd/usdToday>)
    (retirementDate: Month.Month)
    (month: Month.Month)
    (ages: int list)
    : float<usd> =
    ages
    |> List.filter (isCovered retirementDate month)
    |> List.sumBy (premiumForMonth curve benchmarkAge21 growth)

/// The month's marketplace outflow: the premium less an equal share, over the plan's months, of the credit the
/// year's plan estimated.
let outflowForMonth (estimatedCredit: float<usd>) (planMonths: int) (premium: float<usd>) : float<usd> =
    premium - estimatedCredit / float planMonths

module Business.FinancialServices.MonteCarlo.EarningsRecord

open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units

type FutureEarningsLevel =
    | WageBase
    | TodayAmount of float<usdToday>

let wageBaseRow = "socialSecurity.wageBase"

/// The primary Person's configured record ends with the year before the as-of year; an entry for the as-of year or
/// later is an item the simulator does not recognise.
let confirmConfiguredYears (asOfYear: int) (configured: Map<int, float<usd>>) : Result<unit, MonteCarloError> =
    match configured |> Map.toList |> List.tryFind (fun (year, _) -> year >= asOfYear) with
    | Some(year, _) -> Error(EarningsRecordYearNotBeforeAsOfYear(year, asOfYear))
    | None -> Ok()

/// A year's earnings at the configured level: the wage base, or the today's-dollar amount grown by the Life's wage
/// index (wageGrowth: from the as-of date to January 1 of the year) and capped at the wage base.
let configuredLevel (level: FutureEarningsLevel) (wageGrowth: float<usd/usdToday>) (wageBase: float<usd>) : float<usd> =
    match level with
    | WageBase -> wageBase
    | TodayAmount amount -> min (amount * wageGrowth) wageBase

/// The Retirement Date year's earnings: that year's wages before the Retirement Date as the earnings record counts
/// them (income tax's wages with pre-tax plan deferrals added back, LifeState.socialSecurityWagesSoFar), capped at the
/// wage base.
let retirementYearEarnings (wages: float<usd>) (wageBase: float<usd>) : float<usd> = max 0.0<usd> (min wages wageBase)

/// The primary Person's whole record for a Retirement Date: the configured years before the as-of year, the
/// configured level from the as-of year to the year before the Retirement Date's, that year's wages capped at the
/// wage base, and nothing after. wageGrowth gives the Life's wage index growth from the as-of date to January 1 of a
/// year.
let primaryRecord
    (valueOf: RulesProjection.RulesValue)
    (level: FutureEarningsLevel)
    (wageGrowth: int -> float<usd/usdToday>)
    (asOfYear: int)
    (retirementDate: Month.Month)
    (retirementYearWages: float<usd>)
    (configured: Map<int, float<usd>>)
    : Result<Map<int, float<usd>>, MonteCarloError> =
    let retirementYear = Month.year retirementDate
    let wageBase (year: int) = valueOf year wageBaseRow |> Result.map (fun b -> b * 1.0<usd>)
    let rec future (record: Map<int, float<usd>>) (year: int) =
        if year >= retirementYear then
            Ok record
        else
            match wageBase year with
            | Error e -> Error e
            | Ok b -> future (record |> Map.add year (configuredLevel level (wageGrowth year) b)) (year + 1)
    result {
        do! confirmConfiguredYears asOfYear configured
        let! working = future configured asOfYear
        let! lastBase = wageBase retirementYear
        return working |> Map.add retirementYear (retirementYearEarnings retirementYearWages lastBase)
    }

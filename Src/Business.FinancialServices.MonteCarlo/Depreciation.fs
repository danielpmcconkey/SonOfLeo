module Business.FinancialServices.MonteCarlo.Depreciation

open System
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units

type DepreciationAsset = { basis: float<usd>; placedInService: Month.Month }

let recoveryMonths (recoveryYears: float) : int = int (Math.Round(recoveryYears * 12.0))

/// Straight line over the recovery period with the mid-month convention: half a month's depreciation in the month
/// placed in service and in the month the period ends, none after.
let forMonth (recoveryMonths: int) (month: Month.Month) (asset: DepreciationAsset) : float<usd> =
    let monthly = asset.basis / float recoveryMonths
    let start = Month.index asset.placedInService
    let finish = start + recoveryMonths
    let m = Month.index month
    if m = start || m = finish then 0.5 * monthly
    elif m > start && m < finish then monthly
    else 0.0<usd>

/// From the first month to the last, inclusive.
let overMonths (recoveryMonths: int) (first: Month.Month) (last: Month.Month) (asset: DepreciationAsset) : float<usd> =
    let mutable total = 0.0<usd>
    for m in Month.index first .. Month.index last do
        total <- total + forMonth recoveryMonths (Month.Month m) asset
    total

let forYear (recoveryMonths: int) (year: int) (asset: DepreciationAsset) : float<usd> =
    overMonths recoveryMonths (Month.january year) (Month.create year 12) asset

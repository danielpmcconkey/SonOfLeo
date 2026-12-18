module Business.FinancialServices.MonteCarlo.Requirement

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts

type Requirement =
    | Reachable of float<usdToday>
    | Unreachable

/// The larger of the searches under the correlation values; unreachable under any is unreachable.
let combine (leastPassingByCorrelation: float<usdToday> option list) : Requirement =
    if leastPassingByCorrelation.IsEmpty || leastPassingByCorrelation |> List.exists Option.isNone then
        Unreachable
    else
        Reachable(leastPassingByCorrelation |> List.choose id |> List.max)

type CandidateRequirement =
    { availableRequirement: Requirement
      totalRequirement: Requirement }

type TodayPosition =
    { availableToday: float<usdToday>
      countableToday: float<usdToday> }

let meets (requirement: CandidateRequirement) (position: TodayPosition) : bool =
    match requirement.availableRequirement, requirement.totalRequirement with
    | Reachable available, Reachable total -> position.availableToday >= available && position.countableToday >= total
    | _ -> false

let coversCandidate (candidate: Month.Month) (record: ProjectionRecord) : bool =
    let index = Month.monthsFrom record.firstCandidate candidate
    index >= 0
    && index < record.availableFunds.Length
    && index < record.countableWealth.Length
    && index < record.cumulativeInflation.Length

/// A Projection Life's position at the candidate, deflated by its own cumulative inflation.
let positionAt (candidate: Month.Month) (record: ProjectionRecord) : TodayPosition =
    let index = Month.monthsFrom record.firstCandidate candidate
    let inflation = record.cumulativeInflation.[index]
    let toToday (amount: float<usd>) : float<usdToday> = amount / inflation * 1.0<usdToday/usd>
    { availableToday = toToday record.availableFunds.[index]
      countableToday = toToday record.countableWealth.[index] }

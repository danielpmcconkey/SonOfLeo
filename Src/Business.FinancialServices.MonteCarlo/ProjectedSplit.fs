module Business.FinancialServices.MonteCarlo.ProjectedSplit

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.Requirement

type ProjectedSplit =
    { medianLife: int
      available: float<usdToday>
      locked: float<usdToday> }

/// records.[n − 1] is Life n's: the median Life by countable wealth in today's dollars, and its available and locked funds.
let compute (candidate: Month.Month) (records: ProjectionRecord[]) : ProjectedSplit =
    let positions = records |> Array.map (positionAt candidate)
    let median = positions |> Array.map (fun (p: TodayPosition) -> float p.countableToday) |> PercentileLife.rank 50
    let position = positions.[median - 1]
    let locked = position.countableToday - position.availableToday
    { medianLife = median
      available = position.availableToday
      // REQ-MC-12.3: under half a cent is rounding left by the subtraction, not locked money.
      locked = if locked < 0.005<usdToday> then 0.0<usdToday> else locked }

/// The Available search holds locked funds at the Split's; the Total search takes the Split's proportion, wholly
/// available when the Split is zero.
let pair (search: SearchKind) (split: ProjectedSplit) (amount: float<usdToday>) : TestedPair =
    match search with
    | AvailableSearch -> Pair(amount, split.locked)
    | TotalSearch ->
        let total = split.available + split.locked
        if total <= 0.0<usdToday> then
            Pair(amount, 0.0<usdToday>)
        else
            Pair(amount * (split.available / total), amount * (split.locked / total))

/// With no locked funds the Total search's pairs are the Available search's, so one search is run.
let searches (split: ProjectedSplit) : SearchKind list =
    if split.locked <= 0.0<usdToday> then [ AvailableSearch ] else [ AvailableSearch; TotalSearch ]

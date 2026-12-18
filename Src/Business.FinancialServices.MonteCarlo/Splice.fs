module Business.FinancialServices.MonteCarlo.Splice

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.SharedContracts

/// The starting Projection Life's Future up to the replay's first month, then the replay: one Future from the
/// projection's first month, so the tables built on it carry the index, Peak and inflation on through the join.
/// Its yields are the replay's, the only ones a Life on it uses after the join.
let create (projection: Future) (replay: Future) : Result<Future, MonteCarloError> =
    let before = Month.monthsFrom projection.firstMonth replay.firstMonth
    if before < 0 || before > projection.months then
        let start = Month.toString replay.firstMonth
        let first = Month.toString projection.firstMonth
        let last = projection.firstMonth |> Month.addMonths (projection.months - 1) |> Month.toString
        Error(SpliceReplayStartsOutsideFuture(start, first, last))
    else
        let join (a: float[]) (b: float[]) = Array.append (Array.sub a 0 before) b
        Ok
            { firstMonth = projection.firstMonth
              months = before + replay.months
              stockTotal = join projection.stockTotal replay.stockTotal
              bondTotal = join projection.bondTotal replay.bondTotal
              cash = join projection.cash replay.cash
              inflation = join projection.inflation replay.inflation
              stockYield = replay.stockYield
              bondYield = replay.bondYield }

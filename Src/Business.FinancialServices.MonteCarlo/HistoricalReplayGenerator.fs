module Business.FinancialServices.MonteCarlo.HistoricalReplayGenerator

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.AssumptionSet
open Business.FinancialServices.MonteCarlo.MarketHistory
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.FutureGenerators

let private replay
    (history: MarketHistory)
    (startMonth: Month.Month)
    (firstMonth: Month.Month)
    (stockYield: float)
    (bondYield: float)
    (months: int)
    : Future =
    let offset = Month.monthsFrom history.firstMonth startMonth
    let count = max 0 (min months (MarketHistory.months history - offset))
    let slice (series: float[]) = Array.sub series offset count
    { firstMonth = firstMonth
      months = count
      stockTotal = slice history.stock
      bondTotal = slice history.bond
      cash = slice history.cash
      inflation = slice history.inflation
      stockYield = stockYield
      bondYield = bondYield }

// History from startMonth, lived from firstMonth: stock and bond total returns, the bill return as cash and consumer
// prices as inflation; income split by the Historical set's yields. The Future set and n are ignored.
type HistoricalReplayGenerator =
    private
        { history: MarketHistory
          startMonth: Month.Month
          firstMonth: Month.Month
          stockYield: float
          bondYield: float }

    interface IFutureGenerator with
        member g.Identity =
            let version = g.history.version |> Option.defaultValue "unversioned"
            $"historical-replay/market-history-{version}/{Month.toString g.startMonth}"

        member g.Generate (_: FutureSetId) (_: int) (months: int) =
            Ok(replay g.history g.startMonth g.firstMonth g.stockYield g.bondYield months)

/// Refuses a start month outside the history.
let create
    (history: MarketHistory)
    (historicalSet: AssumptionSet)
    (startMonth: Month.Month)
    (firstMonth: Month.Month)
    : Result<HistoricalReplayGenerator, MonteCarloError> =
    let first = history.firstMonth
    let last = MarketHistory.lastMonth history
    if Month.index startMonth < Month.index first || Month.index startMonth > Month.index last then
        let start = Month.toString startMonth
        let firstText = Month.toString first
        let lastText = Month.toString last
        Error(ReplayStartMonthOutsideHistory(start, firstText, lastText))
    else
        Ok
            { history = history
              startMonth = startMonth
              firstMonth = firstMonth
              stockYield = historicalSet.stocks.incomeYield.value / 12.0
              bondYield = historicalSet.bonds.incomeYield.value / 12.0 }

/// The replay as one Future of at most `months` months, as long as history holds.
let generate (months: int) (g: HistoricalReplayGenerator) : Future =
    replay g.history g.startMonth g.firstMonth g.stockYield g.bondYield months

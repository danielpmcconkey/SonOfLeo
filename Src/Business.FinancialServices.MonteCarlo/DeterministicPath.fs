module Business.FinancialServices.MonteCarlo.DeterministicPath

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.AssumptionSet
open Business.FinancialServices.MonteCarlo.SharedContracts

/// The Assumption Set's expected path, monthly: stock and bond returns (1 + G)^(1/12) − 1 with G the geometric
/// expected return (for an arithmetic set, G = e^μ − 1 with μ its annual log mean), inflation and cash as the Futures
/// convert them, and the set's income yields. The same in every month, in every Future of the set, in a historical
/// replay and under parameter uncertainty (the set's values, never a Future's drawn ones).
type DeterministicPath =
    { stock: float
      bond: float
      inflation: float
      cash: float
      stockYield: float
      bondYield: float }

/// The set's expected path; asOfInflation is the configured inflation at the as-of date, which the conversion
/// checks.
let forAssumptionSet (set: AssumptionSet) (asOfInflation: float) : Result<DeterministicPath, MonteCarloError> =
    ParameterConversion.forAssumptionSet set asOfInflation
    |> Result.map (fun p ->
        // The monthly log mean is ln(1 + G) / 12, so e^mean − 1 is (1 + G)^(1/12) − 1.
        { stock = DeterministicMath.exp p.stock.mean - 1.0
          bond = DeterministicMath.exp p.bond.mean - 1.0
          inflation = p.inflationMean
          cash = p.inflationMean + p.cashSpread
          stockYield = p.stockYield
          bondYield = p.bondYield })

/// A Future and its tables on which the plan's projection runs: the Life's own until the plan's first month, its
/// path from the month after. Made once per Life (a copy of the Life's arrays) and rewritten for each plan over the
/// plan's months only, so a plan costs no copy of the whole Life.
type Overlay =
    { future: Future
      tables: FutureTables }

/// A scratch overlay for a Life on this Future, long enough to reach lastMonth (the Life's last month) even where
/// the Future ends sooner.
let overlayFor (future: Future) (tables: FutureTables) (lastMonth: Month.Month) : Overlay =
    let months = max future.months (Month.monthsFrom future.firstMonth lastMonth + 1)
    let extend (source: float[]) (length: int) =
        let a = Array.zeroCreate length
        Array.blit source 0 a 0 (min length source.Length)
        a
    let extendBool (source: bool[]) (length: int) =
        let a = Array.zeroCreate length
        Array.blit source 0 a 0 (min length source.Length)
        a
    { future =
        { future with
            months = months
            stockTotal = extend future.stockTotal months
            bondTotal = extend future.bondTotal months
            cash = extend future.cash months
            inflation = extend future.inflation months }
      tables =
        { tables with
            cumulativeInflation = extend tables.cumulativeInflation (months + 1)
            stockIndex = extend tables.stockIndex months
            equityPeak = extend tables.equityPeak months
            atPeak = extendBool tables.atPeak months } }

/// Writes the plan's months into the overlay: the plan's first month as the Life lived it (its growth has happened),
/// every later month through lastMonth on the path. The stock index continues from the Life's and is at the Equity
/// Peak when it reaches the Life's Peak; cumulative inflation continues from the Life's. The returned Future carries
/// the path's yields.
let apply
    (path: DeterministicPath)
    (future: Future)
    (tables: FutureTables)
    (planStart: Month.Month)
    (lastMonth: Month.Month)
    (overlay: Overlay)
    : Overlay =
    let o = overlay.future
    let ot = overlay.tables
    let k = Month.monthsFrom future.firstMonth planStart
    let last = Month.monthsFrom future.firstMonth lastMonth
    let copyReal (i: int) =
        if i < future.months then
            o.stockTotal[i] <- future.stockTotal[i]
            o.bondTotal[i] <- future.bondTotal[i]
            o.cash[i] <- future.cash[i]
            o.inflation[i] <- future.inflation[i]
            ot.stockIndex[i] <- tables.stockIndex[i]
            ot.equityPeak[i] <- tables.equityPeak[i]
            ot.atPeak[i] <- tables.atPeak[i]
        if i + 1 < tables.cumulativeInflation.Length then
            ot.cumulativeInflation[i] <- tables.cumulativeInflation[i]
            ot.cumulativeInflation[i + 1] <- tables.cumulativeInflation[i + 1]
    copyReal k
    for i in k + 1 .. last do
        o.stockTotal[i] <- path.stock
        o.bondTotal[i] <- path.bond
        o.cash[i] <- path.cash
        o.inflation[i] <- path.inflation
        ot.cumulativeInflation[i + 1] <- ot.cumulativeInflation[i] * (1.0 + path.inflation)
        let level = ot.stockIndex[i - 1] * (1.0 + path.stock)
        let peak = max ot.equityPeak[i - 1] level
        ot.stockIndex[i] <- level
        ot.equityPeak[i] <- peak
        ot.atPeak[i] <- level >= peak
    { future =
        { o with
            stockYield = path.stockYield
            bondYield = path.bondYield }
      tables = ot }

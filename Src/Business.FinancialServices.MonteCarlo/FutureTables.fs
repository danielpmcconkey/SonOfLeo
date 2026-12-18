module Business.FinancialServices.MonteCarlo.FutureTables

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.RulesData
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.RulesProjection

/// Cumulative inflation at the start of each month and of the month after the last: 1 at the Future's first month.
let cumulativeInflation (future: Future) : float[] =
    let c = Array.zeroCreate (future.months + 1)
    c[0] <- 1.0
    for i in 0 .. future.months - 1 do
        c[i + 1] <- c[i] * (1.0 + future.inflation[i])
    c

/// The stock total-return index after each month (1 at the first month's start), its running maximum with that
/// 1 included, and whether the month's index equals the maximum.
let stockIndexAndPeak (future: Future) : float[] * float[] * bool[] =
    let index = Array.zeroCreate future.months
    let peak = Array.zeroCreate future.months
    let atPeak = Array.zeroCreate future.months
    let mutable level = 1.0
    let mutable highest = 1.0
    for i in 0 .. future.months - 1 do
        level <- level * (1.0 + future.stockTotal[i])
        highest <- max highest level
        index[i] <- level
        peak[i] <- highest
        atPeak[i] <- level = highest
    index, peak, atPeak

// A rules value the Future cannot settle: a year before the row's first set value, or one needing inflation past the
// Future's end. Any other failure fails the tables.
let private undetermined (e: MonteCarloError) : bool =
    match e with
    | RulesRowYearBeforeFirstValue _
    | InflationPathTooShort _ -> true
    | _ -> false

let private valueOrNaN (r: Result<float, MonteCarloError>) : Result<float, MonteCarloError> =
    match r with
    | Error e when undetermined e -> Ok nan
    | other -> other

/// The tables every Life on the Future reads, from the as-of year (the year of the Future's first month) to the
/// year of its last month. The CPI and wage index are 1 at January 1 of the as-of year; January 1 before the first
/// month is reached at the configured as-of inflation. A rules value or COLA the Future cannot settle is NaN.
let build
    (settings: ProjectionSettings)
    (rules: RulesData)
    (asOfInflation: float)
    (future: Future)
    : Result<FutureTables, MonteCarloError> =
    let path = IndexPath.create future.firstMonth asOfInflation future.inflation
    let firstYear = Month.year future.firstMonth
    let lastYear = Month.year (future.firstMonth |> Month.addMonths (max 0 (future.months - 1)))
    let years = lastYear - firstYear + 1
    let index, peak, atPeak = stockIndexAndPeak future
    let cpi = Array.zeroCreate years
    let wage = Array.zeroCreate years
    let cola = Array.zeroCreate years
    let rulesYears = Array.zeroCreate years
    let rows = RulesData.rows rules
    let colaIndex = rows |> Array.tryFindIndex (fun r -> RulesRow.rule r = ColaSeptToSept)
    let rec fill (y: int) =
        if y = years then
            Ok()
        else
            let year = firstYear + y
            let cpiGrowth =
                path
                |> IndexPath.growth (Month.january firstYear) (Month.january year)
                |> Result.defaultValue nan
            cpi[y] <- cpiGrowth
            wage[y] <- cpiGrowth * DeterministicMath.intPow (1.0 + settings.realWageDifferential) y
            let values = Array.zeroCreate rows.Length
            let rec row (i: int) =
                if i = rows.Length then
                    Ok()
                else
                    match valueFor settings rules path year rows[i] |> valueOrNaN with
                    | Ok v ->
                        values[i] <- v
                        row (i + 1)
                    | Error e -> Error e
            match row 0 with
            | Error e -> Error e
            | Ok() ->
                rulesYears[y] <- { year = year; values = values }
                cola[y] <- colaIndex |> Option.map (fun i -> values[i]) |> Option.defaultValue nan
                fill (y + 1)
    fill 0
    |> Result.map (fun () ->
        { firstMonth = future.firstMonth
          cumulativeInflation = cumulativeInflation future
          stockIndex = index
          equityPeak = peak
          atPeak = atPeak
          firstYear = firstYear
          cpiAtJanuary = cpi
          wageIndexAtJanuary = wage
          colaByYear = cola
          rulesYears = rulesYears })

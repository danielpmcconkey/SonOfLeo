module Business.FinancialServices.MonteCarloResults.ProjectionLife

open System
open NodaTime
open App.Utility.IAppError
open App.Utility.Result
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarloResults.ResultsContext
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Business.FinancialServices.MonteCarloResults.ResultsRows

/// One Projection Life's figures at the first of each candidate month, from firstCandidate, in today's dollars.
type ProjectionLife =
    { scopeId: Guid
      futureSet: FutureSetId
      n: int
      firstCandidate: Month.Month
      availableToday: float<usdToday>[]
      countableToday: float<usdToday>[]
      cumulativeInflation: float[] }

type private ProjectionLifeJson =
    { scope_id: Guid
      future_set: string
      n: int
      first_candidate: LocalDate
      available_today: float[]
      countable_today: float[]
      cumulative_inflation: float[] }

let private toJsonRow (life: ProjectionLife) : ProjectionLifeJson =
    { scope_id = life.scopeId
      future_set = futureSetToString life.futureSet
      n = life.n
      first_candidate = monthToDate life.firstCandidate
      available_today = life.availableToday |> Array.map float
      countable_today = life.countableToday |> Array.map float
      cumulative_inflation = life.cumulativeInflation }

let persistBatch (context: ResultsContext) (lives: ProjectionLife list) : Result<unit, IAppError> =
    let queryStatement =
        """
        insert into montecarlo.projection_life(scope_id, future_set, n, first_candidate, available_today,
            countable_today, cumulative_inflation)
        select r.scope_id, r.future_set, r.n, r.first_candidate, r.available_today, r.countable_today,
            r.cumulative_inflation
        from jsonb_to_recordset(@rows) as r(scope_id uuid, future_set text, n int, first_candidate date,
            available_today float8[], countable_today float8[], cumulative_inflation float8[]);"""
    lives |> List.map toJsonRow |> insertRows context queryStatement

let persist (context: ResultsContext) (life: ProjectionLife) : Result<unit, IAppError> = persistBatch context [ life ]

let private reconstitute raw : Result<ProjectionLife, IAppError> =
    result {
        let scopeId, futureSetStr, n, firstCandidate, availableToday, countableToday, cumulativeInflation = raw
        let! futureSet = futureSetFromString futureSetStr
        return
            { scopeId = scopeId
              futureSet = futureSet
              n = n
              firstCandidate = dateToMonth firstCandidate
              availableToday = availableToday |> Array.map LanguagePrimitives.FloatWithMeasure<usdToday>
              countableToday = countableToday |> Array.map LanguagePrimitives.FloatWithMeasure<usdToday>
              cumulativeInflation = cumulativeInflation }
    }

let private mapRawForDbRead (row: ResultsRowReader) =
    (row |> ResultsRowReader.getUuid "scope_id"),
    (row |> ResultsRowReader.getString "future_set"),
    (row |> ResultsRowReader.getInt "n"),
    (row |> ResultsRowReader.getDate "first_candidate"),
    (row |> ResultsRowReader.getDoubleArray "available_today"),
    (row |> ResultsRowReader.getDoubleArray "countable_today"),
    (row |> ResultsRowReader.getDoubleArray "cumulative_inflation")

let fetchByRunId (context: ResultsContext) (runId: Guid) : Result<ProjectionLife list, IAppError> =
    let select =
        "mcpl.scope_id, mcpl.future_set, mcpl.n, mcpl.first_candidate, mcpl.available_today, mcpl.countable_today, "
        + "mcpl.cumulative_inflation"
    let parameters = [ { name = "@run_id"; value = UniqueId runId } ]
    readRows
        context
        select
        "montecarlo.projection_life mcpl"
        (Some [ "join montecarlo.run_scope mcs on mcs.scope_id = mcpl.scope_id" ])
        "mcs.run_id = @run_id"
        "mcpl.scope_id, mcpl.future_set, mcpl.n"
        parameters
        mapRawForDbRead
        reconstitute

module Business.FinancialServices.MonteCarloResults.PositionCheck

open System
open NodaTime
open App.Utility.IAppError
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarloResults.ResultsContext
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Business.FinancialServices.MonteCarloResults.ResultsRows

type PositionCheck =
    { runId: Guid
      candidate: Month.Month
      availableToday: float<usdToday>
      countableToday: float<usdToday>
      meets: bool }

type private PositionCheckJson =
    { run_id: Guid
      candidate: LocalDate
      available_today: float
      countable_today: float
      meets: bool }

let private toJsonRow (check: PositionCheck) : PositionCheckJson =
    { run_id = check.runId
      candidate = monthToDate check.candidate
      available_today = float check.availableToday
      countable_today = float check.countableToday
      meets = check.meets }

let persistBatch (context: ResultsContext) (checks: PositionCheck list) : Result<unit, IAppError> =
    let queryStatement =
        """
        insert into montecarlo.position_check(run_id, candidate, available_today, countable_today, meets)
        select r.run_id, r.candidate, r.available_today, r.countable_today, r.meets
        from jsonb_to_recordset(@rows) as r(run_id uuid, candidate date, available_today float8,
            countable_today float8, meets boolean);"""
    checks |> List.map toJsonRow |> insertRows context queryStatement

let persist (context: ResultsContext) (check: PositionCheck) : Result<unit, IAppError> = persistBatch context [ check ]

let private reconstitute raw : Result<PositionCheck, IAppError> =
    let runId, candidate, availableToday, countableToday, meets = raw
    Ok
        { runId = runId
          candidate = dateToMonth candidate
          availableToday = LanguagePrimitives.FloatWithMeasure<usdToday> availableToday
          countableToday = LanguagePrimitives.FloatWithMeasure<usdToday> countableToday
          meets = meets }

let private mapRawForDbRead (row: ResultsRowReader) =
    (row |> ResultsRowReader.getUuid "run_id"),
    (row |> ResultsRowReader.getDate "candidate"),
    (row |> ResultsRowReader.getDouble "available_today"),
    (row |> ResultsRowReader.getDouble "countable_today"),
    (row |> ResultsRowReader.getBool "meets")

let fetchByRunId (context: ResultsContext) (runId: Guid) : Result<PositionCheck list, IAppError> =
    let select = "mcpc.run_id, mcpc.candidate, mcpc.available_today, mcpc.countable_today, mcpc.meets"
    let parameters = [ { name = "@run_id"; value = UniqueId runId } ]
    readRows
        context
        select
        "montecarlo.position_check mcpc"
        None
        "mcpc.run_id = @run_id"
        "mcpc.candidate"
        parameters
        mapRawForDbRead
        reconstitute

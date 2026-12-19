module Business.FinancialServices.MonteCarloResults.RunUnit

open System
open App.Utility.IAppError
open App.Utility.Result
open App.Utility.Json
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.ExecuteReader
open Business.FinancialServices.MonteCarloResults.MonteCarloResultsError
open Business.FinancialServices.MonteCarloResults.ResultsContext
open Business.FinancialServices.MonteCarloResults.ResultsRows

/// One Assumption Set's counts of plans in one unit (spec-edits CV-1): its Retirement Lives, those with an unsettled
/// plan, their plans and those unsettled.
type UnitTally =
    { assumptionSet: string
      lives: int64
      livesWithUnsettledPlan: int64
      plans: int64
      unsettledPlans: int64 }

/// One stored unit of a Run: its name, its place in the order the units were stored, the Retirement Lives it simulated,
/// the Projection Lives stored with it, the seconds it took, a present-position unit's replay verdict, and its counts
/// of unsettled plans.
type RunUnit =
    { runId: Guid
      unitName: string
      ordinal: int
      lives: int64
      projectionLives: int64
      seconds: float
      replaysPassed: bool option
      tallies: UnitTally list }

type private RunUnitJson =
    { run_id: Guid
      unit_name: string
      ordinal: int
      lives: int64
      projection_lives: int64
      seconds: float
      replays_passed: bool option
      tallies: string }

let private toJsonRow (unit: RunUnit) : Result<RunUnitJson, IAppError> =
    Json.toJson unit.tallies
    |> Result.map (fun tallies ->
        { run_id = unit.runId
          unit_name = unit.unitName
          ordinal = unit.ordinal
          lives = unit.lives
          projection_lives = unit.projectionLives
          seconds = unit.seconds
          replays_passed = unit.replaysPassed
          tallies = tallies })

let persistBatch (context: ResultsContext) (units: RunUnit list) : Result<unit, IAppError> =
    let queryStatement =
        """
        insert into montecarlo.run_unit(run_id, unit_name, ordinal, lives, projection_lives, seconds, replays_passed,
            tallies)
        select r.run_id, r.unit_name, r.ordinal, r.lives, r.projection_lives, r.seconds, r.replays_passed,
            r.tallies::jsonb
        from jsonb_to_recordset(@rows) as r(run_id uuid, unit_name text, ordinal int, lives bigint,
            projection_lives bigint, seconds double precision, replays_passed boolean, tallies text);"""
    units
    |> List.map toJsonRow
    |> convertListOfResultsToResultsList
    |> Result.bind (insertRows context queryStatement)

let persist (context: ResultsContext) (unit: RunUnit) : Result<unit, IAppError> = persistBatch context [ unit ]

let private reconstitute raw : Result<RunUnit, IAppError> =
    let runId, unitName, ordinal, lives, projectionLives, seconds, replaysPassed, talliesJson = raw
    result {
        let! tallies =
            Json.fromJson<UnitTally list> talliesJson
            |> Result.mapError (fun e -> ResultsStoredRowInconsistent("run_unit", $"its tallies do not read: {e.ToMessage()}") :> IAppError)
        let! passed =
            match replaysPassed with
            | None -> Ok None
            | Some "true" -> Ok(Some true)
            | Some "false" -> Ok(Some false)
            | Some other -> Error(ResultsStoredRowInconsistent("run_unit", $"replays_passed reads {other}") :> IAppError)
        return
            { runId = runId
              unitName = unitName
              ordinal = ordinal
              lives = lives
              projectionLives = projectionLives
              seconds = seconds
              replaysPassed = passed
              tallies = tallies }
    }

let private mapRawForDbRead (row: RowReader) =
    (row |> RowReader.getUuid "run_id"),
    (row |> RowReader.getString "unit_name"),
    (row |> RowReader.getInt "ordinal"),
    (row |> RowReader.getInt64 "lives"),
    (row |> RowReader.getInt64 "projection_lives"),
    (row |> RowReader.getDouble "seconds"),
    (row |> RowReader.getStringOption "replays_passed"),
    (row |> RowReader.getString "tallies")

/// A Run's stored units, in the order they were stored.
let fetchByRunId (context: ResultsContext) (runId: Guid) : Result<RunUnit list, IAppError> =
    let parameters = [ { name = "@run_id"; value = UniqueId runId } ]
    readRows
        context
        "mcru.run_id, mcru.unit_name, mcru.ordinal, mcru.lives, mcru.projection_lives, mcru.seconds, mcru.replays_passed::text as replays_passed, mcru.tallies::text as tallies"
        "montecarlo.run_unit mcru"
        None
        "mcru.run_id = @run_id"
        "mcru.ordinal"
        parameters
        mapRawForDbRead
        reconstitute

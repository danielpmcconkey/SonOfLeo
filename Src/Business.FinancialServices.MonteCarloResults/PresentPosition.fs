module Business.FinancialServices.MonteCarloResults.PresentPosition

open System
open App.Utility.IAppError
open App.Utility.Result
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarloResults.ResultsContext
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Business.FinancialServices.MonteCarloResults.ResultsRows

type PresentPosition =
    { runId: Guid
      assumptionSet: string
      correlation: float
      futureSet: FutureSetId
      bankruptShare: float
      stressFreeShare: float
      replaysPassed: bool
      passed: bool }

type private PresentPositionJson =
    { run_id: Guid
      assumption_set: string
      correlation: float
      future_set: string
      bankrupt_share: float
      stress_free_share: float
      replays_passed: bool
      passed: bool }

let private toJsonRow (position: PresentPosition) : PresentPositionJson =
    { run_id = position.runId
      assumption_set = position.assumptionSet
      correlation = position.correlation
      future_set = futureSetToString position.futureSet
      bankrupt_share = position.bankruptShare
      stress_free_share = position.stressFreeShare
      replays_passed = position.replaysPassed
      passed = position.passed }

let persistBatch (context: ResultsContext) (positions: PresentPosition list) : Result<unit, IAppError> =
    let queryStatement =
        """
        insert into montecarlo.present_position(run_id, assumption_set, correlation, future_set, bankrupt_share,
            stress_free_share, replays_passed, passed)
        select r.run_id, r.assumption_set, r.correlation, r.future_set, r.bankrupt_share, r.stress_free_share,
            r.replays_passed, r.passed
        from jsonb_to_recordset(@rows) as r(run_id uuid, assumption_set text, correlation float8, future_set text,
            bankrupt_share float8, stress_free_share float8, replays_passed boolean, passed boolean);"""
    positions |> List.map toJsonRow |> insertRows context queryStatement

let persist (context: ResultsContext) (position: PresentPosition) : Result<unit, IAppError> =
    persistBatch context [ position ]

let private reconstitute raw : Result<PresentPosition, IAppError> =
    result {
        let runId, assumptionSet, correlation, futureSetStr, bankruptShare, stressFreeShare, replaysPassed, passed = raw
        let! futureSet = futureSetFromString futureSetStr
        return
            { runId = runId
              assumptionSet = assumptionSet
              correlation = correlation
              futureSet = futureSet
              bankruptShare = bankruptShare
              stressFreeShare = stressFreeShare
              replaysPassed = replaysPassed
              passed = passed }
    }

let private mapRawForDbRead (row: ResultsRowReader) =
    (row |> ResultsRowReader.getUuid "run_id"),
    (row |> ResultsRowReader.getString "assumption_set"),
    (row |> ResultsRowReader.getDouble "correlation"),
    (row |> ResultsRowReader.getString "future_set"),
    (row |> ResultsRowReader.getDouble "bankrupt_share"),
    (row |> ResultsRowReader.getDouble "stress_free_share"),
    (row |> ResultsRowReader.getBool "replays_passed"),
    (row |> ResultsRowReader.getBool "passed")

let fetchByRunId (context: ResultsContext) (runId: Guid) : Result<PresentPosition list, IAppError> =
    let select =
        "mcpp.run_id, mcpp.assumption_set, mcpp.correlation, mcpp.future_set, mcpp.bankrupt_share, "
        + "mcpp.stress_free_share, mcpp.replays_passed, mcpp.passed"
    let parameters = [ { name = "@run_id"; value = UniqueId runId } ]
    readRows
        context
        select
        "montecarlo.present_position mcpp"
        None
        "mcpp.run_id = @run_id"
        "mcpp.assumption_set, mcpp.correlation, mcpp.future_set"
        parameters
        mapRawForDbRead
        reconstitute

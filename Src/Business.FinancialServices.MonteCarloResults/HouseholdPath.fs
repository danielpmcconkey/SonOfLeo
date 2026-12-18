module Business.FinancialServices.MonteCarloResults.HouseholdPath

open System
open NodaTime
open App.Utility.IAppError
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.ExecuteReader
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarloResults.ResultsContext
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Business.FinancialServices.MonteCarloResults.ResultsRows

type HouseholdPath = { runId: Guid; candidate: Month.Month; shareCrossed: float }

type private HouseholdPathJson = { run_id: Guid; candidate: LocalDate; share_crossed: float }

let private toJsonRow (path: HouseholdPath) : HouseholdPathJson =
    { run_id = path.runId; candidate = monthToDate path.candidate; share_crossed = path.shareCrossed }

let persistBatch (context: ResultsContext) (paths: HouseholdPath list) : Result<unit, IAppError> =
    let queryStatement =
        """
        insert into montecarlo.household_path(run_id, candidate, share_crossed)
        select r.run_id, r.candidate, r.share_crossed
        from jsonb_to_recordset(@rows) as r(run_id uuid, candidate date, share_crossed float8);"""
    paths |> List.map toJsonRow |> insertRows context queryStatement

let persist (context: ResultsContext) (path: HouseholdPath) : Result<unit, IAppError> = persistBatch context [ path ]

let private reconstitute raw : Result<HouseholdPath, IAppError> =
    let runId, candidate, shareCrossed = raw
    Ok { runId = runId; candidate = dateToMonth candidate; shareCrossed = shareCrossed }

let private mapRawForDbRead (row: RowReader) =
    (row |> RowReader.getUuid "run_id"),
    (row |> RowReader.getDate "candidate"),
    (row |> RowReader.getDouble "share_crossed")

let fetchByRunId (context: ResultsContext) (runId: Guid) : Result<HouseholdPath list, IAppError> =
    let parameters = [ { name = "@run_id"; value = UniqueId runId } ]
    readRows
        context
        "mchp.run_id, mchp.candidate, mchp.share_crossed"
        "montecarlo.household_path mchp"
        None
        "mchp.run_id = @run_id"
        "mchp.candidate"
        parameters
        mapRawForDbRead
        reconstitute

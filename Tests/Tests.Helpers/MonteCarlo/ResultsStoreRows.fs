module Tests.Helpers.MonteCarloResultsStore

// The results test database read and cleaned through the data access layer's results functions (the only route to
// the results database), for the simulator's integrated tests. Every call is its own results transaction.

open System
open NodaTime
open App.Utility.IAppError
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.ExecuteReader
open App.DataAccessLayer.SimulationResults

let private orFail (r: Result<'T, IAppError>) : 'T = r |> Result.defaultWith (fun e -> failwith (e.ToMessage()))

let private within (keep: bool) (work: ResultsTransaction -> Result<'T, IAppError>) : 'T =
    let transaction = createResultsTransaction () |> orFail
    match work transaction with
    | Ok value ->
        (if keep then commit transaction else rollback transaction) |> orFail
        value
    | Error e ->
        rollback transaction |> ignore
        failwith (e.ToMessage())

/// Deletes a Run; every row of it goes with it (each results table cascades from the run row).
let deleteRun (runId: Guid) : unit =
    within true (fun t ->
        executeResultsNonQuery
            t
            "delete from montecarlo.run where run_id = @run_id;"
            [ { name = "@run_id"; value = UniqueId runId } ]
            AnyQuantityIsAcceptable)

/// The Runs started at or after the instant whose stored household configuration is exactly the text given.
let runIdsSince (since: Instant) (householdText: string) : Guid list =
    within false (fun t ->
        executeResultsReader
            t
            "select run_id from montecarlo.run where started_at >= @since and household_config::text = @household order by run_id;"
            [ { name = "@since"; value = DbInstant since }; { name = "@household"; value = CharString householdText } ]
            (RowReader.getUuid "run_id")
            Ok
            AnyQuantityIsAcceptable)

/// A Run's model version, as its two columns hold it.
let modelVersionColumns (runId: Guid) : int * int =
    within false (fun t ->
        executeResultsReader
            t
            "select model_major, model_minor from montecarlo.run where run_id = @run_id;"
            [ { name = "@run_id"; value = UniqueId runId } ]
            (fun row -> RowReader.getInt "model_major" row, RowReader.getInt "model_minor" row)
            Ok
            ExactlyOne)
    |> List.exactlyOne

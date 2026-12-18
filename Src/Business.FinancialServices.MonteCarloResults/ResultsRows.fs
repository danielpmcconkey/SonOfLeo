module Business.FinancialServices.MonteCarloResults.ResultsRows

open App.Utility.IAppError
open App.Utility.Result
open App.Utility.Json
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.ExecuteReader
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarloResults.ResultsContext

let private chunkSize = 5000

/// Sends the rows in chunks of 5,000, each chunk one jsonb parameter, @rows, that the statement reads with
/// jsonb_to_recordset. Doubles serialise shortest-round-trip, so the values stored are the values sent; a NaN or an
/// infinity fails serialisation.
let insertRows (context: ResultsContext) (queryStatement: string) (rows: 'Row list) : Result<unit, IAppError> =
    let resultsTransaction = context |> getResultsTransaction
    let insertChunk (chunk: 'Row list) : Result<unit, IAppError> =
        result {
            let! json = Json.toJson chunk
            let parameters = [ { name = "@rows"; value = Jsonb json } ]
            return! executeResultsNonQuery resultsTransaction queryStatement parameters AnyQuantityIsAcceptable
        }
    let rec insertEach (chunks: 'Row list list) : Result<unit, IAppError> =
        match chunks with
        | [] -> Ok()
        | chunk :: rest -> insertChunk chunk |> Result.bind (fun () -> insertEach rest)
    rows |> List.chunkBySize chunkSize |> insertEach

let readRows
    (context: ResultsContext)
    (select: string)
    (from: string)
    (joinList: string list option)
    (predicate: string)
    (orderBy: string)
    (parameters: QueryParameter list)
    (mapRawForDbRead: ResultsRowReader -> 'Tuple)
    (reconstitute: 'Tuple -> Result<'T, IAppError>)
    : Result<'T list, IAppError> =
    let queryStatement = buildReadQuery None select from joinList (Some predicate) None None (Some orderBy)
    executeResultsReader
        (context |> getResultsTransaction)
        queryStatement
        parameters
        mapRawForDbRead
        reconstitute
        AnyQuantityIsAcceptable

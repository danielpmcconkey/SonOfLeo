module App.DataAccessLayer.SimulationResults

open System
open System.Data
open NodaTime
open Npgsql
open App.Utility.IAppError
open App.Utility.Result
open App.Utility.Config
open App.DataAccessLayer.DalError
open App.DataAccessLayer.DbConnection
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.ExecuteReader

let private getConnectionStringConfig () : Result<string, IAppError> =
    result {
        let! configVal =
            getConfigValue<string> "SimulationResultsConnectionStringEnvVar"
            |> Result.mapError (fun e -> DalResultsConnectionStringConfigRetrievalError(e.ToMessage()) :> IAppError)
        do! if String.IsNullOrWhiteSpace(configVal) then Error DalResultsConnectionStringEnvVarSettingIsEmpty else Ok()
        return configVal
    }

let private getConnectionString () : Result<string, IAppError> =
    result {
        let! config = getConnectionStringConfig ()
        let! _ = confirmConfigDoesntContainConnectionString config
        let! rawConnectionString = getRawConnectionString config
        return! getValidConnectionString rawConnectionString
    }

let private resultsDataSource: Lazy<Result<NpgsqlDataSource, IAppError>> =
    lazy
        (getConnectionString ()
         |> Result.map (fun cs ->
             let b = NpgsqlDataSourceBuilder(cs)
             b.UseNodaTime() |> ignore
             b.Build()))

/// Holds a connection to the results database only, so nothing run through it can reach SonOfLeo's database.
type ResultsTransaction = private { connection: NpgsqlConnection; transaction: NpgsqlTransaction }

let createResultsTransaction () : Result<ResultsTransaction, IAppError> =
    result {
        let! ds = resultsDataSource.Value
        return!
            try
                let connection = ds.OpenConnection()
                try
                    let transaction = connection.BeginTransaction()
                    Ok { connection = connection; transaction = transaction }
                with _ ->
                    // the connection opened but no transaction holds it, so nothing else would ever release it
                    connection.Dispose()
                    reraise ()
            with ex ->
                Error(DalErrorDuringTransactionCreation ex)
    }

let private completeAndDispose (complete: NpgsqlTransaction -> unit) (onError: exn -> DalError) resultsTransaction =
    try
        try
            complete resultsTransaction.transaction
            Ok()
        with ex ->
            let dalError = onError ex
            Error(dalError :> IAppError)
    finally
        resultsTransaction.transaction.Dispose()
        resultsTransaction.connection.Dispose()

let commit (resultsTransaction: ResultsTransaction) : Result<unit, IAppError> =
    resultsTransaction |> completeAndDispose (fun t -> t.Commit()) DalErrorDuringTransactionCommit

let rollback (resultsTransaction: ResultsTransaction) : Result<unit, IAppError> =
    resultsTransaction |> completeAndDispose (fun t -> t.Rollback()) DalErrorDuringTransactionRollback

let private createCommand (resultsTransaction: ResultsTransaction) (queryStatement: string) parameters =
    let command = new NpgsqlCommand(queryStatement, resultsTransaction.connection)
    command.Transaction <- resultsTransaction.transaction
    parameters |> buildParamsList |> List.iter (fun p -> command.Parameters.Add(p) |> ignore)
    command

let executeResultsNonQuery
    (resultsTransaction: ResultsTransaction)
    (queryStatement: string)
    (parameters: QueryParameter list)
    (expectedRows: AcceptableExpectedRows)
    : Result<unit, IAppError> =
    result {
        let! numRows =
            try
                use command = createCommand resultsTransaction queryStatement parameters
                Ok(command.ExecuteNonQuery())
            with ex ->
                Error(DalErrorDuringNonQueryExecution ex)
        return! confirmNumRows numRows expectedRows
    }

let executeResultsReader
    (resultsTransaction: ResultsTransaction)
    (queryStatement: string)
    (parameters: QueryParameter list)
    (mapRaw: RowReader -> 'Tuple)
    (constructFromRaw: 'Tuple -> Result<'T, IAppError>)
    (expectedRows: AcceptableExpectedRows)
    : Result<'T list, IAppError> =
    result {
        let! rows =
            try
                let rawRows =
                    use command = createCommand resultsTransaction queryStatement parameters
                    use reader = command.ExecuteReader()
                    readRawRows reader mapRaw []
                rawRows |> List.map constructFromRaw |> convertListOfResultsToResultsList
            with ex ->
                Error(DalErrorDuringReaderQueryExecution ex)
        do! confirmNumRows rows.Length expectedRows
        return rows
    }

let executeResultsScalar
    (resultsTransaction: ResultsTransaction)
    (queryStatement: string)
    (parameters: QueryParameter list)
    (unboxingFunc: obj -> Result<'T, IAppError>)
    : Result<'T, IAppError> =
    let objResult =
        try
            use command = createCommand resultsTransaction queryStatement parameters
            Ok(command.ExecuteScalar())
        with ex ->
            Error(DalErrorDuringScalarExecution ex :> IAppError)
    objResult |> Result.bind unboxingFunc

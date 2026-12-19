module App.DataAccessLayer.ExecuteReader

open System
open System.Data
open NodaTime
open Npgsql
open App.Utility.IAppError
open App.Utility.Result
open App.DataAccessLayer.DalError
open App.DataAccessLayer.DbConnection
open App.DataAccessLayer.DbTransaction
open App.DataAccessLayer.QueryParameter

type AcceptableExpectedRows =
    | ExactlyOne
    | AnyQuantityIsAcceptable

let confirmNumRows (numRows: int) (expectation: AcceptableExpectedRows) : Result<unit, IAppError> =
    match expectation with
    | ExactlyOne when numRows = 1 -> Ok()
    | AnyQuantityIsAcceptable -> Ok()
    | ExactlyOne when numRows = 0 -> Error(DalNoOp(expectation.ToString(), numRows))
    | _ -> Error(DalResultantRowsDidntMatchExpectation(expectation.ToString(), numRows))

type RowReader = private { reader: Common.DbDataReader }

module RowReader =
    let create (reader: Common.DbDataReader) : RowReader = { reader = reader }
    let getInt (col: string) (r: RowReader) =
        r.reader.GetInt32(r.reader.GetOrdinal(col))
    let getIntOption (col: string) (r: RowReader) : int option =
        let ordinal = r.reader.GetOrdinal(col)
        if r.reader.IsDBNull(ordinal) then
            None
        else
            Some(r.reader.GetInt32(ordinal))
    let getInt64 (col: string) (r: RowReader) =
        r.reader.GetInt64(r.reader.GetOrdinal(col))
    let getNumeric (col: string) (r: RowReader) =
        r.reader.GetDecimal(r.reader.GetOrdinal(col))
    let getNumericOption (col: string) (r: RowReader) : decimal option =
        let ordinal = r.reader.GetOrdinal(col)
        if r.reader.IsDBNull(ordinal) then
            None
        else
            Some(r.reader.GetDecimal(ordinal))
    let getString (col: string) (r: RowReader) =
        r.reader.GetString(r.reader.GetOrdinal(col))
    let getStringOption (col: string) (r: RowReader) : string option =
        let ordinal = r.reader.GetOrdinal(col)
        if r.reader.IsDBNull(ordinal) then
            None
        else
            Some(r.reader.GetString(ordinal))
    let getInstant (col: string) (r: RowReader) =
        r.reader.GetFieldValue<Instant>(r.reader.GetOrdinal(col))
    let getInstantOption (col: string) (r: RowReader) : Instant option =
        let ordinal = r.reader.GetOrdinal(col)
        if r.reader.IsDBNull(ordinal) then
            None
        else
            Some(r.reader.GetFieldValue<Instant>(ordinal))
    let getDate (col: string) (r: RowReader) =
        r.reader.GetFieldValue<LocalDate>(r.reader.GetOrdinal(col))
    let getDateOption (col: string) (r: RowReader) : LocalDate option =
        let ordinal = r.reader.GetOrdinal(col)
        if r.reader.IsDBNull(ordinal) then
            None
        else
            Some(r.reader.GetFieldValue<LocalDate>(ordinal))
    let getUuid (col: string) (r: RowReader) =
        r.reader.GetGuid(r.reader.GetOrdinal(col))
    let getUuidOption (col: string) (r: RowReader) : Guid option =
        let ordinal = r.reader.GetOrdinal(col)
        if r.reader.IsDBNull(ordinal) then
            None
        else
            Some(r.reader.GetGuid(ordinal))
    let getBool (col: string) (r: RowReader) =
        r.reader.GetBoolean(r.reader.GetOrdinal(col))
    let getIntArray (col: string) (r: RowReader) : int[] =
        r.reader.GetFieldValue<int[]>(r.reader.GetOrdinal(col))
    let getDouble (col: string) (r: RowReader) =
        r.reader.GetDouble(r.reader.GetOrdinal(col))
    let getDoubleOption (col: string) (r: RowReader) : double option =
        let ordinal = r.reader.GetOrdinal(col)
        if r.reader.IsDBNull(ordinal) then
            None
        else
            Some(r.reader.GetDouble(ordinal))
    let getDoubleArray (col: string) (r: RowReader) : double[] =
        r.reader.GetFieldValue<double[]>(r.reader.GetOrdinal(col))
    let getDoubleOptionArray (col: string) (r: RowReader) : double option[] =
        r.reader.GetFieldValue<Nullable<double>[]>(r.reader.GetOrdinal(col)) |> Array.map Option.ofNullable

let rec internal readRawRows
    (reader: Common.DbDataReader)
    (mapRawFunc: RowReader -> 'T)
    (acc: 'T list) // the list that gets pre-pended with every recursion, the "accumulator"
    : 'T list =
    if reader.Read() then // increment the reader and continue the pattern as long as there are rows to be read
        let rawRow = RowReader.create reader
        let mappedRow = mapRawFunc rawRow
        let appendedAcc = mappedRow :: acc
        readRawRows reader mapRawFunc appendedAcc
    else // no more rows to spool off the reader
        List.rev acc // reverse the list (because it was pre-pended the entire time), return the final state of the list back through the recursion stack

/// buildReadQuery is designed to produce a flexible read query that can
/// satisfy diverse use cases
let buildReadQuery
    (cteList: string list option)
    (selectColumns: string)
    (from: string)
    (joinList: string list option)
    (predicate: string option)
    (limit: int option)
    (groupBy: string option)
    (orderBy: string option)
    : string =
    let cteString =
        match cteList with
        | Some x ->
            if x |> List.isEmpty then "" else
            let catted = x |> String.concat ", "
            $"with {catted}"
        | None -> String.Empty
    let joinString =
        match joinList with
        | Some x ->
            if x |> List.isEmpty then "" else
            x |> String.concat Environment.NewLine
        | None -> String.Empty
    let predicateString =
        match predicate with
        | Some x -> $"where {x}"
        | None -> String.Empty
    let limitString =
        match limit with
        | Some x -> $"limit {x}"
        | None -> String.Empty
    let groupByString =
        match groupBy with
        | Some x -> $"group by {x}"
        | None -> String.Empty
    let orderByString =
        match orderBy with
        | Some x -> $"order by {x}"
        | None -> String.Empty
    $"""
        {cteString}
        select {selectColumns}
        from {from}
        {joinString}
        {predicateString}
        {groupByString}
        {orderByString}
        {limitString}
        ;
        """

let executeReaderQuery
    (dbTransaction: DbTransaction)
    (queryStatement: string)
    (parameters: QueryParameter list)
    (mapRaw: RowReader -> 'Tuple)
    (constructFromRaw: 'Tuple -> Result<'T, IAppError>)
    (expectedRows: AcceptableExpectedRows)
    : Result<'T list, IAppError> =
    result {
        let! ds = dataSource.Value
        let parameters = buildParamsList parameters
        let! rows =
            // standard dotnet I/O libraries throw standard dotnet exceptions
            // we use a try/with block to convert their results into more
            // paradigmatic F# Result Ok/Error at the impure boundary
            try
                match dbTransaction |> transactionAndConnection with
                | None ->
                    let rawRows =
                        use connection = ds.OpenConnection()
                        use command = new NpgsqlCommand(queryStatement, connection)
                        parameters |> List.iter(fun p -> command.Parameters.Add(p) |> ignore)
                        use nReader = command.ExecuteReader()
                        readRawRows nReader mapRaw []
                    rawRows |> List.map constructFromRaw |> convertListOfResultsToResultsList
                | Some(tran, conn) ->
                    let rawRows =
                        use command = new NpgsqlCommand(queryStatement, conn)
                        command.Transaction <- tran
                        parameters |> List.iter(fun p -> command.Parameters.Add(p) |> ignore)
                        use nReader = command.ExecuteReader()
                        readRawRows nReader mapRaw []
                    rawRows |> List.map constructFromRaw |> convertListOfResultsToResultsList
            with ex ->
                Error(DalErrorDuringReaderQueryExecution ex)
        let! () = confirmNumRows rows.Length expectedRows
        return rows
    }

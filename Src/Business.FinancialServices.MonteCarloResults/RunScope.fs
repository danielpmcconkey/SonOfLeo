module Business.FinancialServices.MonteCarloResults.RunScope

open System
open App.Utility.IAppError
open App.Utility.Result
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarloResults.ResultsContext
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Business.FinancialServices.MonteCarloResults.ResultsRows

type RunScope =
    { scopeId: Guid
      runId: Guid
      kind: ScopeKind
      rulesVersion: string
      assumptionSet: string
      correlation: float
      correlationOrdinal: int }

type private RunScopeJson =
    { scope_id: Guid
      run_id: Guid
      kind: string
      rules_version: string
      assumption_set: string
      correlation: float
      correlation_ordinal: int }

let private toJsonRow (scope: RunScope) : RunScopeJson =
    { scope_id = scope.scopeId
      run_id = scope.runId
      kind = scopeKindToString scope.kind
      rules_version = scope.rulesVersion
      assumption_set = scope.assumptionSet
      correlation = scope.correlation
      correlation_ordinal = scope.correlationOrdinal }

let persistBatch (context: ResultsContext) (scopes: RunScope list) : Result<unit, IAppError> =
    let queryStatement =
        """
        insert into montecarlo.run_scope(scope_id, run_id, kind, rules_version, assumption_set, correlation,
            correlation_ordinal)
        select r.scope_id, r.run_id, r.kind, r.rules_version, r.assumption_set, r.correlation, r.correlation_ordinal
        from jsonb_to_recordset(@rows) as r(scope_id uuid, run_id uuid, kind text, rules_version text,
            assumption_set text, correlation float8, correlation_ordinal int);"""
    scopes |> List.map toJsonRow |> insertRows context queryStatement

let persist (context: ResultsContext) (scope: RunScope) : Result<unit, IAppError> = persistBatch context [ scope ]

let private reconstitute raw : Result<RunScope, IAppError> =
    result {
        let scopeId, runId, kindStr, rulesVersion, assumptionSet, correlation, correlationOrdinal = raw
        let! kind = scopeKindFromString kindStr
        return
            { scopeId = scopeId
              runId = runId
              kind = kind
              rulesVersion = rulesVersion
              assumptionSet = assumptionSet
              correlation = correlation
              correlationOrdinal = correlationOrdinal }
    }

let private mapRawForDbRead (row: ResultsRowReader) =
    (row |> ResultsRowReader.getUuid "scope_id"),
    (row |> ResultsRowReader.getUuid "run_id"),
    (row |> ResultsRowReader.getString "kind"),
    (row |> ResultsRowReader.getString "rules_version"),
    (row |> ResultsRowReader.getString "assumption_set"),
    (row |> ResultsRowReader.getDouble "correlation"),
    (row |> ResultsRowReader.getInt "correlation_ordinal")

let fetchByRunId (context: ResultsContext) (runId: Guid) : Result<RunScope list, IAppError> =
    let select =
        "mcs.scope_id, mcs.run_id, mcs.kind, mcs.rules_version, mcs.assumption_set, mcs.correlation, mcs.correlation_ordinal"
    let parameters = [ { name = "@run_id"; value = UniqueId runId } ]
    readRows
        context
        select
        "montecarlo.run_scope mcs"
        None
        "mcs.run_id = @run_id"
        "mcs.kind, mcs.rules_version, mcs.assumption_set, mcs.correlation_ordinal, mcs.scope_id"
        parameters
        mapRawForDbRead
        reconstitute

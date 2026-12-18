module Business.FinancialServices.MonteCarloResults.Requirement

open System
open NodaTime
open App.Utility.IAppError
open App.Utility.Result
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarloResults.ResultsContext
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Business.FinancialServices.MonteCarloResults.ResultsRows

/// amountToday is None when the Requirement is unreachable; so is a correlation's least passing amount.
type Requirement =
    { key: RequirementKey
      amountToday: float<usdToday> option
      leastPassingByCorrelation: float<usdToday> option list }

type private RequirementJson =
    { run_id: Guid
      kind: string
      rules_version: string
      assumption_set: string
      candidate: LocalDate
      search: string
      amount_today: float option
      least_passing_by_correlation: float option list }

let private toJsonRow (requirement: Requirement) : RequirementJson =
    let key = requirement.key
    { run_id = key.runId
      kind = scopeKindToString key.kind
      rules_version = key.rulesVersion
      assumption_set = key.assumptionSet
      candidate = monthToDate key.candidate
      search = searchToString key.search
      amount_today = requirement.amountToday |> Option.map float
      least_passing_by_correlation = requirement.leastPassingByCorrelation |> List.map (Option.map float) }

let persistBatch (context: ResultsContext) (requirements: Requirement list) : Result<unit, IAppError> =
    let queryStatement =
        """
        insert into montecarlo.requirement(run_id, kind, rules_version, assumption_set, candidate, search,
            amount_today, least_passing_by_correlation)
        select r.run_id, r.kind, r.rules_version, r.assumption_set, r.candidate, r.search, r.amount_today,
            r.least_passing_by_correlation
        from jsonb_to_recordset(@rows) as r(run_id uuid, kind text, rules_version text, assumption_set text,
            candidate date, search text, amount_today float8, least_passing_by_correlation float8[]);"""
    requirements |> List.map toJsonRow |> insertRows context queryStatement

let persist (context: ResultsContext) (requirement: Requirement) : Result<unit, IAppError> =
    persistBatch context [ requirement ]

let private reconstitute raw : Result<Requirement, IAppError> =
    result {
        let runId, kindStr, rulesVersion, assumptionSet, candidate, searchStr, amountToday, leastPassing = raw
        let! kind = scopeKindFromString kindStr
        let! search = searchFromString searchStr
        let key: RequirementKey =
            { runId = runId
              kind = kind
              rulesVersion = rulesVersion
              assumptionSet = assumptionSet
              candidate = dateToMonth candidate
              search = search }
        return
            { key = key
              amountToday = amountToday |> Option.map LanguagePrimitives.FloatWithMeasure<usdToday>
              leastPassingByCorrelation =
                leastPassing
                |> Array.map (Option.map LanguagePrimitives.FloatWithMeasure<usdToday>)
                |> List.ofArray }
    }

let private mapRawForDbRead (row: ResultsRowReader) =
    (row |> ResultsRowReader.getUuid "run_id"),
    (row |> ResultsRowReader.getString "kind"),
    (row |> ResultsRowReader.getString "rules_version"),
    (row |> ResultsRowReader.getString "assumption_set"),
    (row |> ResultsRowReader.getDate "candidate"),
    (row |> ResultsRowReader.getString "search"),
    (row |> ResultsRowReader.getDoubleOption "amount_today"),
    (row |> ResultsRowReader.getDoubleOptionArray "least_passing_by_correlation")

let fetchByRunId (context: ResultsContext) (runId: Guid) : Result<Requirement list, IAppError> =
    let select =
        "mcrq.run_id, mcrq.kind, mcrq.rules_version, mcrq.assumption_set, mcrq.candidate, mcrq.search, "
        + "mcrq.amount_today, mcrq.least_passing_by_correlation"
    let parameters = [ { name = "@run_id"; value = UniqueId runId } ]
    readRows
        context
        select
        "montecarlo.requirement mcrq"
        None
        "mcrq.run_id = @run_id"
        "mcrq.kind, mcrq.rules_version, mcrq.assumption_set, mcrq.candidate, mcrq.search"
        parameters
        mapRawForDbRead
        reconstitute

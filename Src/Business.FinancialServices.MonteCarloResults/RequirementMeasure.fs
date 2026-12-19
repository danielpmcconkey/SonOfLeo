module Business.FinancialServices.MonteCarloResults.RequirementMeasure

open System
open NodaTime
open App.Utility.IAppError
open App.Utility.Result
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.ExecuteReader
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarloResults.ResultsContext
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Business.FinancialServices.MonteCarloResults.ResultsRows

/// The shares measured at a Requirement under one correlation on one Future set, each with its standard error.
type RequirementMeasure =
    { requirement: RequirementKey
      correlation: float
      futureSet: FutureSetId
      bankruptShare: float
      bankruptStandardError: float
      stressFreeShare: float
      stressFreeStandardError: float
      // None when no Life on the Future set went bankrupt: there is no Years Short to take a median of.
      medianYearsShort: float option
      testFailing: bool }

type private RequirementMeasureJson =
    { run_id: Guid
      kind: string
      rules_version: string
      assumption_set: string
      candidate: LocalDate
      search: string
      correlation: float
      future_set: string
      bankrupt_share: float
      bankrupt_se: float
      stress_free_share: float
      stress_free_se: float
      median_years_short: float option
      test_failing: bool }

let private toJsonRow (measure: RequirementMeasure) : RequirementMeasureJson =
    let key = measure.requirement
    { run_id = key.runId
      kind = scopeKindToString key.kind
      rules_version = key.rulesVersion
      assumption_set = key.assumptionSet
      candidate = monthToDate key.candidate
      search = searchToString key.search
      correlation = measure.correlation
      future_set = futureSetToString measure.futureSet
      bankrupt_share = measure.bankruptShare
      bankrupt_se = measure.bankruptStandardError
      stress_free_share = measure.stressFreeShare
      stress_free_se = measure.stressFreeStandardError
      median_years_short = measure.medianYearsShort
      test_failing = measure.testFailing }

let persistBatch (context: ResultsContext) (measures: RequirementMeasure list) : Result<unit, IAppError> =
    let queryStatement =
        """
        insert into montecarlo.requirement_measure(run_id, kind, rules_version, assumption_set, candidate, search,
            correlation, future_set, bankrupt_share, bankrupt_se, stress_free_share, stress_free_se,
            median_years_short, test_failing)
        select r.run_id, r.kind, r.rules_version, r.assumption_set, r.candidate, r.search, r.correlation,
            r.future_set, r.bankrupt_share, r.bankrupt_se, r.stress_free_share, r.stress_free_se,
            r.median_years_short, r.test_failing
        from jsonb_to_recordset(@rows) as r(run_id uuid, kind text, rules_version text, assumption_set text,
            candidate date, search text, correlation float8, future_set text, bankrupt_share float8,
            bankrupt_se float8, stress_free_share float8, stress_free_se float8, median_years_short float8,
            test_failing boolean);"""
    measures |> List.map toJsonRow |> insertRows context queryStatement

let persist (context: ResultsContext) (measure: RequirementMeasure) : Result<unit, IAppError> =
    persistBatch context [ measure ]

let private reconstitute raw : Result<RequirementMeasure, IAppError> =
    result {
        let runId, kindStr, rulesVersion, assumptionSet, candidate, searchStr, correlation, futureSetStr,
            bankruptShare, bankruptSe, stressFreeShare, stressFreeSe, medianYearsShort, testFailing = raw
        let! kind = scopeKindFromString kindStr
        let! search = searchFromString searchStr
        let! futureSet = futureSetFromString futureSetStr
        let key: RequirementKey =
            { runId = runId
              kind = kind
              rulesVersion = rulesVersion
              assumptionSet = assumptionSet
              candidate = dateToMonth candidate
              search = search }
        return
            { requirement = key
              correlation = correlation
              futureSet = futureSet
              bankruptShare = bankruptShare
              bankruptStandardError = bankruptSe
              stressFreeShare = stressFreeShare
              stressFreeStandardError = stressFreeSe
              medianYearsShort = medianYearsShort
              testFailing = testFailing }
    }

let private mapRawForDbRead (row: RowReader) =
    (row |> RowReader.getUuid "run_id"),
    (row |> RowReader.getString "kind"),
    (row |> RowReader.getString "rules_version"),
    (row |> RowReader.getString "assumption_set"),
    (row |> RowReader.getDate "candidate"),
    (row |> RowReader.getString "search"),
    (row |> RowReader.getDouble "correlation"),
    (row |> RowReader.getString "future_set"),
    (row |> RowReader.getDouble "bankrupt_share"),
    (row |> RowReader.getDouble "bankrupt_se"),
    (row |> RowReader.getDouble "stress_free_share"),
    (row |> RowReader.getDouble "stress_free_se"),
    (row |> RowReader.getDoubleOption "median_years_short"),
    (row |> RowReader.getBool "test_failing")

let fetchByRunId (context: ResultsContext) (runId: Guid) : Result<RequirementMeasure list, IAppError> =
    let select =
        "mcrm.run_id, mcrm.kind, mcrm.rules_version, mcrm.assumption_set, mcrm.candidate, mcrm.search, "
        + "mcrm.correlation, mcrm.future_set, mcrm.bankrupt_share, mcrm.bankrupt_se, mcrm.stress_free_share, "
        + "mcrm.stress_free_se, mcrm.median_years_short, mcrm.test_failing"
    let parameters = [ { name = "@run_id"; value = UniqueId runId } ]
    readRows
        context
        select
        "montecarlo.requirement_measure mcrm"
        None
        "mcrm.run_id = @run_id"
        "mcrm.kind, mcrm.rules_version, mcrm.assumption_set, mcrm.candidate, mcrm.search, mcrm.correlation, mcrm.future_set"
        parameters
        mapRawForDbRead
        reconstitute

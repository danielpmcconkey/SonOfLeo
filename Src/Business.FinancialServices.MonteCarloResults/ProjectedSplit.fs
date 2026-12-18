module Business.FinancialServices.MonteCarloResults.ProjectedSplit

open System
open NodaTime
open App.Utility.IAppError
open App.Utility.Result
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarloResults.ResultsContext
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Business.FinancialServices.MonteCarloResults.ResultsRows

type ProjectedSplit =
    { runId: Guid
      kind: ScopeKind
      rulesVersion: string
      assumptionSet: string
      candidate: Month.Month
      availableToday: float<usdToday>
      lockedToday: float<usdToday>
      medianN: int }

type private ProjectedSplitJson =
    { run_id: Guid
      kind: string
      rules_version: string
      assumption_set: string
      candidate: LocalDate
      available_today: float
      locked_today: float
      median_n: int }

let private toJsonRow (split: ProjectedSplit) : ProjectedSplitJson =
    { run_id = split.runId
      kind = scopeKindToString split.kind
      rules_version = split.rulesVersion
      assumption_set = split.assumptionSet
      candidate = monthToDate split.candidate
      available_today = float split.availableToday
      locked_today = float split.lockedToday
      median_n = split.medianN }

let persistBatch (context: ResultsContext) (splits: ProjectedSplit list) : Result<unit, IAppError> =
    let queryStatement =
        """
        insert into montecarlo.projected_split(run_id, kind, rules_version, assumption_set, candidate,
            available_today, locked_today, median_n)
        select r.run_id, r.kind, r.rules_version, r.assumption_set, r.candidate, r.available_today, r.locked_today,
            r.median_n
        from jsonb_to_recordset(@rows) as r(run_id uuid, kind text, rules_version text, assumption_set text,
            candidate date, available_today float8, locked_today float8, median_n int);"""
    splits |> List.map toJsonRow |> insertRows context queryStatement

let persist (context: ResultsContext) (split: ProjectedSplit) : Result<unit, IAppError> = persistBatch context [ split ]

let private reconstitute raw : Result<ProjectedSplit, IAppError> =
    result {
        let runId, kindStr, rulesVersion, assumptionSet, candidate, availableToday, lockedToday, medianN = raw
        let! kind = scopeKindFromString kindStr
        return
            { runId = runId
              kind = kind
              rulesVersion = rulesVersion
              assumptionSet = assumptionSet
              candidate = dateToMonth candidate
              availableToday = LanguagePrimitives.FloatWithMeasure<usdToday> availableToday
              lockedToday = LanguagePrimitives.FloatWithMeasure<usdToday> lockedToday
              medianN = medianN }
    }

let private mapRawForDbRead (row: ResultsRowReader) =
    (row |> ResultsRowReader.getUuid "run_id"),
    (row |> ResultsRowReader.getString "kind"),
    (row |> ResultsRowReader.getString "rules_version"),
    (row |> ResultsRowReader.getString "assumption_set"),
    (row |> ResultsRowReader.getDate "candidate"),
    (row |> ResultsRowReader.getDouble "available_today"),
    (row |> ResultsRowReader.getDouble "locked_today"),
    (row |> ResultsRowReader.getInt "median_n")

let fetchByRunId (context: ResultsContext) (runId: Guid) : Result<ProjectedSplit list, IAppError> =
    let select =
        "mcps.run_id, mcps.kind, mcps.rules_version, mcps.assumption_set, mcps.candidate, mcps.available_today, "
        + "mcps.locked_today, mcps.median_n"
    let parameters = [ { name = "@run_id"; value = UniqueId runId } ]
    readRows
        context
        select
        "montecarlo.projected_split mcps"
        None
        "mcps.run_id = @run_id"
        "mcps.kind, mcps.rules_version, mcps.assumption_set, mcps.candidate"
        parameters
        mapRawForDbRead
        reconstitute

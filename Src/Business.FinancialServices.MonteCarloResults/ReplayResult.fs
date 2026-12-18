module Business.FinancialServices.MonteCarloResults.ReplayResult

open System
open NodaTime
open App.Utility.IAppError
open App.Utility.Result
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarloResults.ResultsContext
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Business.FinancialServices.MonteCarloResults.ResultsRows

/// One historical replay at an amount of a Requirement's search: the Life starting at startMonth's history.
type ReplayResult =
    { requirement: RequirementKey
      amountToday: float<usdToday>
      startMonth: Month.Month
      passed: bool
      bankruptcy: Bankruptcy option
      windowMonths: int
      fundedRatioAtWindowEnd: StoredFundedRatio }

type private ReplayResultJson =
    { run_id: Guid
      kind: string
      rules_version: string
      assumption_set: string
      candidate: LocalDate
      search: string
      amount_today: float
      start_month: LocalDate
      passed: bool
      bankrupt_month: LocalDate option
      years_short: float option
      window_months: int
      funded_ratio_at_window_end: float option
      fully_funded_at_window_end: bool }

let private toJsonRow (replay: ReplayResult) : ReplayResultJson =
    let key = replay.requirement
    { run_id = key.runId
      kind = scopeKindToString key.kind
      rules_version = key.rulesVersion
      assumption_set = key.assumptionSet
      candidate = monthToDate key.candidate
      search = searchToString key.search
      amount_today = float replay.amountToday
      start_month = monthToDate replay.startMonth
      passed = replay.passed
      bankrupt_month = replay.bankruptcy |> Option.map (fun (b: Bankruptcy) -> monthToDate b.month)
      years_short = replay.bankruptcy |> Option.map (fun (b: Bankruptcy) -> b.yearsShort)
      window_months = replay.windowMonths
      funded_ratio_at_window_end = fundedRatioToColumn replay.fundedRatioAtWindowEnd
      fully_funded_at_window_end = (replay.fundedRatioAtWindowEnd = FullyFunded) }

let persistBatch (context: ResultsContext) (replays: ReplayResult list) : Result<unit, IAppError> =
    let queryStatement =
        """
        insert into montecarlo.replay_result(run_id, kind, rules_version, assumption_set, candidate, search,
            amount_today, start_month, passed, bankrupt_month, years_short, window_months,
            funded_ratio_at_window_end, fully_funded_at_window_end)
        select r.run_id, r.kind, r.rules_version, r.assumption_set, r.candidate, r.search, r.amount_today,
            r.start_month, r.passed, r.bankrupt_month, r.years_short, r.window_months,
            r.funded_ratio_at_window_end, r.fully_funded_at_window_end
        from jsonb_to_recordset(@rows) as r(run_id uuid, kind text, rules_version text, assumption_set text,
            candidate date, search text, amount_today float8, start_month date, passed boolean, bankrupt_month date,
            years_short float8, window_months int, funded_ratio_at_window_end float8,
            fully_funded_at_window_end boolean);"""
    replays |> List.map toJsonRow |> insertRows context queryStatement

let persist (context: ResultsContext) (replay: ReplayResult) : Result<unit, IAppError> = persistBatch context [ replay ]

let private reconstitute raw : Result<ReplayResult, IAppError> =
    result {
        let runId, kindStr, rulesVersion, assumptionSet, candidate, searchStr, amountToday, startMonth, passed,
            bankruptMonth, yearsShort, windowMonths, fundedRatio, fullyFunded = raw
        let! kind = scopeKindFromString kindStr
        let! search = searchFromString searchStr
        let! bankruptcy = bankruptcyFromColumns "replay_result" bankruptMonth yearsShort
        let! fundedRatioAtWindowEnd = fundedRatioFromColumns "replay_result" fundedRatio fullyFunded
        let key: RequirementKey =
            { runId = runId
              kind = kind
              rulesVersion = rulesVersion
              assumptionSet = assumptionSet
              candidate = dateToMonth candidate
              search = search }
        return
            { requirement = key
              amountToday = LanguagePrimitives.FloatWithMeasure<usdToday> amountToday
              startMonth = dateToMonth startMonth
              passed = passed
              bankruptcy = bankruptcy
              windowMonths = windowMonths
              fundedRatioAtWindowEnd = fundedRatioAtWindowEnd }
    }

let private mapRawForDbRead (row: ResultsRowReader) =
    (row |> ResultsRowReader.getUuid "run_id"),
    (row |> ResultsRowReader.getString "kind"),
    (row |> ResultsRowReader.getString "rules_version"),
    (row |> ResultsRowReader.getString "assumption_set"),
    (row |> ResultsRowReader.getDate "candidate"),
    (row |> ResultsRowReader.getString "search"),
    (row |> ResultsRowReader.getDouble "amount_today"),
    (row |> ResultsRowReader.getDate "start_month"),
    (row |> ResultsRowReader.getBool "passed"),
    (row |> ResultsRowReader.getDateOption "bankrupt_month"),
    (row |> ResultsRowReader.getDoubleOption "years_short"),
    (row |> ResultsRowReader.getInt "window_months"),
    (row |> ResultsRowReader.getDoubleOption "funded_ratio_at_window_end"),
    (row |> ResultsRowReader.getBool "fully_funded_at_window_end")

let fetchByRunId (context: ResultsContext) (runId: Guid) : Result<ReplayResult list, IAppError> =
    let select =
        "mcrr.run_id, mcrr.kind, mcrr.rules_version, mcrr.assumption_set, mcrr.candidate, mcrr.search, "
        + "mcrr.amount_today, mcrr.start_month, mcrr.passed, mcrr.bankrupt_month, mcrr.years_short, "
        + "mcrr.window_months, mcrr.funded_ratio_at_window_end, mcrr.fully_funded_at_window_end"
    let parameters = [ { name = "@run_id"; value = UniqueId runId } ]
    readRows
        context
        select
        "montecarlo.replay_result mcrr"
        None
        "mcrr.run_id = @run_id"
        "mcrr.kind, mcrr.rules_version, mcrr.assumption_set, mcrr.candidate, mcrr.search, mcrr.amount_today, mcrr.start_month"
        parameters
        mapRawForDbRead
        reconstitute

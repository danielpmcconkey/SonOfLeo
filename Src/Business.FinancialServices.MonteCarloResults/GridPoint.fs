module Business.FinancialServices.MonteCarloResults.GridPoint

open System
open NodaTime
open App.Utility.IAppError
open App.Utility.Result
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.ExecuteReader
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarloResults.ResultsContext
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Business.FinancialServices.MonteCarloResults.ResultsRows

type GridPoint =
    { scopeId: Guid
      candidate: Month.Month
      search: SearchKind
      amountToday: float<usdToday>
      passed: bool
      decidedBy: DecidedBy
      livesEvaluated: int
      bankruptCount: int
      stressFreeCount: int
      // Each Life's outcome, Lives 1 to livesEvaluated; None for a point stored before they were kept.
      bankruptLives: LifeBits.LifeBits option
      stressFreeLives: LifeBits.LifeBits option }

type private GridPointJson =
    { scope_id: Guid
      candidate: LocalDate
      search: string
      amount_today: float
      passed: bool
      decided_by: string
      lives_evaluated: int
      bankrupt_count: int
      stress_free_count: int
      bankrupt_lives: string option
      stress_free_lives: string option }

let private toJsonRow (point: GridPoint) : GridPointJson =
    { scope_id = point.scopeId
      candidate = monthToDate point.candidate
      search = searchToString point.search
      amount_today = float point.amountToday
      passed = point.passed
      decided_by = decidedByToString point.decidedBy
      lives_evaluated = point.livesEvaluated
      bankrupt_count = point.bankruptCount
      stress_free_count = point.stressFreeCount
      bankrupt_lives = point.bankruptLives |> Option.map LifeBits.toBase64
      stress_free_lives = point.stressFreeLives |> Option.map LifeBits.toBase64 }

let persistBatch (context: ResultsContext) (points: GridPoint list) : Result<unit, IAppError> =
    let queryStatement =
        """
        insert into montecarlo.grid_point(scope_id, candidate, search, amount_today, passed, decided_by,
            lives_evaluated, bankrupt_count, stress_free_count, bankrupt_lives, stress_free_lives)
        select r.scope_id, r.candidate, r.search, r.amount_today, r.passed, r.decided_by, r.lives_evaluated,
            r.bankrupt_count, r.stress_free_count, decode(r.bankrupt_lives, 'base64'), decode(r.stress_free_lives, 'base64')
        from jsonb_to_recordset(@rows) as r(scope_id uuid, candidate date, search text, amount_today float8,
            passed boolean, decided_by text, lives_evaluated int, bankrupt_count int, stress_free_count int,
            bankrupt_lives text, stress_free_lives text);"""
    points |> List.map toJsonRow |> insertRows context queryStatement

let persist (context: ResultsContext) (point: GridPoint) : Result<unit, IAppError> = persistBatch context [ point ]

let private reconstitute raw : Result<GridPoint, IAppError> =
    result {
        let scopeId, candidate, searchStr, amountToday, passed, decidedByStr, livesEvaluated, bankruptCount,
            stressFreeCount, bankruptLives, stressFreeLives = raw
        let! search = searchFromString searchStr
        let! decidedBy = decidedByFromString decidedByStr
        return
            { scopeId = scopeId
              candidate = dateToMonth candidate
              search = search
              amountToday = LanguagePrimitives.FloatWithMeasure<usdToday> amountToday
              passed = passed
              decidedBy = decidedBy
              livesEvaluated = livesEvaluated
              bankruptCount = bankruptCount
              stressFreeCount = stressFreeCount
              bankruptLives = bankruptLives |> Option.map (LifeBits.ofBase64 livesEvaluated)
              stressFreeLives = stressFreeLives |> Option.map (LifeBits.ofBase64 livesEvaluated) }
    }

let private mapRawForDbRead (row: RowReader) =
    (row |> RowReader.getUuid "scope_id"),
    (row |> RowReader.getDate "candidate"),
    (row |> RowReader.getString "search"),
    (row |> RowReader.getDouble "amount_today"),
    (row |> RowReader.getBool "passed"),
    (row |> RowReader.getString "decided_by"),
    (row |> RowReader.getInt "lives_evaluated"),
    (row |> RowReader.getInt "bankrupt_count"),
    (row |> RowReader.getInt "stress_free_count"),
    (row |> RowReader.getStringOption "bankrupt_lives"),
    (row |> RowReader.getStringOption "stress_free_lives")

let fetchByRunId (context: ResultsContext) (runId: Guid) : Result<GridPoint list, IAppError> =
    let select =
        "mcgp.scope_id, mcgp.candidate, mcgp.search, mcgp.amount_today, mcgp.passed, mcgp.decided_by, "
        + "mcgp.lives_evaluated, mcgp.bankrupt_count, mcgp.stress_free_count, "
        + "encode(mcgp.bankrupt_lives, 'base64') as bankrupt_lives, encode(mcgp.stress_free_lives, 'base64') as stress_free_lives"
    let parameters = [ { name = "@run_id"; value = UniqueId runId } ]
    readRows
        context
        select
        "montecarlo.grid_point mcgp"
        (Some [ "join montecarlo.run_scope mcs on mcs.scope_id = mcgp.scope_id" ])
        "mcs.run_id = @run_id"
        "mcgp.scope_id, mcgp.candidate, mcgp.search, mcgp.amount_today"
        parameters
        mapRawForDbRead
        reconstitute

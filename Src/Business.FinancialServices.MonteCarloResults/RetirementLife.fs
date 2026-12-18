module Business.FinancialServices.MonteCarloResults.RetirementLife

open System
open NodaTime
open App.Utility.IAppError
open App.Utility.Result
open App.Utility.Json
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarloResults.MonteCarloResultsError
open Business.FinancialServices.MonteCarloResults.ResultsContext
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Business.FinancialServices.MonteCarloResults.ResultsRows

/// One Retirement Life's whole record, kept for a Life the report shows. Year-end values are nominal.
type RetirementLife =
    { retirementLifeId: Guid
      runId: Guid
      purpose: LifePurpose
      scopeId: Guid
      futureSet: FutureSetId
      n: int
      candidate: Month.Month
      availableToday: float<usdToday>
      lockedToday: float<usdToday>
      bankruptcy: Bankruptcy option
      lowestFundedRatio: StoredFundedRatio
      lowestFundedRatioMonth: Month.Month
      stressFree: bool
      forcedEquitySales: ForcedEquitySale list
      yearEnds: YearEndRecord list }

type private ForcedEquitySaleJson = { month: LocalDate; amount: float }

type private RetirementLifeJson =
    { retirement_life_id: Guid
      run_id: Guid
      purpose: string
      scope_id: Guid
      future_set: string
      n: int
      candidate: LocalDate
      available_today: float
      locked_today: float
      bankrupt: bool
      bankrupt_month: LocalDate option
      years_short: float option
      lowest_funded_ratio: float option
      fully_funded: bool
      lowest_funded_ratio_month: LocalDate
      stress_free: bool
      forced_equity_sales: ForcedEquitySaleJson list
      year_end_year: int list
      year_end_portfolio: float list
      year_end_countable: float list
      year_end_cumulative_inflation: float list
      year_taxes: float list
      year_healthcare: float list
      year_credit: float list }

let private toJsonRow (life: RetirementLife) : RetirementLifeJson =
    let yearEnds (value: YearEndRecord -> float) = life.yearEnds |> List.map value
    { retirement_life_id = life.retirementLifeId
      run_id = life.runId
      purpose = lifePurposeToString life.purpose
      scope_id = life.scopeId
      future_set = futureSetToString life.futureSet
      n = life.n
      candidate = monthToDate life.candidate
      available_today = float life.availableToday
      locked_today = float life.lockedToday
      bankrupt = life.bankruptcy.IsSome
      bankrupt_month = life.bankruptcy |> Option.map (fun (b: Bankruptcy) -> monthToDate b.month)
      years_short = life.bankruptcy |> Option.map (fun (b: Bankruptcy) -> b.yearsShort)
      lowest_funded_ratio = fundedRatioToColumn life.lowestFundedRatio
      fully_funded = (life.lowestFundedRatio = FullyFunded)
      lowest_funded_ratio_month = monthToDate life.lowestFundedRatioMonth
      stress_free = life.stressFree
      forced_equity_sales =
        life.forcedEquitySales
        |> List.map (fun (sale: ForcedEquitySale) -> { month = monthToDate sale.month; amount = float sale.amount })
      year_end_year = life.yearEnds |> List.map (fun (y: YearEndRecord) -> y.year)
      year_end_portfolio = yearEnds (fun y -> float y.portfolio)
      year_end_countable = yearEnds (fun y -> float y.countableWealth)
      year_end_cumulative_inflation = yearEnds (fun y -> y.cumulativeInflation)
      year_taxes = yearEnds (fun y -> float y.taxes)
      year_healthcare = yearEnds (fun y -> float y.healthcare)
      year_credit = yearEnds (fun y -> float y.premiumTaxCredit) }

let persistBatch (context: ResultsContext) (lives: RetirementLife list) : Result<unit, IAppError> =
    let queryStatement =
        """
        insert into montecarlo.retirement_life(retirement_life_id, run_id, purpose, scope_id, future_set, n,
            candidate, available_today, locked_today, bankrupt, bankrupt_month, years_short, lowest_funded_ratio,
            fully_funded, lowest_funded_ratio_month, stress_free, forced_equity_sales, year_end_year,
            year_end_portfolio, year_end_countable, year_end_cumulative_inflation, year_taxes, year_healthcare,
            year_credit)
        select r.retirement_life_id, r.run_id, r.purpose, r.scope_id, r.future_set, r.n, r.candidate,
            r.available_today, r.locked_today, r.bankrupt, r.bankrupt_month, r.years_short, r.lowest_funded_ratio,
            r.fully_funded, r.lowest_funded_ratio_month, r.stress_free, r.forced_equity_sales, r.year_end_year,
            r.year_end_portfolio, r.year_end_countable, r.year_end_cumulative_inflation, r.year_taxes,
            r.year_healthcare, r.year_credit
        from jsonb_to_recordset(@rows) as r(retirement_life_id uuid, run_id uuid, purpose text, scope_id uuid,
            future_set text, n int, candidate date, available_today float8, locked_today float8, bankrupt boolean,
            bankrupt_month date, years_short float8, lowest_funded_ratio float8, fully_funded boolean,
            lowest_funded_ratio_month date, stress_free boolean, forced_equity_sales jsonb, year_end_year int[],
            year_end_portfolio float8[], year_end_countable float8[], year_end_cumulative_inflation float8[],
            year_taxes float8[], year_healthcare float8[], year_credit float8[]);"""
    lives |> List.map toJsonRow |> insertRows context queryStatement

let persist (context: ResultsContext) (life: RetirementLife) : Result<unit, IAppError> = persistBatch context [ life ]

let private forcedEquitySalesFromJson (lifeId: Guid) (json: string) : Result<ForcedEquitySale list, IAppError> =
    Json.fromJson<ForcedEquitySaleJson list> json
    |> Result.mapError (fun e -> ResultsForcedEquitySalesUnreadable(lifeId, e.ToMessage()) :> IAppError)
    |> Result.map (
        List.map (fun (sale: ForcedEquitySaleJson) ->
            { month = dateToMonth sale.month; amount = LanguagePrimitives.FloatWithMeasure<usd> sale.amount }))

let private yearEndsFromColumns
    (years: int[])
    (portfolio: float[])
    (countable: float[])
    (cumulativeInflation: float[])
    (taxes: float[])
    (healthcare: float[])
    (credit: float[])
    : Result<YearEndRecord list, IAppError> =
    let lengths = [ portfolio; countable; cumulativeInflation; taxes; healthcare; credit ] |> List.map Array.length
    if lengths |> List.exists (fun length -> length <> years.Length) then
        Error(ResultsStoredRowInconsistent("retirement_life", "its year-end arrays differ in length"))
    else
        let usd (value: float) = LanguagePrimitives.FloatWithMeasure<usd> value
        years
        |> Array.mapi (fun i year ->
            { year = year
              portfolio = usd portfolio[i]
              countableWealth = usd countable[i]
              cumulativeInflation = cumulativeInflation[i]
              taxes = usd taxes[i]
              healthcare = usd healthcare[i]
              premiumTaxCredit = usd credit[i] })
        |> List.ofArray
        |> Ok

let private reconstitute raw : Result<RetirementLife, IAppError> =
    result {
        let lifeId, runId, purposeStr, scopeId, futureSetStr, n, candidate, availableToday, lockedToday, bankrupt,
            bankruptMonth, yearsShort, lowestFundedRatio, fullyFunded, lowestFundedRatioMonth, stressFree,
            forcedEquitySalesJson, years, portfolio, countable, cumulativeInflation, taxes, healthcare, credit = raw
        let! purpose = lifePurposeFromString purposeStr
        let! futureSet = futureSetFromString futureSetStr
        let! bankruptcy = bankruptcyFromColumns "retirement_life" bankruptMonth yearsShort
        do!
            if bankrupt = bankruptcy.IsSome then Ok()
            else Error(ResultsStoredRowInconsistent("retirement_life", "bankrupt disagrees with its bankruptcy month"))
        let! lowest = fundedRatioFromColumns "retirement_life" lowestFundedRatio fullyFunded
        let! forcedEquitySales = forcedEquitySalesFromJson lifeId forcedEquitySalesJson
        let! yearEnds = yearEndsFromColumns years portfolio countable cumulativeInflation taxes healthcare credit
        return
            { retirementLifeId = lifeId
              runId = runId
              purpose = purpose
              scopeId = scopeId
              futureSet = futureSet
              n = n
              candidate = dateToMonth candidate
              availableToday = LanguagePrimitives.FloatWithMeasure<usdToday> availableToday
              lockedToday = LanguagePrimitives.FloatWithMeasure<usdToday> lockedToday
              bankruptcy = bankruptcy
              lowestFundedRatio = lowest
              lowestFundedRatioMonth = dateToMonth lowestFundedRatioMonth
              stressFree = stressFree
              forcedEquitySales = forcedEquitySales
              yearEnds = yearEnds }
    }

let private mapRawForDbRead (row: ResultsRowReader) =
    (row |> ResultsRowReader.getUuid "retirement_life_id"),
    (row |> ResultsRowReader.getUuid "run_id"),
    (row |> ResultsRowReader.getString "purpose"),
    (row |> ResultsRowReader.getUuid "scope_id"),
    (row |> ResultsRowReader.getString "future_set"),
    (row |> ResultsRowReader.getInt "n"),
    (row |> ResultsRowReader.getDate "candidate"),
    (row |> ResultsRowReader.getDouble "available_today"),
    (row |> ResultsRowReader.getDouble "locked_today"),
    (row |> ResultsRowReader.getBool "bankrupt"),
    (row |> ResultsRowReader.getDateOption "bankrupt_month"),
    (row |> ResultsRowReader.getDoubleOption "years_short"),
    (row |> ResultsRowReader.getDoubleOption "lowest_funded_ratio"),
    (row |> ResultsRowReader.getBool "fully_funded"),
    (row |> ResultsRowReader.getDate "lowest_funded_ratio_month"),
    (row |> ResultsRowReader.getBool "stress_free"),
    (row |> ResultsRowReader.getString "forced_equity_sales"),
    (row |> ResultsRowReader.getIntArray "year_end_year"),
    (row |> ResultsRowReader.getDoubleArray "year_end_portfolio"),
    (row |> ResultsRowReader.getDoubleArray "year_end_countable"),
    (row |> ResultsRowReader.getDoubleArray "year_end_cumulative_inflation"),
    (row |> ResultsRowReader.getDoubleArray "year_taxes"),
    (row |> ResultsRowReader.getDoubleArray "year_healthcare"),
    (row |> ResultsRowReader.getDoubleArray "year_credit")

let fetchByRunId (context: ResultsContext) (runId: Guid) : Result<RetirementLife list, IAppError> =
    let select =
        "mcrl.retirement_life_id, mcrl.run_id, mcrl.purpose, mcrl.scope_id, mcrl.future_set, mcrl.n, "
        + "mcrl.candidate, mcrl.available_today, mcrl.locked_today, mcrl.bankrupt, mcrl.bankrupt_month, "
        + "mcrl.years_short, mcrl.lowest_funded_ratio, mcrl.fully_funded, mcrl.lowest_funded_ratio_month, "
        + "mcrl.stress_free, mcrl.forced_equity_sales, mcrl.year_end_year, mcrl.year_end_portfolio, "
        + "mcrl.year_end_countable, mcrl.year_end_cumulative_inflation, mcrl.year_taxes, mcrl.year_healthcare, "
        + "mcrl.year_credit"
    let parameters = [ { name = "@run_id"; value = UniqueId runId } ]
    readRows
        context
        select
        "montecarlo.retirement_life mcrl"
        None
        "mcrl.run_id = @run_id"
        "mcrl.purpose, mcrl.candidate, mcrl.scope_id, mcrl.future_set, mcrl.n, mcrl.retirement_life_id"
        parameters
        mapRawForDbRead
        reconstitute

module Business.FinancialServices.MonteCarlo.ProjectionLife

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.Availability
open Business.FinancialServices.MonteCarlo.RunTables
open Business.FinancialServices.MonteCarlo.LifeState
open Business.FinancialServices.MonteCarlo.InitialState

/// An account's facts for availability. Under a policy that rolls the Roth employer plan into the Roth IRA at the
/// Retirement Date, that plan is judged as the Roth IRA it becomes.
let accountFacts (ctx: Context) (account: int) : AccountFacts =
    let entry = ctx.runTables.accounts[account]
    let ownerBirthdate =
        match entry.owner with
        | OwnedBy role -> (person role ctx.household).birthdate
        | Household -> (primary ctx.household).birthdate
    let rolled = (configuration ctx.household).policy.rollRothEmployerPlanAtRetirement
    { kind = if entry.kind = RothEmployerPlan && rolled then RothIra else entry.kind
      ownerBirthdate = ownerBirthdate
      isPrimarysLastEmployerPlan = entry.isPrimarysLastEmployerPlan
      permitsPartialWithdrawalsAfterSeparation = entry.permitsPartialWithdrawalsAfterSeparation }

/// Available funds for a Retirement Date in the state: household cash, every available account, and a Roth account's
/// contribution basis up to its balance where only that is available.
let availableFunds (ctx: Context) (retirementDate: Month.Month) (s: LifeState) : float<usd> =
    let primaryBirthdate = (primary ctx.household).birthdate
    let mutable total = householdCash s
    for account in 0 .. ctx.runTables.accounts.Length - 1 do
        let balance = accountBalance account s
        match classify ctx.ruleOf55Age primaryBirthdate retirementDate retirementDate (accountFacts ctx account) with
        | Available -> total <- total + balance
        | ContributionBasisOnly -> total <- total + max 0.0<usd> (min (contributionBasis account s) balance)
        | Locked
        | NotCountable -> ()
    total

type ProjectionOutput =
    { record: ProjectionRecord
      // The state at the first of each candidate month, from the record's first candidate.
      snapshots: float[][] }

/// The first candidate a Projection Life can record: the search start, or the as-of month when that is later.
let firstCandidate (ctx: Context) : Month.Month =
    let start = searchStart ctx.household
    let asOfMonth = firstMonth ctx.household
    if start < asOfMonth then asOfMonth else start

/// Projection Life n: the Future lived from the as-of month to the search end with the primary Person working in
/// every month, recording at the first of each candidate month (before its step) the whole state, available funds,
/// countable wealth and cumulative inflation.
let run (ctx: Context) (future: Future) (tables: FutureTables) (n: int) : Result<ProjectionOutput, MonteCarloError> =
    let asOfMonth = firstMonth ctx.household
    let last = searchEnd ctx.household
    let first = firstCandidate ctx
    let steps = Month.monthsFrom asOfMonth last
    let covered () =
        $"{Month.toString future.firstMonth} to {Month.toString (future.firstMonth |> Month.addMonths (future.months - 1))}"
    if future.firstMonth <> asOfMonth || tables.firstMonth <> asOfMonth || future.months < steps then
        Error(WorkingLifeFutureTooShort(Month.toString asOfMonth, Month.toString (last |> Month.addMonths -1), covered ()))
    else
        let candidates = Month.monthsFrom first last + 1
        let snapshots = Array.zeroCreate candidates
        let available = Array.zeroCreate candidates
        let countable = Array.zeroCreate candidates
        let inflation = Array.zeroCreate candidates
        let record (month: Month.Month) (s: LifeState) =
            let k = Month.monthsFrom first month
            if k >= 0 then
                snapshots[k] <- snapshot s
                available[k] <- availableFunds ctx month s
                countable[k] <- countableWealth s
                inflation[k] <- tables.cumulativeInflation[Month.monthsFrom asOfMonth month]
        let rec live (month: Month.Month) (s: LifeState) =
            record month s
            if month >= last then
                Ok()
            else
                match WorkingLife.step ctx future tables month s with
                | Error e -> Error e
                | Ok _ -> live (month |> Month.addMonths 1) s
        InitialState.create ctx tables.rulesYears[0]
        |> Result.bind (fun s -> live asOfMonth s)
        |> Result.map (fun () ->
            { record =
                { firstCandidate = first
                  availableFunds = available
                  countableWealth = countable
                  cumulativeInflation = inflation
                  snapshot = SnapshotHandle n }
              snapshots = snapshots })

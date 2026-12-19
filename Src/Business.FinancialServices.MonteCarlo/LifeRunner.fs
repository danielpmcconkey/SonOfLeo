module Business.FinancialServices.MonteCarlo.LifeRunner

open System.Collections.Concurrent
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.AssumptionSet
open Business.FinancialServices.MonteCarlo.MarketHistory
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.FutureGenerators
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.InitialState
open Business.FinancialServices.MonteCarlo.RetirementMonth

/// What the Run gives the Lives: a context per rules version, its Assumption Sets, the Historical Assumption Set (whose
/// income yields split a replay's brokerage income) and the market history.
type RunnerInputs =
    { contexts: Map<string, Context>
      assumptionSets: AssumptionSet list
      historicalSet: AssumptionSet
      marketHistory: MarketHistory }

/// The Projection Lives a Retirement Life starts from: the main search and its Social Security and spouse's income
/// sensitivities share the baseline's; parameter uncertainty has its own.
let projectionVariant (variant: ScopeVariant) : ScopeVariant =
    match variant with
    | ParameterUncertainty -> ParameterUncertainty
    | Baseline
    | ScheduledSocialSecurity
    | SpouseIncome -> Baseline

let contextFor (inputs: RunnerInputs) (scope: Scope) : Result<Context, MonteCarloError> =
    match inputs.contexts |> Map.tryFind scope.rulesVersion with
    | Some ctx -> Ok ctx
    | None -> Error(LifeRunnerRulesVersionUnknown scope.rulesVersion)

let assumptionSetFor (inputs: RunnerInputs) (scope: Scope) : Result<AssumptionSet, MonteCarloError> =
    match inputs.assumptionSets |> List.tryFind (fun s -> s.name = scope.assumptionSet) with
    | Some set -> Ok set
    | None -> Error(LifeRunnerAssumptionSetUnknown scope.assumptionSet)

/// Future n of the set under the scope's Assumption Set, correlation and switches, from the as-of month to the Horizon,
/// with its tables.
let futureFor
    (ctx: Context)
    (set: AssumptionSet)
    (scope: Scope)
    (futureSet: FutureSetId)
    (n: int)
    : Result<Future * FutureTables, MonteCarloError> =
    let c = configuration ctx.household
    let asOf = firstMonth ctx.household
    let settings: LognormalSettings =
        { firstMonth = asOf
          asOfInflation = c.economy.inflationAtAsOf
          stockBondCorrelation = scope.stockBondCorrelation
          fatTailDegreesOfFreedom = if c.test.fatTails then Some c.test.degreesOfFreedom else None
          parameterUncertainty =
            if projectionVariant scope.variant = ParameterUncertainty then
                Some
                    { stockSd = c.test.parameterUncertaintySd.stocks
                      bondSd = c.test.parameterUncertaintySd.bonds }
            else
                None }
    let months = Month.monthsFrom asOf ctx.runTables.lastMonth + 1
    result {
        let! generator = LognormalGenerator.create set settings
        let! future = LognormalGenerator.generate futureSet n months generator
        let! tables = FutureTables.build ctx.settings ctx.rules c.economy.inflationAtAsOf future
        return future, tables
    }

/// A replay's Future: the starting Projection Life's Future to the candidate, then history from the replay start month
/// for as many months as it holds, to the Horizon at most; its tables carry the stock index, its Peak and inflation on
/// through the join. Where history ends before the Horizon the Future continues on the expected path, so that the
/// rules values and plans of the year history ends in can be projected; the Life lives only through history's last
/// month, which is returned with them.
let replayFuture
    (inputs: RunnerInputs)
    (ctx: Context)
    (path: DeterministicPath.DeterministicPath)
    (projection: Future)
    (startMonth: Month.Month)
    (candidate: Month.Month)
    : Result<Future * FutureTables * Month.Month, MonteCarloError> =
    let c = configuration ctx.household
    let months = Month.monthsFrom candidate ctx.runTables.lastMonth + 1
    result {
        let! generator = HistoricalReplayGenerator.create inputs.marketHistory inputs.historicalSet startMonth candidate
        let history = HistoricalReplayGenerator.generate months generator
        let pad (series: float[]) (value: float) = Array.append series (Array.create (months - history.months) value)
        let replay =
            { history with
                months = months
                stockTotal = pad history.stockTotal path.stock
                bondTotal = pad history.bondTotal path.bond
                cash = pad history.cash path.cash
                inflation = pad history.inflation path.inflation }
        let! spliced = Splice.create projection replay
        let! tables = FutureTables.build ctx.settings ctx.rules c.economy.inflationAtAsOf spliced
        return spliced, tables, candidate |> Month.addMonths (history.months - 1)
    }

/// A replay's window: the configured minimum window from the candidate, ending at the Horizon's last month if that
/// comes first.
let windowEnd (minimumWindowYears: int) (horizonLastMonth: Month.Month) (candidate: Month.Month) : Month.Month =
    let configured = candidate |> Month.addMonths (12 * minimumWindowYears - 1)
    if configured < horizonLastMonth then configured else horizonLastMonth

type private ProjectionKey =
    { rulesVersion: string
      assumptionSet: string
      correlation: float
      variant: ScopeVariant
      futureSet: FutureSetId
      n: int }

type private StoredProjection =
    { output: ProjectionLife.ProjectionOutput
      future: Future
      tables: FutureTables }

let private keyOf (scope: Scope) (futureSet: FutureSetId) (n: int) : ProjectionKey =
    { rulesVersion = scope.rulesVersion
      assumptionSet = scope.assumptionSet
      correlation = scope.stockBondCorrelation
      variant = projectionVariant scope.variant
      futureSet = futureSet
      n = n }

let private sameGroup (a: ProjectionKey) (b: ProjectionKey) =
    a.rulesVersion = b.rulesVersion && a.assumptionSet = b.assumptionSet && a.variant = b.variant

let private describe (request: LifeRequest) : string =
    let source =
        match request.source with
        | FromFutureSet set -> $"{set} Future {request.n}"
        | Replay start -> $"replay from {Month.toString start}, starting from Life {request.n}"
    let pair =
        match request.pair with
        | Unrescaled -> "not rescaled"
        | Pair(available, locked) -> $"available {float available}, locked {float locked}"
    let scope = request.scope
    $"Retirement Life ({scope.assumptionSet}, rules {scope.rulesVersion}, {scope.variant}, correlation {scope.stockBondCorrelation}, {scope.searchKind}; {source}; candidate {Month.toString request.candidate}; {pair})"

/// The memory the runner keeps Projection Lives in when the Run sets none: 8 GB.
let defaultStoreBudgetBytes: int64 = 8L * 1024L * 1024L * 1024L

let private arrayBytes (length: int) (elementBytes: int) : int64 = 24L + int64 length * int64 elementBytes

// What one kept Projection Life holds, from its arrays' lengths: its Future's series, its tables, its record and its
// snapshots, each array with its object header. The records around them add a few hundred bytes.
let private storedBytes (stored: StoredProjection) : int64 =
    let f = stored.future
    let t = stored.tables
    let r = stored.output.record
    let floats (a: float[]) = arrayBytes a.Length 8
    let usd (a: float<_>[]) = arrayBytes a.Length 8
    512L
    + floats f.stockTotal + floats f.bondTotal + floats f.cash + floats f.inflation
    + floats t.cumulativeInflation + floats t.stockIndex + floats t.equityPeak + arrayBytes t.atPeak.Length 1
    + floats t.cpiAtJanuary + floats t.wageIndexAtJanuary + floats t.colaByYear
    + arrayBytes t.rulesYears.Length 8 + (t.rulesYears |> Array.sumBy (fun y -> 32L + floats y.values))
    + usd r.availableFunds + usd r.countableWealth + floats r.cumulativeInflation
    + arrayBytes stored.output.snapshots.Length 8 + (stored.output.snapshots |> Array.sumBy floats)

/// The real Life runner. A Projection Life's Future, tables and snapshots are kept from runProjection for the Retirement
/// Lives that start from it; they are written once, by that Life's own call, and only read after. The first Projection
/// Life of another residency group (rules set, Assumption Set and Projection Lives' variant) drops the previous
/// group's. The store is bounded: the group's first Projection Life sets how many fit in the memory budget, and
/// Projection Lives past that count are not kept. A Retirement Life whose Projection Life is not kept simulates it
/// again, which gives the same state.
type LifeRunner(inputs: RunnerInputs, storeBudgetBytes: int64) =
    let store = ConcurrentDictionary<ProjectionKey, StoredProjection>()
    let gate = obj ()
    let mutable group: ProjectionKey option = None
    // How many Projection Lives of the current group the budget holds; set by the group's first, -1 until then.
    let mutable capacity = -1L

    let enter (key: ProjectionKey) =
        lock gate (fun () ->
            match group with
            | Some current when sameGroup current key -> ()
            | _ ->
                for k in List.ofSeq store.Keys do
                    if not (sameGroup k key) then
                        store.TryRemove k |> ignore
                group <- Some key
                capacity <- -1L)

    let keep (key: ProjectionKey) (stored: StoredProjection) =
        lock gate (fun () ->
            if capacity < 0L then
                capacity <- max 0L (storeBudgetBytes / storedBytes stored)
            if int64 store.Count < capacity then
                store[key] <- stored)

    let project (scope: Scope) (futureSet: FutureSetId) (n: int) : Result<StoredProjection, MonteCarloError> =
        result {
            let! ctx = contextFor inputs scope
            let! set = assumptionSetFor inputs scope
            let! future, tables = futureFor ctx set scope futureSet n
            let! output = ProjectionLife.run ctx future tables n
            return
                { output = output
                  future = future
                  tables = tables }
        }

    let projection (scope: Scope) (futureSet: FutureSetId) (n: int) : Result<StoredProjection, MonteCarloError> =
        match store.TryGetValue(keyOf scope futureSet n) with
        | true, stored -> Ok stored
        | _ -> project scope futureSet n

    /// How many Projection Lives the store holds now.
    member _.Kept = store.Count

    member _.RunProjection(request: ProjectionRequest) : Result<ProjectionRecord, MonteCarloError> =
        let key = keyOf request.scope request.futureSet request.n
        enter key
        project request.scope request.futureSet request.n
        |> Result.map (fun stored ->
            keep key stored
            stored.output.record)

    member _.RunRetirement(request: LifeRequest) : Result<RetirementOutcome, MonteCarloError> =
        let scope = request.scope
        let futureSet =
            match request.source with
            | FromFutureSet set -> set
            | Replay _ -> Validation
        result {
            let! ctx = contextFor inputs scope
            let! set = assumptionSetFor inputs scope
            let! stored = projection scope futureSet request.n
            let c = configuration ctx.household
            let record = stored.output.record
            let k = Month.monthsFrom record.firstCandidate request.candidate
            let! snapshot =
                if k >= 0 && k < stored.output.snapshots.Length then
                    Ok stored.output.snapshots[k]
                else
                    Error(ProjectionRecordMissingCandidate(describe request, Month.toString request.candidate))
            let! path = DeterministicPath.forAssumptionSet set c.economy.inflationAtAsOf
            let! future, tables, historyEnds =
                match request.source with
                | FromFutureSet _ -> Ok(stored.future, stored.tables, None)
                | Replay start ->
                    replayFuture inputs ctx path stored.future start request.candidate
                    |> Result.map (fun (f, t, last) -> f, t, Some last)
            let lifeInputs: Life.RetirementInputs =
                { ctx = ctx
                  future = future
                  tables = tables
                  path = path
                  fundedRatioRates =
                    FundedRatio.rates
                        set.inflationRate.value
                        c.test.realDiscountRate
                        ctx.settings.medicalTrend
                        ctx.settings.realWageDifferential
                  retirementDate = request.candidate
                  socialSecurityPaid = (if scope.variant = ScheduledSocialSecurity then Scheduled else Payable)
                  spouseIncomeCounted = (scope.variant = SpouseIncome)
                  replayWindowEnd =
                    match request.source with
                    | Replay _ -> Some(windowEnd c.test.replays.minimumWindowYears ctx.runTables.lastMonth request.candidate)
                    | FromFutureSet _ -> None
                  stopAtWindowEnd = request.stopAtWindowEnd
                  historyEnds = historyEnds
                  life = describe request }
            return! Life.runRetirement lifeInputs snapshot request.pair
        }

    interface ILifeRunner with
        member this.runProjection request = this.RunProjection request
        member this.runRetirement request = this.RunRetirement request

/// A runner whose Projection-Life store is bounded by the memory budget given.
let createWithBudget (storeBudgetBytes: int64) (inputs: RunnerInputs) : LifeRunner = new LifeRunner(inputs, storeBudgetBytes)

let create (inputs: RunnerInputs) : LifeRunner = createWithBudget defaultStoreBudgetBytes inputs

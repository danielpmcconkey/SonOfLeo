module Business.FinancialServices.MonteCarlo.FiTest

open System
open System.Collections.Concurrent
open System.Threading.Tasks
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.MarketHistory
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.Requirement
open Business.FinancialServices.MonteCarlo.ProjectedSplit
open Business.FinancialServices.MonteCarlo.Replay
open Business.FinancialServices.MonteCarlo.Scopes
open Business.FinancialServices.MonteCarlo.UnitOrder

let minimumLives = 1000

type TaskOrder =
    | LongestFirst
    | Shuffled of seed: uint64

// Lives are numbered n = 1 to lives in every Future set.
type FiTestInputs =
    { household: HouseholdConfig
      asOfMonth: Month.Month
      candidates: Month.Month list
      horizonLastMonth: Month.Month
      lives: int
      maxFailureRate: float
      minStressFreeShare: float
      firstCorrelation: float
      secondCorrelation: float
      decidingAssumptionSet: string
      assumptionSets: string list
      currentRulesVersion: string
      alternateRulesVersions: string list
      spouseIncomeConfigured: bool
      gridBands: GridBand list
      gridCeiling: float<usdToday>
      // The Available search's ceiling (the ceiling when not configured).
      availableCeiling: float<usdToday>
      marketHistory: MarketHistory
      replayStartMonths: Month.Month list
      replayMinimumWindowYears: int
      fundedRatioMinimum: float
      // The current rules data's rule-of-55 age, for the position check.
      ruleOf55Age: int }

let inputsFrom
    (household: HouseholdConfig)
    (currentRulesVersion: string)
    (alternateRulesVersions: string list)
    (ruleOf55Age: int)
    (history: MarketHistory)
    : Result<FiTestInputs, MonteCarloError> =
    let c = configuration household
    let t: TestParameters = c.test
    match t.correlations with
    | [ first; second ] ->
        let start = searchStart household
        let count = Month.monthsFrom start t.searchEnd + 1
        let configured (m: Month.Month) = t.candidateMonths |> List.contains (Month.monthOfYear m)
        Ok
            { household = household
              asOfMonth = firstMonth household
              candidates = List.init (max 0 count) (fun i -> start |> Month.addMonths i) |> List.filter configured
              horizonLastMonth = lastMonth household
              lives = t.lives
              maxFailureRate = t.maxFailureRate
              minStressFreeShare = t.minStressFreeShare
              firstCorrelation = first
              secondCorrelation = second
              decidingAssumptionSet = t.decidingAssumptionSet
              assumptionSets = t.assumptionSets
              currentRulesVersion = currentRulesVersion
              alternateRulesVersions = alternateRulesVersions
              spouseIncomeConfigured = c.spouseIncome.IsSome
              gridBands = t.gridBands
              gridCeiling = t.gridCeiling
              availableCeiling = availableCeilingOf t
              marketHistory = history
              replayStartMonths = t.replays.startMonths
              replayMinimumWindowYears = t.replays.minimumWindowYears
              fundedRatioMinimum = t.fundedRatioMinimum
              ruleOf55Age = ruleOf55Age }
    | other ->
        let values = String.Join(", ", other |> List.map string)
        Error(HouseholdCorrelationsInvalid values)

// ---- results ----

type PointResult =
    { amount: float<usdToday>
      passed: bool
      failedOnReplay: bool
      livesSimulated: int
      bankruptCount: int
      stressFreeCount: int
      // Each Life's outcome, Lives 1 to livesSimulated (REQ-MC-12.14's paired error); None for a point stored before
      // they were kept.
      bankruptLives: LifeBits.LifeBits option
      stressFreeLives: LifeBits.LifeBits option }

type CorrelationSearch =
    { searchCorrelation: float
      points: PointResult[]
      result: GridSearch.SearchResult }

type CorrelationMeasurement =
    { measuredCorrelation: float
      validation: TestShare.Measurement
      test: TestShare.Measurement
      testVerdict: TestShare.Verdict }

type RequirementMeasurement =
    { measuredAmount: float<usdToday>
      measuredPair: TestedPair
      byCorrelation: CorrelationMeasurement list
      replaysAtRequirement: ReplayRecord list
      testShareFailing: bool }

type SearchOutcome =
    { search: SearchKind
      searchesByCorrelation: CorrelationSearch list
      requirement: Requirement
      measurement: RequirementMeasurement option }

type CandidateResult =
    { candidate: Month.Month
      split: ProjectedSplit
      availableSearch: SearchOutcome
      totalSearch: SearchOutcome
      candidateRequirement: CandidateRequirement }

type VariantResult =
    { searchedVariant: ScopeVariant
      candidateResults: CandidateResult[] }

type ProjectionSet =
    { projectionCorrelation: float
      projectionFutureSet: FutureSetId
      records: ProjectionRecord[] }

type PresentPositionMeasurement =
    { presentCorrelation: float
      presentValidation: TestShare.Measurement
      validationPasses: bool
      presentTest: TestShare.Measurement
      testPasses: bool }

type PresentPosition =
    { presentCandidate: Month.Month
      presentByCorrelation: PresentPositionMeasurement list
      presentReplays: ReplayRecord list }

type GroupResult =
    { group: ResidencyGroup
      projections: ProjectionSet list
      splits: ProjectedSplit[]
      // By candidate index: the configured start months whose history covers that candidate's window.
      qualifyingReplayStarts: Month.Month list[]
      variantResults: VariantResult list
      presentPosition: PresentPosition option }

type ApproximationLife =
    { approximationCandidate: Month.Month
      percentile: int
      life: int
      lifePosition: TodayPosition
      meetsRequirement: bool
      lifeBankruptcy: Bankruptcy option
      lifeStressFree: bool
      // The Life's whole record, which the Run stores for the report.
      approximationOutcome: RetirementOutcome }

type ChartChoice =
    | HalfCrossed
    | LatestReachable

type ChartLives =
    { chartCandidate: Month.Month
      choice: ChartChoice
      chartTotalRequirement: float<usdToday>
      outcomes: RetirementOutcome[] }

/// One Assumption Set's count of unsettled plans (annual plans not converged within the iteration limit) over every
/// Retirement Life the Run simulated under it: its Lives and those with an unsettled plan, its plans and those
/// unsettled.
type UnsettledPlans =
    { unsettledSet: string
      lives: int64
      livesWithUnsettledPlan: int64
      plans: int64
      unsettledPlans: int64 }

type FiTestResult =
    { candidateMonths: Month.Month[]
      groups: GroupResult list
      curve: CandidateRequirement[]
      householdPath: HouseholdPath.HouseholdPath
      chartLives: ChartLives option
      approximation: ApproximationLife list
      positionCheck: PositionCheck.PositionCheck
      livesSimulated: int64
      // By Assumption Set, in the configured order.
      unsettledPlans: UnsettledPlans list }

// ---- deterministic parallel work ----

let private compareKeys (a: int[]) (b: int[]) : int =
    let length = min a.Length b.Length
    let rec from (i: int) =
        if i = length then
            compare a.Length b.Length
        else
            let byPart = compare a.[i] b.[i]
            if byPart <> 0 then byPart else from (i + 1)
    from 0

// Every Life has a key ordering it within the Run. A failure records the least key so far; a Life with a greater key
// is skipped, and a Life with a lesser one still runs, so the Run names the least-keyed failure whatever the threads did.
type private FailureFloor() =
    let gate = obj ()

    [<VolatileField>]
    let mutable least: (int[] * MonteCarloError) option = None

    member _.Excludes(key: int[]) : bool =
        match least with
        | Some(recorded, _) -> compareKeys recorded key < 0
        | None -> false

    member _.Record(key: int[], error: MonteCarloError) : unit =
        lock gate (fun () ->
            match least with
            | Some(recorded, _) when compareKeys recorded key <= 0 -> ()
            | _ -> least <- Some(key, error))

    member _.Failure: MonteCarloError option = least |> Option.map snd

type private Context =
    { inputs: FiTestInputs
      runner: ILifeRunner
      parallelism: int
      taskOrder: TaskOrder
      floor: FailureFloor
      candidates: Month.Month[]
      correlations: float[]
      // The grid to the ceiling, and the Available search's grid to its own ceiling.
      totalAmounts: float<usdToday>[]
      availableAmounts: float<usdToday>[]
      thresholds: PassRule.Thresholds
      // By candidate index: the start months whose history covers that candidate's window, in configured order.
      replayStarts: Month.Month[][]
      // By Assumption Set: its Retirement Lives, those with an unsettled plan, their plans and those unsettled.
      tallies: Map<string, int64[]> }

let private futureSets = [| Validation; Test |]

let private searchIndex (search: SearchKind) : int =
    match search with
    | AvailableSearch -> 0
    | TotalSearch -> 1

/// The grid a search runs on at a candidate: the Available search's own, up to the Available ceiling, when the Total
/// search runs beside it; otherwise (the Total search, or the one search that serves both where the Projected Split's
/// locked funds are zero) the grid to the ceiling.
let private amountsOf (ctx: Context) (split: ProjectedSplit) (search: SearchKind) : float<usdToday>[] =
    match search with
    | AvailableSearch when searches split |> List.contains TotalSearch -> ctx.availableAmounts
    | AvailableSearch
    | TotalSearch -> ctx.totalAmounts

let private gridCountMost (ctx: Context) = max ctx.totalAmounts.Length ctx.availableAmounts.Length

let private describeScope (scope: Scope) : string =
    $"{scope.assumptionSet}, rules {scope.rulesVersion}, {scope.variant}, correlation {scope.stockBondCorrelation}, {scope.searchKind}"

let private describeProjection (request: ProjectionRequest) : string =
    $"Projection Life ({describeScope request.scope}; {request.futureSet} Future {request.n})"

let private describeRetirement (request: LifeRequest) : string =
    let source =
        match request.source with
        | FromFutureSet set -> $"{set} Future {request.n}"
        | Replay start -> $"replay from {Month.toString start}, starting from Life {request.n}"
    let pair =
        match request.pair with
        | Unrescaled -> "not rescaled"
        | Pair(available, locked) -> $"available {float available}, locked {float locked}"
    $"Retirement Life ({describeScope request.scope}; {source}; candidate {Month.toString request.candidate}; {pair})"

let private attempt
    (floor: FailureFloor)
    (key: int[])
    (describe: unit -> string)
    (call: unit -> Result<'value, MonteCarloError>)
    : 'value option =
    if floor.Excludes key then
        None
    else
        let result =
            try
                call ()
            with ex ->
                let life = describe ()
                Error(LifeFailedUnexpectedly(life, ex.Message))
        match result with
        | Ok value -> Some value
        | Error e ->
            floor.Record(key, e)
            None

// Sums, so the counts do not depend on the order the Lives ran in.
let private tally (ctx: Context) (request: LifeRequest) (outcome: RetirementOutcome) : unit =
    match ctx.tallies |> Map.tryFind request.scope.assumptionSet with
    | Some counts ->
        Threading.Interlocked.Increment(&counts.[0]) |> ignore
        if outcome.unsettledPlans > 0 then
            Threading.Interlocked.Increment(&counts.[1]) |> ignore
        Threading.Interlocked.Add(&counts.[2], int64 outcome.plans) |> ignore
        Threading.Interlocked.Add(&counts.[3], int64 outcome.unsettledPlans) |> ignore
    | None -> ()

let private retire (ctx: Context) (key: int[]) (request: LifeRequest) : RetirementOutcome option =
    attempt ctx.floor key (fun () -> describeRetirement request) (fun () -> ctx.runner.runRetirement request)
    |> Option.map (fun outcome ->
        tally ctx request outcome
        outcome)

let private ordered (taskOrder: TaskOrder) (costs: int[]) : int[] =
    let indices = Array.init costs.Length id
    match taskOrder with
    | LongestFirst ->
        indices
        |> Array.sortWith (fun a b ->
            let byCost = compare costs.[b] costs.[a]
            if byCost <> 0 then byCost else compare a b)
    | Shuffled seed ->
        let generator = Rng.create seed
        for i in indices.Length - 1 .. -1 .. 1 do
            let j = int (Rng.uniform generator * float (i + 1))
            let held = indices.[i]
            indices.[i] <- indices.[j]
            indices.[j] <- held
        indices

// Work items write only their own slots; everything read across items is built before the phase starts.
let private runPhase (ctx: Context) (costs: int[]) (work: int -> unit) : Result<unit, MonteCarloError> =
    let order = ordered ctx.taskOrder costs
    let options = ParallelOptions(MaxDegreeOfParallelism = max 1 ctx.parallelism)
    let partitioner = Partitioner.Create(order, EnumerablePartitionerOptions.NoBuffering)
    Parallel.ForEach(partitioner, options, Action<int>(work)) |> ignore
    match ctx.floor.Failure with
    | Some e -> Error e
    | None -> Ok()

let private monthsLived (ctx: Context) (candidateIndex: int) : int =
    Month.monthsFrom ctx.candidates.[candidateIndex] ctx.inputs.horizonLastMonth + 1

let private windowEndAt (ctx: Context) (candidate: Month.Month) : Month.Month =
    windowEnd ctx.inputs.replayMinimumWindowYears ctx.inputs.horizonLastMonth candidate

// ---- the phases of one residency group ----

let private phaseProjections = 0
let private phaseReplayTable = 1
let private phaseScans = 2
let private phaseMeasurement = 3
let private phaseReplaysAtRequirement = 4
let private phaseChartLives = 5
let private phaseApproximation = 6
let private phasePresentPosition = 7
let private phasePresentReplays = 8

// Indexed [correlation × 2 + Future set], each array by n − 1.
let private projectionPhase (ctx: Context) (groupIndex: int) (group: ResidencyGroup) : Result<ProjectionRecord[][], MonteCarloError> =
    let lives = ctx.inputs.lives
    let slots = ctx.correlations.Length * futureSets.Length
    let records: ProjectionRecord[] = Array.zeroCreate (slots * lives)
    let work (item: int) =
        let slot = item / lives
        let n = item % lives + 1
        let correlationIndex = slot / futureSets.Length
        let setIndex = slot % futureSets.Length
        let request: ProjectionRequest =
            { scope = group |> projectionScope ctx.correlations.[correlationIndex]
              futureSet = futureSets.[setIndex]
              n = n }
        let describe () = describeProjection request
        let coversEveryCandidate (record: ProjectionRecord) =
            match ctx.candidates |> Array.tryFind (fun candidate -> not (coversCandidate candidate record)) with
            | None -> Ok record
            | Some missing ->
                let life = describe ()
                let month = Month.toString missing
                Error(ProjectionRecordMissingCandidate(life, month))
        let key = [| groupIndex; phaseProjections; correlationIndex; setIndex; n |]
        match attempt ctx.floor key describe (fun () -> ctx.runner.runProjection request |> Result.bind coversEveryCandidate) with
        | Some record -> records.[item] <- record
        | None -> ()
    runPhase ctx (Array.create (slots * lives) 1) work
    |> Result.map (fun () -> Array.init slots (fun slot -> Array.sub records (slot * lives) lives))

let private projectionSlot (correlationIndex: int) (futureSet: FutureSetId) : int =
    correlationIndex * futureSets.Length + (if futureSet = Validation then 0 else 1)

// A point's replays run in start-month order and stop at the first that fails: the point fails either way.
let private replayTablePhase
    (ctx: Context)
    (groupIndex: int)
    (group: ResidencyGroup)
    (splits: ProjectedSplit[])
    (candidateIndices: int[])
    : Result<ReplayTable * int64, MonteCarloError> =
    let variants = group.searchedVariants |> List.toArray
    let allPass =
        Array.init variants.Length (fun _ ->
            Array.init ctx.candidates.Length (fun _ -> Array.init 2 (fun _ -> Array.create (gridCountMost ctx) true)))
    let items =
        [| for v in 0 .. variants.Length - 1 do
               for k in candidateIndices do
                   for search in searches splits.[k] do
                       for i in 0 .. (amountsOf ctx splits.[k] search).Length - 1 do
                           v, k, search, i |]
    if items |> Array.forall (fun (_, k, _, _) -> ctx.replayStarts.[k].Length = 0) then
        Ok(createTable allPass, 0L)
    else
        let lives = Array.zeroCreate items.Length
        let work (item: int) =
            let v, k, search, i = items.[item]
            let candidate = ctx.candidates.[k]
            let window = windowEndAt ctx candidate
            let scope = group |> retirementScope variants.[v] search ctx.correlations.[0]
            let starts = ctx.replayStarts.[k]
            let rec replayFrom (j: int) =
                if j < starts.Length then
                    let request: LifeRequest =
                        { scope = scope
                          source = Replay starts.[j]
                          n = splits.[k].medianLife
                          candidate = candidate
                          pair = pair search splits.[k] (amountsOf ctx splits.[k] search).[i]
                          stopAtWindowEnd = true }
                    let key = [| groupIndex; phaseReplayTable; v; k; searchIndex search; i; j |]
                    match retire ctx key request with
                    | Some outcome ->
                        lives.[item] <- lives.[item] + 1
                        if passes ctx.inputs.fundedRatioMinimum window outcome then
                            replayFrom (j + 1)
                        else
                            allPass.[v].[k].[searchIndex search].[i] <- false
                    | None -> ()
            replayFrom 0
        runPhase ctx (items |> Array.map (fun (_, k, _, _) -> monthsLived ctx k)) work
        |> Result.map (fun () -> createTable allPass, lives |> Array.sumBy int64)

type private ScanTask =
    { variantIndex: int
      correlationIndex: int
      candidateIndex: int
      scanSearch: SearchKind }

// Each grid point, descending: a failing replay fails it with no Monte Carlo Life; otherwise validation Lives run in
// ascending n until the counts decide it.
let private scanPhase
    (ctx: Context)
    (groupIndex: int)
    (group: ResidencyGroup)
    (splits: ProjectedSplit[])
    (table: ReplayTable)
    (candidateIndices: int[])
    (correlationIndices: int[])
    : Result<(ScanTask * PointResult[])[], MonteCarloError> =
    let variants = group.searchedVariants |> List.toArray
    let tasks =
        [| for v in 0 .. variants.Length - 1 do
               for c in correlationIndices do
                   for k in candidateIndices do
                       for search in searches splits.[k] do
                           { variantIndex = v
                             correlationIndex = c
                             candidateIndex = k
                             scanSearch = search } |]
    let results: PointResult option[][] =
        tasks |> Array.map (fun task -> Array.zeroCreate (amountsOf ctx splits.[task.candidateIndex] task.scanSearch).Length)
    let work (taskIndex: int) =
        let task = tasks.[taskIndex]
        let k = task.candidateIndex
        let s = searchIndex task.scanSearch
        let candidate = ctx.candidates.[k]
        let scope = group |> retirementScope variants.[task.variantIndex] task.scanSearch ctx.correlations.[task.correlationIndex]
        let amounts = amountsOf ctx splits.[k] task.scanSearch
        for i in amounts.Length - 1 .. -1 .. 0 do
            let amount = amounts.[i]
            if not (table |> allPass task.variantIndex k s i) then
                results.[taskIndex].[i] <-
                    Some
                        { amount = amount
                          passed = false
                          failedOnReplay = true
                          livesSimulated = 0
                          bankruptCount = 0
                          stressFreeCount = 0
                          bankruptLives = Some LifeBits.empty
                          stressFreeLives = Some LifeBits.empty }
            else
                let tested = pair task.scanSearch splits.[k] amount
                let bankruptBy = Array.zeroCreate ctx.inputs.lives
                let stressFreeBy = Array.zeroCreate ctx.inputs.lives
                let rec live (evaluated: int) (bankrupt: int) (stressFree: int) : PointResult option =
                    let n = evaluated + 1
                    let request: LifeRequest =
                        { scope = scope
                          source = FromFutureSet Validation
                          n = n
                          candidate = candidate
                          pair = tested
                          stopAtWindowEnd = false }
                    let key = [| groupIndex; phaseScans; task.variantIndex; task.correlationIndex; n; k; s; i |]
                    match retire ctx key request with
                    | None -> None
                    | Some outcome ->
                        bankruptBy.[n - 1] <- outcome.bankruptcy.IsSome
                        stressFreeBy.[n - 1] <- outcome.stressFree
                        let bankruptNow = bankrupt + (if outcome.bankruptcy.IsSome then 1 else 0)
                        let stressFreeNow = stressFree + (if outcome.stressFree then 1 else 0)
                        match PassRule.decide ctx.thresholds n bankruptNow stressFreeNow with
                        | PassRule.Undecided -> live n bankruptNow stressFreeNow
                        | decision ->
                            Some
                                { amount = amount
                                  passed = (decision = PassRule.Passes)
                                  failedOnReplay = false
                                  livesSimulated = n
                                  bankruptCount = bankruptNow
                                  stressFreeCount = stressFreeNow
                                  bankruptLives = Some(LifeBits.ofArray (Array.sub bankruptBy 0 n))
                                  stressFreeLives = Some(LifeBits.ofArray (Array.sub stressFreeBy 0 n)) }
                results.[taskIndex].[i] <- live 0 0 0
    runPhase ctx (tasks |> Array.map (fun t -> monthsLived ctx t.candidateIndex)) work
    |> Result.map (fun () -> Array.map2 (fun task (points: PointResult option[]) -> task, points |> Array.map Option.get) tasks results)

// Every Life of one Future set in ascending n, stopping at the first that fails.
let private fullSet (ctx: Context) (keyFor: int -> int[]) (requestFor: int -> LifeRequest) : RetirementOutcome[] option =
    let outcomes: RetirementOutcome[] = Array.zeroCreate ctx.inputs.lives
    let rec from (n: int) =
        if n > ctx.inputs.lives then
            Some outcomes
        else
            match retire ctx (keyFor n) (requestFor n) with
            | Some outcome ->
                outcomes.[n - 1] <- outcome
                from (n + 1)
            | None -> None
    from 1

let private replayRecords
    (ctx: Context)
    (keyFor: int -> int[])
    (requestFor: Month.Month -> LifeRequest)
    (candidateIndex: int)
    : ReplayRecord list option =
    let window = windowEndAt ctx ctx.candidates.[candidateIndex]
    let records =
        ctx.replayStarts.[candidateIndex]
        |> Array.mapi (fun j start ->
            retire ctx (keyFor j) (requestFor start)
            |> Option.map (fun outcome ->
                { startMonth = start
                  windowEnd = window
                  passed = passes ctx.inputs.fundedRatioMinimum window outcome
                  outcome = outcome }))
    if records |> Array.forall Option.isSome then Some(records |> Array.choose id |> Array.toList) else None

let private chartPhase
    (ctx: Context)
    (groupIndex: int)
    (group: ResidencyGroup)
    (splits: ProjectedSplit[])
    (curve: CandidateRequirement[])
    (path: HouseholdPath.HouseholdPath)
    : Result<ChartLives option, MonteCarloError> =
    let reachableTotal (k: int) =
        match curve.[k].totalRequirement with
        | Reachable amount -> Some amount
        | Unreachable -> None
    let chosen =
        match path.halfCrossedBy |> Option.map (fun m -> Array.findIndex ((=) m) ctx.candidates) with
        | Some k when (reachableTotal k).IsSome -> Some(k, HalfCrossed)
        | _ ->
            Array.init ctx.candidates.Length id
            |> Array.tryFindBack (fun k -> (reachableTotal k).IsSome)
            |> Option.map (fun k -> k, LatestReachable)
    match chosen with
    | None -> Ok None
    | Some(k, choice) ->
        let amount = (reachableTotal k).Value
        let outcomes: RetirementOutcome[] = Array.zeroCreate ctx.inputs.lives
        let scope = group |> retirementScope Baseline TotalSearch ctx.correlations.[0]
        let work (item: int) =
            let n = item + 1
            let request: LifeRequest =
                { scope = scope
                  source = FromFutureSet Test
                  n = n
                  candidate = ctx.candidates.[k]
                  pair = pair TotalSearch splits.[k] amount
                  stopAtWindowEnd = false }
            match retire ctx [| groupIndex; phaseChartLives; n |] request with
            | Some outcome -> outcomes.[item] <- outcome
            | None -> ()
        runPhase ctx (Array.create ctx.inputs.lives 1) work
        |> Result.map (fun () ->
            Some
                { chartCandidate = ctx.candidates.[k]
                  choice = choice
                  chartTotalRequirement = amount
                  outcomes = outcomes })

let private approximationPercentiles = [| 10; 50; 90 |]

// The deciding set's test Projection Lives under the first correlation at their 10th, 50th and 90th percentiles at
// each candidate, each retired there from its own state on its own Future.
let private approximationPhase
    (ctx: Context)
    (groupIndex: int)
    (group: ResidencyGroup)
    (testRecords: ProjectionRecord[])
    (curve: CandidateRequirement[])
    : Result<ApproximationLife list, MonteCarloError> =
    let items =
        [| for k in 0 .. ctx.candidates.Length - 1 do
               let positions = testRecords |> Array.map (positionAt ctx.candidates.[k])
               let wealth = positions |> Array.map (fun (p: TodayPosition) -> float p.countableToday)
               for p in 0 .. approximationPercentiles.Length - 1 do
                   let n = PercentileLife.rank approximationPercentiles.[p] wealth
                   k, p, n, positions.[n - 1] |]
    let outcomes: RetirementOutcome option[] = Array.zeroCreate items.Length
    let scope = group |> retirementScope Baseline AvailableSearch ctx.correlations.[0]
    let work (item: int) =
        let k, p, n, _ = items.[item]
        let request: LifeRequest =
            { scope = scope
              source = FromFutureSet Test
              n = n
              candidate = ctx.candidates.[k]
              pair = Unrescaled
              stopAtWindowEnd = false }
        outcomes.[item] <- retire ctx [| groupIndex; phaseApproximation; k; p |] request
    runPhase ctx (items |> Array.map (fun (k, _, _, _) -> monthsLived ctx k)) work
    |> Result.map (fun () ->
        Array.map2
            (fun (k, p, n, position) (outcome: RetirementOutcome option) ->
                { approximationCandidate = ctx.candidates.[k]
                  percentile = approximationPercentiles.[p]
                  life = n
                  lifePosition = position
                  meetsRequirement = meets curve.[k] position
                  lifeBankruptcy = outcome.Value.bankruptcy
                  lifeStressFree = outcome.Value.stressFree
                  approximationOutcome = outcome.Value })
            items
            outcomes
        |> Array.toList)

let private sumPoints (scans: (ScanTask * PointResult[])[]) : int64 =
    scans |> Array.sumBy (fun (_, points) -> points |> Array.sumBy (fun p -> int64 p.livesSimulated))

let private context (inputs: FiTestInputs) (runner: ILifeRunner) (parallelism: int) (taskOrder: TaskOrder) : Context =
    let candidates = inputs.candidates |> List.toArray
    let qualifyingFor (candidate: Month.Month) =
        inputs.replayStartMonths
        |> List.filter (qualifies inputs.marketHistory inputs.replayMinimumWindowYears inputs.horizonLastMonth candidate)
        |> List.toArray
    { inputs = inputs
      runner = runner
      parallelism = parallelism
      taskOrder = taskOrder
      floor = FailureFloor()
      candidates = candidates
      correlations = [| inputs.firstCorrelation; inputs.secondCorrelation |]
      totalAmounts = Grid.amounts inputs.gridBands inputs.gridCeiling
      availableAmounts = Grid.amounts inputs.gridBands inputs.availableCeiling
      thresholds = PassRule.thresholds inputs.maxFailureRate inputs.minStressFreeShare inputs.lives
      replayStarts = candidates |> Array.map qualifyingFor
      tallies = inputs.assumptionSets |> List.map (fun set -> set, Array.zeroCreate 4) |> Map.ofList }

let private groupsOf (inputs: FiTestInputs) : ResidencyGroup list =
    residencyGroups
        inputs.decidingAssumptionSet
        inputs.assumptionSets
        inputs.currentRulesVersion
        inputs.alternateRulesVersions
        inputs.spouseIncomeConfigured

let private confirmEnoughLives (inputs: FiTestInputs) : Result<unit, MonteCarloError> =
    if inputs.lives < minimumLives then Error(FutureSetLivesBelowMinimum inputs.lives) else Ok()

// ---- the Run's units ----

/// A candidate unit's scans under one correlation value: each search run at the candidate (the Total search only when
/// the candidate has locked funds), with its grid points in grid order.
type CandidateOutput =
    { candidateSet: RunSet
      candidateCorrelation: int
      candidateIndex: int
      scans: (SearchKind * PointResult[]) list }

/// One search's measurement at its Requirement under one correlation value.
type MeasuredSearch =
    { measuredSearch: SearchKind
      requirementAmount: float<usdToday>
      measuredUnder: CorrelationMeasurement
      // Under the first correlation value only: the replays at the Requirement.
      replaysAt: ReplayRecord list option }

/// A measurement unit: the searches of one candidate whose Requirement is reachable, measured under one correlation
/// value. The unit under the first value also carries both searches' Requirements.
type MeasurementOutput =
    { measurementSet: RunSet
      measurementCorrelation: int
      measurementCandidate: int
      measurementSplit: ProjectedSplit
      requirements: (SearchKind * Requirement * float<usdToday> option list) list
      measured: MeasuredSearch list }

type PresentOutput =
    { presentSet: RunSet
      presentCorrelationIndex: int
      presentMeasurement: PresentPositionMeasurement
      // Under the first correlation value only: the replays, which run once.
      presentReplaysRun: ReplayRecord list
      presentReplaysPassed: bool }

/// The Run's last unit: everything that spans candidates.
type FinalOutput =
    { finalCurve: CandidateRequirement[]
      // The deciding set's Projected Splits, which the chart's Lives were rescaled by.
      finalDecidingSplits: ProjectedSplit[]
      finalPath: HouseholdPath.HouseholdPath
      finalChart: ChartLives option
      finalApproximation: ApproximationLife list
      finalPositionCheck: PositionCheck.PositionCheck
      // Over every unit of the Run, this one included.
      finalUnsettled: UnsettledPlans list }

type UnitOutput =
    | CandidateDone of CandidateOutput
    | MeasurementDone of MeasurementOutput
    | PresentDone of PresentOutput
    | FinalDone of FinalOutput

/// A residency group's Projection Lives and Projected Splits, stored with the first of its units to be stored.
type GroupProjections =
    { projectedGroup: ResidencyGroup
      projectedGroupIndex: int
      projectionSets: ProjectionSet list
      projectedSplits: ProjectedSplit[] }

type UnitResult =
    { unitKey: UnitKey
      unitName: string
      output: UnitOutput
      groupProjections: GroupProjections option
      // Its Retirement Lives.
      unitLives: int64
      // The group's Projection Lives, counted with the unit that stores them.
      unitProjectionLives: int64
      // Projection Lives this execution ran again for a group whose Projection Lives an earlier execution stored.
      regeneratedLives: int64
      // This unit's own counts, by Assumption Set in the configured order.
      unitTallies: UnsettledPlans list
      unitSeconds: float }

/// What the Run reads back of a stored unit: a candidate unit's grid points, a present-position unit's replay verdict,
/// and every unit's counts of unsettled plans.
type StoredUnit =
    { storedScans: (SearchKind * PointResult[]) list
      // A present-position unit's: whether the replays passed.
      storedReplaysPassed: bool option
      storedTallies: UnsettledPlans list }

/// Where a Run's units are kept as they finish.
type IUnitJournal =
    /// The units already stored, read once before any unit runs.
    abstract Stored: unit -> Result<Map<UnitKey, StoredUnit>, MonteCarloError>
    /// Stores one unit whole. An error stops the Run there.
    abstract Store: UnitResult -> Result<unit, MonteCarloError>

/// The units of this execution, in the order they ran, and the Lives they simulated.
type UnitsRun =
    { results: UnitResult list
      unitsLivesSimulated: int64 }

let private presentIndexOf (inputs: FiTestInputs) : int option =
    let next = inputs.asOfMonth |> Month.addMonths 1
    inputs.candidates |> List.tryFindIndex ((=) next)

/// Every unit of the Run in the units' order.
let unitsOf (inputs: FiTestInputs) : UnitKey list =
    UnitOrder.order (groupsOf inputs) 2 inputs.candidates.Length (presentIndexOf inputs).IsSome

/// A unit's name as the results store keeps it.
let unitNameOf (inputs: FiTestInputs) (key: UnitKey) : string =
    UnitOrder.name (groupsOf inputs) (inputs.candidates |> List.toArray) key

/// A group's Projection Lives: each correlation value's validation and test Lives.
let projectionLivesPerGroup (inputs: FiTestInputs) : int64 = int64 (2 * futureSets.Length * inputs.lives)

/// The group of sets sharing Projection Lives that a unit belongs to; none for the last unit.
let groupOfUnit (key: UnitKey) : int option =
    match key with
    | CandidateUnit(set, _, _)
    | MeasurementUnit(set, _, _)
    | PresentUnit(set, _) -> Some set.groupIndex
    | FinalUnit -> None

/// The residency groups, in the order their indices in a unit's key count.
let groupsOfRun (inputs: FiTestInputs) : ResidencyGroup list = groupsOf inputs

let private zeroTallies (inputs: FiTestInputs) : UnsettledPlans list =
    inputs.assumptionSets
    |> List.map (fun set ->
        { unsettledSet = set
          lives = 0L
          livesWithUnsettledPlan = 0L
          plans = 0L
          unsettledPlans = 0L })

let private addTallies (sum: UnsettledPlans list) (more: UnsettledPlans list) : UnsettledPlans list =
    sum
    |> List.map (fun s ->
        match more |> List.tryFind (fun m -> m.unsettledSet = s.unsettledSet) with
        | None -> s
        | Some m ->
            { s with
                lives = s.lives + m.lives
                livesWithUnsettledPlan = s.livesWithUnsettledPlan + m.livesWithUnsettledPlan
                plans = s.plans + m.plans
                unsettledPlans = s.unsettledPlans + m.unsettledPlans })

let private talliesOf (ctx: Context) : UnsettledPlans list =
    ctx.inputs.assumptionSets
    |> List.map (fun set ->
        let counts = ctx.tallies.[set]
        { unsettledSet = set
          lives = counts.[0]
          livesWithUnsettledPlan = counts.[1]
          plans = counts.[2]
          unsettledPlans = counts.[3] })

/// The least passing amount of a search's points (amounts ascending), on the grid that search ran.
let private leastPassingOf (points: PointResult[]) : float<usdToday> option =
    (GridSearch.ofDecisions (points |> Array.map _.amount) (points |> Array.map _.passed)).leastPassing

/// The Available Requirement is unreachable above the Available ceiling, also where the one search that serves both
/// Requirements ran to the ceiling.
let private withinCeiling (ctx: Context) (search: SearchKind) (least: float<usdToday> option) : float<usdToday> option =
    match search, least with
    | AvailableSearch, Some amount when amount > ctx.inputs.availableCeiling -> None
    | _ -> least

let private pointsOf (search: SearchKind) (scans: (SearchKind * PointResult[]) list) : PointResult[] =
    scans |> List.find (fun (s, _) -> s = search) |> snd

// A search not run (no locked funds) takes the Available search's points.
let private scannedSearch (split: ProjectedSplit) (search: SearchKind) : SearchKind =
    if searches split |> List.contains search then search else AvailableSearch

type private GroupState =
    { projections: ProjectionRecord[][]
      splits: ProjectedSplit[] }

let private projectionSetsOf (ctx: Context) (projections: ProjectionRecord[][]) : ProjectionSet list =
    [ for c in 0 .. ctx.correlations.Length - 1 do
          for set in futureSets ->
              { projectionCorrelation = ctx.correlations.[c]
                projectionFutureSet = set
                records = projections.[projectionSlot c set] } ]

let private candidateUnit
    (ctx: Context)
    (groups: ResidencyGroup[])
    (state: GroupState)
    (set: RunSet)
    (c: int)
    (k: int)
    (firstCorrelationScans: (SearchKind * PointResult[]) list option)
    : Result<CandidateOutput * int64, MonteCarloError> =
    let group = groups.[set.groupIndex]
    let alone = { group with searchedVariants = [ group.searchedVariants.[set.variantIndex] ] }
    let replayTable =
        match firstCorrelationScans with
        | None -> replayTablePhase ctx set.groupIndex alone state.splits [| k |]
        | Some(scans: (SearchKind * PointResult[]) list) ->
            // The replays ran once, under the first correlation value: a point that failed on replay there fails here.
            let allPass =
                Array.init 1 (fun _ -> Array.init ctx.candidates.Length (fun _ -> Array.init 2 (fun _ -> Array.create (gridCountMost ctx) true)))
            for search, points in scans do
                points |> Array.iteri (fun i p -> allPass.[0].[k].[searchIndex search].[i] <- not p.failedOnReplay)
            Ok(createTable allPass, 0L)
    replayTable
    |> Result.bind (fun (table, replayLives) ->
        scanPhase ctx set.groupIndex alone state.splits table [| k |] [| c |]
        |> Result.map (fun scanned ->
            { candidateSet = set
              candidateCorrelation = c
              candidateIndex = k
              scans = scanned |> Array.toList |> List.map (fun (task, points) -> task.scanSearch, points) },
            replayLives + sumPoints scanned))

// At each reachable Requirement of the candidate: every validation and test Life under the unit's correlation value,
// and, under the first value, the replays lived on for the records.
let private measurementUnit
    (ctx: Context)
    (groups: ResidencyGroup[])
    (state: GroupState)
    (set: RunSet)
    (c: int)
    (k: int)
    (scansByCorrelation: (SearchKind * PointResult[]) list list)
    : Result<MeasurementOutput * int64, MonteCarloError> =
    let group = groups.[set.groupIndex]
    let v = set.variantIndex
    let variant = group.searchedVariants.[v]
    let split = state.splits.[k]
    let leastPassing (search: SearchKind) =
        scansByCorrelation |> List.map (fun scans -> pointsOf search scans |> leastPassingOf)
    let reached =
        searches split
        |> List.choose (fun search ->
            match combine (leastPassing search) with
            | Reachable amount -> Some(search, amount)
            | Unreachable -> None)
        |> List.toArray
    let items = [| for search, amount in reached do for fs in 0 .. futureSets.Length - 1 -> search, amount, fs |]
    let measured: TestShare.Measurement option[] = Array.zeroCreate items.Length
    let work (item: int) =
        let search, amount, fs = items.[item]
        let scope = group |> retirementScope variant search ctx.correlations.[c]
        let tested = pair search split amount
        let keyFor n = [| set.groupIndex; phaseMeasurement; v; c; fs; n; k; searchIndex search |]
        let requestFor n : LifeRequest =
            { scope = scope
              source = FromFutureSet futureSets.[fs]
              n = n
              candidate = ctx.candidates.[k]
              pair = tested
              stopAtWindowEnd = false }
        measured.[item] <- fullSet ctx keyFor requestFor |> Option.map TestShare.measure
    let replayed: ReplayRecord list option[] = Array.zeroCreate reached.Length
    let replayWork (item: int) =
        let search, amount = reached.[item]
        let scope = group |> retirementScope variant search ctx.correlations.[0]
        let requestFor start : LifeRequest =
            { scope = scope
              source = Replay start
              n = split.medianLife
              candidate = ctx.candidates.[k]
              pair = pair search split amount
              stopAtWindowEnd = false }
        let keyFor j = [| set.groupIndex; phaseReplaysAtRequirement; v; k; searchIndex search; j |]
        replayed.[item] <- replayRecords ctx keyFor requestFor k
    let replays = if c = 0 then runPhase ctx (reached |> Array.map (fun _ -> monthsLived ctx k)) replayWork else Ok()
    runPhase ctx (items |> Array.map (fun _ -> monthsLived ctx k)) work
    |> Result.bind (fun () -> replays)
    |> Result.map (fun () ->
        let measuredSearches =
            reached
            |> Array.mapi (fun i (search, amount) ->
                let at fs = measured.[i * futureSets.Length + fs].Value
                let test = at 1
                { measuredSearch = search
                  requirementAmount = amount
                  measuredUnder =
                    { measuredCorrelation = ctx.correlations.[c]
                      validation = at 0
                      test = test
                      testVerdict = TestShare.failing ctx.inputs.maxFailureRate ctx.inputs.minStressFreeShare test }
                  replaysAt = if c = 0 then Some replayed.[i].Value else None })
            |> Array.toList
        let requirements =
            if c = 0 then
                [ AvailableSearch; TotalSearch ]
                |> List.map (fun search ->
                    let byCorrelation = leastPassing (scannedSearch split search) |> List.map (withinCeiling ctx search)
                    search, combine byCorrelation, byCorrelation)
            else
                []
        let replayLives = if c = 0 then replayed |> Array.sumBy (fun r -> int64 r.Value.Length) else 0L
        { measurementSet = set
          measurementCorrelation = c
          measurementCandidate = k
          measurementSplit = split
          requirements = requirements
          measured = measuredSearches },
        int64 items.Length * int64 ctx.inputs.lives + replayLives)

// Retiring on the first of the month after the as-of date as the household stands: every Life from its own state,
// under one correlation value, with the replays its verdict needs.
let private presentUnit
    (ctx: Context)
    (groups: ResidencyGroup[])
    (state: GroupState)
    (set: RunSet)
    (c: int)
    (k: int)
    (firstCorrelationReplaysPassed: bool option)
    : Result<PresentOutput * int64, MonteCarloError> =
    let groupIndex = set.groupIndex
    let group = groups.[groupIndex]
    let next = ctx.candidates.[k]
    let measured: RetirementOutcome[] option[] = Array.zeroCreate futureSets.Length
    let work (fs: int) =
        let scope = group |> retirementScope Baseline AvailableSearch ctx.correlations.[c]
        let requestFor n : LifeRequest =
            { scope = scope
              source = FromFutureSet futureSets.[fs]
              n = n
              candidate = next
              pair = Unrescaled
              stopAtWindowEnd = false }
        measured.[fs] <- fullSet ctx (fun n -> [| groupIndex; phasePresentPosition; c; fs; n |]) requestFor
    let replayed: ReplayRecord list option[] = Array.zeroCreate 1
    let replayWork (_: int) =
        let scope = group |> retirementScope Baseline AvailableSearch ctx.correlations.[0]
        let requestFor start : LifeRequest =
            { scope = scope
              source = Replay start
              n = state.splits.[k].medianLife
              candidate = next
              pair = Unrescaled
              stopAtWindowEnd = false }
        replayed.[0] <- replayRecords ctx (fun j -> [| groupIndex; phasePresentReplays; j |]) requestFor k
    // The replays run once, under the first correlation value; under another, the verdict reads whether they passed.
    let replays = if firstCorrelationReplaysPassed.IsNone then runPhase ctx [| 1 |] replayWork else Ok()
    runPhase ctx (Array.create futureSets.Length 1) work
    |> Result.bind (fun () -> replays)
    |> Result.map (fun () ->
        let replays = replayed.[0] |> Option.defaultValue []
        let replaysPass = firstCorrelationReplaysPassed |> Option.defaultWith (fun () -> replays |> List.forall _.passed)
        let verdict (outcomes: RetirementOutcome[]) =
            let measurement = TestShare.measure outcomes
            let passesCounts = PassRule.passesCounts ctx.thresholds measurement.bankrupt.count measurement.stressFree.count
            measurement, passesCounts && replaysPass
        let validation, validationPasses = verdict measured.[0].Value
        let test, testPasses = verdict measured.[1].Value
        { presentSet = set
          presentCorrelationIndex = c
          presentMeasurement =
            { presentCorrelation = ctx.correlations.[c]
              presentValidation = validation
              validationPasses = validationPasses
              presentTest = test
              testPasses = testPasses }
          presentReplaysRun = replays
          presentReplaysPassed = replaysPass },
        int64 futureSets.Length * int64 ctx.inputs.lives + int64 replays.Length)

let private candidateRequirementsOf
    (ctx: Context)
    (split: ProjectedSplit)
    (scansByCorrelation: (SearchKind * PointResult[]) list list)
    : CandidateRequirement =
    let requirement (search: SearchKind) =
        scansByCorrelation
        |> List.map (fun scans -> pointsOf (scannedSearch split search) scans |> leastPassingOf |> withinCeiling ctx search)
        |> combine
    { availableRequirement = requirement AvailableSearch
      totalRequirement = requirement TotalSearch }

// The deciding set's curve from its stored or just-run scans, then the household's path, the chart's and percentile
// Lives, the position check and the Run's counts of unsettled plans.
let private finalUnit
    (ctx: Context)
    (groups: ResidencyGroup[])
    (deciding: GroupState)
    (scansOf: RunSet -> int -> int -> (SearchKind * PointResult[]) list)
    (talliesBefore: UnsettledPlans list)
    : Result<FinalOutput * int64, MonteCarloError> =
    let decidingSet = { groupIndex = 0; variantIndex = 0 }
    let curve =
        Array.init ctx.candidates.Length (fun k ->
            candidateRequirementsOf ctx deciding.splits.[k] [ for c in 0 .. ctx.correlations.Length - 1 -> scansOf decidingSet c k ])
    let testRecords = deciding.projections.[projectionSlot 0 Test]
    let path = HouseholdPath.compute ctx.candidates curve testRecords
    chartPhase ctx 0 groups.[0] deciding.splits curve path
    |> Result.bind (fun chart ->
        approximationPhase ctx 0 groups.[0] testRecords curve
        |> Result.map (fun approximation ->
            let chartLives = chart |> Option.map (fun _ -> int64 ctx.inputs.lives) |> Option.defaultValue 0L
            { finalCurve = curve
              finalDecidingSplits = deciding.splits
              finalPath = path
              finalChart = chart
              finalApproximation = approximation
              finalPositionCheck = PositionCheck.compute ctx.inputs.ruleOf55Age ctx.inputs.household ctx.candidates curve
              finalUnsettled = addTallies talliesBefore (talliesOf ctx) },
            chartLives + int64 approximation.Length))

// Units run one at a time, each in the first place of the given order whose units it reads are done; a unit's Lives run
// in parallel within it. Each unit is stored whole before the next starts; units already stored are skipped, and their
// grid points and counts read back.
let private runUnitsWith
    (ctx: Context)
    (elapsed: unit -> float)
    (reorder: UnitKey list -> UnitKey list)
    (journal: IUnitJournal)
    : Result<UnitsRun, MonteCarloError> =
    let groups = groupsOf ctx.inputs |> List.toArray
    let correlationCount = ctx.correlations.Length
    let units = unitsOf ctx.inputs |> reorder
    journal.Stored()
    |> Result.bind (fun stored ->
        let scans = Collections.Generic.Dictionary<RunSet * int * int, (SearchKind * PointResult[]) list>(HashIdentity.Structural)
        let replaysPassed = Collections.Generic.Dictionary<RunSet, bool>(HashIdentity.Structural)
        for KeyValue(key, unit) in stored do
            match key with
            | CandidateUnit(set, c, k) -> scans.[(set, c, k)] <- unit.storedScans
            | PresentUnit(set, 0) -> unit.storedReplaysPassed |> Option.iter (fun passed -> replaysPassed.[set] <- passed)
            | _ -> ()
        let finished = Collections.Generic.HashSet<UnitKey>(stored.Keys, HashIdentity.Structural)
        let groupsStored = Collections.Generic.HashSet<int>(stored.Keys |> Seq.choose groupOfUnit)
        let states = Collections.Generic.Dictionary<int, GroupState>()
        let mutable tallies = stored.Values |> Seq.fold (fun sum unit -> addTallies sum unit.storedTallies) (zeroTallies ctx.inputs)
        let results = ResizeArray<UnitResult>()
        let pending = ResizeArray<UnitKey>(units |> List.filter (fun key -> not (finished.Contains key)))
        let ready (key: UnitKey) =
            match key with
            | FinalUnit -> pending.Count = 1
            | other -> UnitOrder.dependsOn correlationCount other |> List.forall finished.Contains
        // The group's Projection Lives, run the first time a unit of the group needs them: regenerated on a resume,
        // never read back.
        let stateOf (uctx: Context) (g: int) : Result<GroupState * int64, MonteCarloError> =
            match states.TryGetValue g with
            | true, state -> Ok(state, 0L)
            | _ ->
                projectionPhase uctx g groups.[g]
                |> Result.map (fun projections ->
                    let splits = ctx.candidates |> Array.map (fun candidate -> compute candidate projections.[projectionSlot 0 Validation])
                    let state = { projections = projections; splits = splits }
                    states.[g] <- state
                    state, int64 (projections.Length * ctx.inputs.lives))
        let runOne (key: UnitKey) : Result<UnitResult, MonteCarloError> =
            let uctx = { ctx with tallies = ctx.inputs.assumptionSets |> List.map (fun set -> set, Array.zeroCreate 4) |> Map.ofList }
            let started = elapsed ()
            let g = groupOfUnit key |> Option.defaultValue 0
            stateOf uctx g
            |> Result.bind (fun (state, projectionLives) ->
                let projected = elapsed ()
                let ran =
                    match key with
                    | CandidateUnit(set, c, k) ->
                        let first = if c = 0 then None else Some scans.[(set, 0, k)]
                        candidateUnit uctx groups state set c k first |> Result.map (fun (o, n) -> CandidateDone o, n)
                    | MeasurementUnit(set, c, k) ->
                        let byCorrelation = [ for c' in 0 .. correlationCount - 1 -> scans.[(set, c', k)] ]
                        measurementUnit uctx groups state set c k byCorrelation |> Result.map (fun (o, n) -> MeasurementDone o, n)
                    | PresentUnit(set, c) ->
                        let k = (presentIndexOf ctx.inputs).Value
                        let first = if c = 0 then None else Some replaysPassed.[set]
                        presentUnit uctx groups state set c k first |> Result.map (fun (o, n) -> PresentDone o, n)
                    | FinalUnit ->
                        finalUnit uctx groups state (fun set c k -> scans.[(set, c, k)]) tallies
                        |> Result.map (fun (o, n) -> FinalDone o, n)
                ran
                |> Result.map (fun (output, lives) ->
                    let projectionsGo =
                        match groupOfUnit key with
                        | Some group when not (groupsStored.Contains group) ->
                            Some
                                { projectedGroup = groups.[group]
                                  projectedGroupIndex = group
                                  projectionSets = projectionSetsOf ctx state.projections
                                  projectedSplits = state.splits }
                        | _ -> None
                    { unitKey = key
                      unitName = UnitOrder.name (Array.toList groups) ctx.candidates key
                      output = output
                      groupProjections = projectionsGo
                      // A group's Projection Lives count with the unit that stores them; regenerated on a resume, they
                      // count only in this execution's total.
                      unitLives = lives
                      unitProjectionLives = if projectionsGo.IsSome then projectionLives else 0L
                      regeneratedLives = if projectionsGo.IsSome then 0L else projectionLives
                      unitTallies = talliesOf uctx
                      // Projection Lives run again on a resume are not this unit's: neither are their seconds.
                      unitSeconds = elapsed () - (if projectionsGo.IsSome then started else projected) }))
        let mutable outcome = Ok()
        while Result.isOk outcome && pending.Count > 0 do
            let index = pending.FindIndex(fun key -> ready key)
            if index < 0 then
                outcome <- Error(RunUnitsNotOrderable(UnitOrder.name (Array.toList groups) ctx.candidates pending.[0]))
            else
                let key = pending.[index]
                pending.RemoveAt index
                outcome <-
                    runOne key
                    |> Result.bind (fun unitResult ->
                        journal.Store unitResult
                        |> Result.map (fun () ->
                            finished.Add key |> ignore
                            groupOfUnit key |> Option.iter (groupsStored.Add >> ignore)
                            match unitResult.output with
                            | CandidateDone o -> scans.[(o.candidateSet, o.candidateCorrelation, o.candidateIndex)] <- o.scans
                            | PresentDone o when o.presentCorrelationIndex = 0 -> replaysPassed.[o.presentSet] <- o.presentReplaysPassed
                            | _ -> ()
                            tallies <- addTallies tallies unitResult.unitTallies
                            results.Add unitResult))
        outcome
        |> Result.map (fun () ->
            { results = List.ofSeq results
              unitsLivesSimulated = results |> Seq.sumBy (fun r -> r.unitLives + r.unitProjectionLives + r.regeneratedLives) }))

type private MemoryJournal() =
    interface IUnitJournal with
        member _.Stored() = Ok Map.empty
        member _.Store _ = Ok()

// The whole Run's result from its units, every one of which ran in this execution.
let private assemble (ctx: Context) (run: UnitsRun) : FiTestResult =
    let groups = groupsOf ctx.inputs
    let outputs = run.results |> List.map (fun r -> r.unitKey, r.output) |> Map.ofList
    let projectionsOf (g: int) =
        run.results |> List.pick (fun r -> r.groupProjections |> Option.filter (fun p -> p.projectedGroupIndex = g))
    let candidateScans set c k =
        match outputs.[CandidateUnit(set, c, k)] with
        | CandidateDone o -> o.scans
        | _ -> failwith "a candidate unit's output is a candidate's"
    let measuredOf set c k =
        match outputs.[MeasurementUnit(set, c, k)] with
        | MeasurementDone o -> o
        | _ -> failwith "a measurement unit's output is a measurement"
    let final =
        match outputs.[FinalUnit] with
        | FinalDone o -> o
        | _ -> failwith "the last unit's output is the Run's"
    let presentIndex = presentIndexOf ctx.inputs
    let groupResults =
        groups
        |> List.mapi (fun g group ->
            let projected = projectionsOf g
            let splits = projected.projectedSplits
            let variantResults =
                group.searchedVariants
                |> List.mapi (fun v variant ->
                    let set = { groupIndex = g; variantIndex = v }
                    let candidateResults =
                        ctx.candidates
                        |> Array.mapi (fun k candidate ->
                            let split = splits.[k]
                            let byCorrelation = [ for c in 0 .. ctx.correlations.Length - 1 -> candidateScans set c k ]
                            let measurements = [ for c in 0 .. ctx.correlations.Length - 1 -> measuredOf set c k ]
                            let outcome (search: SearchKind) : SearchOutcome =
                                let scanned = scannedSearch split search
                                let searched =
                                    byCorrelation
                                    |> List.mapi (fun c scans ->
                                        let points = pointsOf scanned scans
                                        { searchCorrelation = ctx.correlations.[c]
                                          points = points
                                          result =
                                            let found = GridSearch.ofDecisions (points |> Array.map _.amount) (points |> Array.map _.passed)
                                            { found with leastPassing = withinCeiling ctx search found.leastPassing } })
                                let reachable = searched |> List.forall (fun s -> s.result.leastPassing.IsSome)
                                let measurement =
                                    match measurements |> List.map (fun m -> m.measured |> List.tryFind (fun s -> s.measuredSearch = scanned)) with
                                    | Some first :: _ as all when reachable && all |> List.forall Option.isSome ->
                                        let byC = all |> List.map (fun m -> m.Value.measuredUnder)
                                        Some
                                            { measuredAmount = first.requirementAmount
                                              measuredPair = pair scanned split first.requirementAmount
                                              byCorrelation = byC
                                              replaysAtRequirement = first.replaysAt.Value
                                              testShareFailing =
                                                byC
                                                |> List.exists (fun m -> m.testVerdict.bankruptShareFailing || m.testVerdict.stressFreeShareFailing) }
                                    | _ -> None
                                { search = search
                                  searchesByCorrelation = searched
                                  requirement = searched |> List.map _.result.leastPassing |> combine
                                  measurement = measurement }
                            let available = outcome AvailableSearch
                            let total = outcome TotalSearch
                            { candidate = candidate
                              split = split
                              availableSearch = available
                              totalSearch = total
                              candidateRequirement =
                                { availableRequirement = available.requirement
                                  totalRequirement = total.requirement } })
                    { searchedVariant = variant
                      candidateResults = candidateResults })
            let presentPosition =
                match presentIndex with
                | Some k when UnitOrder.hasPresentUnit groups { groupIndex = g; variantIndex = 0 } ->
                    let presentOf c =
                        match outputs.[PresentUnit({ groupIndex = g; variantIndex = 0 }, c)] with
                        | PresentDone o -> o
                        | _ -> failwith "a present-position unit's output is a present position"
                    let under = [ for c in 0 .. ctx.correlations.Length - 1 -> presentOf c ]
                    Some
                        { presentCandidate = ctx.candidates.[k]
                          presentByCorrelation = under |> List.map _.presentMeasurement
                          presentReplays = under.Head.presentReplaysRun }
                | _ -> None
            { group = group
              projections = projected.projectionSets
              splits = splits
              qualifyingReplayStarts = ctx.replayStarts |> Array.map Array.toList
              variantResults = variantResults
              presentPosition = presentPosition })
    { candidateMonths = ctx.candidates
      groups = groupResults
      curve = final.finalCurve
      householdPath = final.finalPath
      chartLives = final.finalChart
      approximation = final.finalApproximation
      positionCheck = final.finalPositionCheck
      livesSimulated = run.unitsLivesSimulated
      unsettledPlans = final.finalUnsettled }

/// The Run's units on the given journal, in the units' order rearranged by `reorder` (identity for a Run): a unit the
/// journal holds already is not run again. `elapsed` gives the seconds on the caller's clock, for each unit's time.
/// Checks N ≥ 1,000 as `run` does.
let runUnits
    (inputs: FiTestInputs)
    (runner: ILifeRunner)
    (parallelism: int)
    (taskOrder: TaskOrder)
    (elapsed: unit -> float)
    (reorder: UnitKey list -> UnitKey list)
    (journal: IUnitJournal)
    : Result<UnitsRun, MonteCarloError> =
    confirmEnoughLives inputs
    |> Result.bind (fun () -> runUnitsWith (context inputs runner parallelism taskOrder) elapsed reorder journal)

/// `runAtStatedLives` with the units' order rearranged by `reorder`: the seam for a test that the order
/// changes no result.
let runAtStatedLivesInOrder
    (inputs: FiTestInputs)
    (runner: ILifeRunner)
    (parallelism: int)
    (taskOrder: TaskOrder)
    (reorder: UnitKey list -> UnitKey list)
    : Result<FiTestResult, MonteCarloError> =
    let ctx = context inputs runner parallelism taskOrder
    runUnitsWith ctx (fun () -> 0.0) reorder (MemoryJournal()) |> Result.map (assemble ctx)

/// The Run's orchestration below its N ≥ 1,000 check: every other step of `run`, at whatever number of Lives the
/// inputs give. It is the seam the determinism tests use at a small N (REQ-MC-6.4); a Run always goes through `run`.
let runAtStatedLives
    (inputs: FiTestInputs)
    (runner: ILifeRunner)
    (parallelism: int)
    (taskOrder: TaskOrder)
    : Result<FiTestResult, MonteCarloError> =
    runAtStatedLivesInOrder inputs runner parallelism taskOrder id

/// Runs the financial independence test, every Life through the runner. Units run one at a time in the units' order;
/// Lives of one task run in ascending n and every count, share and percentile is reduced in index order after its
/// phase, so results are identical whatever the parallelism and task order; a failing Run names the same Life whatever
/// they are.
let run (inputs: FiTestInputs) (runner: ILifeRunner) (parallelism: int) (taskOrder: TaskOrder) : Result<FiTestResult, MonteCarloError> =
    confirmEnoughLives inputs |> Result.bind (fun () -> runAtStatedLives inputs runner parallelism taskOrder)

type EstimateSample =
    { sampleCandidate: Month.Month
      // 1 when the sampled candidate's Projected Split has no locked funds (the Total search is not run), else 2.
      sampleSearches: int
      sampleReplayStarts: int
      scanLives: int64
      scanSeconds: float
      replayLives: int64
      replaySeconds: float }

/// Runs the deciding set's Projection Lives and Projected Split, then the middle candidate's replays and its
/// first-correlation scans on one thread, each timed apart by the caller's `time` (which runs the work it is given and
/// returns its seconds): replay Lives stop at the window's end and scan Lives run to the Horizon, so they cost
/// differently.
let estimateSample (inputs: FiTestInputs) (runner: ILifeRunner) (time: (unit -> unit) -> float) : Result<EstimateSample, MonteCarloError> =
    confirmEnoughLives inputs
    |> Result.bind (fun () ->
        let ctx = context inputs runner 1 LongestFirst
        let group = { (groupsOf inputs).Head with searchedVariants = [ Baseline ] }
        projectionPhase ctx 0 group
        |> Result.bind (fun projections ->
            let splits = ctx.candidates |> Array.map (fun candidate -> compute candidate projections.[projectionSlot 0 Validation])
            let k = ctx.candidates.Length / 2
            let replays = ref (Ok(createTable [||], 0L))
            let replaySeconds = time (fun () -> replays.Value <- replayTablePhase ctx 0 group splits [| k |])
            replays.Value
            |> Result.bind (fun (table, replayLives) ->
                let scans = ref (Ok [||])
                let scanSeconds = time (fun () -> scans.Value <- scanPhase ctx 0 group splits table [| k |] [| 0 |])
                scans.Value
                |> Result.map (fun scanned ->
                    { sampleCandidate = ctx.candidates.[k]
                      sampleSearches = (searches splits.[k]).Length
                      sampleReplayStarts = ctx.replayStarts.[k].Length
                      scanLives = sumPoints scanned
                      scanSeconds = scanSeconds
                      replayLives = replayLives
                      replaySeconds = replaySeconds }))))

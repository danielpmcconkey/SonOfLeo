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
      gridStep: float<usdToday>
      gridCeiling: float<usdToday>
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
              gridStep = t.gridStep
              gridCeiling = t.gridCeiling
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
      stressFreeCount: int }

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
      amounts: float<usdToday>[]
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
    let gridCount = ctx.amounts.Length
    let allPass =
        Array.init variants.Length (fun _ ->
            Array.init ctx.candidates.Length (fun _ -> Array.init 2 (fun _ -> Array.create gridCount true)))
    let items =
        [| for v in 0 .. variants.Length - 1 do
               for k in candidateIndices do
                   for search in searches splits.[k] do
                       for i in 0 .. gridCount - 1 do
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
                          pair = pair search splits.[k] ctx.amounts.[i]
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
    let gridCount = ctx.amounts.Length
    let tasks =
        [| for v in 0 .. variants.Length - 1 do
               for c in correlationIndices do
                   for k in candidateIndices do
                       for search in searches splits.[k] do
                           { variantIndex = v
                             correlationIndex = c
                             candidateIndex = k
                             scanSearch = search } |]
    let results: PointResult option[][] = Array.init tasks.Length (fun _ -> Array.zeroCreate gridCount)
    let work (taskIndex: int) =
        let task = tasks.[taskIndex]
        let k = task.candidateIndex
        let s = searchIndex task.scanSearch
        let candidate = ctx.candidates.[k]
        let scope = group |> retirementScope variants.[task.variantIndex] task.scanSearch ctx.correlations.[task.correlationIndex]
        for i in gridCount - 1 .. -1 .. 0 do
            let amount = ctx.amounts.[i]
            if not (table |> allPass task.variantIndex k s i) then
                results.[taskIndex].[i] <-
                    Some
                        { amount = amount
                          passed = false
                          failedOnReplay = true
                          livesSimulated = 0
                          bankruptCount = 0
                          stressFreeCount = 0 }
            else
                let tested = pair task.scanSearch splits.[k] amount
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
                                  stressFreeCount = stressFreeNow }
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

type private MeasureItem =
    { measureVariant: int
      measureCandidate: int
      measureSearch: SearchKind
      measureCorrelation: int
      measureSet: int
      measureAmount: float<usdToday> }

// At each Requirement: every validation and test Life under both correlations, and the replays lived on for the records.
let private measurementPhase
    (ctx: Context)
    (groupIndex: int)
    (group: ResidencyGroup)
    (splits: ProjectedSplit[])
    (requirements: Map<int * int * int, float<usdToday>>)
    : Result<Map<int * int * int, RequirementMeasurement>, MonteCarloError> =
    let variants = group.searchedVariants |> List.toArray
    let reached = requirements |> Map.toArray
    let items =
        [| for (v, k, s), amount in reached do
               for c in 0 .. ctx.correlations.Length - 1 do
                   for set in 0 .. futureSets.Length - 1 do
                       { measureVariant = v
                         measureCandidate = k
                         measureSearch = (if s = 0 then AvailableSearch else TotalSearch)
                         measureCorrelation = c
                         measureSet = set
                         measureAmount = amount } |]
    let measured: TestShare.Measurement option[] = Array.zeroCreate items.Length
    let work (item: int) =
        let m = items.[item]
        let k = m.measureCandidate
        let scope = group |> retirementScope variants.[m.measureVariant] m.measureSearch ctx.correlations.[m.measureCorrelation]
        let tested = pair m.measureSearch splits.[k] m.measureAmount
        let keyFor n =
            [| groupIndex; phaseMeasurement; m.measureVariant; m.measureCorrelation; m.measureSet; n; k; searchIndex m.measureSearch |]
        let requestFor n : LifeRequest =
            { scope = scope
              source = FromFutureSet futureSets.[m.measureSet]
              n = n
              candidate = ctx.candidates.[k]
              pair = tested
              stopAtWindowEnd = false }
        measured.[item] <- fullSet ctx keyFor requestFor |> Option.map TestShare.measure
    let replayed: ReplayRecord list option[] = Array.zeroCreate reached.Length
    let replayWork (item: int) =
        let (v, k, s), amount = reached.[item]
        let search = if s = 0 then AvailableSearch else TotalSearch
        let scope = group |> retirementScope variants.[v] search ctx.correlations.[0]
        let requestFor start : LifeRequest =
            { scope = scope
              source = Replay start
              n = splits.[k].medianLife
              candidate = ctx.candidates.[k]
              pair = pair search splits.[k] amount
              stopAtWindowEnd = false }
        let keyFor j = [| groupIndex; phaseReplaysAtRequirement; v; k; s; j |]
        replayed.[item] <- replayRecords ctx keyFor requestFor k
    runPhase ctx (items |> Array.map (fun m -> monthsLived ctx m.measureCandidate)) work
    |> Result.bind (fun () -> runPhase ctx (reached |> Array.map (fun ((_, k, _), _) -> monthsLived ctx k)) replayWork)
    |> Result.map (fun () ->
        let perRequirement = ctx.correlations.Length * futureSets.Length
        reached
        |> Array.mapi (fun item ((v, k, s), amount) ->
            let byCorrelation =
                [ for c in 0 .. ctx.correlations.Length - 1 ->
                      let at set = measured.[item * perRequirement + c * futureSets.Length + set].Value
                      let test = at 1
                      { measuredCorrelation = ctx.correlations.[c]
                        validation = at 0
                        test = test
                        testVerdict = TestShare.failing ctx.inputs.maxFailureRate ctx.inputs.minStressFreeShare test } ]
            let search = if s = 0 then AvailableSearch else TotalSearch
            let measurement =
                { measuredAmount = amount
                  measuredPair = pair search splits.[k] amount
                  byCorrelation = byCorrelation
                  replaysAtRequirement = replayed.[item].Value
                  testShareFailing =
                    byCorrelation
                    |> List.exists (fun (m: CorrelationMeasurement) ->
                        m.testVerdict.bankruptShareFailing || m.testVerdict.stressFreeShareFailing) }
            (v, k, s), measurement)
        |> Map.ofArray)

let private assembleVariants
    (ctx: Context)
    (group: ResidencyGroup)
    (splits: ProjectedSplit[])
    (scans: (ScanTask * PointResult[])[])
    (measurements: Map<int * int * int, RequirementMeasurement>)
    : VariantResult list =
    let scanned = scans |> Array.map (fun (t, points) -> (t.variantIndex, t.correlationIndex, t.candidateIndex, searchIndex t.scanSearch), points) |> Map.ofArray
    group.searchedVariants
    |> List.mapi (fun v variant ->
        let candidateResults =
            ctx.candidates
            |> Array.mapi (fun k candidate ->
                let split = splits.[k]
                let outcome (search: SearchKind) : SearchOutcome =
                    let scannedSearch = if searches split |> List.contains search then search else AvailableSearch
                    let s = searchIndex scannedSearch
                    let byCorrelation =
                        [ for c in 0 .. ctx.correlations.Length - 1 ->
                              let points = scanned.[(v, c, k, s)]
                              { searchCorrelation = ctx.correlations.[c]
                                points = points
                                result = GridSearch.ofDecisions ctx.amounts (points |> Array.map _.passed) } ]
                    { search = search
                      searchesByCorrelation = byCorrelation
                      requirement = byCorrelation |> List.map (fun (c: CorrelationSearch) -> c.result.leastPassing) |> combine
                      measurement = measurements |> Map.tryFind (v, k, s) }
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

let private requirementsToMeasure
    (splits: ProjectedSplit[])
    (scans: (ScanTask * PointResult[])[])
    (ctx: Context)
    (variantCount: int)
    : Map<int * int * int, float<usdToday>> =
    let scanned = scans |> Array.map (fun (t, points) -> (t.variantIndex, t.correlationIndex, t.candidateIndex, searchIndex t.scanSearch), points) |> Map.ofArray
    [| for v in 0 .. variantCount - 1 do
           for k in 0 .. ctx.candidates.Length - 1 do
               for search in searches splits.[k] -> v, k, searchIndex search |]
    |> Array.choose (fun (v, k, s) ->
        let leastPassing =
            [ for c in 0 .. ctx.correlations.Length - 1 ->
                  (GridSearch.ofDecisions ctx.amounts (scanned.[(v, c, k, s)] |> Array.map _.passed)).leastPassing ]
        match combine leastPassing with
        | Reachable amount -> Some((v, k, s), amount)
        | Unreachable -> None)
    |> Map.ofArray

// The deciding set's chart Lives: its test Retirement Lives under the first correlation at the Total Requirement of the
// candidate by which half the Projection Lives have crossed, else of the latest reachable candidate.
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

// Retiring on the first of the month after the as-of date as the household stands: every Life from its own state.
let private presentPositionPhase
    (ctx: Context)
    (groupIndex: int)
    (group: ResidencyGroup)
    (splits: ProjectedSplit[])
    : Result<PresentPosition option, MonteCarloError> =
    let next = ctx.inputs.asOfMonth |> Month.addMonths 1
    match ctx.candidates |> Array.tryFindIndex ((=) next) with
    | None -> Ok None
    | Some k ->
        let items = [| for c in 0 .. ctx.correlations.Length - 1 do for set in 0 .. futureSets.Length - 1 do c, set |]
        let measured: RetirementOutcome[] option[] = Array.zeroCreate items.Length
        let work (item: int) =
            let c, set = items.[item]
            let scope = group |> retirementScope Baseline AvailableSearch ctx.correlations.[c]
            let requestFor n : LifeRequest =
                { scope = scope
                  source = FromFutureSet futureSets.[set]
                  n = n
                  candidate = next
                  pair = Unrescaled
                  stopAtWindowEnd = false }
            measured.[item] <- fullSet ctx (fun n -> [| groupIndex; phasePresentPosition; c; set; n |]) requestFor
        let replayed: ReplayRecord list option[] = Array.zeroCreate 1
        let replayWork (_: int) =
            let scope = group |> retirementScope Baseline AvailableSearch ctx.correlations.[0]
            let requestFor start : LifeRequest =
                { scope = scope
                  source = Replay start
                  n = splits.[k].medianLife
                  candidate = next
                  pair = Unrescaled
                  stopAtWindowEnd = false }
            replayed.[0] <- replayRecords ctx (fun j -> [| groupIndex; phasePresentReplays; j |]) requestFor k
        runPhase ctx (Array.create items.Length 1) work
        |> Result.bind (fun () -> runPhase ctx [| 1 |] replayWork)
        |> Result.map (fun () ->
            let replays = replayed.[0].Value
            let replaysPass = replays |> List.forall _.passed
            let verdict (outcomes: RetirementOutcome[]) =
                let measurement = TestShare.measure outcomes
                let passesCounts = PassRule.passesCounts ctx.thresholds measurement.bankrupt.count measurement.stressFree.count
                measurement, passesCounts && replaysPass
            let byCorrelation =
                [ for c in 0 .. ctx.correlations.Length - 1 ->
                      let at set = measured.[c * futureSets.Length + set].Value |> verdict
                      let validation, validationPasses = at 0
                      let test, testPasses = at 1
                      { presentCorrelation = ctx.correlations.[c]
                        presentValidation = validation
                        validationPasses = validationPasses
                        presentTest = test
                        testPasses = testPasses } ]
            Some
                { presentCandidate = next
                  presentByCorrelation = byCorrelation
                  presentReplays = replays })

let private sumPoints (scans: (ScanTask * PointResult[])[]) : int64 =
    scans |> Array.sumBy (fun (_, points) -> points |> Array.sumBy (fun p -> int64 p.livesSimulated))

type private GroupRun =
    { result: GroupResult
      lives: int64 }

let private runGroup (ctx: Context) (groupIndex: int) (group: ResidencyGroup) : Result<GroupRun, MonteCarloError> =
    let allCandidates = Array.init ctx.candidates.Length id
    let variantCount = group.searchedVariants.Length
    projectionPhase ctx groupIndex group
    |> Result.bind (fun projections ->
        let splits = ctx.candidates |> Array.map (fun candidate -> compute candidate projections.[projectionSlot 0 Validation])
        replayTablePhase ctx groupIndex group splits allCandidates
        |> Result.bind (fun (table, replayLives) ->
            scanPhase ctx groupIndex group splits table allCandidates (Array.init ctx.correlations.Length id)
            |> Result.bind (fun scans ->
                let toMeasure = requirementsToMeasure splits scans ctx variantCount
                measurementPhase ctx groupIndex group splits toMeasure
                |> Result.bind (fun measurements ->
                    let presentPosition =
                        if group.kind = MainSearch then presentPositionPhase ctx groupIndex group splits else Ok None
                    presentPosition
                    |> Result.map (fun present ->
                        let projectionSets =
                            [ for c in 0 .. ctx.correlations.Length - 1 do
                                  for set in futureSets ->
                                      { projectionCorrelation = ctx.correlations.[c]
                                        projectionFutureSet = set
                                        records = projections.[projectionSlot c set] } ]
                        let measuredLives =
                            toMeasure
                            |> Map.toSeq
                            |> Seq.sumBy (fun ((_, k, _), _) -> int64 (4 * ctx.inputs.lives + ctx.replayStarts.[k].Length))
                        let presentLives =
                            present
                            |> Option.map (fun p -> int64 (4 * ctx.inputs.lives + p.presentReplays.Length))
                            |> Option.defaultValue 0L
                        { result =
                            { group = group
                              projections = projectionSets
                              splits = splits
                              qualifyingReplayStarts = ctx.replayStarts |> Array.map Array.toList
                              variantResults = assembleVariants ctx group splits scans measurements
                              presentPosition = present }
                          lives =
                            int64 (projections.Length * ctx.inputs.lives)
                            + replayLives
                            + sumPoints scans
                            + measuredLives
                            + presentLives })))))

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
      amounts = Grid.amounts inputs.gridStep inputs.gridCeiling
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

/// The Run's orchestration below its N ≥ 1,000 check: every other step of `run`, at whatever number of Lives the
/// inputs give. It is the seam the determinism tests use at a small N (REQ-MC-6.4); a Run always goes through `run`.
let runAtStatedLives
    (inputs: FiTestInputs)
    (runner: ILifeRunner)
    (parallelism: int)
    (taskOrder: TaskOrder)
    : Result<FiTestResult, MonteCarloError> =
    let ctx = context inputs runner parallelism taskOrder
    let groups = groupsOf inputs
    let rec runAll (index: int) (remaining: ResidencyGroup list) (finished: GroupRun list) =
        match remaining with
        | [] -> Ok(List.rev finished)
        | group :: rest -> runGroup ctx index group |> Result.bind (fun done' -> runAll (index + 1) rest (done' :: finished))
    runAll 0 groups []
    |> Result.bind (fun runs ->
        let deciding = runs.Head
        let decidingGroup = deciding.result.group
        let baseline = deciding.result.variantResults.Head
        let curve = baseline.candidateResults |> Array.map _.candidateRequirement
        let testRecords = deciding.result.projections |> List.find (fun p -> p.projectionCorrelation = ctx.correlations.[0] && p.projectionFutureSet = Test) |> _.records
        let path = HouseholdPath.compute ctx.candidates curve testRecords
        chartPhase ctx 0 decidingGroup deciding.result.splits curve path
        |> Result.bind (fun chart ->
            approximationPhase ctx 0 decidingGroup testRecords curve
            |> Result.map (fun approximation ->
                let chartLives = chart |> Option.map (fun _ -> int64 ctx.inputs.lives) |> Option.defaultValue 0L
                { candidateMonths = ctx.candidates
                  groups = runs |> List.map _.result
                  curve = curve
                  householdPath = path
                  chartLives = chart
                  approximation = approximation
                  positionCheck = PositionCheck.compute inputs.ruleOf55Age inputs.household ctx.candidates curve
                  livesSimulated =
                    (runs |> List.sumBy _.lives) + chartLives + int64 approximation.Length
                  unsettledPlans =
                    inputs.assumptionSets
                    |> List.map (fun set ->
                        let counts = ctx.tallies.[set]
                        { unsettledSet = set
                          lives = counts.[0]
                          livesWithUnsettledPlan = counts.[1]
                          plans = counts.[2]
                          unsettledPlans = counts.[3] }) })))

/// Runs the financial independence test, every Life through the runner. Lives of one task run in ascending n and every
/// count, share and percentile is reduced in index order after its phase, so results are identical whatever the
/// parallelism and task order; a failing Run names the same Life whatever they are.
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

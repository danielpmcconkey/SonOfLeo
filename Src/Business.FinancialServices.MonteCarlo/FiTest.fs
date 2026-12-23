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
      confirmationCount: int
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
              confirmationCount = t.confirmationCount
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
      // The amounts the search tested, ascending.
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
      // Runs at most `parallelism` pieces of the Run's work at once, however its work items nest.
      scheduler: TaskScheduler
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

let private guarded (describe: unit -> string) (call: unit -> Result<'value, MonteCarloError>) : Result<'value, MonteCarloError> =
    try
        call ()
    with ex ->
        let life = describe ()
        Error(LifeFailedUnexpectedly(life, ex.Message))

let private attempt
    (floor: FailureFloor)
    (key: int[])
    (describe: unit -> string)
    (call: unit -> Result<'value, MonteCarloError>)
    : 'value option =
    if floor.Excludes key then
        None
    else
        match guarded describe call with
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

let private simulate (ctx: Context) (request: LifeRequest) : Result<RetirementOutcome, MonteCarloError> =
    guarded (fun () -> describeRetirement request) (fun () -> ctx.runner.runRetirement request)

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
    let options = ParallelOptions(MaxDegreeOfParallelism = max 1 ctx.parallelism, TaskScheduler = ctx.scheduler)
    let partitioner = Partitioner.Create(order, EnumerablePartitionerOptions.NoBuffering)
    Parallel.ForEach(partitioner, options, Action<int>(work)) |> ignore
    match ctx.floor.Failure with
    | Some e -> Error e
    | None -> Ok()

// Lives 1 to `count` in parallel, decided as on one thread. A free thread takes the next Life not yet taken, until the
// decision is made; `decide` is given the outcomes one at a time in ascending n, whatever order the Lives finished in,
// and gives a decision at the Life that settles it. Lives simulated past that one are discarded: neither counted nor
// tallied, and an error of theirs fails nothing. A Life that errors before a decision is recorded as the Run's failure.
// None when the Run has failed, or when no Life decides. Called from a phase's work item, it shares the phase's threads.
let private decideInOrder
    (ctx: Context)
    (count: int)
    (keyFor: int -> int[])
    (requestFor: int -> LifeRequest)
    (decide: int -> RetirementOutcome -> 'decision option)
    : 'decision option =
    let gate = obj ()
    let finished: Result<RetirementOutcome, MonteCarloError> option[] = Array.zeroCreate count
    let mutable taken = 0
    let mutable read = 0
    let mutable stopped = false
    let mutable decision: 'decision option = None
    // Under the gate: reads every outcome that is next in ascending n.
    let readOn () =
        while not stopped && read < count && finished.[read].IsSome do
            let n = read + 1
            match finished.[read].Value with
            | Error e ->
                ctx.floor.Record(keyFor n, e)
                stopped <- true
            | Ok outcome ->
                finished.[read] <- None
                read <- n
                tally ctx (requestFor n) outcome
                decision <- decide n outcome
                stopped <- decision.IsSome
    let takeNext () : int option =
        lock gate (fun () ->
            if stopped || taken = count then
                None
            elif ctx.floor.Excludes(keyFor (taken + 1)) then
                // The Run has failed at an earlier Life, so nothing past it matters.
                stopped <- true
                None
            else
                taken <- taken + 1
                Some taken)
    let rec work () =
        match takeNext () with
        | None -> ()
        | Some n ->
            let outcome = simulate ctx (requestFor n)
            lock gate (fun () ->
                finished.[n - 1] <- Some outcome
                readOn ())
            work ()
    let threads = min (max 1 ctx.parallelism) (max 1 count)
    if threads = 1 then
        work ()
    else
        let options = ParallelOptions(MaxDegreeOfParallelism = threads, TaskScheduler = ctx.scheduler)
        Parallel.For(0, threads, options, Action<int>(fun _ -> work ())) |> ignore
    decision

let private monthsLived (ctx: Context) (candidateIndex: int) : int =
    Month.monthsFrom ctx.candidates.[candidateIndex] ctx.inputs.horizonLastMonth + 1

let private windowEndAt (ctx: Context) (candidate: Month.Month) : Month.Month =
    windowEnd ctx.inputs.replayMinimumWindowYears ctx.inputs.horizonLastMonth candidate

// ---- the phases of one residency group ----

let private phaseProjections = 0
let private phaseSearches = 1
let private phaseMeasurement = 2
let private phaseReplaysAtRequirement = 3
let private phaseChartLives = 4
let private phaseApproximation = 5
let private phasePresentPosition = 6
let private phasePresentReplays = 7
let private phaseAgreement = 8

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

/// One search's tested points, ascending by amount, and the replay Lives it ran.
type private Searched =
    { searchedKind: SearchKind
      searchedPoints: PointResult[]
      searchedReplayLives: int64 }

/// The amounts one correlation value tests on one search's grid, and what testing them cost.
type private AmountTester
    (
        ctx: Context,
        group: ResidencyGroup,
        variant: ScopeVariant,
        split: ProjectedSplit,
        k: int,
        search: SearchKind,
        amounts: float<usdToday>[],
        // The Life's key before its part (replay or Monte Carlo) and number.
        keyOfPlace: unit -> int[],
        // The replays' verdicts by amount, shared by the correlation values: a replay does not depend on them.
        replayVerdicts: Collections.Generic.Dictionary<float<usdToday>, bool>
    ) =
    let candidate = ctx.candidates.[k]
    let window = windowEndAt ctx candidate
    let starts = ctx.replayStarts.[k]
    let replayScope = group |> retirementScope variant search ctx.correlations.[0]
    let mutable replayLives = 0L

    // In start-month order, stopping at the first that fails.
    let replaysPass (amount: float<usdToday>) : bool option =
        match replayVerdicts.TryGetValue amount with
        | true, verdict -> Some verdict
        | _ when starts.Length = 0 ->
            replayVerdicts.[amount] <- true
            Some true
        | _ ->
            let place = keyOfPlace ()
            let requestFor (j: int) : LifeRequest =
                { scope = replayScope
                  source = Replay starts.[j - 1]
                  n = split.medianLife
                  candidate = candidate
                  pair = pair search split amount
                  stopAtWindowEnd = true }
            let decide (j: int) (outcome: RetirementOutcome) =
                if not (passes ctx.inputs.fundedRatioMinimum window outcome) then Some(false, j)
                elif j = starts.Length then Some(true, j)
                else None
            decideInOrder ctx starts.Length (fun j -> [| yield! place; 0; j |]) requestFor decide
            |> Option.map (fun (verdict, ran) ->
                replayLives <- replayLives + int64 ran
                replayVerdicts.[amount] <- verdict
                verdict)

    let validate (c: int) (amount: float<usdToday>) : PointResult option =
        let place = keyOfPlace ()
        let scope = group |> retirementScope variant search ctx.correlations.[c]
        let tested = pair search split amount
        let requestFor (n: int) : LifeRequest =
            { scope = scope
              source = FromFutureSet Validation
              n = n
              candidate = candidate
              pair = tested
              stopAtWindowEnd = false }
        let bankruptBy = Array.zeroCreate ctx.inputs.lives
        let stressFreeBy = Array.zeroCreate ctx.inputs.lives
        let mutable bankrupt = 0
        let mutable stressFree = 0
        let decide (n: int) (outcome: RetirementOutcome) =
            bankruptBy.[n - 1] <- outcome.bankruptcy.IsSome
            stressFreeBy.[n - 1] <- outcome.stressFree
            if outcome.bankruptcy.IsSome then bankrupt <- bankrupt + 1
            if outcome.stressFree then stressFree <- stressFree + 1
            match PassRule.decide ctx.thresholds n bankrupt stressFree with
            | PassRule.Undecided -> None
            | decision ->
                Some
                    { amount = amount
                      passed = (decision = PassRule.Passes)
                      failedOnReplay = false
                      livesSimulated = n
                      bankruptCount = bankrupt
                      stressFreeCount = stressFree
                      bankruptLives = Some(LifeBits.ofArray (Array.sub bankruptBy 0 n))
                      stressFreeLives = Some(LifeBits.ofArray (Array.sub stressFreeBy 0 n)) }
        decideInOrder ctx ctx.inputs.lives (fun n -> [| yield! place; 1; n |]) requestFor decide

    member _.ReplayLives = replayLives

    /// Tests the amount at a grid index under a correlation value: its replays, then, when they pass, its Lives.
    member _.Test(c: int, index: int) : PointResult option =
        let amount = amounts.[index]
        replaysPass amount
        |> Option.bind (fun pass ->
            if pass then
                validate c amount
            else
                Some
                    { amount = amount
                      passed = false
                      failedOnReplay = true
                      livesSimulated = 0
                      bankruptCount = 0
                      stressFreeCount = 0
                      bankruptLives = Some LifeBits.empty
                      stressFreeLives = Some LifeBits.empty })

let private replayVerdictsOf (search: SearchKind) (scans: (SearchKind * PointResult[]) list) =
    let verdicts = Collections.Generic.Dictionary<float<usdToday>, bool>()
    for kind, points in scans do
        if kind = search then
            for p in points do
                verdicts.[p.amount] <- not p.failedOnReplay
    verdicts

// Each search of one candidate under one correlation value, one task a search: GridSearch.bisect chooses the amounts.
// At each, the replays run, and one that fails fails the amount with no Monte Carlo Life; otherwise validation Lives run
// until their counts, taken in ascending n, decide it. The replays do not depend on the correlation value, so an amount
// the first value's search tested (`firstSearches`) takes its replays' verdict from there.
// Which amounts a search comes to depends on its earlier ones, so a Life's key orders it by its place in its own search,
// and a failing Run names the same Life whatever the threads did.
let private searchPhase
    (ctx: Context)
    (groupIndex: int)
    (group: ResidencyGroup)
    (variant: ScopeVariant)
    (splits: ProjectedSplit[])
    (k: int)
    (c: int)
    (firstSearches: (SearchKind * PointResult[]) list)
    : Result<Searched list, MonteCarloError> =
    let kinds = searches splits.[k] |> List.toArray
    let found: Searched option[] = Array.zeroCreate kinds.Length
    let work (task: int) =
        let search = kinds.[task]
        let amounts = amountsOf ctx splits.[k] search
        let points = Collections.Generic.SortedDictionary<int, PointResult>()
        let keyOfPlace () = [| groupIndex; phaseSearches; searchIndex search; points.Count |]
        let tester =
            AmountTester(ctx, group, variant, splits.[k], k, search, amounts, keyOfPlace, replayVerdictsOf search firstSearches)
        let test (i: int) : bool option =
            tester.Test(c, i)
            |> Option.map (fun point ->
                points.[i] <- point
                point.passed)
        GridSearch.bisect amounts.Length ctx.inputs.confirmationCount test
        |> Option.iter (fun _ ->
            found.[task] <-
                Some
                    { searchedKind = search
                      searchedPoints = Seq.toArray points.Values
                      searchedReplayLives = tester.ReplayLives })
    runPhase ctx (kinds |> Array.map (fun _ -> monthsLived ctx k)) work
    |> Result.map (fun () -> found |> Array.map Option.get |> Array.toList)

/// The amount a search found, from the points it tested (amounts ascending).
let private leastPassingOf (points: PointResult[]) : float<usdToday> option =
    (GridSearch.ofDecisions (points |> Array.map _.amount) (points |> Array.map _.passed)).leastPassing

/// One search's agreement: the points it added under each correlation value, ascending by amount, and its replay Lives.
type private Agreed =
    { agreedKind: SearchKind
      addedPoints: PointResult[][]
      agreementReplayLives: int64 }

// Each search of one candidate made to agree across the correlation values, one task a search (GridSearch.agree). A
// search unreachable under either value has nothing to agree on.
let private agreementPhase
    (ctx: Context)
    (groupIndex: int)
    (group: ResidencyGroup)
    (variant: ScopeVariant)
    (split: ProjectedSplit)
    (k: int)
    (scansByCorrelation: (SearchKind * PointResult[]) list list)
    : Result<Agreed list, MonteCarloError> =
    let kinds = searches split |> List.toArray
    let agreed: Agreed option[] = Array.zeroCreate kinds.Length
    let work (task: int) =
        let search = kinds.[task]
        let amounts = amountsOf ctx split search
        let pointsBy = scansByCorrelation |> List.map (fun scans -> scans |> List.find (fun (s, _) -> s = search) |> snd)
        let added = pointsBy |> List.map (fun _ -> Collections.Generic.SortedDictionary<int, PointResult>()) |> List.toArray
        let keyOfPlace () = [| groupIndex; phaseAgreement; searchIndex search; added |> Array.sumBy _.Count |]
        let tester =
            AmountTester(ctx, group, variant, split, k, search, amounts, keyOfPlace, replayVerdictsOf search (List.concat scansByCorrelation))
        let test (c: int) (i: int) : bool option =
            tester.Test(c, i)
            |> Option.map (fun point ->
                added.[c].[i] <- point
                point.passed)
        let searched (points: PointResult[]) : GridSearch.Searched option =
            let indexOf (amount: float<usdToday>) = Array.BinarySearch(amounts, amount)
            leastPassingOf points
            |> Option.map (fun least ->
                { verdicts = points |> Array.map (fun p -> indexOf p.amount, p.passed) |> Array.toList
                  found = indexOf least })
        let settled =
            match pointsBy |> List.map searched with
            | [ Some first; Some second ] ->
                (GridSearch.agree amounts.Length ctx.inputs.confirmationCount first second test).IsSome
            | _ -> true
        if settled then
            agreed.[task] <-
                Some
                    { agreedKind = search
                      addedPoints = added |> Array.map (fun points -> Seq.toArray points.Values)
                      agreementReplayLives = tester.ReplayLives }
    runPhase ctx (kinds |> Array.map (fun _ -> monthsLived ctx k)) work
    |> Result.map (fun () -> agreed |> Array.map Option.get |> Array.toList)

// Every Life of several Future sets, in parallel over all of them; each set's outcomes by n − 1.
let private fullSets
    (ctx: Context)
    (sets: int)
    (cost: int)
    (keyFor: int -> int -> int[])
    (requestFor: int -> int -> LifeRequest)
    : Result<RetirementOutcome[][], MonteCarloError> =
    let lives = ctx.inputs.lives
    let outcomes: RetirementOutcome[][] = Array.init sets (fun _ -> Array.zeroCreate lives)
    let work (item: int) =
        let set = item / lives
        let n = item % lives + 1
        retire ctx (keyFor set n) (requestFor set n) |> Option.iter (fun outcome -> outcomes.[set].[n - 1] <- outcome)
    runPhase ctx (Array.create (sets * lives) cost) work |> Result.map (fun () -> outcomes)

// The candidate's replays at each of several Requirements, lived on for the records, in parallel over all of them.
let private replayRecords
    (ctx: Context)
    (requirements: int)
    (keyFor: int -> int -> int[])
    (requestFor: int -> Month.Month -> LifeRequest)
    (candidateIndex: int)
    : Result<ReplayRecord list[], MonteCarloError> =
    let window = windowEndAt ctx ctx.candidates.[candidateIndex]
    let starts = ctx.replayStarts.[candidateIndex]
    let records: ReplayRecord option[][] = Array.init requirements (fun _ -> Array.zeroCreate starts.Length)
    let work (item: int) =
        let i = item / starts.Length
        let j = item % starts.Length
        records.[i].[j] <-
            retire ctx (keyFor i j) (requestFor i starts.[j])
            |> Option.map (fun outcome ->
                { startMonth = starts.[j]
                  windowEnd = window
                  passed = passes ctx.inputs.fundedRatioMinimum window outcome
                  outcome = outcome })
    runPhase ctx (Array.create (requirements * starts.Length) 1) work
    |> Result.map (fun () -> records |> Array.map (Array.map Option.get >> Array.toList))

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

let private livesOf (searched: Searched list) : int64 =
    searched |> List.sumBy (fun s -> s.searchedReplayLives + (s.searchedPoints |> Array.sumBy (fun p -> int64 p.livesSimulated)))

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
      scheduler = ConcurrentExclusiveSchedulerPair(TaskScheduler.Default, max 1 parallelism).ConcurrentScheduler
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

/// A candidate unit's searches under one correlation value: each search run at the candidate (the Total search only when
/// the candidate has locked funds), with the grid points it tested, ascending by amount.
type CandidateOutput =
    { candidateSet: RunSet
      candidateCorrelation: int
      candidateIndex: int
      scans: (SearchKind * PointResult[]) list }

/// A candidate's agreement: for each correlation value, the grid points it added to that value's searches (ascending by
/// amount; none where the two values already agreed).
type AgreementOutput =
    { agreementSet: RunSet
      agreementCandidate: int
      addedScans: (SearchKind * PointResult[]) list list }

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
    | AgreementDone of AgreementOutput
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

/// What the Run reads back of a stored unit: a candidate unit's grid points (once the candidate's agreement is stored,
/// with the points it added), a present-position unit's replay verdict,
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

/// The candidate the present position is tested at: the first of the month after the as-of date, when it is one.
let presentCandidate (inputs: FiTestInputs) : Month.Month option =
    presentIndexOf inputs |> Option.map (fun k -> List.item k inputs.candidates)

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
    | AgreementUnit(set, _)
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
    let variant = group.searchedVariants.[set.variantIndex]
    searchPhase ctx set.groupIndex group variant state.splits k c (firstCorrelationScans |> Option.defaultValue [])
    |> Result.map (fun searched ->
        { candidateSet = set
          candidateCorrelation = c
          candidateIndex = k
          scans = searched |> List.map (fun s -> s.searchedKind, s.searchedPoints) },
        livesOf searched)

let private agreementUnit
    (ctx: Context)
    (groups: ResidencyGroup[])
    (state: GroupState)
    (set: RunSet)
    (k: int)
    (scansByCorrelation: (SearchKind * PointResult[]) list list)
    : Result<AgreementOutput * int64, MonteCarloError> =
    let group = groups.[set.groupIndex]
    let variant = group.searchedVariants.[set.variantIndex]
    agreementPhase ctx set.groupIndex group variant state.splits.[k] k scansByCorrelation
    |> Result.map (fun agreed ->
        { agreementSet = set
          agreementCandidate = k
          addedScans = [ for c in 0 .. ctx.correlations.Length - 1 -> agreed |> List.map (fun a -> a.agreedKind, a.addedPoints.[c]) ] },
        agreed
        |> List.sumBy (fun a -> a.agreementReplayLives + (a.addedPoints |> Array.sumBy (Array.sumBy (fun p -> int64 p.livesSimulated)))))

// A correlation value's scans with the points the agreement added to them, ascending by amount.
let private withAdded (scans: (SearchKind * PointResult[]) list) (added: (SearchKind * PointResult[]) list) =
    scans |> List.map (fun (search, points) -> search, Array.append points (pointsOf search added) |> Array.sortBy _.amount)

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
    let keyFor (item: int) (n: int) =
        let search, _, fs = items.[item]
        [| set.groupIndex; phaseMeasurement; v; c; fs; n; k; searchIndex search |]
    let requestFor (item: int) (n: int) : LifeRequest =
        let search, amount, fs = items.[item]
        { scope = group |> retirementScope variant search ctx.correlations.[c]
          source = FromFutureSet futureSets.[fs]
          n = n
          candidate = ctx.candidates.[k]
          pair = pair search split amount
          stopAtWindowEnd = false }
    let replayKeyFor (i: int) (j: int) = [| set.groupIndex; phaseReplaysAtRequirement; v; k; searchIndex (fst reached.[i]); j |]
    let replayRequestFor (i: int) (start: Month.Month) : LifeRequest =
        let search, amount = reached.[i]
        { scope = group |> retirementScope variant search ctx.correlations.[0]
          source = Replay start
          n = split.medianLife
          candidate = ctx.candidates.[k]
          pair = pair search split amount
          stopAtWindowEnd = false }
    fullSets ctx items.Length (monthsLived ctx k) keyFor requestFor
    |> Result.bind (fun outcomes ->
        (if c = 0 then replayRecords ctx reached.Length replayKeyFor replayRequestFor k else Ok [||])
        |> Result.map (fun replayed -> outcomes |> Array.map TestShare.measure, replayed))
    |> Result.map (fun (measured, replayed) ->
        let measuredSearches =
            reached
            |> Array.mapi (fun i (search, amount) ->
                let at fs = measured.[i * futureSets.Length + fs]
                let test = at 1
                { measuredSearch = search
                  requirementAmount = amount
                  measuredUnder =
                    { measuredCorrelation = ctx.correlations.[c]
                      validation = at 0
                      test = test
                      testVerdict = TestShare.failing ctx.inputs.maxFailureRate ctx.inputs.minStressFreeShare test }
                  replaysAt = if c = 0 then Some replayed.[i] else None })
            |> Array.toList
        let requirements =
            if c = 0 then
                [ AvailableSearch; TotalSearch ]
                |> List.map (fun search ->
                    let byCorrelation = leastPassing (scannedSearch split search) |> List.map (withinCeiling ctx search)
                    search, combine byCorrelation, byCorrelation)
            else
                []
        let replayLives = replayed |> Array.sumBy (fun r -> int64 r.Length)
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
    let requestFor (fs: int) (n: int) : LifeRequest =
        { scope = group |> retirementScope Baseline AvailableSearch ctx.correlations.[c]
          source = FromFutureSet futureSets.[fs]
          n = n
          candidate = next
          pair = Unrescaled
          stopAtWindowEnd = false }
    let replayRequestFor (_: int) (start: Month.Month) : LifeRequest =
        { scope = group |> retirementScope Baseline AvailableSearch ctx.correlations.[0]
          source = Replay start
          n = state.splits.[k].medianLife
          candidate = next
          pair = Unrescaled
          stopAtWindowEnd = false }
    fullSets ctx futureSets.Length 1 (fun fs n -> [| groupIndex; phasePresentPosition; c; fs; n |]) requestFor
    |> Result.bind (fun measured ->
        // The replays run once, under the first correlation value; under another, the verdict reads whether they passed.
        (if firstCorrelationReplaysPassed.IsNone then
             replayRecords ctx 1 (fun _ j -> [| groupIndex; phasePresentReplays; j |]) replayRequestFor k |> Result.map Array.head
         else
             Ok [])
        |> Result.map (fun replays -> measured, replays))
    |> Result.map (fun (measured, replays) ->
        let replaysPass = firstCorrelationReplaysPassed |> Option.defaultWith (fun () -> replays |> List.forall _.passed)
        let verdict (outcomes: RetirementOutcome[]) =
            let measurement = TestShare.measure outcomes
            let passesCounts = PassRule.passesCounts ctx.thresholds measurement.bankrupt.count measurement.stressFree.count
            measurement, passesCounts && replaysPass
        let validation, validationPasses = verdict measured.[0]
        let test, testPasses = verdict measured.[1]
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
                    | AgreementUnit(set, k) ->
                        let byCorrelation = [ for c in 0 .. correlationCount - 1 -> scans.[(set, c, k)] ]
                        agreementUnit uctx groups state set k byCorrelation |> Result.map (fun (o, n) -> AgreementDone o, n)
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
                            | AgreementDone o ->
                                o.addedScans
                                |> List.iteri (fun c added ->
                                    let place = o.agreementSet, c, o.agreementCandidate
                                    scans.[place] <- withAdded scans.[place] added)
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
        match outputs.[CandidateUnit(set, c, k)], outputs.[AgreementUnit(set, k)] with
        | CandidateDone searched, AgreementDone agreed -> withAdded searched.scans (List.item c agreed.addedScans)
        | _ -> failwith "a candidate unit's output is a candidate's, and an agreement unit's an agreement's"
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
/// a unit's Lives run in parallel, their outcomes are read in ascending n, and every count, share and percentile is
/// reduced in index order, so results are identical whatever the parallelism and task order; a failing Run names the same Life whatever
/// they are.
let run (inputs: FiTestInputs) (runner: ILifeRunner) (parallelism: int) (taskOrder: TaskOrder) : Result<FiTestResult, MonteCarloError> =
    confirmEnoughLives inputs |> Result.bind (fun () -> runAtStatedLives inputs runner parallelism taskOrder)

/// What one candidate of the deciding set cost, timed on the Run's own units and threads.
type EstimateSample =
    { sampleCandidate: Month.Month
      // Whether every search there passed at its ceiling. When none did at any candidate tried, a Run whose candidates are
      // reachable takes longer than the sample shows.
      sampleReachable: bool
      sampleSearches: int
      // Over the sampled candidate's searches under both correlation values: the grid amounts tested, and the amounts
      // on those searches' grids.
      sampleAmountsTested: int
      sampleGridAmounts: int
      sampleProjectionLives: int64
      sampleProjectionSeconds: float
      sampleSearchLives: int64
      sampleSearchSeconds: float
      // The agreement of the two correlation values' searches; no Lives where they already agreed.
      sampleAgreementLives: int64
      sampleAgreementSeconds: float
      sampleMeasurementLives: int64
      sampleMeasurementSeconds: float }

/// Runs, as a Run does, the deciding set's Projection Lives, then one candidate's units under both correlation values: its
/// searches, their agreement and its measurement. The candidate is the middle one; where a search there is unreachable, which costs almost
/// nothing, it is the one halfway from there to the last, and so on to the last. Each part is timed apart by the caller's `time` (which runs the work it is
/// given and returns its seconds), on `parallelism` threads, so the seconds include what a unit's threads leave idle.
let estimateSample
    (inputs: FiTestInputs)
    (runner: ILifeRunner)
    (parallelism: int)
    (time: (unit -> unit) -> float)
    : Result<EstimateSample, MonteCarloError> =
    let timed (work: unit -> Result<'T, MonteCarloError>) : Result<'T * float, MonteCarloError> =
        let outcome = ref None
        let taken = time (fun () -> outcome.Value <- Some(work ()))
        outcome.Value.Value |> Result.map (fun value -> value, taken)
    confirmEnoughLives inputs
    |> Result.bind (fun () ->
        let ctx = context inputs runner parallelism LongestFirst
        let groups = groupsOf inputs |> List.toArray
        let deciding = { groupIndex = 0; variantIndex = 0 }
        timed (fun () -> projectionPhase ctx 0 groups.[0])
        |> Result.bind (fun (projections, projectionSeconds) ->
            let splits = ctx.candidates |> Array.map (fun candidate -> compute candidate projections.[projectionSlot 0 Validation])
            let state = { projections = projections; splits = splits }
            let searchBoth (k: int) () =
                candidateUnit ctx groups state deciding 0 k None
                |> Result.bind (fun (first, firstLives) ->
                    candidateUnit ctx groups state deciding 1 k (Some first.scans)
                    |> Result.map (fun (second, secondLives) -> [ first.scans; second.scans ], firstLives + secondLives))
            let measureBoth (k: int) scans =
                // The unit measures nothing at an unreachable Requirement.
                measurementUnit ctx groups state deciding 0 k scans
                |> Result.bind (fun (_, firstLives) ->
                    measurementUnit ctx groups state deciding 1 k scans
                    |> Result.map (fun (_, secondLives) -> firstLives + secondLives))
            let last = ctx.candidates.Length - 1
            let rec sampled (k: int) =
                timed (searchBoth k)
                |> Result.bind (fun ((scans, lives), taken) ->
                    let reachable = scans |> List.forall (List.forall (fun (_, points) -> (leastPassingOf points).IsSome))
                    if reachable || k >= last then Ok(k, reachable, scans, lives, taken) else sampled ((k + last + 1) / 2))
            sampled (ctx.candidates.Length / 2)
            |> Result.bind (fun (k, reachable, scans, searchLives, searchSeconds) ->
                timed (fun () -> agreementUnit ctx groups state deciding k scans)
                |> Result.bind (fun ((agreement, agreementLives), agreementSeconds) ->
                    let agreed = List.map2 withAdded scans agreement.addedScans
                    timed (fun () -> measureBoth k agreed)
                    |> Result.map (fun (measurementLives, measurementSeconds) ->
                        let gridAmounts = searches splits.[k] |> List.sumBy (fun search -> (amountsOf ctx splits.[k] search).Length)
                        { sampleCandidate = ctx.candidates.[k]
                          sampleReachable = reachable
                          sampleSearches = (searches splits.[k]).Length
                          sampleAmountsTested = agreed |> List.sumBy (List.sumBy (fun (_, points) -> points.Length))
                          sampleGridAmounts = ctx.correlations.Length * gridAmounts
                          sampleProjectionLives = int64 (projections.Length * inputs.lives)
                          sampleProjectionSeconds = projectionSeconds
                          sampleSearchLives = searchLives
                          sampleSearchSeconds = searchSeconds
                          sampleAgreementLives = agreementLives
                          sampleAgreementSeconds = agreementSeconds
                          sampleMeasurementLives = measurementLives
                          sampleMeasurementSeconds = measurementSeconds })))))

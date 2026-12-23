module Tests.Isolated.MonteCarlo.Threads

open System
open System.Collections.Concurrent
open System.Threading
open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.FiTest
open Ui.InterfaceBridge.BoundaryConverters
open Ui.InterfaceBridge.ReportWriters
open Tests.Isolated.MonteCarlo.FiTestStubs
open Tests.Isolated.MonteCarlo.MoneySearch
open Tests.Isolated.MonteCarlo.HouseholdConfiguration

module UnitKeys = Business.FinancialServices.MonteCarlo.UnitOrder

// The Lives at one tested amount simulated in parallel, with nothing observable depending on the number of threads.
// Named from the spec alone (names/f7-names.md).
//
// Every race is forced. A stand-in Life waits for the Lives that must run beside it or before it, never for a time, so a
// Run that did not run them hangs; the long timeout only turns that hang into a failure. These holds are used:
// - Life 1 of an amount waits until every other Life of the amount has been simulated. No verdict is possible without
//   Life 1, so the other threads take every Life, and those past the deciding one are certain to be simulated and
//   discarded. It needs a second thread on the amount, so on two threads the Run has one search (no locked funds).
// - Lives past the deciding one wait until it has been simulated.
// - A Life that will return an error waits until a higher-numbered one has.
// Every assertion goes through Check, so MC_PERTURB=n perturbs the n-th (names/f7-seen-to-fail.md).

let private timeout = TimeSpan.FromSeconds 120.0

/// Waits of one Run. When one times out every other gives up too, so a hang costs one timeout.
type private Waits() =
    let gaveUp = new CancellationTokenSource()
    member _.For(event: ManualResetEventSlim) : unit =
        try
            if not (event.Wait(timeout, gaveUp.Token)) then gaveUp.Cancel()
        with :? OperationCanceledException -> ()
    member _.TimedOut: bool = gaveUp.IsCancellationRequested

/// The thread pool supplies a Run's threads: enough of them at once, however few cores there are.
let private withThreads (threads: int) : int =
    let workers, ports = ThreadPool.GetMinThreads()
    if workers < 32 then ThreadPool.SetMinThreads(32, ports) |> ignore
    threads

/// A runner answering each Projection Life and Retirement Life with an outcome or an error; either may throw.
let private runnerOf
    (projection: ProjectionRequest -> Result<ProjectionRecord, MonteCarloError>)
    (retirement: LifeRequest -> Result<RetirementOutcome, MonteCarloError>)
    : ILifeRunner =
    { new ILifeRunner with
        member _.runProjection request = projection request
        member _.runRetirement request = retirement request }

/// Whether a Life is one of an amount's validation Lives in a search. The measurement runs the Requirement's again; those
/// are asked for second, so `firstAsked` tells them apart.
type private Scans() =
    let asked = ConcurrentDictionary<LifeRequest, bool>()
    member _.IsScan(request: LifeRequest) : bool =
        isFrom Validation request && request.pair <> Unrescaled && asked.TryAdd(request, true)

/// Holds Life 1 of every amount a search tests until the amount's other Lives have all been simulated, returned or
/// thrown.
type private LastLifeFirst(lives: int, inner: LifeRequest -> Result<RetirementOutcome, MonteCarloError>) =
    let scans = Scans()
    let waits = Waits()
    // By amount (a request without its number): how many of Lives 2 to N are done, and the event that they all are.
    let amounts = ConcurrentDictionary<LifeRequest, int ref * ManualResetEventSlim>()
    let mutable simulated = 0
    member _.TimedOut = waits.TimedOut
    /// The amounts whose Life 1 waited for all the others.
    member _.AmountsHeld = amounts.Count
    /// Every Retirement Life simulated, the discarded ones included.
    member _.Simulated = simulated
    member _.Retire(request: LifeRequest) : Result<RetirementOutcome, MonteCarloError> =
        Interlocked.Increment(&simulated) |> ignore
        if not (scans.IsScan request) then
            inner request
        else
            let finished, all = amounts.GetOrAdd({ request with n = 0 }, fun _ -> ref 0, new ManualResetEventSlim(false))
            if request.n = 1 then
                waits.For all
                inner request
            else
                try
                    inner request
                finally
                    if Interlocked.Increment(&finished.contents) = lives - 1 then all.Set()

/// Holds every Life past the one that decides its amount until the deciding Life has been simulated, so the discarded
/// Lives finish as the verdict is taken or after it, where LastLifeFirst's finish before it. The dwell only makes "after"
/// the likelier of the two; a Run is right in either.
type private PastTheDecider(decidedAt: LifeRequest -> int, inner: LifeRequest -> Result<RetirementOutcome, MonteCarloError>) =
    let scans = Scans()
    let waits = Waits()
    let decided = ConcurrentDictionary<LifeRequest, ManualResetEventSlim>()
    let mutable late = 0
    member _.TimedOut = waits.TimedOut
    /// The Lives held: all were discarded.
    member _.Late = late
    member _.Retire(request: LifeRequest) : Result<RetirementOutcome, MonteCarloError> =
        if not (scans.IsScan request) then
            inner request
        else
            let event = decided.GetOrAdd({ request with n = 0 }, fun _ -> new ManualResetEventSlim(false))
            let decider = decidedAt request
            if request.n > decider then
                Interlocked.Increment(&late) |> ignore
                waits.For event
                Thread.SpinWait 20000
            try
                inner request
            finally
                if request.n = decider then event.Set()

/// Every Projection Life holds 400 available of 400 countable: no locked funds, so one search.
let private oneSearch (inputs: FiTestInputs) (request: ProjectionRequest) = Ok(noLockedFunds inputs request)

let private runOf (inputs: FiTestInputs) (runner: ILifeRunner) (threads: int, order: TaskOrder) : Result<FiTestResult, MonteCarloError> =
    FiTest.run inputs runner (withThreads threads) order

let private orFailMc (r: Result<'T, MonteCarloError>) : 'T = r |> Result.defaultWith (fun e -> failwith $"the Run failed: {e}")

let private several = [ 2, LongestFirst; 8, LongestFirst; 8, Shuffled 11UL ]

// Outcomes scattered over n, amount, search, correlation value, Future set and Assumption Set: more than one Life in ten
// bankrupt below 200 under the first value and below 500 under the second, and fewer from there up; unsettled plans
// scattered apart from them.
let private scattered (r: LifeRequest) : RetirementOutcome =
    let amount = if r.pair = Unrescaled then 0.0 else testedAmount r
    let source =
        match r.source with
        | FromFutureSet Validation -> 3
        | FromFutureSet _ -> 5
        | Replay start -> Month.year start
    let first = r.scope.stockBondCorrelation < 0.0
    let place = int amount * 31 + source * 13 + r.scope.assumptionSet.Length * 7 + (if first then 1 else 2) + (if r.scope.searchKind = AvailableSearch then 0 else 5)
    // Below 100, mixed well enough that neighbouring Lives and amounts differ.
    let h = int ((uint64 (r.n * 1009 + place) * 11400714819323198485UL >>> 40) % 100UL)
    let outcome =
        if isReplay r then fine
        elif h < (if amount < (if first then 200.0 else 500.0) then 15 else 5) then bankruptAt (m 2050 1) (float (h % 7) + 0.5)
        elif h < 20 then stressed
        else fine
    { outcome with plans = 4; unsettledPlans = (if r.n % 7 = 3 then 1 + r.n % 2 else 0) }

/// The Run made on one thread; and, with each count of threads and order given, the Run, having simulated every Life of
/// every amount before Life 1 where `held`.
let private compareRuns (inputs: FiTestInputs) (projection: ProjectionRequest -> Result<ProjectionRecord, MonteCarloError>) (make: ILifeRunner -> int * TaskOrder -> 'T) =
    let alone = make (runnerOf projection (scattered >> Ok)) (1, LongestFirst)
    let others =
        [ (2, LongestFirst), false; (8, LongestFirst), true; (8, Shuffled 11UL), true ]
        |> List.map (fun ((threads, order), held) ->
            if held then
                let holds = LastLifeFirst(inputs.lives, scattered >> Ok)
                let made = make (runnerOf projection holds.Retire) (withThreads threads, order)
                made, Some holds
            else
                make (runnerOf projection (scattered >> Ok)) (withThreads threads, order), None)
    alone, others

// =============================================================================
// REQ-MC-13.9 - the same results on any number of threads

[<Fact>]
let ``REQ-MC-13.9 REQ-MC-6.4 on one thread, two threads, eight threads and in a shuffled order, the FI test's results are identical bit for bit, each tested amount's count of Lives, its Life-by-Life outcomes and each set's count of unsettled plans included`` () =
    let check = Check()
    // Two candidates, the first the present position's, two Assumption Sets, an alternate rules set, the spouse's income and
    // a replay: every kind of unit. On eight threads every amount simulates all 1,000 Lives, whichever decides it.
    let inputs =
        { inputs [ m 2027 1; m 2027 2 ] with
            assumptionSets = [ "A"; "Bee" ]
            alternateRulesVersions = [ "alt" ]
            spouseIncomeConfigured = true
            gridCeiling = 1000.0<usdToday>
            availableCeiling = 1000.0<usdToday>
            replayStartMonths = [ m 1966 1 ] }
    let projection (r: ProjectionRequest) =
        Ok(flatRecord inputs.candidates (float (r.n % 37) * 10.0 + 50.0) (float (r.n % 53) * 30.0 + 450.0) (1.0 + float (r.n % 5) * 0.01))
    let alone, others = compareRuns inputs projection (fun runner schedule -> runOf inputs runner schedule |> orFailMc)
    let pointsOf (r: FiTestResult) =
        [ for g in r.groups do
              for v in g.variantResults do
                  for c in v.candidateResults do
                      for s in [ c.availableSearch; c.totalSearch ] do
                          for x in s.searchesByCorrelation do
                              yield! x.points ]
    // The Run is not trivial: amounts fail and pass, decided at many different counts of Lives short of 1,000; each set has
    // unsettled plans; the two values' own amounts differ, so there is something to agree on.
    let points = pointsOf alone
    check.Equal("the verdicts seen", [ false; true ], points |> List.map _.passed |> List.distinct |> List.sort)
    check.True("few counts of Lives", (points |> List.map _.livesSimulated |> List.distinct |> List.length) > 10)
    check.True("every amount ran all 1,000 Lives", points |> List.exists (fun p -> p.livesSimulated < 1000))
    let decidingLeast = (mainGroup "A" alone |> baselineAt 0).availableSearch.searchesByCorrelation |> List.map _.result.leastPassing
    check.True($"the values found the same amount: {decidingLeast}", decidingLeast |> List.distinct |> List.length = 2)
    check.True("a set without unsettled plans", alone.unsettledPlans |> List.forall (fun u -> u.unsettledPlans > 0L))
    for result, holds in others do
        check.True("the amounts' Lives, counts or outcomes differ", (points = pointsOf result))
        check.Equal("the unsettled plans", alone.unsettledPlans, result.unsettledPlans)
        check.True("the results differ", LanguagePrimitives.GenericEqualityER alone result)
        match holds with
        | Some holds ->
            check.True("a Life 1 waited in vain for the amount's other Lives", not holds.TimedOut)
            check.True("no Life was discarded", int64 holds.Simulated > (alone.unsettledPlans |> List.sumBy _.lives))
        | None -> ()

[<Fact>]
let ``REQ-MC-13.9 REQ-MC-6.4 the report of the same Run made on one thread, two threads, eight threads and in a shuffled order is the same text, run id, times and thread count aside`` () =
    let check = Check()
    // The exemplar's configuration, cut to two candidates and two Assumption Sets, on stand-in Lives; each Run's units
    // turned into the results store's rows and those into its report, the header (run id, times) the same for all.
    let json =
        edited
            [ put "test.searchStart" "\"2030-07\""
              put "test.searchEnd" "\"2030-08\""
              put "test.candidateMonths" "[ 7, 8 ]"
              put "test.gridBands" """[ { "step": 100, "upTo": null } ]"""
              put "test.gridCeiling" "1000"
              put "test.assumptionSets" "[\"Vanguard\", \"J.P. Morgan\"]" ]
    let household = json |> read |> orFail
    let inputs =
        { (FiTest.inputsFrom household Report.rules [] ruleOf55Age (inventedHistory 1200) |> Result.defaultWith (fun e -> failwith $"{e}")) with
            spouseIncomeConfigured = false }
    let projection (r: ProjectionRequest) =
        Ok(flatRecord inputs.candidates (float (r.n % 37) * 10.0 + 50.0) (float (r.n % 53) * 30.0 + 450.0) (1.0 + float (r.n % 5) * 0.01))
    let reportOf (runner: ILifeRunner) (threads: int, order: TaskOrder) : string =
        let header = { Report.header () with householdConfig = json; modelVersion = ModelVersion.current }
        let rows = ResizeArray<MonteCarloResultsConverters.RunRows>()
        let journal =
            { new IUnitJournal with
                member _.Stored() = Ok Map.empty
                member _.Store unit =
                    rows.Add(MonteCarloResultsConverters.``convert [UnitResult] to [RunRows]`` header.runId inputs unit |> orFail)
                    Ok() }
        FiTest.runUnits inputs runner threads order (fun () -> 0.0) id journal |> orFailMc |> ignore
        let all (part: MonteCarloResultsConverters.RunRows -> 'T list) = rows |> Seq.collect part |> Seq.toList
        let scopes = MonteCarloResultsConverters.``convert [FiTestInputs] to [RunScope list]`` header.runId inputs
        let points = all _.gridPoints
        let stored: Business.FinancialServices.MonteCarloResults.StoredRun.StoredRun =
            { run = header
              scopes = scopes
              projectionLives = all _.projectionLives
              projectedSplits = all _.projectedSplits
              requirements = all _.requirements
              requirementMeasures = all _.requirementMeasures
              replayResults = all _.replayResults
              retirementLives = all _.retirementLives
              presentPositions = all _.presentPositions
              positionChecks = all _.positionChecks
              householdPath = all _.householdPath
              unsettledPlans = all _.unsettledPlans }
        { Report.reportOf stored with
            household = household
            failingAbovePassing = points |> MonteCarloResultsConverters.``convert [GridPoint list] to [FailingAbovePassing list]`` scopes |> orFail
            wrongWaySteps = points |> MonteCarloResultsConverters.``convert [GridPoint list] to [WrongWayStepAt list]`` scopes |> orFail
            perLifeOutcomes = MonteCarloResultsConverters.perLifeOutcomesHeld points }
        |> MonteCarloReportWriter.write
    let alone, others = compareRuns inputs projection reportOf
    // A report with a Requirement and its measured shares, and with the unsettled plans' counts.
    let measured = Report.measurementRows "Vanguard (deciding)" "Jul 2030" alone
    check.Int(8, measured.Length)
    check.True("the report counts no unsettled plan", (Report.textOf alone).Contains "nsettled")
    for report, holds in others do
        check.True("the reports differ", (alone = report))
        holds |> Option.iter (fun holds -> check.True("a Life 1 waited in vain", not holds.TimedOut))

[<Fact>]
let ``REQ-MC-13.9 on any number of threads the Lives counted at a tested amount are exactly Lives 1 to the one that, taking them in ascending n, settles its verdict, though later Lives finish first`` () =
    let check = Check()
    // One search, five amounts, no confirmation: 40 passes, 10 and 20 fail, 30 passes. Below 30 every fifth Life is bankrupt:
    // of 1,000 at most 100 may be, so the 101st, Life 505, settles it. From 30 up none is: after Life 900 the 100 left
    // cannot fail it.
    let inputs = { onGrid 10.0 5 0 with lives = 1000 }
    let outcome (r: LifeRequest) = if r.pair <> Unrescaled && testedAmount r < 30.0 && r.n % 5 = 0 then bankrupt else fine
    let bits (count: int) (holds: int -> bool) = Some(LifeBits.ofArray (Array.init count (fun i -> holds (i + 1))))
    let expected =
        [ for amount in [ 10.0; 20.0; 30.0; 40.0 ] ->
              let fails = amount < 30.0
              let counted = if fails then 505 else 900
              let isBankrupt n = fails && n % 5 = 0
              { amount = amount * 1.0<usdToday>
                passed = not fails
                failedOnReplay = false
                livesSimulated = counted
                bankruptCount = (if fails then 101 else 0)
                stressFreeCount = (if fails then 404 else 900)
                bankruptLives = bits counted isBankrupt
                stressFreeLives = bits counted (isBankrupt >> not) } ]
    let pointsOf (result: FiTestResult) =
        (mainGroup "A" result |> baselineAt 0).availableSearch.searchesByCorrelation |> List.map (fun s -> Array.toList s.points)
    let alone = runOf inputs (runnerOf (oneSearch inputs) (outcome >> Ok)) (1, LongestFirst) |> orFailMc
    check.Equal("on one thread", [ expected; expected ], pointsOf alone)
    for threads, order in several do
        // Life 1 is the last of each amount's 1,000 Lives to finish.
        let holds = LastLifeFirst(1000, outcome >> Ok)
        let result = runOf inputs (runnerOf (oneSearch inputs) holds.Retire) (threads, order) |> orFailMc
        check.True($"on {threads} threads a Life 1 waited in vain for the later ones", not holds.TimedOut)
        // Four amounts under each value, in the main search, scheduled Social Security and parameter uncertainty.
        check.Int(24, holds.AmountsHeld)
        check.Equal($"on {threads} threads", [ expected; expected ], pointsOf result)

[<Fact>]
let ``REQ-MC-13.9 REQ-MC-9.2 the count of unsettled plans is exactly that of the Lives up to and including the one that decides each amount, where Lives simulated past it have unsettled plans too`` () =
    let check = Check()
    // The amounts of the test above: Lives 1 to 505 decide each of two amounts and 1 to 900 each of two more. Every Life makes
    // 4 plans, and Lives 3, 13, 23, ... leave 2 of them unsettled: 51 of the first 505 (3 to 503) and 90 of the first 900.
    // A candidate unit: 2 x 505 + 2 x 900 = 2,810 Lives, 2 x 51 + 2 x 90 = 282 with an unsettled plan.
    // The Run, over 3 variants of 2 values: 3 x (2 x 2,810 + 4 x 1,000 measured) = 28,860 Lives, 3 x (2 x 282 + 4 x 100) =
    // 2,892 with one; the chart's 1,000 Lives, 100; and the three percentile Lives, 100, 500 and 900, none:
    // 29,863 Lives, 2,992 with one.
    let inputs = { onGrid 10.0 5 0 with lives = 1000 }
    let outcome (r: LifeRequest) =
        { (if r.pair <> Unrescaled && testedAmount r < 30.0 && r.n % 5 = 0 then bankrupt else fine) with
            plans = 4
            unsettledPlans = (if r.n % 10 = 3 then 2 else 0) }
    // The same, every Life past the deciding one with an unsettled plan.
    let allUnsettled (r: LifeRequest) =
        let isPast = isFrom Validation r && r.pair <> Unrescaled && testedAmount r <> 30.0 && r.n > (if testedAmount r < 30.0 then 505 else 900)
        Ok(if isPast then { outcome r with unsettledPlans = 2 } else outcome r)
    // Life n holds n: the percentile Lives are 100, 500 and 900. All available, so one search.
    let projection (r: ProjectionRequest) = Ok(flatRecord inputs.candidates (float r.n) (float r.n) 1.0)
    let counts (lives: int64) (withOne: int64) =
        [ { unsettledSet = "A"; lives = lives; livesWithUnsettledPlan = withOne; plans = 4L * lives; unsettledPlans = 2L * withOne } ]
    let checkOn (threads: int, order: TaskOrder) (retire: LifeRequest -> Result<RetirementOutcome, MonteCarloError>) =
        let units = ResizeArray<UnitResult>()
        let journal =
            { new IUnitJournal with
                member _.Stored() = Ok Map.empty
                member _.Store unit =
                    units.Add unit
                    Ok() }
        FiTest.runUnits inputs (runnerOf projection retire) (withThreads threads) order (fun () -> 0.0) id journal |> orFailMc |> ignore
        let candidates = units |> Seq.filter (fun u -> UnitKeys.kindOf u.unitKey = UnitKeys.CandidateKind) |> Seq.map _.unitTallies |> Seq.toList
        check.Equal($"each candidate unit's counts on {threads} threads", List.replicate 6 (counts 2810L 282L), candidates)
        let run = units |> Seq.pick (fun u -> match u.output with FinalDone o -> Some o.finalUnsettled | _ -> None)
        check.Equal($"the Run's counts on {threads} threads", counts 29863L 2992L, run)
    checkOn (1, LongestFirst) (outcome >> Ok)
    for schedule in several do
        let holds = LastLifeFirst(1000, outcome >> Ok)
        checkOn schedule holds.Retire
        check.True("a Life 1 waited in vain for the later ones", not holds.TimedOut)
        // Of the 6 x 4 amounts' 24,000 Lives 6 x 2,810 are counted; the others were simulated all the same.
        check.Int(29863 + 24000 - 6 * 2810, holds.Simulated)
        // And where the Lives past the deciding one finish as it decides, or after.
        let past = PastTheDecider((fun r -> if testedAmount r < 30.0 then 505 else 900), allUnsettled)
        checkOn schedule past.Retire
        check.True("a discarded Life waited in vain for the deciding one", not past.TimedOut)

// =============================================================================
// REQ-MC-13.9 - errors

[<Fact>]
let ``REQ-MC-13.9 a Life past the one that decides its amount that was simulated and returned an error or threw does not fail the Run, and the Run's results are those of the same Run without the error`` () =
    let check = Check()
    // The amounts of the tests above. At 10 and 20, which Life 505 decides, Life 506 returns an error, Life 507 throws and
    // Life 1,000 returns an error; at 40, which Life 900 decides, Lives 901 and 950. None of these amounts is the
    // Requirement, 30, so no measurement runs their Lives.
    let inputs = { onGrid 10.0 5 0 with lives = 1000 }
    let outcome (r: LifeRequest) = if r.pair <> Unrescaled && testedAmount r < 30.0 && r.n % 5 = 0 then bankrupt else fine
    let without = runOf inputs (runnerOf (oneSearch inputs) (outcome >> Ok)) (1, LongestFirst) |> orFailMc
    for schedule in several do
        let errors = ref 0
        let retire (r: LifeRequest) =
            let failing =
                isFrom Validation r
                && r.pair <> Unrescaled
                && (if testedAmount r < 30.0 then List.contains r.n [ 506; 507; 1000 ] else testedAmount r = 40.0 && List.contains r.n [ 901; 950 ])
            if not failing then
                Ok(outcome r)
            else
                Interlocked.Increment(&errors.contents) |> ignore
                if r.n = 507 || r.n = 950 then raise (InvalidOperationException $"Life {r.n} throws")
                Error(RulesRowNotFound $"Life {r.n}")
        // The discarded Lives finish before the verdict, then as it is taken or after.
        let before = LastLifeFirst(1000, retire)
        let after = PastTheDecider((fun r -> if testedAmount r < 30.0 then 505 else 900), retire)
        for retire in [ before.Retire; after.Retire ] do
            match runOf inputs (runnerOf (oneSearch inputs) retire) schedule with
            | Error e -> check.True($"on {schedule} a discarded Life failed the Run: {e}", false)
            | Ok result -> check.True($"on {schedule} the results differ", LanguagePrimitives.GenericEqualityER without result)
            // In each of 3 variants under each of 2 values: three at 10, three at 20 and two at 40. (With the second hold only
            // those taken before the verdict are simulated.)
            if after.Late = 0 then check.Int(48, errors.Value)
        check.True("a Life waited in vain", not before.TimedOut && not after.TimedOut)

/// The error each Run names, on one thread, two, eight and in shuffled orders. The Lives `failing` names (by a label)
/// return errors, the one labelled `lowest` only once another has, but on one thread, where nothing else could run.
let private namesOf
    (inputs: FiTestInputs)
    (projection: ProjectionRequest -> ProjectionRecord)
    (failingProjection: ProjectionRequest -> string option)
    (outcome: LifeRequest -> RetirementOutcome)
    (failing: LifeRequest -> string option)
    (lowest: string)
    : string list * bool =
    let runs =
        (1, LongestFirst) :: (1, Shuffled 11UL) :: several @ [ 8, Shuffled 29UL ]
        |> List.map (fun (threads, order) ->
            let waits = Waits()
            let another = new ManualResetEventSlim(false)
            let answer (label: string option) (value: unit -> 'T) : Result<'T, MonteCarloError> =
                match label with
                | None -> Ok(value ())
                | Some label ->
                    if label <> lowest then another.Set()
                    elif threads > 1 then waits.For another
                    Error(RulesRowNotFound label)
            let runner =
                runnerOf (fun r -> answer (failingProjection r) (fun () -> projection r)) (fun r -> answer (failing r) (fun () -> outcome r))
            let named =
                match runOf inputs runner (threads, order) with
                | Error(RulesRowNotFound label) -> label
                | Error e -> $"another error: {e}"
                | Ok _ -> "no failure"
            named, waits.TimedOut)
    List.map fst runs, runs |> List.exists snd

[<Fact>]
let ``REQ-MC-13.9 where several Lives at one amount return errors, at least one before its verdict is settled and at least one after, the Run names the lowest-numbered of them on one thread, two threads, eight threads and in a shuffled order, though a higher-numbered one errors first`` () =
    let check = Check()
    // Seventeen amounts passing from 40, one search. At 70, the second amount, which Life 900 would decide, Lives 5, 9 and 700
    // return errors and so do Lives 901 and 1,000. Life 5 returns its error only once a higher one has.
    let inputs = { onGrid 10.0 17 2 with lives = 1000 }
    let failing (r: LifeRequest) =
        if isFrom Validation r && r.pair <> Unrescaled && r.scope.stockBondCorrelation = inputs.firstCorrelation && testedAmount r = 70.0 && List.contains r.n [ 5; 9; 700; 901; 1000 ] then
            Some $"Life {r.n}"
        else
            None
    let named, timedOut = namesOf inputs (noLockedFunds inputs) (fun _ -> None) (passesFrom 40.0) failing "Life 5"
    check.Equal("the Life each Run names", List.replicate 6 "Life 5", named)
    check.True("Life 5 waited in vain for a higher one", not timedOut)

[<Fact>]
let ``REQ-MC-13.9 REQ-MC-12.4 where Lives return errors at an amount only the agreement tests, in both of a candidate's searches, the Run names, on two threads, eight threads and in a shuffled order, the Life one thread names: the lowest-numbered failing Life of the Available search`` () =
    let check = Check()
    // Agreement.fs's scenario: eighteen amounts, one value passing from 40 and the other from 100, so only the agreement
    // tests 100 under the first of them. There Lives 4 and 9 of the Available search return errors, and Life 2 of the Total
    // search, which is lower but comes after. Life 4 of the Available search returns its error only once another has.
    let inputs = { onGrid 10.0 18 2 with lives = 1000 }
    for low in bothValues do
        let failing (r: LifeRequest) =
            let here = isFrom Validation r && r.pair <> Unrescaled && r.scope.stockBondCorrelation = low && testedAmount r = 100.0
            match r.scope.searchKind, r.n with
            | AvailableSearch, (4 | 9)
            | TotalSearch, 2 when here -> Some $"{r.scope.searchKind} {r.n}"
            | _ -> None
        let outcome (r: LifeRequest) = passesFrom (if r.scope.stockBondCorrelation = low then 40.0 else 100.0) r
        let named, timedOut = namesOf inputs (defaultProjection inputs.candidates) (fun _ -> None) outcome failing "AvailableSearch 4"
        check.Equal($"the Life each Run names, {low} testing 100", List.replicate 6 "AvailableSearch 4", named)
        check.True("Life 4 waited in vain for another", not timedOut)

[<Fact>]
let ``REQ-MC-13.9 where several Lives of one measurement return errors, the Run names the same Life on two threads, eight threads and in a shuffled order as on one thread`` () =
    let check = Check()
    // A measurement's test Lives, with one search. Under the first value Lives 5, 9, 700 and 1,000 return errors; Life 5 only
    // once a higher one has.
    let inputs = { onGrid 10.0 17 2 with lives = 1000 }
    let failing (r: LifeRequest) =
        if isFrom Test r && r.pair <> Unrescaled && r.scope.stockBondCorrelation = inputs.firstCorrelation && List.contains r.n [ 5; 9; 700; 1000 ] then
            Some $"Life {r.n}"
        else
            None
    let named, timedOut = namesOf inputs (noLockedFunds inputs) (fun _ -> None) (passesFrom 40.0) failing "Life 5"
    check.Equal("the Life each Run names", List.replicate 6 "Life 5", named)
    check.True("Life 5 waited in vain for a higher one", not timedOut)
    // Both searches measured in the one unit: Life 9 of the Available search and Life 5 of the Total. Whichever one thread
    // names, every Run does. The one named waits for the other.
    let failingInBoth (r: LifeRequest) =
        if isFrom Test r && r.pair <> Unrescaled && r.scope.stockBondCorrelation = inputs.firstCorrelation && r.n = (if r.scope.searchKind = AvailableSearch then 9 else 5) then
            Some $"{r.scope.searchKind} {r.n}"
        else
            None
    let labels = [ "AvailableSearch 9"; "TotalSearch 5" ]
    let onOne, _ = namesOf inputs (defaultProjection inputs.candidates) (fun _ -> None) (passesFrom 40.0) failingInBoth "none"
    check.True($"on one thread no failing Life is named: {onOne.Head}", List.contains onOne.Head labels)
    let namedInBoth, timedOutInBoth = namesOf inputs (defaultProjection inputs.candidates) (fun _ -> None) (passesFrom 40.0) failingInBoth onOne.Head
    check.Equal("the Life each Run names, of two searches'", List.replicate 6 onOne.Head, namedInBoth)
    check.True("the Life named waited in vain for the other", not timedOutInBoth)

[<Fact>]
let ``REQ-MC-13.9 where several Projection Lives return errors, the Run names the same Life on two threads, eight threads and in a shuffled order as on one thread`` () =
    let check = Check()
    // Validation Projection Lives 5, 9, 700 and 1,000 under the first value return errors, and test Life 2 under it and
    // validation Life 1 under the second, which one thread comes to later. Life 5 returns its error only once another has.
    let inputs = { onGrid 10.0 17 2 with lives = 1000 }
    let failing (r: ProjectionRequest) =
        let first = r.scope.stockBondCorrelation = inputs.firstCorrelation
        match r.futureSet, r.n with
        | Validation, (5 | 9 | 700 | 1000) when first -> Some $"Life {r.n}"
        | Test, 2 when first -> Some "test Life 2"
        | Validation, 1 when not first -> Some "second value's Life 1"
        | _ -> None
    let named, timedOut = namesOf inputs (defaultProjection inputs.candidates) failing (passesFrom 40.0) (fun _ -> None) "Life 5"
    check.Equal("the Life each Run names", List.replicate 6 "Life 5", named)
    check.True("Life 5 waited in vain for another", not timedOut)

// =============================================================================
// REQ-MC-13.9 - the threads kept busy. No timing: each stubbed Life waits until as many Lives as there are threads have started

/// Lives in blocks of eight, each waiting until all eight of its block have started: Lives 1 to 8, and Lives 801 to 808
/// far into the amount. The Lives that waited and went on, and whether any waited in vain.
type private Rendezvous() =
    let waits = Waits()
    let started = ConcurrentDictionary<int, int ref * ManualResetEventSlim>()
    let mutable met = 0
    member _.Met = met
    member _.TimedOut = waits.TimedOut
    member _.Join(n: int) : unit =
        let block = (n - 1) / 8
        if block = 0 || block = 100 then
            let count, all = started.GetOrAdd(block, fun _ -> ref 0, new ManualResetEventSlim(false))
            if Interlocked.Increment(&count.contents) = 8 then all.Set()
            waits.For all
            if not waits.TimedOut then Interlocked.Increment(&met) |> ignore

/// Runs on eight threads with the Lives chosen meeting in blocks of eight, and checks that both blocks met.
let private checkRendezvous
    (check: Check)
    (inputs: FiTestInputs)
    (projection: ProjectionRequest -> ProjectionRecord)
    (meetsProjection: ProjectionRequest -> bool)
    (outcome: LifeRequest -> RetirementOutcome)
    (meets: LifeRequest -> bool)
    : unit =
    let rendezvous = Rendezvous()
    let runner =
        runnerOf
            (fun r ->
                if meetsProjection r then rendezvous.Join r.n
                Ok(projection r))
            (fun r ->
                if meets r then rendezvous.Join r.n
                Ok(outcome r))
    let result = runOf inputs runner (8, LongestFirst)
    check.True("fewer than eight Lives were in progress at once", not rendezvous.TimedOut)
    check.Int(16, rendezvous.Met)
    check.True($"the Run failed: {result}", Result.isOk result)

/// The deciding set's own search, not a sensitivity's.
let private inMainSearch (scope: Scope) = scope.variant = Baseline && scope.assumptionSet = "A"

[<Fact>]
let ``REQ-MC-13.9 with eight threads configured and one search running, eight Lives at one tested amount are in progress at once: Lives that each wait for eight to have started all finish`` () =
    // The ceiling, 160, the first amount the one search tests, passes and so runs 900 Lives. (It is not the Requirement, 40.)
    let inputs = { onGrid 10.0 17 2 with lives = 1000 }
    checkRendezvous (Check()) inputs (noLockedFunds inputs) (fun _ -> false) (passesFrom 40.0) (fun r ->
        inMainSearch r.scope && isFrom Validation r && r.pair <> Unrescaled && r.scope.stockBondCorrelation = inputs.firstCorrelation && testedAmount r = 160.0)

[<Fact>]
let ``REQ-MC-13.9 with eight threads configured, eight Lives at an amount the agreement tests are in progress at once: Lives that each wait for eight to have started all finish`` () =
    // One value finds 40 and the other 100. Under the first of them only the agreement tests 100, passing after 900 Lives; the
    // measurement's Lives there are second askings.
    let inputs = { onGrid 10.0 18 2 with lives = 1000 }
    let scans = Scans()
    let outcome (r: LifeRequest) = passesFrom (if r.scope.stockBondCorrelation = inputs.firstCorrelation then 40.0 else 100.0) r
    checkRendezvous (Check()) inputs (noLockedFunds inputs) (fun _ -> false) outcome (fun r ->
        inMainSearch r.scope && r.pair <> Unrescaled && r.scope.stockBondCorrelation = inputs.firstCorrelation && testedAmount r = 100.0 && scans.IsScan r)

[<Fact>]
let ``REQ-MC-13.9 with eight threads configured, eight Lives of one measurement are in progress at once: Lives that each wait for eight to have started all finish`` () =
    // The measurement's test Lives at the Requirement, 40, under the second value (the chart's are the first's).
    let inputs = { onGrid 10.0 17 2 with lives = 1000 }
    checkRendezvous (Check()) inputs (noLockedFunds inputs) (fun _ -> false) (passesFrom 40.0) (fun r ->
        inMainSearch r.scope && isFrom Test r && r.pair <> Unrescaled && r.scope.stockBondCorrelation = inputs.secondCorrelation)

[<Fact>]
let ``REQ-MC-13.9 with eight threads configured, eight Projection Lives are in progress at once: Lives that each wait for eight to have started all finish`` () =
    // The deciding set's validation Projection Lives under the first value.
    let inputs = { onGrid 10.0 17 2 with lives = 1000 }
    checkRendezvous
        (Check())
        inputs
        (noLockedFunds inputs)
        (fun r -> inMainSearch r.scope && r.futureSet = Validation && r.scope.stockBondCorrelation = inputs.firstCorrelation)
        (passesFrom 40.0)
        (fun _ -> false)

[<Fact>]
let ``REQ-MC-13.9 never more Lives are in progress at once than the configured threads, in a candidate's two searches together, its agreement, a measurement or the Projection Lives`` () =
    let check = Check()
    // Two searches, one value finding 40 and the other 100, so both searches' agreements test 100 under the first. In each
    // phase (the Projection Lives, the searches, the agreement, the measurement) the first Lives, as many as there are
    // threads, wait until all of them have started: the most in progress at once is then at least the threads. Every Life
    // then dwells a moment, so that a Run allowing more would show more.
    let inputs = { onGrid 10.0 18 2 with lives = 1000 }
    for threads in [ 1; 2; 3; 8 ] do
        let waits = Waits()
        let scans = Scans()
        let mutable inProgress = 0
        let most = Array.zeroCreate<int> 4
        let arrived = Array.zeroCreate<int> 4
        let gates = Array.init 4 (fun _ -> new ManualResetEventSlim(false))
        let during (phase: int) (value: 'T) : Result<'T, MonteCarloError> =
            let now = Interlocked.Increment(&inProgress)
            let rec raiseTo () =
                let seen = Volatile.Read(&most[phase])
                if now > seen && Interlocked.CompareExchange(&most[phase], now, seen) <> seen then raiseTo ()
            raiseTo ()
            let place = Interlocked.Increment(&arrived[phase])
            if place = threads then gates[phase].Set()
            if place <= threads then waits.For gates[phase]
            Thread.SpinWait 200
            Interlocked.Decrement(&inProgress) |> ignore
            Ok value
        let runner =
            runnerOf
                (fun r -> during 0 (defaultProjection inputs.candidates r))
                (fun r ->
                    let isFirstValue = r.scope.stockBondCorrelation = inputs.firstCorrelation
                    let phase =
                        if not (scans.IsScan r) then 3
                        elif isFirstValue && testedAmount r = 100.0 then 2
                        else 1
                    during phase (passesFrom (if isFirstValue then 40.0 else 100.0) r))
        let result = runOf inputs runner (threads, LongestFirst)
        check.True($"on {threads} threads the Run failed: {result}", Result.isOk result)
        check.True($"on {threads} threads the first Lives of a phase waited in vain", not waits.TimedOut)
        check.Equal(
            $"the most Lives in progress at once on {threads} threads: Projection Lives, searches, agreement, measurement",
            List.replicate 4 threads,
            List.ofArray most)

module Tests.Isolated.MonteCarlo.Determinism

// Lives are independent (REQ-MC-6.4) and a recorded Run's inputs reproduce its results (REQ-MC-13.4), on the real Run
// orchestration (FiTest.runAtStatedLives, the seam below the N >= 1,000 check) and the real Life runner
// (LifeRunner.create), at a small number of Lives. The inputs are prepared by the Run's own route
// (MonteCarloRoutes.prepareOn) from the exemplar household, cut down so a Run takes well under a second: one Assumption
// Set, one candidate (2027-03), the Horizon at 52 (the primary Person, born 1975-06-14, is 52 in June 2027), a grid of
// 0 and $2,000,000, one replay start month, and 12 Lives in each Future set. Nothing here computes an expected value:
// every assertion compares one Run's results with another's, and each claim is "identical", value for value.
//
// Concurrency is forced, not hoped for: the ForcedOverlap runner holds the first four Projection Lives until all four
// are inside the runner at once, so a parallel Run really does simulate Lives side by side every time.

open System
open System.Collections.Concurrent
open System.Threading
open NodaTime
open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.SharedContracts
open Ui.InterfaceBridge.InterfaceContracts.MonteCarloHouseholdContracts
open Ui.InterfaceBridge.Routes
open Tests.Isolated.MonteCarlo.HouseholdConfiguration

module Exemplar = Tests.Helpers.MonteCarloExemplar

let private orFail (r: Result<'T, App.Utility.IAppError.IAppError>) : 'T = r |> Result.defaultWith (fun e -> failwith (e.ToMessage()))

let private orFailMc (r: Result<'T, MonteCarloError>) : 'T = r |> Result.defaultWith (fun e -> failwith $"{e}")

let private smallLives = 12

/// The exemplar cut down to a Run of seconds' work (see the header comment). Lives stay 1,000 in the file, as the Run's
/// check requires; the test sets 12 on the prepared inputs.
let private householdJson =
    edited
        [ put "horizonAge" "52"
          put "test.searchStart" "\"2027-03\""
          put "test.searchEnd" "\"2027-03\""
          put "test.assumptionSets" "[\"Vanguard\"]"
          put "test.gridBands" """[ { "step": 2000000, "upTo": null } ]"""
          put "test.gridCeiling" "2000000"
          put "test.replays" """{"startMonths":["1973-01"],"minimumWindowYears":1}""" ]

// The exemplar's Start State is built in memory, not read through SonOfLeo's routes, so the route replies stored in a
// header are empty lists; prepareOn is given the Start State itself.
let private noRouteReplies: StartStateRouteJson =
    { asOf = Exemplar.asOf
      personList = "[]"
      holdingFetchAsOf = "[]"
      investmentAccountList = "[]"
      accountFetchAll = "[]"
      accountFetchBalances = "[]"
      propertyList = "[]" }

let private sources () : MonteCarloRoutes.RunSources =
    let embedded = MonteCarloRoutes.embeddedTexts () |> orFail
    { startState = noRouteReplies
      householdJson = householdJson
      rulesJson = embedded.embeddedRulesJson
      alternateRules = []
      assumptionSetsJson = embedded.embeddedAssumptionSetsJson
      marketHistoryVersionJson = embedded.embeddedMarketHistoryVersionJson
      marketHistoryCsv = embedded.embeddedMarketHistoryCsv }

let private prepareFrom (s: MonteCarloRoutes.RunSources) : MonteCarloRoutes.PreparedRun =
    MonteCarloRoutes.prepareOn (exemplarStartState ()) s |> orFail

let private prepared = lazy (prepareFrom (sources ()))

let private smallInputs (p: MonteCarloRoutes.PreparedRun) : FiTest.FiTestInputs = { p.fiTestInputs with lives = smallLives }

/// A fresh real Life runner on the prepared inputs: no Life of another Run can be in its store.
let private freshRunner (p: MonteCarloRoutes.PreparedRun) : ILifeRunner = LifeRunner.create p.runnerInputs :> ILifeRunner

/// Holds the first four Projection Lives inside the runner until all four have arrived, so they run side by side.
/// Parallel.ForEach's workers come from the thread pool, which adds threads until four are there, so the hold always
/// ends.
type private ForcedOverlap(inner: ILifeRunner) =
    let overlap = 4
    let barrier = new Barrier(overlap)
    let mutable arrived = 0

    interface ILifeRunner with
        member _.runProjection request =
            if Interlocked.Increment(&arrived) <= overlap then barrier.SignalAndWait()
            inner.runProjection request

        member _.runRetirement request = inner.runRetirement request

/// Records every Life the Run asks for, in the order asked, with what it returned.
type private Recording(inner: ILifeRunner) =
    let projections = ConcurrentQueue<ProjectionRequest * Result<ProjectionRecord, MonteCarloError>>()
    let retirements = ConcurrentQueue<LifeRequest * Result<RetirementOutcome, MonteCarloError>>()
    member _.Projections = List.ofSeq projections
    member _.Retirements = List.ofSeq retirements

    interface ILifeRunner with
        member _.runProjection request =
            let outcome = inner.runProjection request
            projections.Enqueue((request, outcome))
            outcome

        member _.runRetirement request =
            let outcome = inner.runRetirement request
            retirements.Enqueue((request, outcome))
            outcome

/// Answers each Life from outcomes already simulated elsewhere; a Life it was not given fails the Run.
type private Replaying
    (projections: Map<ProjectionRequest, Result<ProjectionRecord, MonteCarloError>>,
     retirements: Map<LifeRequest, Result<RetirementOutcome, MonteCarloError>>) =
    interface ILifeRunner with
        member _.runProjection request =
            match projections |> Map.tryFind request with
            | Some outcome -> outcome
            | None -> Error(LifeFailedUnexpectedly("a Projection Life the reversed simulation never ran", $"{request}"))

        member _.runRetirement request =
            match retirements |> Map.tryFind request with
            | Some outcome -> outcome
            | None -> Error(LifeFailedUnexpectedly("a Retirement Life the reversed simulation never ran", $"{request}"))

let private runWith (p: MonteCarloRoutes.PreparedRun) (runner: ILifeRunner) (parallelism: int) (order: FiTest.TaskOrder) =
    FiTest.runAtStatedLives (smallInputs p) runner parallelism order |> orFailMc

/// Two Runs' results, value for value: F#'s structural equality on the whole result (every group, scope,
/// Projection Life record, curve point, path, chart and percentile Life); the parts are compared first so a failure
/// says where the Runs part.
/// Structural equality, NaN equal to NaN (the equivalence F# records use in Equals), and arrays compared element by
/// element.
let private same (a: 'T) (b: 'T) = LanguagePrimitives.GenericEqualityER a b

let private assertIdentical (expected: FiTest.FiTestResult) (actual: FiTest.FiTestResult) =
    Assert.Equal(expected.livesSimulated, actual.livesSimulated)
    Assert.True(same (expected.curve) (actual.curve), "the Requirement curves differ")
    Assert.True(same (expected.groups |> List.map _.projections) (actual.groups |> List.map _.projections), "the Projection Lives' records differ")
    Assert.True(same (expected.groups) (actual.groups), "the residency groups' results differ")
    Assert.True(same (expected.householdPath) (actual.householdPath), "the household's path differs")
    Assert.True(same (expected.chartLives) (actual.chartLives), "the chart's Lives differ")
    Assert.True(same (expected.approximation) (actual.approximation), "the percentile Lives differ")
    Assert.True(same (expected) (actual), "the Runs' results differ")

// The Run's Lives must be more than the four held together, or the hold would never end.
let private assertEnoughLivesToOverlap (r: FiTest.FiTestResult) = Assert.True(r.livesSimulated > 4L, $"{r.livesSimulated} Lives")

// Lives are independent

[<Fact>]
let ``REQ-MC-6.4 a Run's results are identical, value for value, whether its Lives are simulated on one thread or on four`` () =
    let p = prepared.Value
    let oneThread = runWith p (freshRunner p) 1 FiTest.LongestFirst
    assertEnoughLivesToOverlap oneThread
    let fourThreads = runWith p (ForcedOverlap(freshRunner p)) 4 FiTest.LongestFirst
    assertIdentical oneThread fourThreads

[<Fact>]
let ``REQ-MC-6.4 a Run's results are identical, value for value, whether its Lives are simulated in order or in reverse order`` () =
    let p = prepared.Value
    // The Run, one Life at a time, recording each Life it asks for in the order it asks.
    let recording = Recording(freshRunner p)
    let inOrder = runWith p recording 1 FiTest.LongestFirst
    // Every one of those Lives simulated again on a fresh runner, last asked first: a Retirement Life now runs before
    // the Projection Life it starts from has been kept.
    let reversed = freshRunner p
    let retirementsReversed =
        recording.Retirements |> List.rev |> List.map (fun (request, _) -> request, reversed.runRetirement request) |> Map.ofList
    let projectionsReversed =
        recording.Projections |> List.rev |> List.map (fun (request, _) -> request, reversed.runProjection request) |> Map.ofList
    Assert.True(recording.Projections.Length + recording.Retirements.Length > 4, "the Run asked for too few Lives")
    // Each Life's own result, in reverse order, equals its result in order.
    for request, outcome in recording.Projections do
        Assert.True(same (outcome) (projectionsReversed.[request]), $"Projection Life {request} differs in reverse order")
    for request, outcome in recording.Retirements do
        Assert.True(same (outcome) (retirementsReversed.[request]), $"Retirement Life {request} differs in reverse order")
    // And the Run built from the reverse-order Lives has the in-order Run's results.
    let fromReversed = runWith p (Replaying(projectionsReversed, retirementsReversed)) 1 FiTest.LongestFirst
    assertIdentical inOrder fromReversed

[<Fact>]
let ``REQ-MC-6.4 a Run's results are identical, value for value, whether its Lives are simulated one at a time or all in parallel`` () =
    let p = prepared.Value
    let oneAtATime = runWith p (freshRunner p) 1 FiTest.LongestFirst
    assertEnoughLivesToOverlap oneAtATime
    // As many workers as the Run has Lives, in a shuffled order, with the first four held to run together.
    let allTogether = runWith p (ForcedOverlap(freshRunner p)) (int oneAtATime.livesSimulated) (FiTest.Shuffled 20261219UL)
    assertIdentical oneAtATime allTogether

[<Fact>]
let ``REQ-MC-6.4 a Life simulated alone has the same record as the same Life simulated in parallel beside the Run's other Lives`` () =
    let p = prepared.Value
    let recording = Recording(freshRunner p)
    runWith p (ForcedOverlap recording) 4 (FiTest.Shuffled 7UL) |> assertEnoughLivesToOverlap
    // Every Life of the parallel Run, each simulated again alone on a runner of its own.
    Assert.NotEmpty recording.Projections
    Assert.NotEmpty recording.Retirements
    for request, beside in recording.Projections do
        let alone = (freshRunner p).runProjection request
        Assert.True(same (beside) (alone), $"Projection Life {request}: alone it differs from beside the Run's other Lives")
    for request, beside in recording.Retirements do
        let alone = (freshRunner p).runRetirement request
        Assert.True(same (beside) (alone), $"Retirement Life {request}: alone it differs from beside the Run's other Lives")

// Re-running a recorded Run's inputs

type private Header = Business.FinancialServices.MonteCarloResults.Run.Run

/// The inputs a Run records in its header, read back as a re-run reads them (MonteCarloRoutes.header, then sourcesOf),
/// prepared again on the exemplar's Start State.
let private reRunInputs (startedAt: Instant) (p: MonteCarloRoutes.PreparedRun) : Header * MonteCarloRoutes.PreparedRun =
    let header = MonteCarloRoutes.header (Guid.NewGuid()) startedAt (MonteCarloRoutes.codeVersion ()) None p
    let back = MonteCarloRoutes.sourcesOf header |> orFail
    header, prepareFrom back

[<Fact>]
let ``REQ-MC-13.4 a Run re-run from its recorded inputs under the same model version gives results identical, value for value, to the recorded results`` () =
    let p = prepared.Value
    let recorded = runWith p (freshRunner p) 4 FiTest.LongestFirst
    let header, again = reRunInputs (Instant.FromUtc(2026, 12, 19, 9, 30)) p
    Assert.Equal(ModelVersion.current, header.modelVersion)
    let reRun = runWith again (freshRunner again) 4 FiTest.LongestFirst
    assertIdentical recorded reRun

[<Fact>]
let ``REQ-MC-13.4 the same recorded inputs run at two different start instants give identical results, so the day a Run is re-run changes nothing`` () =
    let p = prepared.Value
    let firstHeader, first = reRunInputs (Instant.FromUtc(2026, 12, 19, 9, 30)) p
    let laterHeader, later = reRunInputs (Instant.FromUtc(2031, 5, 2, 23, 59)) p
    Assert.NotEqual(firstHeader.startedAt, laterHeader.startedAt)
    let firstResults = runWith first (freshRunner first) 4 FiTest.LongestFirst
    let laterResults = runWith later (freshRunner later) 4 FiTest.LongestFirst
    assertIdentical firstResults laterResults

// ---------------------------------------------------------------------------------------------------------------------
// The Projection-Life store's memory budget

/// Counts the Projection Lives the runner keeps, as it hands each Projection Life on.
type private KeptCount(inner: LifeRunner.LifeRunner) =
    let mutable most = 0
    member _.Most = most

    interface ILifeRunner with
        member _.runProjection request =
            let outcome = inner.RunProjection request
            most <- max most inner.Kept
            outcome

        member _.runRetirement request = inner.RunRetirement request

[<Fact>]
let ``REQ-MC-6.4 a runner whose memory budget keeps no Projection Life gives results identical, value for value, to one that keeps every Projection Life`` () =
    // A budget of one byte holds no Projection Life: every Retirement Life simulates its Projection Life again. The
    // default budget (8 GB) holds every one of this small Run's.
    let p = prepared.Value
    let none = KeptCount(LifeRunner.createWithBudget 1L p.runnerInputs)
    let every = KeptCount(LifeRunner.create p.runnerInputs)
    let withNone = runWith p none 1 FiTest.LongestFirst
    let withEvery = runWith p every 1 FiTest.LongestFirst
    Assert.Equal(0, none.Most)
    Assert.True(every.Most >= smallLives, $"the default budget kept {every.Most} Projection Lives")
    assertIdentical withEvery withNone

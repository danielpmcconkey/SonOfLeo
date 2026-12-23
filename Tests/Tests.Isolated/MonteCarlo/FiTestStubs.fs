module Tests.Isolated.MonteCarlo.FiTestStubs

open System.Collections.Concurrent
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.ModelVersion
open Business.FinancialServices.MonteCarlo.MarketHistory
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.FiTest
open Tests.Helpers.MonteCarloExemplar

// Stand-in Lives for the financial independence test (slice 11). The real Life arrives in slice 10; here each Life's
// outcome is chosen by the test from its request, and every request is recorded so a test can see which Lives were asked
// for. Nothing here computes an expected value.

let m (year: int) (month: int) : Month.Month = Month.create year month

/// Assertions numbered in the order a test makes them. With MC_PERTURB=n in the environment the n-th assertion of every
/// test has its expected value perturbed, so each assertion is seen to fail (s10-seen-to-fail.md). Unset, it does
/// nothing. Defined here, the first MonteCarlo test file, so the configuration's tests can use it; WorkingLife.Check
/// names the same type.
type Check() =
    let perturbAt =
        match System.Environment.GetEnvironmentVariable "MC_PERTURB" with
        | null
        | "" -> 0
        | s -> int s
    let mutable n = 0
    let next () =
        n <- n + 1
        n = perturbAt
    member _.Near(expected: float, actual: float) =
        let e = if next () then expected + 1.0 else expected
        Xunit.Assert.Equal(e, actual, 6)
    member _.Within(tolerance: float, expected: float, actual: float) =
        let e = if next () then expected + 10.0 * tolerance + 1.0 else expected
        Xunit.Assert.InRange(actual, e - tolerance, e + tolerance)
    member _.Int(expected: int, actual: int) =
        let e = if next () then expected + 1 else expected
        Xunit.Assert.Equal(e, actual)
    member _.True(message: string, condition: bool) =
        let c = if next () then not condition else condition
        Xunit.Assert.True(c, message)
    /// A value compared whole: perturbed, the comparison is negated.
    member this.Equal<'T when 'T: equality>(label: string, expected: 'T, actual: 'T) =
        this.True($"{label}: expected %A{expected}; got %A{actual}", (expected = actual))

let household =
    lazy (householdConfig () |> Result.defaultWith (fun e -> failwith (e.ToMessage())))

/// The embedded rules data's rule-of-55 age (its last set value), as the CLI reads it.
let ruleOf55Age: int =
    let rules =
        Ui.InterfaceBridge.BoundaryConverters.MonteCarloDataConverters.embeddedRulesData ()
        |> Result.defaultWith (fun e -> failwith (e.ToMessage()))
    rules
    |> RulesProjection.lastSetValue TaxForYear.TaxRowIds.ruleOf55Age
    |> Result.map (fun v -> int (System.Math.Round v))
    |> Result.defaultWith (fun e -> failwith $"{e}")

/// An invented, flat market history from 1926-01, `months` long (1,200 months end in 2025-12).
let inventedHistory (months: int) : MarketHistory =
    { version = None
      firstMonth = m 1926 1
      stock = Array.create months 0.005
      bond = Array.create months 0.003
      cash = Array.create months 0.002
      inflation = Array.create months 0.002 }

let private stubPolicy: PolicyReference =
    { policy = { name = "stub"; version = 1 }
      parameters = [] }

/// A Life that reaches the Horizon, Stress-free, its Funded Ratio at any replay window's end well above K.
let fine: RetirementOutcome =
    { policy = stubPolicy
      bankruptcy = None
      forcedEquitySales = []
      lowestFundedRatio = 3.0
      lowestFundedRatioMonth = m 2040 1
      stressFree = true
      yearEnds = []
      replayWindow = Some { windowEnd = m 2040 1; fundedRatioAtEndOfLivedWindow = 3.0 }
      plans = 0
      unsettledPlans = 0 }

/// Bankrupt in the given month with the given Years Short; never Stress-free.
let bankruptAt (month: Month.Month) (yearsShort: float) : RetirementOutcome =
    { fine with
        bankruptcy = Some { month = month; yearsShort = yearsShort }
        stressFree = false }

let bankrupt: RetirementOutcome = bankruptAt (m 2045 1) 10.0

/// Not bankrupt and not Stress-free.
let stressed: RetirementOutcome = { fine with stressFree = false }

/// Tags an outcome with numbers, so a test can tell which Life produced what the result holds.
let tagged (tags: (string * float) list) (outcome: RetirementOutcome) : RetirementOutcome =
    { outcome with policy = { stubPolicy with parameters = tags } }

/// The amount a scan or measurement Life tests: the available amount in the Available search, the total in the Total.
let testedAmount (request: LifeRequest) : float =
    match request.scope.searchKind, request.pair with
    | AvailableSearch, Pair(available, _) -> float available
    | TotalSearch, Pair(available, locked) -> float (available + locked)
    | _, Unrescaled -> nan

let isReplay (request: LifeRequest) : bool =
    match request.source with
    | Replay _ -> true
    | FromFutureSet _ -> false

let isFrom (set: FutureSetId) (request: LifeRequest) : bool = request.source = FromFutureSet set

/// One Projection Life's record with the same nominal figures and cumulative inflation at every candidate.
let flatRecord (candidates: Month.Month list) (available: float) (countable: float) (inflation: float) : ProjectionRecord =
    let count = candidates.Length
    { firstCandidate = candidates.Head
      availableFunds = Array.create count (available * 1.0<usd>)
      countableWealth = Array.create count (countable * 1.0<usd>)
      cumulativeInflation = Array.create count inflation
      snapshot = SnapshotHandle 0 }

/// Records every request and answers it with the chosen record or outcome.
type StubRunner(projection: ProjectionRequest -> ProjectionRecord, retirement: LifeRequest -> RetirementOutcome) =
    let projections = ConcurrentQueue<ProjectionRequest>()
    let retirements = ConcurrentQueue<LifeRequest>()
    member _.Projections: ProjectionRequest list = projections |> Seq.toList
    member _.Retirements: LifeRequest list = retirements |> Seq.toList
    member _.RetirementCount: int = retirements.Count

    interface ILifeRunner with
        member _.runProjection request =
            projections.Enqueue request
            Ok(projection request)

        member _.runRetirement request =
            retirements.Enqueue request
            Ok(retirement request)

/// Every Projection Life: 100 available and 400 countable in today's dollars (inflation 1), so the Projected Split is
/// 100 available and 300 locked.
let defaultProjection (candidates: Month.Month list) (_: ProjectionRequest) : ProjectionRecord =
    flatRecord candidates 100.0 400.0 1.0

/// Every Life passes at and above the threshold and is bankrupt below it; replays always pass.
let passesFrom (threshold: float) (request: LifeRequest) : RetirementOutcome =
    if isReplay request || testedAmount request >= threshold then fine else bankrupt

/// One candidate (2030-07, not the month after the as-of date), N = 1,000, a 10 percent maximum failure rate, a 75
/// percent Stress-free share, correlations −0.3 then 0.3, one Assumption Set "A" (deciding), grid 0, 100, 200, 300, no
/// replays, the Horizon's last month 2070-06.
let inputs (candidates: Month.Month list) : FiTestInputs =
    { household = household.Value
      asOfMonth = m 2026 12
      candidates = candidates
      horizonLastMonth = m 2070 6
      lives = 1000
      maxFailureRate = 0.1
      minStressFreeShare = 0.75
      firstCorrelation = -0.3
      secondCorrelation = 0.3
      decidingAssumptionSet = "A"
      assumptionSets = [ "A" ]
      currentRulesVersion = "current"
      alternateRulesVersions = []
      spouseIncomeConfigured = false
      gridBands = [ { step = 100.0<usdToday>; upTo = None } ]
      gridCeiling = 300.0<usdToday>
      availableCeiling = 300.0<usdToday>
      confirmationCount = 2
      marketHistory = inventedHistory 1200
      replayStartMonths = []
      replayMinimumWindowYears = 30
      fundedRatioMinimum = 1.0
      ruleOf55Age = ruleOf55Age }

let candidate = m 2030 7

let oneCandidate: FiTestInputs = inputs [ candidate ]

/// One thread, because tests read the stub's record as the Lives the Run counted, and in the order it asked for them. On
/// more, the record also holds the discarded Lives (REQ-MC-13.9): those simulated past the one that decided an amount.
let runOn (inputs: FiTestInputs) (stub: StubRunner) : FiTestResult =
    FiTest.run inputs stub 1 LongestFirst
    |> Result.defaultWith (fun e -> failwith $"the Run failed: {e}")

let run (inputs: FiTestInputs) (retirement: LifeRequest -> RetirementOutcome) : FiTestResult * StubRunner =
    let stub = StubRunner(defaultProjection inputs.candidates, retirement)
    runOn inputs stub, stub

let runWith
    (inputs: FiTestInputs)
    (projection: ProjectionRequest -> ProjectionRecord)
    (retirement: LifeRequest -> RetirementOutcome)
    : FiTestResult * StubRunner =
    let stub = StubRunner(projection, retirement)
    runOn inputs stub, stub

/// The main search's group for an Assumption Set.
let mainGroup (set: string) (result: FiTestResult) : GroupResult =
    result.groups
    |> List.find (fun g -> g.group.kind = Scopes.MainSearch && g.group.assumptionSet = set)

let variant (v: ScopeVariant) (group: GroupResult) : VariantResult =
    group.variantResults |> List.find (fun r -> r.searchedVariant = v)

/// The Baseline result at candidate index k of a group.
let baselineAt (k: int) (group: GroupResult) : CandidateResult = (variant Baseline group).candidateResults.[k]

let reachable (amount: float) : Requirement.Requirement = Requirement.Reachable(amount * 1.0<usdToday>)

/// Runs the Run's units on one thread, starting afresh and keeping nothing, each with the Retirement Lives it asked the
/// stub for, in order: what a candidate's own searches, its agreement and its measurement each simulated. The units
/// refuse fewer than 1,000 Lives.
let unitsWith
    (inputs: FiTestInputs)
    (projection: ProjectionRequest -> ProjectionRecord)
    (retirement: LifeRequest -> RetirementOutcome)
    : (UnitResult * LifeRequest list) list =
    let stub = StubRunner(projection, retirement)
    // Each unit, and how many Lives had been asked for once it was done.
    let units = ResizeArray<UnitResult * int>()
    let journal =
        { new IUnitJournal with
            member _.Stored() = Ok Map.empty
            member _.Store unit =
                units.Add(unit, stub.RetirementCount)
                Ok() }
    match FiTest.runUnits inputs stub 1 LongestFirst (fun () -> 0.0) id journal with
    | Error e -> failwith $"the Run failed: {e}"
    | Ok _ ->
        let asked = stub.Retirements |> List.toArray
        let starts = 0 :: (units |> Seq.map snd |> Seq.toList)
        Seq.zip units starts |> Seq.map (fun ((unit, stop), start) -> unit, List.ofArray asked[start .. stop - 1]) |> Seq.toList

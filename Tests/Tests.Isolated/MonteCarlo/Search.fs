module Tests.Isolated.MonteCarlo.Search

open NodaTime
open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.StartState
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.FiTest
open Business.FinancialServices.MonteCarlo.Requirement
open Tests.Helpers.MonteCarloExemplar
open Tests.Isolated.MonteCarlo.HouseholdConfiguration
open Tests.Isolated.MonteCarlo.FiTestStubs

// The candidates (REQ-MC-12.1), the pass rule (REQ-MC-12.2), the Projected Split and the Requirement (REQ-MC-12.3,
// 12.4) and the measurement on the test Future set (REQ-MC-12.6), through FiTest.run with stand-in Lives whose outcomes
// each test chooses (FiTestStubs). Expected values are worked by hand from the chosen outcomes in the comments.

// =============================================================================
// REQ-MC-12.1 — candidates
// =============================================================================

let private orFail (r: Result<'T, App.Utility.IAppError.IAppError>) : 'T = r |> Result.defaultWith (fun e -> failwith (e.ToMessage()))

let private candidatesOf (startState: StartState) (json: string) : Month.Month list =
    let h = json |> readOn startState |> orFail
    let inputs = FiTest.inputsFrom h "current" [] ruleOf55Age (inventedHistory 1200) |> Result.defaultWith (fun e -> failwith $"{e}")
    inputs.candidates

let private withBirthdates (primary: LocalDate) (spouse: LocalDate) : StartState =
    let persons' =
        persons
        |> List.map (fun p ->
            if p.name = primaryName then { p with birthdate = primary }
            elif p.name = spouseName then { p with birthdate = spouse }
            else p)
    StartState.create asOf persons' investmentAccounts cashAccounts liabilities properties |> mustStartState

[<Fact>]
let ``REQ-MC-12.1 the candidates are the first of every month from the configured search start to the configured search end, both ends included`` () =
    let json = edited [ put "test.searchStart" "\"2031-02\""; put "test.searchEnd" "\"2031-05\"" ]
    Assert.Equal<Month.Month list>([ m 2031 2; m 2031 3; m 2031 4; m 2031 5 ], candidatesOf (exemplarStartState ()) json)

[<Fact>]
let ``REQ-MC-12.1 with no search start configured and a 55th birthday after the first of its month, the first candidate is the first of the next month`` () =
    // The exemplar's primary Person was born 1975-06-14: 55 on 2030-06-14, so the first candidate is 2030-07-01.
    let candidates = candidatesOf (exemplarStartState ()) exemplarJson
    Assert.Equal(m 2030 7, candidates.Head)

[<Fact>]
let ``REQ-MC-12.1 with no search start configured and a 55th birthday on the first of a month, the first candidate is that birthday`` () =
    // Born 1975-06-01: 55 on 2030-06-01, itself the first of a month.
    let candidates = candidatesOf (withBirthdates (LocalDate(1975, 6, 1)) (LocalDate(1978, 9, 3))) exemplarJson
    Assert.Equal(m 2030 6, candidates.Head)

[<Fact>]
let ``REQ-MC-12.1 a configured search start replaces the 55th-birthday default as the first candidate`` () =
    let candidates = candidatesOf (exemplarStartState ()) (edited [ put "test.searchStart" "\"2029-01\"" ])
    Assert.Equal(m 2029 1, candidates.Head)

[<Fact>]
let ``REQ-MC-12.1 with no search start configured the default comes from the primary Person's 55th birthday, not the spouse's`` () =
    // The spouse made the elder: born 1972-03-10, 55 on 2027-03-10 (would give 2027-04). The primary Person, born
    // 1975-06-14, gives 2030-07.
    let candidates = candidatesOf (withBirthdates (LocalDate(1975, 6, 14)) (LocalDate(1972, 3, 10))) exemplarJson
    Assert.Equal(m 2030 7, candidates.Head)

// =============================================================================
// REQ-MC-12.2 — the pass rule
// =============================================================================

// Grid 0 and 100. At 0 every Life is bankrupt; at 100, of the 1,000 Lives, n ≤ bankruptCount are bankrupt, the next
// stressFreeCount are Stress-free and the rest neither. One replay start month (1966-01, 60 years of the invented
// history) whose replay has the given Funded Ratio at the window's end.
let private passRuleRun (bankruptCount: int) (stressFreeCount: int) (replayFundedRatio: float) (replayStarts: Month.Month list) =
    let inputs =
        { oneCandidate with
            gridCeiling = 100.0<usdToday>
            availableCeiling = 100.0<usdToday>
            replayStartMonths = replayStarts }
    let outcome (request: LifeRequest) =
        if isReplay request then
            { fine with replayWindow = Some { windowEnd = m 2060 6; fundedRatioAtEndOfLivedWindow = replayFundedRatio } }
        elif testedAmount request < 100.0 then bankrupt
        elif request.n <= bankruptCount then bankrupt
        elif request.n <= bankruptCount + stressFreeCount then fine
        else stressed
    run inputs outcome

/// The search's result at the grid amount 100, the ceiling, which every search tests.
let private at100 (search: CorrelationSearch) : PointResult = search.points |> Array.find (fun p -> p.amount = 100.0<usdToday>)

// Whether the grid amount 100 passed under each correlation, and the Available Requirement.
let private verdictAt100 (result: FiTestResult) =
    let available = (mainGroup "A" result |> baselineAt 0).availableSearch
    available.searchesByCorrelation |> List.map (fun c -> (at100 c).passed), available.requirement

[<Fact>]
let ``REQ-MC-12.2 a candidate passes when the bankrupt share equals the maximum failure rate, the Stress-free share equals the configured share and every replay passes`` () =
    // 100 of 1,000 bankrupt = 0.1 (the maximum); 750 Stress-free = 0.75 (the configured share); the replay at 1.0 = K.
    let result, _ = passRuleRun 100 750 1.0 [ m 1966 1 ]
    Assert.Equal((([ true; true ], reachable 100.0)), verdictAt100 result)

[<Fact>]
let ``REQ-MC-12.2 a candidate fails when one more bankrupt Life puts the bankrupt share above the maximum failure rate, the Stress-free share and every replay passing`` () =
    let result, _ = passRuleRun 101 750 1.0 [ m 1966 1 ]
    Assert.Equal((([ false; false ], Unreachable)), verdictAt100 result)

[<Fact>]
let ``REQ-MC-12.2 a candidate fails when one fewer Stress-free Life puts the Stress-free share below the configured share, the bankrupt share and every replay passing`` () =
    let result, _ = passRuleRun 100 749 1.0 [ m 1966 1 ]
    Assert.Equal((([ false; false ], Unreachable)), verdictAt100 result)

[<Fact>]
let ``REQ-MC-12.2 a candidate fails when one historical replay fails, the bankrupt and Stress-free shares both passing`` () =
    // Two replay start months; the second's replay ends its window at a Funded Ratio of 0.99, below K = 1.
    let inputs =
        { oneCandidate with
            gridCeiling = 100.0<usdToday>
            availableCeiling = 100.0<usdToday>
            replayStartMonths = [ m 1966 1; m 1973 1 ] }
    let outcome (request: LifeRequest) =
        match request.source with
        | Replay start when start = m 1973 1 ->
            { fine with replayWindow = Some { windowEnd = m 2060 6; fundedRatioAtEndOfLivedWindow = 0.99 } }
        | Replay _ -> fine
        | FromFutureSet _ when testedAmount request < 100.0 -> bankrupt
        | FromFutureSet _ -> if request.n <= 100 then bankrupt elif request.n <= 850 then fine else stressed
    let result, _ = run inputs outcome
    let available = (mainGroup "A" result |> baselineAt 0).availableSearch
    Assert.Equal((([ false; false ], Unreachable)), verdictAt100 result)
    Assert.Equal<bool list>([ true; true ], available.searchesByCorrelation |> List.map (fun c -> (at100 c).failedOnReplay))

[<Fact>]
let ``REQ-MC-12.2 a candidate with no replay start month covering the window passes or fails on the bankrupt and Stress-free shares alone`` () =
    // 2000-01 holds 312 months of the invented history (to 2025-12), short of the 360-month window, which the Horizon
    // (2070-06) does not cut short for the 2030-07 candidate: no replay. The candidate then passes on passing shares
    // and fails on one bankrupt Life too many, the replay's own (failing) Funded Ratio never asked for.
    let passing, passingStub = passRuleRun 100 750 0.5 [ m 2000 1 ]
    let failing, _ = passRuleRun 101 750 0.5 [ m 2000 1 ]
    Assert.Equal((([ true; true ], reachable 100.0)), verdictAt100 passing)
    Assert.Equal((([ false; false ], Unreachable)), verdictAt100 failing)
    Assert.Empty(passingStub.Retirements |> List.filter isReplay)

// Grid 0 and 100 with no replays; at 100 Life n has outcomeAt n. Whether 100 passed under each correlation value, and
// after how many Lives (in ascending n) the verdict was taken.
let private scanAt100 (outcomeAt: int -> RetirementOutcome) =
    let inputs = { oneCandidate with gridCeiling = 100.0<usdToday>; availableCeiling = 100.0<usdToday> }
    let result, _ = run inputs (fun request -> if testedAmount request < 100.0 then bankrupt else outcomeAt request.n)
    let available = (mainGroup "A" result |> baselineAt 0).availableSearch
    available.searchesByCorrelation |> List.map (fun c -> (at100 c).passed, (at100 c).livesSimulated)

[<Fact>]
let ``REQ-MC-12.2 a candidate whose 101 bankrupt Lives are the last 101 of the 1,000, every earlier Life Stress-free, fails, judged on all 1,000 Lives`` () =
    // Lives 900 to 1,000 bankrupt: the 101st bankrupt Life is Life 1,000, so no count short of all 1,000 decides it.
    let verdicts = scanAt100 (fun n -> if n >= 900 then bankrupt else fine)
    Assert.Equal<(bool * int) list>([ false, 1000; false, 1000 ], verdicts)

[<Fact>]
let ``REQ-MC-12.2 a candidate whose 100 bankrupt Lives are the last 100 of the 1,000, every earlier Life Stress-free, passes, decided once the 100 Lives left cannot exceed the maximum failure rate`` () =
    // Lives 901 to 1,000 bankrupt: after Life 900, 0 bankrupt and 100 Lives left (at most 100 bankrupt = 0.1), and 900
    // Stress-free (at least 750).
    let verdicts = scanAt100 (fun n -> if n >= 901 then bankrupt else fine)
    Assert.Equal<(bool * int) list>([ true, 900; true, 900 ], verdicts)

[<Fact>]
let ``REQ-MC-12.2 a candidate whose last 251 Lives are not Stress-free, leaving 749 Stress-free, fails, judged on all 1,000 Lives`` () =
    // Lives 750 to 1,000 neither bankrupt nor Stress-free: 749 Stress-free, one short of 750; after Life 999 the one
    // Life left could still make 750.
    let verdicts = scanAt100 (fun n -> if n >= 750 then stressed else fine)
    Assert.Equal<(bool * int) list>([ false, 1000; false, 1000 ], verdicts)

[<Fact>]
let ``REQ-MC-12.2 a candidate whose first 251 Lives are not Stress-free fails, decided once the 749 Lives left cannot reach the Stress-free share`` () =
    let verdicts = scanAt100 (fun n -> if n <= 251 then stressed else fine)
    Assert.Equal<(bool * int) list>([ false, 251; false, 251 ], verdicts)

// N = 1,000, a 10 percent maximum failure rate (at most 100 bankrupt) and a 75 percent Stress-free share (at least 750).
[<Theory>]
[<InlineData(1000, 100, 750, "Passes")>]
[<InlineData(1000, 101, 899, "Fails")>]
[<InlineData(1000, 0, 749, "Fails")>]
[<InlineData(101, 101, 0, "Fails")>]
[<InlineData(100, 100, 0, "Undecided")>]
[<InlineData(900, 0, 900, "Passes")>]
[<InlineData(899, 0, 899, "Undecided")>]
[<InlineData(901, 1, 750, "Passes")>]
[<InlineData(900, 1, 750, "Undecided")>]
[<InlineData(250, 0, 0, "Undecided")>]
[<InlineData(251, 0, 0, "Fails")>]
[<InlineData(999, 100, 749, "Undecided")>]
let ``REQ-MC-12.2 the pass rule takes a verdict from the counts of the first Lives only when no outcome of the Lives left could change it`` (evaluated: int, bankruptCount: int, stressFreeCount: int, expected: string) =
    let thresholds = PassRule.thresholds 0.1 0.75 1000
    Assert.Equal(expected, $"{PassRule.decide thresholds evaluated bankruptCount stressFreeCount}")

// =============================================================================
// REQ-MC-12.3 — the Projected Split
// =============================================================================

let private splitOf (set: string) (result: FiTestResult) =
    let s = (mainGroup set result).splits.[0]
    s.medianLife, float s.available, float s.locked

// Validation Lives under the first correlation: Life n holds 1,000 n countable and 400 n available, nominal, with
// cumulative inflation 2. The median (rank 500) is Life 500: 400 × 500 / 2 = 100,000 available and
// (500,000 − 200,000) / 2 = 150,000 locked, in today's dollars.
let private baseRecord (candidates: Month.Month list) (n: int) = flatRecord candidates (400.0 * float n) (1000.0 * float n) 2.0

// Lives that would give a different split: Life n holds 3,000 n countable and 2,000 n available, inflation 1.
let private otherRecord (candidates: Month.Month list) (n: int) = flatRecord candidates (2000.0 * float n) (3000.0 * float n) 1.0

[<Fact>]
let ``REQ-MC-12.3 the Projected Split is the available funds and locked funds, in today's dollars, of the validation set's median Life by countable wealth at the candidate`` () =
    let cs = oneCandidate.candidates
    let projection (r: ProjectionRequest) = baseRecord cs r.n
    let result, _ = runWith oneCandidate projection (passesFrom 100.0)
    Assert.Equal((500, 100000.0, 150000.0), splitOf "A" result)

[<Fact>]
let ``REQ-MC-12.3 the Projected Split is taken from the Projection Lives under the first configured correlation value, not the second`` () =
    let cs = oneCandidate.candidates
    let projection (r: ProjectionRequest) =
        if r.scope.stockBondCorrelation = oneCandidate.firstCorrelation then baseRecord cs r.n else otherRecord cs r.n
    let result, _ = runWith oneCandidate projection (passesFrom 100.0)
    Assert.Equal((500, 100000.0, 150000.0), splitOf "A" result)

[<Fact>]
let ``REQ-MC-12.3 the Projected Split is taken from the validation Future set's Lives, not the test set's`` () =
    let cs = oneCandidate.candidates
    let projection (r: ProjectionRequest) = if r.futureSet = Validation then baseRecord cs r.n else otherRecord cs r.n
    let result, _ = runWith oneCandidate projection (passesFrom 100.0)
    Assert.Equal((500, 100000.0, 150000.0), splitOf "A" result)

[<Fact>]
let ``REQ-MC-12.3 each Assumption Set's Projected Split is taken from that set's own median Life`` () =
    // Set B's Lives: Life n holds 1,000 n countable and 800 n available, inflation 1. Its median, Life 500, has 400,000
    // available and 100,000 locked.
    let inputs = { oneCandidate with assumptionSets = [ "A"; "B" ] }
    let cs = inputs.candidates
    let projection (r: ProjectionRequest) =
        if r.scope.assumptionSet = "A" then baseRecord cs r.n else flatRecord cs (800.0 * float r.n) (1000.0 * float r.n) 1.0
    let result, _ = runWith inputs projection (passesFrom 100.0)
    Assert.Equal((500, 100000.0, 150000.0), splitOf "A" result)
    Assert.Equal((500, 400000.0, 100000.0), splitOf "B" result)

[<Fact>]
let ``REQ-MC-12.3 the median Life is chosen by countable wealth deflated by each Life's own inflation, so a Life with more nominal wealth but more inflation ranks below one with less`` () =
    // Life n holds 1,000 n countable and 400 n available, inflation 1 — except Life 1,000, whose 1,000,000 has inflation
    // 10,000: 100 in today's dollars, the least. Ascending: Life 1,000, then Lives 1, 2, …; rank 500 is Life 499, with
    // 199,600 available and 299,400 locked. (Ranked nominally, the median would be Life 500.)
    let cs = oneCandidate.candidates
    let projection (r: ProjectionRequest) =
        let inflation = if r.n = 1000 then 10000.0 else 1.0
        flatRecord cs (400.0 * float r.n) (1000.0 * float r.n) inflation
    let result, _ = runWith oneCandidate projection (passesFrom 100.0)
    Assert.Equal((499, 199600.0, 299400.0), splitOf "A" result)

[<Fact>]
let ``REQ-MC-12.3 the charts are drawn from the deciding set's Projection Lives under the first correlation value`` () =
    // Two sets, A deciding. Each Life's outcome is tagged with its set, correlation, Future set and n; the chart's Lives
    // must be Lives 1 to 1,000 of set A's test Future set under the first correlation (−0.3).
    let inputs = { oneCandidate with assumptionSets = [ "A"; "B" ] }
    let outcome (request: LifeRequest) =
        let setTag = if request.scope.assumptionSet = "A" then 1.0 else 2.0
        let futureTag = if isFrom Test request then 1.0 else 0.0
        passesFrom 100.0 request
        |> tagged [ "set", setTag; "correlation", request.scope.stockBondCorrelation; "test", futureTag; "n", float request.n ]
    let result, _ = run inputs outcome
    let chart = result.chartLives |> Option.defaultWith (fun () -> failwith "no chart Lives")
    let expected = [ for n in 1..1000 -> [ "set", 1.0; "correlation", -0.3; "test", 1.0; "n", float n ] ]
    Assert.Equal<(string * float) list list>(expected, chart.outcomes |> Array.toList |> List.map (fun o -> o.policy.parameters))

// =============================================================================
// REQ-MC-12.4 — the Requirement
// =============================================================================

let private pairsAsked (search: SearchKind) (correlation: float) (stub: StubRunner) =
    stub.Retirements
    |> List.filter (fun r ->
        isFrom Validation r && r.scope.searchKind = search && r.scope.stockBondCorrelation = correlation && r.scope.variant = Baseline)
    |> List.map (fun r ->
        match r.pair with
        | Pair(a, l) -> float a, float l
        | Unrescaled -> nan, nan)
    |> List.distinct
    |> List.sort

[<Fact>]
let ``REQ-MC-12.4 every Available Requirement tested pair holds the locked amount at the Projected Split's locked funds and varies only the available amount`` () =
    // The default Split: 100 available, 300 locked. Grid 0, 100, 200, 300.
    let _, stub = run oneCandidate (passesFrom 0.0)
    let expected = [ 0.0, 300.0; 100.0, 300.0; 200.0, 300.0; 300.0, 300.0 ]
    Assert.Equal<(float * float) list>(expected, pairsAsked AvailableSearch oneCandidate.firstCorrelation stub)
    Assert.Equal<(float * float) list>(expected, pairsAsked AvailableSearch oneCandidate.secondCorrelation stub)

[<Fact>]
let ``REQ-MC-12.4 every Total Requirement tested pair splits the total into available and locked amounts in the Projected Split's proportion`` () =
    // Split 100 : 300 is one quarter available: totals 0, 100, 200, 300 give (0, 0), (25, 75), (50, 150), (75, 225).
    let _, stub = run oneCandidate (passesFrom 0.0)
    let expected = [ 0.0, 0.0; 25.0, 75.0; 50.0, 150.0; 75.0, 225.0 ]
    Assert.Equal<(float * float) list>(expected, pairsAsked TotalSearch oneCandidate.firstCorrelation stub)

[<Fact>]
let ``REQ-MC-12.4 when the Projected Split's locked funds are zero the Available Requirement equals the Total Requirement`` () =
    // Every Life holds 400 available of 400 countable: locked funds zero. Lives pass from a tested amount of 200.
    let cs = oneCandidate.candidates
    let result, _ = runWith oneCandidate (fun _ -> flatRecord cs 400.0 400.0 1.0) (passesFrom 200.0)
    let r = (mainGroup "A" result |> baselineAt 0).candidateRequirement
    Assert.Equal((reachable 200.0, reachable 200.0), (r.availableRequirement, r.totalRequirement))

[<Fact>]
let ``REQ-MC-12.4 when the Projected Split is zero every Total Requirement tested pair is wholly available`` () =
    // Every Life holds nothing. Each Life asked for at the candidate has locked amount zero, and the Total Requirement
    // is the least total passing with every tested pair (total, 0): 200.
    let cs = oneCandidate.candidates
    let result, stub = runWith oneCandidate (fun _ -> flatRecord cs 0.0 0.0 1.0) (passesFrom 200.0)
    let lockedAsked =
        stub.Retirements
        |> List.filter (fun r -> r.pair <> Unrescaled)
        |> List.map (fun r ->
            match r.pair with
            | Pair(_, l) -> float l
            | Unrescaled -> -1.0)
        |> List.distinct
    Assert.Equal<float list>([ 0.0 ], lockedAsked)
    Assert.Equal(reachable 200.0, (mainGroup "A" result |> baselineAt 0).candidateRequirement.totalRequirement)

let private amountsSearched (result: FiTestResult) =
    let c = mainGroup "A" result |> baselineAt 0
    [ c.availableSearch; c.totalSearch ]
    |> List.collect (fun s -> s.searchesByCorrelation |> List.map (fun x -> x.points |> Array.map (fun p -> float p.amount) |> Array.toList))
    |> List.distinct

[<Fact>]
let ``REQ-MC-12.4 with a single grid band, the grid amounts are every multiple of its step from zero up to the ceiling and none above it`` () =
    let result, _ = run { oneCandidate with gridBands = [ { step = 100.0<usdToday>; upTo = None } ]; gridCeiling = 300.0<usdToday>; availableCeiling = 300.0<usdToday> } (passesFrom 0.0)
    Assert.Equal<float list list>([ [ 0.0; 100.0; 200.0; 300.0 ] ], amountsSearched result)

[<Fact>]
let ``REQ-MC-12.4 when the last band's amounts do not land on the ceiling, the ceiling itself is a grid amount`` () =
    let result, _ = run { oneCandidate with gridBands = [ { step = 100.0<usdToday>; upTo = None } ]; gridCeiling = 250.0<usdToday>; availableCeiling = 250.0<usdToday> } (passesFrom 0.0)
    Assert.Equal<float list list>([ [ 0.0; 100.0; 200.0; 250.0 ] ], amountsSearched result)

// Grid of 10 to the ceiling; Lives pass exactly at the listed amounts (every Life fine) and are bankrupt elsewhere.
let private passingAt (ceiling: float) (passing: float -> float -> bool) =
    let inputs =
        { oneCandidate with
            gridBands = [ { step = 10.0<usdToday>; upTo = None } ]
            gridCeiling = ceiling * 1.0<usdToday>
            availableCeiling = ceiling * 1.0<usdToday> }
    let outcome (request: LifeRequest) =
        if isReplay request || passing request.scope.stockBondCorrelation (testedAmount request) then fine else bankrupt
    run inputs outcome |> fst |> mainGroup "A" |> baselineAt 0

[<Fact>]
let ``REQ-MC-12.4 a candidate passing at 100 and 120 upward but failing at 110, where the search tests 100 and then 110 to confirm it, has a Requirement of 120, not 100`` () =
    // Thirteen amounts, two confirmations. The ceiling, 120, passes; 50 and 80 fail; 100 passes and 90 fails; the one
    // confirmation below the ceiling, 110, fails.
    let c = passingAt 120.0 (fun _ a -> a = 100.0 || a >= 120.0)
    Assert.Equal<(float * bool) list>(
        [ 50.0, false; 80.0, false; 90.0, false; 100.0, true; 110.0, false; 120.0, true ],
        c.availableSearch.searchesByCorrelation.Head.points |> Array.map (fun p -> float p.amount, p.passed) |> Array.toList)
    Assert.Equal(reachable 120.0, c.availableSearch.requirement)

[<Fact>]
let ``REQ-MC-12.4 a candidate passing at every grid amount from zero has a Requirement of zero`` () =
    let c = passingAt 60.0 (fun _ _ -> true)
    Assert.Equal(reachable 0.0, c.availableSearch.requirement)

[<Fact>]
let ``REQ-MC-12.4 a candidate failing at the ceiling is unreachable and has no Requirement, though lower grid amounts pass`` () =
    // Passing 0 to 50, failing at the ceiling 60. The search stops at its ceiling, so that the lower amounts pass is seen
    // by moving the ceiling to 50: the same candidate's Requirement is then zero.
    let passes _ a = a < 60.0
    Assert.Equal(Unreachable, (passingAt 60.0 passes).availableSearch.requirement)
    Assert.Equal(reachable 0.0, (passingAt 50.0 passes).availableSearch.requirement)

[<Fact>]
let ``REQ-MC-12.4 every tested amount failing above a tested passing one is reported, each of two separate cliffs included`` () =
    // Thirty-three amounts to 320, two confirmations; passing at 30, 50 and from 70. The halving comes to 30 (10 and 20
    // fail below it); its confirmation 40 fails; the search resumes and comes to 50, whose confirmation 60 fails; it
    // resumes and comes to 70. Reported: 40 and 60 (10 and 20 are below every passing amount).
    let c = passingAt 320.0 (fun _ a -> a = 30.0 || a = 50.0 || a >= 70.0)
    Assert.Equal<float list list>(
        [ [ 40.0; 60.0 ]; [ 40.0; 60.0 ] ],
        c.availableSearch.searchesByCorrelation |> List.map (fun s -> s.result.failingAbovePassing |> List.map float))

[<Fact>]
let ``REQ-MC-12.4 a grid amount failing below every passing amount is not reported as a cliff`` () =
    // Failing at 0, 10, 20; passing from 30.
    let c = passingAt 60.0 (fun _ a -> a >= 30.0)
    Assert.Equal<float list list>([ []; [] ], c.availableSearch.searchesByCorrelation |> List.map (fun s -> s.result.failingAbovePassing |> List.map float))

[<Fact>]
let ``REQ-MC-12.4 a tested amount failing above a passing one under the second correlation value only, both values' searches testing it, is reported under the second alone`` () =
    // First correlation: passing from 10. Second: passing at 10, 20 and from 40, failing at 30. Each search comes to 10 and
    // tests 20 and 30 to confirm it.
    let c = passingAt 60.0 (fun corr a -> if corr < 0.0 then a >= 10.0 else a >= 10.0 && a <> 30.0)
    Assert.Equal<bool option list>(
        [ Some true; Some false ],
        c.availableSearch.searchesByCorrelation |> List.map (fun s -> s.points |> Array.tryFind (fun p -> p.amount = 30.0<usdToday>) |> Option.map _.passed))
    Assert.Equal<float list list>([ []; [ 30.0 ] ], c.availableSearch.searchesByCorrelation |> List.map (fun s -> s.result.failingAbovePassing |> List.map float))

[<Fact>]
let ``REQ-MC-12.4 each tested pair under the second correlation value takes the same Projected Split as under the first`` () =
    // Under the second correlation every Projection Life holds 200 available of 1,000 (a split of 200 : 800); the pairs
    // must still take the first correlation's 100 : 300.
    let cs = oneCandidate.candidates
    let projection (r: ProjectionRequest) =
        if r.scope.stockBondCorrelation = oneCandidate.firstCorrelation then flatRecord cs 100.0 400.0 1.0 else flatRecord cs 200.0 1000.0 1.0
    let _, stub = runWith oneCandidate projection (passesFrom 0.0)
    let second = oneCandidate.secondCorrelation
    Assert.Equal<(float * float) list>([ 0.0, 300.0; 100.0, 300.0; 200.0, 300.0; 300.0, 300.0 ], pairsAsked AvailableSearch second stub)
    Assert.Equal<(float * float) list>([ 0.0, 0.0; 25.0, 75.0; 50.0, 150.0; 75.0, 225.0 ], pairsAsked TotalSearch second stub)

// Lives pass from `first` under the first correlation and from `second` under the second, in the named search, and
// from 100 in the other search.
let private correlationRequirement (search: SearchKind) (first: float) (second: float) =
    let outcome (request: LifeRequest) =
        let threshold =
            if request.scope.searchKind <> search then 100.0
            elif request.scope.stockBondCorrelation < 0.0 then first
            else second
        if isReplay request || testedAmount request >= threshold then fine else bankrupt
    let c = run oneCandidate outcome |> fst |> mainGroup "A" |> baselineAt 0
    let s = if search = AvailableSearch then c.availableSearch else c.totalSearch
    s.searchesByCorrelation |> List.map (fun x -> x.result.leastPassing |> Option.map float), s.requirement

[<Fact>]
let ``REQ-MC-12.4 the Available Requirement is the first correlation value's when that one is larger`` () =
    Assert.Equal(([ Some 200.0; Some 100.0 ], reachable 200.0), correlationRequirement AvailableSearch 200.0 100.0)

[<Fact>]
let ``REQ-MC-12.4 the Available Requirement is the second correlation value's when that one is larger`` () =
    Assert.Equal(([ Some 100.0; Some 200.0 ], reachable 200.0), correlationRequirement AvailableSearch 100.0 200.0)

[<Fact>]
let ``REQ-MC-12.4 the Total Requirement is the first correlation value's when that one is larger`` () =
    Assert.Equal(([ Some 200.0; Some 100.0 ], reachable 200.0), correlationRequirement TotalSearch 200.0 100.0)

[<Fact>]
let ``REQ-MC-12.4 the Total Requirement is the second correlation value's when that one is larger`` () =
    Assert.Equal(([ Some 100.0; Some 200.0 ], reachable 200.0), correlationRequirement TotalSearch 100.0 200.0)

[<Fact>]
let ``REQ-MC-12.4 a candidate reachable under the first correlation value but unreachable under the second is unreachable`` () =
    // 1,000 is above the ceiling of 300: nothing passes.
    Assert.Equal(([ Some 100.0; None ], Unreachable), correlationRequirement AvailableSearch 100.0 1000.0)

[<Fact>]
let ``REQ-MC-12.4 a candidate unreachable under the first correlation value but reachable under the second is unreachable`` () =
    Assert.Equal(([ None; Some 100.0 ], Unreachable), correlationRequirement AvailableSearch 1000.0 100.0)

// =============================================================================
// REQ-MC-12.6 — the test Future set
// =============================================================================

// Below 200 every Life is bankrupt. From 200, a validation Life n is bankrupt when n ≤ validationBankrupt, a test Life
// when n ≤ testBankrupt correlation; the rest are fine.
let private measuredRun (inputs: FiTestInputs) (validationBankrupt: int) (testBankrupt: float -> int) =
    let outcome (request: LifeRequest) =
        if isReplay request then fine
        elif testedAmount request < 200.0 then bankrupt
        elif isFrom Validation request then (if request.n <= validationBankrupt then bankrupt else fine)
        elif request.n <= testBankrupt request.scope.stockBondCorrelation then bankrupt
        else fine
    run inputs outcome |> fst

let private availableMeasurement (result: FiTestResult) : RequirementMeasurement =
    (mainGroup "A" result |> baselineAt 0).availableSearch.measurement
    |> Option.defaultWith (fun () -> failwith "no measurement at the Available Requirement")

[<Fact>]
let ``REQ-MC-12.6 the Requirement is searched on the validation Future set: changing only the test set's Lives' outcomes leaves the Requirement unchanged`` () =
    // Validation passes from 200 (100 bankrupt at most). Test Lives: none bankrupt, then every one bankrupt.
    let curveWith testBankrupt = (measuredRun oneCandidate 100 (fun _ -> testBankrupt)).curve |> Array.toList
    let expected = [ { availableRequirement = reachable 200.0; totalRequirement = reachable 200.0 } ]
    Assert.Equal<CandidateRequirement list>(expected, curveWith 0)
    Assert.Equal<CandidateRequirement list>(expected, curveWith 1000)

[<Fact>]
let ``REQ-MC-12.6 at each Requirement the reported test-set shares are those of the test Future set's Lives, differing from the validation shares when the two sets' outcomes differ`` () =
    // At 200: 100 validation Lives bankrupt (0.1) and 50 test Lives (0.05); Stress-free 0.9 and 0.95.
    let result = measuredRun oneCandidate 100 (fun _ -> 50)
    let c = mainGroup "A" result |> baselineAt 0
    let shares (m: RequirementMeasurement) =
        m.byCorrelation |> List.map (fun x -> x.validation.bankrupt.share, x.test.bankrupt.share, x.validation.stressFree.share, x.test.stressFree.share)
    let expected = [ 0.1, 0.05, 0.9, 0.95; 0.1, 0.05, 0.9, 0.95 ]
    Assert.Equal<(float * float * float * float) list>(expected, c.availableSearch.measurement.Value |> shares)
    Assert.Equal<(float * float * float * float) list>(expected, c.totalSearch.measurement.Value |> shares)

[<Fact>]
let ``REQ-MC-12.6 at each Requirement the test set's bankrupt and Stress-free shares are reported under each correlation value, each from that value's own test-set Lives`` () =
    // Test Lives bankrupt: 30 under −0.3, 70 under 0.3.
    let result = measuredRun oneCandidate 100 (fun corr -> if corr < 0.0 then 30 else 70)
    let c = mainGroup "A" result |> baselineAt 0
    let shares (m: RequirementMeasurement) =
        m.byCorrelation |> List.map (fun x -> x.measuredCorrelation, x.test.bankrupt.share, x.test.stressFree.share)
    let expected = [ -0.3, 0.03, 0.97; 0.3, 0.07, 0.93 ]
    Assert.Equal<(float * float * float) list>(expected, c.availableSearch.measurement.Value |> shares)
    Assert.Equal<(float * float * float) list>(expected, c.totalSearch.measurement.Value |> shares)

[<Fact>]
let ``REQ-MC-12.6 a share of 0.1 over 1,000 Lives is reported with a standard error of the square root of 0.09 over 1,000`` () =
    // 100 of 1,000 validation Lives bankrupt: √(0.1 × 0.9 / 1,000) = √0.00009 = 0.009486832980505138.
    let validation = (availableMeasurement (measuredRun oneCandidate 100 (fun _ -> 0))).byCorrelation.Head.validation
    Assert.Equal(0.1, validation.bankrupt.share, 12)
    Assert.Equal(0.009486832980505138, validation.bankrupt.standardError, 12)

[<Fact>]
let ``REQ-MC-12.6 a share of zero is reported with a standard error of zero`` () =
    let test = (availableMeasurement (measuredRun oneCandidate 100 (fun _ -> 0))).byCorrelation.Head.test
    Assert.Equal((0.0, 0.0), (test.bankrupt.share, test.bankrupt.standardError))

// N = 1,024 so the two-standard-error boundary is exact in binary: a share of 512 / 1,024 = 0.5 has standard error
// √(0.25 / 1,024) = 1/64, two of them 1/32 = 0.03125.
let private boundaryInputs (maxFailureRate: float) (minStressFree: float) =
    { oneCandidate with
        lives = 1024
        maxFailureRate = maxFailureRate
        minStressFreeShare = minStressFree }

// Validation Lives all fine from 100 (bankrupt below). Test Lives from 100: n ≤ bankruptCount corr bankrupt, then
// n ≤ notStressFree corr stressed (neither bankrupt nor Stress-free), the rest fine.
let private boundaryRun (inputs: FiTestInputs) (testBankrupt: float -> int) (testStressed: float -> int) =
    let outcome (request: LifeRequest) =
        if isReplay request then fine
        elif testedAmount request < 100.0 then bankrupt
        elif isFrom Validation request then fine
        elif request.n <= testBankrupt request.scope.stockBondCorrelation then bankrupt
        elif request.n <= testStressed request.scope.stockBondCorrelation then stressed
        else fine
    availableMeasurement (run inputs outcome |> fst)

let private bankruptVerdicts (m: RequirementMeasurement) =
    m.byCorrelation |> List.map (fun x -> x.testVerdict.bankruptShareFailing), m.testShareFailing

let private stressFreeVerdicts (m: RequirementMeasurement) =
    m.byCorrelation |> List.map (fun x -> x.testVerdict.stressFreeShareFailing), m.testShareFailing

[<Fact>]
let ``REQ-MC-12.6 a test bankrupt share above the maximum failure rate by more than two of its standard errors is reported as failing`` () =
    // Maximum 0.46875 = 0.5 − 1/32. 513 bankrupt: 0.500977 − 0.46875 = 0.032227 > 2 × 0.015625 (its standard error
    // √(0.500977 × 0.499023 / 1,024) = 0.015625 to six places).
    let m = boundaryRun (boundaryInputs 0.46875 0.0) (fun _ -> 513) (fun _ -> 0)
    Assert.Equal(([ true; true ], true), bankruptVerdicts m)

[<Fact>]
let ``REQ-MC-12.6 a test bankrupt share above the maximum failure rate by exactly two of its standard errors is not reported as failing`` () =
    // 512 bankrupt: 0.5 − 0.46875 = 0.03125 = exactly two standard errors.
    let m = boundaryRun (boundaryInputs 0.46875 0.0) (fun _ -> 512) (fun _ -> 0)
    Assert.Equal(([ false; false ], false), bankruptVerdicts m)

[<Fact>]
let ``REQ-MC-12.6 a test Stress-free share below the configured share by more than two of its standard errors is reported as failing`` () =
    // Configured 0.53125 = 0.5 + 1/32, any bankrupt share allowed. 511 Stress-free of 1,024 (513 stressed):
    // 0.53125 − 0.499023 = 0.032227 > 0.03125.
    let m = boundaryRun (boundaryInputs 1.0 0.53125) (fun _ -> 0) (fun _ -> 513)
    Assert.Equal(([ true; true ], true), stressFreeVerdicts m)

[<Fact>]
let ``REQ-MC-12.6 a test Stress-free share below the configured share by exactly two of its standard errors is not reported as failing`` () =
    // 512 Stress-free: 0.53125 − 0.5 = 0.03125, exactly two standard errors.
    let m = boundaryRun (boundaryInputs 1.0 0.53125) (fun _ -> 0) (fun _ -> 512)
    Assert.Equal(([ false; false ], false), stressFreeVerdicts m)

[<Fact>]
let ``REQ-MC-12.6 a test share missing its threshold by more than two standard errors under the first correlation value only is reported as failing`` () =
    // 513 test Lives bankrupt under −0.3 (failing), 512 under 0.3 (exactly two standard errors, not failing).
    let m = boundaryRun (boundaryInputs 0.46875 0.0) (fun corr -> if corr < 0.0 then 513 else 512) (fun _ -> 0)
    Assert.Equal(([ true; false ], true), bankruptVerdicts m)

[<Fact>]
let ``REQ-MC-12.6 a test share missing its threshold by more than two standard errors under the second correlation value only is reported as failing`` () =
    let m = boundaryRun (boundaryInputs 0.46875 0.0) (fun corr -> if corr < 0.0 then 512 else 513) (fun _ -> 0)
    Assert.Equal(([ false; true ], true), bankruptVerdicts m)

[<Fact>]
let ``REQ-MC-12.6 REQ-MC-14.1 the median Years Short is the inclusive-interpolation median over the bankrupt Lives only, Lives reaching the Horizon left out`` () =
    // From 200, test Lives 1 to 4 are bankrupt with 1.0, 2.0, 3.0 and 10.0 Years Short; the other 996 reach the
    // Horizon. Median of 1, 2, 3, 10 = (2 + 3) / 2 = 2.5 (with the 996 zeros it would be 0).
    let yearsShort = [| 1.0; 2.0; 3.0; 10.0 |]
    let outcome (request: LifeRequest) =
        if isReplay request then fine
        elif testedAmount request < 200.0 then bankrupt
        elif isFrom Test request && request.n <= 4 then bankruptAt (m 2050 1) yearsShort.[request.n - 1]
        else fine
    let measurement = availableMeasurement (run oneCandidate outcome |> fst)
    Assert.Equal<float option list>([ Some 2.5; Some 2.5 ], measurement.byCorrelation |> List.map (fun x -> x.test.medianYearsShortAmongBankrupt))

[<Fact>]
let ``REQ-MC-12.6 REQ-MC-14.1 with no bankrupt Life the median Years Short is reported as none, not zero`` () =
    let measurement = availableMeasurement (measuredRun oneCandidate 0 (fun _ -> 0))
    Assert.Equal<float option list>(
        [ None; None; None; None ],
        measurement.byCorrelation |> List.collect (fun x -> [ x.validation.medianYearsShortAmongBankrupt; x.test.medianYearsShortAmongBankrupt ]))

// =============================================================================
// REQ-MC-12.1 — configured candidate months (follow-up build)
// =============================================================================

// The exemplar with search start 2031-03, search end 2032-10 and candidate months February, May and August, given out
// of order (8, 2, 5): by hand, the candidates are 2031-05, 2031-08, 2032-02, 2032-05 and 2032-08. March 2031 (the
// start) and October 2032 (the end) are not configured months.
let private configuredJson =
    edited
        [ put "test.searchStart" "\"2031-03\""
          put "test.searchEnd" "\"2032-10\""
          put "test.candidateMonths" "[ 8, 2, 5 ]" ]

let private configuredCandidates = [ m 2031 5; m 2031 8; m 2032 2; m 2032 5; m 2032 8 ]

[<Fact>]
let ``REQ-MC-12.1 with candidate months configured, the candidates are the first of every month from search start to search end whose month of the year is configured, and of no other month`` () =
    Assert.Equal<Month.Month list>(configuredCandidates, candidatesOf (exemplarStartState ()) configuredJson)

[<Fact>]
let ``REQ-MC-12.1 a search start whose month is not a configured candidate month is not a candidate, and the first candidate is the first configured month after it`` () =
    let check = Tests.Isolated.MonteCarlo.WorkingLife.Check()
    let candidates = candidatesOf (exemplarStartState ()) configuredJson
    check.True("2031-03, the search start, is not a candidate", not (candidates |> List.contains (m 2031 3)))
    check.True($"the first candidate is 2031-05; got {Month.toString candidates.Head}", (candidates.Head = m 2031 5))

[<Fact>]
let ``REQ-MC-12.1 a search end whose month is not a configured candidate month is not a candidate, and the last candidate is the last configured month before it`` () =
    let check = Tests.Isolated.MonteCarlo.WorkingLife.Check()
    let candidates = candidatesOf (exemplarStartState ()) configuredJson
    check.True("2032-10, the search end, is not a candidate", not (candidates |> List.contains (m 2032 10)))
    check.True($"the last candidate is 2032-08; got {Month.toString (List.last candidates)}", (List.last candidates = m 2032 8))

/// A Projection Life's record from the first candidate to the last, one entry for every month between (the record's
/// months are counted from its first candidate), the same figures in each.
let monthlyRecord (candidates: Month.Month list) (available: Month.Month -> float) (countable: Month.Month -> float) : ProjectionRecord =
    let first = List.head candidates
    let months = Month.monthsFrom first (List.last candidates) + 1
    let at f = Array.init months (fun k -> f (first |> Month.addMonths k) * 1.0<usd>)
    { firstCandidate = first
      availableFunds = at available
      countableWealth = at countable
      cumulativeInflation = Array.create months 1.0
      snapshot = SnapshotHandle 0 }

[<Fact>]
let ``REQ-MC-12.1 REQ-MC-12.4 with candidate months configured, the Run gives a Requirement or unreachable for each configured candidate and for no other month`` () =
    // The candidates the configuration gives, run through FiTest.run with stand-in Lives (grid 0 to 300 by 100). Each
    // candidate's Lives pass from their own threshold: 2031-05 from 100, 2031-08 from 200, 2032-02 never, 2032-05 from
    // 300, 2032-08 from 100. Any other month's Lives would pass from 0.
    let check = Tests.Isolated.MonteCarlo.WorkingLife.Check()
    let fromConfig = configuredJson |> candidatesOf (exemplarStartState ())
    let threshold (candidate: Month.Month) =
        if candidate = m 2031 5 then 100.0
        elif candidate = m 2031 8 then 200.0
        elif candidate = m 2032 2 then infinity
        elif candidate = m 2032 5 then 300.0
        elif candidate = m 2032 8 then 100.0
        else 0.0
    let result, stub =
        runWith
            (inputs fromConfig)
            (fun _ -> monthlyRecord fromConfig (fun _ -> 100.0) (fun _ -> 400.0))
            (fun request -> passesFrom (threshold request.candidate) request)
    let given =
        (mainGroup "A" result |> variant Baseline).candidateResults
        |> Array.toList
        |> List.map (fun c -> c.candidate, c.availableSearch.requirement, c.totalSearch.requirement)
    let expected =
        [ m 2031 5, reachable 100.0, reachable 100.0
          m 2031 8, reachable 200.0, reachable 200.0
          m 2032 2, Unreachable, Unreachable
          m 2032 5, reachable 300.0, reachable 300.0
          m 2032 8, reachable 100.0, reachable 100.0 ]
    check.True($"a Requirement for each configured candidate and no other; got %A{given}", (given = expected))
    let asked = stub.Retirements |> List.map _.candidate |> List.distinct |> List.sort
    check.True($"Lives asked for at the configured candidates only; got %A{asked}", (asked = configuredCandidates))

// ----- the banded grid and the two ceilings (fourth build, F4-1 and F4-2) -----

let private bandOf (step: float) (upTo: float option) : HouseholdConfig.GridBand =
    { step = step * 1.0<usdToday>; upTo = upTo |> Option.map (fun u -> u * 1.0<usdToday>) }

/// One candidate on the bands given, both ceilings at `ceiling`. The confirmation count is more than any grid here holds,
/// so where every amount passes the search tests every grid amount.
let private banded (bands: HouseholdConfig.GridBand list) (ceiling: float) : FiTestInputs =
    { oneCandidate with
        gridBands = bands
        gridCeiling = ceiling * 1.0<usdToday>
        availableCeiling = ceiling * 1.0<usdToday>
        confirmationCount = 20 }

/// Lives pass in the Available search from `available` (never when None) and in the Total search from `total`.
let private passesBySearch (available: float option) (total: float option) (request: LifeRequest) : RetirementOutcome =
    let from =
        match request.scope.searchKind with
        | AvailableSearch -> available
        | TotalSearch -> total
    match from with
    | _ when isReplay request -> fine
    | Some threshold when testedAmount request >= threshold -> fine
    | _ -> bankrupt

[<Fact>]
let ``REQ-MC-12.4 the grid's amounts are zero, then for each band its start plus each multiple of its step up to and including its end, then the ceiling, and no other amount`` () =
    let check = Check()
    // Bands of 50 to 200, 100 to 500, then 250; ceiling 1,000. By hand: 0; 50, 100, 150, 200; 300, 400, 500; 750; and
    // the ceiling 1,000 (the last band's 1,000 is the ceiling itself, not a second amount).
    let result, _ = run (banded [ bandOf 50.0 (Some 200.0); bandOf 100.0 (Some 500.0); bandOf 250.0 None ] 1000.0) (passesFrom 0.0)
    check.Equal("the amounts tested", [ [ 0.0; 50.0; 100.0; 150.0; 200.0; 300.0; 400.0; 500.0; 750.0; 1000.0 ] ], amountsSearched result)

[<Fact>]
let ``REQ-MC-12.4 a band starting at an end that is not a multiple of its own step takes its amounts as that start plus multiples of its step, not as multiples of its step`` () =
    let check = Check()
    // Bands of 30 to 100, then 40; ceiling 250. The first band: 30, 60, 90 (120 passes its end of 100). The second
    // starts at 100: 140, 180, 220 (not 120, 160, 200, 240, the multiples of 40). Then the ceiling.
    let result, _ = run (banded [ bandOf 30.0 (Some 100.0); bandOf 40.0 None ] 250.0) (passesFrom 0.0)
    check.Equal("the amounts tested", [ [ 0.0; 30.0; 60.0; 90.0; 140.0; 180.0; 220.0; 250.0 ] ], amountsSearched result)

[<Fact>]
let ``REQ-MC-12.4 no grid amount but the ceiling lies at or above the ceiling and no amount appears twice, even where a band's end equals or passes the ceiling`` () =
    let check = Check()
    // A band ending at the ceiling (300): 0, 100, 200, then 300 once; the later band gives nothing.
    let atCeiling, _ = run (banded [ bandOf 100.0 (Some 300.0); bandOf 50.0 None ] 300.0) (passesFrom 0.0)
    check.Equal("a band ending at the ceiling", [ [ 0.0; 100.0; 200.0; 300.0 ] ], amountsSearched atCeiling)
    // A band ending past the ceiling (500 against 250): 0, 100, 200, then 250; neither 300 nor the later band's amounts.
    let past, _ = run (banded [ bandOf 100.0 (Some 500.0); bandOf 50.0 None ] 250.0) (passesFrom 0.0)
    check.Equal("a band ending past the ceiling", [ [ 0.0; 100.0; 200.0; 250.0 ] ], amountsSearched past)
    // A band ending below the ceiling whose last step lands on its end and the next band's on the ceiling: no repeat.
    let landing, _ = run (banded [ bandOf 100.0 (Some 200.0); bandOf 50.0 None ] 300.0) (passesFrom 0.0)
    check.Equal("steps landing on an end and on the ceiling", [ [ 0.0; 100.0; 200.0; 250.0; 300.0 ] ], amountsSearched landing)

[<Fact>]
let ``REQ-MC-12.4 with two bands, a candidate that passes at every amount from one inside the second band has as its Requirement the least such second-band amount, not a multiple of the first band's step`` () =
    let check = Check()
    // Bands of 100 to 300, then 40; ceiling 500: 0, 100, 200, 300, 340, 380, 420, 460, 500. Lives pass from a tested
    // amount of 370 in both searches: the least passing amount is 380 (not 400, the first band's next multiple).
    let result, _ = run (banded [ bandOf 100.0 (Some 300.0); bandOf 40.0 None ] 500.0) (passesFrom 370.0)
    let r = (mainGroup "A" result |> baselineAt 0).candidateRequirement
    check.Equal("the Available Requirement", reachable 380.0, r.availableRequirement)
    check.Equal("the Total Requirement", reachable 380.0, r.totalRequirement)

[<Fact>]
let ``REQ-MC-12.4 an Available search failing at the Available ceiling reports the Available Requirement unreachable at the Available ceiling, and the candidate keeps its Total Requirement`` () =
    let check = Check()
    // The Available ceiling 200, the ceiling 300. Available-search Lives pass only from 300 (above the Available
    // ceiling), Total-search Lives from 200.
    let inputs = { oneCandidate with availableCeiling = 200.0<usdToday> }
    let result, _ = run inputs (passesBySearch (Some 300.0) (Some 200.0))
    let c = mainGroup "A" result |> baselineAt 0
    check.Equal("the Available Requirement", Unreachable, c.candidateRequirement.availableRequirement)
    // The search ran to the Available ceiling and failed there, under each correlation value.
    let lastPoints = c.availableSearch.searchesByCorrelation |> List.map (fun x -> float (Array.last x.points).amount, (Array.last x.points).passed)
    check.Equal("the Available search's last point", [ 200.0, false; 200.0, false ], lastPoints)
    check.Equal("the Total Requirement", reachable 200.0, c.candidateRequirement.totalRequirement)

[<Fact>]
let ``REQ-MC-12.4 a Total search failing at the ceiling reports the Total Requirement unreachable at the ceiling, and the candidate keeps its Available Requirement`` () =
    let check = Check()
    // The ceiling 300; Total-search Lives never pass, Available-search Lives pass from 100.
    let result, _ = run oneCandidate (passesBySearch (Some 100.0) None)
    let c = mainGroup "A" result |> baselineAt 0
    check.Equal("the Total Requirement", Unreachable, c.candidateRequirement.totalRequirement)
    let lastPoints = c.totalSearch.searchesByCorrelation |> List.map (fun x -> float (Array.last x.points).amount, (Array.last x.points).passed)
    check.Equal("the Total search's last point", [ 300.0, false; 300.0, false ], lastPoints)
    check.Equal("the Available Requirement", reachable 100.0, c.candidateRequirement.availableRequirement)

[<Fact>]
let ``REQ-MC-12.4 where the Projected Split's locked funds are zero, the one search runs to the ceiling and its Requirement is the Available Requirement when at or below the Available ceiling`` () =
    let check = Check()
    // Every Life holds 400 available of 400 countable: locked funds zero. The ceiling 300, the Available ceiling 200;
    // Lives pass from 200, at the Available ceiling itself.
    let cs = oneCandidate.candidates
    let inputs = { oneCandidate with availableCeiling = 200.0<usdToday> }
    let result, stub = runWith inputs (fun _ -> flatRecord cs 400.0 400.0 1.0) (passesFrom 200.0)
    let r = (mainGroup "A" result |> baselineAt 0).candidateRequirement
    // One search: its pairs run to the ceiling, wholly available; no Total-search Life is asked for. It tests 300, then
    // 100, the lower middle of 0 to 200, which fails, then 200.
    let asked = [ 100.0, 0.0; 200.0, 0.0; 300.0, 0.0 ]
    check.Equal("the one search's pairs, first correlation", asked, pairsAsked AvailableSearch inputs.firstCorrelation stub)
    check.Equal("the one search's pairs, second correlation", asked, pairsAsked AvailableSearch inputs.secondCorrelation stub)
    check.Equal("no Total-search Life", [], pairsAsked TotalSearch inputs.firstCorrelation stub)
    check.Equal("the Available Requirement", reachable 200.0, r.availableRequirement)
    check.Equal("the Total Requirement", reachable 200.0, r.totalRequirement)

[<Fact>]
let ``REQ-MC-12.4 where the Projected Split's locked funds are zero and the one search's Requirement is above the Available ceiling, the Available Requirement is unreachable at the Available ceiling and the Total Requirement is that Requirement`` () =
    let check = Check()
    // As above, Lives passing from 300: above the Available ceiling of 200.
    let cs = oneCandidate.candidates
    let inputs = { oneCandidate with availableCeiling = 200.0<usdToday> }
    let result, _ = runWith inputs (fun _ -> flatRecord cs 400.0 400.0 1.0) (passesFrom 300.0)
    let r = (mainGroup "A" result |> baselineAt 0).candidateRequirement
    check.Equal("the Available Requirement", Unreachable, r.availableRequirement)
    check.Equal("the Total Requirement", reachable 300.0, r.totalRequirement)

[<Fact>]
let ``REQ-MC-12.4 a candidate is reachable when both its Requirements are under both correlation values, and unreachable when either Requirement is unreachable under either value`` () =
    let check = Check()
    // Reachable: a position at least both Requirements meets it. Unreachable: no position does, however large.
    let large: TodayPosition = { availableToday = 1.0e12<usdToday>; countableToday = 1.0e12<usdToday> }
    let requirementUnder (outcome: LifeRequest -> RetirementOutcome) =
        let result, _ = run oneCandidate outcome
        (mainGroup "A" result |> baselineAt 0).candidateRequirement
    let both = requirementUnder (passesFrom 100.0)
    check.Equal("both reachable", { availableRequirement = reachable 100.0; totalRequirement = reachable 100.0 }, both)
    check.True("a position at both Requirements meets a reachable candidate", meets both { availableToday = 100.0<usdToday>; countableToday = 100.0<usdToday> })
    // The Available search fails everywhere under the second correlation value only.
    let availableSecond =
        requirementUnder (fun request ->
            if request.scope.searchKind = AvailableSearch && request.scope.stockBondCorrelation > 0.0 && not (isReplay request) then bankrupt
            else passesFrom 100.0 request)
    check.Equal("the Available Requirement unreachable under +0.3", { availableRequirement = Unreachable; totalRequirement = reachable 100.0 }, availableSecond)
    check.True("no position meets it", not (meets availableSecond large))
    // The Total search fails everywhere under the first correlation value only.
    let totalFirst =
        requirementUnder (fun request ->
            if request.scope.searchKind = TotalSearch && request.scope.stockBondCorrelation < 0.0 && not (isReplay request) then bankrupt
            else passesFrom 100.0 request)
    check.Equal("the Total Requirement unreachable under −0.3", { availableRequirement = reachable 100.0; totalRequirement = Unreachable }, totalFirst)
    check.True("no position meets it", not (meets totalFirst large))

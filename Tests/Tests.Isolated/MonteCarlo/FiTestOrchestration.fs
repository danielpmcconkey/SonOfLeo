module Tests.Isolated.MonteCarlo.FiTestOrchestration

open NodaTime
open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.FiTest
open Business.FinancialServices.MonteCarlo.Requirement
open Business.FinancialServices.MonteCarlo.Scopes
open Tests.Helpers.MonteCarloExemplar
open Tests.Isolated.MonteCarlo.HouseholdConfiguration
open Tests.Isolated.MonteCarlo.FiTestStubs

// The orchestration of the financial independence test through FiTest.run with stand-in Lives (FiTestStubs): the
// correlations and Assumption Sets (REQ-MC-12.2, 12.11), the number of Lives (REQ-MC-12.6), retiring now (REQ-MC-12.10),
// the sensitivities and alternate rules sets (REQ-MC-12.12, 4.5) and the approximation check (REQ-MC-12.13). What a
// Life does with its request is the Life's (slice 10). Expected values are worked by hand in the comments.

/// Lives pass from `threshold` when `applies` holds of the request, and from 200 otherwise.
let private passesFromWhen (applies: LifeRequest -> bool) (threshold: float) (request: LifeRequest) =
    passesFrom (if applies request then threshold else 200.0) request

let private requirementsOf (results: CandidateResult[]) =
    results |> Array.map (fun c -> c.candidateRequirement) |> Array.toList

let private both (amount: float) =
    { availableRequirement = reachable amount
      totalRequirement = reachable amount }

let private curve (result: FiTestResult) = result.curve |> Array.toList

let private groupOf (kind: GroupKind) (rules: string) (result: FiTestResult) =
    result.groups |> List.find (fun g -> g.group.kind = kind && g.group.rulesVersion = rules)

// =============================================================================
// REQ-MC-12.2 — each correlation value, each Assumption Set
// =============================================================================

[<Fact>]
let ``REQ-MC-12.2 a candidate's pass verdict is reported under each configured correlation value, each judged on that value's own Lives, so two values with different outcomes give different verdicts`` () =
    // Lives pass from 100 under −0.3 and from 200 under 0.3: grid 0, 100, 200, 300. Both searches test 300 and then 100;
    // the first then tests 0, and 200 to confirm 100; the second tests 200, and never 0.
    let result, _ = run oneCandidate (passesFromWhen (fun r -> r.scope.stockBondCorrelation < 0.0) 100.0)
    let searches = (mainGroup "A" result |> baselineAt 0).availableSearch.searchesByCorrelation
    Assert.Equal<(float * (float * bool) list) list>(
        [ -0.3, [ 0.0, false; 100.0, true; 200.0, true; 300.0, true ]
          0.3, [ 100.0, false; 200.0, true; 300.0, true ] ],
        searches |> List.map (fun s -> s.searchCorrelation, s.points |> Array.map (fun p -> float p.amount, p.passed) |> Array.toList))

[<Fact>]
let ``REQ-MC-12.2 no two (Assumption Set, correlation value) pairs share Futures or Projection Lives: the two correlation values' Futures differ, and each set's Lives are simulated under that set's assumptions`` () =
    let check = Tests.Isolated.MonteCarlo.WorkingLife.Check()
    // The real Life runner on RetirementLife.fs's plain household. Future 3 of the Validation set under each of the
    // four (Assumption Set, correlation) pairs, Vanguard and J.P. Morgan at -0.3 and 0.3, generated here from the set and
    // correlation: no two alike (the bond returns differ between any two; under one set the two correlations may share
    // the stock draws). The runner's Projection Life 3 under each pair is the Projection Life lived here on
    // that pair's own Future, and differs from every other pair's; its Retirement Life 3 under J.P. Morgan is the
    // Life lived on J.P. Morgan's Future, judged under J.P. Morgan's assumptions, not Vanguard's.
    let RL = Tests.Isolated.MonteCarlo.RetirementLife.runnerContext
    let ctx = RL ()
    let orFail r = Tests.Isolated.MonteCarlo.WorkingLife.orFail r
    let pairs = [ "Vanguard", -0.3; "Vanguard", 0.3; "J.P. Morgan", -0.3; "J.P. Morgan", 0.3 ]
    let scopeOf (set, correlation) = Tests.Isolated.MonteCarlo.RetirementLife.scopeFor ctx set correlation
    let futureOf (set, correlation) =
        LifeRunner.futureFor ctx (Tests.Isolated.MonteCarlo.RetirementLife.setNamed set) (scopeOf (set, correlation)) Validation 3 |> orFail
    let futures = pairs |> List.map futureOf
    for i in 0 .. pairs.Length - 1 do
        for j in i + 1 .. pairs.Length - 1 do
            let a, _ = futures[i]
            let b, _ = futures[j]
            check.True(sprintf "%A and %A have different Futures" pairs[i] pairs[j], (a <> b && a.bondTotal <> b.bondTotal))
    let runner = LifeRunner.create (Tests.Isolated.MonteCarlo.RetirementLife.runnerInputsFor ctx)
    let records =
        pairs
        |> List.map (fun p -> runner.RunProjection { scope = scopeOf p; futureSet = Validation; n = 3 } |> orFail)
    for i in 0 .. pairs.Length - 1 do
        let future, tables = futures[i]
        let own = (ProjectionLife.run ctx future tables 3 |> orFail).record
        check.True(sprintf "%A's Projection Life 3 is lived on its own Future" pairs[i], (records[i] = own))
        for j in i + 1 .. pairs.Length - 1 do
            check.True(sprintf "%A and %A have different Projection Lives" pairs[i] pairs[j], (records[i] <> records[j]))
    let candidate = Month.create 2027 6
    let pair = Pair(200000.0<usdToday>, 300000.0<usdToday>)
    let lived (set: string) (future: Future, tables: FutureTables) =
        let snapshot =
            let output = ProjectionLife.run ctx future tables 3 |> orFail
            output.snapshots[Month.monthsFrom output.record.firstCandidate candidate]
        Tests.Isolated.MonteCarlo.RetirementLife.lifeOnFuture ctx (Tests.Isolated.MonteCarlo.RetirementLife.setNamed set) future tables snapshot candidate pair
    let byRunner = runner.RunRetirement(Tests.Isolated.MonteCarlo.RetirementLife.requestFor (scopeOf pairs[2]) 3 candidate pair) |> orFail
    check.True("J.P. Morgan's Retirement Life 3 is lived on its Future under its assumptions", (byRunner = lived "J.P. Morgan" futures[2]))
    check.True("and is not the Life on Vanguard's Future", (byRunner <> lived "Vanguard" futures[0]))

// =============================================================================
// REQ-MC-12.6 — the number of Lives
// =============================================================================

[<Fact>]
let ``REQ-MC-12.6 a configured N of 999 fails the Run naming the number of Lives, before any Life is simulated`` () =
    let stub = StubRunner(defaultProjection oneCandidate.candidates, passesFrom 0.0)
    match FiTest.run { oneCandidate with lives = 999 } stub 2 LongestFirst with
    | Error(FutureSetLivesBelowMinimum 999) -> Assert.Equal((0, 0), (stub.Projections.Length, stub.Retirements.Length))
    | Error e -> Assert.Fail $"Wrong error. {e}"
    | Ok _ -> Assert.Fail "Expected failure; got success"

// Each Future set's numbers n, per scope and Future set, as the Projection Lives were asked for.
let private projectionNumbers (stub: StubRunner) =
    stub.Projections
    |> List.groupBy (fun r -> r.scope, r.futureSet)
    |> List.map (fun (_, rs) -> rs |> List.map (fun r -> r.n) |> List.sort)
    |> List.distinct

[<Fact>]
let ``REQ-MC-12.6 a configured N of 1,000 is accepted and each Future set has exactly 1,000 Futures`` () =
    let result, stub = run oneCandidate (passesFrom 0.0)
    Assert.NotEmpty(result.groups)
    Assert.Equal<int list list>([ [ 1..1000 ] ], projectionNumbers stub)
    let retirementNumbers = stub.Retirements |> List.filter (isReplay >> not) |> List.map (fun r -> r.n) |> List.distinct |> List.sort
    Assert.Equal<int list>([ 1..1000 ], retirementNumbers)

[<Fact>]
let ``REQ-MC-12.6 each Future set has exactly the configured N Futures and each candidate and tested pair exactly N Lives`` () =
    // N = 1,200. Lives pass from 200, so the Available Requirement's pair is (200, 300); at it the test Future set's
    // Lives (measured, under each correlation) are n = 1 to 1,200, each once.
    let inputs = { oneCandidate with lives = 1200 }
    let _, stub = run inputs (passesFrom 200.0)
    Assert.Equal<int list list>([ [ 1..1200 ] ], projectionNumbers stub)
    let atRequirement correlation =
        stub.Retirements
        |> List.filter (fun r ->
            isFrom Test r
            && r.scope.variant = Baseline
            && r.scope.searchKind = AvailableSearch
            && r.scope.stockBondCorrelation = correlation
            && r.pair = Pair(200.0<usdToday>, 300.0<usdToday>))
        |> List.map (fun r -> r.n)
        |> List.sort
    Assert.Equal<int list list>([ [ 1..1200 ]; [ 1..1200 ] ], [ atRequirement -0.3; atRequirement 0.3 ])

// =============================================================================
// REQ-MC-12.10 — retiring now
// =============================================================================

// The exemplar's as-of date is 2026-12-15, so the first of the month after it is 2027-01-01.
let private now = m 2027 1

let private nowInputs = inputs [ now ]

let private retiringNow (request: LifeRequest) = request.pair = Unrescaled && request.candidate = now

[<Fact>]
let ``REQ-MC-12.10 when the first of the month after the as-of date is a candidate, the Run retires each Projection Life there from its own state, not rescaled`` () =
    let _, stub = run nowInputs (passesFrom 0.0)
    let asked =
        stub.Retirements
        |> List.filter (fun r -> retiringNow r && not (isReplay r))
        |> List.groupBy (fun r -> r.scope.stockBondCorrelation, r.source)
        |> List.map (fun (key, rs) -> key, rs |> List.map (fun r -> r.n) |> List.distinct |> List.sort)
        |> List.sort
    let expected =
        [ for c in [ -0.3; 0.3 ] do
              for set in [ Validation; Test ] -> (c, FromFutureSet set), [ 1..1000 ] ]
        |> List.sort
    Assert.Equal<((float * FutureSource) * int list) list>(expected, asked)

[<Fact>]
let ``REQ-MC-12.10 when the first of the month after the as-of date is not a candidate, the Run makes no retire-now test`` () =
    let result, stub = run (inputs [ m 2027 2; m 2027 3 ]) (passesFrom 0.0)
    Assert.Equal<PresentPosition option list>([ None; None ], result.groups |> List.map (fun g -> g.presentPosition))
    Assert.Empty(stub.Retirements |> List.filter (fun r -> r.candidate = now))

[<Fact>]
let ``REQ-MC-12.10 an as-of date on the first of a month makes the first of the next month the retire-now candidate`` () =
    // As of 2026-12-01: the first of the month after it is 2027-01-01, not 2026-12-01 itself.
    let startState = StartState.create (LocalDate(2026, 12, 1)) persons investmentAccounts cashAccounts liabilities properties |> mustStartState
    let h = exemplarJson |> readOn startState |> Result.defaultWith (fun e -> failwith (e.ToMessage()))
    let fromConfig = FiTest.inputsFrom h "current" [] ruleOf55Age (inventedHistory 1200) |> Result.defaultWith (fun e -> failwith $"{e}")
    let inputs =
        { oneCandidate with
            household = h
            asOfMonth = fromConfig.asOfMonth
            candidates = [ m 2026 12; m 2027 1 ] }
    let result, _ = run inputs (passesFrom 0.0)
    let present = (mainGroup "A" result).presentPosition |> Option.map (fun p -> p.presentCandidate)
    Assert.Equal(Some now, present)

// Retiring-now Lives: validation n ≤ validationBankrupt correlation, test n ≤ testBankrupt correlation, are bankrupt.
let private nowRun (inputs: FiTestInputs) (validationBankrupt: string -> float -> int) (testBankrupt: string -> float -> int) =
    let outcome (request: LifeRequest) =
        if retiringNow request && not (isReplay request) then
            let limit = if isFrom Validation request then validationBankrupt else testBankrupt
            if request.n <= limit request.scope.assumptionSet request.scope.stockBondCorrelation then bankrupt else fine
        else
            passesFrom 0.0 request
    run inputs outcome |> fst

let private verdicts (group: GroupResult) =
    group.presentPosition
    |> Option.map (fun p -> p.presentByCorrelation |> List.map (fun c -> c.presentCorrelation, c.validationPasses, c.testPasses))

[<Fact>]
let ``REQ-MC-12.10 the retire-now verdict is the REQ-MC-12.2 pass rule applied to the retire-now Lives, failing when their bankrupt share exceeds the maximum failure rate`` () =
    // Under −0.3, 100 of 1,000 bankrupt (0.1, the maximum): passes. Under 0.3, 101: fails. Test Lives all fine.
    let result = nowRun nowInputs (fun _ c -> if c < 0.0 then 100 else 101) (fun _ _ -> 0)
    Assert.Equal(Some [ -0.3, true, true; 0.3, false, true ], mainGroup "A" result |> verdicts)

[<Fact>]
let ``REQ-MC-12.10 the retire-now verdict is reported separately for the validation and test sets, each from that set's own Lives`` () =
    // Validation 100 bankrupt (passes), test 101 (fails).
    let result = nowRun nowInputs (fun _ _ -> 100) (fun _ _ -> 101)
    let present = (mainGroup "A" result).presentPosition.Value
    Assert.Equal<(bool * int * bool * int) list>(
        [ true, 100, false, 101; true, 100, false, 101 ],
        present.presentByCorrelation
        |> List.map (fun c -> c.validationPasses, c.presentValidation.bankrupt.count, c.testPasses, c.presentTest.bankrupt.count))

[<Fact>]
let ``REQ-MC-12.10 a retire-now verdict is reported for every Assumption Set under each correlation value`` () =
    // Set A's retiring-now Lives all fine; set B's 101 bankrupt on both Future sets.
    let inputs = { nowInputs with assumptionSets = [ "A"; "B" ] }
    let bankruptIn set _ = if set = "B" then 101 else 0
    let result = nowRun inputs bankruptIn bankruptIn
    Assert.Equal(Some [ -0.3, true, true; 0.3, true, true ], mainGroup "A" result |> verdicts)
    Assert.Equal(Some [ -0.3, false, false; 0.3, false, false ], mainGroup "B" result |> verdicts)

[<Fact>]
let ``REQ-MC-12.10 the retire-now replays start from the median Life's own state at the candidate, not rescaled`` () =
    // Validation Projection Lives under the first correlation rank by n (Life n holds 1,000 n): the median is Life 500.
    // Every other Life set ranks the other way.
    let inputs = { nowInputs with replayStartMonths = [ m 1966 1; m 1973 1 ] }
    let cs = inputs.candidates
    let projection (r: ProjectionRequest) =
        let rank = if r.futureSet = Validation && r.scope.stockBondCorrelation < 0.0 then r.n else 1001 - r.n
        flatRecord cs (250.0 * float rank) (1000.0 * float rank) 1.0
    let _, stub = runWith inputs projection (passesFrom 0.0)
    let asked =
        stub.Retirements
        |> List.filter (fun r -> isReplay r && r.pair = Unrescaled)
        |> List.map (fun r -> r.n, r.candidate, r.source)
        |> List.sort
    Assert.Equal<(int * Month.Month * FutureSource) list>([ 500, now, Replay(m 1966 1); 500, now, Replay(m 1973 1) ], asked)

// =============================================================================
// REQ-MC-12.11 — which forecast decides
// =============================================================================

// Set A's Lives pass from 200, set B's from 100.
let private twoSets (deciding: string) =
    let inputs =
        { oneCandidate with
            assumptionSets = [ "A"; "B" ]
            decidingAssumptionSet = deciding }
    run inputs (passesFromWhen (fun r -> r.scope.assumptionSet = "B") 100.0) |> fst

[<Fact>]
let ``REQ-MC-12.11 the curve is the Requirement found under the Assumption Set the configuration names as deciding`` () =
    Assert.Equal<CandidateRequirement list>([ both 200.0 ], twoSets "A" |> curve)
    Assert.Equal<CandidateRequirement list>([ both 100.0 ], twoSets "B" |> curve)

[<Fact>]
let ``REQ-MC-12.11 each non-deciding Assumption Set's reported Requirement equals the curve that set would give were it named deciding`` () =
    let reported (set: string) (result: FiTestResult) = (variant Baseline (mainGroup set result)).candidateResults |> requirementsOf
    Assert.Equal<CandidateRequirement list>(twoSets "B" |> curve, twoSets "A" |> reported "B")
    Assert.Equal<CandidateRequirement list>(twoSets "A" |> curve, twoSets "B" |> reported "A")
    Assert.Equal<CandidateRequirement list>([ both 100.0 ], twoSets "A" |> reported "B")

// =============================================================================
// REQ-MC-12.12 and REQ-MC-4.5 — sensitivities and alternate rules sets
// =============================================================================

let private decidingVariant (v: ScopeVariant) (result: FiTestResult) =
    (variant v (mainGroup "A" result)).candidateResults |> requirementsOf

[<Fact>]
let ``REQ-MC-12.12 the scheduled-Social-Security Requirement is found from Lives receiving scheduled benefits, differing from the curve when scheduled and payable benefits differ`` () =
    // Lives asked for with scheduled benefits pass from 100; the others (payable) from 200.
    let result, _ = run oneCandidate (passesFromWhen (fun r -> r.scope.variant = ScheduledSocialSecurity) 100.0)
    Assert.Equal<CandidateRequirement list>([ both 100.0 ], decidingVariant ScheduledSocialSecurity result)
    Assert.Equal<CandidateRequirement list>([ both 200.0 ], curve result)

[<Fact>]
let ``REQ-MC-12.12 the spouse's-income Requirement is found from Lives receiving the spouse's income stream, differing from the curve when that income changes the outcomes`` () =
    let inputs = { oneCandidate with spouseIncomeConfigured = true }
    let result, _ = run inputs (passesFromWhen (fun r -> r.scope.variant = SpouseIncome) 100.0)
    Assert.Equal<CandidateRequirement list>([ both 100.0 ], decidingVariant SpouseIncome result)
    Assert.Equal<CandidateRequirement list>([ both 200.0 ], curve result)

// Projection Lives in the sensitivity hold 300 available of 400 (a split of 300 : 100); the others 100 of 400.
let private sensitivityRun (inputs: FiTestInputs) (inSensitivity: Scope -> bool) (threshold: float) =
    let cs = inputs.candidates
    let projection (r: ProjectionRequest) =
        if inSensitivity r.scope then flatRecord cs 300.0 400.0 1.0 else flatRecord cs 100.0 400.0 1.0
    runWith inputs projection (passesFromWhen (fun r -> inSensitivity r.scope) threshold)

let private splitOf (group: GroupResult) = group.splits |> Array.map (fun s -> float s.available, float s.locked) |> Array.toList

[<Fact>]
let ``REQ-MC-12.12 REQ-MC-4.5 under the deciding set the Requirement under each named alternate rules set is found from that sensitivity's own Projection Lives and Projected Split, differing from the curve when those differ`` () =
    let inputs = { oneCandidate with alternateRulesVersions = [ "alt" ] }
    let result, stub = sensitivityRun inputs (fun s -> s.rulesVersion = "alt") 100.0
    let alternate = groupOf AlternateRulesSensitivity "alt" result
    Assert.Equal<(float * float) list>([ 300.0, 100.0 ], splitOf alternate)
    Assert.Equal<(float * float) list>([ 100.0, 300.0 ], splitOf (mainGroup "A" result))
    Assert.Equal<CandidateRequirement list>([ both 100.0 ], (variant Baseline alternate).candidateResults |> requirementsOf)
    Assert.Equal<CandidateRequirement list>([ both 200.0 ], curve result)
    let alternateProjections = stub.Projections |> List.filter (fun r -> r.scope.rulesVersion = "alt")
    Assert.Equal<(string * int) list>(
        [ for c in 1..4 do for n in 1..1000 -> "A", n ] |> List.sort,
        alternateProjections |> List.map (fun r -> r.scope.assumptionSet, r.n) |> List.sort)

[<Fact>]
let ``REQ-MC-12.12 under the deciding set the Requirement with parameter uncertainty on is found from that sensitivity's own Projection Lives and Projected Split, under both correlation values, differing from the curve when those differ`` () =
    let result, _ = sensitivityRun oneCandidate (fun s -> s.variant = ParameterUncertainty) 100.0
    let uncertainty = groupOf ParameterUncertaintySensitivity "current" result
    Assert.Equal<(float * float) list>([ 300.0, 100.0 ], splitOf uncertainty)
    let c = (variant ParameterUncertainty uncertainty).candidateResults.[0]
    Assert.Equal<(float * float option) list>(
        [ -0.3, Some 100.0; 0.3, Some 100.0 ],
        c.availableSearch.searchesByCorrelation |> List.map (fun s -> s.searchCorrelation, s.result.leastPassing |> Option.map float))
    Assert.Equal(both 100.0, c.candidateRequirement)
    Assert.Equal<CandidateRequirement list>([ both 200.0 ], curve result)

[<Fact>]
let ``REQ-MC-12.12 the parameter-uncertainty sensitivity reports replay results, test-set shares and cliffs under both correlation values, as the curve's search does`` () =
    // With parameter uncertainty, Lives pass at 100 and 300 and are bankrupt at 0 and 200: Requirement 300, a cliff at
    // 200 under each correlation. One replay start month, passing. At 300 the test Lives are all fine: shares 0 and 1.
    let inputs = { oneCandidate with replayStartMonths = [ m 1966 1 ] }
    let outcome (r: LifeRequest) =
        if isReplay r then fine
        elif r.scope.variant = ParameterUncertainty then (if testedAmount r = 100.0 || testedAmount r = 300.0 then fine else bankrupt)
        else passesFrom 200.0 r
    let result, _ = run inputs outcome
    let search = (variant ParameterUncertainty (groupOf ParameterUncertaintySensitivity "current" result)).candidateResults.[0].availableSearch
    Assert.Equal<(float * float list) list>(
        [ -0.3, [ 200.0 ]; 0.3, [ 200.0 ] ],
        search.searchesByCorrelation |> List.map (fun s -> s.searchCorrelation, s.result.failingAbovePassing |> List.map float))
    let measurement = search.measurement.Value
    Assert.Equal<(float * float * float) list>(
        [ -0.3, 0.0, 1.0; 0.3, 0.0, 1.0 ],
        measurement.byCorrelation |> List.map (fun x -> x.measuredCorrelation, x.test.bankrupt.share, x.test.stressFree.share))
    Assert.Equal<(Month.Month * bool) list>([ m 1966 1, true ], measurement.replaysAtRequirement |> List.map (fun r -> r.startMonth, r.passed))

[<Fact>]
let ``REQ-MC-12.12 the sensitivities are run under the deciding set only`` () =
    let inputs =
        { oneCandidate with
            assumptionSets = [ "A"; "B" ]
            alternateRulesVersions = [ "alt" ]
            spouseIncomeConfigured = true }
    let _, stub = run inputs (passesFrom 100.0)
    let sensitive (s: Scope) = s.variant <> Baseline || s.rulesVersion <> "current"
    let sets =
        (stub.Retirements |> List.map (fun r -> r.scope)) @ (stub.Projections |> List.map (fun r -> r.scope))
        |> List.filter sensitive
        |> List.map (fun s -> s.variant, s.rulesVersion, s.assumptionSet)
        |> List.distinct
        |> List.sort
    Assert.Equal<(ScopeVariant * string * string) list>(
        [ Baseline, "alt", "A"; ScheduledSocialSecurity, "current", "A"; SpouseIncome, "current", "A"; ParameterUncertainty, "current", "A" ]
        |> List.sort,
        sets)

// Every sensitivity's Lives pass from 100; the current rules' payable Baseline Lives from 200.
let private everySensitivityPassesFrom100 (r: LifeRequest) =
    passesFromWhen (fun r -> r.scope.variant <> Baseline || r.scope.rulesVersion <> "current") 100.0 r

[<Fact>]
let ``REQ-MC-12.12 the curve is the same with every sensitivity as with none`` () =
    // Parameter uncertainty has no switch and runs in both; the others are named in one Run only.
    let none, _ = run oneCandidate everySensitivityPassesFrom100
    let every, _ =
        run { oneCandidate with alternateRulesVersions = [ "alt" ]; spouseIncomeConfigured = true } everySensitivityPassesFrom100
    Assert.Equal<CandidateRequirement list>([ both 200.0 ], curve none)
    Assert.Equal<CandidateRequirement list>([ both 200.0 ], curve every)

[<Fact>]
let ``REQ-MC-4.5 a Run naming an alternate rules set reports a Requirement under it beside the curve`` () =
    let result, _ = run { oneCandidate with alternateRulesVersions = [ "alt" ] } everySensitivityPassesFrom100
    let alternate = groupOf AlternateRulesSensitivity "alt" result
    Assert.Equal<CandidateRequirement list>([ both 100.0 ], (variant Baseline alternate).candidateResults |> requirementsOf)
    Assert.Equal<CandidateRequirement list>([ both 200.0 ], curve result)

[<Fact>]
let ``REQ-MC-4.5 the curve and every Assumption Set's Requirement are the same whether or not an alternate rules set is named`` () =
    // Set B's current-rules Lives pass from 300; A's from 200; the alternate rules' from 100.
    let inputs = { oneCandidate with assumptionSets = [ "A"; "B" ] }
    let outcome (r: LifeRequest) =
        let threshold =
            if r.scope.rulesVersion <> "current" then 100.0
            elif r.scope.assumptionSet = "B" then 300.0
            else 200.0
        passesFrom threshold r
    let requirements (result: FiTestResult) =
        curve result,
        [ "A"; "B" ] |> List.map (fun set -> (variant Baseline (mainGroup set result)).candidateResults |> requirementsOf)
    let without = run inputs outcome |> fst |> requirements
    let withAlternate = run { inputs with alternateRulesVersions = [ "alt" ] } outcome |> fst |> requirements
    Assert.Equal(([ both 200.0 ], [ [ both 200.0 ]; [ both 300.0 ] ]), without)
    Assert.Equal(without, withAlternate)

[<Fact>]
let ``REQ-MC-4.5 a Run naming two alternate rules sets reports a Requirement for each`` () =
    // Lives under alt1 pass from 100, under alt2 from 300.
    let inputs = { oneCandidate with alternateRulesVersions = [ "alt1"; "alt2" ] }
    let outcome (r: LifeRequest) =
        passesFrom (match r.scope.rulesVersion with
                    | "alt1" -> 100.0
                    | "alt2" -> 300.0
                    | _ -> 200.0) r
    let result, _ = run inputs outcome
    let reported rules = (variant Baseline (groupOf AlternateRulesSensitivity rules result)).candidateResults |> requirementsOf
    Assert.Equal<CandidateRequirement list list>([ [ both 100.0 ]; [ both 300.0 ] ], [ reported "alt1"; reported "alt2" ])

[<Fact>]
let ``REQ-MC-4.5 a Run naming no alternate rules set reports no alternate-rules Requirement`` () =
    let result, stub = run oneCandidate (passesFrom 100.0)
    Assert.Empty(result.groups |> List.filter (fun g -> g.group.kind = AlternateRulesSensitivity))
    Assert.Equal<string list>(
        [ "current" ],
        (stub.Retirements |> List.map (fun r -> r.scope.rulesVersion)) @ (stub.Projections |> List.map (fun r -> r.scope.rulesVersion))
        |> List.distinct)

// =============================================================================
// REQ-MC-12.13 — checking the approximation
// =============================================================================

// Two sets (A deciding), two candidates, grid 0 to 1,000,000 in 100,000s; Lives pass from 400,000, so each candidate's
// Requirement is 400,000 available and 400,000 total. Set A's test Projection Lives under −0.3: Life n holds
// 1,000 (1,001 − n) countable, half of it available; rank r is Life 1,001 − r, so the 10th, 50th and 90th percentile
// Lives (ranks 100, 500, 900) are Lives 901, 501 and 101, holding 100,000, 500,000 and 900,000 countable. Only Life 101
// (450,000 available, 900,000 countable) meets the Requirement. Every other Life set ranks by n.
let private approximationInputs =
    { inputs [ m 2030 7; m 2030 8 ] with
        assumptionSets = [ "A"; "B" ]
        gridBands = [ { step = 100000.0<usdToday>; upTo = None } ]
        gridCeiling = 1000000.0<usdToday>
        availableCeiling = 1000000.0<usdToday> }

let private approximationRun (percentileOutcome: int -> RetirementOutcome) =
    let cs = approximationInputs.candidates
    let projection (r: ProjectionRequest) =
        let deciding = r.scope.assumptionSet = "A" && r.futureSet = Test && r.scope.stockBondCorrelation < 0.0
        let countable = 1000.0 * float (if deciding then 1001 - r.n else r.n)
        flatRecord cs (countable / 2.0) countable 1.0
    let outcome (r: LifeRequest) = if r.pair = Unrescaled then percentileOutcome r.n else passesFrom 400000.0 r
    runWith approximationInputs projection outcome

[<Fact>]
let ``REQ-MC-12.13 the Lives retired at each candidate are exactly the 10th, 50th and 90th percentile Lives by countable wealth of the deciding set's test-set Projection Lives under the first correlation value`` () =
    let result, stub = approximationRun (fun _ -> fine)
    let expected = [ for c in [ m 2030 7; m 2030 8 ] do for p, n in [ 10, 901; 50, 501; 90, 101 ] -> c, p, n ]
    Assert.Equal<(Month.Month * int * int) list>(expected, result.approximation |> List.map (fun a -> a.approximationCandidate, a.percentile, a.life))
    let retired =
        stub.Retirements
        |> List.filter (fun r -> r.pair = Unrescaled)
        |> List.map (fun r -> r.scope.assumptionSet, r.scope.stockBondCorrelation, r.candidate, r.n)
        |> List.sort
    Assert.Equal<(string * float * Month.Month * int) list>(
        [ for c in [ m 2030 7; m 2030 8 ] do for n in [ 101; 501; 901 ] -> "A", -0.3, c, n ],
        retired)

[<Fact>]
let ``REQ-MC-12.13 each percentile Life is retired from its own state, not rescaled, on its own Future only`` () =
    // Each of Lives 901, 501 and 101 is asked for once per candidate, from its own state (not rescaled), on its own
    // Future (Test Future n) and no other.
    let _, stub = approximationRun (fun _ -> fine)
    let retired =
        stub.Retirements
        |> List.filter (fun r -> r.pair = Unrescaled)
        |> List.map (fun r -> r.candidate, r.n, r.source, r.pair)
        |> List.sort
    Assert.Equal<(Month.Month * int * FutureSource * TestedPair) list>(
        [ for c in [ m 2030 7; m 2030 8 ] do for n in [ 101; 501; 901 ] -> c, n, FromFutureSet Test, Unrescaled ],
        retired)

let private reportAt2030July (result: FiTestResult) =
    result.approximation
    |> List.filter (fun a -> a.approximationCandidate = m 2030 7)
    |> List.map (fun a -> a.percentile, a.life, a.lifeBankruptcy |> Option.map (fun b -> b.yearsShort), a.lifeStressFree, a.meetsRequirement)

[<Fact>]
let ``REQ-MC-12.13 each percentile Life is reported with whether it was bankrupt and its Years Short, whether it was Stress-free, and whether it meets the Requirement`` () =
    // Life 901 bankrupt with 12.5 Years Short; Life 501 not bankrupt and not Stress-free; Life 101 Stress-free.
    let outcome n =
        match n with
        | 901 -> bankruptAt (m 2060 1) 12.5
        | 501 -> stressed
        | _ -> fine
    let result, _ = approximationRun outcome
    Assert.Equal<(int * int * float option * bool * bool) list>(
        [ 10, 901, Some 12.5, false, false; 50, 501, None, false, false; 90, 101, None, true, true ],
        reportAt2030July result)

[<Fact>]
let ``REQ-MC-12.13 a percentile Life that meets the Requirement but goes bankrupt is reported as both`` () =
    // Life 101 meets the Requirement and is bankrupt with 3.0 Years Short.
    let result, _ = approximationRun (fun n -> if n = 101 then bankruptAt (m 2066 1) 3.0 else fine)
    Assert.Contains((90, 101, Some 3.0, false, true), reportAt2030July result)

[<Fact>]
let ``REQ-MC-12.13 a percentile Life that misses the Requirement but is Stress-free is reported as both`` () =
    // Life 901 (100,000 countable) misses the Requirement and is Stress-free.
    let result, _ = approximationRun (fun _ -> fine)
    Assert.Contains((10, 901, None, true, false), reportAt2030July result)

[<Fact>]
let ``REQ-MC-12.13 a percentile Life that meets the Requirement but is not Stress-free is reported as both`` () =
    // Life 101 meets the Requirement, is not bankrupt, and is not Stress-free.
    let result, _ = approximationRun (fun n -> if n = 101 then stressed else fine)
    Assert.Contains((90, 101, None, false, true), reportAt2030July result)

// =============================================================================
// REQ-MC-6.4 — the same results on any number of threads and in any order
// =============================================================================

// One thread; eight threads; and two shuffled task orders on eight and three threads.
let private schedules = [ 1, LongestFirst; 8, LongestFirst; 8, Shuffled 11UL; 3, Shuffled 29UL ]

/// Answers each Projection Life with `projection` and each Retirement Life with `retirement`, which may return an
/// error or throw.
type private ScriptedRunner(projection: ProjectionRequest -> ProjectionRecord, retirement: LifeRequest -> Result<RetirementOutcome, MonteCarloError>) =
    interface ILifeRunner with
        member _.runProjection request = Ok(projection request)
        member _.runRetirement request = retirement request

let private runUnder (inputs: FiTestInputs) (runner: ILifeRunner) (parallelism: int, order: TaskOrder) =
    FiTest.run inputs runner parallelism order

// Two candidates, the first the month after the as-of date (so the retire-now test runs), two Assumption Sets, an
// alternate rules set, the spouse's income and two qualifying replay start months: every phase of the Run.
let private everyPhase =
    { inputs [ m 2027 1; m 2027 2 ] with
        assumptionSets = [ "A"; "B" ]
        alternateRulesVersions = [ "alt" ]
        spouseIncomeConfigured = true
        replayStartMonths = [ m 1966 1; m 1996 1 ] }

// Projection Lives that differ by n, so the median and percentile Lives are particular Lives.
let private variedProjection (r: ProjectionRequest) =
    flatRecord everyPhase.candidates (float (r.n % 37) * 10.0 + 50.0) (float (r.n % 53) * 30.0 + 200.0) (1.0 + float (r.n % 5) * 0.01)

// Outcomes scattered over n, amount, correlation value, Future set, replay and Assumption Set: some bankrupt (with
// varied Years Short), some not Stress-free, some replays failing.
let private variedOutcome (r: LifeRequest) : RetirementOutcome =
    let amount =
        match r.pair with
        | Pair(available, locked) -> float (available + locked)
        | Unrescaled -> 0.0
    let source =
        match r.source with
        | FromFutureSet Validation -> 3
        | FromFutureSet _ -> 5
        | Replay start -> Month.year start
    let correlation = if r.scope.stockBondCorrelation < 0.0 then 1 else 2
    let set = if r.scope.assumptionSet = "B" then 17 else 0
    let h = (r.n * 7919 + int amount * 31 + correlation * 101 + source * 13 + set) % 97
    if isReplay r then
        if h < 3 then { fine with replayWindow = Some { windowEnd = m 2060 6; fundedRatioAtEndOfLivedWindow = 0.9 } } else fine
    elif h < (if amount < 300.0 then 12 else 4) then bankruptAt (m 2050 1) (float (h % 7) + 0.5)
    elif h < 20 then stressed
    else fine

[<Fact>]
let ``REQ-MC-6.4 a Run's results are identical on one thread, on eight threads and in two shuffled task orders`` () =
    let results =
        schedules
        |> List.map (fun schedule ->
            runUnder everyPhase (ScriptedRunner(variedProjection, variedOutcome >> Ok)) schedule
            |> Result.defaultWith (fun e -> failwith $"the Run failed: {e}"))
    let first = results.Head
    // The Run is not trivial: some candidate is reachable and some grid point fails.
    Assert.True(first.curve |> Array.exists (fun c -> c.totalRequirement <> Unreachable))
    Assert.True(first.groups |> List.exists (fun g -> g.variantResults |> List.exists (fun v -> v.candidateResults |> Array.exists (fun c -> c.availableSearch.searchesByCorrelation |> List.exists (fun s -> s.points |> Array.exists (fun p -> not p.passed))))))
    Assert.Equal<bool list>(List.replicate 3 true, results.Tail |> List.map (fun r -> r = first))

// Every Life fine except: Life 700 of the validation set under the first correlation value in the Available search at
// the grid amount 300 returns an error (when `withA`); Life 850 there in the Total search throws; Life 2 under the
// second correlation value returns an error. The Run's order puts the first correlation value before the second and,
// within it, Life 700 before Life 850.
let private failingAt (withA: bool) (r: LifeRequest) : Result<RetirementOutcome, MonteCarloError> =
    let first = r.scope.stockBondCorrelation < 0.0
    if withA && first && r.n = 700 && r.scope.searchKind = AvailableSearch && testedAmount r = 300.0 then
        Error(RulesRowNotFound "chosen failure A")
    elif first && r.n = 850 && r.scope.searchKind = TotalSearch then
        raise (System.InvalidOperationException "chosen throw T")
    elif not first && r.n = 2 then
        Error(RulesRowNotFound "chosen failure B")
    else
        Ok fine

let private errorsUnder (withA: bool) =
    schedules
    |> List.map (fun schedule ->
        match runUnder oneCandidate (ScriptedRunner(defaultProjection oneCandidate.candidates, failingAt withA)) schedule with
        | Ok _ -> None
        | Error e -> Some e)

[<Fact>]
let ``REQ-MC-6.4 a Run whose Lives fail in several tasks names the lowest-indexed failing Life's error on one thread, on eight threads and in two shuffled task orders`` () =
    Assert.Equal<MonteCarloError option list>(List.replicate 4 (Some(RulesRowNotFound "chosen failure A")), errorsUnder true)

[<Fact>]
let ``REQ-MC-6.4 when the lowest-indexed failing Life throws, the Run names that Life and the exception on one thread, on eight threads and in two shuffled task orders`` () =
    let named =
        errorsUnder false
        |> List.map (function
            | Some(LifeFailedUnexpectedly(life, message)) -> life.Contains "Validation Future 850" && life.Contains "TotalSearch", message
            | other -> false, $"{other}")
    Assert.Equal<(bool * string) list>(List.replicate 4 (true, "chosen throw T"), named)

// =============================================================================
// REQ-MC-9.2 — the Run's count of unsettled plans
// =============================================================================

[<Fact>]
let ``REQ-MC-9.2 the Run counts, for each Assumption Set, the plans and unsettled plans of every Retirement Life simulated under it`` () =
    // Two Assumption Sets, A (deciding) and B. Every Life made 4 plans; in B, Lives whose n ends in 3 left one unsettled
    // (n = 3, 23, 43, ... two). The counts are taken over every Retirement Life the stub was asked for, set by set.
    let unsettledOf (r: LifeRequest) =
        if r.scope.assumptionSet = "B" && r.n % 10 = 3 then (if r.n % 20 = 3 then 2 else 1) else 0
    let result, stub =
        run { oneCandidate with assumptionSets = [ "A"; "B" ] } (fun r ->
            { passesFrom 200.0 r with
                plans = 4
                unsettledPlans = unsettledOf r })
    let expected (set: string) =
        let lives = stub.Retirements |> List.filter (fun r -> r.scope.assumptionSet = set)
        { unsettledSet = set
          lives = int64 lives.Length
          livesWithUnsettledPlan = lives |> List.filter (fun r -> unsettledOf r > 0) |> List.length |> int64
          plans = 4L * int64 lives.Length
          unsettledPlans = lives |> List.sumBy unsettledOf |> int64 }
    Assert.Equal<UnsettledPlans list>([ expected "A"; expected "B" ], result.unsettledPlans)
    Assert.True(result.unsettledPlans[1].unsettledPlans > 0L, "B has unsettled plans")
    Assert.Equal(0L, result.unsettledPlans[0].unsettledPlans)

[<Fact>]
let ``REQ-MC-9.2 the Run's log gives each Assumption Set's count of unsettled plans, of its plans, and the Lives that had one`` () =
    let counts =
        [ { unsettledSet = "Vanguard"; lives = 1200L; livesWithUnsettledPlan = 3L; plans = 48000L; unsettledPlans = 4L }
          { unsettledSet = "BlackRock"; lives = 900L; livesWithUnsettledPlan = 0L; plans = 36000L; unsettledPlans = 0L } ]
    Assert.Equal<string list>(
        [ "Unsettled plans, Vanguard: 4 of 48000 plans, in 3 of 1200 Lives"
          "Unsettled plans, BlackRock: 0 of 36000 plans, in 0 of 900 Lives" ],
        Ui.InterfaceBridge.Routes.MonteCarloRoutes.unsettledPlansLines counts
    )

// =============================================================================
// REQ-MC-12.10 — the present-position candidate among configured months (follow-up build)
// =============================================================================

// The exemplar (as of 2026-12-15, so the first of the month after it is 2027-01-01) searched from 2027-01 to 2027-12
// with the candidate months given; the candidates are those the configuration gives (FiTest.inputsFrom), run with
// stand-in Lives.
let private configuredNow (months: string) =
    let json =
        edited
            [ put "test.searchStart" "\"2027-01\""
              put "test.searchEnd" "\"2027-12\""
              put "test.candidateMonths" months ]
    let h = json |> readOn (exemplarStartState ()) |> Result.defaultWith (fun e -> failwith (e.ToMessage()))
    let fromConfig = FiTest.inputsFrom h "current" [] ruleOf55Age (inventedHistory 1200) |> Result.defaultWith (fun e -> failwith $"{e}")
    let cs = fromConfig.candidates
    let record (_: ProjectionRequest) = Search.monthlyRecord cs (fun _ -> 100.0) (fun _ -> 400.0)
    let result, stub = runWith (inputs cs) record (passesFrom 0.0)
    cs, result, stub

[<Fact>]
let ``REQ-MC-12.10 REQ-MC-12.1 when the first of the month after the as-of date lies in the search range but its month is not a configured candidate month, the Run makes no retire-now test`` () =
    // Candidate months February and March: January 2027 lies in the range but is not a candidate.
    let check = Tests.Isolated.MonteCarlo.WorkingLife.Check()
    let candidates, result, stub = configuredNow "[ 2, 3 ]"
    check.True($"the candidates are 2027-02 and 2027-03; got %A{candidates}", (candidates = [ m 2027 2; m 2027 3 ]))
    check.True("no group has a present position", (result.groups |> List.forall (fun g -> g.presentPosition.IsNone)))
    check.Int(0, stub.Retirements |> List.filter (fun r -> r.candidate = now) |> List.length)

[<Fact>]
let ``REQ-MC-12.10 REQ-MC-12.1 when the first of the month after the as-of date is in a configured candidate month, the Run makes the retire-now test there`` () =
    // Candidate months January and April: January 2027 is a candidate, and every Projection Life is retired there
    // unrescaled, under each correlation on each Future set.
    let check = Tests.Isolated.MonteCarlo.WorkingLife.Check()
    let candidates, result, stub = configuredNow "[ 4, 1 ]"
    check.True($"the candidates are 2027-01 and 2027-04; got %A{candidates}", (candidates = [ now; m 2027 4 ]))
    let present = (mainGroup "A" result).presentPosition |> Option.map _.presentCandidate
    check.True($"the present position is at 2027-01; got %A{present}", (present = Some now))
    let asked =
        stub.Retirements
        |> List.filter (fun r -> retiringNow r && not (isReplay r))
        |> List.groupBy (fun r -> r.scope.stockBondCorrelation, r.source)
        |> List.map (fun (key, rs) -> key, rs |> List.map (fun r -> r.n) |> List.distinct |> List.sort)
        |> List.sort
    let expected =
        [ for c in [ -0.3; 0.3 ] do
              for set in [ Validation; Test ] -> (c, FromFutureSet set), [ 1..1000 ] ]
        |> List.sort
    check.True("every Projection Life retired at 2027-01 unrescaled under each correlation and Future set", (asked = expected))

module Tests.Isolated.MonteCarlo.UnitOrder

// The order a Run's units run in (REQ-MC-13.8), and that the order never changes a result (REQ-MC-13.6's
// identity under any order). Named from the spec alone (names/f2-names.md).
//
// The order is read from the Run's own list of its units (FiTest.unitsOf), each unit described by what it is for: its
// kind (candidate, measurement, present position, last), the set it belongs to (an Assumption Set's main search or a
// sensitivity, named by kind, rules set, Assumption Set and variant), its correlation value and its candidate. The
// inputs are the stand-in Run's (FiTestStubs.inputs): correlations -0.3 then 0.3, the as-of month 2026-12, so 2027-01
// is the present-position candidate when it is a candidate. Every expected order is written out by hand from the spec.

open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.FiTest
open Business.FinancialServices.MonteCarlo.Scopes
open Business.FinancialServices.MonteCarlo.UnitOrder
open Tests.Isolated.MonteCarlo.FiTestStubs

/// Numbers a test's assertions in the order it makes them; with MC_PERTURB=n set, the n-th has its expected value
/// perturbed (or its condition negated), so each can be seen to fail (names/f2-seen-to-fail.md).
type private Check() =
    let perturbAt =
        match System.Environment.GetEnvironmentVariable "MC_PERTURB" with
        | null
        | "" -> 0
        | s -> int s
    let mutable n = 0
    let next () =
        n <- n + 1
        n = perturbAt
    member _.Equal<'T>(expected: 'T, actual: 'T, perturb: 'T -> 'T) =
        let e = if next () then perturb expected else expected
        Assert.Equal<'T>(e, actual)
    member _.True(message: string, condition: bool) =
        let c = if next () then not condition else condition
        Assert.True(c, message)

/// A set of a Run's units, as the spec speaks of it.
type private SetName =
    { setKind: string
      rules: string
      assumptionSet: string
      variant: ScopeVariant }

type private UnitKind =
    | Candidate
    | Measurement
    | Present
    | Last

/// A unit, described without the Run's indices: its kind, set, correlation value (as configured) and candidate.
type private Described =
    { kind: UnitKind
      set: SetName option
      correlation: float option
      candidate: Month.Month option }

let private describe (inputs: FiTestInputs) (key: UnitKey) : Described =
    let groups = groupsOfRun inputs |> List.toArray
    let candidates = inputs.candidates |> List.toArray
    let correlations = [| inputs.firstCorrelation; inputs.secondCorrelation |]
    let setOf (s: RunSet) =
        let group = groups.[s.groupIndex]
        let kind =
            match group.kind with
            | MainSearch -> "main"
            | AlternateRulesSensitivity -> "alternate rules"
            | ParameterUncertaintySensitivity -> "parameter uncertainty"
        Some
            { setKind = kind
              rules = group.rulesVersion
              assumptionSet = group.assumptionSet
              variant = group.searchedVariants.[s.variantIndex] }
    match key with
    | CandidateUnit(s, c, k) -> { kind = Candidate; set = setOf s; correlation = Some correlations.[c]; candidate = Some candidates.[k] }
    | MeasurementUnit(s, c, k) -> { kind = Measurement; set = setOf s; correlation = Some correlations.[c]; candidate = Some candidates.[k] }
    | PresentUnit(s, c) -> { kind = Present; set = setOf s; correlation = Some correlations.[c]; candidate = None }
    | FinalUnit -> { kind = Last; set = None; correlation = None; candidate = None }

let private orderOf (inputs: FiTestInputs) : Described list = unitsOf inputs |> List.map (describe inputs)

let private first = -0.3
let private second = 0.3

let private mainOf (set: string) = { setKind = "main"; rules = "current"; assumptionSet = set; variant = Baseline }

let private months (fromMonth: Month.Month) (count: int) = List.init count (fun i -> fromMonth |> Month.addMonths i)

/// Every set a Run can hold: three Assumption Sets configured B, A, C with A deciding, two alternate rules sets, the
/// spouse's income; two candidates, 2027-01 (the present-position candidate) and 2027-02.
let private everySet =
    { inputs [ m 2027 1; m 2027 2 ] with
        decidingAssumptionSet = "A"
        assumptionSets = [ "B"; "A"; "C" ]
        alternateRulesVersions = [ "alt-1"; "alt-2" ]
        spouseIncomeConfigured = true }

/// The order's consecutive runs of units of one set under one correlation value, each named (set, value). A
/// measurement unit needs both values' candidate units, so it is counted with the second value; the last unit is its
/// own run, named by no set.
let private blocks (order: Described list) : (SetName option * float option) list =
    order
    |> List.map (fun u ->
        match u.kind with
        | Measurement -> u.set, Some second
        | _ -> u.set, u.correlation)
    |> List.fold (fun acc label ->
        match acc with
        | last :: _ when last = label -> acc
        | _ -> label :: acc) []
    |> List.rev

[<Fact>]
let ``REQ-MC-13.8 the deciding Assumption Set's units under the first correlation value run before any unit of another set or correlation value`` () =
    let check = Check()
    let order = orderOf everySet
    let decidingFirst (u: Described) = u.set = Some(mainOf "A") && u.correlation = Some first && u.kind <> Measurement
    // The deciding set's units under the first value: its two candidate units and its present-position unit.
    check.Equal(3, order |> List.filter decidingFirst |> List.length, (+) 1)
    // They are the order's first three units: no unit of another set or value comes before any of them.
    check.Equal<Described list>(order |> List.filter decidingFirst, order |> List.take 3, List.rev)

[<Fact>]
let ``REQ-MC-13.8 within the deciding set under the first correlation value, the candidates run every 12th counted from the first, then every 6th not yet run, then every 3rd not yet run, then the rest, each pass in date order`` () =
    // 36 candidates, every month of 2030 to 2032.
    let candidates = months (m 2030 1) 36
    let inputs = { inputs candidates with alternateRulesVersions = [] }
    let ran =
        orderOf inputs
        |> List.filter (fun u -> u.kind = Candidate && u.set = Some(mainOf "A") && u.correlation = Some first)
        |> List.choose _.candidate
    // Every 12th counted from the first (the 1st, 13th, 25th), then every 6th not yet run (the 7th, 19th, 31st), then
    // every 3rd not yet run (the 4th, 10th, 16th, 22nd, 28th, 34th), then the rest, each pass in date order.
    let coarse =
        [ m 2030 1; m 2031 1; m 2032 1
          m 2030 7; m 2031 7; m 2032 7
          m 2030 4; m 2030 10; m 2031 4; m 2031 10; m 2032 4; m 2032 10 ]
    let rest = candidates |> List.filter (fun c -> not (List.contains c coarse))
    Check().Equal<Month.Month list>(coarse @ rest, ran, fun e -> e.Tail @ [ e.Head ])

[<Fact>]
let ``REQ-MC-13.8 REQ-MC-12.1 with candidate months configured, coarse to fine counts the configured candidates from the first configured one, not the calendar months between them`` () =
    // Candidate months 2, 5, 8 and 11 from 2030-02 to 2035-11: 24 configured candidates, three months apart.
    let check = Check()
    let candidates = months (m 2030 2) 70 |> List.filter (fun c -> List.contains (Month.monthOfYear c) [ 2; 5; 8; 11 ])
    check.Equal(24, candidates.Length, (+) 1)
    let inputs = { inputs candidates with alternateRulesVersions = [] }
    let ran =
        orderOf inputs
        |> List.filter (fun u -> u.kind = Candidate && u.set = Some(mainOf "A") && u.correlation = Some first)
        |> List.choose _.candidate
    // Counting configured candidates: the 1st and 13th (2030-02, 2033-02), then the 7th and 19th (2031-08, 2034-08),
    // then the 4th, 10th, 16th and 22nd (2030-11, 2032-05, 2033-11, 2035-05). Counting calendar months would have taken
    // 2030-02, 2031-02, 2032-02 ... first.
    check.Equal<Month.Month list>(
        [ m 2030 2; m 2033 2; m 2031 8; m 2034 8; m 2030 11; m 2032 5; m 2033 11; m 2035 5 ],
        ran |> List.take 8,
        fun e -> m 2031 2 :: e.Tail)

[<Fact>]
let ``REQ-MC-13.8 after the deciding set's first correlation value its second runs, then each other Assumption Set in its configured order, each under the first correlation value and then the second`` () =
    let runs = blocks (orderOf everySet)
    // Configured B, A, C with A deciding: A under each value, then B, then C, each under the first value and then the
    // second.
    Check().Equal<(SetName option * float option) list>(
        [ Some(mainOf "A"), Some first
          Some(mainOf "A"), Some second
          Some(mainOf "B"), Some first
          Some(mainOf "B"), Some second
          Some(mainOf "C"), Some first
          Some(mainOf "C"), Some second ],
        runs |> List.take 6,
        List.rev)

[<Fact>]
let ``REQ-MC-13.8 the sensitivities run after every Assumption Set, in the order scheduled Social Security, the spouse's income, each alternate rules set as configured, parameter uncertainty, each under the first correlation value and then the second`` () =
    let runs = blocks (orderOf everySet)
    let sensitivity kind rules variant = Some { setKind = kind; rules = rules; assumptionSet = "A"; variant = variant }
    let eachValue set = [ set, Some first; set, Some second ]
    // After the three Assumption Sets' six runs, the deciding set's sensitivities, then the last unit.
    Check().Equal<(SetName option * float option) list>(
        eachValue (sensitivity "main" "current" ScheduledSocialSecurity)
        @ eachValue (sensitivity "main" "current" SpouseIncome)
        @ eachValue (sensitivity "alternate rules" "alt-1" Baseline)
        @ eachValue (sensitivity "alternate rules" "alt-2" Baseline)
        @ eachValue (sensitivity "parameter uncertainty" "current" ParameterUncertainty)
        @ [ None, None ],
        runs |> List.skip 6,
        fun e -> e.Tail @ [ e.Head ])

[<Fact>]
let ``REQ-MC-13.8 REQ-MC-13.6 a candidate's measurement unit runs immediately after the later of its two correlation values' candidate units`` () =
    let check = Check()
    let order = orderOf everySet |> List.toArray
    let indexOf (u: Described) = order |> Array.findIndex ((=) u)
    let candidateUnits = order |> Array.filter (fun u -> u.kind = Candidate && u.correlation = Some first)
    // Every set's candidates under the first value: 8 sets (A, B, C, scheduled Social Security, the spouse's income, two
    // alternate rules sets, parameter uncertainty), 2 candidates.
    check.Equal(16, candidateUnits.Length, (+) 1)
    for u in candidateUnits do
        let atFirst = indexOf u
        let atSecond = indexOf { u with correlation = Some second }
        let later = max atFirst atSecond
        let measurements =
            [ { u with kind = Measurement; correlation = Some first }; { u with kind = Measurement; correlation = Some second } ]
        // The two units that follow the later candidate unit are the candidate's measurement under each value.
        check.Equal<Set<Described>>(set measurements, set order.[later + 1 .. later + 2], fun e -> Set.add u e)

[<Fact>]
let ``REQ-MC-13.8 REQ-MC-13.6 a set's present-position unit under a correlation value runs after every candidate unit of that set under that value`` () =
    let check = Check()
    let order = orderOf everySet |> List.toArray
    let presents = order |> Array.indexed |> Array.filter (fun (_, u) -> u.kind = Present)
    // A present-position unit under each value for each of the three Assumption Sets.
    check.Equal(6, presents.Length, (+) 1)
    for at, present in presents do
        let candidateUnits =
            order
            |> Array.indexed
            |> Array.filter (fun (_, u) -> u.kind = Candidate && u.set = present.set && u.correlation = present.correlation)
        check.Equal(2, candidateUnits.Length, (+) 1)
        for candidateAt, _ in candidateUnits do
            check.True($"{present} runs at {at}, before its set's candidate unit at {candidateAt}", candidateAt < at)

[<Fact>]
let ``REQ-MC-13.8 every unit of a Run appears in its order exactly once`` () =
    let check = Check()
    let order = orderOf everySet
    // The Run's units by the spec (REQ-MC-13.6): every set's candidate unit and measurement unit for each candidate
    // under each value, each Assumption Set's present-position unit under each value, and the last unit.
    let sets =
        [ mainOf "A"; mainOf "B"; mainOf "C" ]
        @ [ { mainOf "A" with variant = ScheduledSocialSecurity }
            { mainOf "A" with variant = SpouseIncome }
            { setKind = "alternate rules"; rules = "alt-1"; assumptionSet = "A"; variant = Baseline }
            { setKind = "alternate rules"; rules = "alt-2"; assumptionSet = "A"; variant = Baseline }
            { setKind = "parameter uncertainty"; rules = "current"; assumptionSet = "A"; variant = ParameterUncertainty } ]
    let expected =
        [ for s in sets do
              for c in [ first; second ] do
                  for k in [ m 2027 1; m 2027 2 ] do
                      yield { kind = Candidate; set = Some s; correlation = Some c; candidate = Some k }
                      yield { kind = Measurement; set = Some s; correlation = Some c; candidate = Some k }
          for s in [ "A"; "B"; "C" ] do
              for c in [ first; second ] do
                  yield { kind = Present; set = Some(mainOf s); correlation = Some c; candidate = None }
          yield { kind = Last; set = None; correlation = None; candidate = None } ]
    check.Equal(expected.Length, order.Length, (+) 1)
    check.Equal<Set<Described>>(set expected, set order, fun e -> Set.remove (Set.minElement e) e)

// The order never changes a result. The Run with every phase: two candidates, the first the present-position one; two
// Assumption Sets; an alternate rules set; the spouse's income; two qualifying replay start months; Lives whose
// outcomes are scattered over n, amount, correlation value, Future set, replay and Assumption Set, so some grid points
// fail, some on replay.
let private everyPhase =
    { inputs [ m 2027 1; m 2027 2 ] with
        assumptionSets = [ "A"; "B" ]
        alternateRulesVersions = [ "alt" ]
        spouseIncomeConfigured = true
        replayStartMonths = [ m 1966 1; m 1996 1 ] }

let private variedProjection (r: ProjectionRequest) =
    flatRecord everyPhase.candidates (float (r.n % 37) * 10.0 + 50.0) (float (r.n % 53) * 30.0 + 200.0) (1.0 + float (r.n % 5) * 0.01)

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

let private same (a: 'T) (b: 'T) = LanguagePrimitives.GenericEqualityER a b

[<Fact>]
let ``REQ-MC-13.8 REQ-MC-13.6 the FI test's results are identical, value for value, whether its units run in REQ-MC-13.8's order or in reverse`` () =
    let runIn (reorder: UnitKey list -> UnitKey list) =
        let stub = StubRunner(variedProjection, variedOutcome)
        let result = runAtStatedLivesInOrder everyPhase stub 2 LongestFirst reorder |> Result.defaultWith (fun e -> failwith $"the Run failed: {e}")
        result, stub
    let check = Check()
    let inOrder, ranInOrder = runIn id
    let reversed, ranReversed = runIn List.rev
    // The reversed Run really ran in another order: its first Retirement Life was asked for under parameter
    // uncertainty, the last set, where the Run in order asked first under the deciding set's main search.
    check.Equal(Baseline, ranInOrder.Retirements.Head.scope.variant, fun _ -> SpouseIncome)
    check.Equal(ParameterUncertainty, ranReversed.Retirements.Head.scope.variant, fun _ -> SpouseIncome)
    // The Run is not trivial: some grid point fails and some candidate is reachable.
    check.True("no candidate is reachable", inOrder.curve |> Array.exists (fun c -> c.totalRequirement <> Requirement.Unreachable))
    check.True(
        "no grid point fails",
        inOrder.groups
        |> List.exists (fun g -> g.variantResults |> List.exists (fun v -> v.candidateResults |> Array.exists (fun c -> c.availableSearch.searchesByCorrelation |> List.exists (fun s -> s.points |> Array.exists (fun p -> not p.passed))))))
    check.Equal(inOrder.livesSimulated, reversed.livesSimulated, (+) 1L)
    check.True("the Requirement curves differ", same inOrder.curve reversed.curve)
    check.True("the residency groups' results differ", same inOrder.groups reversed.groups)
    check.True("the household's path differs", same inOrder.householdPath reversed.householdPath)
    check.True("the position checks differ", same inOrder.positionCheck reversed.positionCheck)
    check.True("the chart's Lives differ", same inOrder.chartLives reversed.chartLives)
    check.True("the percentile Lives differ", same inOrder.approximation reversed.approximation)
    check.True("the unsettled plans' counts differ", same inOrder.unsettledPlans reversed.unsettledPlans)
    check.True("the Runs' results differ", same inOrder reversed)

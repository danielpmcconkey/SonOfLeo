module Tests.Integrated.MonteCarlo.MoneySearchStored

open System
open System.Text.Json.Nodes
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarloResults
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Ui.InterfaceBridge.Routes
open Tests.Helpers
open Tests.Integrated.MonteCarlo.MonteCarloCli
open Tests.Integrated.MonteCarlo.MonteCarloResume
open Xunit

// The money search's results as stored, re-run and read by progress, when only the tested grid amounts have rows.
// Named from the spec alone (Tests.Isolated/MonteCarlo/names/f6-names.md).
//
// The Run is MonteCarloResume.fs's (its fixture household, two candidates, one Assumption Set, N = 1,000) on a grid fine
// enough to leave gaps: $1,000 steps to its $20,000 ceiling, twenty-one amounts. Two Runs are shared, made on first use and
// deleted when the class's tests are done: `whole`, on the real Lives with a confirmation count of 1 (not the default); and
// `scripted`, stopped after four units, whose Lives' outcomes at a tested pair are chosen here, so the amounts each search
// tests are worked by hand. Every assertion goes through MonteCarloResume's Check, so MC_PERTURB=n perturbs the n-th.

module Gapped =
    open Harness
    open Resume

    let shared = new Made()
    let private gate = obj ()

    let private once<'T> (slot: Lazy<'T> option ref) (make: unit -> 'T) : 'T =
        lock gate (fun () ->
            match slot.Value with
            | Some r -> r.Value
            | None ->
                let r = lazy (make ())
                slot.Value <- Some r
                r.Value)

    /// The Run on $1,000 steps with the confirmation count given.
    let prepareFine (fixture: TestDataFixture) (count: int) : MonteCarloRoutes.PreparedRun =
        prepareWith fixture (fun root ->
            root.["test"].["gridBands"] <- JsonNode.Parse """[ { "step": 1000, "upTo": null } ]"""
            root.["test"].["confirmationCount"] <- JsonValue.Create count)
        |> fst

    let private wholeSlot: Lazy<Guid * Execution * MonteCarloRoutes.PreparedRun> option ref = ref None

    let whole (fixture: TestDataFixture) =
        once wholeSlot (fun () ->
            let p = prepareFine fixture 1
            let runId, e = Resume.whole shared ignore p
            runId, e, p)

    let amountOf (request: LifeRequest) : float option =
        match request.scope.searchKind, request.pair with
        | AvailableSearch, Pair(available, _) -> Some(float available)
        | TotalSearch, Pair(available, locked) -> Some(Math.Round(float (available + locked), 6))
        | _, Unrescaled -> None

    // The scripted Run's outcomes at a tested pair, by search, correlation value and amount in $1,000s: how many of the first
    // Lives are bankrupt, or every Life; the rest are Stress-free, and every replay passes. An amount passes with at most 100
    // of its 1,000 Lives bankrupt.
    //
    // Available, first value: passes from 12, Lives 1 to 40 bankrupt at 12 and Lives 1 to 90 at the ceiling. Tested, in
    // order: 20, 9, 14, 11, 12, then 13 (14 is known) to confirm.
    // Total, first value: passes at 4 and from 8. Tested: 20, 9, 4, 1, 2, 3; 5 and 6 fail to confirm 4; above 6, 13, 9
    // (known), 7, 8; then 10 (9 is known) to confirm 8.
    // Both, second value: pass from 4, Lives 1 to 25 bankrupt at 4. Tested: 20, 9, 4, 1, 2, 3, 5, 6. Neither 12 nor 8.
    let private bankruptLives (first: bool) (search: SearchKind) (thousands: float) : int =
        match first, search with
        | true, AvailableSearch when thousands = 20.0 -> 90
        | true, AvailableSearch when thousands = 12.0 -> 40
        | true, AvailableSearch when thousands > 12.0 -> 0
        | true, TotalSearch when thousands = 4.0 || thousands >= 8.0 -> 0
        | false, _ when thousands = 4.0 -> 25
        | false, _ when thousands > 4.0 -> 0
        | _ -> 1000

    let private scriptedOutcome (firstCorrelation: float) (request: LifeRequest) (outcome: RetirementOutcome) : RetirementOutcome =
        match request.source, amountOf request with
        | _, None -> outcome
        | FromFutureSet _, Some amount when
            request.n <= bankruptLives (request.scope.stockBondCorrelation = firstCorrelation) request.scope.searchKind (amount / 1000.0) ->
            { outcome with
                bankruptcy = Some { month = request.candidate; yearsShort = 1.0 }
                stressFree = false }
        | _ ->
            { outcome with
                bankruptcy = None
                stressFree = true
                replayWindow = Some { windowEnd = request.candidate; fundedRatioAtEndOfLivedWindow = 3.0 } }

    let private scriptedSlot: Lazy<Guid * MonteCarloRoutes.PreparedRun> option ref = ref None

    /// Stopped after four units: the first candidate under both correlation values, before their agreement, and the second
    /// candidate under the first value alone.
    let scripted (fixture: TestDataFixture) =
        once scriptedSlot (fun () ->
            let p = prepareFine fixture 2
            let runId, _ = stoppedDecorated shared (scriptedOutcome p.fiTestInputs.firstCorrelation) 4 p
            runId, p)

    let amountsOf (points: GridPoint.GridPoint list) : float list = points |> List.map (fun g -> float g.amountToday) |> List.sort

    let linesOf (runId: Guid) : string list =
        (progressText runId).Split('\n') |> Array.map (fun l -> l.TrimEnd '\r') |> List.ofArray

    let dollars (amount: float) = "$" + amount.ToString("N0", Globalization.CultureInfo.InvariantCulture)

    /// The dollar amounts written in a text.
    let dollarsIn (text: string) : string list =
        Text.RegularExpressions.Regex.Matches(text, @"\$\d{1,3}(,\d{3})*") |> Seq.map _.Value |> Seq.distinct |> List.ofSeq

/// Deletes the shared Runs and their directories when the class's tests are done.
type GappedRunsCleanup() =
    interface IDisposable with
        member _.Dispose() = (Gapped.shared :> IDisposable).Dispose()

open Harness
open Resume
open Gapped

[<Collection("SharedTestData")>]
type MoneySearchStoredTests(fixture: TestDataFixture, _cleanup: GappedRunsCleanup) =

    let candidateOf (p: MonteCarloRoutes.PreparedRun) (k: int) = p.fiTestInputs.candidates.[k]

    interface IClassFixture<GappedRunsCleanup>

    [<Fact>]
    member _.``REQ-MC-12.4 for each candidate, Assumption Set, correlation value and search, a stored Run holds a grid point for every amount that search or the candidate's agreement tested and for no other grid amount`` () =
        let check = Check()
        let runId, execution, p = whole fixture
        let inputs = p.fiTestInputs
        let grid = [ for i in 0..20 -> 1000.0 * float i ]
        let points = (results runId).gridPoints
        let requirements = (results runId).requirements
        // Every Life of the searches, the agreement and the measurement, by search (Lives past a deciding one included, at
        // the same amounts): the validation Lives asked for at each amount.
        let asked =
            execution.recorder.Retirements
            |> List.filter (fun r -> r.source = FromFutureSet Validation && r.pair <> Unrescaled)
            |> List.groupBy (fun r -> r.scope.variant, r.scope.stockBondCorrelation, r.candidate, r.scope.searchKind)
            |> Map.ofList
        let variantOf (kind: ScopeKind) =
            match kind with
            | Main -> Baseline
            | ScopeKind.ScheduledSocialSecurity -> ScopeVariant.ScheduledSocialSecurity
            | ScopeKind.ParameterUncertainty -> ScopeVariant.ParameterUncertainty
            | other -> failwith $"a scope the Run does not have: {other}"
        let series = points |> List.groupBy (fun ((kind, _, set, correlation, _), g) -> kind, set, correlation, g.candidate, g.search)
        // The main search and the two sensitivities (scheduled Social Security, parameter uncertainty), each under two values,
        // at two candidates, in two searches.
        check.Equal(24, series.Length, (+) 1)
        let verdicts =
            series
            |> List.map (fun (key, rows) -> key, rows |> List.map (fun (_, g) -> float g.amountToday, g.passed) |> Map.ofList)
            |> Map.ofList
        // The grid indices the bisection and then the agreement come to on the stored verdicts, as amounts; None where one of
        // them has no row.
        let ruledAmounts (kind, set, candidate, search) (correlation: float) : float list option =
            let verdict (c: float) (i: int) = verdicts.[(kind, set, c, candidate, search)] |> Map.tryFind grid.[i]
            let values = [ inputs.firstCorrelation; inputs.secondCorrelation ]
            match values |> List.map (fun c -> GridSearch.bisect grid.Length inputs.confirmationCount (verdict c)) with
            | [ Some first; Some second ] ->
                let added = ResizeArray<float * int>()
                let settled =
                    match first.foundIndex, second.foundIndex with
                    | Some foundFirst, Some foundSecond ->
                        let searched (c: float) (tested: int list) (found: int) : GridSearch.FinishedSearch =
                            { verdicts = tested |> List.map (fun i -> i, (verdict c i).Value); found = found }
                        GridSearch.agree
                            grid.Length
                            inputs.confirmationCount
                            (searched values.[0] first.testedIndices foundFirst)
                            (searched values.[1] second.testedIndices foundSecond)
                            (fun value i ->
                                added.Add(values.[value], i)
                                verdict values.[value] i)
                        |> Option.isSome
                    | _ -> true
                let own = if correlation = values.[0] then first.testedIndices else second.testedIndices
                let agreed = added |> Seq.filter (fun (c, _) -> c = correlation) |> Seq.map snd |> List.ofSeq
                if settled then Some(own @ agreed |> List.map (fun i -> grid.[i]) |> List.sort) else None
            | _ -> None
        let problems =
            series
            |> List.collect (fun ((kind, set, correlation, candidate, search), rows) ->
                let rows = rows |> List.map snd
                let stored = amountsOf rows
                // The amounts the search's rule comes to on these results, and those the agreement's then does with the other
                // value's results: every one of them must have a row.
                let ruled = ruledAmounts (kind, set, candidate, search) correlation
                // The amounts Lives ran at, but for the Requirement, which the measurement also runs.
                let requirement =
                    requirements
                    |> List.find (fun r -> r.key.kind = kind && r.key.candidate = candidate && r.key.search = search)
                    |> fun r -> r.amountToday |> Option.map float
                let lived = asked.[(variantOf kind, correlation, candidate, search)] |> List.choose amountOf |> List.distinct |> List.sort
                let ranLives = rows |> List.filter (fun g -> g.livesEvaluated > 0) |> amountsOf
                let but (amounts: float list) = amounts |> List.filter (fun a -> Some a <> requirement)
                if ruled <> Some stored || but lived <> but ranLives then
                    [ $"{kind} {correlation} {Month.toString candidate} {search}: rows %A{stored}, by the rule %A{ruled}, Lives at %A{lived}" ]
                else
                    [])
        check.Equal<string list>([], problems, fun e -> e @ [ "perturbed" ])
        // The grid does have gaps: no search tested more than 1 + 5 + 1 of its twenty-one amounts unless a confirmation failed.
        check.True("a search tested every amount", series |> List.forall (fun (_, rows) -> rows.Length < 21))

    [<Fact>]
    member _.``REQ-MC-13.2 REQ-MC-13.4 REQ-MC-12.4 a Run given a confirmation count other than the default, re-run from its stored inputs, tests exactly the amounts the recorded Run tested`` () =
        let check = Check()
        let runId, _, p = whole fixture
        use made = new Made()
        check.Equal(1, p.fiTestInputs.confirmationCount, (+) 1)
        let directory = freshDirectory ()
        made.Directory directory
        let rerunId = MonteCarloRoutes.rerun ignore { rerunOf = runId; reportDirectory = directory; threads = 4 } |> orFail |> runIdOfOutput
        made.Run rerunId
        let testedIn (id: Guid) =
            (results id).gridPoints |> List.map (fun (scope, g) -> scope, g.candidate, g.search, float g.amountToday) |> List.sort
        check.Equal<Guid option>(Some runId, (header rerunId).rerunOf, fun _ -> None)
        check.Same("the amounts tested differ", testedIn runId, testedIn rerunId, dropFirst)
        // The default count of 2 would have come to an amount this Run did not test, in some search.
        let wouldTestMore =
            (results runId).gridPoints
            |> List.groupBy (fun (scope, g) -> scope, g.candidate, g.search)
            |> List.exists (fun (_, rows) ->
                let passed = rows |> List.map (fun (_, g) -> float g.amountToday, g.passed) |> Map.ofList
                (GridSearch.bisect 21 2 (fun i -> passed |> Map.tryFind (1000.0 * float i))).IsNone)
        check.True("a count of 2 would have tested the same amounts", wouldTestMore)
        check.Same("the grid points differ", (results runId).gridPoints, (results rerunId).gridPoints, dropFirst)

    [<Fact>]
    member _.``REQ-MC-13.7 REQ-MC-12.4 under one correlation value alone, with untested grid amounts above and below it, progress gives as a candidate's Requirement the amount that value's search found, with the shares stored for that amount`` () =
        let check = Check()
        let runId, p = scripted fixture
        let first = p.fiTestInputs.firstCorrelation
        let second = candidateOf p 1
        let points = pointsOf runId Main first second AvailableSearch
        check.Equal<float list>([ 9000.0; 11000.0; 12000.0; 13000.0; 14000.0; 20000.0 ], amountsOf points, fun e -> e.Tail)
        let entry = (entryFor (progressJson runId) "Main" second).Value
        check.Equal<float list>([ first ], correlationsReported entry, fun e -> e @ e)
        // $12,000 passed once 40 Lives were bankrupt and 60 were left: after 940.
        let expected =
            { least = Some 12000.0
              bankrupt = Some(40.0 / 940.0)
              stressFree = Some(900.0 / 940.0)
              failingAbove = [] }
        check.Equal<Alone>(expected, reportedAlone entry first "Available", fun e -> { e with bankrupt = Some 0.0 })
        let line = $"Provisional: Main {p.rulesVersion} Vanguard, {Month.toString second}, correlation {first}, Available: least passing $12,000, bankrupt 4.3%%, Stress-free 95.7%%;"
        check.True($"no printed line begins: {line}", linesOf runId |> List.exists (fun l -> l.StartsWith line))

    [<Fact>]
    member _.``REQ-MC-13.7 REQ-MC-12.4 progress lists every tested amount that failed above a tested passing one, and no grid amount without a stored grid point`` () =
        let check = Check()
        let runId, p = scripted fixture
        let first = p.fiTestInputs.firstCorrelation
        let second = p.fiTestInputs.secondCorrelation
        let json = progressJson runId
        // The Total search under the first value: $5,000 and $6,000 failed to confirm $4,000, and $7,000 in the resumed
        // halving. $1,000 to $3,000 failed below every passing amount.
        let total = pointsOf runId Main first (candidateOf p 0) TotalSearch
        check.Equal<float list>([ 1.0; 2.0; 3.0; 4.0; 5.0; 6.0; 7.0; 8.0; 9.0; 10.0; 13.0; 20.0 ] |> List.map ((*) 1000.0), amountsOf total, fun e -> e.Tail)
        let entry = (entryFor json "Main" (candidateOf p 0)).Value
        let failing (correlation: float) (search: string) = (reportedAlone entry correlation search).failingAbove
        check.Equal<float list>([ 5000.0; 6000.0; 7000.0 ], failing first "Total", fun e -> e.Tail)
        check.Equal<float list list>([ []; []; [] ], [ failing first "Available"; failing second "Available"; failing second "Total" ], fun e -> e.Tail)
        let lines = linesOf runId
        check.True(
            "the failing amounts are not printed",
            lines |> List.exists (fun l -> l.Contains $", {Month.toString (candidateOf p 0)}, correlation {first}, Total: " && l.EndsWith "tested amounts failing above a passing one: $5,000, $6,000, $7,000"))
        // Every amount in the lines about the searches has a stored grid point in its own search.
        let unstored =
            [ for k in 0..1 do
                  for search in [ AvailableSearch; TotalSearch ] do
                      let c = candidateOf p k
                      let own =
                          [ first; second ] |> List.collect (fun v -> pointsOf runId Main v c search |> amountsOf) |> List.map dollars |> set
                      let about =
                          lines
                          |> List.filter (fun l ->
                              l.Contains(Month.toString c)
                              && (l.Contains $", {searchToString search}: least passing" || l.Contains $", {searchToString search} Requirement" || (l.Contains "more money worse" && l.Contains $", {searchToString search}, ")))
                      if about.IsEmpty then $"no line about {Month.toString c} {searchToString search}"
                      for l in about do
                          for amount in dollarsIn l do
                              if not (own.Contains amount) then $"{amount} in: {l}" ]
        check.Equal<string list>([], unstored, fun e -> e @ [ "perturbed" ])

    [<Fact>]
    member _.``REQ-MC-13.7 REQ-MC-12.4 once both correlation values are stored but not their agreement, at a Requirement one value's search never tested, progress says that value has no shares there, and gives neither the other value's shares nor shares of zero`` () =
        let check = Check()
        let runId, p = scripted fixture
        let first = p.fiTestInputs.firstCorrelation
        let second = p.fiTestInputs.secondCorrelation
        let candidate = candidateOf p 0
        let entry = (entryFor (progressJson runId) "Main" candidate).Value
        // The Available Requirement is the first value's $12,000 and the Total $8,000; the second value's searches found $4,000
        // and tested neither.
        for search, name, requirement, firstShares, printed in
            [ AvailableSearch, "Available", 12000.0, (Some(40.0 / 940.0), Some(900.0 / 940.0)), "bankrupt 4.3%, Stress-free 95.7% (grid point)"
              TotalSearch, "Total", 8000.0, (Some 0.0, Some 1.0), "bankrupt 0.0%, Stress-free 100.0% (grid point)" ] do
            check.True($"the second value tested {requirement}", pointsOf runId Main second candidate search |> amountsOf |> List.contains requirement |> not)
            let reported = entry.["requirements"].AsArray() |> Seq.find (fun x -> text x "search" = name)
            check.Equal<float option>(Some requirement, number reported "requirementToday", Option.map ((+) 1.0))
            let shares (correlation: float) =
                let x = reported.["shares"].AsArray() |> Seq.find (fun x -> x.["correlation"].GetValue<float>() = correlation)
                (number x "bankruptShare", number x "stressFreeShare"), x.["testedAtRequirement"].GetValue<bool>()
            check.Equal<(float option * float option) * bool>((firstShares, true), shares first, fun (s, _) -> s, false)
            check.Equal<(float option * float option) * bool>(((None, None), false), shares second, fun _ -> (Some 0.0, Some 0.0), false)
            let line =
                $"Provisional: Main {p.rulesVersion} Vanguard, {Month.toString candidate}, {name} Requirement {dollars requirement}; "
                + $"correlation {first}: {printed}; correlation {second}: no shares yet (its search did not test this amount)"
            check.Equal<string list>([ line ], linesOf runId |> List.filter (fun l -> l.Contains $"{Month.toString candidate}, {name} Requirement "), fun e -> e @ e)

    [<Fact>]
    member _.``REQ-MC-12.14 REQ-MC-13.7 progress names a wrong-way pair of stored amounts that have untested grid amounts between them`` () =
        let check = Check()
        let runId, p = scripted fixture
        let first = p.fiTestInputs.firstCorrelation
        // The Available search under the first value: no Life bankrupt at $14,000, Lives 1 to 90 at $20,000, nothing between
        // them tested.
        let amounts = pointsOf runId Main first (candidateOf p 0) AvailableSearch |> amountsOf
        check.Equal<float list>([ 14000.0; 20000.0 ], amounts |> List.filter (fun a -> a >= 14000.0), fun e -> e.Tail)
        let found = wrongWayFound runId
        let named = found |> List.map progressLineOf |> List.sort
        let pair =
            found
            |> List.filter (fun w ->
                w.wwCandidate = candidateOf p 0 && w.wwSearch = AvailableSearch && w.wwCorrelation = first && w.wwBankruptcy && w.wwLower = 14000.0)
        // Over the 900 Lives $14,000 ran: 90 rise and none fall, d = 0.1; $20,000's own share is 90 of the 990 it ran.
        check.Equal<(float * float * float * float) list>(
            [ 20000.0, 0.0, 90.0 / 990.0, 0.1 ],
            pair |> List.map (fun w -> w.wwHigher, w.wwLowerShare, w.wwHigherShare, w.wwDifference),
            fun e -> e @ e)
        check.True("the pair is not printed", moreMoneyLines runId |> List.contains (progressLineOf pair.Head))
        check.Equal<string list>(named, moreMoneyLines runId |> List.sort, fun e -> e.Tail)

    // Beside the names of names/f6-names.md.

    [<Fact>]
    member _.``REQ-MC-13.6 REQ-MC-12.4 a Run resumed between a candidate's two correlation values tests, under the second and in their agreement, the amounts the same Run uninterrupted tested, with the same results`` () =
        let check = Check()
        let runId, _, p = whole fixture
        use made = new Made()
        // Stopped after the first unit (the first candidate under the first value) and resumed for four more, the last two of
        // them the first candidate under the second value and the candidate's agreement: the second value's search reads the first value's replay verdicts back from the
        // grid points stored, at the tested amounts alone.
        let resumedId, _ = stopped made ignore 1 p
        let resume = resumed made ignore (Some 4) resumedId
        check.Equal<Guid>(resumedId, stoppedId 4 resume.outcome, fun _ -> Guid.Empty)
        let first = p.fiTestInputs.firstCorrelation
        let second = p.fiTestInputs.secondCorrelation
        for search in [ AvailableSearch; TotalSearch ] do
            let pointsIn (id: Guid) (correlation: float) =
                pointsOf id Main correlation (candidateOf p 0) search |> List.map (fun g -> { g with scopeId = Guid.Empty }) |> List.sortBy _.amountToday
            let expected = pointsIn runId second
            check.True($"{search}: the second value's search left no gap in the grid", expected.Length < 21)
            check.True($"{search}: no replay failed at an amount both values tested",
                expected |> List.exists (fun g -> g.decidedBy = ByReplay && (pointsIn runId first |> List.exists (fun f -> f.amountToday = g.amountToday))))
            check.Same($"{search}: the resumed Run's points under the second value differ", expected, pointsIn resumedId second, dropFirst)
            check.Same($"{search}: the resumed Run's points under the first value differ", pointsIn runId first, pointsIn resumedId first, dropFirst)

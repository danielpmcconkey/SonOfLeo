module Tests.Integrated.MonteCarlo.AgreementStored

open System
open System.Collections.Concurrent
open System.Text.Json.Nodes
open System.Text.RegularExpressions
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarloResults
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Ui.InterfaceBridge.Routes
open Tests.Helpers
open Tests.Integrated.MonteCarlo.MonteCarloCli
open Tests.Integrated.MonteCarlo.MonteCarloResume
open Tests.Integrated.MonteCarlo.MoneySearchStored
open Xunit

// The agreement of the two correlation values as a stored unit, resumed and read by progress, and stored rows on any
// number of threads. Named from the spec alone (Tests.Isolated/MonteCarlo/names/f7-names.md).
//
// The Run is MoneySearchStored.fs's: two candidates, one Assumption Set and two sensitivities, N = 1,000, $1,000 steps to a
// $20,000 ceiling, a confirmation count of 2, one replay start month. Its Lives' outcomes at a tested pair are chosen here,
// so what each search and each agreement tests is worked by hand below. Six such Runs are made, five of them shared, on first use and
// deleted when the class's tests are done: one uninterrupted on one thread, its progress read after each unit; one stopped
// after four units (just before the first candidate's agreement) and one after five (just after it), on four threads, each
// read as it stood stopped and then resumed to its end; and two made again from the first one's stored inputs, on eight
// threads and on two. The sixth is turned into one of model version 3.1. Every assertion goes through MonteCarloResume's Check, so MC_PERTURB=n perturbs the n-th.

module Agreed =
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

    // The outcomes at a tested pair, by correlation value, search and amount in $1,000s: how many of the first Lives are
    // bankrupt, or every Life; the rest are Stress-free, and every replay passes. An amount passes with at most 100 of its
    // 1,000 Lives bankrupt and at least 900 Stress-free, and is decided once no Life left can change that.
    //
    // The first candidate, by REQ-MC-12.4 (indices are $1,000s; the lower of two middles):
    //   Available, first value: passes from 12. Tests 20, 9, 14, 11, 12, then 13 (14 is known) to confirm: 12.
    //   Available, second value: passes from 4 to 9 and from 15. Tests 20, 9, 4, 1, 2, 3, then 5 and 6 to confirm: 4.
    //     Agreement: the second value tests 12, which fails; its search resumes between 12 and 20: 16 passes, 14 fails, 15
    //     passes; 16 is known and 17 passes, so it comes to 15. The first value never tested 15: it tests it, and passes.
    //     The Requirement is 15, above both searches' own amounts.
    //   Total, first value: passes from 4. Tests 20, 9, 4, 1, 2, 3, 5, 6: 4.
    //   Total, second value: passes from 8. Tests 20, 9, 4, 6, 7, 8, then 10 (9 is known): 8.
    //     Agreement: the first value tests 8, and passes. The Requirement is 8.
    // The second candidate has the first value's outcomes under both values, so its agreement has nothing to test.
    let private bankruptLives (asFirstValue: bool) (search: SearchKind) (thousands: float) : int =
        match asFirstValue, search with
        | true, AvailableSearch when thousands = 15.0 -> 40
        | true, AvailableSearch when thousands >= 12.0 -> 0
        | false, AvailableSearch when thousands = 15.0 -> 25
        | false, AvailableSearch when thousands > 15.0 || (thousands >= 4.0 && thousands <= 9.0) -> 0
        | true, TotalSearch when thousands = 8.0 -> 10
        | true, TotalSearch when thousands >= 4.0 -> 0
        | false, TotalSearch when thousands >= 8.0 -> 0
        | _ -> 1000

    /// What the first candidate's two searches test by themselves, and what its agreement adds: value (0 the first, 1 the
    /// second), search, amount in $1,000s.
    let ownTests: (int * SearchKind * float) list =
        [ for a in [ 20; 9; 14; 11; 12; 13 ] -> 0, AvailableSearch, float a
          for a in [ 20; 9; 4; 1; 2; 3; 5; 6 ] -> 1, AvailableSearch, float a
          for a in [ 20; 9; 4; 1; 2; 3; 5; 6 ] -> 0, TotalSearch, float a
          for a in [ 20; 9; 4; 6; 7; 8; 10 ] -> 1, TotalSearch, float a ]
        |> List.sort

    let agreementTests: (int * SearchKind * float) list =
        [ yield! [ 12.0; 16.0; 14.0; 15.0; 17.0 ] |> List.map (fun a -> 1, AvailableSearch, a)
          yield 0, AvailableSearch, 15.0
          yield 0, TotalSearch, 8.0 ]
        |> List.sort

    /// The Retirement Lives that agreement runs. 12 and 14 fail at the 101st bankrupt Life; 16 and 17, with none bankrupt, pass
    /// at Life 900; 15 passes with 25 bankrupt at Life 925 under the second value, with 40 at Life 940 under the first; the
    /// first value's Total 8 passes with 10 at Life 910. And one replay at each of 15, 16 and 17: the replays do not depend
    /// on the correlation value, and those of 12, 14 and the Total 8 ran in the value's search that tested them.
    let agreementLives = 101.0 + 101.0 + 900.0 + 900.0 + 925.0 + 940.0 + 910.0 + 3.0

    let private scriptedOutcome (inputs: FiTest.FiTestInputs) (request: LifeRequest) (outcome: RetirementOutcome) : RetirementOutcome =
        let asFirstValue = request.scope.stockBondCorrelation = inputs.firstCorrelation || request.candidate <> inputs.candidates.[0]
        match request.source, Gapped.amountOf request with
        | _, None -> outcome
        | FromFutureSet _, Some amount when request.n <= bankruptLives asFirstValue request.scope.searchKind (amount / 1000.0) ->
            { outcome with
                bankruptcy = Some { month = request.candidate; yearsShort = 1.0 }
                stressFree = false }
        | _ ->
            { outcome with
                bankruptcy = None
                stressFree = true
                replayWindow = Some { windowEnd = request.candidate; fundedRatioAtEndOfLivedWindow = 3.0 } }

    let private preparedSlot: Lazy<MonteCarloRoutes.PreparedRun> option ref = ref None
    let prepared (fixture: TestDataFixture) = once preparedSlot (fun () -> Gapped.prepareFine fixture 2)

    let private scriptedRecorder (p: MonteCarloRoutes.PreparedRun) = Recorder(scriptedOutcome p.fiTestInputs)

    /// A log listener that, as each unit is stored, passes the unit's place in the order and the Run's id.
    let private atEachUnit (act: int -> Guid -> unit) (line: string) =
        let m = Regex.Match(line, @"^Run ([0-9a-f-]{36}): unit (\d+) of \d+ stored")
        if m.Success then act (int m.Groups.[2].Value) (Guid.Parse m.Groups.[1].Value)

    /// A listener that keeps how many Lives the recorder had been asked for as each unit was stored, and a function giving the
    /// Lives asked for in the units from one place to another.
    let private livesByUnit (recorder: Recorder) : (string -> unit) * (int -> int -> LifeRequest list) =
        let counts = ConcurrentDictionary<int, int>()
        let listen = atEachUnit (fun ordinal _ -> counts.[ordinal] <- recorder.Retirements.Length)
        let between (first: int) (last: int) =
            // Nothing had been asked for before the first unit this execution ran.
            let before = match counts.TryGetValue(first - 1) with | true, n -> n | _ -> 0
            recorder.Retirements |> List.skip before |> List.take (counts.[last] - before)
        listen, between

    /// The Run uninterrupted, on one thread: its progress as read after each unit stored, and its rows and report.
    type Uninterrupted =
        { uninterruptedId: Guid
          progressAfter: Map<int, JsonNode>
          wholeSnapshot: Snapshot }

    let private uninterruptedSlot: Lazy<Uninterrupted> option ref = ref None

    let uninterrupted (fixture: TestDataFixture) : Uninterrupted =
        once uninterruptedSlot (fun () ->
            let p = prepared fixture
            let progress = ConcurrentDictionary<int, JsonNode>()
            let runId, e = wholeOn (scriptedRecorder p) 1 shared (atEachUnit (fun ordinal id -> progress.[ordinal] <- progressJson id)) p
            { uninterruptedId = runId
              progressAfter = progress |> Seq.map (fun x -> x.Key, x.Value) |> Map.ofSeq
              wholeSnapshot = snapshot runId e.directory })

    let private rerunSlots = ConcurrentDictionary<int, Lazy<Snapshot> option ref>()

    /// The uninterrupted Run made again from its stored inputs, as the rerun route reads them, on the number of threads given
    /// and the same chosen outcomes (the route itself makes its own runner, on the real Lives).
    let rerunOn (fixture: TestDataFixture) (threads: int) : Snapshot =
        let original = uninterrupted fixture
        once (rerunSlots.GetOrAdd(threads, (fun _ -> ref None))) (fun () ->
            let p = header original.uninterruptedId |> MonteCarloRoutes.sourcesOf |> Result.bind MonteCarloRoutes.prepare |> orFail
            let runId, e = wholeOn (scriptedRecorder p) threads shared ignore p
            snapshot runId e.directory)

    /// The progress of a completed Run as model version 3.1 stored it, which had no agreement units: the same Run made again,
    /// its header's version changed and its agreement units deleted. In its own Run, as it changes the rows.
    let progressOfVersion31 (fixture: TestDataFixture) : JsonNode =
        let p = prepared fixture
        let runId, _ = wholeOn (scriptedRecorder p) 4 shared ignore p
        setColumn runId "model_minor" "1"
        deleteUnits runId "agreement|"
        progressJson runId

    /// The Run stopped after k units, what was stored and what progress said then, and the same Run resumed to its end.
    type StoppedThenResumed =
        { statusThen: RunStatus
          rowsThen: Results
          unitsThen: RunUnit.RunUnit list
          progressThen: JsonNode
          progressTextThen: string
          // The Lives asked for in the units from one place to another, before the stop and after it.
          askedBeforeStop: int -> int -> LifeRequest list
          askedAfterStop: int -> int -> LifeRequest list
          resumption: Execution
          finalSnapshot: Snapshot }

    let private stoppedSlots = ConcurrentDictionary<int, Lazy<StoppedThenResumed> option ref>()

    let stoppedAfter (fixture: TestDataFixture) (k: int) : StoppedThenResumed =
        once (stoppedSlots.GetOrAdd(k, (fun _ -> ref None))) (fun () ->
            let p = prepared fixture
            let stopRecorder = scriptedRecorder p
            let listenToStop, askedBeforeStop = livesByUnit stopRecorder
            let runId, _ = stoppedOn stopRecorder 4 shared listenToStop k p
            let statusThen = (header runId).status
            let rowsThen = results runId
            let unitsThen = runUnits runId |> List.sortBy _.ordinal
            let json, text = progressJson runId, progressText runId
            let resumeRecorder = scriptedRecorder p
            let listenToResume, askedAfterStop = livesByUnit resumeRecorder
            let resume = resumedOn resumeRecorder 4 shared listenToResume None runId
            { statusThen = statusThen
              rowsThen = rowsThen
              unitsThen = unitsThen
              progressThen = json
              progressTextThen = text
              askedBeforeStop = askedBeforeStop
              askedAfterStop = askedAfterStop
              resumption = resume
              finalSnapshot = snapshot runId resume.directory })

    /// Grid points as (candidate's index, value, search, amount in $1,000s), sorted, a point stored twice twice.
    let testsStored (inputs: FiTest.FiTestInputs) (rows: Results) : (int * int * SearchKind * float) list =
        rows.gridPoints
        |> List.map (fun ((_, _, _, _, value), g) -> (inputs.candidates |> List.findIndex ((=) g.candidate)), value, g.search, float g.amountToday / 1000.0)
        |> List.sort

    let ofCandidate (k: int) (tests: (int * SearchKind * float) list) = tests |> List.map (fun (value, search, amount) -> k, value, search, amount)

    /// The points the first four units store: the first candidate's own searches' under both values, and the second
    /// candidate's under the first value, whose outcomes are the first candidate's there.
    let firstFourUnits =
        ofCandidate 0 ownTests @ (ownTests |> List.filter (fun (value, _, _) -> value = 0) |> ofCandidate 1) |> List.sort

/// Deletes the shared Runs and their directories when the class's tests are done.
type AgreedRunsCleanup() =
    interface IDisposable with
        member _.Dispose() = (Agreed.shared :> IDisposable).Dispose()

open Harness
open Resume
open Agreed

[<Collection("SharedTestData")>]
type AgreementStoredTests(fixture: TestDataFixture, _cleanup: AgreedRunsCleanup) =

    let inputs () = (Agreed.prepared fixture).fiTestInputs

    /// The kinds of the units stored at a stop, in order.
    let kindsOf (units: RunUnit.RunUnit list) = units |> List.map (fun u -> unitKindIn u.unitName)

    interface IClassFixture<AgreedRunsCleanup>

    [<Fact>]
    member _.``REQ-MC-13.6 REQ-MC-12.4 a Run stopped just after an agreement that tested at least one amount holds, beyond its two correlation values' units' grid points, exactly one for each amount and value the agreement tested, and no measurement`` () =
        let check = Check()
        let s = stoppedAfter fixture 5
        // The deciding set's first candidate under the first value, the second candidate, the present position, the first
        // candidate under the second value, and its agreement.
        check.Equal<string list>([ "candidate"; "candidate"; "present"; "candidate"; "agreement" ], kindsOf s.unitsThen, dropFirst)
        // The amounts the agreement unit's validation Lives ran at are the ones worked by hand.
        let asked =
            s.askedBeforeStop 5 5
            |> List.filter (fun r -> r.source = FromFutureSet Validation)
            |> List.map (fun r -> (if r.scope.stockBondCorrelation = (inputs ()).firstCorrelation then 0 else 1), r.scope.searchKind, (Gapped.amountOf r).Value / 1000.0)
            |> List.distinct
            |> List.sort
        check.Equal<(int * SearchKind * float) list>(agreementTests, asked, dropFirst)
        // One grid point for each, beside those of the four units before it.
        check.Equal<(int * int * SearchKind * float) list>(List.sort (firstFourUnits @ ofCandidate 0 agreementTests), testsStored (inputs ()) s.rowsThen, dropFirst)
        check.True("Requirements are stored", List.isEmpty s.rowsThen.requirements)
        check.True("Requirement measures are stored", List.isEmpty s.rowsThen.requirementMeasures)
        check.True("replay results are stored", List.isEmpty s.rowsThen.replayResults)
        // The points are those the uninterrupted Run stored; and MonteCarloResume's split of a whole Run's points into a
        // unit's own and the agreement's, which its tests rest on, is the one worked by hand.
        let whole = (uninterrupted fixture).wholeSnapshot.rows
        let units = FiTest.unitsOf (inputs ())
        check.Same("the stopped Run's grid points are not the uninterrupted Run's", (rowsOf (inputs ()) whole (List.take 5 units)).gridPoints, s.rowsThen.gridPoints, dropFirst)
        let agreementOnly = rowsOf (inputs ()) whole [ units.[4] ]
        check.Equal<(int * int * SearchKind * float) list>(ofCandidate 0 agreementTests, testsStored (inputs ()) agreementOnly, dropFirst)

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped just before a candidate's agreement unit holds no grid point of an amount only the agreement tests`` () =
        let check = Check()
        let s = stoppedAfter fixture 4
        check.Equal<string list>([ "candidate"; "candidate"; "present"; "candidate" ], kindsOf s.unitsThen, dropFirst)
        let onlyAgreements (tests: (int * int * SearchKind * float) list) =
            let agreement = ofCandidate 0 agreementTests |> set
            tests |> List.filter agreement.Contains
        check.Equal<(int * int * SearchKind * float) list>([], onlyAgreements (testsStored (inputs ()) s.rowsThen), fun e -> e @ [ 0, 0, TotalSearch, 8.0 ])
        // The points it does hold are the searches' own, every one.
        check.Equal<(int * int * SearchKind * float) list>(firstFourUnits, testsStored (inputs ()) s.rowsThen, dropFirst)
        // The deciding set's points of the Run uninterrupted do hold the agreement's amounts.
        let whole = (uninterrupted fixture).wholeSnapshot.rows
        let main = { whole with gridPoints = whole.gridPoints |> List.filter (fun ((kind, _, _, _, _), _) -> kind = Main) }
        check.Equal<(int * int * SearchKind * float) list>(ofCandidate 0 agreementTests, onlyAgreements (testsStored (inputs ()) main), dropFirst)

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after both of a candidate's correlation values' units and before its agreement, resumed by its id, ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside, where the agreement resumes a search`` () =
        let check = Check()
        let s = stoppedAfter fixture 4
        let whole = (uninterrupted fixture).wholeSnapshot
        check.True("the stopped Run's header reads Running", (s.statusThen = Running))
        check.Equal<string list>([ "candidate"; "candidate"; "present"; "candidate" ], kindsOf s.unitsThen, dropFirst)
        check.True($"the resume failed: %A{s.resumption.outcome}", Result.isOk s.resumption.outcome)
        // The resume stored the agreement first, then every other unit.
        check.Equal<string list>(whole.units |> List.map _.unitName |> List.skip 4, storedNamesIn s.resumption.log, dropFirst)
        // That agreement resumed the second value's Available search: $12,000 failed in it, and $16,000, $14,000 and $15,000
        // were halved to.
        let resumedSearch =
            s.askedAfterStop 5 5
            |> List.filter (fun r -> r.source = FromFutureSet Validation && r.scope.stockBondCorrelation = (inputs ()).secondCorrelation)
            |> List.choose Gapped.amountOf
            |> List.distinct
        check.Equal<float list>([ 12000.0; 16000.0; 14000.0; 15000.0; 17000.0 ], resumedSearch, dropFirst)
        assertIdentical check whole s.finalSnapshot

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after a candidate's agreement and before its measurements, resumed by its id, runs no search or agreement Life for that candidate, measures it at the agreed Requirement, and ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside`` () =
        let check = Check()
        let s = stoppedAfter fixture 5
        let whole = (uninterrupted fixture).wholeSnapshot
        check.True("the stopped Run's header reads Running", (s.statusThen = Running))
        check.Equal<string list>([ "candidate"; "candidate"; "present"; "candidate"; "agreement" ], kindsOf s.unitsThen, dropFirst)
        check.True($"the resume failed: %A{s.resumption.outcome}", Result.isOk s.resumption.outcome)
        check.Equal<string list>(whole.units |> List.map _.unitName |> List.skip 5, storedNamesIn s.resumption.log, dropFirst)
        // Every Life of the candidate the resume asked for before any other unit, in its first two (the candidate's
        // measurements): at the agreed Requirements alone, $15,000 Available and $8,000 Total, each of the 1,000 Lives of both
        // Future sets once under each value, and the replay once, lived past its window (a search's stops there). Any Life of
        // a search or an agreement would be one more.
        let first, second = (inputs ()).firstCorrelation, (inputs ()).secondCorrelation
        let agreed = [ AvailableSearch, 15000.0; TotalSearch, 8000.0 ]
        let expected =
            [ for search, amount in agreed do
                  for set in [ Validation; Test ] do
                      for value in [ first; second ] do
                          for n in 1..1000 -> search, amount, FromFutureSet set, value, n, false
                  for start in (inputs ()).replayStartMonths -> search, amount, Replay start, first, 0, false ]
        let asked = s.askedAfterStop 6 7
        // A replay retires the Projected Split's median Life, whose number is not worked here.
        let asKeys =
            asked
            |> List.map (fun r ->
                let n = match r.source with | Replay _ -> 0 | FromFutureSet _ -> r.n
                r.scope.searchKind, (Gapped.amountOf r).Value, r.source, r.scope.stockBondCorrelation, n, r.stopAtWindowEnd)
        check.Same($"the measurements' Lives differ: {asked.Length} asked, {expected.Length} expected", List.sort expected, List.sort asKeys, dropFirst)
        check.Equal<Month.Month list>([ (inputs ()).candidates.[0] ], asked |> List.map _.candidate |> List.distinct, dropFirst)
        // No later unit of the deciding set ran a search of the candidate either, nor its last unit's chart: the validation
        // Lives and the replays of its main set asked for after the measurements are all the second candidate's.
        let later =
            s.askedAfterStop 8 33
            |> List.filter (fun r -> r.candidate = (inputs ()).candidates.[0] && r.scope.variant = Baseline && r.pair <> Unrescaled && r.source <> FromFutureSet Test)
        check.Equal(0, later.Length, (+) 1)
        // The measured Requirements.
        let requirements =
            s.finalSnapshot.rows.requirements
            |> List.filter (fun r -> r.key.kind = Main && r.key.candidate = (inputs ()).candidates.[0])
            |> List.map (fun r -> r.key.search, r.amountToday |> Option.map float)
            |> List.sort
        check.Equal<(SearchKind * float option) list>([ AvailableSearch, Some 15000.0; TotalSearch, Some 8000.0 ], requirements, dropFirst)
        assertIdentical check whole s.finalSnapshot

    [<Fact>]
    member _.``REQ-MC-13.7 progress counts each candidate's agreement as exactly one unit, remaining until it is stored and done after`` () =
        let check = Check()
        let whole = uninterrupted fixture
        // The three sets (the main search, scheduled Social Security, parameter uncertainty) each have the two candidates; a
        // set's units are 2 candidates × (2 searches + 1 agreement + 2 measurements), the main one's 2 present positions more;
        // and the last unit: 12 + 10 + 10 + 1 = 33. A candidate's agreement follows its unit under the second value: units
        // 5 and 9, 16 and 20, 26 and 30.
        let names = whole.wholeSnapshot.units |> List.sortBy _.ordinal |> List.map _.unitName
        let agreements = names |> List.indexed |> List.filter (fun (_, name) -> unitKindIn name = "agreement") |> List.map (fun (i, name) -> i + 1, name)
        let months = (inputs ()).candidates |> List.map Month.toString
        check.Equal<(int * string * string) list>(
            [ 5, "Baseline", months.[0]
              9, "Baseline", months.[1]
              16, "ScheduledSocialSecurity", months.[0]
              20, "ScheduledSocialSecurity", months.[1]
              26, "ParameterUncertainty", months.[0]
              30, "ParameterUncertainty", months.[1] ],
            agreements |> List.map (fun (place, name) -> let parts = name.Split '|' in place, parts.[parts.Length - 2], Array.last parts),
            dropFirst)
        // Progress just before each is stored and just after: one unit more done, one fewer remaining.
        let units (json: JsonNode) = json.["unitsDone"].GetValue<int>(), json.["unitsRemaining"].GetValue<int>()
        check.Equal<((int * int) * (int * int)) list>(
            [ (4, 29), (5, 28)
              (8, 25), (9, 24)
              (15, 18), (16, 17)
              (19, 14), (20, 13)
              (25, 8), (26, 7)
              (29, 4), (30, 3) ],
            agreements |> List.map (fun (place, _) -> units whole.progressAfter.[place - 1], units whole.progressAfter.[place]),
            dropFirst)
        // The same of a Run stopped on either side of the first.
        check.Equal<int * int>((4, 29), units (stoppedAfter fixture 4).progressThen, fun (d, r) -> d + 1, r)
        check.Equal<int * int>((5, 28), units (stoppedAfter fixture 5).progressThen, fun (d, r) -> d, r + 1)

    [<Fact>]
    member _.``REQ-MC-13.7 progress on a completed Run of model version 3.1, whose units held no agreement, counts no unit remaining and no hours left`` () =
        let check = Check()
        let json = progressOfVersion31 fixture
        // The 33 units above less the 6 agreements.
        check.Equal<int>(27, json.["unitsDone"].GetValue<int>(), (+) 1)
        check.Equal<int>(0, json.["unitsRemaining"].GetValue<int>(), (+) 1)
        check.Equal<float>(0.0, json.["hoursLeft"].GetValue<float>(), (+) 1.0)

    [<Fact>]
    member _.``REQ-MC-13.7 progress takes a remaining agreement's Lives as the mean of the stored agreements' Lives, where the other kinds' means differ`` () =
        let check = Check()
        let whole = uninterrupted fixture
        // Progress after twelve units, the whole of the deciding set: the first candidate's agreement ran the Lives worked
        // above, the second's none, so each of the four agreements left is taken at half of them.
        let names = whole.wholeSnapshot.units |> List.map _.unitName
        let stored = runUnits whole.uninterruptedId |> List.filter (fun u -> u.ordinal <= 12)
        let agreementMean = agreementLives / 2.0
        check.Equal<float list>([ agreementLives; 0.0 ], stored |> List.sortBy _.ordinal |> List.filter (fun u -> unitKindIn u.unitName = "agreement") |> List.map (fun u -> float u.lives), dropFirst)
        for kind in [ "candidate"; "measurement"; "present" ] do
            let mean = meanOfKind stored kind
            check.True($"the {kind} units' mean, {mean}, is the agreements'", abs (mean - agreementMean) > 100.0)
        check.True("the mean of every stored unit is the agreements'", abs ((stored |> List.averageBy (fun u -> float u.lives)) - agreementMean) > 100.0)
        let _, hours = hoursExpected stored names (fun kind -> if kind = "agreement" then agreementMean else meanOfKind stored kind)
        check.Near(hours, (number whole.progressAfter.[12] "hoursLeft").Value, hours * 1e-9)

    [<Fact>]
    member _.``REQ-MC-13.7 while no agreement is stored, progress takes a remaining agreement's Lives as the mean of every stored unit's`` () =
        let check = Check()
        let s = stoppedAfter fixture 4
        let names = (uninterrupted fixture).wholeSnapshot.units |> List.map _.unitName
        // Three candidate units and a present-position unit stored, whose own means differ from the mean of all four.
        check.Equal<string list>([ "candidate"; "candidate"; "present"; "candidate" ], kindsOf s.unitsThen, dropFirst)
        let everyMean = s.unitsThen |> List.averageBy (fun u -> float u.lives)
        for kind in [ "candidate"; "present" ] do
            let mean = meanOfKind s.unitsThen kind
            check.True($"the {kind} units' mean, {mean}, is every unit's", abs (mean - everyMean) > 100.0)
        let _, hours = hoursExpected s.unitsThen names (fun kind -> if kind = "agreement" then everyMean else meanOfKind s.unitsThen kind)
        check.Near(hours, (number s.progressThen "hoursLeft").Value, hours * 1e-9)

    [<Fact>]
    member _.``REQ-MC-13.7 REQ-MC-12.4 once a candidate's agreement is stored but not its measurement, progress gives as its Requirement the amount both correlation values passed at, where agreement raised it above both searches' own amounts, with each value's shares those of its own Lives there`` () =
        let check = Check()
        let first, second = (inputs ()).firstCorrelation, (inputs ()).secondCorrelation
        let candidate = (inputs ()).candidates.[0]
        // Before the agreement each value's own search gives its own Available amount, both below the agreed one.
        let before = (entryFor (stoppedAfter fixture 4).progressThen "Main" candidate).Value
        check.Equal<float option list>([ Some 12000.0; Some 4000.0 ], [ for c in [ first; second ] -> (reportedAlone before c "Available").least ], dropFirst)
        let s = stoppedAfter fixture 5
        let entry = (entryFor s.progressThen "Main" candidate).Value
        let lines = s.progressTextThen.Split('\n') |> Array.map (fun l -> l.TrimEnd '\r') |> List.ofArray
        // Each value's shares at the agreed amount are those of the Lives it ran there: Available $15,000 with 40 bankrupt of
        // 940 and with 25 of 925; Total $8,000 with 10 of 910 and none of 900.
        for name, requirement, firstCounts, secondCounts, printed in
            [ "Available", 15000.0, (40.0, 940.0), (25.0, 925.0), ("bankrupt 4.3%, Stress-free 95.7%", "bankrupt 2.7%, Stress-free 97.3%")
              "Total", 8000.0, (10.0, 910.0), (0.0, 900.0), ("bankrupt 1.1%, Stress-free 98.9%", "bankrupt 0.0%, Stress-free 100.0%") ] do
            let reported = entry.["requirements"].AsArray() |> Seq.find (fun x -> text x "search" = name)
            check.Equal<float option>(Some requirement, number reported "requirementToday", Option.map ((+) 1.0))
            for value, (bankrupt, lives) in [ first, firstCounts; second, secondCounts ] do
                let shares = reported.["shares"].AsArray() |> Seq.find (fun x -> x.["correlation"].GetValue<float>() = value)
                check.Equal<(float option * float option) * bool * bool>(
                    ((Some(bankrupt / lives), Some((lives - bankrupt) / lives)), true, false),
                    ((number shares "bankruptShare", number shares "stressFreeShare"), shares.["testedAtRequirement"].GetValue<bool>(), shares.["fromMeasurement"].GetValue<bool>()),
                    fun (_, tested, measured) -> (None, None), tested, measured)
            let line =
                $"Provisional: Main {(inputs ()).currentRulesVersion} Vanguard, {Month.toString candidate}, {name} Requirement {Gapped.dollars requirement}; "
                + $"correlation {first}: {fst printed} (grid point); correlation {second}: {snd printed} (grid point)"
            check.Equal<string list>([ line ], lines |> List.filter (fun l -> l.Contains $"{Month.toString candidate}, {name} Requirement "), fun e -> e @ e)

    [<Fact>]
    member _.``REQ-MC-13.9 REQ-MC-13.4 a Run re-run on eight threads and on two stores every row, each tested amount's count of Lives included, identical bit for bit to the same Run made on one thread, ids, times and thread count aside`` () =
        let check = Check()
        let onOne = (uninterrupted fixture).wholeSnapshot
        // Amounts decided before their last Life, the agreement's among them, where several threads simulate Lives past the one
        // that decides: $12,000 failed in the first candidate's agreement at its 101st Life.
        let failedInAgreement =
            onOne.rows.gridPoints
            |> List.filter (fun ((kind, _, _, _, value), g) ->
                kind = Main && value = 1 && g.candidate = (inputs ()).candidates.[0] && g.search = AvailableSearch && float g.amountToday = 12000.0)
            |> List.map (fun (_, g) -> g.passed, g.livesEvaluated)
        check.Equal<(bool * int) list>([ false, 101 ], failedInAgreement, dropFirst)
        // Every table's rows (a grid point's count of Lives and its Life-by-Life outcomes among its columns), every unit's
        // Lives and counts of unsettled plans, the header and the report.
        for threads in [ 8; 2 ] do
            assertIdentical check onOne (rerunOn fixture threads)

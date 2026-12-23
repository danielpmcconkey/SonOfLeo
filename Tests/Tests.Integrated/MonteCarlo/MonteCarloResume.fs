module Tests.Integrated.MonteCarlo.MonteCarloResume

// Save as you go, resume and progress (REQ-MC-13.6, 13.7), on a Run made through the Run's own routes against the
// SonOfLeo test database and the throwaway results database. A Run is interrupted after k units by a test seam that
// stops the Run, not by a test-only database object; resumed by its id; and compared, every stored row and the
// report with ids and times masked, with the same Run uninterrupted. Named from the spec alone (names/f2-names.md).
//
// The Run is MonteCarloCli.fs's (the invented exemplar edited to the fixture's household, as of the fixture's d3 + 5
// days, N = 1,000, one Assumption Set, a grid of $0, $10,000 and $20,000, one replay start month), with no alternate
// rules set and two candidates: the month after the as-of month (so the present-position test runs) and the one after
// that. Its units, in REQ-MC-13.8's order, are the deciding set's (Main, Vanguard) candidate units under the first
// correlation value, its present-position unit, its candidate units under the second value each followed by the
// candidate's agreement and its two measurement units, its second present-position unit; the same for the scheduled
// Social Security sensitivity and parameter uncertainty (no present-position units); then the last unit: 33 in all.
//
// The Runs are made in process through MonteCarloRoutes.runPreparedWith / runPreparedStoppingAfter / resumeWith, on the
// real Life runner wrapped to record every Retirement Life asked for. The Runs many tests read (the uninterrupted
// Run, and Runs stopped after 1 and 7 units) are made once, on first use, and deleted when the class's tests are done;
// every other Run is deleted by the test that made it.
//
// Every assertion goes through Check: with MC_PERTURB=n set, the n-th assertion of every test has its expected value
// perturbed (or its condition negated), so each can be seen to fail (names/f2-seen-to-fail.md).

open System
open System.Collections.Concurrent
open System.IO
open System.Text.Json.Nodes
open System.Text.RegularExpressions
open NodaTime
open App.Utility
open App.Utility.IAppError
open App.DataAccessLayer.QueryParameter
open App.DataAccessLayer.ExecuteReader
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarloResults
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Ui.InterfaceBridge.Routes
open Tests.Helpers
open Tests.Integrated.MonteCarlo.MonteCarloCli
open Xunit

module Resume =
    open Harness

    // ---- seeing each assertion fail ----

    let private same (a: 'T) (b: 'T) = LanguagePrimitives.GenericEqualityER a b

    let private perturbRound =
        match Environment.GetEnvironmentVariable "MC_PERTURB" with
        | null
        | "" -> 0
        | text -> int text

    /// Numbers a test's assertions in the order it makes them; with MC_PERTURB=n the n-th has its expected value
    /// perturbed (or, for a condition, the condition negated).
    type Check() =
        let mutable made = 0

        member private _.Next() =
            made <- made + 1
            made = perturbRound

        member this.Equal<'T>(expected: 'T, actual: 'T, perturb: 'T -> 'T) =
            let e = if this.Next() then perturb expected else expected
            Assert.Equal<'T>(e, actual)

        /// Value for value (NaN equal to NaN), for values too large to print: the label says what differs.
        member this.Same<'T when 'T: equality>(label: string, expected: 'T, actual: 'T, perturb: 'T -> 'T) =
            let e = if this.Next() then perturb expected else expected
            Assert.True(same e actual, label)

        member this.True(label: string, condition: bool) =
            let c = if this.Next() then not condition else condition
            Assert.True(c, label)

        member this.Near(expected: float, actual: float, tolerance: float) =
            let e = if this.Next() then expected + 10.0 * tolerance + 1.0 else expected
            Assert.InRange(actual, e - tolerance, e + tolerance)

    let dropFirst (values: 'T list) : 'T list =
        match values with
        | [] -> failwith "nothing to drop: the expected list is empty"
        | _ :: rest -> rest

    // ---- the results database ----

    let private within (keep: bool) (work: ResultsTransaction -> Result<'T, IAppError>) : 'T =
        let transaction = createResultsTransaction () |> orFail
        match work transaction with
        | Ok value ->
            (if keep then commit transaction else rollback transaction) |> orFail
            value
        | Error e ->
            rollback transaction |> ignore
            failwith (e.ToMessage())

    let private read (work: ResultsContext.ResultsContext -> Result<'T, IAppError>) : 'T =
        within false (fun t -> ResultsContext.create t (Clock.now ()) |> work)

    let header (runId: Guid) : Run.Run = read (fun c -> Run.fetchByRunId c runId)

    let runUnits (runId: Guid) : RunUnit.RunUnit list = read (fun c -> RunUnit.fetchByRunId c runId)

    let storedGridPoints (runId: Guid) : GridPoint.GridPoint list = read (fun c -> GridPoint.fetchByRunId c runId)

    /// Changes one column of a stored Run's header with plain SQL, as an operator or a fault might.
    let setColumn (runId: Guid) (column: string) (sqlValue: string) =
        within true (fun t ->
            executeResultsNonQuery
                t
                $"update montecarlo.run set {column} = {sqlValue} where run_id = @run_id;"
                [ { name = "@run_id"; value = UniqueId runId } ]
                ExactlyOne)

    /// Deletes a stored Run's units whose names begin as given with plain SQL, as a Run made before that kind of unit was
    /// has none.
    let deleteUnits (runId: Guid) (nameBegins: string) =
        within true (fun t ->
            executeResultsNonQuery
                t
                "delete from montecarlo.run_unit where run_id = @run_id and starts_with(unit_name, @name_begins);"
                [ { name = "@run_id"; value = UniqueId runId }
                  { name = "@name_begins"; value = CharString nameBegins } ]
                AnyQuantityIsAcceptable)

    /// Clears the per-Life outcomes of a stored Run's grid points with plain SQL, as a Run stored before they were kept
    /// holds none (REQ-MC-12.14's fallback).
    let clearLifeOutcomes (runId: Guid) =
        within true (fun t ->
            executeResultsNonQuery
                t
                "update montecarlo.grid_point set bankrupt_lives = null, stress_free_lives = null where scope_id in (select scope_id from montecarlo.run_scope where run_id = @run_id);"
                [ { name = "@run_id"; value = UniqueId runId } ]
                AnyQuantityIsAcceptable)

    /// Every row of every table of the results database, as a digest per table: two digests are equal only if every
    /// row is.
    let databaseDigest () : (string * int64 * string) list =
        within false (fun t ->
            executeResultsReader
                t
                "select table_name from information_schema.tables where table_schema = 'montecarlo' and table_type = 'BASE TABLE' order by table_name;"
                []
                (RowReader.getString "table_name")
                Ok
                AnyQuantityIsAcceptable
            |> Result.bind (fun tables ->
                tables
                |> List.map (fun table ->
                    executeResultsReader
                        t
                        $"select count(*) as n, coalesce(md5(string_agg(x::text, E'\\n' order by x::text)), '') as digest from montecarlo.{table} x;"
                        []
                        (fun row -> table, RowReader.getInt64 "n" row, RowReader.getString "digest" row)
                        Ok
                        ExactlyOne
                    |> Result.map List.exactlyOne)
                |> List.fold (fun acc r -> Result.bind (fun xs -> Result.map (fun x -> xs @ [ x ]) r) acc) (Ok [])))

    // ---- the Run's inputs ----

    let private preparedOnce: Lazy<MonteCarloRoutes.PreparedRun * string> option ref = ref None
    let private gate = obj ()

    /// The configuration as Run A's, with the candidates the month after the as-of month and the one after that, and no
    /// alternate rules set; `edit` changes it further. Returns the prepared Run and its configuration's text.
    let prepareWith (fixture: TestDataFixture) (edit: JsonNode -> unit) : MonteCarloRoutes.PreparedRun * string =
        let asOf = Shared.asOf fixture
        let routeJson, startState = readStartStateOn asOf
        let root = JsonNode.Parse(householdJsonFor startState)
        root.["test"].["searchStart"] <- JsonValue.Create(monthText (monthAfter asOf 1))
        root.["test"].["searchEnd"] <- JsonValue.Create(monthText (monthAfter asOf 2))
        edit root
        let household = root.ToJsonString()
        let embedded = MonteCarloRoutes.embeddedTexts () |> orFail
        let sources: MonteCarloRoutes.RunSources =
            { startState = routeJson
              householdJson = household
              rulesJson = embedded.embeddedRulesJson
              alternateRules = []
              assumptionSetsJson = embedded.embeddedAssumptionSetsJson
              marketHistoryVersionJson = embedded.embeddedMarketHistoryVersionJson
              marketHistoryCsv = embedded.embeddedMarketHistoryCsv }
        (MonteCarloRoutes.prepare sources |> orFail), household

    /// The Run every test here makes, prepared once.
    let prepared (fixture: TestDataFixture) : MonteCarloRoutes.PreparedRun =
        lock gate (fun () ->
            match preparedOnce.Value with
            | Some p -> fst p.Value
            | None ->
                let p = lazy (prepareWith fixture ignore)
                preparedOnce.Value <- Some p
                fst p.Value)

    /// The Run's units' names in REQ-MC-13.8's order.
    let unitNames (p: MonteCarloRoutes.PreparedRun) : string list =
        FiTest.unitsOf p.fiTestInputs |> List.map (FiTest.unitNameOf p.fiTestInputs)

    // ---- making Runs ----

    /// The real Life runner, recording every Retirement Life asked of it; `decorate` may change a Life's outcome. On more
    /// than one thread that includes Lives past the one that decides an amount, which the Run discards (REQ-MC-13.9).
    type Recorder(decorate: LifeRequest -> RetirementOutcome -> RetirementOutcome) =
        let retirements = ConcurrentQueue<LifeRequest>()
        let runnersMade = ref 0
        new() = Recorder(fun _ outcome -> outcome)
        member _.Retirements: LifeRequest list = List.ofSeq retirements
        member _.RunnersMade: int = runnersMade.Value

        member _.Factory: MonteCarloRoutes.RunnerFactory =
            fun inputs ->
                runnersMade.Value <- runnersMade.Value + 1
                let inner = LifeRunner.create inputs :> ILifeRunner
                { new ILifeRunner with
                    member _.runProjection request = inner.runProjection request

                    member _.runRetirement request =
                        retirements.Enqueue request
                        inner.runRetirement request |> Result.map (decorate request) }

    /// A Life of the Future sets (not a replay) under the correlation value, in the search, at the grid amount.
    let isScanAt (correlation: float) (search: SearchKind) (amount: float) (request: LifeRequest) : bool =
        let tested =
            match request.scope.searchKind, request.pair with
            | AvailableSearch, Pair(available, _) -> Some(float available)
            | TotalSearch, Pair(available, locked) -> Some(float (available + locked))
            | _, Unrescaled -> None
        request.scope.stockBondCorrelation = correlation
        && request.scope.searchKind = search
        && tested = Some amount
        && (match request.source with
            | FromFutureSet _ -> true
            | Replay _ -> false)

    /// The Life's outcome made bankrupt (and so not Stress-free) where `applies` holds of its request.
    let bankruptWhere (applies: LifeRequest -> bool) (request: LifeRequest) (outcome: RetirementOutcome) : RetirementOutcome =
        if applies request then
            { outcome with
                bankruptcy = Some { month = request.candidate; yearsShort = 1.0 }
                stressFree = false }
        else
            outcome

    /// One call of a Run's route: its outcome, the log it wrote, the Lives it asked for, and its report directory.
    type Execution =
        { outcome: Result<string, IAppError>
          log: string list
          recorder: Recorder
          directory: string }

    /// Runs and directories to delete: a test's own (disposed at the test's end) or the class's shared ones.
    type Made() =
        let runs = ConcurrentBag<Guid>()
        let directories = ConcurrentBag<string>()
        member _.Run(runId: Guid) = runs.Add runId
        member _.Directory(path: string) = directories.Add path

        member this.Execution(e: Execution) =
            this.Directory e.directory
            for runId in runIdsNamedIn (String.concat "\n" e.log) do
                this.Run runId

        interface IDisposable with
            member _.Dispose() =
                for runId in Seq.distinct runs do
                    deleteRun runId
                for directory in directories do
                    deleteDirectory directory

    let private executeWith
        (recorder: Recorder)
        (made: Made)
        (onLog: string -> unit)
        (call: Recorder -> (string -> unit) -> string -> Result<string, IAppError>)
        =
        let directory = freshDirectory ()
        let lines = ConcurrentQueue<string>()
        let log (line: string) =
            lines.Enqueue line
            onLog line
        let outcome =
            try
                call recorder log directory
            finally
                made.Execution
                    { outcome = Ok ""
                      log = List.ofSeq lines
                      recorder = recorder
                      directory = directory }
        { outcome = outcome
          log = List.ofSeq lines
          recorder = recorder
          directory = directory }

    let runIdOfOutput (output: string) : Guid =
        runIdIn { exitCode = 0; stdout = output; stderr = ""; invokedAt = Instant.MinValue; exitedAt = Instant.MinValue }

    /// The Run uninterrupted, on the recorder and number of threads given; returns its id.
    let wholeOn (recorder: Recorder) (threads: int) (made: Made) (onLog: string -> unit) (p: MonteCarloRoutes.PreparedRun) : Guid * Execution =
        let e =
            executeWith recorder made onLog (fun recorder log directory -> MonteCarloRoutes.runPreparedWith recorder.Factory log directory threads p)
        runIdOfOutput (orFail e.outcome), e

    /// The Run uninterrupted, on the real Lives and four threads; returns its id.
    let whole (made: Made) (onLog: string -> unit) (p: MonteCarloRoutes.PreparedRun) : Guid * Execution = wholeOn (Recorder()) 4 made onLog p

    /// The id a stopped Run's error names, after the number of units given.
    let stoppedId (k: int) (outcome: Result<string, IAppError>) : Guid =
        match outcome with
        | Error(:? MonteCarloError as e) ->
            match e with
            | RunStoppedAfterUnits(runId, units) when units = k -> Guid.Parse runId
            | other -> failwith $"the Run was not stopped after {k} units: {other}"
        | Error other -> failwith $"the Run was not stopped after {k} units: {other.ToMessage()}"
        | Ok output -> failwith $"the Run was not stopped after {k} units; it completed: {output}"

    /// The Run stopped once k units are stored (0: after its header, before any unit), on the recorder and number of
    /// threads given; returns its id.
    let stoppedOn (recorder: Recorder) (threads: int) (made: Made) (onLog: string -> unit) (k: int) (p: MonteCarloRoutes.PreparedRun) : Guid * Execution =
        let e =
            executeWith recorder made onLog (fun recorder log directory ->
                MonteCarloRoutes.runPreparedStoppingAfter recorder.Factory log directory threads k p)
        // A Run stopped after its header logs nothing: its id is only in the error.
        let runId = stoppedId k e.outcome
        made.Run runId
        runId, e

    let stopped (made: Made) (onLog: string -> unit) (k: int) (p: MonteCarloRoutes.PreparedRun) : Guid * Execution =
        stoppedOn (Recorder()) 4 made onLog k p

    /// The Run stopped once k units are stored, on a runner whose Lives' outcomes `decorate` changes.
    let stoppedDecorated (made: Made) (decorate: LifeRequest -> RetirementOutcome -> RetirementOutcome) (k: int) (p: MonteCarloRoutes.PreparedRun) =
        stoppedOn (Recorder decorate) 4 made ignore k p

    /// A resume of the Run by its id, stopped again after `stopAgain` units when given, on the recorder and number of
    /// threads given.
    let resumedOn (recorder: Recorder) (threads: int) (made: Made) (onLog: string -> unit) (stopAgain: int option) (runId: Guid) : Execution =
        executeWith recorder made onLog (fun recorder log directory ->
            MonteCarloRoutes.resumeWith
                recorder.Factory
                log
                stopAgain
                { resumeRunId = runId
                  resumeReportDirectory = directory
                  resumeThreads = threads })

    let resumed (made: Made) (onLog: string -> unit) (stopAgain: int option) (runId: Guid) : Execution =
        resumedOn (Recorder()) 4 made onLog stopAgain runId

    // ---- a Run's stored rows and report, ids and times masked ----

    type UnitRow =
        { unitName: string
          ordinal: int
          lives: int64
          projectionLives: int64
          replaysPassed: bool option
          tallies: RunUnit.UnitTally list }

    type Snapshot =
        { rows: Results
          units: UnitRow list
          header: Run.Run
          report: string option }

    let unitRows (runId: Guid) : UnitRow list =
        runUnits runId
        |> List.map (fun u ->
            { unitName = u.unitName
              ordinal = u.ordinal
              lives = u.lives
              projectionLives = u.projectionLives
              replaysPassed = u.replaysPassed
              tallies = u.tallies })

    let maskedHeader (h: Run.Run) : Run.Run =
        { h with
            runId = Guid.Empty
            startedAt = Instant.MinValue
            status =
                match h.status with
                | Running -> Running
                | Ended(completion, _) -> Ended(completion, Instant.MinValue) }

    /// The report the directory holds, if any, with the Run's id and every instant masked.
    let maskedReport (runId: Guid) (directory: string) : string option =
        Directory.GetFiles(directory, "*.html")
        |> Array.tryExactlyOne
        |> Option.map (fun path ->
            let text = File.ReadAllText path
            Regex.Replace(text.Replace(string runId, "<run id>"), @"\d{4}-\d{2}-\d{2} \d{2}:\d{2} UTC", "<instant>"))

    let reportsIn (directory: string) : string list = Directory.GetFiles(directory, "*.html") |> List.ofArray

    let snapshot (runId: Guid) (reportDirectory: string) : Snapshot =
        { rows = results runId
          units = unitRows runId
          header = maskedHeader (header runId)
          report = maskedReport runId reportDirectory }

    let private perturbRows (r: Results) : Results = { r with gridPoints = dropFirst r.gridPoints }

    /// Two Runs' stored rows and reports, ids and times aside, value for value; each part first, so a failure says
    /// where.
    let assertIdentical (check: Check) (expected: Snapshot) (actual: Snapshot) =
        let e, a = expected.rows, actual.rows
        check.Same("the scopes differ", e.scopes, a.scopes, dropFirst)
        check.Same("the Projection Life records differ", e.projectionLives, a.projectionLives, dropFirst)
        check.Same("the Projected Splits differ", e.projectedSplits, a.projectedSplits, dropFirst)
        check.Same("the grid points differ", e.gridPoints, a.gridPoints, dropFirst)
        check.Same("the Requirements differ", e.requirements, a.requirements, dropFirst)
        check.Same("the Requirement measures differ", e.requirementMeasures, a.requirementMeasures, dropFirst)
        check.Same("the replay results differ", e.replayResults, a.replayResults, dropFirst)
        check.Same("the Retirement Life records differ", e.retirementLives, a.retirementLives, dropFirst)
        check.Same("the present positions differ", e.presentPositions, a.presentPositions, dropFirst)
        check.Same("the position checks differ", e.positionChecks, a.positionChecks, dropFirst)
        check.Same("the household's path differs", e.householdPath, a.householdPath, dropFirst)
        check.Same("the unsettled plans' counts differ", e.unsettledPlans, a.unsettledPlans, dropFirst)
        check.Equal<Run.Run>(expected.header, actual.header, fun h -> { h with codeVersion = h.codeVersion + " perturbed" })
        check.Equal<string option>(expected.report, actual.report, Option.map (fun r -> r + " perturbed"))
        check.Equal<UnitRow list>(expected.units, actual.units, dropFirst)

    // ---- the Runs many tests read ----

    let shared = new Made()

    let private onceFor<'T> (slot: Lazy<'T> option ref) (make: unit -> 'T) : 'T =
        lock gate (fun () ->
            match slot.Value with
            | Some r -> r.Value
            | None ->
                let r = lazy (make ())
                slot.Value <- Some r
                r.Value)

    /// The uninterrupted Run, with the header's status read after each unit it stored (from its log), and its snapshot.
    type Reference =
        { referenceId: Guid
          execution: Execution
          statusAfterUnit: (int * RunStatus) list
          finalSnapshot: Snapshot }

    let private referenceSlot: Lazy<Reference> option ref = ref None

    let reference (fixture: TestDataFixture) : Reference =
        onceFor referenceSlot (fun () ->
            let p = prepared fixture
            let statuses = ConcurrentQueue<int * RunStatus>()
            let onLog (line: string) =
                let m = Regex.Match(line, @"^Run ([0-9a-f-]{36}): unit (\d+) of \d+ stored")
                if m.Success then
                    statuses.Enqueue((int m.Groups.[2].Value, (header (Guid.Parse m.Groups.[1].Value)).status))
            let id, e = whole shared onLog p
            { referenceId = id
              execution = e
              statusAfterUnit = List.ofSeq statuses
              finalSnapshot = snapshot id e.directory })

    type StoppedRun = { stoppedRunId: Guid; stoppedExecution: Execution }

    let private stoppedSlots = ConcurrentDictionary<int, Lazy<StoppedRun>>()

    /// The Run stopped after k units, shared: never resumed.
    let sharedStopped (fixture: TestDataFixture) (k: int) : StoppedRun =
        let slot =
            lock gate (fun () ->
                stoppedSlots.GetOrAdd(
                    k,
                    fun _ ->
                        lazy
                            (let id, e = stopped shared ignore k (prepared fixture)
                             { stoppedRunId = id; stoppedExecution = e })
                ))
        slot.Value

    /// A Run stopped after its first unit and then resumed by its id: the stop's and the resume's executions, the Runs
    /// stored with the Run's configuration from the stop's start to the resume's end, and the resumed Run's snapshot.
    type StoppedAndResumed =
        { runId: Guid
          stop: Execution
          resume: Execution
          runsStored: Guid list
          resumedSnapshot: Snapshot }

    let private resumedAfterFirstSlot: Lazy<StoppedAndResumed> option ref = ref None

    let resumedAfterFirst (fixture: TestDataFixture) : StoppedAndResumed =
        onceFor resumedAfterFirstSlot (fun () ->
            let p = prepared fixture
            let started = Clock.now ()
            let runId, stop = stopped shared ignore 1 p
            let resume = resumed shared ignore None runId
            orFail resume.outcome |> ignore
            { runId = runId
              stop = stop
              resume = resume
              runsStored = MonteCarloResultsStore.runIdsSince started p.sources.householdJson
              resumedSnapshot = snapshot runId resume.directory })

    /// The Run uninterrupted, its progress read after each unit it stored (from its log) and, all the while, by a
    /// second thread reading it again and again.
    type ReadWhileRunning =
        { readRunId: Guid
          readExecution: Execution
          // (unit just stored, units done, units remaining) as progress gave them then.
          readAfterUnit: (int * int * int) list
          pollerReads: int
          pollerReadsWhileIncomplete: int
          pollerErrors: string list
          readSnapshot: Snapshot }

    let private readWhileRunningSlot: Lazy<ReadWhileRunning> option ref = ref None

    let readWhileRunning (fixture: TestDataFixture) : ReadWhileRunning =
        onceFor readWhileRunningSlot (fun () ->
            let p = prepared fixture
            let runIdSeen: Guid option ref = ref None
            let finished = ref false
            let afterUnit = ConcurrentQueue<int * int * int>()
            let errors = ConcurrentQueue<string>()
            let reads = ref 0
            let incomplete = ref 0
            let onLog (line: string) =
                let started = Regex.Match(line, @"^Run ([0-9a-f-]{36}):")
                if started.Success && runIdSeen.Value.IsNone then runIdSeen.Value <- Some(Guid.Parse started.Groups.[1].Value)
                let m = Regex.Match(line, @"^Run ([0-9a-f-]{36}): unit (\d+) of \d+ stored")
                if m.Success then
                    let json = JsonNode.Parse(MonteCarloRoutes.progress (Guid.Parse m.Groups.[1].Value) true |> orFail)
                    afterUnit.Enqueue((int m.Groups.[2].Value, json.["unitsDone"].GetValue<int>(), json.["unitsRemaining"].GetValue<int>()))
            let poller =
                Threading.Tasks.Task.Run(fun () ->
                    while not finished.Value do
                        match runIdSeen.Value with
                        | Some runId ->
                            match MonteCarloRoutes.progress runId true with
                            | Ok text ->
                                reads.Value <- reads.Value + 1
                                if not (JsonNode.Parse(text).["complete"].GetValue<bool>()) then incomplete.Value <- incomplete.Value + 1
                            | Error e -> errors.Enqueue(e.ToMessage())
                        | None -> ()
                        Threading.Thread.Sleep 20)
            let runId, e =
                try
                    whole shared onLog p
                finally
                    finished.Value <- true
                    poller.Wait()
            { readRunId = runId
              readExecution = e
              readAfterUnit = List.ofSeq afterUnit
              pollerReads = reads.Value
              pollerReadsWhileIncomplete = incomplete.Value
              pollerErrors = List.ofSeq errors
              readSnapshot = snapshot runId e.directory })

    /// The Run stopped after 4 units (both correlation values' candidate units for the first candidate, no agreement and no
    /// measurement), its Lives in the Available search at $10,000 under the second correlation value made bankrupt:
    /// under the first value that candidate's least passing Available amount is $10,000, under the second $20,000.
    let private secondValueHigherSlot: Lazy<Guid> option ref = ref None

    let secondValueHigher (fixture: TestDataFixture) : Guid =
        onceFor secondValueHigherSlot (fun () ->
            let p = prepared fixture
            let second = p.fiTestInputs.secondCorrelation
            fst (stoppedDecorated shared (bankruptWhere (isScanAt second AvailableSearch 10000.0)) 4 p))

    /// The Life's outcome, a replay's or a Future's, made Stress-free with no bankruptcy where `applies` holds of its request.
    let private fineWhere (applies: LifeRequest -> bool) (request: LifeRequest) (outcome: RetirementOutcome) : RetirementOutcome =
        if applies request then
            { outcome with
                bankruptcy = None
                stressFree = true
                replayWindow = Some { windowEnd = request.candidate; fundedRatioAtEndOfLivedWindow = 3.0 } }
        else
            outcome

    /// In the Available search under the correlation value, every Life at $0 fine (its replays too) and every Life at
    /// $10,000 bankrupt. The search comes to $0 and tests $10,000 to confirm it; that fails above $0, which passed, so its
    /// least passing amount is the ceiling, $20,000.
    let middleFailing (correlation: float) (request: LifeRequest) (outcome: RetirementOutcome) : RetirementOutcome =
        let atNothing (r: LifeRequest) =
            r.scope.stockBondCorrelation = correlation
            && r.scope.searchKind = AvailableSearch
            && (match r.pair with
                | Pair(available, _) -> float available = 0.0
                | Unrescaled -> false)
        outcome |> fineWhere atNothing request |> bankruptWhere (isScanAt correlation AvailableSearch 10000.0) request

    /// The Run stopped after its first unit, its Lives as `middleFailing` makes them under the first correlation value.
    let private middleFailsSlot: Lazy<Guid> option ref = ref None

    let middleFails (fixture: TestDataFixture) : Guid =
        onceFor middleFailsSlot (fun () ->
            let p = prepared fixture
            fst (stoppedDecorated shared (middleFailing p.fiTestInputs.firstCorrelation) 1 p))

    /// The Run stopped after its first unit, its Lives in the Available search at $20,000 (the ceiling) under the first
    /// correlation value made bankrupt: the search fails at its ceiling and tests nothing else.
    let private ceilingFailsSlot: Lazy<Guid> option ref = ref None

    let ceilingFails (fixture: TestDataFixture) : Guid =
        onceFor ceilingFailsSlot (fun () ->
            let p = prepared fixture
            let first = p.fiTestInputs.firstCorrelation
            fst (stoppedDecorated shared (bankruptWhere (isScanAt first AvailableSearch 20000.0)) 1 p))

    // ---- progress, and what it should say from the stored rows ----

    let progressJson (runId: Guid) : JsonNode = JsonNode.Parse(MonteCarloRoutes.progress runId true |> orFail)

    let progressText (runId: Guid) : string = MonteCarloRoutes.progress runId false |> orFail

    let entries (json: JsonNode) : JsonNode list = json.["candidates"].AsArray() |> List.ofSeq

    let text (node: JsonNode) (name: string) : string = node.[name].GetValue<string>()

    let number (node: JsonNode) (name: string) : float option =
        let value: JsonNode = node.[name]
        if isNull value then None else Some(value.GetValue<float>())

    let entryFor (json: JsonNode) (kind: string) (candidate: Month.Month) : JsonNode option =
        entries json
        |> List.tryFind (fun e -> text e "kind" = kind && text e "assumptionSet" = "Vanguard" && text e "candidate" = Month.toString candidate)

    /// One search of one candidate under one correlation value, as the grid points stored say it should be reported:
    /// the least amount at and above which every tested amount passes (none when the ceiling fails), the shares of that
    /// point's Lives, and the tested amounts failing above the lowest passing one.
    type Alone =
        { least: float option
          bankrupt: float option
          stressFree: float option
          failingAbove: float list }

    let aloneFrom (points: GridPoint.GridPoint list) : Alone =
        let ascending = points |> List.sortBy _.amountToday
        let leastPoint =
            ascending
            |> List.indexed
            |> List.tryFind (fun (i, _) -> ascending |> List.skip i |> List.forall _.passed)
            |> Option.map snd
        let lowestPassing = ascending |> List.tryFind _.passed
        { least = leastPoint |> Option.map (fun p -> float p.amountToday)
          bankrupt = leastPoint |> Option.map (fun p -> float p.bankruptCount / float p.livesEvaluated)
          stressFree = leastPoint |> Option.map (fun p -> float p.stressFreeCount / float p.livesEvaluated)
          failingAbove =
            match lowestPassing with
            | None -> []
            | Some lowest -> ascending |> List.filter (fun p -> not p.passed && p.amountToday > lowest.amountToday) |> List.map (fun p -> float p.amountToday) }

    /// A stored Run's grid points of one scope (kind and correlation value), candidate and search.
    let pointsOf (runId: Guid) (kind: ScopeKind) (correlation: float) (candidate: Month.Month) (search: SearchKind) : GridPoint.GridPoint list =
        let scopes = (stored runId).scopes
        let scopeId = (scopes |> List.find (fun s -> s.kind = kind && s.correlation = correlation)).scopeId
        storedGridPoints runId |> List.filter (fun g -> g.scopeId = scopeId && g.candidate = candidate && g.search = search)

    /// A progress entry's search under one correlation value, as reported.
    let reportedAlone (entry: JsonNode) (correlation: float) (search: string) : Alone =
        let under = entry.["byCorrelation"].AsArray() |> Seq.find (fun c -> c.["correlation"].GetValue<float>() = correlation)
        let s = under.["searches"].AsArray() |> Seq.find (fun x -> text x "search" = search)
        { least = number s "leastPassingToday"
          bankrupt = number s "bankruptShare"
          stressFree = number s "stressFreeShare"
          failingAbove = s.["failingAbovePassingToday"].AsArray() |> Seq.map (fun a -> a.GetValue<float>()) |> List.ofSeq }

    let correlationsReported (entry: JsonNode) : float list =
        entry.["byCorrelation"].AsArray() |> Seq.map (fun c -> c.["correlation"].GetValue<float>()) |> List.ofSeq

    /// The unit's kind as its name gives it: a unit's name is kind|set kind|rules|Assumption Set|...
    let unitKindIn (unitName: string) : string = unitName.Split('|').[0]

    /// The mean Retirement Lives of the stored units of a kind, of every stored unit when none of the kind is.
    let meanOfKind (stored: RunUnit.RunUnit list) (kind: string) : float =
        match stored |> List.filter (fun u -> unitKindIn u.unitName = kind) with
        | [] -> stored |> List.averageBy (fun u -> float u.lives)
        | ofKind -> ofKind |> List.averageBy (fun u -> float u.lives)

    /// The seconds per Life the stored units took and the hours left of a Run of the units named, as REQ-MC-13.7 says
    /// (F2-S11-3): each remaining unit's Retirement Lives as `meanOf` its kind, plus 2 × 2 × 1,000 Projection Lives for each
    /// set whose Projection Lives have not run. A unit's own Lives are its Retirement Lives, the Projection Lives stored
    /// with it apart.
    let hoursExpected (stored: RunUnit.RunUnit list) (names: string list) (meanOf: string -> float) : float * float =
        let secondsPerLife = (stored |> List.sumBy _.seconds) / float (stored |> List.sumBy (fun u -> u.lives + u.projectionLives))
        let projectionLives = 4000.0
        let setOf (name: string) = if unitKindIn name = "final" then None else Some(String.Join("|", name.Split('|').[1..3]))
        let storedNames = stored |> List.map _.unitName |> Set.ofList
        let remaining = names |> List.filter (fun n -> not (storedNames.Contains n))
        let setsStarted = stored |> List.choose (fun u -> setOf u.unitName) |> Set.ofList
        let setsToStart = remaining |> List.choose setOf |> List.distinct |> List.filter (fun set -> not (setsStarted.Contains set))
        let remainingLives = (remaining |> List.sumBy (unitKindIn >> meanOf)) + float setsToStart.Length * projectionLives
        secondsPerLife, remainingLives * secondsPerLife / 3600.0

    // ---- which stored rows are which unit's ----

    /// A set's scope (kind, rules set, Assumption Set): a sensitivity is a set of its own (REQ-MC-13.6).
    let setScope (inputs: FiTest.FiTestInputs) (s: UnitOrder.RunSet) : ScopeKind * string * string =
        let group = FiTest.groupsOfRun inputs |> List.item s.groupIndex
        let kind =
            match group.searchedVariants.[s.variantIndex], group.kind with
            | ScopeVariant.ScheduledSocialSecurity, _ -> ScopeKind.ScheduledSocialSecurity
            | ScopeVariant.SpouseIncome, _ -> ScopeKind.SpouseIncome
            | ScopeVariant.ParameterUncertainty, _ -> ScopeKind.ParameterUncertainty
            | ScopeVariant.Baseline, Scopes.AlternateRulesSensitivity -> AlternateRules
            | ScopeVariant.Baseline, _ -> Main
        kind, group.rulesVersion, group.assumptionSet

    /// The scope a group's Projection Lives and Projected Splits are stored under.
    let projectionScope (inputs: FiTest.FiTestInputs) (groupIndex: int) : ScopeKind * string * string =
        let group = FiTest.groupsOfRun inputs |> List.item groupIndex
        let kind =
            match group.kind with
            | Scopes.MainSearch -> Main
            | Scopes.AlternateRulesSensitivity -> AlternateRules
            | Scopes.ParameterUncertaintySensitivity -> ScopeKind.ParameterUncertainty
        kind, group.rulesVersion, group.assumptionSet

    /// A whole Run's grid points at one candidate of a set under one correlation value, split into those its own searches
    /// tested, by the search's rule on the stored verdicts, and those the candidate's agreement added.
    let searchedAndAgreed (inputs: FiTest.FiTestInputs) (whole: Results) (s: UnitOrder.RunSet) (c: int) (k: int) =
        let kind, rules, set = setScope inputs s
        let candidate = List.item k inputs.candidates
        let here =
            whole.gridPoints |> List.filter (fun ((sk, sr, sa, _, ordinal), g) -> sk = kind && sr = rules && sa = set && ordinal = c && g.candidate = candidate)
        let searchesRun = here |> List.map (fun (_, g) -> g.search) |> List.distinct
        let searched =
            [ for search in searchesRun do
                  let ceiling = if search = AvailableSearch && searchesRun.Length = 2 then inputs.availableCeiling else inputs.gridCeiling
                  let grid = Grid.amounts inputs.gridBands ceiling
                  let verdict i = here |> List.tryPick (fun (_, g) -> if g.search = search && g.amountToday = grid.[i] then Some g.passed else None)
                  for i in (GridSearch.bisect grid.Length inputs.confirmationCount verdict).Value.testedIndices -> search, grid.[i] ]
            |> Set.ofList
        here |> List.partition (fun (_, g) -> searched.Contains((g.search, g.amountToday)))

    /// Of a whole Run's rows, those the given units store (REQ-MC-13.6): a candidate unit's grid points; those an agreement
    /// added; a measurement unit's measures under its value (and, under the first value, the candidate's Requirements and
    /// replays); a present-position unit's rows; the last unit's rows that span candidates; and a set's Projection Lives and
    /// Projected Splits with its first unit. The scopes are written with the header.
    let rowsOf (inputs: FiTest.FiTestInputs) (whole: Results) (units: UnitOrder.UnitKey list) : Results =
        let candidates = inputs.candidates |> List.toArray
        let correlations = [| inputs.firstCorrelation; inputs.secondCorrelation |]
        let isRequirementOf (s: UnitOrder.RunSet) (k: int) (key: RequirementKey) =
            let kind, rules, set = setScope inputs s
            key.kind = kind && key.rulesVersion = rules && key.assumptionSet = set && key.candidate = candidates.[k]
        let groups =
            units
            |> List.choose (fun u ->
                match u with
                | UnitOrder.CandidateUnit(s, _, _)
                | UnitOrder.AgreementUnit(s, _)
                | UnitOrder.MeasurementUnit(s, _, _)
                | UnitOrder.PresentUnit(s, _) -> Some s.groupIndex
                | UnitOrder.FinalUnit -> None)
            |> List.distinct
            |> List.map (projectionScope inputs)
        let last = units |> List.contains UnitOrder.FinalUnit
        { scopes = whole.scopes
          projectionLives = whole.projectionLives |> List.filter (fun ((k, r, a, _, _), _) -> List.contains (k, r, a) groups)
          projectedSplits = whole.projectedSplits |> List.filter (fun x -> List.contains (x.kind, x.rulesVersion, x.assumptionSet) groups)
          gridPoints =
            units
            |> List.collect (fun u ->
                match u with
                | UnitOrder.CandidateUnit(s, c, k) -> fst (searchedAndAgreed inputs whole s c k)
                | UnitOrder.AgreementUnit(s, k) -> [ 0; 1 ] |> List.collect (fun c -> snd (searchedAndAgreed inputs whole s c k))
                | _ -> [])
            |> List.sort
          requirements =
            units
            |> List.collect (fun u ->
                match u with
                | UnitOrder.MeasurementUnit(s, 0, k) -> whole.requirements |> List.filter (fun r -> isRequirementOf s k r.key)
                | _ -> [])
            |> List.sort
          requirementMeasures =
            units
            |> List.collect (fun u ->
                match u with
                | UnitOrder.MeasurementUnit(s, c, k) ->
                    whole.requirementMeasures |> List.filter (fun m -> isRequirementOf s k m.requirement && m.correlation = correlations.[c])
                | _ -> [])
            |> List.sort
          replayResults =
            units
            |> List.collect (fun u ->
                match u with
                | UnitOrder.MeasurementUnit(s, 0, k) -> whole.replayResults |> List.filter (fun r -> isRequirementOf s k r.requirement)
                | _ -> [])
            |> List.sort
          retirementLives = if last then whole.retirementLives else []
          presentPositions =
            units
            |> List.collect (fun u ->
                match u with
                | UnitOrder.PresentUnit(s, c) ->
                    let _, _, set = setScope inputs s
                    whole.presentPositions |> List.filter (fun x -> x.assumptionSet = set && x.correlation = correlations.[c])
                | _ -> [])
            |> List.sort
          positionChecks = if last then whole.positionChecks else []
          householdPath = if last then whole.householdPath else []
          unsettledPlans = if last then whole.unsettledPlans else [] }

    /// The names of the units a Run's log says were stored, in the order stored.
    let storedNamesIn (log: string list) : string list =
        log
        |> List.choose (fun line ->
            let m = Regex.Match(line, @": unit \d+ of \d+ stored, (.+) \(\d+ Lives")
            if m.Success then Some m.Groups.[1].Value else None)

    // ---- more money never worse (REQ-MC-12.14), worked here from the stored grid points ----

    /// A wrong-way pair among a stored Run's grid points, found by REQ-MC-12.14's own formula (F4-3): on any two amounts
    /// of one scope (kind, rules set, Assumption Set, correlation value), candidate and search, the bankruptcy share
    /// rising or the Stress-free share falling by more than two standard errors of the difference, each share and its
    /// standard error √(p(1 − p)/n) over the n Lives its point ran. The difference is paired where both points hold
    /// per-Life outcomes: the mean over Lives 1 to the smaller count of each Life's outcome at the higher amount less its
    /// outcome at the lower, its standard error √((mean of squares − squared mean)/m); otherwise the two shares'
    /// difference with the independent error √(se₁² + se₂²). A point that ran no Life (failed on a replay) has no share:
    /// no pair with it is compared.
    type WrongWayFound =
        { wwKind: ScopeKind
          wwRules: string
          wwSet: string
          wwCandidate: Month.Month
          wwSearch: SearchKind
          wwCorrelation: float
          wwBankruptcy: bool
          wwLower: float
          wwHigher: float
          wwLowerShare: float
          wwLowerError: float
          wwHigherShare: float
          wwHigherError: float
          // The higher amount's outcome less the lower's, and its standard error; paired or independent.
          wwDifference: float
          wwDifferenceError: float
          wwPaired: bool }

    /// The paired difference over Lives 1 to m (higher less lower) and its standard error, worked Life by Life.
    let private pairedOver (lower: LifeBits.LifeBits) (higher: LifeBits.LifeBits) (m: int) : float * float =
        let each = [ for n in 1..m -> (if LifeBits.get higher n then 1.0 else 0.0) - (if LifeBits.get lower n then 1.0 else 0.0) ]
        let mean = List.average each
        let squares = each |> List.averageBy (fun d -> d * d)
        mean, sqrt (max 0.0 (squares - mean * mean) / float m)

    /// Every pair of a stored Run's grid amounts (of one scope, candidate and search) that both ran Lives, each share's
    /// move: (the pair, how far the share moved the wrong way, positive when worse).
    let private pairMoves (runId: Guid) : (WrongWayFound * float) list =
        let scopes = (stored runId).scopes |> List.map (fun s -> s.scopeId, s) |> Map.ofList
        storedGridPoints runId
        |> List.groupBy (fun g -> g.scopeId, g.candidate, g.search)
        |> List.collect (fun ((scopeId, candidate, search), points) ->
            let scope = scopes.[scopeId]
            let ascending = points |> List.sortBy _.amountToday
            [ for i in 0 .. ascending.Length - 2 do
                  for j in i + 1 .. ascending.Length - 1 -> ascending.[i], ascending.[j] ]
            |> List.filter (fun (lo, hi) -> lo.livesEvaluated > 0 && hi.livesEvaluated > 0)
            |> List.collect (fun (lo, hi) ->
                let share (count: int) (p: GridPoint.GridPoint) = float count / float p.livesEvaluated
                let error (q: float) (p: GridPoint.GridPoint) = sqrt (q * (1.0 - q) / float p.livesEvaluated)
                [ true, share lo.bankruptCount lo, share hi.bankruptCount hi, lo.bankruptLives, hi.bankruptLives
                  false, share lo.stressFreeCount lo, share hi.stressFreeCount hi, lo.stressFreeLives, hi.stressFreeLives ]
                |> List.map (fun (bankruptcy, pLo, pHi, livesLo, livesHi) ->
                    let difference, differenceError, paired =
                        match livesLo, livesHi with
                        | Some a, Some b -> let d, e = pairedOver a b (min lo.livesEvaluated hi.livesEvaluated) in d, e, true
                        | _ -> pHi - pLo, sqrt (error pLo lo ** 2.0 + error pHi hi ** 2.0), false
                    let found =
                        { wwKind = scope.kind
                          wwRules = scope.rulesVersion
                          wwSet = scope.assumptionSet
                          wwCandidate = candidate
                          wwSearch = search
                          wwCorrelation = scope.correlation
                          wwBankruptcy = bankruptcy
                          wwLower = float lo.amountToday
                          wwHigher = float hi.amountToday
                          wwLowerShare = pLo
                          wwLowerError = error pLo lo
                          wwHigherShare = pHi
                          wwHigherError = error pHi hi
                          wwDifference = difference
                          wwDifferenceError = differenceError
                          wwPaired = paired }
                    found, (if bankruptcy then difference else -difference))))

    let wrongWayFound (runId: Guid) : WrongWayFound list =
        pairMoves runId |> List.filter (fun (w, worse) -> worse > 2.0 * w.wwDifferenceError) |> List.map fst

    /// The pairs whose shares moved the wrong way by any amount, with how far.
    let wrongDirectionMoves (runId: Guid) : (WrongWayFound * float) list =
        pairMoves runId |> List.filter (fun (_, worse) -> worse > 0.0)

    let private invariant = Globalization.CultureInfo.InvariantCulture
    let private ratio (v: float) = v.ToString("F4", invariant)
    let private wholeDollars (v: float) = v.ToString("N0", invariant)

    /// A pair as the printed progress words it (REQ-MC-13.7: marked provisional), the difference and its standard error
    /// last, saying which error it is.
    let progressLineOf (w: WrongWayFound) : string =
        let which = if w.wwBankruptcy then "bankruptcy share rises" else "Stress-free share falls"
        let errorKind = if w.wwPaired then "paired" else "independent"
        $"Provisional: more money worse: {scopeKindToString w.wwKind} {w.wwRules} {w.wwSet}, {Month.toString w.wwCandidate}, {searchToString w.wwSearch}, correlation {w.wwCorrelation}, Validation: {which} from ${wholeDollars w.wwLower} to ${wholeDollars w.wwHigher}: {ratio w.wwLowerShare} (standard error {ratio w.wwLowerError}) to {ratio w.wwHigherShare} (standard error {ratio w.wwHigherError}); difference {ratio w.wwDifference} (standard error {ratio w.wwDifferenceError}, {errorKind})"

    /// A pair as the report's table gives it: month, set, search, correlation, share, the lower amount and its share
    /// (standard error), the higher amount and its share (standard error), the difference (standard error).
    let reportRowOf (w: WrongWayFound) : string list =
        [ Month.toString w.wwCandidate
          $"{scopeKindToString w.wwKind} {w.wwRules} {w.wwSet}"
          searchToString w.wwSearch
          string w.wwCorrelation
          (if w.wwBankruptcy then "ran out of money (rose)" else "stress-free (fell)")
          "$" + wholeDollars w.wwLower
          $"{ratio w.wwLowerShare} ({ratio w.wwLowerError})"
          "$" + wholeDollars w.wwHigher
          $"{ratio w.wwHigherShare} ({ratio w.wwHigherError})"
          $"{ratio w.wwDifference} ({ratio w.wwDifferenceError})" ]

    /// The rows of the report's "More money never worse" table (none when it has no table).
    let moreMoneyRows (html: string) : string list list =
        let section = Regex.Match(html, "<section class=\"mc\" id=\"more-money\">(.*?)</section>", RegexOptions.Singleline)
        if not section.Success then failwith "the report has no More money never worse section"
        let cellText (cell: string) =
            let stripped = Regex.Replace(cell, "<[^>]*>", " ")
            Regex.Replace(Net.WebUtility.HtmlDecode(stripped).Replace('\u00a0', ' '), @"\s+", " ").Trim()
        let body = Regex.Match(section.Groups.[1].Value, "<tbody>(.*?)</tbody>", RegexOptions.Singleline)
        if not body.Success then
            []
        else
            Regex.Matches(body.Groups.[1].Value, "<tr>(.*?)</tr>", RegexOptions.Singleline)
            |> Seq.map (fun r ->
                Regex.Matches(r.Groups.[1].Value, "<td[^>]*>(.*?)</td>", RegexOptions.Singleline)
                |> Seq.map (fun c -> cellText c.Groups.[1].Value)
                |> List.ofSeq)
            |> List.ofSeq

    /// The printed progress's lines that speak of more money.
    let moreMoneyLines (runId: Guid) : string list =
        (progressText runId).Split('\n') |> Array.map (fun l -> l.TrimEnd '\r') |> Array.filter (fun l -> l.Contains "more money") |> List.ofArray

    /// A step of progress --json's wrongWaySteps as the printed progress words it, from the JSON's own fields.
    let wrongWayLineOfJson (x: JsonNode) : string =
        let invariant = Globalization.CultureInfo.InvariantCulture
        let field (name: string) = x.[name].GetValue<string>()
        let ratio (name: string) = x.[name].GetValue<float>().ToString("F4", invariant)
        let dollars (name: string) = x.[name].GetValue<float>().ToString("N0", invariant)
        let which =
            match field "share" with
            | "bankruptcy" -> "bankruptcy share rises"
            | "stressFree" -> "Stress-free share falls"
            | other -> failwith $"a share named {other}"
        $"""Provisional: more money worse: {field "kind"} {field "rulesVersion"} {field "assumptionSet"}, {field "candidate"}, {field "search"}, correlation {x.["correlation"].GetValue<float>()}, {field "futureSet"}: {which} from ${dollars "lowerAmountToday"} to ${dollars "higherAmountToday"}: {ratio "lowerShare"} (standard error {ratio "lowerStandardError"}) to {ratio "higherShare"} (standard error {ratio "higherStandardError"}); difference {ratio "difference"} (standard error {ratio "differenceStandardError"}, {(if x.["paired"].GetValue<bool>() then "paired" else "independent")})"""

/// Deletes the shared Runs and their directories when the class's tests are done.
type ResumeRunsCleanup() =
    interface IDisposable with
        member _.Dispose() = (Resume.shared :> IDisposable).Dispose()

open Harness
open Resume

[<Collection("SharedTestData")>]
type MonteCarloResumeTests(fixture: TestDataFixture, _cleanup: ResumeRunsCleanup) =


    let p () = prepared fixture
    let names () = unitNames (p ())
    let total () = names().Length
    let first () = (p ()).fiTestInputs.firstCorrelation
    let second () = (p ()).fiTestInputs.secondCorrelation
    let candidate (k: int) = (p ()).fiTestInputs.candidates.[k]

    /// Stops the Run after k units, checks it stopped there (Running, exactly k units stored), resumes it by its id,
    /// and compares the resumed Run with the same Run uninterrupted.
    let stopResumeAndCompare (check: Check) (k: int) =
        let r = reference fixture
        use made = new Made()
        let runId, _ = stopped made ignore k (p ())
        check.True("the stopped Run's header reads Running", ((header runId).status = Running))
        check.Equal<string list>(names () |> List.take k, unitRows runId |> List.map _.unitName, fun n -> n @ [ "perturbed" ])
        let resume = resumed made ignore None runId
        check.True($"the resume failed: %A{resume.outcome}", Result.isOk resume.outcome)
        assertIdentical check r.finalSnapshot (snapshot runId resume.directory)

    interface IClassFixture<ResumeRunsCleanup>

    // REQ-MC-13.6 — save as you go and resume

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after its header and before its first unit is stored, resumed by its id, ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside`` () =
        stopResumeAndCompare (Check()) 0

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after its first unit is stored, resumed by its id, ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside`` () =
        let check = Check()
        let r = reference fixture
        let x = resumedAfterFirst fixture
        // The Run stopped after its first unit: the stop stored exactly that unit.
        check.Equal<string list>([ names().Head ], storedNamesIn x.stop.log, fun n -> n @ [ "perturbed" ])
        assertIdentical check r.finalSnapshot x.resumedSnapshot

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after a unit in the middle of its order, resumed by its id, ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside`` () =
        // 33 units, each of the three sets' two candidates with an agreement: stopped after the 16th, the scheduled Social
        // Security sensitivity's agreement for the first candidate.
        let check = Check()
        check.Equal(33, total (), (+) 1)
        stopResumeAndCompare check (total () / 2)

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after its last unit is stored but before it is marked complete, resumed by its id, ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside`` () =
        let check = Check()
        let r = reference fixture
        let s = sharedStopped fixture (total ())
        // Every unit is stored, the last one included, and the header still reads Running.
        check.Equal<string list>(names (), storedNamesIn s.stoppedExecution.log, fun n -> n @ [ "perturbed" ])
        check.True("the stopped Run's header reads Running", ((header s.stoppedRunId).status = Running))
        use made = new Made()
        let resume = resumed made ignore None s.stoppedRunId
        check.True($"the resume failed: %A{resume.outcome}", Result.isOk resume.outcome)
        // The resume stored no unit: there were none left.
        check.Equal<string list>([], storedNamesIn resume.log, fun n -> n @ [ "perturbed" ])
        assertIdentical check r.finalSnapshot (snapshot s.stoppedRunId resume.directory)

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after k units holds in the results database the results of exactly those k units and of no later unit`` () =
        let check = Check()
        let r = reference fixture
        let s = sharedStopped fixture 7
        let units = FiTest.unitsOf (p ()).fiTestInputs
        // The units stored, by their rows: the first seven in the order (the first candidate's agreement the fifth), in that order.
        check.Equal<string list>(names () |> List.take 7, unitRows s.stoppedRunId |> List.map _.unitName, fun n -> n @ [ "perturbed" ])
        // Their results, each row as the uninterrupted Run stored it for those units, and no other row.
        let expected = rowsOf (p ()).fiTestInputs r.finalSnapshot.rows (units |> List.take 7)
        let actual = results s.stoppedRunId
        check.Same("the scopes differ", expected.scopes, actual.scopes, dropFirst)
        check.Same("the Projection Life records differ", expected.projectionLives, actual.projectionLives, dropFirst)
        check.Same("the Projected Splits differ", expected.projectedSplits, actual.projectedSplits, dropFirst)
        check.Same("the grid points differ", expected.gridPoints, actual.gridPoints, dropFirst)
        check.Same("the Requirements differ", expected.requirements, actual.requirements, dropFirst)
        check.Same("the Requirement measures differ", expected.requirementMeasures, actual.requirementMeasures, dropFirst)
        check.Same("the replay results differ", expected.replayResults, actual.replayResults, dropFirst)
        check.Same("the present positions differ", expected.presentPositions, actual.presentPositions, dropFirst)
        // No row of a later unit: the last unit's rows (Retirement Lives, position checks, path, counts) are absent.
        check.True("a later unit's Retirement Lives are stored", List.isEmpty actual.retirementLives)
        check.True("a later unit's position checks are stored", List.isEmpty actual.positionChecks)
        check.True("a later unit's household path is stored", List.isEmpty actual.householdPath)
        check.True("a later unit's unsettled plans' counts are stored", List.isEmpty actual.unsettledPlans)
        // And the seven units' rows are not the whole Run's: a later unit's grid points exist in the uninterrupted Run.
        check.True("the seven units' grid points are the whole Run's", expected.gridPoints.Length < r.finalSnapshot.rows.gridPoints.Length)

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after its first unit holds results for exactly one candidate under one Assumption Set and correlation value`` () =
        let check = Check()
        let s = sharedStopped fixture 1
        let actual = results s.stoppedRunId
        // Its grid points are one candidate's (the first), under one set (Main, Vanguard) and one value (the first).
        check.Equal<((ScopeKind * string * string * float * int) * Month.Month) list>(
            [ (Main, (p ()).rulesVersion, "Vanguard", first (), 0), candidate 0 ],
            actual.gridPoints |> List.map (fun (scope, g) -> scope, g.candidate) |> List.distinct,
            fun e -> e @ [ e.Head ])
        check.Equal(1, unitRows s.stoppedRunId |> List.length, (+) 1)
        // No result of a measurement, a present-position test or the last unit.
        check.True("Requirements are stored", List.isEmpty actual.requirements)
        check.True("Requirement measures are stored", List.isEmpty actual.requirementMeasures)
        check.True("replay results are stored", List.isEmpty actual.replayResults)
        check.True("present positions are stored", List.isEmpty actual.presentPositions)
        check.True("Retirement Lives are stored", List.isEmpty actual.retirementLives)
        check.True("the household's path is stored", List.isEmpty actual.householdPath)

    [<Fact>]
    member _.``REQ-MC-13.6 a Run resumed after k units were stored runs exactly the units not stored, none of the k again`` () =
        let check = Check()
        let x = resumedAfterFirst fixture
        // The resume stored every unit but the first, in order.
        check.Equal<string list>(names().Tail, storedNamesIn x.resume.log, fun n -> n @ [ n.Head ])
        // The same on one thread, where no Life is simulated past the one that decides its amount (REQ-MC-13.9), so the
        // Lives asked for are exactly the units': the Retirement Lives the stop and the resume asked for, together, are the
        // uninterrupted Run's, Life for Life and as many times each. A unit run again would ask for its Lives a second time.
        // (A Run asks for some Lives twice, a search's at the amount its measurement then measures, so the two executions'
        // Lives are compared as counts, not as sets.)
        use made = new Made()
        let _, uninterrupted = wholeOn (Recorder()) 1 made ignore (p ())
        let runId, stop = stoppedOn (Recorder()) 1 made ignore 1 (p ())
        let resume = resumedOn (Recorder()) 1 made ignore None runId
        check.True($"the resume failed: %A{resume.outcome}", Result.isOk resume.outcome)
        check.True("the stop asked for no Life", not stop.recorder.Retirements.IsEmpty)
        check.Same(
            "the stop's and the resume's Lives are not the uninterrupted Run's",
            List.sort uninterrupted.recorder.Retirements,
            List.sort (stop.recorder.Retirements @ resume.recorder.Retirements),
            dropFirst)

    [<Fact>]
    member _.``REQ-MC-13.6 a resumed Run keeps the id it was started with, and the resume stores no second Run`` () =
        let check = Check()
        let x = resumedAfterFirst fixture
        check.Equal(x.runId, runIdOfOutput (orFail x.resume.outcome), fun _ -> Guid.NewGuid())
        check.Equal<Guid list>([ x.runId ], runIdsNamedIn (String.concat "\n" x.resume.log), fun ids -> ids @ ids)
        check.Equal<Guid list>([ x.runId ], x.runsStored, fun ids -> ids @ ids)

    [<Fact>]
    member _.``REQ-MC-13.6 a Run's header reads incomplete after every stored unit before its last, and complete once its last unit is stored`` () =
        let check = Check()
        let r = reference fixture
        // Read after each unit was stored, from the Run's log.
        check.Equal<int list>([ 1 .. total () ], r.statusAfterUnit |> List.map fst, fun n -> n.Tail)
        check.True(
            $"the header read other than Running before the last unit: %A{r.statusAfterUnit}",
            r.statusAfterUnit |> List.filter (fun (unit, _) -> unit < total ()) |> List.forall (fun (_, status) -> status = Running))
        check.True(
            $"the Run's header does not read complete: %A{(header r.referenceId).status}",
            (match (header r.referenceId).status with
             | Ended(RunCompleted, _) -> true
             | _ -> false))

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped before it is complete has written no report`` () =
        let check = Check()
        // Stopped after its first unit, after seven, and after its last unit before it was marked complete.
        for k in [ 1; 7; total () ] do
            let s = sharedStopped fixture k
            check.Equal(k, storedNamesIn s.stoppedExecution.log |> List.length, (+) 1)
            check.Equal<string list>([], reportsIn s.stoppedExecution.directory, fun n -> n @ [ "perturbed" ])
        // The uninterrupted Run wrote its report into the same kind of directory.
        check.Equal(1, reportsIn (reference fixture).execution.directory |> List.length, (+) 1)

    [<Fact>]
    member _.``REQ-MC-13.6 a resume under a code version other than the stored Run's is refused, simulating nothing and storing nothing`` () =
        let check = Check()
        use made = new Made()
        let runId, _ = stopped made ignore 1 (p ())
        let running = (header runId).codeVersion
        setColumn runId "code_version" "'another code version'"
        let before = databaseDigest ()
        let resume = resumed made ignore None runId
        match resume.outcome with
        | Error(:? MonteCarloError as e) ->
            match e with
            | CodeVersionMismatch(stored, now) ->
                check.Equal("another code version", stored, fun v -> v + " perturbed")
                check.Equal(running, now, fun v -> v + " perturbed")
            | other -> Assert.Fail $"Wrong error. {other}"
        | Error other -> Assert.Fail $"Wrong error. {other.ToMessage()}"
        | Ok _ -> Assert.Fail "Expected failure; got success"
        check.Equal(0, resume.recorder.RunnersMade, (+) 1)
        check.True("the refused resume asked for a Life", List.isEmpty resume.recorder.Retirements)
        check.Same("the refused resume changed the results database", before, databaseDigest (), dropFirst)

    [<Fact>]
    member _.``REQ-MC-13.6 a resume whose stored inputs no longer match the fingerprint its header recorded is refused, simulating nothing and storing nothing`` () =
        let check = Check()
        use made = new Made()
        let runId, _ = stopped made ignore 1 (p ())
        let recorded = (header runId).inputsSha256
        check.True("the Run recorded no fingerprint", recorded.IsSome)
        // The stored configuration changed: its Horizon age set to 99.
        setColumn runId "household_config" "jsonb_set(household_config::jsonb, '{horizonAge}', '99')::json"
        let before = databaseDigest ()
        let resume = resumed made ignore None runId
        match resume.outcome with
        | Error(:? MonteCarloError as e) ->
            match e with
            | RunInputsFingerprintMismatch(id, fingerprint, now) ->
                check.Equal(string runId, id, fun v -> v + " perturbed")
                check.Equal(recorded.Value, fingerprint, fun v -> v + " perturbed")
                check.True("the fingerprint of the stored inputs did not change", now <> fingerprint)
            | other -> Assert.Fail $"Wrong error. {other}"
        | Error other -> Assert.Fail $"Wrong error. {other.ToMessage()}"
        | Ok _ -> Assert.Fail "Expected failure; got success"
        check.Equal(0, resume.recorder.RunnersMade, (+) 1)
        check.True("the refused resume asked for a Life", List.isEmpty resume.recorder.Retirements)
        check.Same("the refused resume changed the results database", before, databaseDigest (), dropFirst)

    [<Fact>]
    member _.``REQ-MC-13.6 a resume reads nothing from SonOfLeo: SonOfLeo's data changed after the stop leaves the resumed Run identical to the same Run uninterrupted`` () =
        let check = Check()
        let r = reference fixture
        let asOf = Shared.asOf fixture
        use made = new Made()
        let mutable entry = None
        try
            // Stopped after its header (so the resume simulates every unit from what it reads).
            let runId, _ = stopped made ignore 0 (p ())
            entry <- Some(postCashEntry asOf 9000.00M)
            // SonOfLeo now reads differently for the as-of date: $9,000 more household cash in F-1275.
            let _, storedState = storedStartState (header runId)
            let _, nowRead = readStartStateOn asOf
            check.Equal(balanceOf "F-1275" storedState + 9000.0<usdToday>, balanceOf "F-1275" nowRead, fun b -> b + 1.0<usdToday>)
            let resume = resumed made ignore None runId
            check.True($"the resume failed: %A{resume.outcome}", Result.isOk resume.outcome)
            assertIdentical check r.finalSnapshot (snapshot runId resume.directory)
        finally
            deleteEntry entry

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after a set's first unit has stored that set's Projected Split`` () =
        let check = Check()
        let r = reference fixture
        let s = sharedStopped fixture 1
        let split kind = r.finalSnapshot.rows.projectedSplits |> List.filter (fun x -> x.kind = kind)
        let storedSplits = (results s.stoppedRunId).projectedSplits
        // The deciding set's Projected Split at each candidate, as the uninterrupted Run stored it.
        check.Equal(2, split Main |> List.length, (+) 1)
        check.Same("the deciding set's Projected Split differs or is missing", split Main, storedSplits |> List.filter (fun x -> x.kind = Main), dropFirst)
        // Parameter uncertainty, whose first unit is not stored, has none yet.
        check.True("parameter uncertainty's Projected Split is stored before its first unit", storedSplits |> List.forall (fun x -> x.kind = Main))

    // REQ-MC-13.7 — progress

    [<Fact>]
    member _.``REQ-MC-13.7 progress on a Run stopped after k units reports k units done and the Run's other units remaining`` () =
        let check = Check()
        let s = sharedStopped fixture 7
        let json = progressJson s.stoppedRunId
        check.Equal(7, json.["unitsDone"].GetValue<int>(), (+) 1)
        check.Equal(total () - 7, json.["unitsRemaining"].GetValue<int>(), (+) 1)
        check.True("the printed progress does not say 7 units done, 26 remaining", (progressText s.stoppedRunId).Contains $"7 units done, {total () - 7} remaining")

    [<Fact>]
    member _.``REQ-MC-13.7 progress reports the hours left as the remaining units' Lives at the seconds per Life the stored units took`` () =
        let check = Check()
        let r = reference fixture
        let s = sharedStopped fixture 7
        let stored = runUnits s.stoppedRunId
        // Every kind but the last unit's has a stored unit, the agreement among them.
        let secondsPerLife, expectedHours = hoursExpected stored (r.finalSnapshot.units |> List.map _.unitName) (meanOfKind stored)
        let json = progressJson s.stoppedRunId
        let reportedPerLife = (number json "secondsPerLife").Value
        check.Near(secondsPerLife, reportedPerLife, secondsPerLife * 1e-9)
        check.Near(expectedHours, (number json "hoursLeft").Value, expectedHours * 1e-9)

    [<Fact>]
    member _.``REQ-MC-13.7 progress reports, for each candidate finished under a set and correlation value, its Available and Total Requirements, the bankruptcy and Stress-free shares at them, and every tested amount that failed above a passing one`` () =
        let check = Check()
        let s = sharedStopped fixture 7
        let json = progressJson s.stoppedRunId
        // Seven units: the deciding set's first candidate under both values, agreed and measured, its second under the first value.
        let finished =
            entries json
            |> List.collect (fun e -> correlationsReported e |> List.map (fun c -> text e "kind", text e "candidate", c))
        check.Equal<(string * string * float) list>(
            [ "Main", Month.toString (candidate 0), first ()
              "Main", Month.toString (candidate 0), second ()
              "Main", Month.toString (candidate 1), first () ],
            finished,
            fun e -> e.Tail)
        for _, month, c in finished do
            let k = if month = Month.toString (candidate 0) then 0 else 1
            let entry = (entryFor json "Main" (candidate k)).Value
            // The candidate has locked funds, so both searches: the Available and the Total Requirement.
            for search, name in [ AvailableSearch, "Available"; TotalSearch, "Total" ] do
                check.Equal<Alone>(aloneFrom (pointsOf s.stoppedRunId Main c (candidate k) search), reportedAlone entry c name, fun a -> { a with least = Some 1.0 })
        // A tested amount failing above a passing one: the Run whose $10,000 fails under the first value where $0 passes.
        let failing = middleFails fixture
        let entry = (entryFor (progressJson failing) "Main" (candidate 0)).Value
        check.Equal<float list>([ 10000.0 ], (reportedAlone entry (first ()) "Available").failingAbove, fun a -> a @ a)
        check.Equal<Alone>(aloneFrom (pointsOf failing Main (first ()) (candidate 0) AvailableSearch), reportedAlone entry (first ()) "Available", fun a -> { a with failingAbove = [] })

    [<Fact>]
    member _.``REQ-MC-13.7 progress reports a finished candidate that does not pass at the ceiling under a correlation value as unreachable`` () =
        let check = Check()
        let failing = ceilingFails fixture
        let ceiling = pointsOf failing Main (first ()) (candidate 0) AvailableSearch |> List.maxBy _.amountToday
        check.Equal(20000.0, float ceiling.amountToday, (+) 1.0)
        check.True("the ceiling passes", not ceiling.passed)
        let entry = (entryFor (progressJson failing) "Main" (candidate 0)).Value
        check.Equal<float option>(None, (reportedAlone entry (first ()) "Available").least, fun _ -> Some 20000.0)
        check.True(
            "the printed progress does not report the Available search unreachable",
            (progressText failing).Contains $"correlation {first ()}, Available: least passing unreachable")

    [<Fact>]
    member _.``REQ-MC-13.7 progress reports no Requirement or shares for a candidate none of whose units is stored`` () =
        let check = Check()
        let s = sharedStopped fixture 1
        let json = progressJson s.stoppedRunId
        // The first candidate's unit is stored; nothing of the second candidate is.
        check.True("the stored candidate is not reported", (entryFor json "Main" (candidate 0)).IsSome)
        check.Equal<string list>(
            [],
            entries json |> List.filter (fun e -> text e "candidate" = Month.toString (candidate 1)) |> List.map (fun e -> e.ToJsonString()),
            fun e -> e @ [ "perturbed" ])
        let lines = (progressText s.stoppedRunId).Split('\n') |> List.ofArray
        check.Equal<string list>([], lines |> List.filter (fun l -> l.Contains(", " + Month.toString (candidate 1))), fun e -> e @ [ "perturbed" ])

    [<Fact>]
    member _.``REQ-MC-13.7 progress reports each set's Projected Split once that set's first unit is stored`` () =
        let check = Check()
        let r = reference fixture
        use made = new Made()
        // Before any unit: no Projected Split.
        let none, _ = stopped made ignore 0 (p ())
        check.True("a Projected Split is reported before any unit is stored", (progressJson none).["projectedSplits"].AsArray().Count = 0)
        // After the deciding set's first unit: its Projected Split at each candidate, as stored.
        let s = sharedStopped fixture 1
        let json = progressJson s.stoppedRunId
        // Reported in progress's own section of Projected Splits (F2-S11-4), at every candidate, finished or not.
        let reportedSplits = json.["projectedSplits"].AsArray() |> List.ofSeq
        for split in r.finalSnapshot.rows.projectedSplits |> List.filter (fun x -> x.kind = Main) do
            let reported =
                reportedSplits
                |> List.tryFind (fun x -> text x "kind" = "Main" && text x "candidate" = Month.toString split.candidate)
                |> Option.map (fun x -> (number x "availableToday").Value, (number x "lockedToday").Value)
            check.Equal<(float * float) option>(Some(float split.availableToday, float split.lockedToday), reported, fun _ -> None)
        // Parameter uncertainty's first unit is not stored: no Projected Split of its.
        check.True("parameter uncertainty's Projected Split is reported", reportedSplits |> List.forall (fun x -> text x "kind" <> "ParameterUncertainty"))

    [<Fact>]
    member _.``REQ-MC-13.7 every figure progress reports is marked provisional`` () =
        let check = Check()
        let s = sharedStopped fixture 7
        let json = progressJson s.stoppedRunId
        let marked (node: JsonNode) = not (isNull node.["provisional"]) && node.["provisional"].GetValue<bool>()
        // Every object holding a figure: the Run's own (units, hours), each Projected Split, each search's figures under
        // a value, each Requirement and each of its shares.
        let figures =
            [ json ]
            @ (entries json |> List.choose (fun e -> Option.ofObj e.["projectedSplit"]))
            @ (entries json |> List.collect (fun e -> e.["byCorrelation"].AsArray() |> Seq.collect (fun c -> c.["searches"].AsArray()) |> List.ofSeq))
            @ (entries json |> List.collect (fun e -> e.["requirements"].AsArray() |> List.ofSeq))
            @ (entries json |> List.collect (fun e -> e.["requirements"].AsArray() |> Seq.collect (fun r -> r.["shares"].AsArray()) |> List.ofSeq))
        check.True("too few figures to say anything", figures.Length > 10)
        check.Equal<string list>([], figures |> List.filter (marked >> not) |> List.map (fun n -> n.ToJsonString()), fun e -> e @ [ "perturbed" ])
        // In print: every line but the first, which names the Run and says it is incomplete.
        let lines = (progressText s.stoppedRunId).Split('\n') |> Array.map (fun l -> l.TrimEnd '\r') |> List.ofArray
        check.True("the first line names the Run", lines.Head.StartsWith $"Run {s.stoppedRunId}")
        check.Equal<string list>([], lines.Tail |> List.filter (fun l -> not (l.StartsWith "Provisional:")), fun e -> e @ [ "perturbed" ])

    [<Fact>]
    member _.``REQ-MC-13.7 under one correlation value alone, progress gives as a candidate's Requirement that value's least tested amount at and above which every tested amount passes`` () =
        let check = Check()
        let s = sharedStopped fixture 1
        let entry = (entryFor (progressJson s.stoppedRunId) "Main" (candidate 0)).Value
        // Only the first value is stored for the candidate.
        check.Equal<float list>([ first () ], correlationsReported entry, fun e -> e @ e)
        for search, name in [ AvailableSearch, "Available"; TotalSearch, "Total" ] do
            let expected = (aloneFrom (pointsOf s.stoppedRunId Main (first ()) (candidate 0) search)).least
            check.True($"{name}: the grid gives no least passing amount", expected.IsSome)
            check.Equal<float option>(expected, (reportedAlone entry (first ()) name).least, Option.map ((+) 1.0))

    [<Fact>]
    member _.``REQ-MC-13.7 under one correlation value alone, progress gives a candidate's shares as those of its grid point's Lives, a point decided early counting only the Lives it ran`` () =
        let check = Check()
        let s = sharedStopped fixture 1
        let entry = (entryFor (progressJson s.stoppedRunId) "Main" (candidate 0)).Value
        let points = pointsOf s.stoppedRunId Main (first ()) (candidate 0) AvailableSearch
        let least = (aloneFrom points).least.Value
        let point = points |> List.find (fun g -> float g.amountToday = least)
        // The point was decided early: fewer Lives than N ran at it, and some were bankrupt.
        check.True($"the point ran every Life: {point.livesEvaluated}", point.livesEvaluated < 1000)
        check.True("no Life at the point was bankrupt", point.bankruptCount > 0)
        let reported = reportedAlone entry (first ()) "Available"
        check.Near(float point.bankruptCount / float point.livesEvaluated, reported.bankrupt.Value, 1e-12)
        check.Near(float point.stressFreeCount / float point.livesEvaluated, reported.stressFree.Value, 1e-12)

    [<Fact>]
    member _.``REQ-MC-13.7 once both correlation values are stored for a candidate but not its agreement, progress gives as its Requirement the larger of the two values' least passing amounts`` () =
        let check = Check()
        let runId = secondValueHigher fixture
        let leastUnder c = (aloneFrom (pointsOf runId Main c (candidate 0) AvailableSearch)).least
        // Under the first value $10,000; under the second, its $10,000 Lives made bankrupt, $20,000.
        check.Equal<float option list>([ Some 10000.0; Some 20000.0 ], [ leastUnder (first ()); leastUnder (second ()) ], fun e -> e.Tail)
        let entry = (entryFor (progressJson runId) "Main" (candidate 0)).Value
        let available = entry.["requirements"].AsArray() |> Seq.find (fun x -> text x "search" = "Available")
        check.Equal<float option>(Some 20000.0, number available "requirementToday", Option.map ((+) 1.0))

    [<Fact>]
    member _.``REQ-MC-13.7 once a candidate's measurement is stored, progress gives as its shares the measurement's`` () =
        let check = Check()
        let s = sharedStopped fixture 7
        let measures = (results s.stoppedRunId).requirementMeasures
        let entry = (entryFor (progressJson s.stoppedRunId) "Main" (candidate 0)).Value
        for search, name in [ AvailableSearch, "Available"; TotalSearch, "Total" ] do
            let requirement = entry.["requirements"].AsArray() |> Seq.find (fun x -> text x "search" = name)
            for c in [ first (); second () ] do
                // The measurement's figures on the test Future set (REQ-MC-12.6).
                let measured =
                    measures
                    |> List.find (fun m -> m.requirement.kind = Main && m.requirement.candidate = candidate 0 && m.requirement.search = search && m.correlation = c && m.futureSet = Test)
                let shares = requirement.["shares"].AsArray() |> Seq.find (fun x -> x.["correlation"].GetValue<float>() = c)
                check.Equal<float * float>((measured.bankruptShare, measured.stressFreeShare), ((number shares "bankruptShare").Value, (number shares "stressFreeShare").Value), fun (b, f) -> b + 1.0, f)
        // The measurement's shares are not the grid point's: the first value's Available point had 2 bankrupt of 902.
        let point = (aloneFrom (pointsOf s.stoppedRunId Main (first ()) (candidate 0) AvailableSearch))
        let measuredAvailable = measures |> List.find (fun m -> m.requirement.candidate = candidate 0 && m.requirement.search = AvailableSearch && m.correlation = first () && m.futureSet = Test)
        check.True("the measurement's bankruptcy share equals the grid point's", point.bankrupt <> Some measuredAvailable.bankruptShare)

    [<Fact>]
    member _.``REQ-MC-13.7 progress --json writes JSON holding the same units, hours left, figures and provisional marks as the printed progress`` () =
        let check = Check()
        let s = sharedStopped fixture 7
        let json = progressJson s.stoppedRunId
        let printed = (progressText s.stoppedRunId).Split('\n') |> Array.map (fun l -> l.TrimEnd '\r') |> List.ofArray
        let invariant = Globalization.CultureInfo.InvariantCulture
        let dollars (v: float) = "$" + v.ToString("N0", invariant)
        let share (v: float option) = v |> Option.map (fun x -> (x * 100.0).ToString("F1", invariant) + "%") |> Option.defaultValue "none"
        let amount (v: float option) = v |> Option.map dollars |> Option.defaultValue "unreachable"
        let hours = (number json "hoursLeft").Value.ToString("F1", invariant)
        // Every line the JSON's content gives, as the printed progress words it, each marked provisional.
        let fromJson =
            [ $"""Provisional: {json.["unitsDone"]} units done, {json.["unitsRemaining"]} remaining, about {hours} hours left""" ]
            // Each set's Projected Split, in its own section (F2-S11-4).
            @ (json.["projectedSplits"].AsArray()
               |> Seq.map (fun x ->
                   $"""Provisional: Projected Split of {text x "kind"} {text x "rulesVersion"} {text x "assumptionSet"} at {text x "candidate"}: available {dollars (number x "availableToday").Value}, locked {dollars (number x "lockedToday").Value}""")
               |> List.ofSeq)
            @ (entries json
               |> List.collect (fun e ->
                   let name = $"""{text e "kind"} {text e "rulesVersion"} {text e "assumptionSet"}, {text e "candidate"}"""
                   let split =
                       Option.ofObj e.["projectedSplit"]
                       |> Option.map (fun x -> $"""Provisional: {name}: Projected Split available {dollars (number x "availableToday").Value}, locked {dollars (number x "lockedToday").Value}""")
                       |> Option.toList
                   let alone =
                       e.["byCorrelation"].AsArray()
                       |> Seq.collect (fun c ->
                           c.["searches"].AsArray()
                           |> Seq.map (fun x ->
                               let failing = x.["failingAbovePassingToday"].AsArray() |> Seq.map (fun a -> dollars (a.GetValue<float>())) |> List.ofSeq
                               let failingText = if failing.IsEmpty then "none" else String.concat ", " failing
                               $"""Provisional: {name}, correlation {c.["correlation"].GetValue<float>()}, {text x "search"}: least passing {amount (number x "leastPassingToday")}, bankrupt {share (number x "bankruptShare")}, Stress-free {share (number x "stressFreeShare")}; tested amounts failing above a passing one: {failingText}"""))
                       |> List.ofSeq
                   let combined =
                       e.["requirements"].AsArray()
                       |> Seq.map (fun r ->
                           let shares =
                               r.["shares"].AsArray()
                               |> Seq.map (fun x ->
                                   let measured = x.["fromMeasurement"].GetValue<bool>()
                                   let source = if measured then "measured" else "grid point"
                                   if not measured && not (x.["testedAtRequirement"].GetValue<bool>()) && (number r "requirementToday").IsSome then
                                       $"""correlation {x.["correlation"].GetValue<float>()}: no shares yet (its search did not test this amount)"""
                                   else
                                       $"""correlation {x.["correlation"].GetValue<float>()}: bankrupt {share (number x "bankruptShare")}, Stress-free {share (number x "stressFreeShare")} ({source})""")
                               |> String.concat "; "
                           let requirement =
                               match number r "requirementToday" with
                               | Some a -> dollars a
                               | None -> $"""unreachable at {dollars (number r "ceilingToday").Value}"""
                           $"""Provisional: {name}, {text r "search"} Requirement {requirement}; {shares}""")
                       |> List.ofSeq
                   split @ alone @ combined))
            // More money never worse (REQ-MC-12.14): each wrong-way step, or the line saying there is none.
            @ (match json.["wrongWaySteps"].AsArray() |> List.ofSeq with
               | [] -> [ "Provisional: more money never worse: no wrong-way pair among the tested amounts" ]
               | steps -> steps |> List.map wrongWayLineOfJson)
        check.True("too few lines to say anything", fromJson.Length > 5)
        check.Equal<string list>(fromJson, printed.Tail, fun e -> e.Tail)
        check.True("the JSON is not marked provisional", json.["provisional"].GetValue<bool>())

    [<Fact>]
    member _.``REQ-MC-13.7 progress leaves every row of the results database as it was`` () =
        let check = Check()
        let s = sharedStopped fixture 7
        let before = databaseDigest ()
        let printed = progressText s.stoppedRunId
        let json = progressJson s.stoppedRunId
        check.True("progress said nothing", printed.Length > 0 && json.["unitsDone"].GetValue<int>() = 7)
        check.Same("progress changed the results database", before, databaseDigest (), dropFirst)

    [<Fact>]
    member _.``REQ-MC-13.7 progress read while a Run is running reports the units it has stored so far`` () =
        let check = Check()
        let q = readWhileRunning fixture
        // Read as each unit was stored, while the Run ran on: i units done, the rest remaining.
        check.Equal<(int * int * int) list>(
            [ for i in 1 .. total () -> i, i, total () - i ],
            q.readAfterUnit,
            fun e -> e.Tail)

    [<Fact>]
    member _.``REQ-MC-13.7 a Run whose progress is read while it runs ends with stored rows and a report identical to the same Run never read`` () =
        let check = Check()
        let r = reference fixture
        let q = readWhileRunning fixture
        // Progress was read while the Run ran: after every unit, and by a second thread throughout.
        check.Equal(total (), q.readAfterUnit.Length, (+) 1)
        check.True($"the second thread read no incomplete Run ({q.pollerReads} reads)", q.pollerReadsWhileIncomplete > 0)
        check.Equal<string list>([], q.pollerErrors, fun e -> e @ [ "perturbed" ])
        assertIdentical check r.finalSnapshot q.readSnapshot

    [<Fact>]
    member _.``REQ-MC-12.14 REQ-MC-13.7 progress names every wrong-way pair among the stored grid points with the two amounts, both shares and their standard errors, and the difference and its standard error, marked provisional`` () =
        let check = Check()
        // The Run stopped after its first unit with its Lives in the Available search under the first value fine at $0 and
        // bankrupt at $10,000: the bankruptcy share rises from $0 to $10,000.
        let runId = middleFails fixture
        let found = wrongWayFound runId
        check.True(
            $"no bankruptcy step from $0 to $10,000 among the stored points: %A{found}",
            found
            |> List.exists (fun w -> w.wwBankruptcy && w.wwSearch = AvailableSearch && w.wwCorrelation = first () && w.wwLower = 0.0 && w.wwHigher = 10000.0))
        // Every step found, each as one printed line marked provisional; no other line speaks of more money worse.
        check.Equal<string list>(found |> List.map progressLineOf |> List.sort, moreMoneyLines runId |> List.sort, fun e -> e.Tail)

    [<Fact>]
    member _.``REQ-MC-12.14 REQ-MC-13.7 progress names no wrong-way step when the stored grid points' shares move only the right way or within two standard errors of the difference`` () =
        let check = Check()
        use made = new Made()
        // The Run stopped after its first unit with the first four Lives at the ceiling ($20,000) of the Available
        // search under the first value made bankrupt: from $10,000 to $20,000 the bankruptcy share rises, and the
        // Stress-free share falls, by a few Lives in some 900, within two standard errors.
        let runId, _ = stoppedDecorated made (bankruptWhere (fun r -> isScanAt (first ()) AvailableSearch 20000.0 r && r.n <= 4)) 1 (p ())
        let moves = wrongDirectionMoves runId
        check.True(
            $"no share moves the wrong way from $10,000 to $20,000: %A{moves}",
            moves |> List.exists (fun (w, _) -> w.wwSearch = AvailableSearch && w.wwLower = 10000.0 && w.wwHigher = 20000.0))
        check.Equal<string list>([], wrongWayFound runId |> List.map progressLineOf, fun e -> e @ [ "perturbed" ])
        check.Equal<string list>([ "Provisional: more money never worse: no wrong-way pair among the tested amounts" ], moreMoneyLines runId, fun e -> e @ e)
        check.Equal(0, (progressJson runId).["wrongWaySteps"].AsArray().Count, (+) 1)

    [<Fact>]
    member _.``REQ-MC-12.14 REQ-MC-13.7 progress --json holds the same wrong-way pairs, shares, differences and standard errors as the printed progress`` () =
        let check = Check()
        let runId = middleFails fixture
        let steps = (progressJson runId).["wrongWaySteps"].AsArray() |> List.ofSeq
        check.True("progress --json names no wrong-way step", not steps.IsEmpty)
        check.Equal<string list>(steps |> List.map wrongWayLineOfJson |> List.sort, moreMoneyLines runId |> List.sort, fun e -> e.Tail)
        check.Equal<string list>(
            [],
            steps |> List.filter (fun x -> not (x.["provisional"].GetValue<bool>())) |> List.map (fun x -> x.ToJsonString()),
            fun e -> e @ [ "perturbed" ])

    [<Fact>]
    member _.``REQ-MC-12.14 the wrong-way steps a completed Run's report names are exactly those the check finds on the Run's stored grid points`` () =
        let check = Check()
        use made = new Made()
        // The Run stopped after its first unit with its Lives in the Available search under the first value fine at $0 and
        // bankrupt at $10,000 (a wrong-way step among its grid points), then resumed to its end.
        let runId, _ = stoppedDecorated made (middleFailing (first ())) 1 (p ())
        let resume = resumed made ignore None runId
        check.True($"the resume failed: %A{resume.outcome}", Result.isOk resume.outcome)
        check.True(
            "the Run is not complete",
            (match (header runId).status with
             | Ended(RunCompleted, _) -> true
             | _ -> false))
        let found = wrongWayFound runId
        check.True("no wrong-way step among the stored grid points", not found.IsEmpty)
        let html = reportsIn resume.directory |> List.exactlyOne |> File.ReadAllText
        check.Equal<string list list>(found |> List.map reportRowOf |> List.sort, moreMoneyRows html |> List.sort, fun e -> e.Tail)

    [<Fact>]
    member _.``REQ-MC-13.7 REQ-MC-12.4 progress reports an Available Requirement unreachable at the Available ceiling, naming that ceiling, beside the candidate's Total Requirement`` () =
        let check = Check()
        use made = new Made()
        // The Run with an Available ceiling of $10,000 (the grid's ceiling $20,000), stopped after four units (the first
        // candidate under both correlation values), its Lives in the Available search at $10,000 under the first value
        // made bankrupt: the Available search fails at its ceiling, testing nothing else, so the Available Requirement is unreachable at
        // $10,000; the Total search, run to $20,000, keeps its Requirement, the larger of the two values' least passing.
        let p, _ = prepareWith fixture (fun root -> root.["test"].["availableCeiling"] <- JsonValue.Create 10000.0)
        let runId, _ = stoppedDecorated made (bankruptWhere (isScanAt p.fiTestInputs.firstCorrelation AvailableSearch 10000.0)) 4 p
        let available = pointsOf runId Main (first ()) (candidate 0) AvailableSearch
        check.Equal<float list>([ 10000.0 ], available |> List.map (fun g -> float g.amountToday) |> List.sort, fun e -> e @ [ 20000.0 ])
        let totalLeast =
            [ first (); second () ]
            |> List.map (fun c -> (aloneFrom (pointsOf runId Main c (candidate 0) TotalSearch)).least)
        check.True($"the Total search passes under both values: %A{totalLeast}", totalLeast |> List.forall Option.isSome)
        let total = totalLeast |> List.choose id |> List.max
        let entry = (entryFor (progressJson runId) "Main" (candidate 0)).Value
        let requirement (name: string) = entry.["requirements"].AsArray() |> Seq.find (fun x -> text x "search" = name)
        check.Equal<float option>(None, number (requirement "Available") "requirementToday", fun _ -> Some 10000.0)
        check.Equal<float option>(Some 10000.0, number (requirement "Available") "ceilingToday", Option.map ((+) 1.0))
        check.Equal<float option>(Some total, number (requirement "Total") "requirementToday", Option.map ((+) 1.0))
        let printed = progressText runId
        let line (search: string) =
            printed.Split('\n')
            |> Array.map (fun l -> l.TrimEnd '\r')
            |> Array.tryFind (fun l -> l.Contains $", {Month.toString (candidate 0)}, {search} Requirement ")
        let availableLine = line "Available"
        let totalLine = line "Total"
        check.True($"the printed Available Requirement: %A{availableLine}", (availableLine |> Option.exists (fun l -> l.Contains "Available Requirement unreachable at $10,000;")))
        let totalText = "$" + total.ToString("N0", Globalization.CultureInfo.InvariantCulture)
        check.True($"the printed Total Requirement: %A{totalLine}", (totalLine |> Option.exists (fun l -> l.Contains $"Total Requirement {totalText};")))

    [<Fact>]
    member _.``REQ-MC-13.7 REQ-MC-12.4 progress gives as a candidate's Requirement the stored second-band grid amount at and above which every tested amount passes, when the candidate passes for good only inside the second band`` () =
        let check = Check()
        use made = new Made()
        // The Run with two grid bands, $10,000 steps up to $10,000 then $5,000 steps to the ceiling ($20,000): amounts
        // $0, $10,000, $15,000 and $20,000. Stopped after its first unit, its Lives in the Available search at $10,000
        // under the first value made bankrupt: the least tested amount at and above which every tested amount passes is $15,000, the
        // second band's, not a multiple of the first band's step.
        // The search tests $20,000, then $10,000 (the lower middle of $0 to $15,000), then $15,000, and never $0.
        let p, _ =
            prepareWith fixture (fun root ->
                root.["test"].["gridBands"] <- JsonNode.Parse """[ { "step": 10000, "upTo": 10000 }, { "step": 5000, "upTo": null } ]""")
        let runId, _ = stoppedDecorated made (bankruptWhere (isScanAt p.fiTestInputs.firstCorrelation AvailableSearch 10000.0)) 1 p
        let points = pointsOf runId Main (first ()) (candidate 0) AvailableSearch
        check.Equal<float list>([ 10000.0; 15000.0; 20000.0 ], points |> List.map (fun g -> float g.amountToday) |> List.sort, fun e -> e.Tail)
        check.Equal<float option>(Some 15000.0, (aloneFrom points).least, Option.map ((+) 5000.0))
        let entry = (entryFor (progressJson runId) "Main" (candidate 0)).Value
        check.Equal<float option>(Some 15000.0, (reportedAlone entry (first ()) "Available").least, Option.map ((+) 5000.0))
        check.True(
            "the printed progress does not give $15,000 as the least passing Available amount",
            (progressText runId).Contains $"correlation {first ()}, Available: least passing $15,000,")

    [<Fact>]
    member _.``REQ-MC-12.14 REQ-MC-13.7 progress on a stored Run holding no per-Life outcomes names its wrong-way pairs judged with the independent error, and says so`` () =
        let check = Check()
        use made = new Made()
        // A Run as middleFails (stopped after its first unit, its Lives in the Available search under the first value fine at
        // $0 and bankrupt at $10,000), its grid points' per-Life outcomes then cleared, as a Run stored before they
        // were kept. Progress judges every pair with the independent error: the pairs it names are exactly those that
        // error finds on the stored points, each marked independent, and one line says so.
        let runId, _ = stoppedDecorated made (middleFailing (first ())) 1 (p ())
        clearLifeOutcomes runId
        check.True("a grid point still holds per-Life outcomes", storedGridPoints runId |> List.forall (fun g -> g.bankruptLives.IsNone && g.stressFreeLives.IsNone))
        let found = wrongWayFound runId
        check.True($"no wrong-way pair from $0 to $10,000: %A{found}", found |> List.exists (fun w -> w.wwBankruptcy && not w.wwPaired && w.wwLower = 0.0 && w.wwHigher = 10000.0))
        let lines = moreMoneyLines runId
        let fallback = "Provisional: more money never worse: the stored grid points hold no per-Life outcomes, so pairs are judged with the independent error"
        check.Equal<string list>(fallback :: (found |> List.map progressLineOf |> List.sort), lines.Head :: (lines.Tail |> List.sort), fun e -> e.Tail)
        check.Equal(false, (progressJson runId).["wrongWayPaired"].GetValue<bool>(), not)

module Tests.Integrated.MonteCarlo.MonteCarloCli

// The Run end to end (form 5): the simulator's command line, Ui.MonteCarloCli, started as its own process from the
// test's bin directory, so it reads the SonOfLeo test database (the shared fixture, PositionsFixture) and writes the
// throwaway results test database. Two Runs are made in process instead, through the Run's own route
// (MonteCarloRoutes.runPrepared) from a recorded Run's inputs with a changed rules file and market history, because
// the current rules data and the market history are files built into the simulator: a test cannot change them on
// disk under a CLI process.
//
// The household configuration is the invented exemplar's (Tests.Helpers/MonteCarlo/household.exemplar.json), edited
// to the fixture's household: Sam Example primary (born 1982-09-30), Alex Example spouse, the fixture's Investment
// Accounts by name, every ledger cash account the Start State holds counted as household cash and every ledger
// liability excluded. The Run is made small: one Assumption Set (Vanguard), one candidate two months after the as-of
// month, a Horizon four to sixteen months out, a grid of $0, $10,000 and $20,000, one replay start month, the Floor
// at a tenth of the exemplar's. N is the minimum, 1,000.
//
// The as-of date is the fixture's d3 + 5 days (the 15th of month -2), as in StartStateRead.fs. Every Run a test makes
// is deleted by that test in a finally; the Runs shared by many tests (the CLI Run A and the in-process Run D) are
// deleted when the class's tests are done (SharedRunsCleanup).

open System
open System.Collections.Concurrent
open System.Diagnostics
open System.IO
open System.Net
open System.Security.Cryptography
open System.Text
open System.Text.Json.Nodes
open System.Text.RegularExpressions
open NodaTime
open App.Utility
open App.Utility.IAppError
open App.Utility.Json
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.StartState
open Business.FinancialServices.MonteCarloResults
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Ui.InterfaceBridge.InterfaceContracts.JournalContracts
open Ui.InterfaceBridge.InterfaceContracts.MonteCarloDataContracts
open Ui.InterfaceBridge.InterfaceContracts.MonteCarloHouseholdContracts
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloHouseholdConverters
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloStartStateConverters
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloResultsConverters
open Ui.InterfaceBridge.Routes
open Business.FinancialServices.Ledger.JournalEntryComponent
open Tests.Helpers
open Tests.Helpers.RouteResolver
open Xunit

module PF = PositionsFixture

module Harness =

    let orFail (r: Result<'T, IAppError>) : 'T = r |> Result.defaultWith (fun e -> failwith (e.ToMessage()))

    // ---- files ----

    /// The repository's root: the nearest directory above the test's bin directory holding SonOfLeo.slnx.
    let repoRoot =
        lazy
            (let rec up (d: DirectoryInfo) =
                if isNull d then failwith "no SonOfLeo.slnx above the test's bin directory"
                elif File.Exists(Path.Combine(d.FullName, "SonOfLeo.slnx")) then d.FullName
                else up d.Parent
             up (DirectoryInfo AppContext.BaseDirectory))

    let repoFile (relative: string) = File.ReadAllText(Path.Combine(repoRoot.Value, relative))

    /// The data files built into the simulator, read here from the repository as files.
    let rulesFileText () = repoFile "Src/Business.FinancialServices.MonteCarlo/RulesData/rules-2027.1.json"
    let assumptionSetsFileText () = repoFile "Src/Business.FinancialServices.MonteCarlo/AssumptionSets/assumption-sets-2026-09-30.1.json"
    let marketHistoryVersionFileText () = repoFile "Src/Business.FinancialServices.MonteCarlo/MarketHistory/market-history.version.json"
    let marketHistoryCsvFileText () = repoFile "Specs/Data/MarketHistory.csv"

    let versionIn (json: string) = (JsonNode.Parse json).["version"].GetValue<string>()

    let withVersion (version: string option) (json: string) : string =
        let root = JsonNode.Parse json
        match version with
        | Some v -> root.["version"] <- JsonValue.Create v
        | None -> root.AsObject().Remove "version" |> ignore
        root.ToJsonString()

    let sha256 (text: string) = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes text)).ToLowerInvariant()

    /// A fresh directory under the system's temporary directory: outside the repository, as a report directory must be.
    let freshDirectory () =
        let path = Path.Combine(Path.GetTempPath(), "sonofleo-mc-cli-" + Guid.NewGuid().ToString("N"))
        Directory.CreateDirectory path |> ignore
        path

    let deleteDirectory (path: string) = if Directory.Exists path then Directory.Delete(path, true)

    // ---- the configured time zone ----

    /// The time zone the CLI is configured with: the LocalizedTimeZone of the appsettings.json it reads, the test's.
    let configuredZone =
        lazy
            (let settings = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "appsettings.json")))
             DateTimeZoneProviders.Tzdb.[settings.["LocalizedTimeZone"].GetValue<string>()])

    let todayInConfiguredZone () = Clock.now().InZone(configuredZone.Value).Date

    // ---- the command line ----

    type CliOutcome = { exitCode: int; stdout: string; stderr: string; invokedAt: Instant; exitedAt: Instant }

    /// Starts Ui.MonteCarloCli from the test's bin directory with the arguments, each passed as one argument, and the
    /// environment variables given set (or removed when the value is null).
    let cliWith (environment: (string * string) list) (args: string list) : CliOutcome =
        let psi = ProcessStartInfo("dotnet")
        psi.ArgumentList.Add(Path.Combine(CliExecutor.testBinDir, "Ui.MonteCarloCli.dll"))
        for a in args do
            psi.ArgumentList.Add a
        psi.RedirectStandardOutput <- true
        psi.RedirectStandardError <- true
        psi.UseShellExecute <- false
        for name, value in environment do
            if isNull value then psi.Environment.Remove name |> ignore else psi.Environment.[name] <- value
        let invokedAt = Clock.now ()
        use proc = Process.Start psi
        let stdout = proc.StandardOutput.ReadToEndAsync()
        let stderr = proc.StandardError.ReadToEndAsync()
        proc.WaitForExit()
        let exitedAt = Clock.now ()
        { exitCode = proc.ExitCode
          stdout = stdout.Result
          stderr = stderr.Result
          invokedAt = invokedAt
          exitedAt = exitedAt }

    let cli (args: string list) = cliWith [] args

    let runIdIn (outcome: CliOutcome) : Guid =
        let m = Regex.Match(outcome.stdout, @"^Run: ([0-9a-fA-F-]{36})\s*$", RegexOptions.Multiline)
        if m.Success then Guid.Parse m.Groups.[1].Value
        else failwith $"the CLI printed no Run id (exit {outcome.exitCode}).\nstdout:\n{outcome.stdout}\nstderr:\n{outcome.stderr}"

    let asOfText (d: LocalDate) = d.ToString("yyyy-MM-dd", Globalization.CultureInfo.InvariantCulture)

    // ---- the results database ----

    // Read and cleaned through the data access layer's results functions (Tests.Helpers.MonteCarloResultsStore).
    let deleteRun (runId: Guid) = MonteCarloResultsStore.deleteRun runId

    let modelVersionColumns (runId: Guid) : int * int = MonteCarloResultsStore.modelVersionColumns runId

    /// Every Run id the CLI's output names: "Run: <id>" on stdout and "Run <id>:" in its log on stderr. A Run that wrote
    /// its header has logged its id, so these are the Runs a call made.
    let runIdsNamedIn (text: string) : Guid list =
        Regex.Matches(text, @"Run:? ([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})")
        |> Seq.map (fun m -> Guid.Parse m.Groups.[1].Value)
        |> Seq.distinct
        |> List.ofSeq

    /// The configuration's JSON with its first Floor line's name made unique to this call, which changes nothing the
    /// Run computes: a Run stored from it is found by its household text, apart from every other Run.
    let uniquelyNamed (json: string) : string =
        let root = JsonNode.Parse json
        let line = root.["floor"].AsArray().[0]
        line.["name"] <- JsonValue.Create(line.["name"].GetValue<string>() + " " + Guid.NewGuid().ToString("N"))
        root.ToJsonString()

    let private inResults (work: ResultsContext.ResultsContext -> Result<'T, IAppError>) : 'T =
        let transaction = createResultsTransaction () |> orFail
        try
            ResultsContext.create transaction (Clock.now ()) |> work |> orFail
        finally
            rollback transaction |> ignore

    let stored (runId: Guid) : StoredRun.StoredRun = inResults (fun c -> StoredRun.fetchByRunId c runId)

    let gridPoints (runId: Guid) : GridPoint.GridPoint list = inResults (fun c -> GridPoint.fetchByRunId c runId)

    // ---- the household configuration ----

    let monthText (d: LocalDate) = d.ToString("yyyy-MM", Globalization.CultureInfo.InvariantCulture)

    /// The first of the month `months` after the as-of month.
    let monthAfter (asOf: LocalDate) (months: int) = LocalDate(asOf.Year, asOf.Month, 1).PlusMonths months

    let ageOn (birthdate: LocalDate) (date: LocalDate) = Period.Between(birthdate, date, PeriodUnits.Years).Years

    /// The exemplar edited to the fixture's household as of the date, its ledger lists from the Start State as read.
    let householdJsonFor (startState: StartState) : string =
        let asOf = StartState.asOf startState
        let root = JsonNode.Parse(MonteCarloExemplar.json ())
        let set (node: JsonNode) (name: string) (raw: string) = node.[name] <- JsonNode.Parse raw
        set root "persons" $"""{{"primary":"{PF.sam}","spouse":"{PF.alex}"}}"""
        // The Horizon: the first age of Sam's at least four months after the as-of date.
        let nextAge = ageOn PF.samBirthdate asOf + 1
        let horizonAge = if PF.samBirthdate.PlusYears nextAge < asOf.PlusMonths 4 then nextAge + 1 else nextAge
        set root "horizonAge" (string horizonAge)
        set root "accounts" (
            """[{"account":"Alex Brokerage","kind":"Brokerage","targetMix":{"stocks":0.9,"bonds":0.1,"cash":0}},"""
            + """{"account":"Joint Brokerage","kind":"Brokerage","targetMix":{"stocks":0.9,"bonds":0.1,"cash":0}},"""
            + """{"account":"Alex Roth IRA","kind":"RothIra","targetMix":{"stocks":1,"bonds":0,"cash":0}},"""
            + """{"account":"Sam 401k","kind":"EmployerPlan","targetMix":{"stocks":0.7,"bonds":0.3,"cash":0}},"""
            + """{"account":"Sam HSA","kind":"Hsa","targetMix":{"stocks":0.5,"bonds":0,"cash":0.5},"hsaContribution":{"mode":"LimitLessEmployer","employerAnnualToday":1000}}]""")
        set root "assetClassMapping" (
            """{"byBenchmark":{"Example Total Market Index":"Stocks"},"byInvestmentType":{"Equity Fund":"Stocks","Bond Fund":"Bonds","""
            + """"Money Market":"Cash","International Equity Fund":"Stocks","Stable Value":"Cash"}}""")
        let codes (balances: LedgerBalance list) = balances |> List.map (fun b -> $"\"{b.code}\"") |> String.concat ","
        set root "ledger" (
            $"""{{"householdCash":[{codes (StartState.cashAccounts startState)}],"excludedCash":[],"settledLiabilities":[],"""
            + $""""excludedLiabilities":[{codes (StartState.liabilities startState)}]}}""")
        let employment = root.["employment"]
        employment.["employerPlan"].["account"] <- JsonValue.Create "Sam 401k"
        employment.["employerPlan"].AsObject().Remove "rothAccount" |> ignore
        employment.["employerPlan"].["rothDeferralPercent"] <- JsonValue.Create 0
        employment.["grants"].["outstanding"] <- JsonArray()
        root.AsObject().Remove "spouseIncome" |> ignore
        set root "loans" (
            $"""[{{"name":"Rental mortgage","balance":95000,"annualRate":0.045,"monthlyPayment":900,"nextPaymentMonth":"{monthText (monthAfter asOf 1)}","financesRental":"34 Example Avenue"}}]""")
        root.["rental"].["property"] <- JsonValue.Create "34 Example Avenue"
        // Only the Floor lines that run from the Retirement Date, at a tenth of the exemplar's amounts.
        let floor = root.["floor"].AsArray()
        let kept =
            floor
            |> Seq.filter (fun line ->
                line.["start"].GetValue<string>() = "RetirementDate"
                && (line.["end"].GetValue<string>() = "None" || line.["end"].GetValue<string>() = "RetirementDate"))
            |> Seq.map (fun line ->
                let copy = JsonNode.Parse(line.ToJsonString())
                copy.["monthlyToday"] <- JsonValue.Create(line.["monthlyToday"].GetValue<float>() / 10.0)
                if not (isNull copy.["rentalExpenseOf"]) then copy.["rentalExpenseOf"] <- JsonValue.Create "34 Example Avenue"
                copy)
            |> List.ofSeq
        root.["floor"] <- JsonArray(kept |> List.toArray)
        root.["lumpSums"] <- JsonArray()
        // The primary Person's earnings record runs to the year before the as-of year.
        let record = JsonObject()
        for year in 1997 .. asOf.Year - 1 do
            record.[string year] <- JsonValue.Create(40000 + 2000 * (year - 1997))
        root.["socialSecurity"].["primary"].["earningsRecord"] <- record
        set root.["policy"] "rothConversions" $"""{{"{asOf.Year + 1}":5000}}"""
        let test = root.["test"]
        let candidate = monthText (monthAfter asOf 2)
        test.["searchStart"] <- JsonValue.Create candidate
        test.["searchEnd"] <- JsonValue.Create candidate
        set test "assumptionSets" """["Vanguard"]"""
        set test "gridBands" """[ { "step": 10000, "upTo": null } ]"""
        test.["gridCeiling"] <- JsonValue.Create 20000
        test.["lives"] <- JsonValue.Create 1000
        set test "replays" """{"startMonths":["1973-01"],"minimumWindowYears":1}"""
        root.ToJsonString(Text.Json.JsonSerializerOptions(WriteIndented = true))

    /// The configuration's JSON with one item replaced.
    let withItem (path: string list) (raw: string) (json: string) : string =
        let root = JsonNode.Parse json
        let parent = path |> List.take (path.Length - 1) |> List.fold (fun (n: JsonNode) step -> n.[step]) root
        parent.[List.last path] <- JsonNode.Parse raw
        root.ToJsonString()

    let readStartStateOn (asOf: LocalDate) : StartStateRouteJson * StartState =
        MonteCarloStartStateRead.readStartState asOf |> orFail

    let storedStartState (run: Run.Run) : StartStateRouteJson * StartState =
        let routeJson = run.startState |> ``convert [stored Start State] to [StartStateRouteJson]`` |> orFail
        routeJson, routeJson |> ``convert [StartStateRouteJson] to [StartState]`` |> orFail

    // ---- comparing two Runs' results ----

    /// A Run's stored results with every id that names the Run itself (its id, its scopes' and Lives' ids) replaced by
    /// what it stands for, so two Runs of the same inputs compare value for value.
    type Results =
        { scopes: (ScopeKind * string * string * float * int) list
          projectionLives: ((ScopeKind * string * string * float * int) * ProjectionLife.ProjectionLife) list
          projectedSplits: ProjectedSplit.ProjectedSplit list
          gridPoints: ((ScopeKind * string * string * float * int) * GridPoint.GridPoint) list
          requirements: Requirement.Requirement list
          requirementMeasures: RequirementMeasure.RequirementMeasure list
          replayResults: ReplayResult.ReplayResult list
          retirementLives: ((ScopeKind * string * string * float * int) * RetirementLife.RetirementLife) list
          presentPositions: PresentPosition.PresentPosition list
          positionChecks: PositionCheck.PositionCheck list
          householdPath: HouseholdPath.HouseholdPath list
          unsettledPlans: UnsettledPlans.UnsettledPlans list }

    let results (runId: Guid) : Results =
        let s = stored runId
        let keyOf =
            s.scopes
            |> List.map (fun sc -> sc.scopeId, (sc.kind, sc.rulesVersion, sc.assumptionSet, sc.correlation, sc.correlationOrdinal))
            |> Map.ofList
        let noRun = Guid.Empty
        let key (k: RequirementKey) = { k with runId = noRun }
        { scopes = keyOf |> Map.toList |> List.map snd |> List.sort
          projectionLives = s.projectionLives |> List.map (fun l -> keyOf.[l.scopeId], { l with scopeId = noRun }) |> List.sort
          projectedSplits = s.projectedSplits |> List.map (fun x -> { x with runId = noRun }) |> List.sort
          gridPoints = gridPoints runId |> List.map (fun g -> keyOf.[g.scopeId], { g with scopeId = noRun }) |> List.sort
          requirements = s.requirements |> List.map (fun r -> { r with key = key r.key }) |> List.sort
          requirementMeasures = s.requirementMeasures |> List.map (fun m -> { m with requirement = key m.requirement }) |> List.sort
          replayResults = s.replayResults |> List.map (fun r -> { r with requirement = key r.requirement }) |> List.sort
          retirementLives =
            s.retirementLives
            |> List.map (fun l -> keyOf.[l.scopeId], { l with retirementLifeId = noRun; runId = noRun; scopeId = noRun })
            |> List.sort
          presentPositions = s.presentPositions |> List.map (fun x -> { x with runId = noRun }) |> List.sort
          positionChecks = s.positionChecks |> List.map (fun x -> { x with runId = noRun }) |> List.sort
          householdPath = s.householdPath |> List.map (fun x -> { x with runId = noRun }) |> List.sort
          unsettledPlans = s.unsettledPlans |> List.map (fun x -> { x with runId = noRun }) |> List.sort }

    let private same (a: 'T) (b: 'T) = LanguagePrimitives.GenericEqualityER a b

    /// Every Life record and aggregate of the two Runs, value for value; each part first, so a failure says where.
    let assertSameResults (expected: Results) (actual: Results) =
        Assert.NotEmpty expected.projectionLives
        Assert.NotEmpty expected.retirementLives
        Assert.True(same expected.scopes actual.scopes, "the scopes differ")
        Assert.True(same expected.projectionLives actual.projectionLives, "the Projection Life records differ")
        Assert.True(same expected.retirementLives actual.retirementLives, "the Retirement Life records differ")
        Assert.True(same expected.gridPoints actual.gridPoints, "the grid points differ")
        Assert.True(same expected.requirements actual.requirements, "the Requirements differ")
        Assert.True(same expected.requirementMeasures actual.requirementMeasures, "the Requirement measures differ")
        Assert.True(same expected.projectedSplits actual.projectedSplits, "the Projected Splits differ")
        Assert.True(same expected.replayResults actual.replayResults, "the replay results differ")
        Assert.True(same expected.presentPositions actual.presentPositions, "the present positions differ")
        Assert.True(same expected.positionChecks actual.positionChecks, "the position checks differ")
        Assert.True(same expected.householdPath actual.householdPath, "the household's path differs")
        Assert.True(same expected.unsettledPlans actual.unsettledPlans, "the unsettled plans' counts differ")

    // ---- changing SonOfLeo's data ----

    /// Posts, through the JournalEntry route, an entry moving the amount into F-1275 Fixture Positions Cash (a cash
    /// account the configuration counts as household cash) from F-3040 (equity, not in the Start State), dated the
    /// day before the as-of date; returns its id for the finally that deletes it.
    let postCashEntry (asOf: LocalDate) (amount: decimal) : Guid =
        let input: JournalEntryInput =
            { header = { description = "Monte Carlo CLI test: change the as-of cash"; source = Some "MonteCarloCli test"; entryDate = asOf.PlusDays -1 }
              lines =
                [ { accountCode = "F-1275"; amount = amount; lineType = "Debit"; memo = None }
                  { accountCode = "F-3040"; amount = amount; lineType = "Credit"; memo = None } ]
              externalReferences = []
              comments = [] }
        input
        |> Json.toJson
        |> Result.bind (routeUiCommandForTesting "JournalEntry" "PostNew" [])
        |> Result.bind Json.fromJson<JournalEntryReturn>
        |> orFail
        |> _.header.id

    let deleteEntry (id: Guid option) =
        id |> Option.map JournalEntryHeaderId.fromGuid |> Cleanup.cleanUpJournalEntryId |> orFail

    let balanceOf (code: string) (s: StartState) = (StartState.cashAccounts s |> List.find (fun b -> b.code = code)).balance

/// A CLI Run, as the test that made it saw it.
type CliRun =
    { runId: Guid
      asOf: LocalDate
      householdPath: string
      householdText: string
      alternatePath: string
      alternateText: string
      directory: string
      outcome: Harness.CliOutcome }

/// The Runs many tests read: made once, on first use, and deleted when the class's tests are done.
module Shared =
    open Harness

    let made = ConcurrentBag<Guid>()
    let directories = ConcurrentBag<string>()

    let asOf (fixture: TestDataFixture) = fixture.Data.positions.d3.PlusDays 5

    /// Writes the fixture household's configuration and an alternate rules file into a fresh directory.
    let writeInputs (asOf: LocalDate) (alternateVersion: string) =
        let directory = freshDirectory ()
        directories.Add directory
        let _, startState = readStartStateOn asOf
        let householdText = householdJsonFor startState
        let householdPath = Path.Combine(directory, "household.json")
        File.WriteAllText(householdPath, householdText)
        let alternateText = rulesFileText () |> withVersion (Some alternateVersion)
        let alternatePath = Path.Combine(directory, "alternate-rules.json")
        File.WriteAllText(alternatePath, alternateText)
        directory, householdPath, householdText, alternatePath, alternateText

    let alternateVersion = "2027.1-alternate-from-the-cli-test"

    let private runAOnce: Lazy<CliRun> option ref = ref None
    let private gate = obj ()

    /// Run A: the CLI's run, as of the fixture's date, with one alternate rules file, on four threads.
    let runA (fixture: TestDataFixture) : CliRun =
        lock gate (fun () ->
            match runAOnce.Value with
            | Some r -> r.Value
            | None ->
                let asOf = asOf fixture
                let r =
                    lazy
                        (let directory, householdPath, householdText, alternatePath, alternateText = writeInputs asOf alternateVersion
                         let outcome =
                             cli [ "run"; "--household"; householdPath; "--as-of"; asOfText asOf; "--alternate-rules"; alternatePath
                                   "--report-dir"; directory; "--threads"; "4" ]
                         let runId = runIdIn outcome
                         made.Add runId
                         { runId = runId
                           asOf = asOf
                           householdPath = householdPath
                           householdText = householdText
                           alternatePath = alternatePath
                           alternateText = alternateText
                           directory = directory
                           outcome = outcome })
                runAOnce.Value <- Some r
                r.Value)

    let changedRulesVersion = "2027.1-changed-in-test"
    let changedHistoryVersion = versionIn (marketHistoryVersionFileText ()) + "-changed-in-test"

    /// The market history with the stock return of every month of 1973 (the replay's months) set to -20%.
    let changedHistory () =
        let lines = marketHistoryCsvFileText().Split('\n')
        lines
        |> Array.map (fun line ->
            if line.StartsWith "1973-" then
                let cells = line.Split ','
                cells.[1] <- "-0.2"
                String.Join(",", cells)
            else
                line)
        |> fun ls -> String.Join("\n", ls)

    let private runDOnce: Lazy<Guid * string> option ref = ref None

    /// Run D: Run A's recorded inputs, with its current rules file stating another version and its market history file
    /// changed (and its version file with it), run in process through the Run's route. Returns the Run's id and the
    /// changed market history.
    let runD (fixture: TestDataFixture) : Guid * string =
        let a = runA fixture
        lock gate (fun () ->
            match runDOnce.Value with
            | Some r -> r.Value
            | None ->
                let r =
                    lazy
                        (let header = (stored a.runId).run
                         let sources = MonteCarloRoutes.sourcesOf header |> orFail
                         let csv = changedHistory ()
                         let versionJson =
                             Json.toJson<MarketHistoryVersionInput> { version = Some changedHistoryVersion; csvSha256 = sha256 csv } |> orFail
                         let changed =
                             { sources with
                                 rulesJson = sources.rulesJson |> withVersion (Some changedRulesVersion)
                                 marketHistoryCsv = csv
                                 marketHistoryVersionJson = versionJson }
                         let prepared = MonteCarloRoutes.prepare changed |> orFail
                         let directory = freshDirectory ()
                         directories.Add directory
                         let output = MonteCarloRoutes.runPrepared ignore directory 4 prepared |> orFail
                         let runId = runIdIn { exitCode = 0; stdout = output; stderr = ""; invokedAt = Instant.MinValue; exitedAt = Instant.MinValue }
                         made.Add runId
                         runId, csv)
                runDOnce.Value <- Some r
                r.Value)

/// Deletes the shared Runs and their directories when the class's tests are done.
type SharedRunsCleanup() =
    interface IDisposable with
        member _.Dispose() =
            for runId in Shared.made do
                Harness.deleteRun runId
            for directory in Shared.directories do
                Harness.deleteDirectory directory

open Harness

[<Collection("SharedTestData")>]
type MonteCarloCliTests(fixture: TestDataFixture, _cleanup: SharedRunsCleanup) =

    let runA () = Shared.runA fixture
    let headerA () = (stored (runA ()).runId).run

    /// A CLI Run the test expects refused, on the configuration given (made unique to the call). Returns the CLI's
    /// outcome and the Runs stored from this call's configuration since the call began; deletes every Run the CLI's
    /// output names, so none outlives the test.
    let refusedRun (householdText: string) (extra: string list) : CliOutcome * Guid list =
        let directory = freshDirectory ()
        try
            let path = Path.Combine(directory, "household.json")
            let text = uniquelyNamed householdText
            File.WriteAllText(path, text)
            let outcome = cli ([ "run"; "--household"; path; "--as-of"; asOfText (Shared.asOf fixture); "--report-dir"; directory ] @ extra)
            let stored = MonteCarloResultsStore.runIdsSince outcome.invokedAt text
            for runId in runIdsNamedIn (outcome.stdout + outcome.stderr) do
                deleteRun runId
            outcome, stored
        finally
            deleteDirectory directory

    /// Re-runs a stored Run through the CLI on the number of threads given; the caller deletes the new Run.
    let rerunOn (threads: int) (runId: Guid) : Guid =
        let directory = freshDirectory ()
        try
            cli [ "rerun"; string runId; "--report-dir"; directory; "--threads"; string threads ] |> runIdIn
        finally
            deleteDirectory directory

    /// Re-runs a stored Run through the CLI on four threads, as Run A was made; the caller deletes the new Run.
    let rerun (runId: Guid) : Guid = rerunOn 4 runId

    /// Run A's inputs prepared again in process, with the configuration made unique to the call: the Run's header can
    /// then be found by its household text.
    let preparedFromA () : MonteCarloRoutes.PreparedRun * string =
        let sources = MonteCarloRoutes.sourcesOf (headerA ()) |> orFail
        let household = uniquelyNamed sources.householdJson
        (MonteCarloRoutes.prepare { sources with householdJson = household } |> orFail), household

    interface IClassFixture<SharedRunsCleanup>

    // The Run's header

    [<Fact>]
    member _.``REQ-MC-13.2 a Run records a start instant no earlier than the command's invocation and no later than its exit`` () =
        let a = runA ()
        let header = headerA ()
        Assert.Equal(0, a.outcome.exitCode)
        Assert.InRange(header.startedAt, a.outcome.invokedAt, a.outcome.exitedAt)

    [<Fact>]
    member _.``REQ-MC-13.2 a Run given an as-of date records that date, not today, as its as-of date`` () =
        let a = runA ()
        // The fixture's d3 + 5 is the 15th of month -2: never today.
        Assert.NotEqual(todayInConfiguredZone (), a.asOf)
        Assert.Equal(a.asOf, (headerA ()).asOfDate)

    [<Fact>]
    member _.``REQ-MC-13.2 a Run given no as-of date records today in the configured time zone as its as-of date`` () =
        let directory = freshDirectory ()
        let mutable made = None
        try
            let todayBefore = todayInConfiguredZone ()
            let _, startState = readStartStateOn todayBefore
            let path = Path.Combine(directory, "household.json")
            File.WriteAllText(path, householdJsonFor startState)
            let outcome = cli [ "run"; "--household"; path; "--report-dir"; directory; "--threads"; "4" ]
            let runId = runIdIn outcome
            made <- Some runId
            let todayAfter = todayInConfiguredZone ()
            let header = (stored runId).run
            // Today, in the configured zone, when the Run started: the day of its start instant there, and one of the
            // days the command ran on (two only if it ran across midnight).
            Assert.Equal(header.startedAt.InZone(configuredZone.Value).Date, header.asOfDate)
            Assert.Contains(header.asOfDate, [ todayBefore; todayAfter ])
        finally
            made |> Option.iter deleteRun
            deleteDirectory directory

    [<Fact>]
    member _.``REQ-MC-2.2 REQ-MC-13.2 the Start State stored with a Run equals the Start State read from SonOfLeo for its as-of date, every Person, account, line and balance`` () =
        let a = runA ()
        let storedJson, storedState = storedStartState (headerA ())
        let readJson, readState = readStartStateOn a.asOf
        // Every route reply, as read: each reply's items, value for value. The routes promise no order (two reads of
        // the balances route list the same balances in different orders), so each reply's items, and every list within
        // them, are compared sorted.
        let rec canonical (node: JsonNode) : string =
            match node with
            | :? JsonArray as a -> "[" + (a |> Seq.map canonical |> Seq.sort |> String.concat ",") + "]"
            | :? JsonObject as o -> "{" + (o |> Seq.map (fun p -> $"\"{p.Key}\":{canonical p.Value}") |> String.concat ",") + "}"
            | null -> "null"
            | value -> value.ToJsonString()
        let items (reply: string) = (JsonNode.Parse reply).AsArray() |> Seq.map canonical |> Seq.sort |> List.ofSeq
        let replies (j: StartStateRouteJson) =
            [ "Person List", items j.personList
              "Holding FetchAsOf", items j.holdingFetchAsOf
              "InvestmentAccount List", items j.investmentAccountList
              "Account FetchAll", items j.accountFetchAll
              "Account FetchBalances", items j.accountFetchBalances
              "Property List", items j.propertyList ]
        Assert.Equal(readJson.asOf, storedJson.asOf)
        Assert.Equal<(string * string list) list>(replies readJson, replies storedJson)
        Assert.Equal<Person list>(StartState.persons readState |> List.sort, StartState.persons storedState |> List.sort)
        let accounts (st: StartState) =
            StartState.investmentAccounts st
            |> List.map (fun a -> { a with lines = a.lines |> List.map (fun l -> { l with lots = List.sort l.lots }) |> List.sort })
            |> List.sort
        Assert.Equal<InvestmentAccount list>(accounts readState, accounts storedState)
        Assert.Equal<LedgerBalance list>(StartState.cashAccounts readState |> List.sort, StartState.cashAccounts storedState |> List.sort)
        Assert.Equal<LedgerBalance list>(StartState.liabilities readState |> List.sort, StartState.liabilities storedState |> List.sort)
        Assert.Equal<Property list>(StartState.properties readState |> List.sort, StartState.properties storedState |> List.sort)
        // And, from the fixture as staged (PositionsFixture.fs): the three Persons, and Sam 401k's d3 lines.
        Assert.Equal<(string * LocalDate) list>(
            [ PF.alex, PF.alexBirthdate; PF.jordan, PF.jordanBirthdate; PF.sam, PF.samBirthdate ],
            StartState.persons storedState |> List.map (fun p -> p.name, p.birthdate) |> List.sort)
        let sam401k = StartState.investmentAccounts storedState |> List.find (fun x -> x.accountName = "Sam 401k")
        Assert.Equal<(string * float) list>(
            [ "Example Bond Fund", 2075.29; "Example Total Market Index Fund", 2152.50 ],
            sam401k.lines |> List.map (fun l -> l.securityName, Math.Round(float l.marketValue, 2)) |> List.sort)

    [<Fact>]
    member _.``REQ-MC-2.2 the stored Start State keeps, as read, an account the Run left out of the Portfolio because neither Person owns it`` () =
        let a = runA ()
        let header = headerA ()
        let _, storedState = storedStartState header
        // Jordan Custodial: Taxable, owned by Jordan Example alone, with no snapshot (PositionsFixture.fs).
        let custodial = StartState.investmentAccounts storedState |> List.find (fun x -> x.accountName = "Jordan Custodial")
        Assert.Equal(TaxTreatment.Taxable, custodial.taxTreatment)
        Assert.Equal<string list>([ PF.jordan ], custodial.owners)
        Assert.Equal(None, custodial.snapshotDate)
        Assert.Empty custodial.lines
        // The Run left it out: neither the primary Person (Sam) nor the spouse (Alex) owns it.
        let household = header.householdConfig |> readHouseholdConfig storedState |> orFail
        Assert.Equal<string list>([ "Jordan Custodial" ], HouseholdConfig.excludedAccounts household)
        Assert.DoesNotContain("Jordan Custodial", HouseholdConfig.accounts household |> List.map _.accountName)
        Assert.Equal(a.asOf, StartState.asOf storedState)

    [<Fact>]
    member _.``REQ-MC-13.2 the household configuration stored with a Run equals, value for value, the configuration file it read`` () =
        let a = runA ()
        let header = headerA ()
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse a.householdText, JsonNode.Parse header.householdConfig), "the stored configuration differs from the file")
        Assert.Equal(a.householdText, header.householdConfig)

    [<Fact>]
    member _.``REQ-MC-4.4 REQ-MC-13.2 a Run records the version its rules file states, and a rules file stating another version records that other version`` () =
        // The rules file built into the simulator states "version": "2027.1".
        let fileVersion = versionIn (rulesFileText ())
        Assert.Equal("2027.1", fileVersion)
        Assert.Equal(fileVersion, (headerA ()).rulesDataVersion)
        let runD, _ = Shared.runD fixture
        Assert.Equal(Shared.changedRulesVersion, (stored runD).run.rulesDataVersion)

    [<Fact>]
    member _.``REQ-MC-4.4 a Run given an alternate rules set records that set's version beside the current rules set's version`` () =
        let a = runA ()
        let header = headerA ()
        Assert.Equal<string list>([ Shared.alternateVersion ], header.alternateRules |> List.map _.version)
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse a.alternateText, JsonNode.Parse header.alternateRules.Head.contents), "the alternate rules stored differ from the file")
        Assert.Equal(versionIn (rulesFileText ()), header.rulesDataVersion)

    [<Fact>]
    member _.``REQ-MC-5.2 REQ-MC-13.2 a Run records each Assumption Set it used with every value it carried, filled values marked as filled`` () =
        let header = headerA ()
        let file = JsonNode.Parse(assumptionSetsFileText ())
        let storedSets = JsonNode.Parse header.assumptionSets
        let setIn (root: JsonNode) (name: string) = root.["sets"].AsArray() |> Seq.find (fun s -> s.["name"].GetValue<string>() = name)
        // The Run used Vanguard (its configuration names it): every value, convention and filled-from source as the file.
        let used = setIn storedSets "Vanguard"
        Assert.True(JsonNode.DeepEquals(setIn file "Vanguard", used), "the stored Vanguard set differs from the file")
        // Its filled values, each marked with where it was filled from (from the file): the stock and bond income
        // yields from their publishers' pages, inflation's persistence and the three correlations from Historical.
        let rec filledIn (path: string) (node: JsonNode) : (string * string) list =
            match node with
            | :? JsonObject as o ->
                let here =
                    let filled: JsonNode = o.["filledFrom"]
                    if isNull filled then [] else [ path, filled.GetValue<string>() ]
                here @ (o |> Seq.collect (fun item -> filledIn (if path = "" then item.Key else $"{path}.{item.Key}") item.Value) |> List.ofSeq)
            | _ -> []
        Assert.Equal<(string * string) list>(
            [ "bonds.incomeYield", "iShares Core U.S. Aggregate Bond ETF (AGG) product page"
              "correlations.bondInflation", "Historical"
              "correlations.stockBond", "Historical"
              "correlations.stockInflation", "Historical"
              "inflation.persistence", "Historical"
              "stocks.incomeYield", "S&P Dow Jones Indices, S&P 500 monthly factsheet" ],
            filledIn "" used |> List.sort)
        Assert.True(JsonNode.DeepEquals(file, storedSets), "the stored Assumption Sets differ from the file")

    [<Fact>]
    member _.``REQ-MC-5.9 REQ-MC-13.2 a Run records the market history file's version, and a changed market history file records a different version`` () =
        let header = headerA ()
        // The version the file beside the market history states.
        Assert.Equal(versionIn (marketHistoryVersionFileText ()), header.marketHistoryVersion)
        Assert.Equal(sha256 (marketHistoryCsvFileText ()), header.marketHistorySha256)
        let runD, changedCsv = Shared.runD fixture
        let headerD = (stored runD).run
        Assert.Equal(Shared.changedHistoryVersion, headerD.marketHistoryVersion)
        Assert.NotEqual<string>(header.marketHistoryVersion, headerD.marketHistoryVersion)
        Assert.Equal(sha256 changedCsv, headerD.marketHistorySha256)

    [<Fact>]
    member _.``REQ-MC-13.2 a Run records each Future set it simulated with the configured number of Lives in it`` () =
        let a = runA ()
        let s = stored a.runId
        // The configuration gives 1,000 Lives.
        Assert.Equal(1000, (JsonNode.Parse a.householdText).["test"].["lives"].GetValue<int>())
        // The Future sets the Run's stored Lives were simulated on.
        let simulated =
            (s.projectionLives |> List.map _.futureSet) @ (s.retirementLives |> List.map _.futureSet) |> List.distinct |> List.sort
        Assert.Equal<FutureSetId list>([ Validation; Test ], simulated)
        Assert.Equal<(FutureSetId * int) list>(
            [ Validation, 1000; Test, 1000 ],
            s.run.futureSets |> List.map (fun f -> f.futureSet, f.lives) |> List.sort)

    [<Fact>]
    member _.``REQ-MC-9.1 REQ-MC-13.2 a Run records its policy's name and version and every parameter the configuration gave it`` () =
        let a = runA ()
        let policy = (headerA ()).policy
        // The configuration's policy: baseline; buckets of 1 and 4 years; ACA cap margin $1,000; bracket fill to 12%;
        // the Roth employer plan rolled at retirement (true, 1); a $5,000 Roth conversion in the year after the as-of
        // year. Version 1 is the baseline policy's (REQ-MC-9.1: "Version 1 implements the baseline policy").
        Assert.Equal("baseline", policy.policy.name)
        Assert.Equal(1, policy.policy.version)
        Assert.Equal<(string * float) list>(
            [ "acaCapMargin", 1000.0
              "annualPlanMethod.projection", 1.0
              "bondBucketYears", 4.0
              "bracketFillTopRate", 0.12
              "cashBucketYears", 1.0
              "rollRothEmployerPlanAtRetirement", 1.0
              $"rothConversion.{a.asOf.Year + 1}", 5000.0 ],
            policy.parameters |> List.sort)

    [<Fact>]
    member _.``REQ-MC-13.2 a Run records the code version of the build that ran it`` () =
        // The build stamps the commit it was built from; the test's bin directory was built from this checkout's HEAD.
        let psi = ProcessStartInfo("git", $"-C \"{repoRoot.Value}\" rev-parse HEAD")
        psi.RedirectStandardOutput <- true
        psi.UseShellExecute <- false
        use git = Process.Start psi
        let head = git.StandardOutput.ReadToEnd().Trim()
        git.WaitForExit()
        Assert.Equal(40, head.Length)
        Assert.Contains(head, (headerA ()).codeVersion)

    [<Fact>]
    member _.``REQ-MC-13.2 a Run records the model version's major and minor numbers`` () =
        let a = runA ()
        // The build's model version, each number in its own column.
        Assert.Equal((ModelVersion.current.major, ModelVersion.current.minor), modelVersionColumns a.runId)
        Assert.Equal(ModelVersion.current, (headerA ()).modelVersion)

    // Rules data without a version

    [<Fact>]
    member _.``REQ-MC-4.4 a rules file that states no version fails the Run before any Life is simulated, naming the file, and stores no Life`` () =
        // The current rules file is built into the simulator, so the Run is made in process, through the Run's route
        // on sources already read (MonteCarloRoutes.runSources), from Run A's recorded inputs with the current rules
        // stating no version and the configuration made unique to this call.
        let header = headerA ()
        let sources = MonteCarloRoutes.sourcesOf header |> orFail
        let household = uniquelyNamed sources.householdJson
        let directory = freshDirectory ()
        let logged = Text.StringBuilder()
        let started = Clock.now ()
        try
            let outcome =
                MonteCarloRoutes.runSources
                    (fun line -> logged.AppendLine line |> ignore)
                    directory
                    4
                    { sources with rulesJson = sources.rulesJson |> withVersion None; householdJson = household }
            Assert.Empty(MonteCarloResultsStore.runIdsSince started household)
            Assert.DoesNotContain("simulating", logged.ToString())
            match outcome with
            | Error(:? MonteCarloError as e) ->
                match e with
                | RulesDataVersionMissing source -> Assert.Contains("current rules", source)
                | other -> Assert.Fail $"Wrong error. {other}"
            | Error other -> Assert.Fail $"Wrong error. {other.ToMessage()}"
            | Ok _ -> Assert.Fail "Expected failure; got success"
        finally
            for runId in runIdsNamedIn (logged.ToString()) do
                deleteRun runId
            deleteDirectory directory

    [<Fact>]
    member _.``REQ-MC-4.4 an alternate rules file that states no version fails the Run before any Life is simulated, naming that file`` () =
        let a = runA ()
        let directory = freshDirectory ()
        try
            let unversioned = Path.Combine(directory, "unversioned-rules.json")
            File.WriteAllText(unversioned, rulesFileText () |> withVersion None)
            let outcome, stored = refusedRun a.householdText [ "--alternate-rules"; unversioned ]
            Assert.Equal(1, outcome.exitCode)
            Assert.Contains(unversioned, outcome.stderr)
            Assert.DoesNotContain("simulating", outcome.stderr)
            Assert.Empty stored
        finally
            deleteDirectory directory

    // Failures reached through the Run's validation

    [<Fact>]
    member _.``REQ-MC-12.6 a configuration giving 999 Lives per Future set fails the Run before any Life is simulated, naming the number, and stores no Life`` () =
        let a = runA ()
        let outcome, stored = refusedRun (a.householdText |> withItem [ "test"; "lives" ] "999") []
        Assert.Equal(1, outcome.exitCode)
        Assert.Contains("999", outcome.stderr)
        Assert.DoesNotContain("simulating", outcome.stderr)
        Assert.Empty stored

    [<Fact>]
    member _.``REQ-MC-7.7 a configuration naming a state the rules data does not carry fails the Run, naming the state`` () =
        let a = runA ()
        let outcome, stored = refusedRun (a.householdText |> withItem [ "state" ] "\"ZZ\"") []
        Assert.Equal(1, outcome.exitCode)
        Assert.Contains("state ZZ", outcome.stderr)
        Assert.Empty stored

    [<Fact>]
    member _.``REQ-MC-5.1 a configuration whose inflation rate at the as-of date is -100 percent or below fails the Run before any Life is simulated, naming the rate`` () =
        let a = runA ()
        for rate in [ "-1"; "-1.5" ] do
            let outcome, stored = refusedRun (a.householdText |> withItem [ "economy"; "inflationAtAsOf" ] rate) []
            Assert.Equal(1, outcome.exitCode)
            Assert.Contains($"economy.inflationAtAsOf is {rate}", outcome.stderr.Replace("\"", ""))
            Assert.DoesNotContain("simulating", outcome.stderr)
            Assert.Empty stored

    // Where each Life's record is kept

    [<Fact>]
    member _.``REQ-MC-11.1 after a Run the results database holds a record for each Life the Run simulated, in every Future set the report draws on`` () =
        let a = runA ()
        let s = stored a.runId
        let everyN = [ 1..1000 ]
        let current = versionIn (rulesFileText ())
        // The report draws on the deciding set's Projection Lives on the validation set (the Projected Split) and the
        // test set (the path, the chart over candidates, the percentile Lives), under each correlation value; and on
        // the Retirement Lives of the chart (the test set's N Lives) and of the three percentile Lives.
        let mainScopes = s.scopes |> List.filter (fun sc -> sc.kind = Main && sc.rulesVersion = current && sc.assumptionSet = "Vanguard")
        Assert.Equal<float list>([ -0.3; 0.3 ], mainScopes |> List.map _.correlation |> List.sort)
        for scope in mainScopes do
            for set in [ Validation; Test ] do
                let ns = s.projectionLives |> List.filter (fun l -> l.scopeId = scope.scopeId && l.futureSet = set) |> List.map _.n |> List.sort
                Assert.Equal<int list>(everyN, ns)
        // Every scope that holds Projection Lives holds all N of them in both sets.
        for scope in s.scopes do
            let lives = s.projectionLives |> List.filter (fun l -> l.scopeId = scope.scopeId)
            if not lives.IsEmpty then
                for set in [ Validation; Test ] do
                    Assert.Equal<int list>(everyN, lives |> List.filter (fun l -> l.futureSet = set) |> List.map _.n |> List.sort)
        let chart = s.retirementLives |> List.filter (fun l -> l.purpose = TotalRequirementChart)
        Assert.Equal<int list>(everyN, chart |> List.map _.n |> List.sort)
        Assert.All(chart, fun l -> Assert.Equal(Test, l.futureSet))
        Assert.Equal(3, s.retirementLives |> List.filter (fun l -> l.purpose = ApproximationCheck) |> List.length)

    [<Fact>]
    member _.``REQ-MC-11.1 the aggregates a Run stores equal the aggregates recomputed from the Life records it stored`` () =
        let a = runA ()
        let s = stored a.runId
        let current = versionIn (rulesFileText ())
        let scopeOf kind = s.scopes |> List.find (fun sc -> sc.kind = kind && sc.rulesVersion = current && sc.correlation = -0.3)
        let livesOf (scope: RunScope.RunScope) set =
            s.projectionLives |> List.filter (fun l -> l.scopeId = scope.scopeId && l.futureSet = set)
        let candidate = Month.ofDate (monthAfter a.asOf 2)
        let at (l: ProjectionLife.ProjectionLife) (values: float<usdToday>[]) = values.[Month.monthsFrom l.firstCandidate candidate]
        // §1 Percentile Life: rank by countable wealth ascending, ties by n; the pth is rank ceil(p * N / 100).
        let percentileLife (lives: ProjectionLife.ProjectionLife list) (p: int) =
            let ranked = lives |> List.sortBy (fun l -> at l l.countableToday, l.n)
            ranked.[(p * ranked.Length + 99) / 100 - 1]
        // The Projected Split of each Assumption Set and kind (REQ-MC-12.3): its validation median Life's available
        // funds and locked funds (countable wealth less available) under the first correlation.
        for split in s.projectedSplits |> List.filter (fun x -> x.rulesVersion = current) do
            let median = percentileLife (livesOf (scopeOf split.kind) Validation) 50
            Assert.Equal(median.n, split.medianN)
            Assert.Equal(at median median.availableToday, split.availableToday)
            Assert.Equal(at median median.countableToday - at median median.availableToday, split.lockedToday)
        Assert.NotEmpty(s.projectedSplits)
        // The household's path (REQ-MC-12.8): the share of the deciding set's test Lives, first correlation, whose
        // available funds and countable wealth meet the candidate's Available and Total Requirements.
        let requirement search =
            (s.requirements |> List.find (fun r -> r.key.kind = Main && r.key.rulesVersion = current && r.key.candidate = candidate && r.key.search = search)).amountToday
        let available, total = requirement AvailableSearch, requirement TotalSearch
        let testLives = livesOf (scopeOf Main) Test
        let crossed =
            testLives
            |> List.filter (fun l ->
                match available, total with
                | Some av, Some tot -> at l l.availableToday >= av && at l l.countableToday >= tot
                | _ -> false)
        let path = s.householdPath |> List.find (fun x -> x.candidate = candidate)
        Assert.Equal(float crossed.Length / float testLives.Length, path.shareCrossed)
        // The percentile Lives (REQ-MC-12.13): the 10th, 50th and 90th of those test Lives, retired from their own state.
        let expected =
            [ 10; 50; 90 ]
            |> List.map (fun p ->
                let l = percentileLife testLives p
                l.n, at l l.availableToday, at l l.countableToday - at l l.availableToday)
        let approximation =
            s.retirementLives
            |> List.filter (fun l -> l.purpose = ApproximationCheck)
            |> List.map (fun l -> l.n, l.availableToday, l.lockedToday)
        Assert.Equal<(int * float<usdToday> * float<usdToday>) list>(List.sort expected, List.sort approximation)

    // Explaining a Run, and re-running it

    [<Fact>]
    member _.``REQ-MC-2.2 a stored Run is explained with SonOfLeo's database unreachable, showing the Start State it stored`` () =
        let a = runA ()
        let directory = freshDirectory ()
        try
            // SonOfLeo's connection string pointing at a port nothing listens on.
            let unreachable = [ "SONOFLEO_TEST_CONNSTR", "Host=127.0.0.1;Port=1;Database=sonofleo_test;Username=sonofleo_test;Password=none;Timeout=3" ]
            // It is unreachable: the CLI cannot read a Start State through it.
            let validate = cliWith unreachable [ "validate"; "--household"; a.householdPath; "--as-of"; asOfText a.asOf ]
            Assert.Equal(1, validate.exitCode)
            let explained = cliWith unreachable [ "report"; string a.runId; "--report-dir"; directory ]
            Assert.True((explained.exitCode = 0), $"report failed: {explained.stderr}")
            let file = Directory.GetFiles(directory, "*.html") |> Array.exactlyOne
            let text = Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(File.ReadAllText file, "<[^>]+>", " ")), @"\s+", " ")
            // The stored Start State's accounts at the fixture's as-of date (PositionsFixture.fs): Alex Brokerage's d3
            // snapshot $1,810.00, Joint Brokerage's d2 $5,500.00 (Taxable $7,310); Sam 401k's d3 $4,227.79; Alex Roth
            // IRA's d1 $1,500.00; Sam HSA's d3 $0.00.
            Assert.Contains("Taxable (brokerage) $7,310", text)
            Assert.Contains("Alex Brokerage brokerage, Alex Example $1,810", text)
            Assert.Contains("Joint Brokerage brokerage, joint $5,500", text)
            Assert.Contains("Sam 401k employer plan, Sam Example $4,228", text)
            Assert.Contains("Alex Roth IRA Roth IRA, Alex Example $1,500", text)
            Assert.Contains("Sam HSA HSA, Sam Example $0", text)
        finally
            deleteDirectory directory

    [<Fact>]
    member _.``REQ-MC-13.4 re-running a recorded Run from its stored inputs gives every Life record and aggregate identical to the recorded Run's`` () =
        let a = runA ()
        let mutable again = None
        try
            again <- Some(rerun a.runId)
            Assert.Equal(Some a.runId, (stored again.Value).run.rerunOf)
            assertSameResults (results a.runId) (results again.Value)
        finally
            again |> Option.iter deleteRun

    [<Fact>]
    member _.``REQ-MC-2.2 REQ-MC-13.4 re-running a recorded Run after SonOfLeo's data for its as-of date has changed reproduces its results exactly`` () =
        let a = runA ()
        let header = headerA ()
        let mutable entry = None
        let mutable again = None
        try
            entry <- Some(postCashEntry a.asOf 9000.00M)
            // SonOfLeo now reads differently for the as-of date: $9,000 more household cash in F-1275.
            let _, storedState = storedStartState header
            let _, nowRead = readStartStateOn a.asOf
            Assert.Equal(balanceOf "F-1275" storedState + 9000.0<usdToday>, balanceOf "F-1275" nowRead)
            again <- Some(rerun a.runId)
            Assert.Equal(header.startState, (stored again.Value).run.startState)
            assertSameResults (results a.runId) (results again.Value)
        finally
            again |> Option.iter deleteRun
            deleteEntry entry

    [<Fact>]
    member _.``REQ-MC-13.4 re-running a recorded Run after its household configuration file has changed on disk reproduces its results exactly`` () =
        let a = runA ()
        let mutable again = None
        try
            // The file now gives a Floor twice as large and another search month.
            let changed =
                a.householdText
                |> withItem [ "test"; "searchEnd" ] $"\"{monthText (monthAfter a.asOf 3)}\""
                |> fun json ->
                    let root = JsonNode.Parse json
                    for line in root.["floor"].AsArray() do
                        line.["monthlyToday"] <- JsonValue.Create(line.["monthlyToday"].GetValue<float>() * 2.0)
                    root.ToJsonString()
            File.WriteAllText(a.householdPath, changed)
            Assert.False(JsonNode.DeepEquals(JsonNode.Parse a.householdText, JsonNode.Parse(File.ReadAllText a.householdPath)))
            again <- Some(rerun a.runId)
            Assert.Equal(a.householdText, (stored again.Value).run.householdConfig)
            assertSameResults (results a.runId) (results again.Value)
        finally
            File.WriteAllText(a.householdPath, a.householdText)
            again |> Option.iter deleteRun

    [<Fact>]
    member _.``REQ-MC-13.4 re-running a recorded Run after its rules file has changed on disk reproduces its results exactly`` () =
        // Run A's rules file on disk is its alternate rules file (the current one is built into the simulator): it now
        // states another version.
        let a = runA ()
        let mutable again = None
        try
            let root = JsonNode.Parse(a.alternateText |> withVersion (Some "2027.1-edited-on-disk"))
            File.WriteAllText(a.alternatePath, root.ToJsonString())
            Assert.NotEqual<string>(a.alternateText, File.ReadAllText a.alternatePath)
            again <- Some(rerun a.runId)
            Assert.Equal<string list>([ Shared.alternateVersion ], (stored again.Value).run.alternateRules |> List.map _.version)
            assertSameResults (results a.runId) (results again.Value)
        finally
            File.WriteAllText(a.alternatePath, a.alternateText)
            again |> Option.iter deleteRun

    [<Fact>]
    member _.``REQ-MC-5.9 REQ-MC-13.4 re-running a recorded Run after the market history file has changed on disk reproduces its results exactly`` () =
        // Run D was recorded with a market history unlike the file now built into the simulator (its 1973 stock
        // returns are -20%): the file has, in effect, changed since D was run.
        let a = runA ()
        let runD, changedCsv = Shared.runD fixture
        Assert.NotEqual<string>(marketHistoryCsvFileText (), changedCsv)
        let recorded = results runD
        // The history matters: D's replays came out differently from Run A's, which used the file (compared without
        // the rules version, the one other input D changed, which changes no value).
        let replays (r: Results) =
            r.replayResults
            |> List.filter (fun x -> x.requirement.kind = Main && x.requirement.assumptionSet = "Vanguard")
            |> List.map (fun x -> { x with requirement = { x.requirement with rulesVersion = "" } })
            |> List.sort
        Assert.NotEmpty(replays recorded)
        Assert.False(LanguagePrimitives.GenericEqualityER (replays (results a.runId)) (replays recorded), "the changed history changed no replay")
        let mutable again = None
        try
            again <- Some(rerun runD)
            Assert.Equal(changedCsv, (stored again.Value).run.marketHistoryCsv)
            assertSameResults recorded (results again.Value)
        finally
            again |> Option.iter deleteRun

    // A Run's thread count

    [<Fact>]
    member _.``REQ-MC-6.4 a Run re-run on one thread stores every Life record and aggregate identical to the same Run made on four threads`` () =
        let a = runA ()
        let mutable again = None
        try
            again <- Some(rerunOn 1 a.runId)
            assertSameResults (results a.runId) (results again.Value)
        finally
            again |> Option.iter deleteRun

    // Unsettled plans

    [<Fact>]
    member _.``REQ-MC-9.2 a Run stores, for each Assumption Set, its count of plans, of unsettled plans and of Lives with one, the counts its output gives`` () =
        let a = runA ()
        let stored = (stored a.runId).unsettledPlans
        // The configuration's one Assumption Set; the output's line for it, "Unsettled plans, <set>: u of p plans, in l
        // of L Lives".
        Assert.Equal<string list>([ "Vanguard" ], stored |> List.map _.assumptionSet)
        let counts = stored.Head
        Assert.True(counts.plans > 0L && counts.lives > 0L, $"no plans or Lives counted: {counts}")
        Assert.Contains(
            $"Unsettled plans, Vanguard: {counts.unsettledPlans} of {counts.plans} plans, in {counts.livesWithUnsettledPlan} of {counts.lives} Lives",
            a.outcome.stdout)

    // A failure after the header. A Life's own exception is caught by the Run's orchestration and becomes its error;
    // here the exception is thrown from outside any Life, by the log the Run writes to once its header is written.

    [<Fact>]
    member _.``a Run that throws after its header is written is marked Failed with the exception's message, and the Run's route returns that error`` () =
        let prepared, household = preparedFromA ()
        let directory = freshDirectory ()
        let logged = Text.StringBuilder()
        let started = Clock.now ()
        let log (line: string) =
            logged.AppendLine line |> ignore
            if line.Contains "simulating" then raise (InvalidOperationException "forced after the header by the test")
        try
            let outcome = MonteCarloRoutes.runPrepared log directory 4 prepared
            let runId = MonteCarloResultsStore.runIdsSince started household |> List.exactlyOne
            match outcome with
            | Error(:? MonteCarloError as e) ->
                match e with
                | RunFailedUnexpectedly(id, message) ->
                    Assert.Equal(string runId, id)
                    Assert.Contains("forced after the header by the test", message)
                | other -> Assert.Fail $"Wrong error. {other}"
            | Error other -> Assert.Fail $"Wrong error. {other.ToMessage()}"
            | Ok _ -> Assert.Fail "Expected failure; got success"
            match (stored runId).run.status with
            | Ended(RunFailed message, _) -> Assert.Contains("forced after the header by the test", message)
            | other -> Assert.Fail $"The Run was left {other}, not Failed."
        finally
            for runId in runIdsNamedIn (logged.ToString()) do
                deleteRun runId
            deleteDirectory directory

    [<Fact>]
    member _.``a Run that fails after its header and then cannot be marked Failed reports both errors`` () =
        // The forced failure first deletes the Run's header, so marking it Failed finds no Run to mark.
        let prepared, household = preparedFromA ()
        let directory = freshDirectory ()
        let logged = Text.StringBuilder()
        let started = Clock.now ()
        let log (line: string) =
            logged.AppendLine line |> ignore
            if line.Contains "simulating" then
                for runId in MonteCarloResultsStore.runIdsSince started household do
                    deleteRun runId
                raise (InvalidOperationException "forced after the header by the test")
        try
            let outcome = MonteCarloRoutes.runPrepared log directory 4 prepared
            Assert.Empty(MonteCarloResultsStore.runIdsSince started household)
            match outcome with
            | Error(:? MonteCarloError as e) ->
                match e with
                | RunNotMarkedFailed(_, failure, marking) ->
                    Assert.Contains("forced after the header by the test", failure)
                    Assert.False(String.IsNullOrWhiteSpace marking, "the marking error is empty")
                    let message = (e :> IAppError).ToMessage()
                    Assert.Contains(failure, message)
                    Assert.Contains(marking, message)
                | other -> Assert.Fail $"Wrong error. {other}"
            | Error other -> Assert.Fail $"Wrong error. {other.ToMessage()}"
            | Ok _ -> Assert.Fail "Expected failure; got success"
        finally
            for runId in runIdsNamedIn (logged.ToString()) do
                deleteRun runId
            deleteDirectory directory

    // REQ-MC-9.1 — the annual plan's method recorded with the Run (follow-up build)

    [<Fact>]
    member _.``REQ-MC-9.1 REQ-MC-13.2 a Run whose configuration names no annual plan method records estimate as the method in its stored policy parameters`` () =
        // Run A's inputs, with the annual plan method (the exemplar names projection) taken out of the configuration,
        // made unique to the call. The Run is stopped once its header is stored (the stop seam, REQ-MC-13.6): the
        // header, written before any Life, is where a Run records its policy (REQ-MC-13.2), and nothing after rewrites it.
        let sources = MonteCarloRoutes.sourcesOf (headerA ()) |> orFail
        let root = JsonNode.Parse(uniquelyNamed sources.householdJson)
        Assert.Equal("projection", root.["policy"].["annualPlanMethod"].GetValue<string>())
        root.["policy"].AsObject().Remove "annualPlanMethod" |> ignore
        let household = root.ToJsonString()
        let prepared = MonteCarloRoutes.prepare { sources with householdJson = household } |> orFail
        let directory = freshDirectory ()
        let started = Clock.now ()
        try
            MonteCarloRoutes.runPreparedStoppingAfter (fun inputs -> LifeRunner.create inputs :> ILifeRunner) ignore directory 4 0 prepared
            |> ignore
            let runId = MonteCarloResultsStore.runIdsSince started household |> List.exactlyOne
            let methods = (stored runId).run.policy.parameters |> List.filter (fun (name, _) -> name.StartsWith "annualPlanMethod.")
            Assert.Equal<(string * float) list>([ "annualPlanMethod.estimate", 1.0 ], methods)
        finally
            for runId in MonteCarloResultsStore.runIdsSince started household do
                deleteRun runId
            deleteDirectory directory

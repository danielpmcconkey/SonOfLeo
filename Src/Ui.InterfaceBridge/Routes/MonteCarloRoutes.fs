module Ui.InterfaceBridge.Routes.MonteCarloRoutes

open System
open System.Diagnostics
open System.IO
open System.Reflection
open NodaTime
open App.Utility
open App.Utility.IAppError
open App.Utility.Result
open App.Utility.File
open App.Utility.Json
open App.Operation.IAuditableAction
open App.Operation.AuditEnvelope
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Ui.InterfaceBridge.InterfaceContracts.MonteCarloDataContracts
open Ui.InterfaceBridge.InterfaceContracts.MonteCarloHouseholdContracts
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloDataConverters
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloHouseholdConverters
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloStartStateConverters
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloResultsConverters
open Ui.InterfaceBridge.ReportWriters

module ResultsContext = Business.FinancialServices.MonteCarloResults.ResultsContext
module StoredRun = Business.FinancialServices.MonteCarloResults.StoredRun
module StoredRunHeader = Business.FinancialServices.MonteCarloResults.Run
module StoredScope = Business.FinancialServices.MonteCarloResults.RunScope
module StoredProjectionLife = Business.FinancialServices.MonteCarloResults.ProjectionLife
module StoredSplit = Business.FinancialServices.MonteCarloResults.ProjectedSplit
module StoredGridPoint = Business.FinancialServices.MonteCarloResults.GridPoint
module StoredRequirement = Business.FinancialServices.MonteCarloResults.Requirement
module StoredMeasure = Business.FinancialServices.MonteCarloResults.RequirementMeasure
module StoredReplay = Business.FinancialServices.MonteCarloResults.ReplayResult
module StoredRetirementLife = Business.FinancialServices.MonteCarloResults.RetirementLife
module StoredPresentPosition = Business.FinancialServices.MonteCarloResults.PresentPosition
module StoredPositionCheck = Business.FinancialServices.MonteCarloResults.PositionCheck
module StoredHouseholdPath = Business.FinancialServices.MonteCarloResults.HouseholdPath
module StoredUnsettledPlans = Business.FinancialServices.MonteCarloResults.UnsettledPlans

// The Run flow (design §2.1, §11.2): read → validate → simulate → persist → report. The CLI parses its arguments and
// calls one of run, rerun, report, validate and estimate; nothing here parses a command line.

type private MonteCarloAuditableAction =
    | MonteCarloRunStart
    | MonteCarloRunCompletion
    | MonteCarloRunRead

    interface IAuditableAction with
        member this.CaseName = getUnionCaseName this

// One operation, one moment (REQ-SYS-3.4): each results operation takes its instant from its own audit envelope.
let private operationInstant (action: MonteCarloAuditableAction) : Instant = AuditEnvelope.create action |> AuditEnvelope.instant

// ---- inputs ----

/// What `run`, `validate` and `estimate` are given.
type RunOptions =
    { householdPath: string
      asOf: LocalDate option
      alternateRulesPaths: string list
      threads: int }

/// What `rerun` is given.
type RerunOptions =
    { rerunOf: Guid
      reportDirectory: string
      threads: int }

/// Every text a Run reads, kept as read: the Start State's route replies, the household configuration, the rules data
/// (current, then each alternate with where it came from), the Assumption Sets and the market history.
type RunSources =
    { startState: StartStateRouteJson
      householdJson: string
      rulesJson: string
      alternateRules: (string * string) list
      assumptionSetsJson: string
      marketHistoryVersionJson: string
      marketHistoryCsv: string }

/// The data files embedded in the simulator: the current rules data, the Assumption Sets and the market history.
type EmbeddedTexts =
    { embeddedRulesJson: string
      embeddedAssumptionSetsJson: string
      embeddedMarketHistoryVersionJson: string
      embeddedMarketHistoryCsv: string }

let embeddedTexts () : Result<EmbeddedTexts, IAppError> =
    result {
        let! rules = EmbeddedData.rulesDataJson () |> Result.mapError toAppError
        let! sets = EmbeddedData.assumptionSetsJson () |> Result.mapError toAppError
        let! version = EmbeddedData.marketHistoryVersionJson () |> Result.mapError toAppError
        let! csv = EmbeddedData.marketHistoryCsv () |> Result.mapError toAppError
        return
            { embeddedRulesJson = rules
              embeddedAssumptionSetsJson = sets
              embeddedMarketHistoryVersionJson = version
              embeddedMarketHistoryCsv = csv }
    }

/// A Run's validated inputs: everything is read and checked, nothing is simulated or written.
type PreparedRun =
    { sources: RunSources
      startState: StartState.StartState
      household: HouseholdConfig
      rules: RulesData.RulesData
      rulesVersion: string
      alternateRules: StoredRunHeader.AlternateRulesFile list
      marketHistory: MarketHistory.MarketHistory
      fiTestInputs: FiTest.FiTestInputs
      runnerInputs: LifeRunner.RunnerInputs }

let private fail (e: MonteCarloError) : Result<'T, IAppError> = Error(toAppError e)

let private lift (r: Result<'T, MonteCarloError>) : Result<'T, IAppError> = r |> Result.mapError toAppError

let private versionOf (source: string) (rules: RulesData.RulesData) : Result<string, IAppError> =
    match RulesData.version rules with
    | Some version when not (String.IsNullOrWhiteSpace version) -> Ok version
    | _ -> fail (RulesDataVersionMissing source)

let private confirmDistinctVersions (versions: string list) : Result<unit, IAppError> =
    match versions |> List.countBy id |> List.tryFind (fun (_, n) -> n > 1) with
    | Some(version, _) -> fail (RulesDataVersionRepeated version)
    | None -> Ok()

let private historicalSetName = "Historical"

let private setNamed (sets: AssumptionSet.AssumptionSets) (name: string) : Result<AssumptionSet.AssumptionSet, IAppError> =
    match sets |> AssumptionSet.tryFind name with
    | Some set -> Ok set
    | None -> fail (AssumptionSetNotInFile name)

// The checks a Life would otherwise meet first: each set's correlation matrix under each configured correlation, with
// and without parameter uncertainty, the fat tails' degrees of freedom, and the expected path at the as-of inflation.
let private confirmGenerators (household: HouseholdConfig) (sets: AssumptionSet.AssumptionSet list) : Result<unit, IAppError> =
    let c = configuration household
    let settingsFor (correlation: float) (uncertainty: bool) : FutureGenerators.LognormalSettings =
        { firstMonth = firstMonth household
          asOfInflation = c.economy.inflationAtAsOf
          stockBondCorrelation = correlation
          fatTailDegreesOfFreedom = if c.test.fatTails then Some c.test.degreesOfFreedom else None
          parameterUncertainty =
            if uncertainty then
                Some
                    { stockSd = c.test.parameterUncertaintySd.stocks
                      bondSd = c.test.parameterUncertaintySd.bonds }
            else
                None }
    [ for set in sets do
          yield DeterministicPath.forAssumptionSet set c.economy.inflationAtAsOf |> Result.map ignore
          for correlation in c.test.correlations do
              for uncertainty in [ false; true ] do
                  yield FutureGenerators.LognormalGenerator.create set (settingsFor correlation uncertainty) |> Result.map ignore ]
    |> sequenceResults
    |> Result.map ignore
    |> lift

let private contextFor (household: HouseholdConfig) (rules: RulesData.RulesData) : Result<InitialState.Context, IAppError> =
    let economy = (configuration household).economy
    result {
        let! settings =
            RulesProjection.settings rules (Some economy.chainedCpiGap) economy.realWageDifferential economy.medicalTrendOverCpi
            |> lift
        return! InitialState.prepare household rules settings |> lift
    }

/// Reads and checks everything a Run uses, on a Start State already converted, before any Life: rules data with a
/// version (REQ-MC-4.4) and distinct versions among the alternates (AR-11), the household configuration against the
/// Start State (REQ-MC-3.1 and the rest of §3), the Assumption Sets the configuration names, the market history and
/// its version, each set's Futures' parameters, the configured state in each rules set (REQ-MC-7.7), each rules set's
/// Run tables, and N ≥ 1,000 (REQ-MC-12.6).
let prepareOn (startState: StartState.StartState) (sources: RunSources) : Result<PreparedRun, IAppError> =
    result {
        let! rules = readRulesData sources.rulesJson
        let! rulesVersion = rules |> versionOf "of the current rules"
        let! alternates =
            sources.alternateRules
            |> List.map (fun (source, json) ->
                readRulesData json
                |> Result.bind (fun alternate ->
                    alternate |> versionOf $"in {source}" |> Result.map (fun version -> version, json, alternate)))
            |> convertListOfResultsToResultsList
        do! confirmDistinctVersions (rulesVersion :: (alternates |> List.map (fun (version, _, _) -> version)))
        let! household = sources.householdJson |> readHouseholdConfig startState
        let c = configuration household
        let! allSets = readAssumptionSets sources.assumptionSetsJson
        let! usedSets = c.test.assumptionSets |> List.map (setNamed allSets) |> convertListOfResultsToResultsList
        let! historicalSet = setNamed allSets historicalSetName
        let! history = readMarketHistory sources.marketHistoryVersionJson sources.marketHistoryCsv
        do! if history.version.IsSome then Ok() else fail MarketHistoryVersionMissing
        do! confirmGenerators household usedSets
        // The configured state against each rules set, which a Life's first tax year would otherwise meet after the header.
        do!
            rules :: (alternates |> List.map (fun (_, _, alternate) -> alternate))
            |> List.map (fun r -> StateTax.check c.state r |> Result.map ignore)
            |> sequenceResults
            |> Result.map ignore
            |> lift
        let! currentContext = contextFor household rules
        let! alternateContexts =
            alternates
            |> List.map (fun (version, _, alternate) -> contextFor household alternate |> Result.map (fun ctx -> version, ctx))
            |> convertListOfResultsToResultsList
        let alternateVersions = alternates |> List.map (fun (version, _, _) -> version)
        let! inputs = FiTest.inputsFrom household rulesVersion alternateVersions currentContext.ruleOf55Age history |> lift
        do! if inputs.lives < FiTest.minimumLives then fail (FutureSetLivesBelowMinimum inputs.lives) else Ok()
        return
            { sources = sources
              startState = startState
              household = household
              rules = rules
              rulesVersion = rulesVersion
              alternateRules = alternates |> List.map (fun (version, json, _) -> { StoredRunHeader.AlternateRulesFile.version = version; contents = json })
              marketHistory = history
              fiTestInputs = inputs
              runnerInputs =
                { contexts = Map((rulesVersion, currentContext) :: alternateContexts)
                  assumptionSets = usedSets
                  historicalSet = historicalSet
                  marketHistory = history } }
    }

/// prepareOn, after converting the Start State from its route replies.
let prepare (sources: RunSources) : Result<PreparedRun, IAppError> =
    sources.startState
    |> ``convert [StartStateRouteJson] to [StartState]``
    |> Result.bind (fun startState -> prepareOn startState sources)

// ---- the code version (design §13) ----

/// The core assembly's informational version, which the build stamps with the git commit ("-dirty" when the working
/// tree had uncommitted changes), and the generators' identity.
let codeVersion () : string =
    let stamped =
        typeof<FiTest.TaskOrder>.Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
        |> Option.ofObj
        |> Option.map _.InformationalVersion
        |> Option.defaultValue ""
    $"{stamped}; generator={ModelVersion.generatorIdentity}"

/// A code version names a commit when its stamped version carries one after "+" (AR-21).
let confirmCodeVersionNamesCommit (version: string) : Result<unit, IAppError> =
    let stamped = version.Split(';').[0].Trim()
    let commit = match stamped.IndexOf '+' with | -1 -> "" | i -> stamped.Substring(i + 1)
    let isHex (ch: char) = Char.IsDigit ch || (ch >= 'a' && ch <= 'f') || (ch >= 'A' && ch <= 'F')
    let sha = commit.Split('-').[0]
    if sha.Length >= 7 && sha |> Seq.forall isHex then Ok() else fail (CodeVersionUnknown version)

/// rerun reproduces a Run only under the code that made it (AR-12), so it refuses any other and names the one to check out.
let confirmSameCodeVersion (stored: string) (running: string) : Result<unit, IAppError> =
    if stored = running then Ok() else fail (CodeVersionMismatch(stored, running))

// ---- the header ----

let private historyVersionText (history: MarketHistory.MarketHistory) = history.version |> Option.defaultValue ""

/// The Run's header as it is written before any Life (REQ-MC-13.2, 2.2, 4.4, 5.9, 9.1).
let header (runId: Guid) (startedAt: Instant) (codeVersion: string) (rerunOf: Guid option) (prepared: PreparedRun) : StoredRunHeader.Run =
    let lives = prepared.fiTestInputs.lives
    { runId = runId
      startedAt = startedAt
      status = Running
      asOfDate = prepared.sources.startState.asOf
      startState = ``convert [StartStateRouteJson] to [stored Start State]`` prepared.sources.startState
      householdConfig = prepared.sources.householdJson
      rulesDataVersion = prepared.rulesVersion
      rulesData = prepared.sources.rulesJson
      alternateRules = prepared.alternateRules
      assumptionSets = prepared.sources.assumptionSetsJson
      marketHistoryVersion = historyVersionText prepared.marketHistory
      marketHistorySha256 = contentSha256 prepared.sources.marketHistoryCsv
      marketHistoryCsv = prepared.sources.marketHistoryCsv
      futureSets = [ { futureSet = Validation; lives = lives }; { futureSet = Test; lives = lives } ]
      policy = Life.policyReference (configuration prepared.household)
      codeVersion = codeVersion
      modelVersion = ModelVersion.current
      rerunOf = rerunOf }

/// A stored Run's inputs, as it read them: a rerun reads nothing from SonOfLeo (REQ-MC-2.2, 13.4).
let sourcesOf (stored: StoredRunHeader.Run) : Result<RunSources, IAppError> =
    result {
        let! startState = stored.startState |> ``convert [stored Start State] to [StartStateRouteJson]``
        let! versionJson =
            Json.toJson<MarketHistoryVersionInput>
                { version = Some stored.marketHistoryVersion
                  csvSha256 = stored.marketHistorySha256 }
        return
            { startState = startState
              householdJson = stored.householdConfig
              rulesJson = stored.rulesData
              alternateRules = stored.alternateRules |> List.map (fun file -> $"the stored alternate rules {file.version}", file.contents)
              assumptionSetsJson = stored.assumptionSets
              marketHistoryVersionJson = versionJson
              marketHistoryCsv = stored.marketHistoryCsv }
    }

// ---- the results store ----

let private inResults (action: MonteCarloAuditableAction) (keep: bool) (work: ResultsContext.ResultsContext -> Result<'T, IAppError>) : Result<'T, IAppError> =
    createResultsTransaction ()
    |> Result.bind (fun transaction ->
        let context = ResultsContext.create transaction (operationInstant action)
        let outcome =
            try
                work context
            with _ ->
                rollback transaction |> ignore
                reraise ()
        match outcome with
        | Ok value -> (if keep then commit transaction else rollback transaction) |> Result.map (fun () -> value)
        | Error e ->
            rollback transaction |> ignore
            Error e)

let private persistRows (context: ResultsContext.ResultsContext) (rows: RunRows) : Result<unit, IAppError> =
    result {
        do! StoredScope.persistBatch context rows.scopes
        do! StoredProjectionLife.persistBatch context rows.projectionLives
        do! StoredSplit.persistBatch context rows.projectedSplits
        do! StoredGridPoint.persistBatch context rows.gridPoints
        do! StoredRequirement.persistBatch context rows.requirements
        do! StoredMeasure.persistBatch context rows.requirementMeasures
        do! StoredReplay.persistBatch context rows.replayResults
        do! StoredRetirementLife.persistBatch context rows.retirementLives
        do! StoredPresentPosition.persistBatch context rows.presentPositions
        do! StoredPositionCheck.persistBatch context rows.positionChecks
        do! StoredHouseholdPath.persistBatch context rows.householdPath
        do! StoredUnsettledPlans.persistBatch context rows.unsettledPlans
    }

// Marks a Run that failed after its header Failed. If that fails too, both errors are reported.
let private markFailed (runId: Guid) (e: IAppError) : IAppError =
    let marked =
        try
            inResults MonteCarloRunCompletion true (fun context -> runId |> StoredRunHeader.markCompleted context (RunFailed(e.ToMessage())))
        with ex ->
            fail (RunFailedUnexpectedly(string runId, $"{ex.GetType().Name}: {ex.Message}"))
    match marked with
    | Ok() -> e
    | Error markingError -> toAppError (RunNotMarkedFailed(string runId, e.ToMessage(), markingError.ToMessage()))

// ---- the report ----

let private repositoryHolding (directory: string) : string option =
    let rec up (d: DirectoryInfo) =
        if isNull d then None
        elif Directory.Exists(Path.Combine(d.FullName, ".git")) || File.Exists(Path.Combine(d.FullName, ".git")) then Some d.FullName
        else up d.Parent
    up (DirectoryInfo(Path.GetFullPath directory))

/// The report directory must exist and lie outside any repository working tree: a report holds the household's figures.
let confirmReportDirectory (directory: string) : Result<unit, IAppError> =
    result {
        do! confirmDirectoryExists directory
        match repositoryHolding directory with
        | Some repository -> return! fail (ReportDirectoryInsideRepository(Path.GetFullPath directory, repository))
        | None -> return ()
    }

let private writeReport (reportDirectory: string) (runId: Guid) : Result<string, IAppError> =
    inResults MonteCarloRunRead false (fun context ->
        result {
            let! stored = runId |> StoredRun.fetchByRunId context
            let! gridPoints = runId |> StoredGridPoint.fetchByRunId context
            return! stored |> ``convert [StoredRun] to [MonteCarloReport]`` gridPoints
        })
    |> Result.bind (MonteCarloReportWriter.writeToDirectory reportDirectory)

// ---- simulate and store ----

let private seconds (stopwatch: Stopwatch) = stopwatch.Elapsed.TotalSeconds

let private livesPerSecond (lives: int64) (elapsed: float) = if elapsed > 0.0 then float lives / elapsed else 0.0

/// The Run's count of unsettled plans, one line for each Assumption Set, for its log and its output.
let unsettledPlansLines (counts: FiTest.UnsettledPlans list) : string list =
    counts
    |> List.map (fun c ->
        $"Unsettled plans, {c.unsettledSet}: {c.unsettledPlans} of {c.plans} plans, in {c.livesWithUnsettledPlan} of {c.lives} Lives")

/// Makes the Run's Life runner from its inputs: the real runner, its Projection-Life store bounded by the memory budget.
type RunnerFactory = LifeRunner.RunnerInputs -> ILifeRunner

let private simulateAndStore
    (log: string -> unit)
    (makeRunner: RunnerFactory)
    (startedAt: Instant)
    (codeVersion: string)
    (rerunOf: Guid option)
    (threads: int)
    (reportDirectory: string)
    (prepared: PreparedRun)
    : Result<string, IAppError> =
    let runId = Guid.NewGuid()
    let runHeader = header runId startedAt codeVersion rerunOf prepared
    let stopwatch = Stopwatch.StartNew()
    // Everything from the first Life to the Run marked Completed. Any error, or any exception, marks the Run Failed.
    let simulateStoreAndComplete () =
        log $"Run {runId}: simulating on {threads} threads."
        let runner = makeRunner prepared.runnerInputs
        FiTest.run prepared.fiTestInputs runner threads FiTest.LongestFirst
        |> lift
        |> Result.bind (fun fiTest ->
            let simulated = seconds stopwatch
            let rate = livesPerSecond fiTest.livesSimulated simulated
            log $"Run {runId}: {fiTest.livesSimulated} Lives in {simulated:F1} s ({rate:F0} Lives a second)."
            let unsettled = unsettledPlansLines fiTest.unsettledPlans
            for line in unsettled do
                log $"Run {runId}: {line}."
            ``convert [FiTestResult] to [RunRows]`` runId prepared.fiTestInputs fiTest
            |> Result.bind (fun rows -> inResults MonteCarloRunCompletion true (fun context -> persistRows context rows))
            |> Result.bind (fun () ->
                inResults MonteCarloRunCompletion true (fun context -> runId |> StoredRunHeader.markCompleted context RunCompleted))
            |> Result.map (fun () -> fiTest, simulated, rate, unsettled))
    // The header is written, Running, before any Life, in its own results operation (design §9.4).
    inResults MonteCarloRunStart true (fun context -> StoredRunHeader.persist context runHeader)
    |> Result.bind (fun () ->
        let completed =
            try
                simulateStoreAndComplete ()
            with ex ->
                fail (RunFailedUnexpectedly(string runId, $"{ex.GetType().Name}: {ex.Message}"))
        match completed with
        | Error e -> Error(markFailed runId e)
        | Ok(fiTest, simulated, rate, unsettled) ->
            log $"Run {runId}: stored after {seconds stopwatch:F1} s."
            writeReport reportDirectory runId
            |> Result.map (fun path ->
                [ $"Run: {runId}"
                  $"Report: {path}"
                  $"Lives: {fiTest.livesSimulated}"
                  $"Simulation seconds: {simulated:F1}"
                  $"Lives per second: {rate:F0}"
                  $"Wall seconds: {seconds stopwatch:F1}" ]
                @ unsettled
                |> String.concat Environment.NewLine))

// ---- the run-time estimate (design §12) ----

/// Times the deciding set's Projection Lives and the middle candidate's first-correlation replays and scans on one
/// thread, and projects the full Run's duration on the given number of processors. Writes nothing.
let estimateOf (processors: int) (prepared: PreparedRun) : Result<Estimate.Estimate * FiTest.EstimateSample, IAppError> =
    let time (work: unit -> unit) =
        let stopwatch = Stopwatch.StartNew()
        work ()
        seconds stopwatch
    FiTest.estimateSample prepared.fiTestInputs (LifeRunner.create prepared.runnerInputs) time
    |> lift
    |> Result.map (fun sample -> Estimate.project prepared.fiTestInputs sample processors, sample)

let private estimateText (processors: int) (estimate: Estimate.Estimate) (sample: FiTest.EstimateSample) : string list =
    [ $"Sampled candidate: {Month.toString sample.sampleCandidate}"
      $"Seconds per scan Life: {estimate.secondsPerScanLife:G4}"
      $"Seconds per replay Life: {estimate.secondsPerReplayLife:G4}"
      $"Projected Lives: {estimate.projectedLives:F0}"
      $"Projected hours on {processors} processors: {estimate.projectedHours:F2}" ]
    @ (if estimate.exceedsWarning then [ $"Warning: the Run is projected to take more than {Estimate.warningHours:F0} hours." ] else [])

// ---- reading a Run's sources ----

let private readSources (asOf: LocalDate) (options: RunOptions) : Result<RunSources, IAppError> =
    result {
        let! embedded = embeddedTexts ()
        let! householdJson = readTextFile options.householdPath
        let! alternates =
            options.alternateRulesPaths
            |> List.map (fun path -> readTextFile path |> Result.map (fun json -> path, json))
            |> convertListOfResultsToResultsList
        let! startState = MonteCarloStartStateRead.readRouteJson asOf
        return
            { startState = startState
              householdJson = householdJson
              rulesJson = embedded.embeddedRulesJson
              alternateRules = alternates
              assumptionSetsJson = embedded.embeddedAssumptionSetsJson
              marketHistoryVersionJson = embedded.embeddedMarketHistoryVersionJson
              marketHistoryCsv = embedded.embeddedMarketHistoryCsv }
    }

let private asOfFor (instant: Instant) (options: RunOptions) : LocalDate =
    options.asOf |> Option.defaultWith (fun () -> Calendar.dateFromInstant instant)

let private prepareFor (instant: Instant) (options: RunOptions) : Result<PreparedRun, IAppError> =
    readSources (asOfFor instant options) options |> Result.bind prepare

// ---- the routes ----

// ---- the Life runner ----

/// The configuration key for the memory, in bytes, the runner may keep Projection Lives in (design §12); absent, 8 GB.
let storeBudgetKey = "MonteCarloProjectionStoreBudgetBytes"

let private storeBudget () : Result<int64, IAppError> =
    match Config.getConfigValue<int64> storeBudgetKey with
    | Ok bytes when bytes > 0L -> Ok bytes
    | Ok bytes -> fail (ProjectionStoreBudgetNotPositive bytes)
    | Error e ->
        match e with
        | :? UtilityError.UtilityError as u when (u.IsConfigNotFound) -> Ok LifeRunner.defaultStoreBudgetBytes
        | _ -> Error e

let private budgetedRunner () : Result<RunnerFactory, IAppError> =
    storeBudget () |> Result.map (fun bytes -> fun inputs -> LifeRunner.createWithBudget bytes inputs :> ILifeRunner)

// ---- the routes ----

/// run: reads the Start State as of the date (default today, from this operation's instant), checks everything before
/// any Life, writes the header, simulates, stores the results and writes the report. Nothing is written when a check
/// fails; a Run that fails after its header is marked Failed (design §9.4, §11.2 step 1). The run-time estimate is the
/// estimate command's.
let run (log: string -> unit) (reportDirectory: string) (options: RunOptions) : Result<string, IAppError> =
    let startedAt = operationInstant MonteCarloRunStart
    let running = codeVersion ()
    result {
        do! confirmReportDirectory reportDirectory
        do! confirmCodeVersionNamesCommit running
        let! makeRunner = budgetedRunner ()
        let! prepared = prepareFor startedAt options
        return! simulateAndStore log makeRunner startedAt running None (max 1 options.threads) reportDirectory prepared
    }

/// A prepared Run from its header on, with the runner the factory makes: the seam for a Run on inputs not read from
/// SonOfLeo, such as the exemplar's, or on a runner a test decorates. Refuses a code version that names no commit, as
/// run does.
let runPreparedWith
    (makeRunner: RunnerFactory)
    (log: string -> unit)
    (reportDirectory: string)
    (threads: int)
    (prepared: PreparedRun)
    : Result<string, IAppError> =
    let startedAt = operationInstant MonteCarloRunStart
    let running = codeVersion ()
    result {
        do! confirmReportDirectory reportDirectory
        do! confirmCodeVersionNamesCommit running
        return! simulateAndStore log makeRunner startedAt running None (max 1 threads) reportDirectory prepared
    }

/// runPreparedWith the real runner, its store bounded by the configured memory budget.
let runPrepared (log: string -> unit) (reportDirectory: string) (threads: int) (prepared: PreparedRun) : Result<string, IAppError> =
    budgetedRunner () |> Result.bind (fun makeRunner -> runPreparedWith makeRunner log reportDirectory threads prepared)

/// A Run on sources already read: every check before the header, as run makes them, then runPrepared. The seam for a
/// Run whose built-in files (the current rules data, the market history) a test changes.
let runSources (log: string -> unit) (reportDirectory: string) (threads: int) (sources: RunSources) : Result<string, IAppError> =
    prepare sources |> Result.bind (runPrepared log reportDirectory threads)

/// rerun: the stored Run's inputs, as it read them, simulated again under the same code version, stored as a new Run
/// that names the one it re-runs (REQ-MC-13.4); nothing is read from SonOfLeo.
let rerun (log: string -> unit) (options: RerunOptions) : Result<string, IAppError> =
    let startedAt = operationInstant MonteCarloRunStart
    let running = codeVersion ()
    result {
        do! confirmReportDirectory options.reportDirectory
        do! confirmCodeVersionNamesCommit running
        let! makeRunner = budgetedRunner ()
        let! stored = inResults MonteCarloRunRead false (fun context -> options.rerunOf |> StoredRunHeader.fetchByRunId context)
        do! confirmSameCodeVersion stored.codeVersion running
        let! prepared = sourcesOf stored |> Result.bind prepare
        return! simulateAndStore log makeRunner startedAt running (Some options.rerunOf) (max 1 options.threads) options.reportDirectory prepared
    }

/// report: the stored Run's report, from stored content only.
let report (runId: Guid) (reportDirectory: string) : Result<string, IAppError> =
    confirmReportDirectory reportDirectory
    |> Result.bind (fun () -> writeReport reportDirectory runId)
    |> Result.map (fun path -> $"Report: {path}")

/// validate: every check a Run makes before any Life, on the Start State as of the date; writes nothing.
let validate (options: RunOptions) : Result<string, IAppError> =
    prepareFor (operationInstant MonteCarloRunRead) options
    |> Result.map (fun prepared ->
        let inputs = prepared.fiTestInputs
        let alternates = prepared.alternateRules |> List.map _.version |> String.concat ", "
        [ $"Valid: the Run's inputs as of {prepared.sources.startState.asOf}"
          $"Rules data: {prepared.rulesVersion}"
          $"Alternate rules: {alternates}"
          $"Candidates: {inputs.candidates.Length}"
          $"Lives in each Future set: {inputs.lives}" ]
        |> String.concat Environment.NewLine)

/// estimate: the projected duration of the full Run on this machine; writes nothing.
let estimate (options: RunOptions) : Result<string, IAppError> =
    let processors = max 1 options.threads
    prepareFor (operationInstant MonteCarloRunRead) options
    |> Result.bind (estimateOf processors)
    |> Result.map (fun (estimate, sample) -> estimateText processors estimate sample |> String.concat Environment.NewLine)

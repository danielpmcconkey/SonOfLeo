module Ui.InterfaceBridge.Routes.MonteCarloRoutes

open System
open System.Diagnostics
open System.IO
open System.Reflection
open NodaTime
open NodaTime.Text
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
open Business.FinancialServices.MonteCarlo.Units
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
module StoredRunUnit = Business.FinancialServices.MonteCarloResults.RunUnit

// The Run flow (design §2.1, §11.2): read → validate → simulate → persist → report. The CLI parses its arguments and
// calls one of run, rerun, resume, progress, report, validate and estimate; nothing here parses a command line.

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

/// What `resume` is given (REQ-MC-13.6).
type ResumeOptions =
    { resumeRunId: Guid
      resumeReportDirectory: string
      resumeThreads: int }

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

/// A fingerprint of a Run's stored inputs (REQ-MC-13.6): SHA-256, as lowercase hex, over every input a re-run or a
/// resume reads from the header, each part prefixed with its length so no two sets of inputs run together the same.
let inputsFingerprint (run: StoredRunHeader.Run) : string =
    let invariant (value: float) = value.ToString("R", Globalization.CultureInfo.InvariantCulture)
    let parts =
        [ LocalDatePattern.Iso.Format run.asOfDate
          run.startState
          run.householdConfig
          run.rulesDataVersion
          run.rulesData
          string run.alternateRules.Length ]
        @ (run.alternateRules |> List.collect (fun file -> [ file.version; file.contents ]))
        @ [ run.assumptionSets
            run.marketHistoryVersion
            run.marketHistorySha256
            run.marketHistoryCsv
            run.futureSets |> List.map (fun size -> $"{futureSetToString size.futureSet}={size.lives}") |> String.concat ","
            $"{run.policy.policy.name}|{run.policy.policy.version}"
            run.policy.parameters |> List.map (fun (name, value) -> $"{name}={invariant value}") |> String.concat ","
            run.codeVersion
            $"{run.modelVersion.major}.{run.modelVersion.minor}" ]
    let framed = parts |> List.map (fun part -> $"{part.Length}:{part}") |> String.concat ""
    Security.Cryptography.SHA256.HashData(Text.Encoding.UTF8.GetBytes framed) |> Convert.ToHexStringLower

/// The Run's header as it is written before any Life (REQ-MC-13.2, 2.2, 4.4, 5.9, 9.1), with the fingerprint of its
/// inputs (REQ-MC-13.6).
let header (runId: Guid) (startedAt: Instant) (codeVersion: string) (rerunOf: Guid option) (prepared: PreparedRun) : StoredRunHeader.Run =
    let lives = prepared.fiTestInputs.lives
    let unfingerprinted: StoredRunHeader.Run =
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
          rerunOf = rerunOf
          inputsSha256 = None }
    { unfingerprinted with inputsSha256 = Some(inputsFingerprint unfingerprinted) }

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

// Stores each unit whole, its rows and its run_unit row in one results operation, as the Run finishes it (REQ-MC-13.6).
// Stopping after a given number of stored units is the seam that interrupts a Run for the resume tests: the Run stays
// Running, as after a power loss.
type private ResultsJournal
    (log: string -> unit,
     runId: Guid,
     inputs: FiTest.FiTestInputs,
     stored: Map<UnitOrder.UnitKey, FiTest.StoredUnit>,
     totalUnits: int,
     stopAfter: int option) =
    let mutable storedNow = 0

    interface FiTest.IUnitJournal with
        member _.Stored() = Ok stored

        member _.Store(unit: FiTest.UnitResult) =
            let ordinal = stored.Count + storedNow + 1
            let persisted =
                ``convert [UnitResult] to [RunRows]`` runId inputs unit
                |> Result.bind (fun rows ->
                    inResults MonteCarloRunCompletion true (fun context ->
                        persistRows context rows
                        |> Result.bind (fun () -> StoredRunUnit.persist context (``convert [UnitResult] to [RunUnit]`` runId ordinal unit))))
            match persisted with
            | Error e -> Error(RunUnitNotStored(unit.unitName, e.ToMessage()))
            | Ok() ->
                storedNow <- storedNow + 1
                log $"Run {runId}: unit {ordinal} of {totalUnits} stored, {unit.unitName} ({unit.unitLives} Lives, {unit.unitSeconds:F1} s)."
                if stopAfter = Some storedNow then Error(RunStoppedAfterUnits(string runId, storedNow)) else Ok()

/// The units a Run has stored, read back for a resume.
let private storedUnitsOf (runId: Guid) (inputs: FiTest.FiTestInputs) : Result<Map<UnitOrder.UnitKey, FiTest.StoredUnit>, IAppError> =
    inResults MonteCarloRunRead false (fun context ->
        result {
            let! units = runId |> StoredRunUnit.fetchByRunId context
            let! points = runId |> StoredGridPoint.fetchByRunId context
            return! ``convert [RunUnit list] to [stored units]`` runId inputs units points
        })

let private isStop (e: IAppError) =
    match e with
    | :? MonteCarloError as m ->
        match m with
        | RunStoppedAfterUnits _ -> true
        | _ -> false
    | _ -> false

// From the header on: the units not yet stored, each stored as it finishes, then the Run marked Completed in its own
// results operation and the report written. Any error but a stop, or any exception, marks the Run Failed.
let private storeUnitsAndComplete
    (log: string -> unit)
    (makeRunner: RunnerFactory)
    (threads: int)
    (reportDirectory: string)
    (stopAfter: int option)
    (runId: Guid)
    (prepared: PreparedRun)
    (stored: Map<UnitOrder.UnitKey, FiTest.StoredUnit>)
    : Result<string, IAppError> =
    let stopwatch = Stopwatch.StartNew()
    let inputs = prepared.fiTestInputs
    let totalUnits = (FiTest.unitsOf inputs).Length
    let simulateAndComplete () =
        if stopAfter = Some 0 then
            fail (RunStoppedAfterUnits(string runId, 0))
        else
            log $"Run {runId}: simulating on {threads} threads, {totalUnits - stored.Count} of {totalUnits} units to run."
            let runner = makeRunner prepared.runnerInputs
            let journal = ResultsJournal(log, runId, inputs, stored, totalUnits, stopAfter)
            FiTest.runUnits inputs runner threads FiTest.LongestFirst id journal
            |> lift
            |> Result.bind (fun ran ->
                let simulated = seconds stopwatch
                let rate = livesPerSecond ran.unitsLivesSimulated simulated
                log $"Run {runId}: {ran.unitsLivesSimulated} Lives in {simulated:F1} s ({rate:F0} Lives a second)."
                inResults MonteCarloRunCompletion true (fun context -> runId |> StoredRunHeader.markCompleted context RunCompleted)
                |> Result.map (fun () -> ran, simulated, rate))
    let completed =
        try
            simulateAndComplete ()
        with ex ->
            fail (RunFailedUnexpectedly(string runId, $"{ex.GetType().Name}: {ex.Message}"))
    match completed with
    | Error e when isStop e -> Error e
    | Error e -> Error(markFailed runId e)
    | Ok(ran, simulated, rate) ->
        log $"Run {runId}: stored after {seconds stopwatch:F1} s."
        inResults MonteCarloRunRead false (fun context -> runId |> StoredUnsettledPlans.fetchByRunId context)
        |> Result.bind (fun counts ->
            let unsettled =
                counts
                |> List.map (fun c ->
                    let line: FiTest.UnsettledPlans =
                        { unsettledSet = c.assumptionSet
                          lives = c.lives
                          livesWithUnsettledPlan = c.livesWithUnsettledPlan
                          plans = c.plans
                          unsettledPlans = c.unsettledPlans }
                    line)
            // In the configured order, as the Run counted them.
            let ordered =
                inputs.assumptionSets |> List.choose (fun set -> unsettled |> List.tryFind (fun c -> c.unsettledSet = set))
            let lines = unsettledPlansLines ordered
            for line in lines do
                log $"Run {runId}: {line}."
            writeReport reportDirectory runId
            |> Result.map (fun path ->
                [ $"Run: {runId}"
                  $"Report: {path}"
                  $"Lives: {ran.unitsLivesSimulated}"
                  $"Simulation seconds: {simulated:F1}"
                  $"Lives per second: {rate:F0}"
                  $"Wall seconds: {seconds stopwatch:F1}" ]
                @ lines
                |> String.concat Environment.NewLine))

let private simulateAndStore
    (log: string -> unit)
    (makeRunner: RunnerFactory)
    (startedAt: Instant)
    (codeVersion: string)
    (rerunOf: Guid option)
    (threads: int)
    (reportDirectory: string)
    (stopAfter: int option)
    (prepared: PreparedRun)
    : Result<string, IAppError> =
    let runId = Guid.NewGuid()
    let runHeader = header runId startedAt codeVersion rerunOf prepared
    // The header is written, Running, with every scope, before any Life, in its own results operation (design §9.4).
    inResults MonteCarloRunStart true (fun context ->
        StoredRunHeader.persist context runHeader
        |> Result.bind (fun () -> StoredScope.persistBatch context (``convert [FiTestInputs] to [RunScope list]`` runId prepared.fiTestInputs)))
    |> Result.bind (fun () -> storeUnitsAndComplete log makeRunner threads reportDirectory stopAfter runId prepared Map.empty)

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
        return! simulateAndStore log makeRunner startedAt running None (max 1 options.threads) reportDirectory None prepared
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
        return! simulateAndStore log makeRunner startedAt running None (max 1 threads) reportDirectory None prepared
    }

/// runPreparedWith, stopped once the given number of units are stored (0: after the header, before any unit): the seam
/// that interrupts a Run for the resume tests (REQ-MC-13.6). The Run stays Running, as after a power loss, and the
/// error names it, RunStoppedAfterUnits.
let runPreparedStoppingAfter
    (makeRunner: RunnerFactory)
    (log: string -> unit)
    (reportDirectory: string)
    (threads: int)
    (stopAfter: int)
    (prepared: PreparedRun)
    : Result<string, IAppError> =
    let startedAt = operationInstant MonteCarloRunStart
    let running = codeVersion ()
    result {
        do! confirmReportDirectory reportDirectory
        do! confirmCodeVersionNamesCommit running
        return! simulateAndStore log makeRunner startedAt running None (max 1 threads) reportDirectory (Some stopAfter) prepared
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
        return! simulateAndStore log makeRunner startedAt running (Some options.rerunOf) (max 1 options.threads) options.reportDirectory None prepared
    }

/// A resume, on the runner the factory makes, stopped again after the given number of units when one is given: the seam
/// the resume tests use (REQ-MC-13.6).
let resumeWith
    (makeRunner: RunnerFactory)
    (log: string -> unit)
    (stopAfter: int option)
    (options: ResumeOptions)
    : Result<string, IAppError> =
    let runId = options.resumeRunId
    let running = codeVersion ()
    result {
        do! confirmReportDirectory options.resumeReportDirectory
        do! confirmCodeVersionNamesCommit running
        let! stored = inResults MonteCarloRunRead false (fun context -> runId |> StoredRunHeader.fetchByRunId context)
        do!
            match stored.status with
            | Running -> Ok()
            | Ended(RunCompleted, _) -> fail (RunNotResumable(string runId, "complete"))
            | Ended(RunFailed _, _) -> fail (RunNotResumable(string runId, "failed"))
        do! confirmSameCodeVersion stored.codeVersion running
        do!
            match stored.inputsSha256 with
            | None -> fail (RunNotResumable(string runId, "a Run stored without a fingerprint of its inputs"))
            | Some recorded ->
                let now = inputsFingerprint stored
                if recorded = now then Ok() else fail (RunInputsFingerprintMismatch(string runId, recorded, now))
        let! prepared = sourcesOf stored |> Result.bind prepare
        let! units = storedUnitsOf runId prepared.fiTestInputs
        log $"Run {runId}: resuming with {units.Count} units stored."
        return!
            storeUnitsAndComplete log makeRunner (max 1 options.resumeThreads) options.resumeReportDirectory stopAfter runId prepared units
    }

/// resume: an interrupted Run, by its id, from its stored inputs (nothing is read from SonOfLeo): only the units not
/// stored are simulated, then the Run is marked Completed and its report written (REQ-MC-13.6). Refused for a Run that
/// is not Running, made by other code, or whose stored inputs no longer match the fingerprint its header recorded.
let resume (log: string -> unit) (options: ResumeOptions) : Result<string, IAppError> =
    budgetedRunner () |> Result.bind (fun makeRunner -> resumeWith makeRunner log None options)

// ---- progress (REQ-MC-13.7) ----

type private ProgressSharesJson =
    { correlation: float
      bankruptShare: float option
      stressFreeShare: float option
      fromMeasurement: bool
      provisional: bool }

type private ProgressRequirementJson =
    { search: string
      requirementToday: float option
      shares: ProgressSharesJson list
      provisional: bool }

type private ProgressSearchJson =
    { search: string
      leastPassingToday: float option
      bankruptShare: float option
      stressFreeShare: float option
      failingAbovePassingToday: float list
      provisional: bool }

type private ProgressCorrelationJson =
    { correlation: float
      searches: ProgressSearchJson list }

type private ProgressSplitJson =
    { availableToday: float
      lockedToday: float
      provisional: bool }

type private ProgressSetSplitJson =
    { kind: string
      rulesVersion: string
      assumptionSet: string
      candidate: string
      availableToday: float
      lockedToday: float
      provisional: bool }

type private ProgressCandidateJson =
    { kind: string
      rulesVersion: string
      assumptionSet: string
      candidate: string
      projectedSplit: ProgressSplitJson option
      byCorrelation: ProgressCorrelationJson list
      requirements: ProgressRequirementJson list }

type private ProgressJson =
    { runId: Guid
      complete: bool
      unitsDone: int
      unitsRemaining: int
      secondsPerLife: float option
      hoursLeft: float option
      provisional: bool
      // Each set's Projected Split at every candidate, once the set's first unit is stored.
      projectedSplits: ProgressSetSplitJson list
      candidates: ProgressCandidateJson list }

let private dollars (amount: float<usdToday>) = (float amount).ToString("N0", Globalization.CultureInfo.InvariantCulture)

let private share (value: float option) =
    value |> Option.map (fun v -> (v * 100.0).ToString("F1", Globalization.CultureInfo.InvariantCulture) + "%") |> Option.defaultValue "none"

let private amountText (amount: float<usdToday> option) =
    amount |> Option.map (fun a -> "$" + dollars a) |> Option.defaultValue "unreachable"

let private progressText (progress: Progress) : string =
    let hours =
        match progress.hoursLeft with
        | Some h -> $"about {h:F1} hours left"
        | None -> "hours left not yet known"
    let state = if progress.complete then "complete" else "incomplete"
    let header =
        [ $"Run {progress.progressRunId}: {state}"
          $"Provisional: {progress.unitsDone} units done, {progress.unitsRemaining} remaining, {hours}" ]
    let candidate (c: ProgressCandidate) =
        let name = $"{scopeKindToString c.progressKind} {c.progressRulesVersion} {c.progressAssumptionSet}, {Month.toString c.progressCandidate}"
        let split =
            c.progressSplit
            |> Option.map (fun (available, locked) -> $"Provisional: {name}: Projected Split available ${dollars available}, locked ${dollars locked}")
            |> Option.toList
        let alone =
            c.byCorrelation
            |> List.collect (fun under ->
                under.progressSearches
                |> List.map (fun s ->
                    let failing =
                        if s.failingAbovePassing.IsEmpty then "none"
                        else s.failingAbovePassing |> List.map (fun a -> "$" + dollars a) |> String.concat ", "
                    $"Provisional: {name}, correlation {under.progressCorrelation}, {searchToString s.progressSearch}: least passing {amountText s.leastPassing}, bankrupt {share s.bankruptShare}, Stress-free {share s.stressFreeShare}; failing above a passing amount: {failing}"))
        let combined =
            c.requirements
            |> List.map (fun r ->
                let shares =
                    r.sharesByCorrelation
                    |> List.map (fun s ->
                        let source = if s.measured then "measured" else "grid point"
                        $"correlation {s.sharesCorrelation}: bankrupt {share s.sharesBankrupt}, Stress-free {share s.sharesStressFree} ({source})")
                    |> String.concat "; "
                $"Provisional: {name}, {searchToString r.requirementSearch} Requirement {amountText r.requirementAmount}; {shares}")
        split @ alone @ combined
    let splits =
        progress.splits
        |> List.map (fun split ->
            $"Provisional: Projected Split of {scopeKindToString split.kind} {split.rulesVersion} {split.assumptionSet} at {Month.toString split.candidate}: available ${dollars split.availableToday}, locked ${dollars split.lockedToday}")
    header @ splits @ (progress.candidates |> List.collect candidate) |> String.concat Environment.NewLine

let private progressJson (progress: Progress) : Result<string, IAppError> =
    let amount (a: float<usdToday> option) = a |> Option.map float
    Json.toJson
        { runId = progress.progressRunId
          complete = progress.complete
          unitsDone = progress.unitsDone
          unitsRemaining = progress.unitsRemaining
          secondsPerLife = progress.secondsPerLife
          hoursLeft = progress.hoursLeft
          provisional = true
          projectedSplits =
            progress.splits
            |> List.map (fun split ->
                { kind = scopeKindToString split.kind
                  rulesVersion = split.rulesVersion
                  assumptionSet = split.assumptionSet
                  candidate = Month.toString split.candidate
                  availableToday = float split.availableToday
                  lockedToday = float split.lockedToday
                  provisional = true })
          candidates =
            progress.candidates
            |> List.map (fun c ->
                { kind = scopeKindToString c.progressKind
                  rulesVersion = c.progressRulesVersion
                  assumptionSet = c.progressAssumptionSet
                  candidate = Month.toString c.progressCandidate
                  projectedSplit =
                    c.progressSplit
                    |> Option.map (fun (available, locked) ->
                        { availableToday = float available
                          lockedToday = float locked
                          provisional = true })
                  byCorrelation =
                    c.byCorrelation
                    |> List.map (fun under ->
                        { correlation = under.progressCorrelation
                          searches =
                            under.progressSearches
                            |> List.map (fun s ->
                                { search = searchToString s.progressSearch
                                  leastPassingToday = amount s.leastPassing
                                  bankruptShare = s.bankruptShare
                                  stressFreeShare = s.stressFreeShare
                                  failingAbovePassingToday = s.failingAbovePassing |> List.map float
                                  provisional = true }) })
                  requirements =
                    c.requirements
                    |> List.map (fun r ->
                        { search = searchToString r.requirementSearch
                          requirementToday = amount r.requirementAmount
                          shares =
                            r.sharesByCorrelation
                            |> List.map (fun s ->
                                { correlation = s.sharesCorrelation
                                  bankruptShare = s.sharesBankrupt
                                  stressFreeShare = s.sharesStressFree
                                  fromMeasurement = s.measured
                                  provisional = true })
                          provisional = true }) }) }

/// progress: what an incomplete (or complete) Run has stored, as a provisional view of the trend (REQ-MC-13.7): units
/// done and remaining, hours left, and each finished candidate's Requirements, shares and failing amounts. Reads only,
/// in a read-only results operation that holds no lock a Run's writes wait on; as JSON when asked.
let progress (runId: Guid) (asJson: bool) : Result<string, IAppError> =
    inResults MonteCarloRunRead false (fun context ->
        result {
            let! header = runId |> StoredRunHeader.fetchByRunId context
            let! units = runId |> StoredRunUnit.fetchByRunId context
            let! points = runId |> StoredGridPoint.fetchByRunId context
            let! splits = runId |> StoredSplit.fetchByRunId context
            let! measures = runId |> StoredMeasure.fetchByRunId context
            return header, units, points, splits, measures
        })
    |> Result.bind (fun (header, units, points, splits, measures) ->
        sourcesOf header
        |> Result.bind prepare
        |> Result.bind (fun prepared ->
            let complete =
                match header.status with
                | Ended(RunCompleted, _) -> true
                | _ -> false
            let view = ``convert [stored progress] to [Progress]`` runId complete prepared.fiTestInputs units points splits measures
            if asJson then progressJson view else Ok(progressText view)))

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

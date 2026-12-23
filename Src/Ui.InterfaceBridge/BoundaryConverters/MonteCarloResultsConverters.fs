module Ui.InterfaceBridge.BoundaryConverters.MonteCarloResultsConverters

open System
open System.Text.Json
open NodaTime
open NodaTime.Text
open App.Utility.IAppError
open App.Utility.Result
open App.Utility.Json
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarloResults
open Business.FinancialServices.MonteCarloResults.MonteCarloResultsError
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Ui.InterfaceBridge.InterfaceContracts.MonteCarloHouseholdContracts
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloDataConverters
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloHouseholdConverters
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloStartStateConverters

/// Tested grid amounts that failed above the least passing amount of one search, under one correlation.
type FailingAbovePassing =
    { requirement: RequirementKey
      correlation: float
      amountsToday: float<usdToday> list }

/// A wrong-way step (more money, a worse share beyond noise) of one search, under one correlation, on the
/// Validation set the grid is searched on.
type WrongWayStepAt =
    { wrongWayRequirement: RequirementKey
      wrongWayCorrelation: float
      wrongWayStep: Sanity.WrongWayStep }

/// A stored Run as the report reads it: the stored rows, and the stored inputs read back as the Run read them.
type MonteCarloReport =
    { stored: StoredRun.StoredRun
      household: HouseholdConfig
      rulesData: RulesData.RulesData
      alternateRules: RulesData.RulesData list
      assumptionSets: AssumptionSet.AssumptionSet list
      projectionSettings: RulesProjection.ProjectionSettings
      failingAbovePassing: FailingAbovePassing list
      wrongWaySteps: WrongWayStepAt list
      // Whether every grid point that ran Lives holds their outcomes, so the wrong-way check is paired; false for a Run
      // stored before they were kept, judged with the independent error.
      perLifeOutcomes: bool }

/// Whether every grid point that ran Lives holds each Life's outcomes.
let perLifeOutcomesHeld (gridPoints: GridPoint.GridPoint list) : bool =
    gridPoints |> List.forall (fun p -> p.livesEvaluated = 0 || (p.bankruptLives.IsSome && p.stressFreeLives.IsSome))

type private StoredStartStateJson =
    { asOf: LocalDate
      personList: JsonElement
      holdingFetchAsOf: JsonElement
      investmentAccountList: JsonElement
      accountFetchAll: JsonElement
      accountFetchBalances: JsonElement
      propertyList: JsonElement }

// A route's reply is kept as the JSON it returned; one stored as a JSON string holding that JSON reads the same.
let private routeText (element: JsonElement) : string =
    if element.ValueKind = JsonValueKind.String then element.GetString() else element.GetRawText()

/// The stored Start State: one JSON object holding the as-of date and each route's reply verbatim.
let ``convert [StartStateRouteJson] to [stored Start State]`` (json: StartStateRouteJson) : string =
    let asOf = LocalDatePattern.Iso.Format json.asOf
    $"{{\"asOf\":\"{asOf}\",\"personList\":{json.personList},\"holdingFetchAsOf\":{json.holdingFetchAsOf},"
    + $"\"investmentAccountList\":{json.investmentAccountList},\"accountFetchAll\":{json.accountFetchAll},"
    + $"\"accountFetchBalances\":{json.accountFetchBalances},\"propertyList\":{json.propertyList}}}"

let ``convert [stored Start State] to [StartStateRouteJson]`` (stored: string) : Result<StartStateRouteJson, IAppError> =
    stored
    |> Json.fromJson<StoredStartStateJson>
    |> Result.map (fun read ->
        { asOf = read.asOf
          personList = routeText read.personList
          holdingFetchAsOf = routeText read.holdingFetchAsOf
          investmentAccountList = routeText read.investmentAccountList
          accountFetchAll = routeText read.accountFetchAll
          accountFetchBalances = routeText read.accountFetchBalances
          propertyList = routeText read.propertyList })

let private requirementOrder (key: RequirementKey) =
    scopeKindToString key.kind, key.rulesVersion, key.assumptionSet, Month.index key.candidate, searchToString key.search

/// For each scope, candidate and search: the tested grid amounts that failed above the least passing one.
let ``convert [GridPoint list] to [FailingAbovePassing list]``
    (scopes: RunScope.RunScope list)
    (gridPoints: GridPoint.GridPoint list)
    : Result<FailingAbovePassing list, IAppError> =
    let scopeById = scopes |> List.map (fun scope -> scope.scopeId, scope) |> Map.ofList
    let failingIn ((scopeId: Guid, candidate: Month.Month, search: SearchKind), points: GridPoint.GridPoint list) =
        match scopeById.TryFind scopeId with
        | None -> Error(ResultsStoredRowInconsistent("grid_point", "its scope is not one of the Run's scopes") :> IAppError)
        | Some scope ->
            let leastPassing = points |> List.filter _.passed |> List.map _.amountToday |> List.sort |> List.tryHead
            let failing =
                match leastPassing with
                | None -> []
                | Some least -> points |> List.filter (fun p -> not p.passed && p.amountToday > least) |> List.map _.amountToday |> List.sort
            let key =
                { runId = scope.runId
                  kind = scope.kind
                  rulesVersion = scope.rulesVersion
                  assumptionSet = scope.assumptionSet
                  candidate = candidate
                  search = search }
            Ok(if failing.IsEmpty then None else Some { requirement = key; correlation = scope.correlation; amountsToday = failing })
    gridPoints
    |> List.groupBy (fun p -> p.scopeId, p.candidate, p.search)
    |> List.map failingIn
    |> convertListOfResultsToResultsList
    |> Result.map (List.choose id >> List.sortBy (fun f -> requirementOrder f.requirement, f.correlation))

/// For each scope, candidate and search: every pair of tested grid amounts on which the bankruptcy share rose or the
/// Stress-free share fell by more than two standard errors of the difference (paired where the points hold per-Life
/// outcomes, independent where they do not), each amount judged on the Lives it ran.
let ``convert [GridPoint list] to [WrongWayStepAt list]``
    (scopes: RunScope.RunScope list)
    (gridPoints: GridPoint.GridPoint list)
    : Result<WrongWayStepAt list, IAppError> =
    let scopeById = scopes |> List.map (fun scope -> scope.scopeId, scope) |> Map.ofList
    let stepsIn ((scopeId: Guid, candidate: Month.Month, search: SearchKind), points: GridPoint.GridPoint list) =
        match scopeById.TryFind scopeId with
        | None -> Error(ResultsStoredRowInconsistent("grid_point", "its scope is not one of the Run's scopes") :> IAppError)
        | Some scope ->
            let ascending = points |> List.sortBy _.amountToday |> List.toArray
            let measure (count: GridPoint.GridPoint -> int) (outcomes: GridPoint.GridPoint -> LifeBits.LifeBits option) : Sanity.ShareAt[] =
                ascending
                |> Array.map (fun p -> { at = p.amountToday; count = count p; lives = p.livesEvaluated; outcomes = outcomes p })
            let key =
                { runId = scope.runId
                  kind = scope.kind
                  rulesVersion = scope.rulesVersion
                  assumptionSet = scope.assumptionSet
                  candidate = candidate
                  search = search }
            Sanity.wrongWayStepsIn (measure _.bankruptCount _.bankruptLives) (measure _.stressFreeCount _.stressFreeLives)
            |> List.map (fun step -> { wrongWayRequirement = key; wrongWayCorrelation = scope.correlation; wrongWayStep = step })
            |> Ok
    gridPoints
    |> List.groupBy (fun p -> p.scopeId, p.candidate, p.search)
    |> List.map stepsIn
    |> convertListOfResultsToResultsList
    |> Result.map (List.concat >> List.sortBy (fun w -> requirementOrder w.wrongWayRequirement, w.wrongWayCorrelation, w.wrongWayStep.lowerAmount))

/// The report's reading of a stored Run. The grid points are read only for the failing amounts above a passing one.
let ``convert [StoredRun] to [MonteCarloReport]``
    (gridPoints: GridPoint.GridPoint list)
    (stored: StoredRun.StoredRun)
    : Result<MonteCarloReport, IAppError> =
    result {
        let! startState =
            stored.run.startState
            |> ``convert [stored Start State] to [StartStateRouteJson]``
            |> Result.bind ``convert [StartStateRouteJson] to [StartState]``
        let! household = stored.run.householdConfig |> readHouseholdConfig startState
        let! rulesData = stored.run.rulesData |> readRulesData
        let! alternateRules = stored.run.alternateRules |> List.map (fun file -> readRulesData file.contents) |> convertListOfResultsToResultsList
        let! allSets = stored.run.assumptionSets |> readAssumptionSets
        let economy = (configuration household).economy
        let! projectionSettings =
            RulesProjection.settings rulesData (Some economy.chainedCpiGap) economy.realWageDifferential economy.medicalTrendOverCpi
            |> Result.mapError toAppError
        let! failing = gridPoints |> ``convert [GridPoint list] to [FailingAbovePassing list]`` stored.scopes
        let! wrongWay = gridPoints |> ``convert [GridPoint list] to [WrongWayStepAt list]`` stored.scopes
        let usedSets = (configuration household).test.assumptionSets |> List.choose (fun name -> allSets |> AssumptionSet.tryFind name)
        return
            { stored = stored
              household = household
              rulesData = rulesData
              alternateRules = alternateRules
              assumptionSets = usedSets
              projectionSettings = projectionSettings
              failingAbovePassing = failing
              wrongWaySteps = wrongWay
              perLifeOutcomes = perLifeOutcomesHeld gridPoints }
    }

// ---- a Run's results → the results store's rows ----

/// Everything a Run stores once its Lives are done, as the results store's rows.
type RunRows =
    { scopes: RunScope.RunScope list
      projectionLives: ProjectionLife.ProjectionLife list
      projectedSplits: ProjectedSplit.ProjectedSplit list
      gridPoints: GridPoint.GridPoint list
      requirements: Requirement.Requirement list
      requirementMeasures: RequirementMeasure.RequirementMeasure list
      replayResults: ReplayResult.ReplayResult list
      retirementLives: RetirementLife.RetirementLife list
      presentPositions: PresentPosition.PresentPosition list
      positionChecks: PositionCheck.PositionCheck list
      householdPath: HouseholdPath.HouseholdPath list
      unsettledPlans: UnsettledPlans.UnsettledPlans list }

// A row's id from its Run and its key, so the same Run's results always carry the same ids: a name-based UUID
// (RFC 4122 version 5, SHA-1) in the Run's id as namespace.
let nameBasedId (runId: Guid) (key: string) : Guid =
    let name = Text.Encoding.UTF8.GetBytes key
    let hash = Security.Cryptography.SHA1.HashData(Array.append (runId.ToByteArray(true)) name)
    let bytes = Array.sub hash 0 16
    bytes.[6] <- (bytes.[6] &&& 0x0Fuy) ||| 0x50uy
    bytes.[8] <- (bytes.[8] &&& 0x3Fuy) ||| 0x80uy
    Guid(ReadOnlySpan<byte>(bytes), true)

let private idOf (runId: Guid) (key: string) : Guid = nameBasedId runId key

let private kindOf (group: Scopes.ResidencyGroup) (variant: ScopeVariant) : ScopeKind =
    match variant, group.kind with
    | ScopeVariant.ScheduledSocialSecurity, _ -> ScopeKind.ScheduledSocialSecurity
    | ScopeVariant.SpouseIncome, _ -> ScopeKind.SpouseIncome
    | ScopeVariant.ParameterUncertainty, _ -> ScopeKind.ParameterUncertainty
    | Baseline, Scopes.MainSearch -> Main
    | Baseline, Scopes.AlternateRulesSensitivity -> AlternateRules
    | Baseline, Scopes.ParameterUncertaintySensitivity -> ScopeKind.ParameterUncertainty

let private scopeIdOf (runId: Guid) (kind: ScopeKind) (rulesVersion: string) (assumptionSet: string) (correlation: float) : Guid =
    let correlationText = correlation.ToString("R", Globalization.CultureInfo.InvariantCulture)
    idOf runId $"scope|{scopeKindToString kind}|{rulesVersion}|{assumptionSet}|{correlationText}"

// The shared contract carries a fully funded ratio as +∞; the store keeps it as FullyFunded, never as an infinity.
let storedRatio (ratio: float) : StoredFundedRatio =
    if Double.IsPositiveInfinity ratio then FullyFunded else Ratio ratio

let private deflated (amounts: float<usd>[]) (inflation: float[]) : float<usdToday>[] =
    Array.map2 (fun (amount: float<usd>) (factor: float) -> amount / factor * 1.0<usdToday/usd>) amounts inflation

let private retirementLifeRow
    (runId: Guid)
    (purpose: LifePurpose)
    (scopeId: Guid)
    (futureSet: FutureSetId)
    (n: int)
    (candidate: Month.Month)
    (available: float<usdToday>)
    (locked: float<usdToday>)
    (outcome: RetirementOutcome)
    : RetirementLife.RetirementLife =
    { retirementLifeId =
        idOf runId $"life|{lifePurposeToString purpose}|{scopeId}|{futureSetToString futureSet}|{n}|{Month.toString candidate}"
      runId = runId
      purpose = purpose
      scopeId = scopeId
      futureSet = futureSet
      n = n
      candidate = candidate
      availableToday = available
      lockedToday = locked
      bankruptcy = outcome.bankruptcy
      lowestFundedRatio = storedRatio outcome.lowestFundedRatio
      lowestFundedRatioMonth = outcome.lowestFundedRatioMonth
      stressFree = outcome.stressFree
      forcedEquitySales = outcome.forcedEquitySales
      yearEnds = outcome.yearEnds }

let private replayRow
    (key: RequirementKey)
    (amount: float<usdToday>)
    (replay: Replay.ReplayRecord)
    : Result<ReplayResult.ReplayResult, IAppError> =
    match replay.outcome.replayWindow with
    | None -> Error(toAppError (ReplayWindowNotRecorded(Month.toString key.candidate, Month.toString replay.startMonth)))
    | Some window ->
        Ok
            { requirement = key
              amountToday = amount
              startMonth = replay.startMonth
              passed = replay.passed
              bankruptcy = replay.outcome.bankruptcy
              windowMonths = Month.monthsFrom key.candidate replay.windowEnd + 1
              fundedRatioAtWindowEnd = storedRatio window.fundedRatioAtEndOfLivedWindow }

let private decidedBy (lives: int) (point: FiTest.PointResult) : DecidedBy =
    if point.failedOnReplay then ByReplay
    elif point.livesSimulated < lives then ByCounts
    else ByFull

// ---- a Run's units → the results store's rows ----

/// Every scope of the Run, written with its header before any unit: each set's main search or sensitivity under each
/// correlation value.
let ``convert [FiTestInputs] to [RunScope list]`` (runId: Guid) (inputs: FiTest.FiTestInputs) : RunScope.RunScope list =
    let correlations = [ inputs.firstCorrelation; inputs.secondCorrelation ]
    FiTest.groupsOfRun inputs
    |> List.collect (fun group ->
        group.searchedVariants
        |> List.collect (fun variant ->
            let kind = kindOf group variant
            correlations
            |> List.mapi (fun ordinal correlation ->
                let scope: RunScope.RunScope =
                    { scopeId = scopeIdOf runId kind group.rulesVersion group.assumptionSet correlation
                      runId = runId
                      kind = kind
                      rulesVersion = group.rulesVersion
                      assumptionSet = group.assumptionSet
                      correlation = correlation
                      correlationOrdinal = ordinal }
                scope)))

let private emptyRows: RunRows =
    { scopes = []
      projectionLives = []
      projectedSplits = []
      gridPoints = []
      requirements = []
      requirementMeasures = []
      replayResults = []
      retirementLives = []
      presentPositions = []
      positionChecks = []
      householdPath = []
      unsettledPlans = [] }

let private groupProjectionRows (runId: Guid) (candidates: Month.Month[]) (projected: FiTest.GroupProjections) : RunRows =
    let group = projected.projectedGroup
    let groupKind = kindOf group group.projectionVariant
    let projectionLives =
        projected.projectionSets
        |> List.collect (fun set ->
            let scopeId = scopeIdOf runId groupKind group.rulesVersion group.assumptionSet set.projectionCorrelation
            set.records
            |> Array.toList
            |> List.mapi (fun i record ->
                let life: ProjectionLife.ProjectionLife =
                    { scopeId = scopeId
                      futureSet = set.projectionFutureSet
                      n = i + 1
                      firstCandidate = record.firstCandidate
                      availableToday = deflated record.availableFunds record.cumulativeInflation
                      countableToday = deflated record.countableWealth record.cumulativeInflation
                      cumulativeInflation = record.cumulativeInflation }
                life))
    let splits =
        projected.projectedSplits
        |> Array.toList
        |> List.mapi (fun k (split: Business.FinancialServices.MonteCarlo.ProjectedSplit.ProjectedSplit) ->
            let row: ProjectedSplit.ProjectedSplit =
                { runId = runId
                  kind = groupKind
                  rulesVersion = group.rulesVersion
                  assumptionSet = group.assumptionSet
                  candidate = candidates.[k]
                  availableToday = split.available
                  lockedToday = split.locked
                  medianN = split.medianLife }
            row)
    { emptyRows with
        projectionLives = projectionLives
        projectedSplits = splits }

let private combineRows (a: RunRows) (b: RunRows) : RunRows =
    { scopes = a.scopes @ b.scopes
      projectionLives = a.projectionLives @ b.projectionLives
      projectedSplits = a.projectedSplits @ b.projectedSplits
      gridPoints = a.gridPoints @ b.gridPoints
      requirements = a.requirements @ b.requirements
      requirementMeasures = a.requirementMeasures @ b.requirementMeasures
      replayResults = a.replayResults @ b.replayResults
      retirementLives = a.retirementLives @ b.retirementLives
      presentPositions = a.presentPositions @ b.presentPositions
      positionChecks = a.positionChecks @ b.positionChecks
      householdPath = a.householdPath @ b.householdPath
      unsettledPlans = a.unsettledPlans @ b.unsettledPlans }

/// One unit's rows: a candidate unit's grid points, those an agreement added to them, a measurement unit's measures (and, under the first correlation
/// value, the candidate's Requirements and the replays at them), a present-position unit's rows, or the last unit's
/// rows that span candidates; with the group's Projection Lives and Projected Splits when it is the group's first unit
/// stored. Together a Run's units give the rows of the whole Run.
let ``convert [UnitResult] to [RunRows]``
    (runId: Guid)
    (inputs: FiTest.FiTestInputs)
    (unit: FiTest.UnitResult)
    : Result<RunRows, IAppError> =
    let groups = FiTest.groupsOfRun inputs |> List.toArray
    let candidates = inputs.candidates |> List.toArray
    let correlations = [| inputs.firstCorrelation; inputs.secondCorrelation |]
    let setOf (set: UnitOrder.RunSet) =
        let group = groups.[set.groupIndex]
        group, kindOf group group.searchedVariants.[set.variantIndex]
    let keyOf (group: Scopes.ResidencyGroup) (kind: ScopeKind) (k: int) (search: SearchKind) : RequirementKey =
        { runId = runId
          kind = kind
          rulesVersion = group.rulesVersion
          assumptionSet = group.assumptionSet
          candidate = candidates.[k]
          search = search }
    let gridPointsOf (set: UnitOrder.RunSet) (c: int) (k: int) (scans: (SearchKind * FiTest.PointResult[]) list) =
        let group, kind = setOf set
        let scopeId = scopeIdOf runId kind group.rulesVersion group.assumptionSet correlations.[c]
        scans
        |> List.collect (fun (search, points) ->
            points
            |> Array.toList
            |> List.map (fun p ->
                let point: GridPoint.GridPoint =
                    { scopeId = scopeId
                      candidate = candidates.[k]
                      search = search
                      amountToday = p.amount
                      passed = p.passed
                      decidedBy = decidedBy inputs.lives p
                      livesEvaluated = p.livesSimulated
                      bankruptCount = p.bankruptCount
                      stressFreeCount = p.stressFreeCount
                      bankruptLives = p.bankruptLives
                      stressFreeLives = p.stressFreeLives }
                point))
    let own: Result<RunRows, IAppError> =
        match unit.output with
        | FiTest.CandidateDone o ->
            Ok { emptyRows with gridPoints = gridPointsOf o.candidateSet o.candidateCorrelation o.candidateIndex o.scans }
        | FiTest.AgreementDone o ->
            Ok
                { emptyRows with
                    gridPoints = o.addedScans |> List.mapi (fun c scans -> gridPointsOf o.agreementSet c o.agreementCandidate scans) |> List.concat }
        | FiTest.MeasurementDone o ->
            let group, kind = setOf o.measurementSet
            let k = o.measurementCandidate
            let searched = ProjectedSplit.searches o.measurementSplit
            let requirements =
                o.requirements
                |> List.map (fun (search, requirement, byCorrelation) ->
                    let row: Requirement.Requirement =
                        { key = keyOf group kind k search
                          amountToday =
                            match requirement with
                            | Requirement.Reachable amount -> Some amount
                            | Requirement.Unreachable -> None
                          leastPassingByCorrelation = byCorrelation }
                    row)
            // A search not run (no locked funds) takes the Available search's measurement, stored under each key.
            let perOutcome =
                [ AvailableSearch; TotalSearch ]
                |> List.choose (fun search ->
                    let scanned = if searched |> List.contains search then search else AvailableSearch
                    o.measured
                    |> List.tryFind (fun m -> m.measuredSearch = scanned)
                    |> Option.map (fun m -> keyOf group kind k search, m))
            let measures =
                perOutcome
                |> List.collect (fun (key, m) ->
                    let c = m.measuredUnder
                    let row (futureSet: FutureSetId) (share: TestShare.Measurement) (testFailing: bool) : RequirementMeasure.RequirementMeasure =
                        { requirement = key
                          correlation = c.measuredCorrelation
                          futureSet = futureSet
                          bankruptShare = share.bankrupt.share
                          bankruptStandardError = share.bankrupt.standardError
                          stressFreeShare = share.stressFree.share
                          stressFreeStandardError = share.stressFree.standardError
                          medianYearsShort = share.medianYearsShortAmongBankrupt
                          testFailing = testFailing }
                    [ row Validation c.validation false
                      row Test c.test (c.testVerdict.bankruptShareFailing || c.testVerdict.stressFreeShareFailing) ])
            perOutcome
            |> List.collect (fun (key, m) -> m.replaysAt |> Option.defaultValue [] |> List.map (replayRow key m.requirementAmount))
            |> convertListOfResultsToResultsList
            |> Result.map (fun replays ->
                { emptyRows with
                    requirements = requirements
                    requirementMeasures = measures
                    replayResults = replays })
        | FiTest.PresentDone o ->
            let group, _ = setOf o.presentSet
            let p = o.presentMeasurement
            let row futureSet (m: TestShare.Measurement) passed : PresentPosition.PresentPosition =
                { runId = runId
                  assumptionSet = group.assumptionSet
                  correlation = p.presentCorrelation
                  futureSet = futureSet
                  bankruptShare = m.bankrupt.share
                  stressFreeShare = m.stressFree.share
                  replaysPassed = o.presentReplaysPassed
                  passed = passed }
            Ok { emptyRows with presentPositions = [ row Validation p.presentValidation p.validationPasses; row Test p.presentTest p.testPasses ] }
        | FiTest.FinalDone o ->
            let deciding = groups.[0]
            let decidingScopeId = scopeIdOf runId Main deciding.rulesVersion deciding.assumptionSet inputs.firstCorrelation
            let chartLives =
                match o.finalChart with
                | None -> []
                | Some chart ->
                    let k = Array.findIndex ((=) chart.chartCandidate) candidates
                    let available, locked =
                        match ProjectedSplit.pair TotalSearch o.finalDecidingSplits.[k] chart.chartTotalRequirement with
                        | Pair(available, locked) -> available, locked
                        | Unrescaled -> chart.chartTotalRequirement, 0.0<usdToday>
                    chart.outcomes
                    |> Array.toList
                    |> List.mapi (fun i outcome ->
                        retirementLifeRow runId TotalRequirementChart decidingScopeId Test (i + 1) chart.chartCandidate available locked outcome)
            let approximationLives =
                o.finalApproximation
                |> List.map (fun a ->
                    let available = a.lifePosition.availableToday
                    let locked = max 0.0<usdToday> (a.lifePosition.countableToday - available)
                    retirementLifeRow runId ApproximationCheck decidingScopeId Test a.life a.approximationCandidate available locked a.approximationOutcome)
            Ok
                { emptyRows with
                    retirementLives = chartLives @ approximationLives
                    positionChecks =
                        o.finalPositionCheck.byCandidate
                        |> List.map (fun c ->
                            let check: PositionCheck.PositionCheck =
                                { runId = runId
                                  candidate = c.candidate
                                  availableToday = c.position.availableToday
                                  countableToday = c.position.countableToday
                                  meets = c.meetsRequirement }
                            check)
                    householdPath =
                        o.finalPath.sharesCrossed
                        |> Array.toList
                        |> List.mapi (fun k share ->
                            let path: HouseholdPath.HouseholdPath =
                                { runId = runId
                                  candidate = candidates.[k]
                                  shareCrossed = share }
                            path)
                    unsettledPlans =
                        o.finalUnsettled
                        |> List.map (fun c ->
                            let counts: UnsettledPlans.UnsettledPlans =
                                { runId = runId
                                  assumptionSet = c.unsettledSet
                                  lives = c.lives
                                  livesWithUnsettledPlan = c.livesWithUnsettledPlan
                                  plans = c.plans
                                  unsettledPlans = c.unsettledPlans }
                            counts) }
    own
    |> Result.map (fun rows ->
        match unit.groupProjections with
        | Some projected -> combineRows (groupProjectionRows runId candidates projected) rows
        | None -> rows)

/// The unit's own row: its name, place in the order stored, Lives, seconds, replay verdict and counts.
let ``convert [UnitResult] to [RunUnit]`` (runId: Guid) (ordinal: int) (unit: FiTest.UnitResult) : RunUnit.RunUnit =
    { runId = runId
      unitName = unit.unitName
      ordinal = ordinal
      lives = unit.unitLives
      projectionLives = unit.unitProjectionLives
      seconds = unit.unitSeconds
      replaysPassed =
        match unit.output with
        | FiTest.PresentDone o -> Some o.presentReplaysPassed
        | _ -> None
      tallies =
        unit.unitTallies
        |> List.map (fun t ->
            { assumptionSet = t.unsettledSet
              lives = t.lives
              livesWithUnsettledPlan = t.livesWithUnsettledPlan
              plans = t.plans
              unsettledPlans = t.unsettledPlans }) }

/// The units a Run has stored, as a resume reads them back: each candidate unit's grid points in grid order, each
/// present-position unit's replay verdict, and every unit's counts. A stored unit the inputs do not name is an error.
let ``convert [RunUnit list] to [stored units]``
    (runId: Guid)
    (inputs: FiTest.FiTestInputs)
    (units: RunUnit.RunUnit list)
    (gridPoints: GridPoint.GridPoint list)
    : Result<Map<UnitOrder.UnitKey, FiTest.StoredUnit>, IAppError> =
    let groups = FiTest.groupsOfRun inputs |> List.toArray
    let candidates = inputs.candidates |> List.toArray
    let correlations = [| inputs.firstCorrelation; inputs.secondCorrelation |]
    let keyByName = FiTest.unitsOf inputs |> List.map (fun key -> FiTest.unitNameOf inputs key, key) |> Map.ofList
    let pointsByScope =
        gridPoints |> List.groupBy (fun p -> p.scopeId, p.candidate) |> Map.ofList
    let scansOf (set: UnitOrder.RunSet) (c: int) (k: int) : (SearchKind * FiTest.PointResult[]) list =
        let group = groups.[set.groupIndex]
        let kind = kindOf group group.searchedVariants.[set.variantIndex]
        let scopeId = scopeIdOf runId kind group.rulesVersion group.assumptionSet correlations.[c]
        let points = pointsByScope |> Map.tryFind (scopeId, candidates.[k]) |> Option.defaultValue []
        [ AvailableSearch; TotalSearch ]
        |> List.choose (fun search ->
            match points |> List.filter (fun p -> p.search = search) |> List.sortBy (fun p -> p.amountToday) with
            | [] -> None
            | found ->
                let asResults =
                    found
                    |> List.map (fun p ->
                        let point: FiTest.PointResult =
                            { amount = p.amountToday
                              passed = p.passed
                              failedOnReplay = (p.decidedBy = ByReplay)
                              livesSimulated = p.livesEvaluated
                              bankruptCount = p.bankruptCount
                              stressFreeCount = p.stressFreeCount
                              bankruptLives = p.bankruptLives
                              stressFreeLives = p.stressFreeLives }
                        point)
                    |> List.toArray
                Some(search, asResults))
    units
    |> List.map (fun unit ->
        match keyByName |> Map.tryFind unit.unitName with
        | None -> Error(ResultsStoredRowInconsistent("run_unit", $"the unit {unit.unitName} is not one of the Run's") :> IAppError)
        | Some key ->
            let scans =
                match key with
                | UnitOrder.CandidateUnit(set, c, k) -> scansOf set c k
                | _ -> []
            let stored: FiTest.StoredUnit =
                { storedScans = scans
                  storedReplaysPassed = unit.replaysPassed
                  storedTallies =
                    unit.tallies
                    |> List.map (fun t ->
                        { unsettledSet = t.assumptionSet
                          lives = t.lives
                          livesWithUnsettledPlan = t.livesWithUnsettledPlan
                          plans = t.plans
                          unsettledPlans = t.unsettledPlans }) }
            Ok(key, stored))
    |> convertListOfResultsToResultsList
    |> Result.map Map.ofList

// ---- an incomplete Run's provisional view ----

/// One search of a candidate under one correlation value alone: the amount it found, its least tested amount at and above
/// which every tested amount passes (None: unreachable); the shares its grid point's Lives gave there; and the tested
/// amounts that failed above a passing one.
type ProgressSearch =
    { progressSearch: SearchKind
      leastPassing: float<usdToday> option
      bankruptShare: float option
      stressFreeShare: float option
      failingAbovePassing: float<usdToday> list }

type ProgressCorrelation =
    { progressCorrelation: float
      progressSearches: ProgressSearch list }

/// One search's Requirement once both correlation values are stored, with its shares under each value:
/// the measurement's test set once measured, else the grid point's at the Requirement, which the value's search may not
/// have tested until the candidate's agreement is stored (it has no shares there until then).
type ProgressShares =
    { sharesCorrelation: float
      sharesBankrupt: float option
      sharesStressFree: float option
      measured: bool
      testedAtRequirement: bool }

type ProgressRequirement =
    { requirementSearch: SearchKind
      requirementAmount: float<usdToday> option
      sharesByCorrelation: ProgressShares list }

type ProgressCandidate =
    { progressKind: ScopeKind
      progressRulesVersion: string
      progressAssumptionSet: string
      progressCandidate: Month.Month
      progressSplit: (float<usdToday> * float<usdToday>) option
      byCorrelation: ProgressCorrelation list
      requirements: ProgressRequirement list }

type Progress =
    { progressRunId: Guid
      complete: bool
      unitsDone: int
      unitsRemaining: int
      secondsPerLife: float option
      hoursLeft: float option
      // Each set's Projected Split by candidate, once its first unit is stored.
      splits: ProjectedSplit.ProjectedSplit list
      candidates: ProgressCandidate list
      // The wrong-way pairs among the grid points stored so far.
      wrongWaySteps: WrongWayStepAt list
      // Whether the stored grid points hold per-Life outcomes (the check is paired) or not (independent error).
      perLifeOutcomes: bool
      // The ceilings the two searches run to.
      totalCeiling: float<usdToday>
      availableCeiling: float<usdToday> }

/// The provisional view of a Run from what it has stored: the hours left by the core's estimate, and each finished
/// candidate's figures read from its stored grid points and measurements.
let ``convert [stored progress] to [Progress]``
    (runId: Guid)
    (version: ModelVersion.ModelVersion)
    (complete: bool)
    (inputs: FiTest.FiTestInputs)
    (units: RunUnit.RunUnit list)
    (gridPoints: GridPoint.GridPoint list)
    (splits: ProjectedSplit.ProjectedSplit list)
    (measures: RequirementMeasure.RequirementMeasure list)
    (wrongWaySteps: WrongWayStepAt list)
    : Progress =
    let groups = FiTest.groupsOfRun inputs |> List.toArray
    let candidates = inputs.candidates |> List.toArray
    let correlations = [| inputs.firstCorrelation; inputs.secondCorrelation |]
    // A Run of a version whose searches do not agree has no agreement units, stored or to come.
    let hasUnit (key: UnitOrder.UnitKey) = UnitOrder.kindOf key <> UnitOrder.AgreementKind || ModelVersion.correlationsAgree version
    let all = FiTest.unitsOf inputs |> List.filter hasUnit |> List.map (fun key -> FiTest.unitNameOf inputs key, key)
    let doneNames = units |> List.map _.unitName |> Set.ofList
    let remaining = all |> List.filter (fun (name, _) -> not (doneNames.Contains name))
    let keyOf = all |> Map.ofList
    let storedKeys = units |> List.choose (fun u -> keyOf |> Map.tryFind u.unitName)
    let costs =
        units
        |> List.choose (fun u ->
            keyOf
            |> Map.tryFind u.unitName
            |> Option.map (fun key ->
                let cost: Estimate.UnitCost =
                    { costKind = UnitOrder.kindOf key
                      retirementLives = u.lives
                      projectionLives = u.projectionLives
                      seconds = u.seconds }
                cost))
    let groupsStarted = storedKeys |> List.choose FiTest.groupOfUnit |> Set.ofList
    let groupsToStart =
        remaining |> List.choose (fun (_, key) -> FiTest.groupOfUnit key) |> List.distinct |> List.filter (fun g -> not (groupsStarted.Contains g))
    let secondsPerLife, hoursLeft =
        Estimate.hoursLeft costs (remaining |> List.map (snd >> UnitOrder.kindOf)) groupsToStart.Length (FiTest.projectionLivesPerGroup inputs)
    let pointsBy = gridPoints |> List.groupBy (fun p -> p.scopeId, p.candidate, p.search) |> Map.ofList
    let sharesOf (p: GridPoint.GridPoint) =
        if p.livesEvaluated > 0 then
            Some(float p.bankruptCount / float p.livesEvaluated), Some(float p.stressFreeCount / float p.livesEvaluated)
        else
            None, None
    let pointAt (amount: float<usdToday>) (points: GridPoint.GridPoint[]) = points |> Array.tryFind (fun p -> p.amountToday = amount)
    // The Available Requirement is unreachable above the Available ceiling, also where one search served both.
    let withinCeiling (search: SearchKind) (least: float<usdToday> option) =
        match search with
        | AvailableSearch -> least |> Option.filter (fun amount -> amount <= inputs.availableCeiling)
        | TotalSearch -> least
    // `search` is the Requirement reported; `scanned` the search whose stored points give it (the Available search's
    // where one search served both).
    let aloneOfScanned (scopeId: Guid) (candidate: Month.Month) (search: SearchKind) (scanned: SearchKind) =
        pointsBy
        |> Map.tryFind (scopeId, candidate, scanned)
        |> Option.map (fun points ->
            let ascending = points |> List.sortBy _.amountToday |> List.toArray
            let least =
                (GridSearch.ofDecisions (ascending |> Array.map _.amountToday) (ascending |> Array.map _.passed)).leastPassing
                |> withinCeiling search
            let atLeast = least |> Option.bind (fun amount -> ascending |> Array.tryFind (fun p -> p.amountToday = amount))
            let lowestPassing = ascending |> Array.tryFind _.passed |> Option.map _.amountToday
            let bankrupt, stressFree = atLeast |> Option.map sharesOf |> Option.defaultValue (None, None)
            { progressSearch = search
              leastPassing = least
              bankruptShare = bankrupt
              stressFreeShare = stressFree
              failingAbovePassing =
                match lowestPassing with
                | None -> []
                | Some lowest -> ascending |> Array.filter (fun p -> not p.passed && p.amountToday > lowest) |> Array.map _.amountToday |> Array.toList },
            ascending)
    let aloneOf (scopeId: Guid) (candidate: Month.Month) (search: SearchKind) = aloneOfScanned scopeId candidate search search
    let storedCandidateUnits =
        all
        |> List.choose (fun (name, key) ->
            match key with
            | UnitOrder.CandidateUnit(set, c, k) when doneNames.Contains name -> Some(set, c, k)
            | _ -> None)
    let progressCandidates =
        storedCandidateUnits
        |> List.groupBy (fun (set, _, k) -> set, k)
        |> List.sortBy (fun ((set, k), _) -> set.groupIndex, set.variantIndex, k)
        |> List.map (fun ((set, k), stored) ->
            let group = groups.[set.groupIndex]
            let kind = kindOf group group.searchedVariants.[set.variantIndex]
            let candidate = candidates.[k]
            let groupKind = kindOf group group.projectionVariant
            let split =
                splits
                |> List.tryFind (fun s -> s.kind = groupKind && s.rulesVersion = group.rulesVersion && s.assumptionSet = group.assumptionSet && s.candidate = candidate)
            let searched =
                match split with
                | Some s when s.lockedToday > 0.0<usdToday> -> [ AvailableSearch; TotalSearch ]
                | _ -> [ AvailableSearch ]
            let correlationsStored = stored |> List.map (fun (_, c, _) -> c) |> List.sort
            let scopeOf c = scopeIdOf runId kind group.rulesVersion group.assumptionSet correlations.[c]
            let alone =
                correlationsStored
                |> List.map (fun c ->
                    c,
                    searched |> List.choose (fun search -> aloneOf (scopeOf c) candidate search))
            let requirements =
                if correlationsStored.Length < correlations.Length then
                    []
                else
                    [ AvailableSearch; TotalSearch ]
                    |> List.map (fun search ->
                        let scanned = if searched |> List.contains search then search else AvailableSearch
                        let byC =
                            correlationsStored
                            |> List.map (fun c -> c, (aloneOfScanned (scopeOf c) candidate search scanned).Value)
                        let amount = byC |> List.map (fun (_, (s, _)) -> s.leastPassing) |> Requirement.combine
                        let amountToday =
                            match amount with
                            | Requirement.Reachable a -> Some a
                            | Requirement.Unreachable -> None
                        { requirementSearch = search
                          requirementAmount = amountToday
                          sharesByCorrelation =
                            byC
                            |> List.map (fun (c, (_, points)) ->
                                let measuredHere =
                                    measures
                                    |> List.tryFind (fun m ->
                                        m.requirement.kind = kind && m.requirement.rulesVersion = group.rulesVersion
                                        && m.requirement.assumptionSet = group.assumptionSet && m.requirement.candidate = candidate
                                        && m.requirement.search = search && m.correlation = correlations.[c] && m.futureSet = Test)
                                match measuredHere, amountToday with
                                | Some m, _ ->
                                    { sharesCorrelation = correlations.[c]
                                      sharesBankrupt = Some m.bankruptShare
                                      sharesStressFree = Some m.stressFreeShare
                                      measured = true
                                      testedAtRequirement = amountToday |> Option.exists (fun a -> (pointAt a points).IsSome) }
                                | None, Some a ->
                                    let point = pointAt a points
                                    let bankrupt, stressFree = point |> Option.map sharesOf |> Option.defaultValue (None, None)
                                    { sharesCorrelation = correlations.[c]
                                      sharesBankrupt = bankrupt
                                      sharesStressFree = stressFree
                                      measured = false
                                      testedAtRequirement = point.IsSome }
                                | None, None ->
                                    { sharesCorrelation = correlations.[c]
                                      sharesBankrupt = None
                                      sharesStressFree = None
                                      measured = false
                                      testedAtRequirement = false }) })
            { progressKind = kind
              progressRulesVersion = group.rulesVersion
              progressAssumptionSet = group.assumptionSet
              progressCandidate = candidate
              progressSplit = split |> Option.map (fun s -> s.availableToday, s.lockedToday)
              byCorrelation =
                alone
                |> List.map (fun (c, found) ->
                    { progressCorrelation = correlations.[c]
                      progressSearches = found |> List.map fst })
              requirements = requirements })
    { progressRunId = runId
      complete = complete
      unitsDone = units.Length
      unitsRemaining = remaining.Length
      secondsPerLife = secondsPerLife
      hoursLeft = hoursLeft
      splits = splits
      candidates = progressCandidates
      wrongWaySteps = wrongWaySteps
      perLifeOutcomes = perLifeOutcomesHeld gridPoints
      totalCeiling = inputs.gridCeiling
      availableCeiling = inputs.availableCeiling }

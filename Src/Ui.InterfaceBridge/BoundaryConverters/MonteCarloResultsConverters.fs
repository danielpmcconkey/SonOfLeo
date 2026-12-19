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

/// Grid amounts that failed above the least passing amount of one search, under one correlation.
type FailingAbovePassing =
    { requirement: RequirementKey
      correlation: float
      amountsToday: float<usdToday> list }

/// A stored Run as the report reads it: the stored rows, and the stored inputs read back as the Run read them.
type MonteCarloReport =
    { stored: StoredRun.StoredRun
      household: HouseholdConfig
      rulesData: RulesData.RulesData
      alternateRules: RulesData.RulesData list
      assumptionSets: AssumptionSet.AssumptionSet list
      projectionSettings: RulesProjection.ProjectionSettings
      failingAbovePassing: FailingAbovePassing list }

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

/// For each scope, candidate and search: the grid amounts that failed above the least passing one.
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
        let usedSets = (configuration household).test.assumptionSets |> List.choose (fun name -> allSets |> AssumptionSet.tryFind name)
        return
            { stored = stored
              household = household
              rulesData = rulesData
              alternateRules = alternateRules
              assumptionSets = usedSets
              projectionSettings = projectionSettings
              failingAbovePassing = failing }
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

let private measureRows (key: RequirementKey) (measurement: FiTest.RequirementMeasurement) : RequirementMeasure.RequirementMeasure list =
    let row (correlation: float) (futureSet: FutureSetId) (m: TestShare.Measurement) (testFailing: bool) : RequirementMeasure.RequirementMeasure =
        { requirement = key
          correlation = correlation
          futureSet = futureSet
          bankruptShare = m.bankrupt.share
          bankruptStandardError = m.bankrupt.standardError
          stressFreeShare = m.stressFree.share
          stressFreeStandardError = m.stressFree.standardError
          // No Life bankrupt: no median; the report shows none where the bankrupt share is zero.
          medianYearsShort = m.medianYearsShortAmongBankrupt
          testFailing = testFailing }
    measurement.byCorrelation
    |> List.collect (fun c ->
        [ row c.measuredCorrelation Validation c.validation false
          row c.measuredCorrelation Test c.test (c.testVerdict.bankruptShareFailing || c.testVerdict.stressFreeShareFailing) ])

let private decidedBy (lives: int) (point: FiTest.PointResult) : DecidedBy =
    if point.failedOnReplay then ByReplay
    elif point.livesSimulated < lives then ByCounts
    else ByFull

type private VariantRows =
    { variantScopes: RunScope.RunScope list
      variantGridPoints: GridPoint.GridPoint list
      variantRequirements: Requirement.Requirement list
      variantMeasures: RequirementMeasure.RequirementMeasure list
      variantReplays: Result<ReplayResult.ReplayResult, IAppError> list }

let private variantRows
    (runId: Guid)
    (inputs: FiTest.FiTestInputs)
    (group: Scopes.ResidencyGroup)
    (variant: FiTest.VariantResult)
    : VariantRows =
    let kind = kindOf group variant.searchedVariant
    let correlations = [ inputs.firstCorrelation; inputs.secondCorrelation ]
    let scopeId = scopeIdOf runId kind group.rulesVersion group.assumptionSet
    let perSearch =
        variant.candidateResults
        |> Array.toList
        |> List.collect (fun c ->
            let searched = ProjectedSplit.searches c.split
            [ c.availableSearch; c.totalSearch ]
            |> List.map (fun outcome ->
                let key =
                    { runId = runId
                      kind = kind
                      rulesVersion = group.rulesVersion
                      assumptionSet = group.assumptionSet
                      candidate = c.candidate
                      search = outcome.search }
                let requirement: Requirement.Requirement =
                    { key = key
                      amountToday =
                        match outcome.requirement with
                        | Requirement.Reachable amount -> Some amount
                        | Requirement.Unreachable -> None
                      leastPassingByCorrelation = outcome.searchesByCorrelation |> List.map _.result.leastPassing }
                // A search not run (no locked funds) takes the Available search's points, which are stored once.
                let points =
                    if searched |> List.contains outcome.search then
                        outcome.searchesByCorrelation
                        |> List.collect (fun s ->
                            s.points
                            |> Array.toList
                            |> List.map (fun p ->
                                let point: GridPoint.GridPoint =
                                    { scopeId = scopeId s.searchCorrelation
                                      candidate = c.candidate
                                      search = outcome.search
                                      amountToday = p.amount
                                      passed = p.passed
                                      decidedBy = decidedBy inputs.lives p
                                      livesEvaluated = p.livesSimulated
                                      bankruptCount = p.bankruptCount
                                      stressFreeCount = p.stressFreeCount }
                                point))
                    else
                        []
                let measures, replays =
                    match outcome.measurement with
                    | None -> [], []
                    | Some m -> measureRows key m, m.replaysAtRequirement |> List.map (replayRow key m.measuredAmount)
                requirement, points, measures, replays))
    { variantScopes =
        correlations
        |> List.mapi (fun ordinal correlation ->
            let scope: RunScope.RunScope =
                { scopeId = scopeId correlation
                  runId = runId
                  kind = kind
                  rulesVersion = group.rulesVersion
                  assumptionSet = group.assumptionSet
                  correlation = correlation
                  correlationOrdinal = ordinal }
            scope)
      variantGridPoints = perSearch |> List.collect (fun (_, points, _, _) -> points)
      variantRequirements = perSearch |> List.map (fun (requirement, _, _, _) -> requirement)
      variantMeasures = perSearch |> List.collect (fun (_, _, measures, _) -> measures)
      variantReplays = perSearch |> List.collect (fun (_, _, _, replays) -> replays) }

/// The rows a finished Run stores: every scope's grid points, Requirements and measurements, the replays at each
/// Requirement, each residency group's Projection Lives and Projected Splits, the present-position test, the chart's and
/// the approximation check's Retirement Lives, the position check and the household's path (design §9.2).
let ``convert [FiTestResult] to [RunRows]``
    (runId: Guid)
    (inputs: FiTest.FiTestInputs)
    (fiTest: FiTest.FiTestResult)
    : Result<RunRows, IAppError> =
    let candidates = fiTest.candidateMonths
    let groupRows (g: FiTest.GroupResult) =
        let group = g.group
        let groupKind = kindOf group group.projectionVariant
        let variants = g.variantResults |> List.map (variantRows runId inputs group)
        let projectionLives =
            g.projections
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
            g.splits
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
        let presentPositions =
            match g.presentPosition with
            | None -> []
            | Some present ->
                let replaysPassed = present.presentReplays |> List.forall _.passed
                present.presentByCorrelation
                |> List.collect (fun p ->
                    let row futureSet (m: TestShare.Measurement) passed : PresentPosition.PresentPosition =
                        { runId = runId
                          assumptionSet = group.assumptionSet
                          correlation = p.presentCorrelation
                          futureSet = futureSet
                          bankruptShare = m.bankrupt.share
                          stressFreeShare = m.stressFree.share
                          replaysPassed = replaysPassed
                          passed = passed }
                    [ row Validation p.presentValidation p.validationPasses; row Test p.presentTest p.testPasses ])
        variants, projectionLives, splits, presentPositions
    let perGroup = fiTest.groups |> List.map groupRows
    let variants = perGroup |> List.collect (fun (v, _, _, _) -> v)
    let deciding = fiTest.groups.Head
    let decidingScopeId =
        scopeIdOf runId Main deciding.group.rulesVersion deciding.group.assumptionSet inputs.firstCorrelation
    let chartLives =
        match fiTest.chartLives with
        | None -> []
        | Some chart ->
            let k = Array.findIndex ((=) chart.chartCandidate) candidates
            let available, locked =
                match ProjectedSplit.pair TotalSearch deciding.splits.[k] chart.chartTotalRequirement with
                | Pair(available, locked) -> available, locked
                | Unrescaled -> chart.chartTotalRequirement, 0.0<usdToday>
            chart.outcomes
            |> Array.toList
            |> List.mapi (fun i outcome ->
                retirementLifeRow runId TotalRequirementChart decidingScopeId Test (i + 1) chart.chartCandidate available locked outcome)
    let approximationLives =
        fiTest.approximation
        |> List.map (fun a ->
            let available = a.lifePosition.availableToday
            let locked = max 0.0<usdToday> (a.lifePosition.countableToday - available)
            retirementLifeRow runId ApproximationCheck decidingScopeId Test a.life a.approximationCandidate available locked a.approximationOutcome)
    result {
        let! replays = variants |> List.collect _.variantReplays |> convertListOfResultsToResultsList
        return
            { scopes = variants |> List.collect _.variantScopes
              projectionLives = perGroup |> List.collect (fun (_, lives, _, _) -> lives)
              projectedSplits = perGroup |> List.collect (fun (_, _, splits, _) -> splits)
              gridPoints = variants |> List.collect _.variantGridPoints
              requirements = variants |> List.collect _.variantRequirements
              requirementMeasures = variants |> List.collect _.variantMeasures
              replayResults = replays
              retirementLives = chartLives @ approximationLives
              presentPositions = perGroup |> List.collect (fun (_, _, _, present) -> present)
              positionChecks =
                fiTest.positionCheck.byCandidate
                |> List.map (fun c ->
                    let check: PositionCheck.PositionCheck =
                        { runId = runId
                          candidate = c.candidate
                          availableToday = c.position.availableToday
                          countableToday = c.position.countableToday
                          meets = c.meetsRequirement }
                    check)
              householdPath =
                fiTest.householdPath.sharesCrossed
                |> Array.toList
                |> List.mapi (fun k share ->
                    let path: HouseholdPath.HouseholdPath =
                        { runId = runId
                          candidate = candidates.[k]
                          shareCrossed = share }
                    path)
              unsettledPlans =
                fiTest.unsettledPlans
                |> List.map (fun c ->
                    let counts: UnsettledPlans.UnsettledPlans =
                        { runId = runId
                          assumptionSet = c.unsettledSet
                          lives = c.lives
                          livesWithUnsettledPlan = c.livesWithUnsettledPlan
                          plans = c.plans
                          unsettledPlans = c.unsettledPlans }
                    counts) }
    }

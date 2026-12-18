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

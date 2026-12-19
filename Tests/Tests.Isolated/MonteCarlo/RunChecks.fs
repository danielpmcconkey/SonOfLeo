module Tests.Isolated.MonteCarlo.RunChecks

// The checks the Run makes before any Life (MonteCarloRoutes.prepareOn and the run routes' own), and the results
// converter's mappings that no Life-level test reaches: each on the exemplar household, in memory, with one input
// changed. Nothing here touches a database.

open System
open System.IO
open System.Text.Json.Nodes
open Xunit
open App.Utility.IAppError
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Ui.InterfaceBridge.InterfaceContracts.MonteCarloHouseholdContracts
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloResultsConverters
open Ui.InterfaceBridge.Routes
open Tests.Isolated.MonteCarlo.HouseholdConfiguration

module Exemplar = Tests.Helpers.MonteCarloExemplar

let private noRouteReplies: StartStateRouteJson =
    { asOf = Exemplar.asOf
      personList = "[]"
      holdingFetchAsOf = "[]"
      investmentAccountList = "[]"
      accountFetchAll = "[]"
      accountFetchBalances = "[]"
      propertyList = "[]" }

let private sources () : MonteCarloRoutes.RunSources =
    let embedded = MonteCarloRoutes.embeddedTexts () |> Result.defaultWith (fun e -> failwith (e.ToMessage()))
    { startState = noRouteReplies
      householdJson = Exemplar.json ()
      rulesJson = embedded.embeddedRulesJson
      alternateRules = []
      assumptionSetsJson = embedded.embeddedAssumptionSetsJson
      marketHistoryVersionJson = embedded.embeddedMarketHistoryVersionJson
      marketHistoryCsv = embedded.embeddedMarketHistoryCsv }

/// The MonteCarloError a route refused with; fails the test when it did not refuse or refused with another kind.
let private refusal (outcome: Result<'T, IAppError>) : MonteCarloError =
    match outcome with
    | Error(:? MonteCarloError as e) -> e
    | Error e -> failwith $"refused with another kind of error: {e.ToMessage()}"
    | Ok _ -> failwith "not refused"

let private prepareWith (s: MonteCarloRoutes.RunSources) = MonteCarloRoutes.prepareOn (exemplarStartState ()) s

// ---- before any Life ----

[<Fact>]
let ``REQ-MC-4.4 REQ-MC-4.5 an alternate rules set carrying the current rules' version fails the Run before any Life is simulated, naming the version`` () =
    let s = sources ()
    let current = (JsonNode.Parse s.rulesJson).["version"].GetValue<string>()
    let outcome = prepareWith { s with alternateRules = [ "alternate.json", s.rulesJson ] }
    Assert.Equal(RulesDataVersionRepeated current, refusal outcome)

[<Fact>]
let ``REQ-MC-5.9 a market history whose version file gives no version fails the Run before any Life is simulated`` () =
    let s = sources ()
    let versionFile = JsonNode.Parse s.marketHistoryVersionJson
    versionFile.["version"] <- null
    let outcome = prepareWith { s with marketHistoryVersionJson = versionFile.ToJsonString() }
    Assert.Equal(MarketHistoryVersionMissing, refusal outcome)

[<Fact>]
let ``REQ-MC-12.11 a configuration naming an Assumption Set the Assumption Sets file does not hold fails the Run before any Life is simulated, naming the set`` () =
    let s = sources ()
    let household = edited [ put "test.assumptionSets" "[\"Vanguard\", \"Nowhere Example Set\"]" ]
    let outcome = prepareWith { s with householdJson = household }
    Assert.Equal(AssumptionSetNotInFile "Nowhere Example Set", refusal outcome)

[<Fact>]
let ``REQ-MC-13.2 a code version that names no commit is refused, since a Run made with it could not record which code made it`` () =
    Assert.Equal(CodeVersionUnknown "1.0.0; generator=x", refusal (MonteCarloRoutes.confirmCodeVersionNamesCommit "1.0.0; generator=x"))
    Assert.Equal(CodeVersionUnknown "1.0.0+main; generator=x", refusal (MonteCarloRoutes.confirmCodeVersionNamesCommit "1.0.0+main; generator=x"))

[<Fact>]
let ``REQ-MC-13.2 a code version that names a commit is accepted, with or without uncommitted changes`` () =
    Assert.True(Result.isOk (MonteCarloRoutes.confirmCodeVersionNamesCommit "1.0.0+abc1234; generator=x"))
    Assert.True(Result.isOk (MonteCarloRoutes.confirmCodeVersionNamesCommit "1.0.0+abc1234-dirty; generator=x"))

// The design note "household facts live outside the repository": a report holds the household's figures, so the Run
// refuses to write one inside a repository's working tree.
let private withDirectory (work: string -> unit) =
    let path = Path.Combine(Path.GetTempPath(), "sonofleo-mc-runchecks-" + Guid.NewGuid().ToString("N"))
    Directory.CreateDirectory path |> ignore
    try
        work path
    finally
        Directory.Delete(path, true)

[<Fact>]
let ``a report directory inside a git working tree is refused, naming the directory and the working tree`` () =
    withDirectory (fun root ->
        Directory.CreateDirectory(Path.Combine(root, ".git")) |> ignore
        let reports = Path.Combine(root, "reports")
        Directory.CreateDirectory reports |> ignore
        Assert.Equal(ReportDirectoryInsideRepository(reports, root), refusal (MonteCarloRoutes.confirmReportDirectory reports)))

[<Fact>]
let ``a report directory outside any git working tree is accepted`` () =
    withDirectory (fun root ->
        let reports = Path.Combine(root, "reports")
        Directory.CreateDirectory reports |> ignore
        Assert.True(Result.isOk (MonteCarloRoutes.confirmReportDirectory reports)))

// ---- the results converter ----

[<Fact>]
let ``REQ-MC-11.1 a Funded Ratio of +infinity is stored as fully funded, and a finite one as that ratio`` () =
    Assert.Equal(FullyFunded, storedRatio Double.PositiveInfinity)
    Assert.Equal(Ratio 0.85, storedRatio 0.85)

[<Fact>]
let ``REQ-MC-11.1 a stored row's id is a name-based UUID (RFC 4122 version 5) from the Run's id and the row's key`` () =
    // RFC 4122's own example: the DNS namespace and the name "www.example.com".
    let dns = Guid.Parse "6ba7b810-9dad-11d1-80b4-00c04fd430c8"
    Assert.Equal(Guid.Parse "2ed6657d-e927-568b-95e1-2665a8aea6a2", nameBasedId dns "www.example.com")
    let runId = Guid.Parse "0f0e0d0c-0b0a-4908-8706-050403020100"
    let id = nameBasedId runId "scope|Main|2027.1|Vanguard|-0.3"
    Assert.Equal(5, id.Version)
    Assert.Equal(id, nameBasedId runId "scope|Main|2027.1|Vanguard|-0.3")
    Assert.NotEqual(id, nameBasedId (Guid.NewGuid()) "scope|Main|2027.1|Vanguard|-0.3")

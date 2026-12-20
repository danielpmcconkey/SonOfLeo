namespace Tests.Integrated.MonteCarlo

open System
open System.Text.Json.Nodes
open NodaTime
open App.Utility.IAppError
open App.Utility.Result
open App.DataAccessLayer.SimulationResults
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.ModelVersion
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarloResults
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Tests.Helpers
open Tests.Helpers.Railroad
open Tests.Helpers.TestError
open Xunit

// The results store uses the results database, not SonOfLeo's, so it has its own collection and
// not the SharedTestData fixture. Form 3: each test owns its transaction and rolls it back.
[<CollectionDefinition("ResultsStore")>]
type ResultsStoreCollection() = class end

// Invented rows only. Every expected value is a literal written here, never a value the store produced.
module private ResultsStoreData =

    /// Runs the body inside a results transaction the test owns, then rolls it back whatever happens.
    let inResultsTransaction (body: ResultsContext.ResultsContext -> Result<unit, IAppError>) : unit =
        let transaction =
            createResultsTransaction () |> Result.defaultWith (fun e -> failwith (e.ToMessage()))
        try
            ResultsContext.create transaction (Instant.FromUtc(2051, 12, 18, 12, 0)) |> body |> railroadWrapper
        finally
            rollback transaction |> ignore

    // A Start State as read: the route payloads for an invented household, written compactly (jsonb would
    // reformat it, json keeps it). Two Investment Accounts with three lines, the first line with two reported lots;
    // the second line has no reported cost basis and the Roth account no contribution basis. Two cash balances and
    // one liability.
    let startStateJson =
        """{"asOf":"2051-12-15","personList":[{"name":"Avery Example","birthdate":"1975-06-14"},{"name":"Jordan Example","birthdate":"1978-09-03"}],"""
        + """"holdingFetchAsOf":[{"accountName":"Example Brokerage","taxTreatment":"Taxable","snapshotDate":"2051-12-12","contributionBasis":null,"lines":["""
        + """{"securityName":"Example Total Stock Index","quantity":412.375,"price":131.07,"marketValue":54050.99,"reportedCostBasis":38112.40,"lots":["""
        + """{"acquiredDate":"2044-03-11","quantity":300.125,"reportedCostBasis":24010.00},{"acquiredDate":"2051-08-02","quantity":112.25,"reportedCostBasis":14102.40}]},"""
        + """{"securityName":"Example Bond Index","quantity":220,"price":9.81,"marketValue":2158.20,"reportedCostBasis":null,"lots":[]}]},"""
        + """{"accountName":"Example Roth IRA","taxTreatment":"TaxFreeRoth","snapshotDate":"2051-12-10","contributionBasis":null,"lines":["""
        + """{"securityName":"Example Money Market","quantity":7310.55,"price":1,"marketValue":7310.55,"reportedCostBasis":7310.55,"lots":[]}]}],"""
        + """"accountFetchBalances":[{"accountCode":"1110","accountName":"Example Checking","netBalance":8422.17},"""
        + """{"accountCode":"1120","accountName":"Example Savings","netBalance":15200.00},"""
        + """{"accountCode":"2110","accountName":"Example Card","netBalance":1317.62}]}"""

    // Two Assumption Sets with different values everywhere, one rate carried to thirteen decimal places.
    let assumptionSetsJson =
        """{"version":"example-1","sets":["""
        + """{"name":"First Example Set","stocks":{"return":0.057,"volatility":0.148},"bonds":{"return":0.0712345678901},"inflation":{"rate":0.02}},"""
        + """{"name":"Second Example Set","stocks":{"return":0.043,"volatility":0.161},"bonds":{"return":0.049},"inflation":{"rate":0.027}}]}"""

    let policy: PolicyReference =
        { policy = { name = "example-guardrails"; version = 3 }
          parameters = [ "floorShare", 0.035; "guardrailUpper", 1.2; "guardrailLower", 0.8125 ] }

    // Microsecond-aligned, as Clock.now makes every instant the application stores; the sub-second digits are not zero.
    let startedAt = Instant.FromUtc(2051, 12, 18, 14, 3, 27).PlusTicks(1_234_560L)

    let run (runId: Guid) : Run.Run =
        { runId = runId
          startedAt = startedAt
          status = Running
          asOfDate = LocalDate(2051, 12, 15)
          startState = startStateJson
          householdConfig = MonteCarloExemplar.json ()
          rulesDataVersion = "rules-2026-12-01.3"
          rulesData = """{"version":"rules-2026-12-01.3","note":"invented"}"""
          alternateRules = []
          assumptionSets = assumptionSetsJson
          marketHistoryVersion = "market-history-2026-11-30.2"
          marketHistorySha256 = "9f2c4be1d0a37e55c6b8f1e02d4a9c7b3e6f5a8d1c2b4e7f9a0b3c6d8e1f2a4b"
          marketHistoryCsv = "month,stocks,bonds,cash,inflation\n1926-01,0.0031,0.0042,0.0027,-0.0011\n"
          futureSets =
            [ { futureSet = Training; lives = 2000 }
              { futureSet = Validation; lives = 700 }
              { futureSet = Test; lives = 300 } ]
          policy = policy
          codeVersion = "3f9c2e1a"
          modelVersion = { major = 4; minor = 11 }
          rerunOf = None
          inputsSha256 = None }

    /// A second Run differing from the first in every header field.
    let otherRun (runId: Guid) : Run.Run =
        { run runId with
            startedAt = Instant.FromUtc(2051, 12, 19, 9, 15, 2).PlusTicks(70L)
            asOfDate = LocalDate(2051, 12, 18)
            startState = """{"asOf":"2051-12-18","personList":[],"holdingFetchAsOf":[],"accountFetchBalances":[]}"""
            householdConfig = """{"invented":"another household"}"""
            rulesDataVersion = "rules-2027-01-15.1"
            rulesData = """{"version":"rules-2027-01-15.1"}"""
            assumptionSets = """{"version":"example-2","sets":[]}"""
            marketHistoryVersion = "market-history-2026-12-31.1"
            marketHistorySha256 = "0000000000000000000000000000000000000000000000000000000000000001"
            marketHistoryCsv = "month,stocks,bonds,cash,inflation\n"
            futureSets =
                [ { futureSet = Training; lives = 50 }
                  { futureSet = Validation; lives = 20 }
                  { futureSet = Test; lives = 10 } ]
            policy = { policy = { name = "another-policy"; version = 1 }; parameters = [ "only", 0.5 ] }
            codeVersion = "aa11bb22"
            modelVersion = { major = 5; minor = 0 } }

    let scope (runId: Guid) (scopeId: Guid) : RunScope.RunScope =
        { scopeId = scopeId
          runId = runId
          kind = Main
          rulesVersion = "rules-2026-12-01.3"
          assumptionSet = "First Example Set"
          correlation = 0.1
          correlationOrdinal = 0 }

    let yearEnd year portfolio countable inflation taxes healthcare credit : YearEndRecord =
        { year = year
          portfolio = portfolio * 1.0<usd>
          countableWealth = countable * 1.0<usd>
          cumulativeInflation = inflation
          taxes = taxes * 1.0<usd>
          healthcare = healthcare * 1.0<usd>
          premiumTaxCredit = credit * 1.0<usd> }

    let retirementLife (runId: Guid) (scopeId: Guid) : RetirementLife.RetirementLife =
        { retirementLifeId = Guid.NewGuid()
          runId = runId
          purpose = TotalRequirementChart
          scopeId = scopeId
          futureSet = Validation
          n = 17
          candidate = Month.create 2056 4
          availableToday = 1_250_000.0<usdToday>
          lockedToday = 430_000.0<usdToday>
          bankruptcy = None
          lowestFundedRatio = Ratio 0.8317
          lowestFundedRatioMonth = Month.create 2069 9
          stressFree = false
          forcedEquitySales = []
          yearEnds =
            [ yearEnd 2056 1_712_450.25 1_655_000.5 1.0412 18_420.11 9_310.4 0.0
              yearEnd 2057 1_698_002.75 1_640_120.0 1.0651 21_007.93 13_880.02 4_215.5
              yearEnd 2058 1_731_884.0 1_602_333.25 1.0903 19_550.0 14_402.77 5_120.25
              yearEnd 2059 1_689_100.5 1_590_010.75 1.1188 22_731.6 15_010.0 3_998.75 ] }

    /// Writes a Run, its one scope and the given Retirement Lives.
    let persistRunWithLives (context: ResultsContext.ResultsContext) (runId: Guid) (scopeId: Guid) lives =
        result {
            do! run runId |> Run.persist context
            do! scope runId scopeId |> RunScope.persist context
            do! lives |> RetirementLife.persistBatch context
        }

    /// Writes one Retirement Life of a fresh Run and returns the one Life read back for that Run.
    let roundTripLife (context: ResultsContext.ResultsContext) (shape: RetirementLife.RetirementLife -> RetirementLife.RetirementLife) =
        result {
            let runId, scopeId = Guid.NewGuid(), Guid.NewGuid()
            do! persistRunWithLives context runId scopeId [ retirementLife runId scopeId |> shape ]
            let! lives = runId |> RetirementLife.fetchByRunId context
            return! match lives with
                    | [ life ] -> Ok life
                    | other -> Error(TestingError $"expected one Life read back, got {other.Length}" :> IAppError)
        }

    let roundTripRun (context: ResultsContext.ResultsContext) =
        result {
            let runId = Guid.NewGuid()
            do! run runId |> Run.persist context
            return! runId |> Run.fetchByRunId context
        }

open ResultsStoreData

[<Collection("ResultsStore")>]
type ResultsStoreTests() =

    // ---- The Run header (REQ-MC-13.2) ----

    [<Fact>]
    member _.``REQ-MC-13.2 a stored Run's start instant reads back as the same instant to the tick`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripRun context
                // 2051-12-18T14:03:27.123456Z, written as a literal: the tick count is the expected value.
                Assert.Equal(Instant.FromUtc(2051, 12, 18, 14, 3, 27).PlusTicks(1_234_560L), read.startedAt)
                Assert.Equal(25_865_210_071_234_560L, read.startedAt.ToUnixTimeTicks())
            })

    [<Fact>]
    member _.``REQ-MC-13.2 a stored Run's as-of date reads back as the date written`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripRun context
                Assert.Equal(LocalDate(2051, 12, 15), read.asOfDate)
            })

    [<Fact>]
    member _.``REQ-MC-2.2 REQ-MC-13.2 a stored Start State reads back equal to the one written, every account line, cash balance and liability included`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripRun context
                // The whole text, character for character: three account lines, two cash balances, one liability.
                Assert.Equal(startStateJson, read.startState)
                let node = JsonNode.Parse read.startState
                let securities =
                    node["holdingFetchAsOf"].AsArray()
                    |> Seq.collect (fun account -> account["lines"].AsArray())
                    |> Seq.map (fun line -> line["securityName"].GetValue<string>(), line["marketValue"].GetValue<decimal>())
                    |> List.ofSeq
                Assert.Equal<(string * decimal) list>(
                    [ "Example Total Stock Index", 54050.99M; "Example Bond Index", 2158.20M; "Example Money Market", 7310.55M ],
                    securities)
                let balances =
                    node["accountFetchBalances"].AsArray()
                    |> Seq.map (fun b -> b["accountCode"].GetValue<string>(), b["netBalance"].GetValue<decimal>())
                    |> List.ofSeq
                Assert.Equal<(string * decimal) list>([ "1110", 8422.17M; "1120", 15200.00M; "2110", 1317.62M ], balances)
            })

    [<Fact>]
    member _.``REQ-MC-2.2 a stored Start State's reported lots read back lot for lot as written`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripRun context
                let node = JsonNode.Parse read.startState
                let lots =
                    node["holdingFetchAsOf"].[0].["lines"].[0].["lots"].AsArray()
                    |> Seq.map (fun lot ->
                        lot["acquiredDate"].GetValue<string>(),
                        lot["quantity"].GetValue<decimal>(),
                        lot["reportedCostBasis"].GetValue<decimal>())
                    |> List.ofSeq
                Assert.Equal<(string * decimal * decimal) list>(
                    [ "2044-03-11", 300.125M, 24010.00M; "2051-08-02", 112.25M, 14102.40M ],
                    lots)
            })

    [<Fact>]
    member _.``REQ-MC-2.2 a value absent from the stored Start State reads back absent, not as zero`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripRun context
                let node = JsonNode.Parse read.startState
                // The bond line's cost basis and the Roth account's contribution basis were read as absent (null).
                let bondLine = node["holdingFetchAsOf"].[0].["lines"].AsArray().[1].AsObject()
                let roth = node["holdingFetchAsOf"].[1].AsObject()
                Assert.True(bondLine.ContainsKey "reportedCostBasis", "the bond line's cost basis key is gone")
                Assert.Null(bondLine["reportedCostBasis"])
                Assert.True(roth.ContainsKey "contributionBasis", "the Roth account's contribution basis key is gone")
                Assert.Null(roth["contributionBasis"])
            })

    // REQ-MC-2.2 "a Run explained after SonOfLeo's data for its as-of date has changed shows the Start State it
    // stored, not the changed read" (carried from slice 12, s12-carried.md) is written in ResultsStoreExplainTests, at
    // the end of this file: it needs SonOfLeo's shared fixture and a Run made through the CLI.

    [<Fact>]
    member _.``REQ-MC-13.2 a stored household configuration reads back equal to the one written, every field included`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripRun context
                // The exemplar's file text, read from the test helpers' resource, not from the store.
                Assert.Equal(MonteCarloExemplar.json (), read.householdConfig)
            })

    [<Fact>]
    member _.``REQ-MC-13.2 a stored Run's rules data version reads back as the version written`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripRun context
                Assert.Equal("rules-2026-12-01.3", read.rulesDataVersion)
            })

    [<Fact>]
    member _.``REQ-MC-13.2 each of a Run's two Assumption Sets reads back with its own values, none swapped or merged`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripRun context
                let node = JsonNode.Parse read.assumptionSets
                let sets =
                    node["sets"].AsArray()
                    |> Seq.map (fun set ->
                        set["name"].GetValue<string>(),
                        set["stocks"].["return"].GetValue<decimal>(),
                        set["stocks"].["volatility"].GetValue<decimal>(),
                        set["bonds"].["return"].GetValue<decimal>(),
                        set["inflation"].["rate"].GetValue<decimal>())
                    |> List.ofSeq
                Assert.Equal<(string * decimal * decimal * decimal * decimal) list>(
                    [ "First Example Set", 0.057M, 0.148M, 0.0712345678901M, 0.02M
                      "Second Example Set", 0.043M, 0.161M, 0.049M, 0.027M ],
                    sets)
            })

    [<Fact>]
    member _.``REQ-MC-13.2 an Assumption Set rate with more decimal places than a cent reads back with every digit`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripRun context
                let node = JsonNode.Parse read.assumptionSets
                let rate = node["sets"].[0].["bonds"].["return"]
                Assert.Equal("0.0712345678901", rate.ToJsonString())
                Assert.Equal(0.0712345678901M, rate.GetValue<decimal>())
            })

    [<Fact>]
    member _.``REQ-MC-13.2 a stored Run's market history file version reads back as the version written`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripRun context
                Assert.Equal("market-history-2026-11-30.2", read.marketHistoryVersion)
            })

    [<Fact>]
    member _.``REQ-MC-13.2 the training, validation and test Future sets each read back with the number of Lives written for that set`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripRun context
                let sizes = read.futureSets |> List.map (fun s -> s.futureSet, s.lives)
                Assert.Equal<(FutureSetId * int) list>([ Training, 2000; Validation, 700; Test, 300 ], sizes)
            })

    [<Fact>]
    member _.``REQ-MC-13.2 a stored Run's policy reads back with its name and every parameter value written`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripRun context
                Assert.Equal("example-guardrails", read.policy.policy.name)
                Assert.Equal(3, read.policy.policy.version)
                Assert.Equal<(string * float) list>(
                    [ "floorShare", 0.035; "guardrailUpper", 1.2; "guardrailLower", 0.8125 ],
                    read.policy.parameters)
            })

    [<Fact>]
    member _.``REQ-MC-13.2 a stored Run's code version reads back as the version written`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripRun context
                Assert.Equal("3f9c2e1a", read.codeVersion)
            })

    [<Fact>]
    member _.``REQ-MC-13.2 a model version whose major and minor numbers differ reads back with each number in its own place`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripRun context
                Assert.Equal(4, read.modelVersion.major)
                Assert.Equal(11, read.modelVersion.minor)
            })

    [<Fact>]
    member _.``REQ-MC-13.2 two Runs stored one after the other each read back their own header, the first unchanged by the second`` () =
        inResultsTransaction (fun context ->
            result {
                let firstId, secondId = Guid.NewGuid(), Guid.NewGuid()
                do! run firstId |> Run.persist context
                do! otherRun secondId |> Run.persist context
                let! first = firstId |> Run.fetchByRunId context
                let! second = secondId |> Run.fetchByRunId context
                // Every header field at once: the records are compared whole.
                Assert.Equal(run firstId, first)
                Assert.Equal(otherRun secondId, second)
            })

    // ---- Life records and aggregates (REQ-MC-11.1) ----

    [<Fact>]
    member _.``REQ-MC-11.1 a stored Projection Life reads back with its available funds, countable wealth and cumulative inflation at every candidate month written`` () =
        inResultsTransaction (fun context ->
            result {
                let runId, scopeId = Guid.NewGuid(), Guid.NewGuid()
                do! run runId |> Run.persist context
                do! scope runId scopeId |> RunScope.persist context
                let life: ProjectionLife.ProjectionLife =
                    { scopeId = scopeId
                      futureSet = Test
                      n = 41
                      firstCandidate = Month.create 2052 1
                      availableToday = [| 812_004.5; 818_310.25; 820_007.0; 826_115.75 |] |> Array.map (fun v -> v * 1.0<usdToday>)
                      countableToday = [| 1_402_550.0; 1_409_812.5; 1_411_000.25; 1_420_333.0 |] |> Array.map (fun v -> v * 1.0<usdToday>)
                      cumulativeInflation = [| 1.0021; 1.0039; 1.0062; 1.0080 |] }
                do! life |> ProjectionLife.persist context
                let! lives = runId |> ProjectionLife.fetchByRunId context
                let readBack =
                    lives
                    |> List.collect (fun l ->
                        [ for i in 0 .. l.availableToday.Length - 1 ->
                            l.futureSet,
                            l.n,
                            Month.toString (Month.addMonths i l.firstCandidate),
                            float (l.availableToday[i]),
                            float (l.countableToday[i]),
                            l.cumulativeInflation[i] ])
                Assert.Equal<(FutureSetId * int * string * float * float * float) list>(
                    [ Test, 41, "2052-01", 812_004.5, 1_402_550.0, 1.0021
                      Test, 41, "2052-02", 818_310.25, 1_409_812.5, 1.0039
                      Test, 41, "2052-03", 820_007.0, 1_411_000.25, 1.0062
                      Test, 41, "2052-04", 826_115.75, 1_420_333.0, 1.0080 ],
                    readBack)
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a stored Retirement Life reads back under the Future, policy, Retirement Date and tested pair it was written for`` () =
        inResultsTransaction (fun context ->
            result {
                let runId, scopeId = Guid.NewGuid(), Guid.NewGuid()
                do! persistRunWithLives context runId scopeId [ retirementLife runId scopeId ]
                // The report's read of the Run: the Life, its scope and the Run's policy together.
                let! stored = runId |> StoredRun.fetchByRunId context
                let life = Assert.Single stored.retirementLives
                let lifeScope = Assert.Single stored.scopes
                Assert.Equal(scopeId, life.scopeId)
                Assert.Equal((scopeId, "First Example Set", 0.1), (lifeScope.scopeId, lifeScope.assumptionSet, lifeScope.correlation))
                Assert.Equal((Validation, 17), (life.futureSet, life.n))
                Assert.Equal("example-guardrails", stored.run.policy.policy.name)
                Assert.Equal("2056-04", Month.toString life.candidate)
                Assert.Equal((1_250_000.0, 430_000.0), (float life.availableToday, float life.lockedToday))
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a stored bankrupt Retirement Life reads back bankrupt, with its bankruptcy month and Years Short as written`` () =
        inResultsTransaction (fun context ->
            result {
                let! read =
                    roundTripLife context (fun l -> { l with bankruptcy = Some { month = Month.create 2074 7; yearsShort = 6.4167 } })
                let readBack = read.bankruptcy |> Option.map (fun b -> Month.toString b.month, b.yearsShort)
                Assert.Equal(Some("2074-07", 6.4167), readBack)
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a stored Retirement Life that was not bankrupt reads back not bankrupt, with no bankruptcy month and no Years Short`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripLife context (fun l -> { l with bankruptcy = None })
                Assert.Equal(None, read.bankruptcy)
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a Retirement Life reads back every Forced Equity Sale written and no other, each with its own month and amount`` () =
        inResultsTransaction (fun context ->
            result {
                let sales: ForcedEquitySale list =
                    [ { month = Month.create 2058 2; amount = 18_250.75<usd> }
                      { month = Month.create 2058 3; amount = 4_100.0<usd> }
                      { month = Month.create 2063 11; amount = 61_007.33<usd> } ]
                let! read = roundTripLife context (fun l -> { l with forcedEquitySales = sales })
                let readSales = read.forcedEquitySales |> List.map (fun s -> Month.toString s.month, float s.amount)
                Assert.Equal<(string * float) list>([ "2058-02", 18_250.75; "2058-03", 4_100.0; "2063-11", 61_007.33 ], readSales)
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a Retirement Life with no Forced Equity Sale reads back with none`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripLife context (fun l -> { l with forcedEquitySales = [] })
                Assert.Empty read.forcedEquitySales
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a stored Retirement Life's lowest Funded Ratio and its month read back as written`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripLife context id
                Assert.Equal(Ratio 0.8317, read.lowestFundedRatio)
                Assert.Equal("2069-09", Month.toString read.lowestFundedRatioMonth)
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a stored Stress-free Retirement Life reads back Stress-free`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripLife context (fun l -> { l with stressFree = true })
                Assert.True(read.stressFree, "a Stress-free Life read back not Stress-free")
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a stored Retirement Life that was not Stress-free reads back not Stress-free`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripLife context (fun l -> { l with stressFree = false })
                Assert.False(read.stressFree, "a Life that was not Stress-free read back Stress-free")
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a stored Retirement Life's Portfolio and countable wealth read back for every year end written, in year order`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripLife context id
                let yearEnds = read.yearEnds |> List.map (fun y -> y.year, float y.portfolio, float y.countableWealth)
                Assert.Equal<(int * float * float) list>(
                    [ 2056, 1_712_450.25, 1_655_000.5
                      2057, 1_698_002.75, 1_640_120.0
                      2058, 1_731_884.0, 1_602_333.25
                      2059, 1_689_100.5, 1_590_010.75 ],
                    yearEnds)
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a stored Retirement Life's taxes, healthcare costs and credit received read back for every year written, each against its own year`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripLife context id
                let years =
                    read.yearEnds |> List.map (fun y -> y.year, float y.taxes, float y.healthcare, float y.premiumTaxCredit)
                Assert.Equal<(int * float * float * float) list>(
                    [ 2056, 18_420.11, 9_310.4, 0.0
                      2057, 21_007.93, 13_880.02, 4_215.5
                      2058, 19_550.0, 14_402.77, 5_120.25
                      2059, 22_731.6, 15_010.0, 3_998.75 ],
                    years)
            })

    [<Fact>]
    member _.``REQ-MC-11.1 Life records stored for two Runs each read back under their own Run and not the other's`` () =
        inResultsTransaction (fun context ->
            result {
                let firstRun, firstScope, secondRun, secondScope = Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()
                let firstLives = [ { retirementLife firstRun firstScope with n = 3 }; { retirementLife firstRun firstScope with n = 5 } ]
                let secondLife = { retirementLife secondRun secondScope with n = 8 }
                do! persistRunWithLives context firstRun firstScope firstLives
                do! persistRunWithLives context secondRun secondScope [ secondLife ]
                let projection scopeId n : ProjectionLife.ProjectionLife =
                    { scopeId = scopeId
                      futureSet = Training
                      n = n
                      firstCandidate = Month.create 2052 1
                      availableToday = [| 100.0<usdToday> |]
                      countableToday = [| 200.0<usdToday> |]
                      cumulativeInflation = [| 1.0 |] }
                do! [ projection firstScope 12; projection secondScope 13 ] |> ProjectionLife.persistBatch context
                let! firstRead = firstRun |> RetirementLife.fetchByRunId context
                let! secondRead = secondRun |> RetirementLife.fetchByRunId context
                let! firstProjection = firstRun |> ProjectionLife.fetchByRunId context
                let! secondProjection = secondRun |> ProjectionLife.fetchByRunId context
                let ids (lives: RetirementLife.RetirementLife list) = lives |> List.map (fun l -> l.retirementLifeId, l.n) |> List.sort
                Assert.Equal<(Guid * int) list>(ids firstLives, ids firstRead)
                Assert.Equal<(Guid * int) list>([ secondLife.retirementLifeId, 8 ], ids secondRead)
                Assert.Equal<(Guid * int) list>([ firstScope, 12 ], firstProjection |> List.map (fun l -> l.scopeId, l.n))
                Assert.Equal<(Guid * int) list>([ secondScope, 13 ], secondProjection |> List.map (fun l -> l.scopeId, l.n))
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a Run's aggregates read back with every value written, from a store apart from its Life records, and reading the Life records returns no aggregate`` () =
        inResultsTransaction (fun context ->
            result {
                let runId, scopeId = Guid.NewGuid(), Guid.NewGuid()
                let life = retirementLife runId scopeId
                do! persistRunWithLives context runId scopeId [ life ]
                // Counts per grid point.
                let gridPoints: GridPoint.GridPoint list =
                    [ { scopeId = scopeId; candidate = Month.create 2056 4; search = AvailableSearch; amountToday = 1_200_000.0<usdToday>
                        passed = false; decidedBy = ByCounts; livesEvaluated = 2000; bankruptCount = 263; stressFreeCount = 1311
                        bankruptLives = None; stressFreeLives = None }
                      { scopeId = scopeId; candidate = Month.create 2056 4; search = AvailableSearch; amountToday = 1_250_000.0<usdToday>
                        passed = true; decidedBy = ByFull; livesEvaluated = 2000; bankruptCount = 187; stressFreeCount = 1544
                        bankruptLives = None; stressFreeLives = None } ]
                do! gridPoints |> GridPoint.persistBatch context
                // Shares per candidate, with their standard errors and the median Years Short.
                let key: RequirementKey =
                    { runId = runId; kind = Main; rulesVersion = "rules-2026-12-01.3"; assumptionSet = "First Example Set"
                      candidate = Month.create 2056 4; search = AvailableSearch }
                let requirement: Requirement.Requirement =
                    { key = key; amountToday = Some 1_250_000.0<usdToday>; leastPassingByCorrelation = [ Some 1_250_000.0<usdToday>; None ] }
                do! requirement |> Requirement.persist context
                let measures: RequirementMeasure.RequirementMeasure list =
                    [ { requirement = key; correlation = 0.1; futureSet = Validation; bankruptShare = 0.0957; bankruptStandardError = 0.0111
                        stressFreeShare = 0.7614; stressFreeStandardError = 0.0161; medianYearsShort = Some 3.25; testFailing = false }
                      { requirement = key; correlation = 0.1; futureSet = Test; bankruptShare = 0.1033; bankruptStandardError = 0.0176
                        stressFreeShare = 0.7433; stressFreeStandardError = 0.0252; medianYearsShort = Some 4.0833; testFailing = true } ]
                do! measures |> RequirementMeasure.persistBatch context
                let! gridRead = runId |> GridPoint.fetchByRunId context
                let! requirementRead = runId |> Requirement.fetchByRunId context
                let! measuresRead = runId |> RequirementMeasure.fetchByRunId context
                let! livesRead = runId |> RetirementLife.fetchByRunId context
                let byAmount (ps: GridPoint.GridPoint list) = ps |> List.sortBy (fun p -> p.amountToday)
                Assert.Equal<GridPoint.GridPoint list>(byAmount gridPoints, byAmount gridRead)
                Assert.Equal<(float<usdToday> option * float<usdToday> option list) list>(
                    [ Some 1_250_000.0<usdToday>, [ Some 1_250_000.0<usdToday>; None ] ],
                    requirementRead |> List.map (fun r -> r.amountToday, r.leastPassingByCorrelation))
                // Which order the measures come back in is not the claim; each set's values are.
                let bySet (ms: RequirementMeasure.RequirementMeasure list) = ms |> List.sortBy (fun m -> string m.futureSet)
                Assert.Equal<RequirementMeasure.RequirementMeasure list>(bySet measures, bySet measuresRead)
                // The Life records hold the one Life and nothing else: no aggregate comes back as a Life.
                Assert.Equal<Guid list>([ life.retirementLifeId ], livesRead |> List.map (fun l -> l.retirementLifeId))
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a Requirement's measure on a Future set where no Life went bankrupt stores no median Years Short and reads back with none`` () =
        inResultsTransaction (fun context ->
            result {
                let runId, scopeId = Guid.NewGuid(), Guid.NewGuid()
                do! persistRunWithLives context runId scopeId []
                let key: RequirementKey =
                    { runId = runId; kind = Main; rulesVersion = "rules-2026-12-01.3"; assumptionSet = "First Example Set"
                      candidate = Month.create 2056 4; search = AvailableSearch }
                let requirement: Requirement.Requirement =
                    { key = key; amountToday = Some 1_250_000.0<usdToday>; leastPassingByCorrelation = [ Some 1_250_000.0<usdToday> ] }
                do! requirement |> Requirement.persist context
                let measure: RequirementMeasure.RequirementMeasure =
                    { requirement = key; correlation = 0.1; futureSet = Test; bankruptShare = 0.0; bankruptStandardError = 0.0
                      stressFreeShare = 0.9; stressFreeStandardError = 0.0095; medianYearsShort = None; testFailing = false }
                do! [ measure ] |> RequirementMeasure.persistBatch context
                let! read = runId |> RequirementMeasure.fetchByRunId context
                Assert.Equal<float option list>([ None ], read |> List.map _.medianYearsShort)
            })

    [<Fact>]
    member _.``REQ-MC-9.2 a Run's counts of unsettled plans read back for each Assumption Set as written`` () =
        inResultsTransaction (fun context ->
            result {
                let runId, scopeId = Guid.NewGuid(), Guid.NewGuid()
                do! persistRunWithLives context runId scopeId []
                let counts: UnsettledPlans.UnsettledPlans list =
                    [ { runId = runId; assumptionSet = "First Example Set"; lives = 27_787L; livesWithUnsettledPlan = 1L
                        plans = 1_108_672L; unsettledPlans = 1L }
                      { runId = runId; assumptionSet = "Second Example Set"; lives = 7_370L; livesWithUnsettledPlan = 0L
                        plans = 3_000_000_000L; unsettledPlans = 0L } ]
                do! counts |> UnsettledPlans.persistBatch context
                let! read = runId |> UnsettledPlans.fetchByRunId context
                Assert.Equal<UnsettledPlans.UnsettledPlans list>(counts, read)
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a stored fully funded Retirement Life reads back fully funded, not as a ratio`` () =
        inResultsTransaction (fun context ->
            result {
                let! read = roundTripLife context (fun l -> { l with lowestFundedRatio = FullyFunded })
                Assert.Equal(FullyFunded, read.lowestFundedRatio)
                Assert.Equal("2069-09", Month.toString read.lowestFundedRatioMonth)
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a Run's replay results read back each with its own start month, outcome, window and Funded Ratio at the window's end`` () =
        inResultsTransaction (fun context ->
            result {
                let runId = Guid.NewGuid()
                do! run runId |> Run.persist context
                let key: RequirementKey =
                    { runId = runId; kind = Main; rulesVersion = "rules-2026-12-01.3"; assumptionSet = "First Example Set"
                      candidate = Month.create 2056 4; search = TotalSearch }
                let replays: ReplayResult.ReplayResult list =
                    [ { requirement = key; amountToday = 1_250_000.0<usdToday>; startMonth = Month.create 1929 9; passed = false
                        bankruptcy = Some { month = Month.create 2081 2; yearsShort = 2.5833 }; windowMonths = 312
                        fundedRatioAtWindowEnd = Ratio 0.6129 }
                      { requirement = key; amountToday = 1_250_000.0<usdToday>; startMonth = Month.create 1966 1; passed = true
                        bankruptcy = None; windowMonths = 420; fundedRatioAtWindowEnd = FullyFunded }
                      { requirement = { key with kind = SpouseIncome; search = AvailableSearch }; amountToday = 1_175_500.5<usdToday>
                        startMonth = Month.create 2000 3; passed = true; bankruptcy = None; windowMonths = 297
                        fundedRatioAtWindowEnd = Ratio 1.0743 } ]
                do! replays |> ReplayResult.persistBatch context
                let! read = runId |> ReplayResult.fetchByRunId context
                let byStart (rs: ReplayResult.ReplayResult list) = rs |> List.sortBy (fun r -> Month.toString r.startMonth)
                Assert.Equal<ReplayResult.ReplayResult list>(byStart replays, byStart read)
            })

    [<Fact>]
    member _.``REQ-MC-13.2 a Run marked completed reads back completed at its completion instant`` () =
        inResultsTransaction (fun context ->
            result {
                let runId = Guid.NewGuid()
                do! run runId |> Run.persist context
                do! runId |> Run.markCompleted context RunCompleted
                let! read = runId |> Run.fetchByRunId context
                // The completion instant is the context's initiation instant, written here as a literal.
                Assert.Equal(Ended(RunCompleted, Instant.FromUtc(2051, 12, 18, 12, 0)), read.status)
            })

    [<Fact>]
    member _.``REQ-MC-13.2 a Run marked failed reads back failed with its failure message and completion instant`` () =
        inResultsTransaction (fun context ->
            result {
                let runId = Guid.NewGuid()
                do! run runId |> Run.persist context
                do! runId |> Run.markCompleted context (RunFailed "the market history file could not be read")
                let! read = runId |> Run.fetchByRunId context
                Assert.Equal(
                    Ended(RunFailed "the market history file could not be read", Instant.FromUtc(2051, 12, 18, 12, 0)),
                    read.status)
            })

    [<Fact>]
    member _.``REQ-MC-13.2 marking complete a Run that is not running is refused, and the Run keeps the ending it had`` () =
        inResultsTransaction (fun context ->
            result {
                let runId, missingId = Guid.NewGuid(), Guid.NewGuid()
                do! run runId |> Run.persist context
                do! runId |> Run.markCompleted context (RunFailed "first ending")
                let caseOf outcome =
                    match outcome with
                    | Ok() -> "Ok"
                    | Error(e: IAppError) -> e.CaseName
                Assert.Equal("ResultsRunNotRunning", runId |> Run.markCompleted context RunCompleted |> caseOf)
                Assert.Equal("ResultsRunNotRunning", missingId |> Run.markCompleted context RunCompleted |> caseOf)
                let! read = runId |> Run.fetchByRunId context
                Assert.Equal(Ended(RunFailed "first ending", Instant.FromUtc(2051, 12, 18, 12, 0)), read.status)
            })

    [<Fact>]
    member _.``REQ-MC-13.2 a Run's alternate rules files read back each with its own version and contents`` () =
        inResultsTransaction (fun context ->
            result {
                let runId = Guid.NewGuid()
                let alternates: Run.AlternateRulesFile list =
                    [ { version = "rules-2027-03-01.1"; contents = """{"version":"rules-2027-03-01.1","note":"first invented"}""" }
                      { version = "rules-2027-06-15.2"; contents = """{"version":"rules-2027-06-15.2","note":"second invented"}""" } ]
                do! { run runId with alternateRules = alternates } |> Run.persist context
                let! read = runId |> Run.fetchByRunId context
                Assert.Equal<(string * string) list>(
                    [ "rules-2027-03-01.1", """{"version":"rules-2027-03-01.1","note":"first invented"}"""
                      "rules-2027-06-15.2", """{"version":"rules-2027-06-15.2","note":"second invented"}""" ],
                    read.alternateRules |> List.map (fun a -> a.version, a.contents))
            })

    [<Fact>]
    member _.``REQ-MC-13.2 a re-run reads back naming the Run it re-ran, and the first Run reads back naming none`` () =
        inResultsTransaction (fun context ->
            result {
                let firstId, rerunId = Guid.NewGuid(), Guid.NewGuid()
                do! run firstId |> Run.persist context
                do! { run rerunId with rerunOf = Some firstId } |> Run.persist context
                let! first = firstId |> Run.fetchByRunId context
                let! rerun = rerunId |> Run.fetchByRunId context
                Assert.Equal(None, first.rerunOf)
                Assert.Equal(Some firstId, rerun.rerunOf)
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a Run's present position results read back each with its own shares and outcomes`` () =
        inResultsTransaction (fun context ->
            result {
                let runId = Guid.NewGuid()
                do! run runId |> Run.persist context
                let positions: PresentPosition.PresentPosition list =
                    [ { runId = runId; assumptionSet = "First Example Set"; correlation = 0.1; futureSet = Validation
                        bankruptShare = 0.0431; stressFreeShare = 0.8127; replaysPassed = true; passed = true }
                      { runId = runId; assumptionSet = "Second Example Set"; correlation = 0.35; futureSet = Test
                        bankruptShare = 0.1189; stressFreeShare = 0.6614; replaysPassed = false; passed = false } ]
                do! positions |> PresentPosition.persistBatch context
                let! read = runId |> PresentPosition.fetchByRunId context
                let bySet (ps: PresentPosition.PresentPosition list) = ps |> List.sortBy (fun p -> p.assumptionSet)
                Assert.Equal<PresentPosition.PresentPosition list>(bySet positions, bySet read)
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a Run's position checks read back each against its own candidate month`` () =
        inResultsTransaction (fun context ->
            result {
                let runId = Guid.NewGuid()
                do! run runId |> Run.persist context
                let checks: PositionCheck.PositionCheck list =
                    [ { runId = runId; candidate = Month.create 2052 1; availableToday = 812_004.5<usdToday>
                        countableToday = 1_402_550.33<usdToday>; meets = false }
                      { runId = runId; candidate = Month.create 2055 7; availableToday = 1_190_870.25<usdToday>
                        countableToday = 1_733_018.75<usdToday>; meets = true } ]
                do! checks |> PositionCheck.persistBatch context
                let! read = runId |> PositionCheck.fetchByRunId context
                let byMonth (cs: PositionCheck.PositionCheck list) = cs |> List.sortBy (fun c -> Month.toString c.candidate)
                Assert.Equal<PositionCheck.PositionCheck list>(byMonth checks, byMonth read)
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a Run's household path reads back each candidate month's share crossed`` () =
        inResultsTransaction (fun context ->
            result {
                let runId = Guid.NewGuid()
                do! run runId |> Run.persist context
                let path: HouseholdPath.HouseholdPath list =
                    [ { runId = runId; candidate = Month.create 2053 1; shareCrossed = 0.1017 }
                      { runId = runId; candidate = Month.create 2054 1; shareCrossed = 0.3383 }
                      { runId = runId; candidate = Month.create 2055 1; shareCrossed = 0.7129 } ]
                do! path |> HouseholdPath.persistBatch context
                let! read = runId |> HouseholdPath.fetchByRunId context
                let byMonth (ps: HouseholdPath.HouseholdPath list) = ps |> List.sortBy (fun p -> Month.toString p.candidate)
                Assert.Equal<HouseholdPath.HouseholdPath list>(byMonth path, byMonth read)
            })

    [<Fact>]
    member _.``REQ-MC-11.1 a Run's projected splits read back each under its own scope and candidate with its amounts and median Life`` () =
        inResultsTransaction (fun context ->
            result {
                let runId = Guid.NewGuid()
                do! run runId |> Run.persist context
                let splits: ProjectedSplit.ProjectedSplit list =
                    [ { runId = runId; kind = Main; rulesVersion = "rules-2026-12-01.3"; assumptionSet = "First Example Set"
                        candidate = Month.create 2056 4; availableToday = 1_250_000.0<usdToday>; lockedToday = 430_000.17<usdToday>
                        medianN = 1013 }
                      { runId = runId; kind = ScheduledSocialSecurity; rulesVersion = "rules-2026-12-01.3"
                        assumptionSet = "Second Example Set"; candidate = Month.create 2057 1
                        availableToday = 1_312_400.66<usdToday>; lockedToday = 455_120.5<usdToday>; medianN = 988 } ]
                do! splits |> ProjectedSplit.persistBatch context
                let! read = runId |> ProjectedSplit.fetchByRunId context
                let bySet (ss: ProjectedSplit.ProjectedSplit list) = ss |> List.sortBy (fun s -> s.assumptionSet)
                Assert.Equal<ProjectedSplit.ProjectedSplit list>(bySet splits, bySet read)
            })


    [<Fact>]
    member _.``REQ-MC-12.14 a stored Run's grid points read back each Life's bankruptcy and Stress-free outcome, Life by Life, as written`` () =
        // Two grid points of 11 and 19 Lives (neither a whole number of bytes), each Life's two outcomes invented and
        // different at the two points; read back, every Life's outcome is as written and no point's outcomes are the
        // other's. MC_PERTURB=1 flips Life 1's written bankruptcy outcome in the expectation, MC_PERTURB=2 Life 19's
        // Stress-free outcome, so each comparison is seen to fail (f4-seen-to-fail.md).
        let perturb =
            match Environment.GetEnvironmentVariable "MC_PERTURB" with
            | null
            | "" -> 0
            | text -> int text
        let outcomes (lives: int) (every: int) (offset: int) = Array.init lives (fun k -> (k + offset) % every = 0)
        inResultsTransaction (fun context ->
            result {
                let runId, scopeId = Guid.NewGuid(), Guid.NewGuid()
                do! persistRunWithLives context runId scopeId [ retirementLife runId scopeId ]
                let point (amount: float) (bankrupt: bool[]) (stressFree: bool[]) : GridPoint.GridPoint =
                    { scopeId = scopeId; candidate = Month.create 2056 4; search = AvailableSearch; amountToday = amount * 1.0<usdToday>
                      passed = false; decidedBy = ByCounts; livesEvaluated = bankrupt.Length
                      bankruptCount = bankrupt |> Array.filter id |> Array.length
                      stressFreeCount = stressFree |> Array.filter id |> Array.length
                      bankruptLives = Some(LifeBits.ofArray bankrupt); stressFreeLives = Some(LifeBits.ofArray stressFree) }
                let written =
                    [ 1_200_000.0, outcomes 11 3 0, outcomes 11 2 1
                      1_250_000.0, outcomes 19 4 1, outcomes 19 3 2 ]
                do! written |> List.map (fun (a, b, f) -> point a b f) |> GridPoint.persistBatch context
                let! read = runId |> GridPoint.fetchByRunId context
                written
                |> List.iter (fun (amount, bankrupt, stressFree) ->
                    let back = read |> List.find (fun g -> float g.amountToday = amount)
                    let lifeByLife (bits: LifeBits.LifeBits option) = [ for n in 1 .. back.livesEvaluated -> LifeBits.get bits.Value n ]
                    let expectedBankrupt = bankrupt |> Array.mapi (fun k x -> if perturb = 1 && k = 0 then not x else x) |> List.ofArray
                    let expectedStressFree =
                        stressFree |> Array.mapi (fun k x -> if perturb = 2 && k = 18 then not x else x) |> List.ofArray
                    Assert.Equal<bool list>(expectedBankrupt, lifeByLife back.bankruptLives)
                    Assert.Equal<bool list>(expectedStressFree, lifeByLife back.stressFreeLives))
            })

// Carried from slice 12 (s12-carried.md), written in slice 14: a Run made through the CLI (form 5) against the shared
// SonOfLeo fixture, then SonOfLeo's data for its as-of date changed, then the Run explained (its report). The harness is
// MonteCarloCli.fs's. The Run, the entry and the directory are deleted in the finally.
[<Collection("SharedTestData")>]
type ResultsStoreExplainTests(fixture: TestDataFixture) =

    [<Fact>]
    member _.``REQ-MC-2.2 a Run explained after SonOfLeo's data for its as-of date has changed shows the Start State it stored, not the changed read`` () =
        let asOf = fixture.Data.positions.d3.PlusDays 5
        let directory = MonteCarloCli.Harness.freshDirectory ()
        let mutable runId = None
        let mutable entry = None
        try
            let _, startState = MonteCarloCli.Harness.readStartStateOn asOf
            let path = IO.Path.Combine(directory, "household.json")
            IO.File.WriteAllText(path, MonteCarloCli.Harness.householdJsonFor startState)
            let made =
                MonteCarloCli.Harness.cli
                    [ "run"; "--household"; path; "--as-of"; MonteCarloCli.Harness.asOfText asOf; "--report-dir"; directory; "--threads"; "4" ]
            runId <- Some(MonteCarloCli.Harness.runIdIn made)
            // The household cash the Run stored: every ledger cash account of its stored Start State (the configuration
            // counts them all as household cash and settles no liability from it).
            let storedRun = (MonteCarloCli.Harness.stored runId.Value).run
            let _, storedState = MonteCarloCli.Harness.storedStartState storedRun
            let storedCash = storedState |> StartState.cashAccounts |> List.sumBy (fun b -> float b.balance)
            // SonOfLeo's data for the as-of date changes: $9,000 more in F-1275, dated the day before.
            entry <- Some(MonteCarloCli.Harness.postCashEntry asOf 9000.00M)
            let _, changed = MonteCarloCli.Harness.readStartStateOn asOf
            let changedCash = changed |> StartState.cashAccounts |> List.sumBy (fun b -> float b.balance)
            Assert.Equal(storedCash + 9000.0, changedCash, 6)
            let reportDirectory = IO.Path.Combine(directory, "explained")
            IO.Directory.CreateDirectory reportDirectory |> ignore
            let explained = MonteCarloCli.Harness.cli [ "report"; string runId.Value; "--report-dir"; reportDirectory ]
            Assert.True((explained.exitCode = 0), $"report failed: {explained.stderr}")
            let html = IO.Directory.GetFiles(reportDirectory, "*.html") |> Array.exactlyOne |> IO.File.ReadAllText
            let text =
                Text.RegularExpressions.Regex.Replace(
                    Net.WebUtility.HtmlDecode(Text.RegularExpressions.Regex.Replace(html, "<[^>]+>", " ")), @"\s+", " ")
            let dollars (amount: float) =
                "$" + Math.Round(amount, MidpointRounding.AwayFromZero).ToString("#,0", Globalization.CultureInfo.InvariantCulture)
            let cashRow (amount: float) = $"Household cash less the debts settled from it at the start {dollars amount}"
            Assert.Contains(cashRow storedCash, text)
            Assert.DoesNotContain(cashRow changedCash, text)
        finally
            runId |> Option.iter MonteCarloCli.Harness.deleteRun
            MonteCarloCli.Harness.deleteEntry entry
            MonteCarloCli.Harness.deleteDirectory directory

module Tests.Isolated.MonteCarlo.Report

open System
open System.Globalization
open System.Net
open System.Security.Cryptography
open System.Text
open System.Text.Json.Nodes
open System.Text.RegularExpressions
open NodaTime
open Xunit
open App.Utility.IAppError
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.ModelVersion
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Ui.InterfaceBridge.BoundaryConverters
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloResultsConverters
open Ui.InterfaceBridge.ReportWriters

module Exemplar = Tests.Helpers.MonteCarloExemplar
module Stubs = Tests.Isolated.MonteCarlo.FiTestStubs
module StoredUnsettledPlans = Business.FinancialServices.MonteCarloResults.UnsettledPlans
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
type private Check = Tests.Isolated.MonteCarlo.FiTestStubs.Check
module StoredHouseholdPath = Business.FinancialServices.MonteCarloResults.HouseholdPath
module StoredRun = Business.FinancialServices.MonteCarloResults.StoredRun

// The report (spec section 14). Each report test builds an invented stored Run (every figure made up, the household
// the exemplar's), hands it to MonteCarloReportWriter.write, parses the HTML that comes back and asserts on the figures
// it shows where it shows them. No expected value is taken from the writer: each is the invented input itself, or
// worked by hand in the comment beside it. The chart's Lives (REQ-MC-14.5: which Retirement Lives) are chosen by the
// financial independence test, not the report, so those names are reached through FiTest.run with stand-in Lives.

// =============================================================================
// Reading the HTML
// =============================================================================

let private textOf (html: string) : string =
    let stripped = Regex.Replace(html, "<[^>]*>", " ")
    let decoded = WebUtility.HtmlDecode(stripped).Replace('\u00a0', ' ')
    Regex.Replace(decoded, @"\s+", " ").Trim()

let private sectionOf (id: string) (html: string) : string =
    let m = Regex.Match(html, $"<section class=\"mc\" id=\"{id}\">(.*?)</section>", RegexOptions.Singleline)
    if m.Success then m.Groups.[1].Value else failwith $"the report has no section {id}"

type private Table = { headers: string list; rows: string list list }

let private tablesOf (html: string) : Table list =
    Regex.Matches(html, "<table[^>]*>(.*?)</table>", RegexOptions.Singleline)
    |> Seq.map (fun t ->
        let rows =
            Regex.Matches(t.Groups.[1].Value, "<tr>(.*?)</tr>", RegexOptions.Singleline)
            |> Seq.map (fun r ->
                Regex.Matches(r.Groups.[1].Value, "<t[dh][^>]*>(.*?)</t[dh]>", RegexOptions.Singleline)
                |> Seq.map (fun c -> textOf c.Groups.[1].Value)
                |> Seq.toList)
            |> Seq.toList
        { headers = List.head rows; rows = List.tail rows })
    |> Seq.toList

let private tableWithHeader (header: string) (html: string) : Table =
    tablesOf html
    |> List.tryFind (fun t -> t.headers |> List.contains header)
    |> Option.defaultWith (fun () -> failwith $"no table with a column {header}")

/// The HTML after each heading of the given tag, up to the next one, by the heading's text.
let private chunksBy (tag: string) (html: string) : (string * string) list =
    let matches = Regex.Matches(html, $"<{tag}>(.*?)</{tag}>", RegexOptions.Singleline) |> Seq.toList
    matches
    |> List.mapi (fun i m ->
        let start = m.Index + m.Length
        let stop = if i + 1 < matches.Length then matches.[i + 1].Index else html.Length
        textOf m.Groups.[1].Value, html.Substring(start, stop - start))

let private chunk (tag: string) (heading: string) (html: string) : string =
    chunksBy tag html
    |> List.tryFind (fun (h, _) -> h = heading || h.StartsWith(heading + " ("))
    |> Option.map snd
    |> Option.defaultWith (fun () -> failwith $"no <{tag}> heading {heading}")

let private bulletsOf (html: string) : string list =
    Regex.Matches(html, "<li>(.*?)</li>", RegexOptions.Singleline) |> Seq.map (fun m -> textOf m.Groups.[1].Value) |> Seq.toList

let private paragraphsOf (html: string) : string list =
    Regex.Matches(html, "<p[^>]*>(.*?)</p>", RegexOptions.Singleline) |> Seq.map (fun m -> textOf m.Groups.[1].Value) |> Seq.toList

let private monthPattern = @"(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec) \d{4}"

let private monthsIn (text: string) : string list = Regex.Matches(text, monthPattern) |> Seq.map _.Value |> Seq.toList

/// A candidate's cell reads "Jul 2030 (age 55y 0m)": its month.
let private monthCell (cell: string) : string = cell.Split(" (age").[0].Trim()

let private rowFor (month: string) (table: Table) : string list =
    table.rows |> List.tryFind (fun r -> monthCell r.Head = month) |> Option.defaultWith (fun () -> failwith $"no row for {month}")

// =============================================================================
// The invented stored Run
// =============================================================================

let private orFail (r: Result<'T, IAppError>) : 'T = r |> Result.defaultWith (fun e -> failwith (e.ToMessage()))

let private runId = Guid.Parse "13131313-0000-4000-8000-000000000013"
let private mo (year: int) (month: int) = Month.create year month
// The exemplar's primary Person turns 55 on 14 June 2030: candidates from July 2030.
let private c1 = mo 2030 7
let private c2 = mo 2030 8
let private c3 = mo 2030 9
let private c4 = mo 2030 10
let private rules = "2027.1"
let private deciding = "Vanguard"
let private jpm = "J.P. Morgan"
let private setNames = [ "Vanguard"; "J.P. Morgan"; "BlackRock"; "Historical" ]
let private corr1 = -0.3
let private corr2 = 0.3
let private usd (amount: float) : float<usdToday> = amount * 1.0<usdToday>

let private guidOf (text: string) = Guid(MD5.HashData(Encoding.UTF8.GetBytes text))

let private scopeIdOf (kind: ScopeKind) (rulesVersion: string) (set: string) (correlation: float) : Guid =
    guidOf $"{kind}|{rulesVersion}|{set}|{correlation}"

let private scopeOf (kind: ScopeKind) (rulesVersion: string) (set: string) (ordinal: int) (correlation: float) : StoredScope.RunScope =
    { scopeId = scopeIdOf kind rulesVersion set correlation
      runId = runId
      kind = kind
      rulesVersion = rulesVersion
      assumptionSet = set
      correlation = correlation
      correlationOrdinal = ordinal }

let private mainScopes =
    [ for set in setNames do
          scopeOf Main rules set 0 corr1
          scopeOf Main rules set 1 corr2 ]

let private keyOf (kind: ScopeKind) (rulesVersion: string) (set: string) (candidate: Month.Month) (search: SearchKind) : RequirementKey =
    { runId = runId
      kind = kind
      rulesVersion = rulesVersion
      assumptionSet = set
      candidate = candidate
      search = search }

let private mainKey (set: string) (candidate: Month.Month) (search: SearchKind) = keyOf Main rules set candidate search

let private requirementOf (key: RequirementKey) (amount: float option) : StoredRequirement.Requirement =
    { key = key
      amountToday = amount |> Option.map usd
      leastPassingByCorrelation =
        match amount with
        | Some a -> [ Some(usd a); Some(usd (a - 25000.0)) ]
        | None -> [ Some(usd 4000000.0); None ] }

/// A candidate's two Requirements under one scope: None is unreachable.
let private pairOf (kind: ScopeKind) (rulesVersion: string) (set: string) (candidate: Month.Month) (available: float option) (total: float option) =
    [ requirementOf (keyOf kind rulesVersion set candidate AvailableSearch) available
      requirementOf (keyOf kind rulesVersion set candidate TotalSearch) total ]

// Invented Requirements (Available, Total) by set and candidate.
let private amounts =
    [ "Vanguard", [ c1, (900000.0, 1400000.0); c2, (850000.0, 1350000.0); c3, (800000.0, 1300000.0) ]
      "J.P. Morgan", [ c1, (700000.0, 1100000.0); c2, (675000.0, 1075000.0); c3, (650000.0, 1050000.0) ]
      "BlackRock", [ c1, (950000.0, 1500000.0); c2, (925000.0, 1475000.0); c3, (900000.0, 1450000.0) ]
      "Historical", [ c1, (600000.0, 1000000.0); c2, (575000.0, 975000.0); c3, (550000.0, 950000.0) ] ]

let private baseRequirements =
    amounts
    |> List.collect (fun (set, byCandidate) ->
        byCandidate |> List.collect (fun (c, (a, t)) -> pairOf Main rules set c (Some a) (Some t)))

/// Replaces a set's Requirements at a candidate.
let private withPair (set: string) (candidate: Month.Month) (available: float option) (total: float option) (requirements: StoredRequirement.Requirement list) =
    (requirements |> List.filter (fun r -> not (r.key.assumptionSet = set && r.key.kind = Main && r.key.candidate = candidate)))
    @ pairOf Main rules set candidate available total

let private standardError (p: float) = sqrt (p * (1.0 - p) / 1000.0)

let private measureOf
    (key: RequirementKey)
    (correlation: float)
    (futureSet: FutureSetId)
    (bankrupt: float)
    (stressFree: float)
    (yearsShort: float)
    : StoredMeasure.RequirementMeasure =
    { requirement = key
      correlation = correlation
      futureSet = futureSet
      bankruptShare = bankrupt
      bankruptStandardError = standardError bankrupt
      stressFreeShare = stressFree
      stressFreeStandardError = standardError stressFree
      // As the Run stores it: no median when no Life went bankrupt.
      medianYearsShort = (if bankrupt = 0.0 then None else Some yearsShort)
      testFailing = false }

let private header () : StoredRunHeader.Run =
    { runId = runId
      startedAt = Instant.FromUtc(2026, 12, 16, 8, 0)
      status = Ended(RunCompleted, Instant.FromUtc(2026, 12, 16, 9, 0))
      asOfDate = Exemplar.asOf
      startState = "{}"
      householdConfig = Exemplar.json ()
      rulesDataVersion = rules
      rulesData = "{}"
      alternateRules = []
      assumptionSets = "{}"
      marketHistoryVersion = "invented"
      marketHistorySha256 = "0"
      marketHistoryCsv = ""
      futureSets = [ { futureSet = Validation; lives = 1000 }; { futureSet = Test; lives = 1000 } ]
      policy = { policy = { name = "baseline"; version = 1 }; parameters = [] }
      codeVersion = "test"
      modelVersion = { major = 1; minor = 0 }
      rerunOf = None
      inputsSha256 = None }

let private storedRun () : StoredRun.StoredRun =
    { run = header ()
      scopes = mainScopes
      projectionLives = []
      projectedSplits = []
      requirements = baseRequirements
      requirementMeasures = []
      replayResults = []
      retirementLives = []
      presentPositions = []
      positionChecks = []
      householdPath = []
      unsettledPlans = [] }

let private exemplarHousehold = lazy (Exemplar.householdConfig () |> orFail)

let private rulesData = lazy (MonteCarloDataConverters.embeddedRulesData () |> orFail)

let private exemplarSets =
    lazy
        (let all = MonteCarloDataConverters.embeddedAssumptionSets () |> orFail
         setNames |> List.map (fun name -> AssumptionSet.tryFind name all |> Option.get))

let private projectionSettings =
    lazy (RulesProjection.settings rulesData.Value (Some 0.002) None None |> Result.defaultWith (fun e -> failwith $"{e}"))

let private reportOf (stored: StoredRun.StoredRun) : MonteCarloReport =
    { stored = stored
      household = exemplarHousehold.Value
      rulesData = rulesData.Value
      alternateRules = []
      assumptionSets = exemplarSets.Value
      projectionSettings = projectionSettings.Value
      failingAbovePassing = []
      wrongWaySteps = []
      perLifeOutcomes = true }

let private write (stored: StoredRun.StoredRun) : string = stored |> reportOf |> MonteCarloReportWriter.write

// ----- the requirements section -----

let private groupHtml (label: string) (html: string) = html |> sectionOf "requirements" |> chunk "h3" label

/// A set's summary table: (month, Available Requirement, Total Requirement) by candidate.
let private requirementCells (label: string) (html: string) : (string * string * string) list =
    let t = groupHtml label html |> tableWithHeader "Projected: available"
    t.rows |> List.map (fun r -> monthCell r.[0], r.[1], r.[2])

/// A candidate's measurement rows under a set: Requirement, amount, correlation, Future set, bankrupt, Stress-free,
/// median Years Short.
let private measurementRows (label: string) (month: string) (html: string) : string list list =
    let candidateHtml = groupHtml label html |> chunk "h4" month
    let t = candidateHtml |> tableWithHeader "Correlation"
    t.rows |> List.map (List.truncate 7)

let private candidateBullets (label: string) (month: string) (html: string) : string list =
    groupHtml label html |> chunk "h4" month |> bulletsOf

// =============================================================================
// REQ-MC-14.1 — each candidate under each Assumption Set
// =============================================================================

[<Fact>]
let ``REQ-MC-14.1 the reported Available and Total Requirement of each candidate under the deciding set are the Requirements the search found for that candidate, in today's dollars`` () =
    // The stored Requirements (today's dollars) of the deciding set, Vanguard.
    let html = storedRun () |> write
    let expected =
        [ "Jul 2030", "$900,000", "$1,400,000"
          "Aug 2030", "$850,000", "$1,350,000"
          "Sep 2030", "$800,000", "$1,300,000" ]
    Assert.Equal<(string * string * string) list>(expected, requirementCells "Vanguard (deciding)" html)

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.11 each other Assumption Set's reported Requirements are that set's own, not the deciding set's repeated under its label`` () =
    let html = storedRun () |> write
    let expected =
        [ "J.P. Morgan", [ "Jul 2030", "$700,000", "$1,100,000"; "Aug 2030", "$675,000", "$1,075,000"; "Sep 2030", "$650,000", "$1,050,000" ]
          "BlackRock", [ "Jul 2030", "$950,000", "$1,500,000"; "Aug 2030", "$925,000", "$1,475,000"; "Sep 2030", "$900,000", "$1,450,000" ]
          "Historical", [ "Jul 2030", "$600,000", "$1,000,000"; "Aug 2030", "$575,000", "$975,000"; "Sep 2030", "$550,000", "$950,000" ] ]
    let actual = expected |> List.map (fun (set, _) -> set, requirementCells set html)
    Assert.Equal<(string * (string * string * string) list) list>(expected, actual)

[<Fact>]
let ``REQ-MC-14.1 a candidate unreachable under an Assumption Set is reported as unreachable under that set, with no Requirement amount`` () =
    // Historical: August 2030 unreachable in both searches.
    let stored = { storedRun () with requirements = baseRequirements |> withPair "Historical" c2 None None }
    let html = stored |> write
    let summary = requirementCells "Historical" html |> List.find (fun (m, _, _) -> m = "Aug 2030")
    // Each unreachable Requirement names the ceiling it is unreachable at (F4-2): the exemplar's, $5,000,000, both
    // searches' (no Available ceiling configured).
    Assert.Equal(("Aug 2030", "unreachable at $5,000,000", "unreachable at $5,000,000"), summary)
    // The measurements at August 2030: each Requirement's amount cell says unreachable, none gives a dollar amount.
    let amountCells = measurementRows "Historical" "Aug 2030" html |> List.map (fun r -> r.[0], r.[1])
    Assert.Equal<(string * string) list>([ "Available", "unreachable"; "Total", "unreachable" ], amountCells)

[<Fact>]
let ``REQ-MC-14.1 a candidate unreachable under one Assumption Set keeps its Requirement under another set under which it is reachable`` () =
    // August 2030 unreachable under Historical only; J.P. Morgan's stays 675,000 / 1,075,000.
    let stored = { storedRun () with requirements = baseRequirements |> withPair "Historical" c2 None None }
    let html = stored |> write
    let summary = requirementCells jpm html |> List.find (fun (m, _, _) -> m = "Aug 2030")
    Assert.Equal(("Aug 2030", "$675,000", "$1,075,000"), summary)

let private splitOf (set: string) (candidate: Month.Month) (available: float) (locked: float) : StoredSplit.ProjectedSplit =
    { runId = runId
      kind = Main
      rulesVersion = rules
      assumptionSet = set
      candidate = candidate
      availableToday = usd available
      lockedToday = usd locked
      medianN = 500 }

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.3 the reported Projected Split's available and locked funds under each Assumption Set are that set's own, in today's dollars, not another set's`` () =
    let splits =
        [ splitOf "Vanguard" c1 600000.0 800000.0
          splitOf "J.P. Morgan" c1 610000.0 820000.0
          splitOf "BlackRock" c1 590000.0 790000.0
          splitOf "Historical" c1 640000.0 870000.0 ]
    let html = { storedRun () with projectedSplits = splits } |> write
    let splitCells (label: string) =
        let r = groupHtml label html |> tableWithHeader "Projected: available" |> rowFor "Jul 2030"
        r.[3], r.[4]
    let actual = [ "Vanguard (deciding)"; "J.P. Morgan"; "BlackRock"; "Historical" ] |> List.map splitCells
    let expected = [ "$600,000", "$800,000"; "$610,000", "$820,000"; "$590,000", "$790,000"; "$640,000", "$870,000" ]
    Assert.Equal<(string * string) list>(expected, actual)

// The deciding set's measurements at July 2030 (validation, then test), and J.P. Morgan's, each figure distinct.
let private measuresAtJuly =
    let v = mainKey deciding c1
    let j = mainKey jpm c1
    [ measureOf (v AvailableSearch) corr1 Validation 0.08 0.80 4.5
      measureOf (v AvailableSearch) corr1 Test 0.11 0.74 5.5
      measureOf (v AvailableSearch) corr2 Validation 0.09 0.78 3.0
      measureOf (v AvailableSearch) corr2 Test 0.12 0.76 6.0
      measureOf (v TotalSearch) corr1 Validation 0.07 0.82 2.5
      measureOf (v TotalSearch) corr1 Test 0.05 0.85 7.0
      measureOf (v TotalSearch) corr2 Validation 0.10 0.76 1.5
      measureOf (v TotalSearch) corr2 Test 0.04 0.88 8.0
      measureOf (j AvailableSearch) corr1 Validation 0.06 0.90 9.5
      measureOf (j AvailableSearch) corr1 Test 0.05 0.80 10.5
      measureOf (j AvailableSearch) corr2 Validation 0.10 0.75 11.5
      measureOf (j AvailableSearch) corr2 Test 0.20 0.50 12.5
      measureOf (j TotalSearch) corr1 Validation 0.04 0.88 13.5
      measureOf (j TotalSearch) corr1 Test 0.08 0.82 14.5
      measureOf (j TotalSearch) corr2 Validation 0.09 0.78 15.5
      measureOf (j TotalSearch) corr2 Test 0.07 0.85 16.5 ]

let private shareOnly (cell: string) = cell.Split(" ±").[0]

/// (Requirement, correlation, Future set) → the chosen cell, from a candidate's measurement rows.
let private measured (pick: string list -> string) (rows: string list list) =
    rows |> List.map (fun r -> (r.[0], r.[2], r.[3]), pick r)

[<Fact>]
let ``REQ-MC-14.1 the reported bankruptcy share at a candidate's Available Requirement under each correlation value is the share of that set's Retirement Lives at that Requirement and correlation that go bankrupt`` () =
    let html = { storedRun () with requirementMeasures = measuresAtJuly } |> write
    let actual =
        measurementRows "Vanguard (deciding)" "Jul 2030" html
        |> measured (fun r -> shareOnly r.[4])
        |> List.filter (fun ((search, _, futureSet), _) -> search = "Available" && futureSet = "validation")
    Assert.Equal<((string * string * string) * string) list>(
        [ ("Available", "−0.3", "validation"), "8.0%"; ("Available", "+0.3", "validation"), "9.0%" ],
        actual)

[<Fact>]
let ``REQ-MC-14.1 the reported bankruptcy share at a candidate's Total Requirement under each correlation value is the share of that set's Retirement Lives at that Requirement and correlation that go bankrupt`` () =
    let html = { storedRun () with requirementMeasures = measuresAtJuly } |> write
    let actual =
        measurementRows "Vanguard (deciding)" "Jul 2030" html
        |> measured (fun r -> shareOnly r.[4])
        |> List.filter (fun ((search, _, futureSet), _) -> search = "Total" && futureSet = "validation")
    Assert.Equal<((string * string * string) * string) list>(
        [ ("Total", "−0.3", "validation"), "7.0%"; ("Total", "+0.3", "validation"), "10.0%" ],
        actual)

[<Fact>]
let ``REQ-MC-14.1 each reported bankruptcy share carries its standard error, the square root of p times one minus p over N`` () =
    // N = 1,000. √(0.08 × 0.92 / 1000) = 0.00858 → ± 0.9 points; √(0.11 × 0.89 / 1000) = 0.00989 → ± 1.0;
    // √(0.07 × 0.93 / 1000) = 0.00807 → ± 0.8; √(0.04 × 0.96 / 1000) = 0.00620 → ± 0.6.
    let html = { storedRun () with requirementMeasures = measuresAtJuly } |> write
    let rows = measurementRows "Vanguard (deciding)" "Jul 2030" html |> measured (fun r -> r.[4]) |> Map.ofList
    let actual =
        [ rows.[("Available", "−0.3", "validation")]
          rows.[("Available", "−0.3", "test")]
          rows.[("Total", "−0.3", "validation")]
          rows.[("Total", "+0.3", "test")] ]
    Assert.Equal<string list>([ "8.0% ± 0.9"; "11.0% ± 1.0"; "7.0% ± 0.8"; "4.0% ± 0.6" ], actual)

[<Fact>]
let ``REQ-MC-14.1 the reported Stress-free share at a candidate's Available Requirement under each correlation value is the share of that set's Retirement Lives at that Requirement and correlation that are Stress-free`` () =
    let html = { storedRun () with requirementMeasures = measuresAtJuly } |> write
    let actual =
        measurementRows "Vanguard (deciding)" "Jul 2030" html
        |> measured (fun r -> shareOnly r.[5])
        |> List.filter (fun ((search, _, futureSet), _) -> search = "Available" && futureSet = "validation")
    Assert.Equal<((string * string * string) * string) list>(
        [ ("Available", "−0.3", "validation"), "80.0%"; ("Available", "+0.3", "validation"), "78.0%" ],
        actual)

[<Fact>]
let ``REQ-MC-14.1 the reported Stress-free share at a candidate's Total Requirement under each correlation value is the share of that set's Retirement Lives at that Requirement and correlation that are Stress-free`` () =
    let html = { storedRun () with requirementMeasures = measuresAtJuly } |> write
    let actual =
        measurementRows "Vanguard (deciding)" "Jul 2030" html
        |> measured (fun r -> shareOnly r.[5])
        |> List.filter (fun ((search, _, futureSet), _) -> search = "Total" && futureSet = "validation")
    Assert.Equal<((string * string * string) * string) list>(
        [ ("Total", "−0.3", "validation"), "82.0%"; ("Total", "+0.3", "validation"), "76.0%" ],
        actual)

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.6 each reported Stress-free share carries its standard error, the square root of p times one minus p over N`` () =
    // N = 1,000. √(0.80 × 0.20 / 1000) = 0.01265 → ± 1.3 points; √(0.74 × 0.26 / 1000) = 0.01387 → ± 1.4;
    // √(0.82 × 0.18 / 1000) = 0.01215 → ± 1.2; √(0.88 × 0.12 / 1000) = 0.01028 → ± 1.0.
    let html = { storedRun () with requirementMeasures = measuresAtJuly } |> write
    let rows = measurementRows "Vanguard (deciding)" "Jul 2030" html |> measured (fun r -> r.[5]) |> Map.ofList
    let actual =
        [ rows.[("Available", "−0.3", "validation")]
          rows.[("Available", "−0.3", "test")]
          rows.[("Total", "−0.3", "validation")]
          rows.[("Total", "+0.3", "test")] ]
    Assert.Equal<string list>([ "80.0% ± 1.3"; "74.0% ± 1.4"; "82.0% ± 1.2"; "88.0% ± 1.0" ], actual)

[<Fact>]
let ``REQ-MC-14.1 when no Life at a Requirement is bankrupt the median Years Short is reported as none, not zero`` () =
    // At the Available Requirement under −0.3 on validation no Life is bankrupt (share 0, median stored as 0); the row
    // beside it has a bankrupt share and a median of 4.5 years.
    let v = mainKey deciding c1
    let measures =
        [ measureOf (v AvailableSearch) corr1 Validation 0.0 0.95 0.0
          measureOf (v AvailableSearch) corr1 Test 0.11 0.74 4.5 ]
    let html = { storedRun () with requirementMeasures = measures } |> write
    let rows = measurementRows "Vanguard (deciding)" "Jul 2030" html |> measured (fun r -> r.[6]) |> Map.ofList
    Assert.Equal<string list>(
        [ "none"; "4.5 yrs" ],
        [ rows.[("Available", "−0.3", "validation")]; rows.[("Available", "−0.3", "test")] ])

let private replayOf (key: RequirementKey) (amount: float) (start: Month.Month) (passed: bool) (bankruptcy: Bankruptcy option) (ratio: StoredFundedRatio) : StoredReplay.ReplayResult =
    { requirement = key
      amountToday = usd amount
      startMonth = start
      passed = passed
      bankruptcy = bankruptcy
      windowMonths = 360
      fundedRatioAtWindowEnd = ratio }

// July 2030 under the deciding set: at the Available Requirement (900,000) 1966 passes and 1973 runs out; at the Total
// Requirement (1,400,000) both pass. A replay at 875,000 (a scan's, not the Requirement's) is stored beside them.
let private replaysAtJuly =
    let v = mainKey deciding c1
    [ replayOf (v AvailableSearch) 900000.0 (mo 1966 1) true None (Ratio 1.2)
      replayOf (v AvailableSearch) 900000.0 (mo 1973 1) false (Some { month = mo 2041 3; yearsShort = 12.5 }) (Ratio 0.0)
      replayOf (v AvailableSearch) 875000.0 (mo 1966 1) false (Some { month = mo 2039 1; yearsShort = 14.0 }) (Ratio 0.0)
      replayOf (v TotalSearch) 1400000.0 (mo 1966 1) true None FullyFunded
      replayOf (v TotalSearch) 1400000.0 (mo 1973 1) true None (Ratio 1.05) ]

/// The (✓ or ✗, start month) of each replay listed in a bullet.
let private replaysListed (bullet: string) : (string * string) list =
    Regex.Matches(bullet, $"([✓✗]) ({monthPattern})") |> Seq.map (fun m -> m.Groups.[1].Value, m.Groups.[2].Value) |> Seq.toList

let private replayBullet (requirementName: string) (bullets: string list) =
    bullets |> List.tryFind (fun b -> b.StartsWith $"Historical replays at the {requirementName} Requirement") |> Option.map replaysListed

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.7 at each Requirement and correlation value the report gives every replay start month whose history covers the candidate's window, each with that replay's own pass or fail`` () =
    let html = { storedRun () with replayResults = replaysAtJuly } |> write
    let bullets = candidateBullets "Vanguard (deciding)" "Jul 2030" html
    Assert.Equal(Some [ "✓", "Jan 1966"; "✗", "Jan 1973" ], replayBullet "Available" bullets)
    Assert.Equal(Some [ "✓", "Jan 1966"; "✓", "Jan 1973" ], replayBullet "Total" bullets)

[<Fact>]
let ``REQ-MC-14.1 a replay start month whose history does not cover the candidate's window has no replay result reported at that candidate`` () =
    // The exemplar configures 1966-01, 1973-01 and 2000-01. A 30-year window from July 2030 needs history from 2000-01
    // to 2030-06, which the market history does not hold, so the Run stored no 2000 replay; none is reported.
    let html = { storedRun () with replayResults = replaysAtJuly } |> write
    let listed =
        candidateBullets "Vanguard (deciding)" "Jul 2030" html
        |> List.filter (fun b -> b.StartsWith "Historical replays")
        |> List.collect replaysListed
        |> List.map snd
        |> List.distinct
    Assert.Equal<string list>([ "Jan 1966"; "Jan 1973" ], listed)

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.6 at each Requirement and correlation value the validation-set and test-set shares are each computed from that Future set's Lives alone, not one set's figure printed under both labels`` () =
    let html = { storedRun () with requirementMeasures = measuresAtJuly } |> write
    let actual =
        measurementRows "Vanguard (deciding)" "Jul 2030" html
        |> List.map (fun r -> r.[0], r.[2], r.[3], shareOnly r.[4], shareOnly r.[5])
    let expected =
        [ "Available", "−0.3", "validation", "8.0%", "80.0%"
          "Available", "−0.3", "test", "11.0%", "74.0%"
          "Available", "+0.3", "validation", "9.0%", "78.0%"
          "Available", "+0.3", "test", "12.0%", "76.0%"
          "Total", "−0.3", "validation", "7.0%", "82.0%"
          "Total", "−0.3", "test", "5.0%", "85.0%"
          "Total", "+0.3", "validation", "10.0%", "76.0%"
          "Total", "+0.3", "test", "4.0%", "88.0%" ]
    Assert.Equal<(string * string * string * string * string) list>(expected, actual)

[<Fact>]
let ``REQ-MC-14.1 an unreachable candidate has no shares, Years Short or replay results reported`` () =
    // August 2030 unreachable under the deciding set; measurements and replays keyed to its Requirements are stored all
    // the same. None of them may be shown.
    let v = mainKey deciding c2
    let stored =
        { storedRun () with
            requirements = baseRequirements |> withPair deciding c2 None None
            requirementMeasures = [ measureOf (v AvailableSearch) corr1 Validation 0.3 0.4 6.0; measureOf (v TotalSearch) corr2 Test 0.3 0.4 6.0 ]
            replayResults = [ replayOf (v AvailableSearch) 850000.0 (mo 1966 1) true None (Ratio 1.2) ] }
    let html = stored |> write
    let rows = measurementRows "Vanguard (deciding)" "Aug 2030" html
    let cellsWithShares = rows |> List.collect id |> List.filter (fun c -> c.Contains "%" || c.Contains "yrs")
    Assert.Equal<string list>([], cellsWithShares)
    Assert.Equal<string list>([], candidateBullets "Vanguard (deciding)" "Aug 2030" html |> List.filter (fun b -> b.StartsWith "Historical replays"))

[<Fact>]
let ``REQ-MC-14.1 under every Assumption Set in the Run, not only the deciding set, the report gives at each Requirement and correlation value that set's own bankruptcy share with standard error, Stress-free share, median Years Short, replay results and validation and test figures`` () =
    // J.P. Morgan at July 2030. Standard errors (N = 1,000), in points: 0.06 → 0.75; 0.90 → 0.95; 0.05 → 0.69;
    // 0.80 → 1.26; 0.10 → 0.95; 0.75 → 1.37; 0.20 → 1.26; 0.50 → 1.58; 0.04 → 0.62; 0.88 → 1.03; 0.08 → 0.86;
    // 0.82 → 1.21; 0.09 → 0.90; 0.78 → 1.31; 0.07 → 0.81; 0.85 → 1.13.
    let j = mainKey jpm c1
    let replays =
        [ replayOf (j AvailableSearch) 700000.0 (mo 1966 1) false (Some { month = mo 2040 6; yearsShort = 20.0 }) (Ratio 0.0)
          replayOf (j TotalSearch) 1100000.0 (mo 1973 1) true None (Ratio 1.4) ]
    let html = { storedRun () with requirementMeasures = measuresAtJuly; replayResults = replays } |> write
    let expected =
        [ [ "Available"; "$700,000"; "−0.3"; "validation"; "6.0% ± 0.8"; "90.0% ± 0.9"; "9.5 yrs" ]
          [ "Available"; "$700,000"; "−0.3"; "test"; "5.0% ± 0.7"; "80.0% ± 1.3"; "10.5 yrs" ]
          [ "Available"; "$700,000"; "+0.3"; "validation"; "10.0% ± 0.9"; "75.0% ± 1.4"; "11.5 yrs" ]
          [ "Available"; "$700,000"; "+0.3"; "test"; "20.0% ± 1.3"; "50.0% ± 1.6"; "12.5 yrs" ]
          [ "Total"; "$1,100,000"; "−0.3"; "validation"; "4.0% ± 0.6"; "88.0% ± 1.0"; "13.5 yrs" ]
          [ "Total"; "$1,100,000"; "−0.3"; "test"; "8.0% ± 0.9"; "82.0% ± 1.2"; "14.5 yrs" ]
          [ "Total"; "$1,100,000"; "+0.3"; "validation"; "9.0% ± 0.9"; "78.0% ± 1.3"; "15.5 yrs" ]
          [ "Total"; "$1,100,000"; "+0.3"; "test"; "7.0% ± 0.8"; "85.0% ± 1.1"; "16.5 yrs" ] ]
    Assert.Equal<string list list>(expected, measurementRows jpm "Jul 2030" html)
    let bullets = candidateBullets jpm "Jul 2030" html
    Assert.Equal(Some [ "✗", "Jan 1966" ], replayBullet "Available" bullets)
    Assert.Equal(Some [ "✓", "Jan 1973" ], replayBullet "Total" bullets)

let private gridPointOf (scopeId: Guid) (candidate: Month.Month) (search: SearchKind) (amount: float) (passed: bool) : StoredGridPoint.GridPoint =
    { scopeId = scopeId
      candidate = candidate
      search = search
      amountToday = usd amount
      passed = passed
      decidedBy = ByCounts
      livesEvaluated = 1000
      bankruptCount = (if passed then 50 else 200)
      stressFreeCount = (if passed then 800 else 500)
      bankruptLives = None
      stressFreeLives = None }

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-14.1 the report lists every grid amount that fails above a passing one`` () =
    // The deciding set's Available search at July 2030 under −0.3: 0 fails, 100,000 passes, 125,000 fails, 150,000
    // passes, 175,000 fails, 200,000 and 225,000 pass. Failing above a passing amount: 125,000 and 175,000. Under +0.3
    // every amount from 100,000 passes, so nothing is listed for it.
    let first = scopeIdOf Main rules deciding corr1
    let second = scopeIdOf Main rules deciding corr2
    let points =
        [ 0.0, false; 100000.0, true; 125000.0, false; 150000.0, true; 175000.0, false; 200000.0, true; 225000.0, true ]
        |> List.map (fun (a, p) -> gridPointOf first c1 AvailableSearch a p)
        |> List.append ([ 0.0, false; 100000.0, true; 125000.0, true ] |> List.map (fun (a, p) -> gridPointOf second c1 AvailableSearch a p))
    let failing = points |> ``convert [GridPoint list] to [FailingAbovePassing list]`` mainScopes |> orFail
    let html = { reportOf (storedRun ()) with failingAbovePassing = failing } |> MonteCarloReportWriter.write
    let listed =
        candidateBullets "Vanguard (deciding)" "Jul 2030" html
        |> List.filter (fun b -> b.StartsWith "In the ")
        |> List.map (fun b ->
            let correlation = Regex.Match(b, "correlation ([−+][0-9.]+)").Groups.[1].Value
            let amountsText = b.Substring(b.IndexOf "passed:" + 7)
            correlation, Regex.Matches(amountsText, @"\$\d{1,3}(,\d{3})*") |> Seq.map _.Value |> Seq.toList)
    Assert.Equal<(string * string list) list>([ "−0.3", [ "$125,000"; "$175,000" ] ], listed)

// ----- the sensitivities -----

let private sensitivityCells (html: string) : Map<string, string list> =
    let t = html |> sectionOf "sensitivities" |> tableWithHeader "As tested"
    t.headers |> List.mapi (fun i h -> h, t.rows |> List.map (fun r -> r.[i])) |> Map.ofList

let private withSensitivities (extra: StoredRequirement.Requirement list) (alternateVersions: string list) =
    { storedRun () with
        requirements = baseRequirements @ extra
        run = { header () with alternateRules = alternateVersions |> List.map (fun v -> { version = v; contents = "{}" }) } }

let private sensitivityPairs (kind: ScopeKind) (rulesVersion: string) (byCandidate: (float * float) list) =
    List.zip [ c1; c2; c3 ] byCandidate |> List.collect (fun (c, (a, t)) -> pairOf kind rulesVersion deciding c (Some a) (Some t))

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.12 the scheduled-Social-Security sensitivity Requirement is computed from Lives run with scheduled benefits, and differs from the base Requirement when scheduled and payable benefits differ`` () =
    // The scheduled-benefits scope's Requirements are lower than the base (scheduled benefits are larger).
    let extra = sensitivityPairs ScheduledSocialSecurity rules [ 820000.0, 1300000.0; 780000.0, 1260000.0; 740000.0, 1220000.0 ]
    let cells = withSensitivities extra [] |> write |> sensitivityCells
    Assert.Equal<string list>(
        [ "$820,000 $1,300,000"; "$780,000 $1,260,000"; "$740,000 $1,220,000" ],
        cells.["Social Security paid as scheduled"])
    Assert.Equal<string list>([ "$900,000 $1,400,000"; "$850,000 $1,350,000"; "$800,000 $1,300,000" ], cells.["As tested"])

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.12 the spouse-income sensitivity Requirement is computed from Lives that include the spouse's income stream, not the base Requirement relabelled`` () =
    let extra = sensitivityPairs SpouseIncome rules [ 860000.0, 1340000.0; 815000.0, 1295000.0; 770000.0, 1250000.0 ]
    let cells = withSensitivities extra [] |> write |> sensitivityCells
    Assert.Equal<string list>(
        [ "$860,000 $1,340,000"; "$815,000 $1,295,000"; "$770,000 $1,250,000" ],
        cells.["Spouse's income included"])

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.12 each alternate-rules-set Requirement is computed under that rules set, one per alternate set, not the base Requirement repeated`` () =
    // Two alternate rules sets, each with its own Requirements.
    let extra =
        sensitivityPairs AlternateRules "alt-a" [ 925000.0, 1425000.0; 875000.0, 1375000.0; 825000.0, 1325000.0 ]
        @ sensitivityPairs AlternateRules "alt-b" [ 950000.0, 1450000.0; 900000.0, 1400000.0; 850000.0, 1350000.0 ]
    let cells = withSensitivities extra [ "alt-a"; "alt-b" ] |> write |> sensitivityCells
    let alternateColumns = cells |> Map.toList |> List.filter (fun (h, _) -> h.StartsWith "Alternate rules") |> List.sortBy fst
    Assert.Equal<(string * string list) list>(
        [ "Alternate rules alt-a", [ "$925,000 $1,425,000"; "$875,000 $1,375,000"; "$825,000 $1,325,000" ]
          "Alternate rules alt-b", [ "$950,000 $1,450,000"; "$900,000 $1,400,000"; "$850,000 $1,350,000" ] ],
        alternateColumns)

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.12 the parameter-uncertainty sensitivity Requirement is computed from Lives drawn with parameter uncertainty on, not the base Requirement relabelled`` () =
    let extra = sensitivityPairs ParameterUncertainty rules [ 990000.0, 1525000.0; 935000.0, 1470000.0; 880000.0, 1415000.0 ]
    let cells = withSensitivities extra [] |> write |> sensitivityCells
    Assert.Equal<string list>(
        [ "$990,000 $1,525,000"; "$935,000 $1,470,000"; "$880,000 $1,415,000" ],
        cells.["Parameter uncertainty on"])

[<Fact>]
let ``REQ-MC-14.1 the report gives the Start State's Portfolio in today's dollars by tax treatment, the parts summing to the Start State's Portfolio`` () =
    // The exemplar Start State. Taxable: 250,000 + 20,000 + 60,000 + 40,000 = 370,000. Tax-deferred: 400,000 + 100,000
    // + 105,000 + 45,000 + 48,000 + 32,000 = 730,000. Roth: 50,000 + 90,000 + 30,000 = 170,000. HSA: 12,500 + 12,500
    // = 25,000. Household cash: checking 18,000 + savings 42,000, less the credit card's 2,300 settled from it = 57,700.
    // The Portfolio: 370,000 + 730,000 + 170,000 + 25,000 + 57,700 = 1,352,700.
    let html = storedRun () |> write
    let t = html |> sectionOf "portfolio" |> tableWithHeader "Kind and owner"
    let valueOf (label: string) = (t.rows |> List.find (fun r -> r.[0] = label)).[2]
    let parts =
        [ "Taxable (brokerage)"; "Tax-deferred (employer plans, IRAs)"; "Roth"; "HSA (not countable)"; "Household cash" ]
        |> List.map (fun label -> label, valueOf label)
    Assert.Equal<(string * string) list>(
        [ "Taxable (brokerage)", "$370,000"
          "Tax-deferred (employer plans, IRAs)", "$730,000"
          "Roth", "$170,000"
          "HSA (not countable)", "$25,000"
          "Household cash", "$57,700" ],
        parts)
    Assert.Equal("$1,352,700", valueOf "Portfolio")

// =============================================================================
// REQ-MC-14.2 — the chart over the candidates
// =============================================================================

let private projectionLifeOf
    (set: string)
    (correlation: float)
    (futureSet: FutureSetId)
    (n: int)
    (available: float list)
    (countable: float list)
    (inflation: float)
    : StoredProjectionLife.ProjectionLife =
    { scopeId = scopeIdOf Main rules set correlation
      futureSet = futureSet
      n = n
      firstCandidate = c1
      availableToday = available |> List.map usd |> Array.ofList
      countableToday = countable |> List.map usd |> Array.ofList
      cumulativeInflation = List.replicate available.Length inflation |> Array.ofList }

// Life n (1 to 5) of the deciding set's test set under −0.3 holds n × 100,000 + k × 10,000 available at the k-th
// candidate (k = 0, 1, 2) and twice that countable, in today's dollars; its cumulative inflation is 1 + n / 4.
let private chartLives (set: string) (correlation: float) (futureSet: FutureSetId) (scale: float) =
    [ for n in 1..5 ->
          let available = [ for k in 0..2 -> scale * (float n * 100000.0 + float k * 10000.0) ]
          projectionLifeOf set correlation futureSet n available (available |> List.map ((*) 2.0)) (1.0 + float n / 4.0) ]

let private decidingChartLives = chartLives deciding corr1 Test 1.0

/// The chart's table view: by candidate, the Available Requirement, the five available-funds percentiles, the Total
/// Requirement and the five countable-wealth percentiles.
let private curveTable (html: string) = html |> sectionOf "curve" |> tableWithHeader "Available 10th"

let private curveColumns (first: int) (count: int) (html: string) =
    (curveTable html).rows |> List.map (fun r -> monthCell r.[0], r |> List.skip first |> List.truncate count)

// PERCENTILE.INC of five values a < b < c < d < e (step 100,000): the 10th is a + 0.4 × 100,000; the 25th b; the
// median c; the 75th d; the 90th d + 0.6 × 100,000.
let private expectedAvailable =
    [ "Jul 2030", [ "$140,000"; "$200,000"; "$300,000"; "$400,000"; "$460,000" ]
      "Aug 2030", [ "$150,000"; "$210,000"; "$310,000"; "$410,000"; "$470,000" ]
      "Sep 2030", [ "$160,000"; "$220,000"; "$320,000"; "$420,000"; "$480,000" ] ]

// Countable wealth is twice available: step 200,000.
let private expectedCountable =
    [ "Jul 2030", [ "$280,000"; "$400,000"; "$600,000"; "$800,000"; "$920,000" ]
      "Aug 2030", [ "$300,000"; "$420,000"; "$620,000"; "$820,000"; "$940,000" ]
      "Sep 2030", [ "$320,000"; "$440,000"; "$640,000"; "$840,000"; "$960,000" ] ]

[<Fact>]
let ``REQ-MC-14.2 the chart gives at each candidate the deciding Assumption Set's Available Requirement and Total Requirement, not another set's`` () =
    let html = { storedRun () with projectionLives = decidingChartLives } |> write
    let actual = (curveTable html).rows |> List.map (fun r -> monthCell r.[0], r.[1], r.[7])
    Assert.Equal<(string * string * string) list>(
        [ "Jul 2030", "$900,000", "$1,400,000"; "Aug 2030", "$850,000", "$1,350,000"; "Sep 2030", "$800,000", "$1,300,000" ],
        actual)

/// The x coordinates of every mark of the given class (a polyline's points or a single dot) in the curve's chart.
let private markXs (cssClass: string) (html: string) : float list =
    let svg = html |> sectionOf "curve"
    let lines =
        Regex.Matches(svg, $"<polyline class=\"{cssClass}\" points=\"([^\"]*)\"")
        |> Seq.collect (fun m -> m.Groups.[1].Value.Split(' ') |> Seq.map (fun p -> float (p.Split(',').[0])))
    let dots = Regex.Matches(svg, $"<circle class=\"{cssClass}-dot\" cx=\"([^\"]*)\"") |> Seq.map (fun m -> float m.Groups.[1].Value)
    Seq.append lines dots |> Seq.distinct |> Seq.sort |> Seq.toList

[<Fact>]
let ``REQ-MC-14.2 an unreachable candidate has no Requirement point on the chart and keeps its percentile points`` () =
    // August 2030 unreachable under the deciding set. The chart's three candidates sit at x = 84, 530 and 976 (a plot
    // 892 wide from 84): the Requirement lines have points at 84 and 976 only; the median keeps all three.
    let stored = { storedRun () with requirements = baseRequirements |> withPair deciding c2 None None; projectionLives = decidingChartLives }
    let html = stored |> write
    Assert.Equal<float list>([ 84.0; 976.0 ], markXs "requirement" html)
    Assert.Equal<float list>([ 84.0; 530.0; 976.0 ], markXs "median" html)
    let august = (curveTable html) |> rowFor "Aug 2030"
    Assert.Equal<string list>(
        // An unreachable Requirement's cell names the ceiling it is unreachable at (F4-2): $5,000,000 for both searches.
        [ "unreachable at $5,000,000"; "$150,000"; "$210,000"; "$310,000"; "$410,000"; "$470,000"; "unreachable at $5,000,000"; "$300,000"; "$420,000"; "$620,000"; "$820,000"; "$940,000" ],
        august |> List.tail)

[<Fact>]
let ``REQ-MC-14.2 the chart's Pth-percentile available-funds point at each candidate is the Pth percentile of the available funds of the deciding set's Projection Lives on the test Future set, for P of 10, 25, 50, 75 and 90`` () =
    let html = { storedRun () with projectionLives = decidingChartLives } |> write
    Assert.Equal<(string * string list) list>(expectedAvailable, curveColumns 2 5 html)

[<Fact>]
let ``REQ-MC-14.2 the chart's Pth-percentile countable-wealth point at each candidate is the Pth percentile of the countable wealth of the deciding set's Projection Lives on the test Future set, for P of 10, 25, 50, 75 and 90`` () =
    let html = { storedRun () with projectionLives = decidingChartLives } |> write
    Assert.Equal<(string * string list) list>(expectedCountable, curveColumns 8 5 html)

[<Fact>]
let ``REQ-MC-14.2 the chart's percentiles are taken over the test Future set's Projection Lives, not the validation set's`` () =
    // The same scope's validation Lives hold ten times as much.
    let html = { storedRun () with projectionLives = decidingChartLives @ chartLives deciding corr1 Validation 10.0 } |> write
    Assert.Equal<(string * string list) list>(expectedAvailable, curveColumns 2 5 html)

[<Fact>]
let ``REQ-MC-14.2 REQ-MC-12.3 the chart's percentiles are taken over the Projection Lives under the first configured correlation value, not the second`` () =
    // The deciding set's test Lives under +0.3 hold three times as much.
    let html = { storedRun () with projectionLives = decidingChartLives @ chartLives deciding corr2 Test 3.0 } |> write
    Assert.Equal<(string * string list) list>(expectedAvailable, curveColumns 2 5 html)

[<Fact>]
let ``REQ-MC-14.2 each Life's available funds and countable wealth on the chart are deflated to today's dollars by that Life's own inflation`` () =
    // Each stored Life's figures are already its own today's dollars (Life n's cumulative inflation is 1 + n / 4, so
    // its nominal funds were (1 + n / 4) times these). The chart shows them as they are: deflating them again by each
    // Life's inflation would give 80,000, 133,333, 171,429, 200,000 and 222,222, and a 10th percentile of 101,333.
    let html = { storedRun () with projectionLives = decidingChartLives } |> write
    let july = (curveTable html) |> rowFor "Jul 2030"
    Assert.Equal<string list>(
        [ "$140,000"; "$200,000"; "$300,000"; "$400,000"; "$460,000" ] @ [ "$280,000"; "$400,000"; "$600,000"; "$800,000"; "$920,000" ],
        (july |> List.skip 2 |> List.truncate 5) @ (july |> List.skip 8 |> List.truncate 5))

// =============================================================================
// REQ-MC-14.3 — the household's path
// =============================================================================

let private pathOf (shares: (Month.Month * float) list) : StoredHouseholdPath.HouseholdPath list =
    shares |> List.map (fun (c, s) -> { runId = runId; candidate = c; shareCrossed = s })

let private withPath (shares: float list) =
    { storedRun () with householdPath = pathOf (List.zip [ c1; c2; c3; c4 ] shares) }

/// The milestones table: (quarter, half, three quarters) → the candidate's month, or the text given instead.
let private milestones (html: string) : string list =
    let t = html |> sectionOf "path" |> tableWithHeader "Over the line"
    t.rows |> List.map (fun r -> if r.[1].StartsWith "not" then r.[1] else monthCell r.[1])

[<Fact>]
let ``REQ-MC-14.3 the report gives for each candidate the share of the deciding set's test-set Projection Lives that have crossed by it`` () =
    let html = withPath [ 0.1; 0.35; 0.6; 0.8 ] |> write
    let t = html |> sectionOf "path" |> tableWithHeader "Share of futures over the line"
    Assert.Equal<(string * string) list>(
        [ "Jul 2030", "10.0%"; "Aug 2030", "35.0%"; "Sep 2030", "60.0%"; "Oct 2030", "80.0%" ],
        t.rows |> List.map (fun r -> monthCell r.[0], r.[1]))

[<Fact>]
let ``REQ-MC-14.3 the report names the first candidate by which at least a quarter of the Lives have crossed, a share of exactly a quarter counting`` () =
    // N = 1,000: 249 of 1,000 by July, 250 by August (exactly a quarter).
    let html = withPath [ 0.249; 0.25; 0.3; 0.5 ] |> write
    Assert.Equal("Aug 2030", milestones html |> List.head)

[<Fact>]
let ``REQ-MC-14.3 the report names the first candidate by which at least half of the Lives have crossed, a share of exactly half counting`` () =
    // 499 of 1,000 by August, 500 by September.
    let html = withPath [ 0.3; 0.499; 0.5; 0.8 ] |> write
    Assert.Equal("Sep 2030", milestones html |> List.item 1)

[<Fact>]
let ``REQ-MC-14.3 the report names the first candidate by which at least three quarters of the Lives have crossed, a share of exactly three quarters counting`` () =
    // 749 of 1,000 by September, 750 by October.
    let html = withPath [ 0.5; 0.7; 0.749; 0.75 ] |> write
    Assert.Equal("Oct 2030", milestones html |> List.item 2)

[<Fact>]
let ``REQ-MC-14.3 when the share crossed never reaches three quarters the report names no three-quarters candidate and says so`` () =
    let html = withPath [ 0.3; 0.5; 0.6; 0.7 ] |> write
    Assert.Equal<string list>([ "Jul 2030"; "Aug 2030"; "not within the months tested" ], milestones html)

[<Fact>]
let ``REQ-MC-14.3 when the share crossed never reaches a quarter the report names no quarter, half or three-quarters candidate and says so`` () =
    let html = withPath [ 0.1; 0.15; 0.2; 0.24 ] |> write
    Assert.Equal<string list>(List.replicate 3 "not within the months tested", milestones html)

[<Fact>]
let ``REQ-MC-14.3 when the share crossed reaches a quarter but never half the report names the quarter candidate and no half or three-quarters candidate`` () =
    let html = withPath [ 0.1; 0.3; 0.4; 0.45 ] |> write
    Assert.Equal<string list>([ "Aug 2030"; "not within the months tested"; "not within the months tested" ], milestones html)

// =============================================================================
// REQ-MC-14.4 — the position check
// =============================================================================

let private checkOf (candidate: Month.Month) (available: float) (countable: float) (meets: bool) : StoredPositionCheck.PositionCheck =
    { runId = runId
      candidate = candidate
      availableToday = usd available
      countableToday = usd countable
      meets = meets }

let private positionTable (html: string) = html |> sectionOf "position" |> tableWithHeader "Your available funds"

let private earliestMet (html: string) = html |> sectionOf "position" |> paragraphsOf |> List.head

[<Fact>]
let ``REQ-MC-14.4 REQ-MC-12.9 the Start State's reported available funds and countable wealth equal the Start State's, in today's dollars, beside each candidate's Requirement`` () =
    // The exemplar's countable wealth is its Portfolio, 1,352,700, less the HSA's 25,000: 1,327,700. Its available funds
    // at each candidate are an invented 972,700. Each sits beside that candidate's own Requirement.
    let checks = [ checkOf c1 972700.0 1327700.0 false; checkOf c2 972700.0 1327700.0 false; checkOf c3 972700.0 1327700.0 true ]
    let html = { storedRun () with positionChecks = checks } |> write
    let actual = (positionTable html).rows |> List.map (fun r -> monthCell r.[0] :: (r |> List.skip 1 |> List.truncate 4))
    Assert.Equal<string list list>(
        [ [ "Jul 2030"; "$972,700"; "$900,000"; "$1,327,700"; "$1,400,000" ]
          [ "Aug 2030"; "$972,700"; "$850,000"; "$1,327,700"; "$1,350,000" ]
          [ "Sep 2030"; "$972,700"; "$800,000"; "$1,327,700"; "$1,300,000" ] ],
        actual)

[<Fact>]
let ``REQ-MC-14.4 REQ-MC-12.9 REQ-MC-12.5 the report names the earliest candidate whose Available Requirement the Start State's available funds meet and whose Total Requirement its countable wealth meets`` () =
    // July: available 950,000 meets the Available Requirement (900,000) but countable 1,330,000 misses the Total
    // (1,400,000). August: 860,000 ≥ 850,000 and 1,360,000 ≥ 1,350,000, both met. September likewise.
    let checks = [ checkOf c1 950000.0 1330000.0 false; checkOf c2 860000.0 1360000.0 true; checkOf c3 860000.0 1360000.0 true ]
    let html = { storedRun () with positionChecks = checks } |> write
    Assert.Equal<string list>([ "Aug 2030" ], earliestMet html |> monthsIn)

[<Fact>]
let ``REQ-MC-14.4 when the Start State meets no candidate's Requirement the report names no candidate and says so`` () =
    let checks = [ checkOf c1 500000.0 900000.0 false; checkOf c2 500000.0 900000.0 false; checkOf c3 500000.0 900000.0 false ]
    let html = { storedRun () with positionChecks = checks } |> write
    let paragraph = earliestMet html
    Assert.Equal<string list>([], monthsIn paragraph)
    Assert.Contains("does not yet meet the Requirement for any month tested", paragraph)

let private presentOf (correlation: float) (futureSet: FutureSetId) (bankrupt: float) (stressFree: float) (replays: bool) (passed: bool) : StoredPresentPosition.PresentPosition =
    { runId = runId
      assumptionSet = deciding
      correlation = correlation
      futureSet = futureSet
      bankruptShare = bankrupt
      stressFreeShare = stressFree
      replaysPassed = replays
      passed = passed }

[<Fact>]
let ``REQ-MC-14.4 REQ-MC-12.10 REQ-MC-12.2 the reported present-position verdict on each Future set, Assumption Set and correlation value is pass exactly when its bankruptcy share is at most the maximum failure rate, its Stress-free share at least the stress-free share and every replay passes, with no two-standard-error allowance`` () =
    // Thresholds 10 percent and 75 percent. Under −0.3: validation 10.0 % and 75.0 %, replays pass → passes (both at
    // the threshold); test 10.5 % (within two standard errors, 2 × 0.97 points, of 10 %) → fails. Under +0.3:
    // validation Stress-free 74 % → fails; test with a replay failing → fails.
    let rows =
        [ presentOf corr1 Validation 0.10 0.75 true true
          presentOf corr1 Test 0.105 0.80 true false
          presentOf corr2 Validation 0.05 0.74 true false
          presentOf corr2 Test 0.05 0.80 false false ]
    let html = { storedRun () with presentPositions = rows } |> write
    let t = html |> sectionOf "position" |> tableWithHeader "Forecast"
    Assert.Equal<(string * string * string * string) list>(
        [ "Vanguard", "−0.3", "validation", "✓ passes"
          "Vanguard", "−0.3", "test", "✗ fails"
          "Vanguard", "+0.3", "validation", "✗ fails"
          "Vanguard", "+0.3", "test", "✗ fails" ],
        t.rows |> List.map (fun r -> r.[0], r.[1], r.[2], r.[6]))

[<Fact>]
let ``REQ-MC-14.4 when the first of the month after the as-of date is not a candidate the report gives no present-position result`` () =
    // As of 15 December 2026 the first of the next month is 1 January 2027; the candidates start in July 2030, so the
    // Run stored no present-position rows and the report gives no verdict.
    let html = storedRun () |> write
    let section = html |> sectionOf "position"
    Assert.False(tablesOf section |> List.exists (fun t -> t.headers |> List.contains "Forecast"))
    Assert.DoesNotContain("passes", textOf section)

// =============================================================================
// REQ-MC-14.5 — the year-end wealth chart
// =============================================================================

// The chart's Lives at a candidate: Life n (1 to 5) holds n × 100,000 + (year − 2031) × 10,000 countable at the year
// ends 2031 to 2033, in today's dollars; recorded nominal, multiplied by its cumulative inflation.
let private yearEndLivesAt (candidate: Month.Month) (inflationOf: int -> float) (bankruptcyOf: int -> Bankruptcy option) =
    [ for n in 1..5 ->
          let inflation = inflationOf n
          ({ retirementLifeId = guidOf $"chart|{n}"
             runId = runId
             purpose = TotalRequirementChart
             scopeId = scopeIdOf Main rules deciding corr1
             futureSet = Test
             n = n
             candidate = candidate
             availableToday = usd 300000.0
             lockedToday = usd 1050000.0
             bankruptcy = bankruptcyOf n
             lowestFundedRatio = Ratio 1.0
             lowestFundedRatioMonth = candidate
             stressFree = (bankruptcyOf n).IsNone
             forcedEquitySales = []
             yearEnds =
               [ for year in 2031..2033 ->
                     let today = float n * 100000.0 + float (year - 2031) * 10000.0
                     { year = year
                       portfolio = today * inflation * 1.0<usd> + 10000.0<usd>
                       countableWealth = today * inflation * 1.0<usd>
                       cumulativeInflation = inflation
                       taxes = 0.0<usd>
                       healthcare = 0.0<usd>
                       premiumTaxCredit = 0.0<usd> } ] }
          : StoredRetirementLife.RetirementLife) ]

let private shares3 (shares: float list) = pathOf (List.zip [ c1; c2; c3 ] shares)

let private yearEndRun (shares: float list) (lives: StoredRetirementLife.RetirementLife list) =
    { storedRun () with householdPath = shares3 shares; retirementLives = lives }

let private yearEndIntro (html: string) = html |> sectionOf "one-retirement" |> paragraphsOf |> List.head

let private yearEndRows (html: string) =
    let t = html |> sectionOf "one-retirement" |> tableWithHeader "Year end"
    t.rows |> List.map (fun r -> r.[0], r |> List.skip 2 |> List.truncate 5)

let private noBankruptcy (_: int) : Bankruptcy option = None

[<Fact>]
let ``REQ-MC-14.5 the year-end chart is for the first candidate by which half the deciding set's test-set Projection Lives have crossed`` () =
    // 20 % by July, 50 % by August: the chart is August's.
    let html = yearEndRun [ 0.2; 0.5; 0.7 ] (yearEndLivesAt c2 (fun _ -> 1.0) noBankruptcy) |> write
    Assert.Equal<string list>([ "Aug 2030" ], yearEndIntro html |> monthsIn)

[<Fact>]
let ``REQ-MC-14.5 the year-end chart gives at each year end the 10th, 25th, 50th, 75th and 90th percentiles of countable wealth of the deciding set's test-set Retirement Lives at that candidate's Total Requirement`` () =
    // PERCENTILE.INC of a < b < c < d < e, step 100,000: a + 40,000, b, c, d, d + 60,000.
    let html = yearEndRun [ 0.2; 0.5; 0.7 ] (yearEndLivesAt c2 (fun _ -> 1.0) noBankruptcy) |> write
    Assert.Equal<(string * string list) list>(
        [ "2031", [ "$140,000"; "$200,000"; "$300,000"; "$400,000"; "$460,000" ]
          "2032", [ "$150,000"; "$210,000"; "$310,000"; "$410,000"; "$470,000" ]
          "2033", [ "$160,000"; "$220,000"; "$320,000"; "$420,000"; "$480,000" ] ],
        yearEndRows html)

// The chart's Lives are chosen by the financial independence test (FiTest's chart phase). Two sets, A deciding; one
// candidate; Lives pass from a tested amount of 100. The Projected Split is 100 available and 300 locked, so the
// Available Requirement's pair is (100, 300) and the Total Requirement's (total 100) is (25, 75). Each Life's outcome
// is tagged with the request it answered.
let private chartRequests =
    lazy
        (let inputs = { Stubs.oneCandidate with assumptionSets = [ "A"; "B" ] }
         let outcome (request: LifeRequest) =
             let available, locked =
                 match request.pair with
                 | Pair(a, l) -> float a, float l
                 | Unrescaled -> nan, nan
             Stubs.passesFrom 100.0 request
             |> Stubs.tagged
                 [ "set", (if request.scope.assumptionSet = "A" then 1.0 else 2.0)
                   "correlation", request.scope.stockBondCorrelation
                   "test", (if Stubs.isFrom Test request then 1.0 else 0.0)
                   "available", available
                   "locked", locked ]
         let result = Stubs.runOn inputs (Stubs.StubRunner(Stubs.defaultProjection inputs.candidates, outcome))
         let chart = result.chartLives |> Option.defaultWith (fun () -> failwith "no chart Lives")
         chart.outcomes |> Array.toList |> List.map (fun o -> Map.ofList o.policy.parameters))

let private chartTag (tags: string list) =
    chartRequests.Value |> List.map (fun m -> tags |> List.map (fun t -> m.[t])) |> List.distinct

[<Fact>]
let ``REQ-MC-14.5 the year-end chart's Retirement Lives are those at the Total Requirement, not at the Available Requirement`` () =
    Assert.Equal<float list list>([ [ 25.0; 75.0 ] ], chartTag [ "available"; "locked" ])

[<Fact>]
let ``REQ-MC-14.5 the year-end chart's Retirement Lives are those under the first configured correlation value, not the second`` () =
    Assert.Equal<float list list>([ [ -0.3 ] ], chartTag [ "correlation" ])

[<Fact>]
let ``REQ-MC-14.5 the year-end chart's Retirement Lives are those of the test Future set, not the validation set`` () =
    Assert.Equal<float list list>([ [ 1.0 ] ], chartTag [ "test" ])

[<Fact>]
let ``REQ-MC-14.5 the year-end chart's Retirement Lives are the deciding set's, not another set's`` () =
    Assert.Equal<float list list>([ [ 1.0 ] ], chartTag [ "set" ])

[<Fact>]
let ``REQ-MC-14.5 each Life's countable wealth on the year-end chart is deflated to today's dollars by that Life's own inflation at that year end`` () =
    // Life n's cumulative inflation is 1 + n / 4 (1.25 to 2.25): its nominal record, divided by it, gives back the
    // today's figures above. Undeflated, the 2031 figures would be 125,000, 300,000, 525,000, 800,000 and 1,125,000.
    let html = yearEndRun [ 0.2; 0.5; 0.7 ] (yearEndLivesAt c2 (fun n -> 1.0 + float n / 4.0) noBankruptcy) |> write
    Assert.Equal<string list>([ "$140,000"; "$200,000"; "$300,000"; "$400,000"; "$460,000" ], yearEndRows html |> List.head |> snd)

// Life 5 goes bankrupt in March 2032. Its record still holds countable wealth after (locked money it could not reach).
let private life5Bankrupt (n: int) = if n = 5 then Some { month = mo 2032 3; yearsShort = 20.0 } else None

[<Fact>]
let ``REQ-MC-14.5 a bankrupt Life counts as zero countable wealth at every year end from its bankruptcy on`` () =
    // 2032: 0, 110,000, 210,000, 310,000, 410,000 → 10th 0 + 0.4 × 110,000 = 44,000; 25th 110,000; median 210,000;
    // 75th 310,000; 90th 310,000 + 0.6 × 100,000 = 370,000. 2033: 0, 120,000, ... → 48,000; 120,000; 220,000;
    // 320,000; 380,000.
    let html = yearEndRun [ 0.2; 0.5; 0.7 ] (yearEndLivesAt c2 (fun _ -> 1.0) life5Bankrupt) |> write
    Assert.Equal<(string * string list) list>(
        [ "2032", [ "$44,000"; "$110,000"; "$210,000"; "$310,000"; "$370,000" ]
          "2033", [ "$48,000"; "$120,000"; "$220,000"; "$320,000"; "$380,000" ] ],
        yearEndRows html |> List.tail)

[<Fact>]
let ``REQ-MC-14.5 a bankrupt Life counts its own countable wealth at each year end before its bankruptcy`` () =
    // 2031, before Life 5's bankruptcy: its own 500,000 counts, so the 90th percentile is 400,000 + 0.6 × 100,000.
    let html = yearEndRun [ 0.2; 0.5; 0.7 ] (yearEndLivesAt c2 (fun _ -> 1.0) life5Bankrupt) |> write
    Assert.Equal<(string * string list) list>(
        [ "2031", [ "$140,000"; "$200,000"; "$300,000"; "$400,000"; "$460,000" ] ],
        yearEndRows html |> List.truncate 1)

[<Fact>]
let ``REQ-MC-14.5 the year-end chart leaves out any stored chart Life of another Assumption Set, correlation value or Future set at the same candidate`` () =
    // Beside the deciding set's five test-set Lives under the first correlation, the store holds three more chart Lives
    // at August, each holding 10,000,000 at every year end: one of J.P. Morgan's, one under the second correlation and
    // one of the validation set. The percentiles are the five Lives' alone, as in the percentile name above.
    let lives = yearEndLivesAt c2 (fun _ -> 1.0) noBankruptcy
    let strays =
        [ scopeIdOf Main rules jpm corr1, Test; scopeIdOf Main rules deciding corr2, Test; scopeIdOf Main rules deciding corr1, Validation ]
        |> List.mapi (fun i (scopeId, futureSet) ->
            { lives.Head with
                retirementLifeId = guidOf $"stray|{i}"
                scopeId = scopeId
                futureSet = futureSet
                n = 6 + i
                yearEnds = lives.Head.yearEnds |> List.map (fun y -> { y with countableWealth = 10000000.0<usd> }) })
    let html = yearEndRun [ 0.2; 0.5; 0.7 ] (lives @ strays) |> write
    Assert.Equal<(string * string list) list>(
        [ "2031", [ "$140,000"; "$200,000"; "$300,000"; "$400,000"; "$460,000" ]
          "2032", [ "$150,000"; "$210,000"; "$310,000"; "$410,000"; "$470,000" ]
          "2033", [ "$160,000"; "$220,000"; "$320,000"; "$420,000"; "$480,000" ] ],
        yearEndRows html)

[<Fact>]
let ``REQ-MC-14.5 when half the Lives never cross the year-end chart is for the latest reachable candidate and the report says so`` () =
    // At most 30 % cross; every candidate is reachable, the latest September.
    let html = yearEndRun [ 0.1; 0.2; 0.3 ] (yearEndLivesAt c3 (fun _ -> 1.0) noBankruptcy) |> write
    let intro = yearEndIntro html
    Assert.Equal<string list>([ "Sep 2030" ], monthsIn intro)
    Assert.Contains("never", intro)

[<Fact>]
let ``REQ-MC-14.5 when half the Lives never cross and the last candidate is unreachable the year-end chart is for the latest candidate that is reachable`` () =
    let stored = yearEndRun [ 0.1; 0.2; 0.3 ] (yearEndLivesAt c2 (fun _ -> 1.0) noBankruptcy)
    let html = { stored with requirements = baseRequirements |> withPair deciding c3 None None } |> write
    Assert.Equal<string list>([ "Aug 2030" ], yearEndIntro html |> monthsIn)

[<Fact>]
let ``REQ-MC-14.5 when no candidate is reachable there is no year-end chart and the report says so`` () =
    let unreachableEverywhere =
        [ c1; c2; c3 ] |> List.fold (fun rs c -> rs |> withPair deciding c None None) baseRequirements
    let html = { yearEndRun [ 0.1; 0.2; 0.3 ] [] with requirements = unreachableEverywhere } |> write
    let section = html |> sectionOf "one-retirement"
    Assert.DoesNotContain("<svg", section)
    Assert.DoesNotContain("<table", section)
    Assert.Equal<string list>(
        [ "No month tested has a Requirement under the deciding forecast, so there is no retirement to chart." ],
        paragraphsOf section)

// =============================================================================
// REQ-MC-14.7 — values used
// =============================================================================

/// A table of the values used, by its items' plain labels (the configuration key printed small after each is dropped).
let private usedTable (heading: string) (html: string) : Map<string, string> =
    let withoutKeys = Regex.Replace(html, "<small class=\"key\">.*?</small>", "")
    let t = withoutKeys |> sectionOf "used" |> chunk "h3" heading |> tablesOf |> List.head
    t.rows |> List.map (fun r -> r.[0], r.[1]) |> Map.ofList

let private parameters (html: string) = usedTable "Thresholds and parameters" html

[<Fact>]
let ``REQ-MC-14.7 the report prints every FI-test threshold the Run used, with the value used, including the maximum failure rate, the stress-free share, the Funded Ratio minimum and the drawdown depth`` () =
    // The exemplar: maximum failure rate 0.1, stress-free share 0.75, drawdown depth 0.2, Funded Ratio minimum 1.0.
    let p = storedRun () |> write |> parameters
    Assert.Equal<string list>(
        [ "10%"; "75%"; "20%"; "1" ],
        [ p.["Most futures allowed to run out of money"]
          p.["Fewest futures that must be stress-free"]
          p.["Fall from the stock peak that makes a sale forced"]
          p.["Funded Ratio minimum (K)"] ])

/// Every leaf of a JSON document with a value, by its path (a.b[0].c), and that value as written.
let rec private leavesOf (path: string) (node: JsonNode) : (string * string) list =
    match node with
    | null -> []
    | :? JsonObject as o ->
        o |> Seq.toList |> List.collect (fun kv -> leavesOf (if path = "" then kv.Key else $"{path}.{kv.Key}") kv.Value)
    | :? JsonArray as a -> a |> Seq.toList |> List.mapi (fun i item -> leavesOf $"{path}[{i}]" item) |> List.concat
    | value ->
        let text =
            match value.GetValueKind() with
            | Text.Json.JsonValueKind.String -> value.GetValue<string>()
            | _ -> value.ToJsonString()
        [ path, text ]

[<Fact>]
let ``REQ-MC-14.7 the report prints every parameter the Run used, the household configuration's and the Run's alike, with the value used`` () =
    // Every value the exemplar configuration sets is printed beside its path with that value. (A value it leaves out is
    // printed at its default: the next names.)
    let html = storedRun () |> write
    let t = html |> sectionOf "used" |> chunk "h3" "The household configuration as supplied" |> tablesOf |> List.head
    let printed = t.rows |> List.map (fun r -> r.[0], r.[1]) |> Map.ofList
    let expected = leavesOf "" (JsonNode.Parse(Exemplar.json ()))
    let missing = expected |> List.filter (fun (path, value) -> printed.TryFind path <> Some value)
    Assert.Equal<(string * string) list>([], missing)
    Assert.True(expected.Length > 100, $"only {expected.Length} configured values were found")

[<Fact>]
let ``REQ-MC-14.7 the report prints every Run parameter the Run used, including the number of Lives, the Horizon, the correlation values and the candidate range, with the value used`` () =
    // The exemplar: 1,000 Lives, Horizon age 95, correlations −0.3 and +0.3, candidates from July 2030 (the default
    // search start) to June 2037.
    let p = storedRun () |> write |> parameters
    Assert.Equal<string list>(
        [ "1,000"; "95"; "−0.3, +0.3"; "Jul 2030"; "Jun 2037" ],
        [ p.["Simulated futures per set"]
          p.["Horizon age"]
          p.["Stock–bond correlations tested"]
          monthCell (p.["First candidate month"].Split(" (default").[0])
          p.["Last candidate month"] ])

[<Fact>]
let ``REQ-MC-14.7 a parameter the configuration omitted is printed with the default the Run used`` () =
    // The exemplar gives no search start. The default is the first of the month on or after the primary Person's 55th
    // birthday: born 14 June 1975, 55 on 14 June 2030, so 1 July 2030.
    let p = storedRun () |> write |> parameters
    Assert.Equal<string list>([ "Jul 2030" ], monthsIn p.["First candidate month"])

// The exemplar's configuration with the given items taken out.
let private configurationWithout (paths: string list list) : string =
    let root = JsonNode.Parse(Exemplar.json ())
    for path in paths do
        let parent = path |> List.take (path.Length - 1) |> List.fold (fun (node: JsonNode) name -> node.[name]) root
        parent.AsObject().Remove(List.last path) |> ignore
    root.ToJsonString()

// The report of the invented stored Run for a household read from the given configuration, the Run holding it as
// supplied.
let private writeConfigured (json: string) : string =
    let household =
        match StartState.create Exemplar.asOf Exemplar.persons Exemplar.investmentAccounts Exemplar.cashAccounts Exemplar.liabilities Exemplar.properties with
        | Error problems -> failwith $"{problems}"
        | Ok s -> json |> MonteCarloHouseholdConverters.readHouseholdConfig s |> orFail
    { reportOf { storedRun () with run = { header () with householdConfig = json } } with household = household }
    |> MonteCarloReportWriter.write

// The report of a stored Run for a household read from the given configuration, the Run holding it as supplied.
let private writeStoredConfigured (stored: StoredRun.StoredRun) (json: string) : string =
    let household =
        match StartState.create Exemplar.asOf Exemplar.persons Exemplar.investmentAccounts Exemplar.cashAccounts Exemplar.liabilities Exemplar.properties with
        | Error problems -> failwith $"{problems}"
        | Ok s -> json |> MonteCarloHouseholdConverters.readHouseholdConfig s |> orFail
    { reportOf { stored with run = { stored.run with householdConfig = json } } with household = household }
    |> MonteCarloReportWriter.write

// Items the reader defaults when the configuration leaves them out.
let private defaultedItems =
    [ "Share of the bonus deferred to the employer plan"
      "Years for each annual grant to vest"
      "Suspended rental losses carried from working life"
      "Capital loss carried forward from working life"
      "Unreimbursed HSA expenses carried from working life"
      "Fat-tail degrees of freedom"
      "Chained-CPI gap" ]

[<Fact>]
let ``REQ-MC-14.7 the ACA tax household size the configuration omitted is printed at the default the Run used, the two Persons in every year, marked default`` () =
    // The exemplar gives no tax household by year: the default is the two Persons in every year.
    let p = storedRun () |> write |> parameters
    Assert.Equal("2 in every year (default)", p.["ACA tax household size"])

[<Fact>]
let ``REQ-MC-14.7 each value the configuration omitted is printed at the default the Run used, marked default, among them the bonus deferral, the annual grant's vesting, the amounts carried from working life, the fat-tail degrees of freedom and the chained-CPI gap`` () =
    // The exemplar with those items taken out. The spec's defaults: bonus deferral zero, vesting in 3 years, each carried
    // amount zero, 5 degrees of freedom, a chained-CPI gap of 0.2 percentage points.
    let json =
        configurationWithout
            [ [ "employment"; "employerPlan"; "bonusDeferralPercent" ]
              [ "employment"; "grants"; "annual"; "vestYears" ]
              [ "carriedFromWorkingLife" ]
              [ "test"; "degreesOfFreedom" ]
              [ "economy"; "chainedCpiGap" ] ]
    let p = writeConfigured json |> parameters
    Assert.Equal<string list>(
        [ "0% (default)"; "3 years (default)"; "$0 (default)"; "$0 (default)"; "$0 (default)"; "5 (default)"; "0.2% (default)" ],
        defaultedItems |> List.map (fun item -> p.[item]))

[<Fact>]
let ``REQ-MC-14.7 a value the configuration set is printed as configured, not marked default`` () =
    // The exemplar sets each: bonus deferral 10 %, vesting in 3 years, suspended rental losses 8,000, capital loss
    // carryforward 0, unreimbursed HSA expenses 4,500, 5 degrees of freedom, a chained-CPI gap of 0.2 percentage points.
    let p = storedRun () |> write |> parameters
    Assert.Equal<string list>(
        [ "10%"; "3 years"; "$8,000"; "$0"; "$4,500"; "5"; "0.2%" ],
        defaultedItems |> List.map (fun item -> p.[item]))

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-14.7 the report is written in one fixed format whatever the culture of the machine that writes it`` () =
    // A Run with measures, replays (Funded Ratios, years short) and a year-end chart, written under the invariant culture
    // and again under German, where one thousand reads 1.000 and two and a half 2,5: the two reports are the same text,
    // and the count of Lives reads 1,000.
    let stored =
        { yearEndRun [ 0.2; 0.5; 0.7 ] (yearEndLivesAt c2 (fun _ -> 1.0) life5Bankrupt) with
            requirementMeasures = measuresAtJuly
            replayResults = replaysAtJuly }
    let writeUnder (culture: CultureInfo) =
        let saved = CultureInfo.CurrentCulture
        CultureInfo.CurrentCulture <- culture
        try
            write stored
        finally
            CultureInfo.CurrentCulture <- saved
    let invariant = writeUnder CultureInfo.InvariantCulture
    let german = writeUnder (CultureInfo "de-DE")
    Assert.Equal("1,000", (german |> parameters).["Simulated futures per set"])
    Assert.Equal(invariant, german)

let private setsJson =
    lazy (EmbeddedData.assumptionSetsJson () |> Result.defaultWith (fun e -> failwith $"{e}") |> JsonNode.Parse)

// Each printed item: its label, where the data file holds it, and whether it is printed as a percentage.
let private setItems =
    [ "Stocks: expected return", "stocks", "return", true
      "Stocks: volatility", "stocks", "volatility", true
      "Stocks: income yield", "stocks", "incomeYield", true
      "Bonds: expected return", "bonds", "return", true
      "Bonds: volatility", "bonds", "volatility", true
      "Bonds: income yield", "bonds", "incomeYield", true
      "Cash return", "cash", "return", true
      "Inflation rate", "inflation", "rate", true
      "Inflation volatility", "inflation", "volatility", true
      "Inflation persistence", "inflation", "persistence", false
      "Correlation: stocks and bonds", "correlations", "stockBond", false
      "Correlation: stocks and inflation", "correlations", "stockInflation", false
      "Correlation: bonds and inflation", "correlations", "bondInflation", false ]

let private setNode (name: string) : JsonNode =
    setsJson.Value.["sets"].AsArray() |> Seq.find (fun s -> s.["name"].GetValue<string>() = name)

let private itemNode (set: JsonNode) (group: string) (item: string) : JsonNode = set.[group].[item]

let private numbersIn (text: string) : float list =
    Regex.Matches(text.Replace('−', '-'), @"-?\d+(\.\d+)?") |> Seq.map (fun m -> float m.Value) |> Seq.toList

let private setTableRows (name: string) (html: string) : Map<string, string list> =
    let t = html |> sectionOf "used" |> chunk "h4" name |> tablesOf |> List.head
    t.rows |> List.map (fun r -> r.Head, r.Tail) |> Map.ofList

[<Fact>]
let ``REQ-MC-14.7 the report prints every value of every Assumption Set in the Run with its set's source and date`` () =
    // Expected from the Assumption Sets data file read as JSON: each value, a rate as a percentage, each stated
    // convention, and each set's source with its date (Historical: its period). The stock–bond correlation is left
    // out: the configuration overrides it, so the Run never uses a set's own (the next name).
    let html = storedRun () |> write
    let used = html |> sectionOf "used"
    let problems =
        setNames
        |> List.collect (fun name ->
            let set = setNode name
            let rows = setTableRows name html
            let note = used |> chunk "h4" name |> paragraphsOf |> List.head
            let source = set.["source"].GetValue<string>()
            let dates =
                match set.["asOf"] with
                | null -> [ set.["period"].["from"].GetValue<string>(); set.["period"].["to"].GetValue<string>() ]
                | asOf -> [ asOf.GetValue<string>() ]
            let noteProblems =
                (source :: dates) |> List.filter (fun s -> not (note.Contains s)) |> List.map (fun s -> name, "source note", s)
            let itemProblems =
                setItems
                |> List.filter (fun (label, _, _, _) -> label <> "Correlation: stocks and bonds")
                |> List.collect (fun (label, group, item, isRate) ->
                    let node = itemNode set group item
                    let value = node.["value"].GetValue<float>()
                    let shown = if isRate then value * 100.0 else value
                    let cells = rows.TryFind label |> Option.defaultValue []
                    let numbers = cells |> List.collect numbersIn
                    let valueShown = numbers |> List.exists (fun x -> abs (x - shown) < 1e-9)
                    let convention =
                        match node.["convention"] with
                        | null -> true
                        | c -> cells |> List.exists (fun cell -> cell.Contains $"({c.GetValue<string>().ToLowerInvariant()})")
                    if valueShown && convention then [] else [ name, label, string shown ])
            noteProblems @ itemProblems)
    Assert.Equal<(string * string * string) list>([], problems)

[<Fact>]
let ``REQ-MC-14.7 a correlation the configuration overrode is printed at the overriding value the Run used, not the published one`` () =
    // The configuration's correlations, −0.3 and +0.3, override every set's published stock–bond correlation
    // (Vanguard 0.03, J.P. Morgan 0.30, BlackRock −0.06, Historical 0.03). Each set's stock–bond row gives, as used,
    // the two overriding values.
    let html = storedRun () |> write
    let usedValues = setNames |> List.map (fun name -> name, (setTableRows name html).["Correlation: stocks and bonds"].Head |> numbersIn)
    Assert.Equal<(string * float list) list>(setNames |> List.map (fun name -> name, [ -0.3; 0.3 ]), usedValues)

[<Fact>]
let ``REQ-MC-14.7 REQ-MC-14.8 a filled stock–bond correlation the configuration overrode is listed as filled at the overriding values the Run used, not the filled one`` () =
    // Vanguard's stock–bond correlation is filled from Historical (0.03); the configuration's −0.3 and +0.3 replace it.
    let html = storedRun () |> write
    let t = html |> sectionOf "filled" |> tableWithHeader "Filled from"
    let row = t.rows |> List.find (fun r -> r.[0] = "Vanguard" && r.[1] = "Correlation: stocks and bonds")
    Assert.Equal<float list>([ -0.3; 0.3 ], numbersIn row.[2])

// =============================================================================
// REQ-MC-14.8 — values filled and assumptions
// =============================================================================

let private householdWith (accounts: StartState.InvestmentAccount list) : HouseholdConfig.HouseholdConfig =
    match StartState.create Exemplar.asOf Exemplar.persons accounts Exemplar.cashAccounts Exemplar.liabilities Exemplar.properties with
    | Error problems -> failwith $"{problems}"
    | Ok s -> Exemplar.json () |> MonteCarloHouseholdConverters.readHouseholdConfig s |> orFail

let private writeWith (household: HouseholdConfig.HouseholdConfig) =
    { reportOf (storedRun ()) with household = household } |> MonteCarloReportWriter.write

let private gaps (html: string) : Map<string, string> =
    let t = html |> sectionOf "filled" |> chunk "h3" "Gaps in what was read from your books" |> tablesOf |> List.head
    t.rows |> List.map (fun r -> r.[0], r.[1]) |> Map.ofList

let private gapNamed (prefix: string) (gaps: Map<string, string>) =
    gaps |> Map.toList |> List.find (fun (label, _) -> label.StartsWith prefix) |> snd

let private withoutSnapshot = "Accounts with no snapshot"
let private withoutBasis = "Roth accounts with no contribution basis"

[<Fact>]
let ``REQ-MC-14.8 an active Investment Account counted at zero for want of a snapshot on or before the as-of date is named in the report`` () =
    // The exemplar with the spouse's IRA active but with no snapshot on or before the as-of date.
    let accounts =
        Exemplar.investmentAccounts
        |> List.map (fun a -> if a.accountName = "Example Spouse IRA" then { a with snapshotDate = None; lines = [] } else a)
    let html = householdWith accounts |> writeWith
    Assert.Equal("Example Spouse IRA", gaps html |> gapNamed withoutSnapshot)

[<Fact>]
let ``REQ-MC-14.8 a Roth account whose contribution basis was absent from the Start State is named in the report as given a zero contribution basis`` () =
    // The exemplar's spouse's Roth IRA has no contribution basis; the other two Roth accounts have one.
    let html = storedRun () |> write
    Assert.Equal("Example Spouse Roth IRA", gaps html |> gapNamed withoutBasis)

let private filledRows (html: string) : (string * string * string) list =
    let t = html |> sectionOf "filled" |> tableWithHeader "Filled from"
    t.rows |> List.map (fun r -> r.[0], r.[1], r.[3])

[<Fact>]
let ``REQ-MC-14.8 an Assumption Set value filled from another set is named in the report with the set it was filled from`` () =
    // From the Assumption Sets data file: Vanguard's inflation persistence and its three correlations are filled from
    // Historical; J.P. Morgan's persistence from Historical; BlackRock's inflation rate and volatility from Vanguard, its
    // persistence and its stock–inflation and bond–inflation correlations from Historical.
    let html = storedRun () |> write
    let fromSets = filledRows html |> List.filter (fun (_, _, from) -> setNames |> List.contains from)
    Assert.Equal<(string * string * string) list>(
        [ "Vanguard", "Inflation persistence", "Historical"
          "Vanguard", "Correlation: stocks and bonds", "Historical"
          "Vanguard", "Correlation: stocks and inflation", "Historical"
          "Vanguard", "Correlation: bonds and inflation", "Historical"
          "J.P. Morgan", "Inflation persistence", "Historical"
          "BlackRock", "Inflation rate", "Vanguard"
          "BlackRock", "Inflation volatility", "Vanguard"
          "BlackRock", "Inflation persistence", "Historical"
          "BlackRock", "Correlation: stocks and inflation", "Historical"
          "BlackRock", "Correlation: bonds and inflation", "Historical" ],
        fromSets)

[<Fact>]
let ``REQ-MC-14.8 an Assumption Set value filled from an outside source is named in the report with that source`` () =
    // The three forecast sets' income yields are filled from current published yields: stocks from S&P's factsheet,
    // bonds from the AGG product page.
    let sp = "S&P Dow Jones Indices, S&P 500 monthly factsheet"
    let agg = "iShares Core U.S. Aggregate Bond ETF (AGG) product page"
    let html = storedRun () |> write
    let outside = filledRows html |> List.filter (fun (_, _, from) -> not (setNames |> List.contains from))
    Assert.Equal<(string * string * string) list>(
        [ "Vanguard", "Stocks: income yield", sp
          "Vanguard", "Bonds: income yield", agg
          "J.P. Morgan", "Stocks: income yield", sp
          "J.P. Morgan", "Bonds: income yield", agg
          "BlackRock", "Stocks: income yield", sp
          "BlackRock", "Bonds: income yield", agg ],
        outside)

let private assumptionRows (html: string) : string list =
    let t = html |> sectionOf "filled" |> tableWithHeader "Row"
    t.rows |> List.map (fun r -> r.[1])

[<Fact>]
let ``REQ-MC-14.8 every rules data row marked as an assumption in the rules data version the Run used is named in the report`` () =
    // The rules data marks as "not checked": the rounding of the elective deferral, the two catch-ups and the Roth
    // catch-up wage threshold (section 3), and the linear rise of the ACA applicable percentage within a band (9.2).
    let rows = storedRun () |> write |> assumptionRows
    Assert.Equal<string list>(
        [ "limits.electiveDeferral"; "limits.catchUp50"; "limits.catchUp60to63"; "limits.rothCatchUpWageThreshold" ],
        rows |> List.filter (fun r -> r.StartsWith "limits."))
    Assert.Equal(1, rows |> List.filter (fun r -> r.Contains "applicable percentage") |> List.length)
    Assert.Equal(5, rows.Length)

[<Fact>]
let ``REQ-MC-14.8 a Start State with every account's snapshot and every Roth account's contribution basis present has no filled value named in the report`` () =
    // The exemplar with the spouse's Roth IRA given a contribution basis: every account has a snapshot and every Roth
    // account a basis.
    let accounts =
        Exemplar.investmentAccounts
        |> List.map (fun a -> if a.accountName = "Example Spouse Roth IRA" then { a with contributionBasis = Some(usd 12000.0) } else a)
    let g = householdWith accounts |> writeWith |> gaps
    Assert.Equal<string list>([ "none"; "none" ], [ gapNamed withoutSnapshot g; gapNamed withoutBasis g ])

[<Fact>]
let ``REQ-MC-14.8 a rules data row not marked as an assumption is not named as an assumption`` () =
    // The self-only HSA limit is checked against its source (section 3).
    let rows = storedRun () |> write |> assumptionRows
    Assert.DoesNotContain("limits.hsa.selfOnly", rows)

[<Fact>]
let ``REQ-MC-14.8 an Assumption Set value taken from the set itself is not named as filled`` () =
    // Every value the data file gives with no "filled from" (e.g. every value of Historical, and Vanguard's stock
    // return) is absent from the filled values.
    let html = storedRun () |> write
    let filled = filledRows html |> List.map (fun (set, label, _) -> set, label) |> Set.ofList
    let ownValues =
        setNames
        |> List.collect (fun name ->
            let set = setNode name
            setItems
            |> List.filter (fun (_, group, item, _) -> isNull (itemNode set group item).["filledFrom"])
            |> List.map (fun (label, _, _, _) -> name, label))
    Assert.Equal<(string * string) list>([], ownValues |> List.filter filled.Contains)
    Assert.Contains(("Vanguard", "Stocks: expected return"), ownValues)

[<Fact>]
let ``REQ-MC-2.8 REQ-MC-14.8 the report names each Investment Account left out of the Portfolio because none of its owners is the primary Person or the spouse`` () =
    // The exemplar with a custodial brokerage owned only by the household's child.
    let custodial: StartState.InvestmentAccount =
        { accountName = "Example Custodial Brokerage"
          taxTreatment = StartState.TaxTreatment.Taxable
          owners = [ "Riley Example" ]
          snapshotDate = Some(LocalDate(2026, 11, 30))
          contributionBasis = None
          lines =
            [ { securityName = "Example Total Market Index Fund"
                benchmark = Some "Example US Total Market"
                investmentType = Some "Equity Fund"
                quantity = 40.0
                marketValue = usd 5000.0
                reportedCostBasis = Some(usd 4000.0)
                lots = [] } ] }
    let html = householdWith (Exemplar.investmentAccounts @ [ custodial ]) |> writeWith
    Assert.Equal("Example Custodial Brokerage", gaps html |> gapNamed "Accounts left out")

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-14.7 the report's Run facts give, for each Assumption Set, the plans left unsettled out of all plans and the Lives that had one`` () =
    let counts (set: string) (lives: int64) (withOne: int64) (plans: int64) (unsettled: int64) : StoredUnsettledPlans.UnsettledPlans =
        { runId = runId
          assumptionSet = set
          lives = lives
          livesWithUnsettledPlan = withOne
          plans = plans
          unsettledPlans = unsettled }
    let stored =
        { storedRun () with
            unsettledPlans = [ counts "Historical" 7370L 0L 294288L 0L; counts "Vanguard" 27787L 1L 1108672L 1L ] }
    let html = write stored
    let row =
        html
        |> sectionOf "used"
        |> tablesOf
        |> List.collect (fun t -> t.headers :: t.rows)
        |> List.tryFind (fun r -> r.Head = "Unsettled plans")
        |> Option.defaultWith (fun () -> failwith "the Run facts have no Unsettled plans row")
    Assert.Equal<string list>(
        [ "Unsettled plans"
          "Historical: 0 of 294,288 plans, in 0 of 7,370 Lives; Vanguard: 1 of 1,108,672 plans, in 1 of 27,787 Lives" ],
        row)

// ----- more money never worse (REQ-MC-12.14) -----

/// A stored grid point with its Lives and counts.
let private measuredPointOf
    (scopeId: Guid)
    (candidate: Month.Month)
    (search: SearchKind)
    (amount: float)
    (lives: int)
    (bankrupt: int)
    (stressFree: int)
    : StoredGridPoint.GridPoint =
    { scopeId = scopeId
      candidate = candidate
      search = search
      amountToday = usd amount
      passed = false
      decidedBy = ByCounts
      livesEvaluated = lives
      bankruptCount = bankrupt
      stressFreeCount = stressFree
      bankruptLives = None
      stressFreeLives = None }

/// A stored grid point holding each Life's outcome: Life n bankrupt when `bankrupt n`, Stress-free when `stressFree n`.
let private outcomePointOf
    (scopeId: Guid)
    (candidate: Month.Month)
    (search: SearchKind)
    (amount: float)
    (lives: int)
    (bankrupt: int -> bool)
    (stressFree: int -> bool)
    : StoredGridPoint.GridPoint =
    let b = Array.init lives (fun i -> bankrupt (i + 1))
    let sf = Array.init lives (fun i -> stressFree (i + 1))
    { measuredPointOf scopeId candidate search amount lives (b |> Array.filter id |> Array.length) (sf |> Array.filter id |> Array.length) with
        bankruptLives = Some(LifeBits.ofArray b)
        stressFreeLives = Some(LifeBits.ofArray sf) }

/// The report written from stored grid points, the wrong-way steps read from them as the report's reading does.
let private writeWithGridPoints (points: StoredGridPoint.GridPoint list) : string =
    let wrongWay = points |> ``convert [GridPoint list] to [WrongWayStepAt list]`` mainScopes |> orFail
    { reportOf (storedRun ()) with wrongWaySteps = wrongWay; perLifeOutcomes = perLifeOutcomesHeld points } |> MonteCarloReportWriter.write

// A step that stays within noise: Vanguard, −0.3, July 2030, Total: bankrupt 50 → 55 of 1,000 (se 0.0068920 and
// 0.0072094, twice the difference's 0.0199474 > 0.005); Stress-free 850 → 840 (se 0.0112916 and 0.0115931, twice the
// difference's 0.0323666 > 0.01).
let private withinNoise =
    // Held per Life, the Lives changing both ways: bankrupt Lives 1 to 50 at $1,400,000 and 51 to 105 at $1,425,000
    // (55 rise, 50 fall: d = 0.005, the mean of the squares 0.105, paired se √((0.105 − 0.000025) / 1000) = 0.0102457,
    // twice it 0.0204914 > 0.005); Stress-free Lives 51 to 900 and 106 to 945 (45 rise, 55 fall: d = −0.01, paired se
    // √((0.1 − 0.0001) / 1000) = 0.0099950, twice it 0.0199900 > 0.01).
    let v = scopeIdOf Main rules deciding corr1
    [ outcomePointOf v c1 TotalSearch 1400000.0 1000 (fun n -> n <= 50) (fun n -> n > 50 && n <= 900)
      outcomePointOf v c1 TotalSearch 1425000.0 1000 (fun n -> n > 50 && n <= 105) (fun n -> n > 105 && n <= 945) ]

[<Fact>]
let ``REQ-MC-12.14 the Run's report names every wrong-way pair with its candidate, Assumption Set, correlation value, Future set, search, the two grid amounts, both shares and their standard errors, and the difference and its standard error`` () =
    let check = Check()
    // Two wrong-way pairs, in two scopes, among stored grid points (each holding its Lives' outcomes) that also hold a
    // pair within noise:
    // - Vanguard, −0.3, July 2030, Available: bankrupt Lives 1 to 40 → 1 to 80 of 1,000 at $100,000 → $125,000
    //   (Stress-free Lives 81 to 930 at both): shares' se √(0.04 × 0.96 / 1000) = 0.0061968 and √(0.08 × 0.92 / 1000) =
    //   0.0085790; d = 0.04, paired se √((0.04 − 0.0016) / 1000) = 0.0061968, twice it < 0.04.
    // - J.P. Morgan, +0.3, August 2030, Total: at $1,000,000 bankrupt Lives 1 to 30 and Stress-free 31 to 930 of 1,000;
    //   at $1,025,000 (decided after 400 Lives) bankrupt 1 to 12 and Stress-free 13 to 312. Shares 0.9 (se 0.0094868)
    //   and 0.75 (se √(0.75 × 0.25 / 400) = 0.0216506). Paired over Lives 1 to 400: Stress-free falls Lives 313 to 400
    //   (88) and rises Lives 13 to 30 (18): d = −0.175, the mean of the squares 0.265, se = √((0.265 − 0.030625) / 400)
    //   = 0.0242061.
    let v = scopeIdOf Main rules deciding corr1
    let j = scopeIdOf Main rules jpm corr2
    let points =
        [ outcomePointOf v c1 AvailableSearch 100000.0 1000 (fun n -> n <= 40) (fun n -> n > 80 && n <= 930)
          outcomePointOf v c1 AvailableSearch 125000.0 1000 (fun n -> n <= 80) (fun n -> n > 80 && n <= 930)
          outcomePointOf j c2 TotalSearch 1000000.0 1000 (fun n -> n <= 30) (fun n -> n > 30 && n <= 930)
          outcomePointOf j c2 TotalSearch 1025000.0 400 (fun n -> n <= 12) (fun n -> n > 12 && n <= 312) ]
        @ withinNoise
    let section = writeWithGridPoints points |> sectionOf "more-money"
    let rows = (section |> tableWithHeader "Lower amount").rows |> List.sort
    check.Equal(
        "the wrong-way pairs' rows",
        [ [ "2030-07"; "Main 2027.1 Vanguard"; "Available"; "-0.3"; "ran out of money (rose)"; "$100,000"; "0.0400 (0.0062)"; "$125,000"; "0.0800 (0.0086)"; "0.0400 (0.0062)" ]
          [ "2030-08"; "Main 2027.1 J.P. Morgan"; "Total"; "0.3"; "stress-free (fell)"; "$1,000,000"; "0.9000 (0.0095)"; "$1,025,000"; "0.7500 (0.0217)"; "-0.1750 (0.0242)" ] ]
        |> List.sort,
        rows)
    // The Future set the pairs were found on (the grid is searched on the validation set, REQ-MC-12.6): named in the
    // section, as each pair's Future set.
    let text = textOf section
    check.True($"the section does not name the Future set: {text}", text.Contains("validation", StringComparison.OrdinalIgnoreCase))

[<Fact>]
let ``REQ-MC-12.14 the Run's report names no wrong-way step when every share moves the right way or within two standard errors of the difference`` () =
    // The within-noise step above, and a right-way one: Vanguard, −0.3, July 2030, Available: bankrupt 300 → 50 of
    // 1,000 and Stress-free 500 → 850 at $100,000 → $125,000.
    let v = scopeIdOf Main rules deciding corr1
    let points =
        [ outcomePointOf v c1 AvailableSearch 100000.0 1000 (fun n -> n <= 300) (fun n -> n > 300 && n <= 800)
          outcomePointOf v c1 AvailableSearch 125000.0 1000 (fun n -> n <= 50) (fun n -> n > 50 && n <= 900) ]
        @ withinNoise
    let section = writeWithGridPoints points |> sectionOf "more-money"
    Assert.Equal<string list>(
        // Every pair, not only neighbours (F4-3): "on no pair of amounts".
        [ "More money never made a month worse: on no pair of amounts did the share running out of money rise, or the stress-free share fall, by more than sampling noise (two standard errors of the difference)." ],
        paragraphsOf section)
    Assert.Equal<Table list>([], tablesOf section)

[<Fact>]
let ``REQ-MC-12.14 the Run's report says its wrong-way check used the independent error when the stored Run holds no per-Life outcomes, and says nothing of it when it holds them`` () =
    let check = Check()
    // The within-noise pair, its points once without their Lives' outcomes (as stored before they were kept) and once
    // with them.
    let without = withinNoise |> List.map (fun p -> { p with bankruptLives = None; stressFreeLives = None })
    let saysIndependent (points: StoredGridPoint.GridPoint list) =
        writeWithGridPoints points |> sectionOf "more-money" |> paragraphsOf |> List.exists (fun p -> p.Contains "independent standard error")
    check.True("the report without per-Life outcomes says the independent error was used", saysIndependent without)
    check.True("the report with per-Life outcomes says nothing of the independent error", not (saysIndependent withinNoise))

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.4 a candidate with only its Available Requirement unreachable is reported with that Requirement unreachable at the Available ceiling, naming the ceiling, beside its Total Requirement amount`` () =
    let check = Check()
    // The exemplar with an Available ceiling of $3,000,000 (the ceiling $5,000,000). The deciding set's August 2030:
    // the Available Requirement unreachable, the Total $1,350,000.
    let json =
        let root = JsonNode.Parse(Exemplar.json ())
        root.["test"].["availableCeiling"] <- JsonValue.Create 3000000
        root.ToJsonString()
    let stored = { storedRun () with requirements = baseRequirements |> withPair deciding c2 None (Some 1350000.0) }
    let html = writeStoredConfigured stored json
    let summary = requirementCells "Vanguard (deciding)" html |> List.find (fun (m, _, _) -> m = "Aug 2030")
    check.Equal("the summary row", ("Aug 2030", "unreachable at $3,000,000", "$1,350,000"), summary)
    let rows = measurementRows "Vanguard (deciding)" "Aug 2030" html
    let availableRow = rows |> List.find (fun r -> r.[0] = "Available") |> String.concat " "
    check.True($"the Available row names the Available ceiling: {availableRow}", availableRow.Contains "Available ceiling" && availableRow.Contains "$3,000,000")
    check.True("the Total Requirement is measured at its amount", rows |> List.exists (fun r -> r.[0] = "Total" && r.[1] = "$1,350,000"))

[<Fact>]
let ``REQ-MC-14.7 grid bands and an Available ceiling the configuration omitted are printed at their defaults, marked default`` () =
    let check = Check()
    // The exemplar without test.gridBands and test.availableCeiling: the default bands ($25,000 steps to $1,000,000,
    // then $50,000) and the Available ceiling at the ceiling, $5,000,000.
    let p = writeConfigured (configurationWithout [ [ "test"; "gridBands" ]; [ "test"; "availableCeiling" ] ]) |> parameters
    check.Equal("the grid bands", "$25,000 steps up to $1,000,000, then $50,000 steps to the ceiling (default)", p.["Grid bands"])
    check.Equal("the Available ceiling", "$5,000,000 (default)", p.["Available search's ceiling"])
    // Given (bands of $10,000 to $200,000, then $100,000; an Available ceiling of $3,000,000), neither is marked.
    let given =
        let root = JsonNode.Parse(Exemplar.json ())
        root.["test"].["gridBands"] <- JsonNode.Parse """[ { "step": 10000, "upTo": 200000 }, { "step": 100000, "upTo": null } ]"""
        root.["test"].["availableCeiling"] <- JsonValue.Create 3000000
        root.ToJsonString()
    let q = writeConfigured given |> parameters
    check.Equal("the grid bands given", "$10,000 steps up to $200,000, then $100,000 steps to the ceiling", q.["Grid bands"])
    check.Equal("the Available ceiling given", "$3,000,000", q.["Available search's ceiling"])

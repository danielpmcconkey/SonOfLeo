module Ui.InterfaceBridge.ReportWriters.MonteCarloReportWriter

open System
open System.Globalization
open System.Net
open System.Text.Json
open System.Text.Json.Nodes
open NodaTime
open NodaTime.Text
open App.Utility.IAppError
open App.Utility.Result
open App.Utility.File
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloResultsConverters
open Ui.InterfaceBridge.ReportVisualizationAssets.HtmlComponents
open Ui.InterfaceBridge.ReportVisualizationAssets.BaseCssDeclarations
open Ui.InterfaceBridge.ReportVisualizationAssets.ReportHeader

module StoredRunHeader = Business.FinancialServices.MonteCarloResults.Run
module StoredScope = Business.FinancialServices.MonteCarloResults.RunScope
module StoredProjectionLife = Business.FinancialServices.MonteCarloResults.ProjectionLife
module StoredSplit = Business.FinancialServices.MonteCarloResults.ProjectedSplit
module StoredRequirement = Business.FinancialServices.MonteCarloResults.Requirement
module StoredMeasure = Business.FinancialServices.MonteCarloResults.RequirementMeasure
module StoredReplay = Business.FinancialServices.MonteCarloResults.ReplayResult
module StoredRetirementLife = Business.FinancialServices.MonteCarloResults.RetirementLife
module StoredPresentPosition = Business.FinancialServices.MonteCarloResults.PresentPosition
module StoredUnsettledPlans = Business.FinancialServices.MonteCarloResults.UnsettledPlans
module StoredPositionCheck = Business.FinancialServices.MonteCarloResults.PositionCheck
module StoredHouseholdPath = Business.FinancialServices.MonteCarloResults.HouseholdPath

// ----- formatting -----

let private invariant = CultureInfo.InvariantCulture

let private encode (text: string) = WebUtility.HtmlEncode text

let private dollars (amount: float) : string =
    let rounded = Math.Round(amount, MidpointRounding.AwayFromZero)
    let magnitude = (abs rounded).ToString("#,0", invariant)
    if rounded < 0.0 then $"−${magnitude}" else $"${magnitude}"

let private today (amount: float<usdToday>) = dollars (float amount)

let private axisDollars (amount: float) : string =
    if amount = 0.0 then "$0"
    elif abs amount >= 1e6 then "$" + (amount / 1e6).ToString("0.##", invariant) + "M"
    elif abs amount >= 1e3 then "$" + (amount / 1e3).ToString("0.#", invariant) + "k"
    else dollars amount

let private percent (share: float) = (share * 100.0).ToString("0.0", invariant) + "%"

let private percentPrecise (share: float) = (share * 100.0).ToString("0.###", invariant) + "%"

let private plusMinus (standardError: float) = "± " + (standardError * 100.0).ToString("0.0", invariant)

let private number (value: float) = value.ToString("0.####", invariant)

let private count (value: int) = value.ToString("#,0", invariant)

let private count64 (value: int64) = value.ToString("#,0", invariant)

let private oneDecimal (value: float) = value.ToString("0.0", invariant)

let private twoDecimals (value: float) = value.ToString("0.00", invariant)

let private years (value: float) = if value = 1.0 then "1 year" else $"{number value} years"

let private coordinate (value: float) = value.ToString("0.#", invariant)

let private monthNames = [| "Jan"; "Feb"; "Mar"; "Apr"; "May"; "Jun"; "Jul"; "Aug"; "Sep"; "Oct"; "Nov"; "Dec" |]

let private monthText (month: Month.Month) = $"{monthNames.[Month.monthOfYear month - 1]} {Month.year month}"

let private dateText (date: LocalDate) = LocalDatePattern.Iso.Format date

let private instantPattern = InstantPattern.CreateWithInvariantCulture "uuuu-MM-dd HH:mm 'UTC'"

let private instantText (instant: Instant) = instantPattern.Format instant

let private yesNo (flag: bool) = if flag then "yes" else "no"

let private passMark = "<span class=\"pass\">✓ passes</span>"

let private failMark = "<span class=\"fail\">✗ fails</span>"

let private passOrFail (passed: bool) = if passed then passMark else failMark

let private unreachableText = "<span class=\"unreach\">unreachable</span>"

let private correlationText (correlation: float) = correlation.ToString("+0.##;−0.##;0", invariant)

let private futureSetText (futureSet: FutureSetId) =
    match futureSet with
    | Training -> "training"
    | Validation -> "validation"
    | Test -> "test"

// ----- HTML pieces -----

let private section (id: string) (title: string) (body: string) =
    $"<section class=\"mc\" id=\"{id}\"><h2>{encode title}</h2>{body}</section>"

let private paragraph (html: string) = $"<p>{html}</p>"

let private note (html: string) = $"<p class=\"note\">{html}</p>"

let private bullets (items: string list) =
    let lines = items |> List.map (fun item -> $"<li>{item}</li>") |> String.concat ""
    $"<ul>{lines}</ul>"

let private details (summary: string) (body: string) = $"<details><summary>{summary}</summary>{body}</details>"

let private table (cssClass: string) (headers: string list) (rows: string list list) =
    let head = headers |> List.map (fun h -> $"<th>{h}</th>") |> String.concat ""
    let body =
        rows
        |> List.map (fun cells ->
            "<tr>" + (cells |> List.map (fun c -> if c.StartsWith "<td" then c else $"<td>{c}</td>") |> String.concat "") + "</tr>")
        |> String.concat ""
    $"<table class=\"{cssClass}\"><thead><tr>{head}</tr></thead><tbody>{body}</tbody></table>"

let private keyValueTable (rows: (string * string) list) =
    table "kv" [ "Item"; "Value" ] (rows |> List.map (fun (label, value) -> [ encode label; value ]))

// ----- the Run as the report sees it -----

type private Group =
    { kind: ScopeKind
      rulesVersion: string
      assumptionSet: string }

type private View =
    { report: MonteCarloReport
      run: StoredRunHeader.Run
      configuration: Configuration
      deciding: string
      currentRules: string
      correlations: float list
      firstCorrelation: float
      candidates: Month.Month list
      primaryName: string
      primaryBirth: LocalDate
      testLives: int
      requirements: Map<RequirementKey, StoredRequirement.Requirement>
      measures: Map<RequirementKey * float * FutureSetId, StoredMeasure.RequirementMeasure>
      replays: Map<RequirementKey, StoredReplay.ReplayResult list>
      failing: Map<RequirementKey * float, float<usdToday> list> }

let private keyOf (view: View) (group: Group) (candidate: Month.Month) (search: SearchKind) : RequirementKey =
    { runId = view.run.runId
      kind = group.kind
      rulesVersion = group.rulesVersion
      assumptionSet = group.assumptionSet
      candidate = candidate
      search = search }

let private mainGroup (view: View) (assumptionSet: string) =
    { kind = Main; rulesVersion = view.currentRules; assumptionSet = assumptionSet }

let private decidingGroup (view: View) = mainGroup view view.deciding

let private requirementAmount (view: View) (key: RequirementKey) : float<usdToday> option =
    view.requirements.TryFind key |> Option.bind (fun (r: StoredRequirement.Requirement) -> r.amountToday)

/// The ceiling a search runs to: the Available ceiling for the Available search, the grid ceiling for the Total.
let private ceilingOf (view: View) (search: SearchKind) : float<usdToday> =
    let t = view.configuration.test
    match search with
    | AvailableSearch -> HouseholdConfig.availableCeilingOf t
    | TotalSearch -> t.gridCeiling

let private requirementText (view: View) (key: RequirementKey) : string =
    match view.requirements.TryFind key with
    | None -> "—"
    | Some { amountToday = Some amount } -> today amount
    | Some _ -> $"{unreachableText} <span class=\"muted\">at {today (ceilingOf view key.search)}</span>"

let private ageMonthsAt (birth: LocalDate) (month: Month.Month) : int =
    Month.monthsFrom (Month.ofDate birth) month - (if birth.Day > 1 then 1 else 0)

let private ageText (months: int) = $"{months / 12}y {months % 12}m"

let private ageAt (view: View) (month: Month.Month) = ageText (ageMonthsAt view.primaryBirth month)

let private candidateText (view: View) (month: Month.Month) =
    $"<b>{monthText month}</b> <span class=\"muted\">(age {ageAt view month})</span>"

let private decidingScopeIds (view: View) : Set<Guid> =
    view.report.stored.scopes
    |> List.filter (fun (s: StoredScope.RunScope) ->
        s.kind = Main
        && s.assumptionSet = view.deciding
        && s.rulesVersion = view.currentRules
        && s.correlation = view.firstCorrelation)
    |> List.map _.scopeId
    |> Set.ofList

// The deciding set's test-set Projection Lives under the first correlation, in Life order.
let private decidingTestLives (view: View) : StoredProjectionLife.ProjectionLife list =
    let scopeIds = decidingScopeIds view
    view.report.stored.projectionLives
    |> List.filter (fun (life: StoredProjectionLife.ProjectionLife) -> scopeIds.Contains life.scopeId && life.futureSet = Test)
    |> List.sortBy _.n

let private positionAt (month: Month.Month) (life: StoredProjectionLife.ProjectionLife) : (float * float) option =
    let index = Month.monthsFrom life.firstCandidate month
    if index >= 0 && index < life.availableToday.Length && index < life.countableToday.Length then
        Some(float life.availableToday.[index], float life.countableToday.[index])
    else
        None

let private meetsAt (view: View) (month: Month.Month) (available: float) (countable: float) : bool =
    let group = decidingGroup view
    match requirementAmount view (keyOf view group month AvailableSearch), requirementAmount view (keyOf view group month TotalSearch) with
    | Some availableRequirement, Some totalRequirement -> available >= float availableRequirement && countable >= float totalRequirement
    | _ -> false

let private householdPathRows (view: View) =
    view.report.stored.householdPath |> List.sortBy (fun (p: StoredHouseholdPath.HouseholdPath) -> Month.index p.candidate)

let private crossedBy (view: View) (numerator: int) (denominator: int) : Month.Month option =
    householdPathRows view
    |> List.tryFind (fun p ->
        if view.testLives > 0 then
            let crossed = int (Math.Round(p.shareCrossed * float view.testLives))
            crossed * denominator >= numerator * view.testLives
        else
            p.shareCrossed * float denominator >= float numerator)
    |> Option.map _.candidate

type private ChartChoice =
    | HalfCrossed of Month.Month
    | LatestReachable of Month.Month
    | NoneReachable

let private chartChoice (view: View) : ChartChoice =
    let reachableTotal (month: Month.Month) = requirementAmount view (keyOf view (decidingGroup view) month TotalSearch)
    match crossedBy view 1 2 with
    | Some month when (reachableTotal month).IsSome -> HalfCrossed month
    | _ ->
        match view.candidates |> List.rev |> List.tryFind (fun m -> (reachableTotal m).IsSome) with
        | Some month -> LatestReachable month
        | None -> NoneReachable

let private groupLabel (view: View) (group: Group) : string =
    match group.kind with
    | Main when group.assumptionSet = view.deciding -> $"{encode group.assumptionSet} (deciding)"
    | Main -> encode group.assumptionSet
    | ScheduledSocialSecurity -> "Social Security paid as scheduled"
    | SpouseIncome -> "Spouse's income included"
    | AlternateRules -> $"Alternate rules {encode group.rulesVersion}"
    | ParameterUncertainty -> "Parameter uncertainty on"

let private sensitivityGroups (view: View) : Group list =
    let present =
        view.report.stored.requirements
        |> List.map (fun (r: StoredRequirement.Requirement) ->
            { kind = r.key.kind; rulesVersion = r.key.rulesVersion; assumptionSet = r.key.assumptionSet })
        |> List.filter (fun g -> g.kind <> Main && g.assumptionSet = view.deciding)
        |> List.distinct
    let alternateOrder = view.run.alternateRules |> List.map _.version
    let rank (group: Group) =
        match group.kind with
        | Main -> 0, 0
        | ScheduledSocialSecurity -> 1, 0
        | SpouseIncome -> 2, 0
        | AlternateRules ->
            3,
            (alternateOrder |> List.tryFindIndex ((=) group.rulesVersion) |> Option.defaultValue alternateOrder.Length)
        | ParameterUncertainty -> 4, 0
    present |> List.sortBy (fun g -> rank g, g.rulesVersion)

let private mainGroups (view: View) : Group list =
    let others = view.configuration.test.assumptionSets |> List.filter ((<>) view.deciding)
    (view.deciding :: others) |> List.map (mainGroup view)

let private projectedSplit (view: View) (group: Group) (month: Month.Month) : StoredSplit.ProjectedSplit option =
    let find (kind: ScopeKind) =
        view.report.stored.projectedSplits
        |> List.tryFind (fun (s: StoredSplit.ProjectedSplit) ->
            s.kind = kind && s.rulesVersion = group.rulesVersion && s.assumptionSet = group.assumptionSet && s.candidate = month)
    match find group.kind, group.kind with
    | Some split, _ -> Some split
    | None, (ScheduledSocialSecurity | SpouseIncome) -> find Main
    | None, _ -> None

// ----- charts: inline SVG, no script; each mark's figures in a <title>, and every chart has a table view -----

type private Axis =
    { left: float
      top: float
      width: float
      height: float
      count: int
      yMax: float
      tickStep: float }

let private chartWidth = 1000.0

let private xAt (axis: Axis) (i: int) =
    if axis.count <= 1 then axis.left + axis.width / 2.0
    else axis.left + axis.width * float i / float (axis.count - 1)

let private yAt (axis: Axis) (value: float) =
    let clamped = max 0.0 (min axis.yMax value)
    axis.top + axis.height * (1.0 - clamped / axis.yMax)

// A round tick step giving about five gridlines, and the axis top as a whole number of steps.
let private niceScale (value: float) : float * float =
    if not (value > 0.0) then
        1.0, 0.2
    else
        let raw = value / 5.0
        let magnitude = Math.Pow(10.0, floor (Math.Log10 raw))
        let step = [ 1.0; 2.0; 2.5; 5.0; 10.0 ] |> List.map ((*) magnitude) |> List.find (fun c -> c >= raw)
        ceil (value / step - 1e-9) * step, step

// Contiguous index runs where present is true.
let private runs (present: bool[]) : (int * int) list =
    let rec scan (i: int) (start: int option) (acc: (int * int) list) =
        if i = present.Length then
            match start with
            | Some s -> (s, i - 1) :: acc
            | None -> acc
        else
            match present.[i], start with
            | true, None -> scan (i + 1) (Some i) acc
            | false, Some s -> scan (i + 1) None ((s, i - 1) :: acc)
            | _ -> scan (i + 1) start acc
    scan 0 None [] |> List.rev

let private bandSvg (axis: Axis) (cssClass: string) (band: (float * float) option[]) : string =
    runs (band |> Array.map Option.isSome)
    |> List.map (fun (first, last) ->
        if first = last then
            let low, high = band.[first].Value
            let x = xAt axis first
            $"<rect class=\"{cssClass}\" x=\"{coordinate (x - 4.0)}\" y=\"{coordinate (yAt axis high)}\" width=\"8\" height=\"{coordinate (yAt axis low - yAt axis high)}\" />"
        else
            let upper = [ first..last ] |> List.map (fun i -> $"{coordinate (xAt axis i)},{coordinate (yAt axis (snd band.[i].Value))}")
            let lower = [ last .. -1 .. first ] |> List.map (fun i -> $"{coordinate (xAt axis i)},{coordinate (yAt axis (fst band.[i].Value))}")
            let points = (upper @ lower) |> String.concat " "
            $"<polygon class=\"{cssClass}\" points=\"{points}\" />")
    |> String.concat ""

let private lineSvg (axis: Axis) (cssClass: string) (values: float option[]) : string =
    runs (values |> Array.map Option.isSome)
    |> List.map (fun (first, last) ->
        if first = last then
            $"<circle class=\"{cssClass}-dot\" cx=\"{coordinate (xAt axis first)}\" cy=\"{coordinate (yAt axis values.[first].Value)}\" r=\"4\" />"
        else
            let points = [ first..last ] |> List.map (fun i -> $"{coordinate (xAt axis i)},{coordinate (yAt axis values.[i].Value)}") |> String.concat " "
            $"<polyline class=\"{cssClass}\" points=\"{points}\" />")
    |> String.concat ""

let private columnEdges (axis: Axis) (i: int) : float * float =
    let step = if axis.count <= 1 then axis.width else axis.width / float (axis.count - 1)
    let x = xAt axis i
    max axis.left (x - step / 2.0), min (axis.left + axis.width) (x + step / 2.0)

let private shadedColumnsSvg (axis: Axis) (shaded: bool[]) : string =
    shaded
    |> Array.mapi (fun i isShaded ->
        if isShaded then
            let x0, x1 = columnEdges axis i
            $"<rect class=\"unreach-col\" x=\"{coordinate x0}\" y=\"{coordinate axis.top}\" width=\"{coordinate (max 1.0 (x1 - x0))}\" height=\"{coordinate axis.height}\" />"
        else
            "")
    |> String.concat ""

let private hitColumnsSvg (axis: Axis) (tips: string[]) : string =
    tips
    |> Array.mapi (fun i tip ->
        let x0, x1 = columnEdges axis i
        $"<rect class=\"hit\" x=\"{coordinate x0}\" y=\"{coordinate axis.top}\" width=\"{coordinate (max 1.0 (x1 - x0))}\" height=\"{coordinate axis.height}\"><title>{encode tip}</title></rect>")
    |> String.concat ""

let private yGridSvg (axis: Axis) (format: float -> string) : string =
    let tickCount = int (Math.Round(axis.yMax / axis.tickStep))
    [ 0..tickCount ]
    |> List.map (fun k ->
        let value = axis.tickStep * float k
        let y = coordinate (yAt axis value)
        $"<line class=\"grid\" x1=\"{coordinate axis.left}\" x2=\"{coordinate (axis.left + axis.width)}\" y1=\"{y}\" y2=\"{y}\" />"
        + $"<text class=\"tick\" x=\"{coordinate (axis.left - 8.0)}\" y=\"{y}\" text-anchor=\"end\" dominant-baseline=\"middle\">{encode (format value)}</text>")
    |> String.concat ""

let private xTicksSvg (axis: Axis) (ticks: (int * string * string) list) : string =
    let bottom = axis.top + axis.height
    ticks
    |> List.map (fun (i, first, second) ->
        let x = coordinate (xAt axis i)
        $"<line class=\"axis\" x1=\"{x}\" x2=\"{x}\" y1=\"{coordinate bottom}\" y2=\"{coordinate (bottom + 5.0)}\" />"
        + $"<text class=\"tick\" x=\"{x}\" y=\"{coordinate (bottom + 18.0)}\" text-anchor=\"middle\">{encode first}</text>"
        + $"<text class=\"tick sub\" x=\"{x}\" y=\"{coordinate (bottom + 32.0)}\" text-anchor=\"middle\">{encode second}</text>")
    |> String.concat ""
    |> fun ticksSvg ->
        ticksSvg
        + $"<line class=\"axis\" x1=\"{coordinate axis.left}\" x2=\"{coordinate (axis.left + axis.width)}\" y1=\"{coordinate bottom}\" y2=\"{coordinate bottom}\" />"

// Ticks at each January (every candidate when there are few), labelled with the year and the primary Person's age.
let private monthTicks (view: View) (months: Month.Month list) : (int * string * string) list =
    let indexed = months |> List.mapi (fun i m -> i, m)
    let chosen =
        if months.Length <= 13 then indexed
        else
            let januaries = indexed |> List.filter (fun (_, m) -> Month.monthOfYear m = 1)
            let every = max 1 ((januaries.Length + 11) / 12)
            januaries |> List.mapi (fun k item -> k, item) |> List.filter (fun (k, _) -> k % every = 0) |> List.map snd
    chosen
    |> List.map (fun (i, m) ->
        let label = if months.Length <= 13 then monthText m else string (Month.year m)
        i, label, $"age {ageMonthsAt view.primaryBirth m / 12}")

type private Panel =
    { title: string
      outer: (float * float) option[]
      inner: (float * float) option[]
      median: float option[]
      requirement: float option[]
      shaded: bool[]
      tips: string[] }

let private panelSvg (axis: Axis) (ticks: (int * string * string) list) (panel: Panel) : string =
    $"<text class=\"panel-title\" x=\"{coordinate axis.left}\" y=\"{coordinate (axis.top - 12.0)}\">{encode panel.title}</text>"
    + shadedColumnsSvg axis panel.shaded
    + yGridSvg axis axisDollars
    + bandSvg axis "band-outer" panel.outer
    + bandSvg axis "band-inner" panel.inner
    + lineSvg axis "median" panel.median
    + lineSvg axis "requirement" panel.requirement
    + xTicksSvg axis ticks
    + hitColumnsSvg axis panel.tips

let private panelsSvg (label: string) (count: int) (ticks: (int * string * string) list) (panels: Panel list) : string =
    let panelHeight = 260.0
    let panelSpacing = 340.0
    let top = 34.0
    let largestOf (p: Panel) =
        (p.outer |> Array.choose id |> Array.map snd |> Array.toList)
        @ (p.requirement |> Array.choose id |> Array.toList)
        @ (p.median |> Array.choose id |> Array.toList)
        |> List.fold max 0.0
    let height = top + panelSpacing * float panels.Length - 20.0
    let body =
        panels
        |> List.mapi (fun k panel ->
            let yMax, tickStep = niceScale (largestOf panel)
            let axis =
                { left = 84.0
                  top = top + panelSpacing * float k
                  width = chartWidth - 84.0 - 24.0
                  height = panelHeight
                  count = count
                  yMax = yMax
                  tickStep = tickStep }
            panelSvg axis ticks panel)
        |> String.concat ""
    $"<svg class=\"chart\" viewBox=\"0 0 {coordinate chartWidth} {coordinate height}\" role=\"img\" aria-label=\"{encode label}\">{body}</svg>"

let private legend (items: (string * string) list) : string =
    let swatch (kind: string) =
        match kind with
        | "requirement" -> "<svg aria-hidden=\"true\" width=\"30\" height=\"12\"><line class=\"requirement\" x1=\"1\" x2=\"29\" y1=\"6\" y2=\"6\" /></svg>"
        | "median" -> "<svg aria-hidden=\"true\" width=\"30\" height=\"12\"><line class=\"median\" x1=\"1\" x2=\"29\" y1=\"6\" y2=\"6\" /></svg>"
        | "path" -> "<svg aria-hidden=\"true\" width=\"30\" height=\"12\"><line class=\"path\" x1=\"1\" x2=\"29\" y1=\"6\" y2=\"6\" /></svg>"
        | "milestone" -> "<svg aria-hidden=\"true\" width=\"14\" height=\"14\"><circle class=\"milestone\" cx=\"7\" cy=\"7\" r=\"5\" /></svg>"
        | other -> $"<svg aria-hidden=\"true\" width=\"18\" height=\"12\"><rect class=\"{other}\" x=\"0\" y=\"0\" width=\"18\" height=\"12\" rx=\"2\" /></svg>"
    let keys = items |> List.map (fun (kind, text) -> $"<span class=\"key\">{swatch kind}{text}</span>") |> String.concat ""
    $"<div class=\"legend\">{keys}</div>"

let private percentileLevels = [ 0.10; 0.25; 0.50; 0.75; 0.90 ]

let private fivePercentiles (values: float list) : float option list =
    percentileLevels |> List.map (fun p -> Percentile.inclusive p values)

let private fiveText (values: float option list) =
    values |> List.map (fun v -> v |> Option.map dollars |> Option.defaultValue "—")

let private bandsOf (five: float option list[]) =
    let pair (a: int) (b: int) (five: float option list) =
        match five.[a], five.[b] with
        | Some low, Some high -> Some(low, high)
        | _ -> None
    five |> Array.map (pair 0 4), five |> Array.map (pair 1 3), five |> Array.map (fun f -> f.[2])

// ----- sections -----

// How the Requirement was found: a Run before the search bisected the grid tested every amount on it.
let private searchText (view: View) : string =
    if ModelVersion.testedEveryGridAmount view.run.modelVersion then
        "This Run tested every amount on the grid; the Requirement is the least amount from which every larger amount on the grid passed."
    else
        let confirmed =
            match view.configuration.test.confirmationCount with
            | 0 -> "No amount above it was tested to confirm it."
            | 1 -> "The grid amount directly above it was then tested to confirm it, unless that is the ceiling; if it failed, the search went on above it."
            | n -> $"Up to {n} grid amounts directly above it, as many as lie below the ceiling, were then tested to confirm it; if one failed, the search went on above it."
        $"Each search tests the grid's ceiling, then halves the grid between the largest amount known to fail and the smallest known to pass until it finds the least passing amount. {confirmed} Amounts the search did not test have no figures. Each correlation is searched on its own, so the one that needs less may first be tried at the Requirement in the measurement; if it misses a threshold there on the validation futures, the measurement says so."

let private howToRead (view: View) : string =
    let t = view.configuration.test
    let horizon = view.configuration.horizonAge
    let correlationsText = view.correlations |> List.map correlationText |> String.concat " and "
    section
        "how-to-read"
        "How to read this report"
        (bullets
            [ "<b>Every amount is in today's dollars</b>: dollars of the as-of date. A simulated future's amounts are shrunk by that future's own inflation, so they compare directly with what you hold now."
              $"<b>A candidate month</b> is a month in which {encode view.primaryName} might stop work for good. The test tries every month from {monthText (List.head view.candidates)} to {monthText (List.last view.candidates)}."
              "<b>Available funds</b> are what you could withdraw in that month with no early-withdrawal penalty: household cash, the brokerage, Roth IRA contributions, the last employer plan from the year you turn 55 (when the plan allows it), and every account once its owner is 59½. <b>Countable wealth</b> is every investment account and household cash, except the HSA."
              "<b>The Requirement</b> for a month has two figures: the <b>Available Requirement</b> (how much must be reachable then) and the <b>Total Requirement</b> (how much you need in all). Meeting both means retiring that month passes the test. A month that fails at the grid's ceiling is <b>unreachable</b>."
              $"<b>How the Requirement is found.</b> {searchText view} A tested amount that failed above one that passed is listed with the measurements."
              $"<b>Passing</b> means: across {count t.lives} simulated futures, at most {percent t.maxFailureRate} run out of money before age {horizon} (\"ran out\", or bankrupt), at least {percent t.minStressFreeShare} are stress-free, and every historical replay passes. It is checked under both stock–bond correlations ({correlationsText}), and the larger amount is the Requirement."
              $"<b>Stress-free</b>: never ran out, never had to sell stocks while they were more than {percent t.drawdownDepth} below their peak, and the Funded Ratio (what you hold against what you still need to spend) never fell below {number t.fundedRatioMinimum}."
              "<b>Validation and test futures.</b> The Requirement is found on one batch of simulated futures (validation) and rechecked on a fresh batch it never saw (test). Each share has a standard error (±, in percentage points); a test figure is flagged only when it misses its threshold by more than two of them."
              $"<b>Forecasts</b> (Assumption Sets) are published long-run return forecasts. The curve uses the one your configuration names as deciding, <b>{encode view.deciding}</b>; the others are shown beside it." ])

let private summarySection (view: View) : string =
    let group = decidingGroup view
    let reachable (month: Month.Month) =
        (requirementAmount view (keyOf view group month AvailableSearch)).IsSome
        && (requirementAmount view (keyOf view group month TotalSearch)).IsSome
    let reachableMonths = view.candidates |> List.filter reachable
    let reachableLine =
        match reachableMonths with
        | [] -> $"Under the {encode view.deciding} forecast <b>no month tested has a Requirement</b>: none passes even with {today view.configuration.test.gridCeiling}."
        | first :: _ when reachableMonths.Length = view.candidates.Length ->
            $"Under the {encode view.deciding} forecast every month tested has a Requirement, from {candidateText view first} on."
        | first :: _ ->
            $"Under the {encode view.deciding} forecast the first month with a Requirement is {candidateText view first}; {view.candidates.Length - reachableMonths.Length} of the {view.candidates.Length} months tested are unreachable."
    let milestone (label: string) (numerator: int) (denominator: int) =
        match crossedBy view numerator denominator with
        | Some month -> $"{label} by {candidateText view month}"
        | None -> $"{label} not within the months tested"
    let pathLine =
        "Your money, growing as it is projected to, gets over the line in "
        + ([ milestone "a quarter of the futures" 1 4; milestone "half" 1 2; milestone "three quarters" 3 4 ] |> String.concat "; ")
        + "."
    let positionLine =
        let checks = view.report.stored.positionChecks |> List.sortBy (fun (c: StoredPositionCheck.PositionCheck) -> Month.index c.candidate)
        match checks |> List.tryFind _.meets with
        | Some check -> $"With no further growth or saving, what you hold today already meets the Requirement for retiring in {candidateText view check.candidate}."
        | None -> "With no further growth or saving, what you hold today does not yet meet the Requirement for any month tested."
    let presentLine =
        let rows =
            view.report.stored.presentPositions
            |> List.filter (fun (p: StoredPresentPosition.PresentPosition) -> p.assumptionSet = view.deciding)
        match rows with
        | [] -> "The test of retiring next month as you stand did not run (next month is not a candidate)."
        | _ ->
            let passedAll = rows |> List.forall _.passed
            $"Retiring next month exactly as you stand {passOrFail passedAll} under the {encode view.deciding} forecast (every correlation, validation and test)."
    section "summary" "The short answer" (bullets [ reachableLine; pathLine; positionLine; presentLine ])

let private curveSection (view: View) : string =
    let group = decidingGroup view
    let lives = decidingTestLives view
    let months = view.candidates
    let fiveAt (pick: float * float -> float) (month: Month.Month) =
        lives |> List.choose (positionAt month) |> List.map pick |> fivePercentiles
    let availableFive = months |> List.map (fiveAt fst) |> Array.ofList
    let countableFive = months |> List.map (fiveAt snd) |> Array.ofList
    let availableRequirement = months |> List.map (fun m -> requirementAmount view (keyOf view group m AvailableSearch) |> Option.map float) |> Array.ofList
    let totalRequirement = months |> List.map (fun m -> requirementAmount view (keyOf view group m TotalSearch) |> Option.map float) |> Array.ofList
    // Each panel is shaded where its own search found no Requirement.
    let unreachable (search: SearchKind) =
        months
        |> List.map (fun m ->
            match view.requirements.TryFind(keyOf view group m search) with
            | Some r -> r.amountToday.IsNone
            | None -> false)
        |> Array.ofList
    let tip (requirementName: string) (requirement: float option[]) (five: float option list[]) (i: int) =
        let req = requirement.[i] |> Option.map dollars |> Option.defaultValue "unreachable"
        let p = fiveText five.[i]
        $"{monthText months.[i]} (age {ageAt view months.[i]})\n{requirementName}: {req}\nSimulated futures: 10th {p.[0]} · 25th {p.[1]} · median {p.[2]} · 75th {p.[3]} · 90th {p.[4]}"
    let panel (title: string) (search: SearchKind) (requirementName: string) (requirement: float option[]) (five: float option list[]) =
        let outer, inner, median = bandsOf five
        { title = title
          outer = outer
          inner = inner
          median = median
          requirement = requirement
          shaded = unreachable search
          tips = Array.init months.Length (tip requirementName requirement five) }
    let svg =
        panelsSvg
            "The Requirement against your projected money, by candidate retirement month, in today's dollars"
            months.Length
            (monthTicks view months)
            [ panel "Money you could reach (available funds) against the Available Requirement, today's dollars" AvailableSearch "Available Requirement" availableRequirement availableFive
              panel "All countable wealth against the Total Requirement, today's dollars" TotalSearch "Total Requirement" totalRequirement countableFive ]
    let legendHtml =
        legend
            [ "requirement", "Requirement (the line to clear)"
              "median", "Your money, middle future (median)"
              "band-inner", "Middle half of futures (25th–75th percentile)"
              "band-outer", "8 in 10 futures (10th–90th percentile)"
              "unreach-col", "No Requirement (unreachable)" ]
    let tableRows =
        months
        |> List.mapi (fun i m ->
            [ candidateText view m
              requirementText view (keyOf view group m AvailableSearch) ]
            @ fiveText availableFive.[i]
            @ [ requirementText view (keyOf view group m TotalSearch) ]
            @ fiveText countableFive.[i])
    let numbers =
        table
            "num"
            [ "Month"; "Available Requirement"; "Available 10th"; "25th"; "Median"; "75th"; "90th"; "Total Requirement"; "Countable 10th"; "25th"; "Median"; "75th"; "90th" ]
            tableRows
    section
        "curve"
        "The curve: what you need against what you are likely to have"
        (paragraph
            $"For each month you might retire (along the bottom, with {encode view.primaryName}'s age), the black line is how much you need then under the {encode view.deciding} forecast. The blue bands are where your own money is projected to be by then, across {count lives.Length} simulated futures (the test set, first correlation), if you keep working until that month. Where the black line runs inside or below the bands, many futures already have enough. Hover over the chart for each month's figures."
         + legendHtml
         + svg
         + details "Show the numbers" numbers)

let private pathSection (view: View) : string =
    let rows = householdPathRows view
    let months = rows |> List.map _.candidate
    let shares = rows |> List.map _.shareCrossed |> Array.ofList
    let body =
        if rows.IsEmpty then
            paragraph "The Run stored no household path."
        else
            let axis =
                { left = 84.0
                  top = 20.0
                  width = chartWidth - 84.0 - 24.0
                  height = 240.0
                  count = months.Length
                  yMax = 1.0
                  tickStep = 0.25 }
            let grid =
                [ 0..4 ]
                |> List.map (fun k ->
                    let value = float k / 4.0
                    let y = coordinate (yAt axis value)
                    $"<line class=\"grid\" x1=\"{coordinate axis.left}\" x2=\"{coordinate (axis.left + axis.width)}\" y1=\"{y}\" y2=\"{y}\" />"
                    + $"<text class=\"tick\" x=\"{coordinate (axis.left - 8.0)}\" y=\"{y}\" text-anchor=\"end\" dominant-baseline=\"middle\">{k * 25}%%</text>")
                |> String.concat ""
            let step =
                shares
                |> Array.mapi (fun i share ->
                    let x = coordinate (xAt axis i)
                    let y = coordinate (yAt axis share)
                    if i = 0 then $"M{x},{y}" else $"H{x}V{y}")
                |> String.concat ""
            let area =
                $"<path class=\"path-area\" d=\"{step}V{coordinate (yAt axis 0.0)}H{coordinate (xAt axis 0)}Z\" />"
            let markers =
                [ "Quarter", 1, 4; "Half", 1, 2; "Three quarters", 3, 4 ]
                |> List.choose (fun (label, numerator, denominator) ->
                    crossedBy view numerator denominator
                    |> Option.bind (fun m -> months |> List.tryFindIndex ((=) m) |> Option.map (fun i -> label, i, m)))
                |> List.map (fun (label, i, m) ->
                    let x = xAt axis i
                    let y = yAt axis shares.[i]
                    let anchor = if x < axis.left + axis.width * 0.25 then "start" else "end"
                    let dx = if anchor = "end" then -10.0 else 10.0
                    $"<circle class=\"milestone\" cx=\"{coordinate x}\" cy=\"{coordinate y}\" r=\"5\" />"
                    + $"<text class=\"milestone-label\" x=\"{coordinate (x + dx)}\" y=\"{coordinate (y - 8.0)}\" text-anchor=\"{anchor}\">{encode label}: {encode (monthText m)}</text>")
                |> String.concat ""
            let tips =
                rows |> List.map (fun p -> $"{monthText p.candidate} (age {ageAt view p.candidate})\nOver the line by then: {percent p.shareCrossed} of futures") |> Array.ofList
            let svg =
                $"<svg class=\"chart\" viewBox=\"0 0 {coordinate chartWidth} 300\" role=\"img\" aria-label=\"Share of simulated futures over the line, by month\">"
                + grid
                + area
                + $"<path class=\"path\" d=\"{step}\" />"
                + markers
                + xTicksSvg axis (monthTicks view months)
                + hitColumnsSvg axis tips
                + "</svg>"
            let milestones =
                [ "A quarter of the futures", 1, 4; "Half of the futures", 1, 2; "Three quarters of the futures", 3, 4 ]
                |> List.map (fun (label, numerator, denominator) ->
                    match crossedBy view numerator denominator with
                    | Some month -> [ label; candidateText view month ]
                    | None -> [ label; "not within the months tested" ])
            let numbers =
                table "num" [ "Month"; "Share of futures over the line" ] (rows |> List.map (fun p -> [ candidateText view p.candidate; percent p.shareCrossed ]))
            paragraph
                "Each simulated future of your working years crosses the line in the first month where both its available funds and its countable wealth meet that month's Requirement. The line shows the share of futures that have crossed by each month: your chance of being able to stop by then."
            + legend [ "path", "Share of futures over the line"; "milestone", "When a quarter, half and three quarters have crossed" ]
            + svg
            + table "num" [ "Over the line"; "By" ] milestones
            + details "Show the numbers" numbers
    section "path" "Your path to the line" body

let private positionSection (view: View) : string =
    let group = decidingGroup view
    let checks = view.report.stored.positionChecks |> List.sortBy (fun (c: StoredPositionCheck.PositionCheck) -> Month.index c.candidate)
    let earliest =
        match checks |> List.tryFind _.meets with
        | Some check -> $"What you hold today, with no growth and no further saving, already meets the Requirement for retiring in {candidateText view check.candidate}."
        | None -> "What you hold today, with no growth and no further saving, does not yet meet the Requirement for any month tested."
    let positionRows =
        checks
        |> List.map (fun c ->
            [ candidateText view c.candidate
              today c.availableToday
              requirementText view (keyOf view group c.candidate AvailableSearch)
              today c.countableToday
              requirementText view (keyOf view group c.candidate TotalSearch)
              (if c.meets then "<span class=\"pass\">✓ meets</span>" else "no") ])
    let positionTable =
        details
            "Show each month"
            (note "Your available funds change from month to month only because accounts unlock as their owners age (55 for the last employer plan, 59½ for everything)."
             + table "num" [ "Month"; "Your available funds"; "Available Requirement"; "Your countable wealth"; "Total Requirement"; "Meets both?" ] positionRows)
    let present =
        let rows =
            view.report.stored.presentPositions
            |> List.sortBy (fun (p: StoredPresentPosition.PresentPosition) ->
                (if p.assumptionSet = view.deciding then 0 else 1),
                (view.configuration.test.assumptionSets |> List.tryFindIndex ((=) p.assumptionSet) |> Option.defaultValue 99),
                (view.correlations |> List.tryFindIndex ((=) p.correlation) |> Option.defaultValue 9),
                (match p.futureSet with
                 | Validation -> 0
                 | Test -> 1
                 | Training -> 2))
        match rows with
        | [] ->
            paragraph "The first of the month after the as-of date is not a candidate month, so the test of retiring then, as you stand, did not run."
        | _ ->
            let nextMonth = Month.ofDate view.run.asOfDate |> Month.addMonths 1
            paragraph
                $"<b>Retiring in {monthText nextMonth}, exactly as you stand.</b> Every simulated future starts from its own projected position, with nothing rescaled. It passes or fails by the same rule as the Requirement."
            + table
                "num"
                [ "Forecast"; "Correlation"; "Futures"; "Ran out of money"; "Stress-free"; "Historical replays"; "Result" ]
                (rows
                 |> List.map (fun p ->
                     [ encode p.assumptionSet
                       correlationText p.correlation
                       futureSetText p.futureSet
                       percent p.bankruptShare
                       percent p.stressFreeShare
                       (if p.replaysPassed then "all pass" else "<span class=\"fail\">✗ a replay fails</span>")
                       passOrFail p.passed ]))
    section "position" "Where you stand today" (paragraph earliest + positionTable + present)

let private retirementSection (view: View) : string =
    let choice = chartChoice view
    let chartFor (month: Month.Month) (intro: string) =
        let lives =
            let scopeIds = decidingScopeIds view
            view.report.stored.retirementLives
            |> List.filter (fun (l: StoredRetirementLife.RetirementLife) ->
                l.purpose = TotalRequirementChart && l.candidate = month && scopeIds.Contains l.scopeId && l.futureSet = Test)
            |> List.sortBy _.n
        let requirement = requirementAmount view (keyOf view (decidingGroup view) month TotalSearch)
        if lives.IsEmpty then
            paragraph intro + paragraph "The Run stored no Lives for this chart."
        else
            let years =
                lives |> List.collect (fun l -> l.yearEnds |> List.map _.year) |> List.distinct |> List.sort
            let valueAt (life: StoredRetirementLife.RetirementLife) (year: int) : float =
                let bankruptByThen =
                    life.bankruptcy |> Option.exists (fun b -> Month.year b.month <= year)
                if bankruptByThen then
                    0.0
                else
                    match life.yearEnds |> List.tryFind (fun y -> y.year = year) with
                    | Some record when record.cumulativeInflation > 0.0 -> float record.countableWealth / record.cumulativeInflation
                    | _ -> 0.0
            let five = years |> List.map (fun year -> lives |> List.map (fun l -> valueAt l year) |> fivePercentiles) |> Array.ofList
            let ranOut = years |> List.map (fun year -> lives |> List.filter (fun l -> l.bankruptcy |> Option.exists (fun b -> Month.year b.month <= year)) |> List.length) |> Array.ofList
            let birthYear = view.primaryBirth.Year
            let outer, inner, median = bandsOf five
            let tips =
                years
                |> List.mapi (fun i year ->
                    let p = fiveText five.[i]
                    $"End of {year} (age {year - birthYear})\nCountable wealth: 10th {p.[0]} · 25th {p.[1]} · median {p.[2]} · 75th {p.[3]} · 90th {p.[4]}\nRan out by then: {ranOut.[i]} of {lives.Length}")
                |> Array.ofList
            let ticks =
                let every = max 1 ((years.Length + 11) / 12)
                years |> List.mapi (fun i year -> i, string year, $"age {year - birthYear}") |> List.filter (fun (i, _, _) -> i % every = 0)
            let svg =
                panelsSvg
                    "Countable wealth at each year end in one retirement"
                    years.Length
                    ticks
                    [ { title = "Countable wealth at each year end, today's dollars"
                        outer = outer
                        inner = inner
                        median = median
                        requirement = [||]
                        shaded = Array.create years.Length false
                        tips = tips } ]
            let numbers =
                table
                    "num"
                    [ "Year end"; "Age"; "10th"; "25th"; "Median"; "75th"; "90th"; "Ran out by then" ]
                    (years |> List.mapi (fun i year -> [ string year; string (year - birthYear) ] @ fiveText five.[i] @ [ $"{ranOut.[i]} of {lives.Length}" ]))
            let startText =
                match requirement with
                | Some amount -> $"Each of the {count lives.Length} futures (test set, first correlation) starts with the Total Requirement, {today amount}, split as projected."
                | None -> $"Each of the {count lives.Length} futures (test set, first correlation) starts at that month's Total Requirement."
            paragraph intro
            + paragraph (startText + " A future that runs out of money counts as zero from then on.")
            + legend [ "median", "Middle future (median)"; "band-inner", "Middle half (25th–75th)"; "band-outer", "8 in 10 futures (10th–90th)" ]
            + svg
            + details "Show the numbers" numbers
    let body =
        match choice with
        | HalfCrossed month ->
            chartFor month $"This follows retiring in {candidateText view month}, the month by which half of your projected futures are over the line."
        | LatestReachable month ->
            chartFor
                month
                $"Half of your projected futures never get over the line within the months tested, so this chart follows the latest month that has a Requirement instead: {candidateText view month}."
        | NoneReachable -> paragraph "No month tested has a Requirement under the deciding forecast, so there is no retirement to chart."
    section "one-retirement" "One retirement, year by year" body

// Whether a Requirement's validation shares miss a threshold: possible only under the correlation value whose search did
// not test that amount.
let private validationMisses (view: View) (m: StoredMeasure.RequirementMeasure) : bool =
    let t = view.configuration.test
    let countOf (share: float) = int (Math.Round(share * float t.lives))
    m.futureSet = Validation
    && not (PassRule.passesCounts (PassRule.thresholds t.maxFailureRate t.minStressFreeShare t.lives) (countOf m.bankruptShare) (countOf m.stressFreeShare))

let private measureCells (view: View) (measure: StoredMeasure.RequirementMeasure option) : string list =
    match measure with
    | None -> [ "—"; "—"; "—"; "—" ]
    | Some m ->
        let yearsShort =
            match m.medianYearsShort with
            | None -> "none"
            | Some years -> years.ToString("0.0", invariant) + " yrs"
        let verdict =
            match m.futureSet with
            | Test when m.testFailing -> "<span class=\"fail\">✗ misses by more than 2 SE</span>"
            | Test -> "<span class=\"pass\">✓ within</span>"
            | _ when validationMisses view m -> "<span class=\"fail\">✗ does not pass here</span>"
            | _ -> ""
        [ $"{percent m.bankruptShare} <span class=\"muted\">{plusMinus m.bankruptStandardError}</span>"
          $"{percent m.stressFreeShare} <span class=\"muted\">{plusMinus m.stressFreeStandardError}</span>"
          yearsShort
          verdict ]

let private searchLabel (search: SearchKind) =
    match search with
    | AvailableSearch -> "Available"
    | TotalSearch -> "Total"

let private replayText (replay: StoredReplay.ReplayResult) : string =
    let start = monthText replay.startMonth
    if replay.passed then
        let ratio =
            match replay.fundedRatioAtWindowEnd with
            | FullyFunded -> "fully funded"
            | Ratio value -> $"Funded Ratio {twoDecimals value}"
        $"<span class=\"pass\">✓</span> {start} ({ratio} at window end)"
    else
        match replay.bankruptcy with
        | Some b -> $"<span class=\"fail\">✗</span> {start} (ran out {monthText b.month}, {oneDecimal b.yearsShort} yrs short)"
        | None ->
            let ratio =
                match replay.fundedRatioAtWindowEnd with
                | FullyFunded -> "fully funded"
                | Ratio value -> $"Funded Ratio {twoDecimals value}"
            $"<span class=\"fail\">✗</span> {start} ({ratio} at window end, below the minimum)"

let private candidateMeasurements (view: View) (group: Group) (month: Month.Month) : string =
    let rowsFor (search: SearchKind) =
        let key = keyOf view group month search
        match view.requirements.TryFind key with
        | None -> []
        | Some { amountToday = None; leastPassingByCorrelation = least } ->
            let leastText =
                List.zip (view.correlations |> List.truncate least.Length) (least |> List.truncate view.correlations.Length)
                |> List.map (fun (c, amount) -> $"{correlationText c}: " + (amount |> Option.map today |> Option.defaultValue "none"))
                |> String.concat "; "
            let ceilingName = match search with | AvailableSearch -> "the Available ceiling" | TotalSearch -> "the grid ceiling"
            [ [ searchLabel search; unreachableText; $"<td colspan=\"6\" class=\"left\">Unreachable at {ceilingName}, {today (ceilingOf view search)}: no Requirement at or below that ceiling holds under both correlations. Least passing amount found up to it, by correlation: {leastText}</td>" ] ]
        | Some { amountToday = Some amount } ->
            [ for c in view.correlations do
                  for set in [ Validation; Test ] do
                      [ searchLabel search; today amount; correlationText c; futureSetText set ]
                      @ measureCells view (view.measures.TryFind(key, c, set)) ]
    let rows = rowsFor AvailableSearch @ rowsFor TotalSearch
    let extras =
        [ AvailableSearch; TotalSearch ]
        |> List.collect (fun search ->
            let key = keyOf view group month search
            let replays =
                match view.replays.TryFind key with
                | Some found when not found.IsEmpty ->
                    let sorted = found |> List.sortBy (fun r -> Month.index r.startMonth)
                    let passed = sorted |> List.filter _.passed |> List.length
                    [ $"Historical replays at the {searchLabel search} Requirement ({passed} of {sorted.Length} pass): "
                      + (sorted |> List.map replayText |> String.concat "; ") ]
                | _ -> []
            let failing =
                view.correlations
                |> List.choose (fun c ->
                    view.failing.TryFind(key, c)
                    |> Option.map (fun amounts ->
                        $"In the {searchLabel search} search under correlation {correlationText c}, these tested amounts failed even though a smaller one passed: "
                        + (amounts |> List.map today |> String.concat ", ")))
            replays @ failing)
    $"<h4>{candidateText view month}</h4>"
    + table "num measure" [ "Requirement"; "Amount"; "Correlation"; "Futures"; "Ran out of money (± SE)"; "Stress-free (± SE)"; "Median years short, among those that ran out"; "Test check" ] rows
    + (if extras.IsEmpty then "" else bullets extras)

let private groupBlock (view: View) (group: Group) (openSummary: bool) : string =
    let rows =
        view.candidates
        |> List.map (fun m ->
            let split = projectedSplit view group m
            let testFailing =
                [ AvailableSearch; TotalSearch ]
                |> List.exists (fun search ->
                    view.correlations
                    |> List.exists (fun c ->
                        view.measures.TryFind(keyOf view group m search, c, Test) |> Option.exists _.testFailing))
            let validationMissing =
                [ AvailableSearch; TotalSearch ]
                |> List.exists (fun search ->
                    view.correlations
                    |> List.exists (fun c ->
                        view.measures.TryFind(keyOf view group m search, c, Validation) |> Option.exists (validationMisses view)))
            let failingAbove =
                [ AvailableSearch; TotalSearch ]
                |> List.exists (fun search -> view.correlations |> List.exists (fun c -> view.failing.ContainsKey(keyOf view group m search, c)))
            [ candidateText view m
              requirementText view (keyOf view group m AvailableSearch)
              requirementText view (keyOf view group m TotalSearch)
              split |> Option.map (fun s -> today s.availableToday) |> Option.defaultValue "—"
              split |> Option.map (fun s -> today s.lockedToday) |> Option.defaultValue "—"
              ([ if testFailing then "<span class=\"fail\">✗ a test figure misses</span>"
                 if validationMissing then "<span class=\"fail\">✗ does not pass on the validation futures under one correlation</span>" ]
               |> String.concat "<br>")
              (if failingAbove then "yes" else "") ])
    let summaryTable =
        table
            "num"
            [ "Month"; "Available Requirement"; "Total Requirement"; "Projected: available"; "Projected: locked"; "Test check"; "Failures above a pass" ]
            rows
    let measurements =
        details
            "Show the measurements at each Requirement: shares, standard errors, replays"
            (view.candidates |> List.map (candidateMeasurements view group) |> String.concat "")
    let title = $"<h3>{groupLabel view group}</h3>"
    if openSummary then
        title + summaryTable + measurements
    else
        title + details "Show the Requirements" (summaryTable + measurements)

let private requirementsSection (view: View) : string =
    let groups = mainGroups view
    let intro =
        paragraph
            "One table per forecast, the deciding one first. <b>Projected</b> is the middle simulated future's money at that month (validation set, first correlation), split into what is available and what is still locked; the Requirement's money is tested in the same proportion. <b>Test check</b> flags a month where a share measured on the fresh test futures misses its threshold by more than two standard errors, or where the Requirement does not pass on the validation futures under the correlation whose own search needed less. <b>Failures above a pass</b> marks a month where a larger tested amount failed even though a smaller one passed (a tax or benefit cliff, or a fault in the model); the amounts are listed in the measurements."
    section
        "requirements"
        "Requirements by month, for each forecast"
        (intro + (groups |> List.mapi (fun i g -> groupBlock view g (i = 0)) |> String.concat ""))

let private sensitivitiesSection (view: View) : string =
    let groups = sensitivityGroups view
    let baseline = decidingGroup view
    let cell (group: Group) (month: Month.Month) =
        $"{requirementText view (keyOf view group month AvailableSearch)}<br><span class=\"muted\">{requirementText view (keyOf view group month TotalSearch)}</span>"
    let body =
        if groups.IsEmpty then
            paragraph "The Run stored no sensitivities."
        else
            paragraph
                $"Under the {encode view.deciding} forecast, the Requirement when one thing changes. None of these moves the curve above. Each cell gives the Available Requirement, then the Total Requirement in grey."
            + table
                "num"
                ([ "Month"; "As tested" ] @ (groups |> List.map (groupLabel view)))
                (view.candidates |> List.map (fun m -> [ candidateText view m; cell baseline m ] @ (groups |> List.map (fun g -> cell g m))))
            + (groups |> List.map (fun g -> groupBlock view g false) |> String.concat "")
    section "sensitivities" "What-ifs (sensitivities)" body

let private approximationSection (view: View) : string =
    let lives = decidingTestLives view |> Array.ofList
    let stored =
        view.report.stored.retirementLives
        |> List.filter (fun (l: StoredRetirementLife.RetirementLife) -> l.purpose = ApproximationCheck)
    let rowsAt (month: Month.Month) =
        let atMonth = stored |> List.filter (fun l -> l.candidate = month)
        let positions = lives |> Array.map (positionAt month)
        let ranked =
            if lives.Length > 0 && positions |> Array.forall Option.isSome then
                let wealth = positions |> Array.map (fun p -> snd p.Value)
                [ 10; 50; 90 ] |> List.map (fun p -> p, lives.[PercentileLife.rank p wealth - 1].n)
            else
                atMonth |> List.sortBy (fun l -> float (l.availableToday + l.lockedToday), l.n) |> List.mapi (fun i l -> [ 10; 50; 90 ].[min i 2], l.n)
        ranked
        |> List.choose (fun (p, n) ->
            atMonth
            |> List.tryFind (fun l -> l.n = n)
            |> Option.map (fun life ->
                let available, countable =
                    lives
                    |> Array.tryFind (fun l -> l.n = n)
                    |> Option.bind (positionAt month)
                    |> Option.defaultValue (float life.availableToday, float (life.availableToday + life.lockedToday))
                let meets = meetsAt view month available countable
                let survived = life.bankruptcy.IsNone && life.stressFree
                let ranOut =
                    match life.bankruptcy with
                    | Some b -> $"yes, {oneDecimal b.yearsShort} yrs short"
                    | None -> "no"
                let agreement = if meets = survived then "agree" else "<span class=\"flag\">⚠ disagree</span>"
                meets <> survived,
                [ candidateText view month
                  $"{p}th"
                  dollars available
                  dollars countable
                  yesNo meets
                  ranOut
                  yesNo life.stressFree
                  agreement ]))
    let rows = view.candidates |> List.collect rowsAt
    let disagreements = rows |> List.filter fst |> List.length
    let body =
        if rows.IsEmpty then
            paragraph "The Run stored no Lives for this check."
        else
            paragraph
                "The Requirement is a shortcut: it tests money in the projected proportion of available to locked. To check it, at each month the 10th, 50th and 90th percentile futures of your working years are retired exactly as they stand. They should agree: a future that meets the Requirement should usually come through stress-free, and one that falls short should usually not."
            + paragraph $"<b>{disagreements}</b> of {rows.Length} retirements disagree with the Requirement."
            + details "Show each retirement" (table "num" [ "Month"; "Percentile"; "Available"; "Countable"; "Meets the Requirement"; "Ran out of money"; "Stress-free"; "Agrees?" ] (rows |> List.map snd))
    section "approximation" "Checking the shortcut" body

let private treatmentLabel (treatment: StartState.TaxTreatment) =
    match treatment with
    | StartState.TaxTreatment.Taxable -> "Taxable (brokerage)"
    | StartState.TaxTreatment.TaxDeferred -> "Tax-deferred (employer plans, IRAs)"
    | StartState.TaxTreatment.Roth -> "Roth"
    | StartState.TaxTreatment.Hsa -> "HSA (not countable)"

let private kindLabel (kind: AccountKind) =
    match kind with
    | Brokerage -> "brokerage"
    | EmployerPlan -> "employer plan"
    | Ira -> "IRA"
    | RothIra -> "Roth IRA"
    | RothEmployerPlan -> "Roth employer plan"
    | Hsa -> "HSA"

let private portfolioSection (view: View) : string =
    let household = view.report.household
    let accounts = HouseholdConfig.accounts household
    let ownerText (owner: AccountOwner) =
        match owner with
        | OwnedBy Primary -> (HouseholdConfig.primary household).name
        | OwnedBy Spouse -> (HouseholdConfig.spouse household).name
        | Household -> "joint"
    let value (account: HouseholdAccount) = account.lines |> List.sumBy (fun l -> l.line.marketValue)
    let treatments =
        [ StartState.TaxTreatment.Taxable; StartState.TaxTreatment.TaxDeferred; StartState.TaxTreatment.Roth; StartState.TaxTreatment.Hsa ]
    let rows =
        treatments
        |> List.collect (fun treatment ->
            let inTreatment = accounts |> List.filter (fun a -> a.taxTreatment = treatment)
            if inTreatment.IsEmpty then
                []
            else
                let total = inTreatment |> List.sumBy value
                [ $"<b>{treatmentLabel treatment}</b>"; ""; $"<b>{today total}</b>" ]
                :: (inTreatment
                    |> List.map (fun a ->
                        [ "&nbsp;&nbsp;" + encode a.accountName
                          $"<td class=\"left\">{kindLabel a.kind}, {encode (ownerText a.owner)}</td>"
                          today (value a) ])))
    let cash = HouseholdConfig.householdCashAtStart household
    let invested = accounts |> List.sumBy value
    let hsa = accounts |> List.filter (fun a -> a.taxTreatment = StartState.TaxTreatment.Hsa) |> List.sumBy value
    let total = invested + cash
    let allRows =
        rows
        @ [ [ "<b>Household cash</b>"; "<td class=\"left\">less the debts settled from it at the start</td>"; $"<b>{today cash}</b>" ]
            [ "<b>Portfolio</b>"; ""; $"<b>{today total}</b>" ]
            [ "<b>Countable wealth</b>"; "<td class=\"left\">the Portfolio less the HSA</td>"; $"<b>{today (total - hsa)}</b>" ] ]
    let excluded = HouseholdConfig.excludedAccounts household
    let excludedText =
        if excluded.IsEmpty then ""
        else note ("Left out as not the household's money (no owner is either of you): " + (excluded |> List.map encode |> String.concat ", ") + ".")
    section
        "portfolio"
        "Your portfolio on the as-of date, by tax treatment"
        (paragraph $"As read from your books on {dateText view.run.asOfDate}."
         + table "num" [ "Account"; "Kind and owner"; "Value" ] allRows
         + excludedText)

let private stockBondLabel = "Correlation: stocks and bonds"

let private assumptionItems (set: AssumptionSet.AssumptionSet) : (string * AssumptionSet.AssumptionValue * bool) list =
    [ "Stocks: expected return", set.stocks.expectedReturn, true
      "Stocks: volatility", set.stocks.volatility, true
      "Stocks: income yield", set.stocks.incomeYield, true
      "Bonds: expected return", set.bonds.expectedReturn, true
      "Bonds: volatility", set.bonds.volatility, true
      "Bonds: income yield", set.bonds.incomeYield, true
      "Cash return", set.cashReturn, true
      "Inflation rate", set.inflationRate, true
      "Inflation volatility", set.inflationVolatility, true
      "Inflation persistence", set.inflationPersistence, false
      "Real cash spread", set.realCashSpread, true
      stockBondLabel, set.correlations.stockBond, false
      "Correlation: stocks and inflation", set.correlations.stockInflation, false
      "Correlation: bonds and inflation", set.correlations.bondInflation, false ]

let private assumptionValueText (value: AssumptionSet.AssumptionValue) (isRate: bool) =
    let shown = if isRate then percentPrecise value.value else number value.value
    match value.convention with
    | Some AssumptionSet.Geometric -> shown + " (geometric)"
    | Some AssumptionSet.Arithmetic -> shown + " (arithmetic)"
    | None -> shown

// The value a Run used for an Assumption Set item, and a note when that is not the set's own: every set is run under the
// configuration's stock–bond correlations, never under its own.
let private usedAssumption (view: View) (label: string) (value: AssumptionSet.AssumptionValue) (isRate: bool) : string * string =
    if label = stockBondLabel then
        view.correlations |> List.map correlationText |> String.concat ", ",
        $"The set's own value, {assumptionValueText value isRate}, is not used: the configuration's stock–bond correlations replace it."
    else
        assumptionValueText value isRate, ""

// Every leaf of the configuration as supplied, by its path.
let private configurationLeaves (json: string) : (string * string) list =
    let rec walk (path: string) (element: JsonElement) : (string * string) list =
        match element.ValueKind with
        | JsonValueKind.Object ->
            element.EnumerateObject()
            |> Seq.toList
            |> List.collect (fun p -> walk (if path = "" then p.Name else $"{path}.{p.Name}") p.Value)
        | JsonValueKind.Array ->
            let items = element.EnumerateArray() |> Seq.toList
            if items.IsEmpty then [ path, "(none)" ] else items |> List.mapi (fun i item -> walk $"{path}[{i}]" item) |> List.concat
        | JsonValueKind.String -> [ path, element.GetString() ]
        | JsonValueKind.Null -> [ path, "(not set)" ]
        | _ -> [ path, element.GetRawText() ]
    try
        use document = JsonDocument.Parse json
        walk "" document.RootElement
    with :? JsonException ->
        [ "(configuration)", json ]

// A plan that did not settle within the iteration limit took the least favourable of its last iterations (spec-edits
// CV-1); the household sees how many, per Assumption Set.
let private unsettledPlansText (counts: StoredUnsettledPlans.UnsettledPlans list) : string =
    if counts.IsEmpty then
        "not recorded"
    else
        counts
        |> List.map (fun c ->
            $"{c.assumptionSet}: {count64 c.unsettledPlans} of {count64 c.plans} plans, in {count64 c.livesWithUnsettledPlan} of {count64 c.lives} Lives")
        |> String.concat "; "

let private usedSection (view: View) : string =
    let run = view.run
    let c = view.configuration
    let t = c.test
    let p = c.policy
    let e = c.economy
    let settings = view.report.projectionSettings
    let status =
        match run.status with
        | Running -> "running (not finished)"
        | Ended(RunCompleted, at) -> "completed " + instantText at
        | Ended(RunFailed message, at) -> "failed " + instantText at + ": " + message
    let runRows =
        [ "Run", run.runId.ToString()
          "Started", instantText run.startedAt
          "Status", status
          "As-of date", dateText run.asOfDate
          "Re-run of", (run.rerunOf |> Option.map string |> Option.defaultValue "—")
          "Code version", run.codeVersion
          "Model version", $"{run.modelVersion.major}.{run.modelVersion.minor}"
          "Rules data version", run.rulesDataVersion
          "Alternate rules sets", (if run.alternateRules.IsEmpty then "none" else run.alternateRules |> List.map _.version |> String.concat ", ")
          "Market history version", $"{run.marketHistoryVersion} (SHA-256 {run.marketHistorySha256})"
          "Future sets", (run.futureSets |> List.map (fun f -> $"{futureSetText f.futureSet}: {count f.lives} futures") |> String.concat "; ")
          "Unsettled plans", unsettledPlansText view.report.stored.unsettledPlans
          "Policy", $"{run.policy.policy.name} version {run.policy.policy.version}"
          "Policy parameters", "" ]
        |> List.map (fun (label, value) -> label, encode value)
    let policyParameterText (name: string, value: float) =
        let plain =
            match name with
            | "cashBucketYears" -> Some("Cash bucket", years value)
            | "bondBucketYears" -> Some("Bond bucket", years value)
            | "acaCapMargin" -> Some("ACA cap margin", dollars value)
            | "bracketFillTopRate" -> Some("Bracket the bracket fill reaches", percentPrecise value)
            | "rothConversions" -> Some("Roth conversions", yesNo (value <> 0.0))
            | "rollRothEmployerPlanAtRetirement" -> Some("Roll the Roth employer plan at retirement", yesNo (value <> 0.0))
            | _ -> None
        match plain with
        | Some(label, shown) -> $"{encode label}: {shown} <small class=\"key\">{encode name}</small>"
        | None -> $"{encode name}: {number value}"
    let runRows =
        runRows
        |> List.map (fun (label, value) ->
            if label = "Policy parameters" then
                label,
                (if run.policy.parameters.IsEmpty then "none"
                 else run.policy.parameters |> List.map policyParameterText |> String.concat "; ")
            else
                label, value)
    // The configuration as supplied, to tell a value it set from one the reader filled with a default.
    let supplied =
        try
            Some(JsonNode.Parse run.householdConfig)
        with :? JsonException ->
            None
    let isSupplied (path: string list) =
        let rec find (node: JsonNode) (path: string list) =
            if isNull node then false
            else
                match node, path with
                | _, [] -> true
                | (:? JsonObject as o), name :: rest -> find o.[name] rest
                | _ -> false
        supplied |> Option.exists (fun root -> find root path)
    let defaultMark = " <span class=\"muted\">(default)</span>"
    let orDefault (path: string list) (shown: string) = if isSupplied path then shown else shown + defaultMark
    let configuredOrRules (configured: float option) (used: float) =
        match configured with
        | Some _ -> percentPrecise used
        | None -> percentPrecise used + " <span class=\"muted\">(default: from the rules data)</span>"
    let searchStartText =
        let start = HouseholdConfig.searchStart view.report.household
        match t.searchStart with
        | Some _ -> monthText start
        | None -> monthText start + " <span class=\"muted\">(default: the first month on or after the 55th birthday)</span>"
    let carried = c.carriedFromWorkingLife
    let carriedRow (label: string) (name: string) (amount: float<usd>) =
        label, $"carriedFromWorkingLife.{name}", orDefault [ "carriedFromWorkingLife"; name ] (dollars (float amount))
    let conversionsText =
        if p.rothConversions.IsEmpty then
            "none"
        else
            p.rothConversions |> Map.toList |> List.map (fun (year, amount) -> $"{year}: {dollars (float amount)}") |> String.concat ", "
    let acaHouseholdText =
        let listed =
            c.healthcare.acaTaxHouseholdByYear
            |> Map.toList
            |> List.map (fun (year, size) -> $"{year}: {count size}")
        let fallback = $"{count HouseholdConfig.defaultTaxHouseholdSize} in every year" + (if listed.IsEmpty then "" else " not listed")
        (if listed.IsEmpty then "" else (listed |> String.concat ", ") + "; ") + fallback + defaultMark
    let vestingText =
        match c.employment.grants |> Option.bind _.annual with
        | Some annual -> orDefault [ "employment"; "grants"; "annual"; "vestYears" ] (years (float annual.vestYears))
        | None -> "no annual grant"
    let gridBandsText =
        t.gridBands
        |> List.map (fun band ->
            match band.upTo with
            | Some upTo -> $"{today band.step} steps up to {today upTo}"
            | None -> $"{today band.step} steps to the ceiling")
        |> String.concat ", then "
    let futureEarningsText =
        let shown =
            match c.socialSecurity.primaryFutureEarnings with
            | WageBase -> "the Social Security wage base each year"
            | AmountToday amount -> today amount + " a year"
        orDefault [ "socialSecurity"; "primary"; "futureEarnings" ] shown
    let parameterRows =
        [ "Most futures allowed to run out of money", "test.maxFailureRate", percentPrecise t.maxFailureRate
          "Fewest futures that must be stress-free", "test.minStressFreeShare", percentPrecise t.minStressFreeShare
          "Stock–bond correlations tested", "test.correlations", t.correlations |> List.map correlationText |> String.concat ", "
          "Deciding forecast", "test.decidingAssumptionSet", encode t.decidingAssumptionSet
          "Forecasts run", "test.assumptionSets", t.assumptionSets |> List.map encode |> String.concat ", "
          "First candidate month", "test.searchStart", searchStartText
          "Last candidate month", "test.searchEnd", monthText t.searchEnd
          "Grid bands", "test.gridBands", orDefault [ "test"; "gridBands" ] gridBandsText
          "Grid ceiling (Total search)", "test.gridCeiling", today t.gridCeiling
          "Available search's ceiling", "test.availableCeiling", orDefault [ "test"; "availableCeiling" ] (today (HouseholdConfig.availableCeilingOf t))
          "Amounts tested above the least passing one to confirm it", "test.confirmationCount", (if ModelVersion.testedEveryGridAmount view.run.modelVersion then "not used: this Run tested every amount" else orDefault [ "test"; "confirmationCount" ] (string t.confirmationCount))
          "Simulated futures per set", "test.lives", count t.lives
          "Historical replay start months", "test.replays.startMonths", t.replays.startMonths |> List.map monthText |> String.concat ", "
          "Replay minimum window", "test.replays.minimumWindowYears", years (float t.replays.minimumWindowYears)
          "Real discount rate (Funded Ratio)", "test.realDiscountRate", percentPrecise t.realDiscountRate
          "Tax rate on tax-deferred withdrawals (Funded Ratio)", "test.withdrawalTaxRate", percentPrecise t.withdrawalTaxRate
          "Fall from the stock peak that makes a sale forced", "test.drawdownDepth", percentPrecise t.drawdownDepth
          "Funded Ratio minimum (K)", "test.fundedRatioMinimum", number t.fundedRatioMinimum
          "Fat tails", "test.fatTails", yesNo t.fatTails
          "Fat-tail degrees of freedom", "test.degreesOfFreedom", orDefault [ "test"; "degreesOfFreedom" ] (number t.degreesOfFreedom)
          "Parameter uncertainty, stocks (standard deviation)", "test.parameterUncertaintySd.stocks", percentPrecise t.parameterUncertaintySd.stocks
          "Parameter uncertainty, bonds (standard deviation)", "test.parameterUncertaintySd.bonds", percentPrecise t.parameterUncertaintySd.bonds
          "Inflation at the as-of date", "economy.inflationAtAsOf", percentPrecise e.inflationAtAsOf
          "Chained-CPI gap", "economy.chainedCpiGap", orDefault [ "economy"; "chainedCpiGap" ] (percentPrecise settings.chainedGap)
          "Medical trend over inflation", "economy.medicalTrendOverCpi", configuredOrRules e.medicalTrendOverCpi settings.medicalTrend
          "Real-wage differential", "economy.realWageDifferential", configuredOrRules e.realWageDifferential settings.realWageDifferential
          "Policy", "policy.name", encode p.name
          "Cash bucket", "policy.cashBucketYears", years p.cashBucketYears
          "Bond bucket", "policy.bondBucketYears", years p.bondBucketYears
          "ACA cap margin", "policy.acaCapMargin", dollars (float p.acaCapMargin)
          "Bracket the bracket fill reaches", "policy.bracketFillTopRate", percentPrecise p.bracketFillTopRate
          "Roth conversions", "policy.rothConversions", conversionsText
          "Roll the Roth employer plan at retirement", "policy.rollRothEmployerPlanAtRetirement", yesNo p.rollRothEmployerPlanAtRetirement
          "Take-home rate", "employment.takeHomeRate", percentPrecise c.employment.takeHomeRate
          "Service start with the employer", "employment.serviceStart", dateText c.employment.serviceStart
          "Share of the bonus deferred to the employer plan", "employment.employerPlan.bonusDeferralPercent", orDefault [ "employment"; "employerPlan"; "bonusDeferralPercent" ] (percentPrecise c.employment.employerPlan.bonusDeferralPercent)
          "Years for each annual grant to vest", "employment.grants.annual.vestYears", vestingText
          "Future Social Security earnings of the primary Person", "socialSecurity.primary.futureEarnings", futureEarningsText
          carriedRow "Suspended rental losses carried from working life" "suspendedRentalLosses" carried.suspendedRentalLosses
          carriedRow "Capital loss carried forward from working life" "capitalLossCarryforward" carried.capitalLossCarryforward
          carriedRow "Unreimbursed HSA expenses carried from working life" "hsaUnreimbursedExpenses" carried.hsaUnreimbursedExpenses
          "HSA coverage", "healthcare.hsaCoverage", (match c.healthcare.hsaCoverage with
                                                    | SelfOnly -> "self-only"
                                                    | Family -> "family")
          "Age-21 benchmark marketplace premium (monthly, today's dollars)", "healthcare.benchmarkPremiumAge21Today", today c.healthcare.benchmarkPremiumAge21Today
          "ACA tax household size", "healthcare.acaTaxHouseholdByYear", acaHouseholdText
          "Horizon age", "horizonAge", count c.horizonAge
          "State", "state", encode c.state ]
    let parameterTable =
        table "kv" [ "Item"; "Value" ] (parameterRows |> List.map (fun (label, key, value) -> [ $"{encode label} <small class=\"key\">{encode key}</small>"; value ]))
    let setTables =
        view.report.assumptionSets
        |> List.map (fun set ->
            let period =
                match set.period with
                | Some(first, last) -> $"; period {first} to {last}"
                | None -> ""
            let asOf = set.asOf |> Option.map (fun a -> $"; as of {a}") |> Option.defaultValue ""
            $"<h4>{encode set.name}</h4>"
            + note (encode $"Source: {set.source}{asOf}{period}")
            + table
                "kv"
                [ "Value"; "Used"; "Filled from"; "Note" ]
                (assumptionItems set
                 |> List.map (fun (label, value, isRate) ->
                     let used, usedNote = usedAssumption view label value isRate
                     [ encode label; used; value.filledFrom |> Option.map encode |> Option.defaultValue ""; encode usedNote ])))
        |> String.concat ""
    let leaves = configurationLeaves run.householdConfig
    section
        "used"
        "Everything the Run used"
        (keyValueTable runRows
         + "<h3>Thresholds and parameters</h3>"
         + parameterTable
         + "<h3>Forecasts (Assumption Sets)</h3>"
         + setTables
         + "<h3>The household configuration as supplied</h3>"
         + details "Show every configured value" (table "kv" [ "Item"; "Value" ] (leaves |> List.map (fun (path, value) -> [ encode path; encode value ]))))

let private flagSentences =
    [ "Roth earnings are treated as never qualified: withdrawing them is taxed as ordinary income and is never done before 59½, because the configuration does not record when the five-year clock started."
      "Where a spouse could draw a spousal Social Security benefit, the simulation pays the smaller of two readings of the rule: the rules data's \"larger of own and spousal\", and the statute's own benefit plus the reduced excess."
      "Social Security earnings for the year you retire leave out pre-tax plan and HSA contributions, which understates that year's earnings."
      "The Funded Ratio values healthcare as the current month's cost grown for life: a marketplace premium is assumed to continue past 65 rather than switching to Medicare."
      "Wages earlier in the as-of year, before the as-of date, are assumed paid at the configured salary and bonus."
      "The capital loss carryforward is treated as entirely long-term, which saves the least tax." ]

let private filledSection (view: View) : string =
    let household = view.report.household
    let startState = HouseholdConfig.startState household
    let excluded = HouseholdConfig.excludedAccounts household
    let notExcluded (names: string list) = names |> List.filter (fun n -> not (excluded |> List.contains n))
    let listOrNone (items: string list) = if items.IsEmpty then "none" else items |> List.map encode |> String.concat ", "
    let withoutSnapshot = StartState.accountsWithoutSnapshot startState |> notExcluded
    let withoutBasis = StartState.rothAccountsWithoutContributionBasis startState |> notExcluded
    let withoutLots =
        HouseholdConfig.accounts household
        |> List.filter (fun a -> a.kind = Brokerage)
        |> List.collect (fun a -> a.lines |> List.filter (fun l -> l.line.lots.IsEmpty) |> List.map (fun l -> $"{a.accountName}: {l.line.securityName}"))
    let startStateRows =
        [ "Accounts with no snapshot on or before the as-of date, counted at zero", listOrNone withoutSnapshot
          "Roth accounts with no contribution basis, taken as zero", listOrNone withoutBasis
          "Accounts left out as not the household's money", listOrNone excluded
          "Brokerage holdings with no reported lots, taken as bought on the as-of date (long-term a year later)", listOrNone withoutLots ]
    let filledValues =
        view.report.assumptionSets
        |> List.collect (fun set ->
            assumptionItems set
            |> List.choose (fun (label, value, isRate) ->
                value.filledFrom
                |> Option.map (fun source ->
                    let used, usedNote = usedAssumption view label value isRate
                    let notes = [ value.note |> Option.defaultValue ""; usedNote ] |> List.filter ((<>) "") |> String.concat " "
                    [ encode set.name; encode label; used; encode source; encode notes ])))
    let uncheckedRows (rules: RulesData.RulesData) =
        let version = RulesData.version rules |> Option.defaultValue "(no version)"
        let rows =
            RulesData.rows rules
            |> Array.toList
            |> List.filter (fun r -> not (RulesRow.isChecked r))
            |> List.map (fun r ->
                [ encode version
                  encode (RulesRow.id r)
                  encode (RulesRow.source r)
                  RulesRow.checkedNote r |> Option.map encode |> Option.defaultValue "" ])
        let applicable = (RulesData.tables rules).applicablePercentage
        let interpolation =
            if applicable.interpolationChecked then []
            else
                [ [ encode version
                    "ACA applicable percentage, rising linearly within each band"
                    ""
                    applicable.checkedNote |> Option.map encode |> Option.defaultValue "" ] ]
        rows @ interpolation
    let uncheckedAll = (view.report.rulesData :: view.report.alternateRules) |> List.collect uncheckedRows
    section
        "filled"
        "What was filled in or assumed"
        ("<h3>Gaps in what was read from your books</h3>"
         + keyValueTable startStateRows
         + "<h3>Forecast values filled from another source</h3>"
         + (if filledValues.IsEmpty then paragraph "None: every forecast value was published by its source."
            else table "text" [ "Forecast"; "Value"; "Used"; "Filled from"; "Note" ] filledValues)
         + "<h3>Rules data taken as written but not checked against the source (assumptions)</h3>"
         + (if uncheckedAll.IsEmpty then paragraph "None." else table "text" [ "Rules set"; "Row"; "Source"; "Note" ] uncheckedAll)
         + "<h3>Cautious readings the simulator takes</h3>"
         + paragraph "Where the rules were open or seemed wrong, the simulator takes the reading least favourable to retiring early. Each is a question still open:"
         + bullets flagSentences)

let private statusBanner (view: View) : string =
    match view.run.status with
    | Running -> "<div class=\"banner\">This Run has not finished: what follows may be incomplete.</div>"
    | Ended(RunFailed message, _) -> $"<div class=\"banner\">This Run failed: {encode message}</div>"
    | Ended(RunCompleted, _) -> ""

let private specificCss =
    [ { ordinal = 10
        declarator = "section.mc"
        definition = "margin: 0 0 2.75rem;" }
      { ordinal = 20
        declarator = "section.mc h2"
        definition = "font-size: 1.2rem; font-weight: 600; margin: 0 0 0.75rem; padding-bottom: 0.3rem; border-bottom: 1px solid var(--rule-strong);" }
      { ordinal = 30
        declarator = "section.mc h3"
        definition = "font-size: 1rem; font-weight: 600; margin: 1.5rem 0 0.5rem;" }
      { ordinal = 40
        declarator = "section.mc h4"
        definition = "font-size: 0.9rem; font-weight: 500; margin: 1.2rem 0 0.3rem;" }
      { ordinal = 50
        declarator = "section.mc p, section.mc li"
        definition = "max-width: 62rem;" }
      { ordinal = 60
        declarator = "section.mc li"
        definition = "margin-bottom: 0.35rem;" }
      { ordinal = 70
        declarator = "table"
        definition = "width: 100%; border-collapse: collapse; font-size: 0.85rem; margin: 0.5rem 0 1rem;" }
      { ordinal = 80
        declarator = "th, td"
        definition = "padding: 0.3rem 0.5rem; border-bottom: 1px solid var(--rule); vertical-align: top;" }
      { ordinal = 90
        declarator = "th"
        definition = "color: var(--ink-muted); font-weight: 500; font-size: 0.75rem; text-align: left;" }
      { ordinal = 100
        declarator = "table.num td, table.num th"
        definition = "text-align: right; font-variant-numeric: tabular-nums;" }
      { ordinal = 110
        declarator = "table.num td:first-child, table.num th:first-child, table.kv td, table.kv th, table.text td, table.text th"
        definition = "text-align: left;" }
      { ordinal = 115
        declarator = "table td.left"
        definition = "text-align: left;" }
      { ordinal = 120
        declarator = "table.kv td:first-child"
        definition = "width: 40%; color: var(--ink-muted);" }
      { ordinal = 130
        declarator = ".muted, .note"
        definition = "color: var(--ink-muted);" }
      { ordinal = 140
        declarator = ".note"
        definition = "font-size: 0.85rem;" }
      { ordinal = 145
        declarator = "small.key"
        definition = "color: var(--ink-light); font-size: 0.72rem; font-family: ui-monospace, monospace; margin-left: 0.3rem;" }
      { ordinal = 150
        declarator = ".pass"
        definition = "color: #006c10; font-weight: 500;" }
      { ordinal = 160
        declarator = ".fail, .flag"
        definition = "color: var(--neg); font-weight: 500;" }
      { ordinal = 170
        declarator = ".unreach"
        definition = "color: var(--ink-muted); font-style: italic;" }
      { ordinal = 180
        declarator = "details"
        definition = "margin: 0.5rem 0 1rem;" }
      { ordinal = 190
        declarator = "summary"
        definition = "cursor: pointer; color: var(--ink-muted); font-size: 0.85rem;" }
      { ordinal = 200
        declarator = ".banner"
        definition = "border: 1px solid var(--neg); color: var(--neg); padding: 0.75rem 1rem; margin-bottom: 2rem;" }
      { ordinal = 210
        declarator = "svg.chart"
        definition = "width: 100%; height: auto; display: block; margin: 0.25rem 0 0.5rem;" }
      { ordinal = 220
        declarator = "svg .grid"
        definition = "stroke: var(--rule); stroke-width: 1;" }
      { ordinal = 230
        declarator = "svg .axis"
        definition = "stroke: var(--rule-strong); stroke-width: 1;" }
      { ordinal = 240
        declarator = "svg .tick"
        definition = "fill: var(--ink-muted); font-size: 12px; font-variant-numeric: tabular-nums;" }
      { ordinal = 250
        declarator = "svg .tick.sub"
        definition = "fill: var(--ink-light); font-size: 11px;" }
      { ordinal = 260
        declarator = "svg .panel-title"
        definition = "fill: var(--ink); font-size: 14px; font-weight: 500;" }
      { ordinal = 270
        declarator = ".band-outer"
        definition = "fill: #cce3fd;" }
      { ordinal = 280
        declarator = ".band-inner"
        definition = "fill: #84b9f3;" }
      { ordinal = 290
        declarator = ".median"
        definition = "fill: none; stroke: #1757ac; stroke-width: 2; stroke-linejoin: round;" }
      { ordinal = 300
        declarator = ".median-dot"
        definition = "fill: #1757ac;" }
      { ordinal = 310
        declarator = ".requirement"
        definition = "fill: none; stroke: var(--ink); stroke-width: 2.5; stroke-linejoin: round;" }
      { ordinal = 320
        declarator = ".requirement-dot"
        definition = "fill: var(--ink);" }
      { ordinal = 330
        declarator = ".unreach-col"
        definition = "fill: #e9e6dc;" }
      { ordinal = 340
        declarator = ".path"
        definition = "fill: none; stroke: #257de0; stroke-width: 2;" }
      { ordinal = 350
        declarator = ".path-area"
        definition = "fill: #cce3fd; opacity: 0.6;" }
      { ordinal = 360
        declarator = ".milestone"
        definition = "fill: #1757ac; stroke: var(--panel); stroke-width: 2;" }
      { ordinal = 370
        declarator = ".milestone-label"
        definition = "fill: var(--ink); font-size: 12px; font-weight: 500; paint-order: stroke; stroke: var(--panel); stroke-width: 4px;" }
      { ordinal = 380
        declarator = "svg .hit"
        definition = "fill: transparent;" }
      { ordinal = 390
        declarator = "svg .hit:hover"
        definition = "fill: rgba(26, 26, 26, 0.06);" }
      { ordinal = 400
        declarator = ".legend"
        definition = "display: flex; flex-wrap: wrap; gap: 0.4rem 1.25rem; font-size: 0.8rem; color: var(--ink-muted); margin: 0.5rem 0;" }
      { ordinal = 410
        declarator = ".legend .key"
        definition = "display: inline-flex; align-items: center; gap: 0.4rem;" }
      { ordinal = 420
        declarator = ".legend .key svg .milestone"
        definition = "stroke: none;" } ]

let private viewOf (report: MonteCarloReport) : View =
    let run = report.stored.run
    let configuration = HouseholdConfig.configuration report.household
    let deciding = configuration.test.decidingAssumptionSet
    let correlations = configuration.test.correlations
    let candidates =
        report.stored.requirements
        |> List.filter (fun (r: StoredRequirement.Requirement) ->
            r.key.kind = Main && r.key.assumptionSet = deciding && r.key.rulesVersion = run.rulesDataVersion)
        |> List.map _.key.candidate
        |> List.distinct
        |> List.sortBy Month.index
    let candidates =
        if not candidates.IsEmpty then candidates
        else report.stored.householdPath |> List.map _.candidate |> List.distinct |> List.sortBy Month.index
    let primary = HouseholdConfig.primary report.household
    let requirements = report.stored.requirements |> List.map (fun r -> r.key, r) |> Map.ofList
    { report = report
      run = run
      configuration = configuration
      deciding = deciding
      currentRules = run.rulesDataVersion
      correlations = correlations
      firstCorrelation = correlations |> List.tryHead |> Option.defaultValue 0.0
      candidates = candidates
      primaryName = primary.name
      primaryBirth = primary.birthdate
      testLives = run.futureSets |> List.tryFind (fun f -> f.futureSet = Test) |> Option.map _.lives |> Option.defaultValue 0
      requirements = requirements
      measures = report.stored.requirementMeasures |> List.map (fun m -> (m.requirement, m.correlation, m.futureSet), m) |> Map.ofList
      replays =
        report.stored.replayResults
        |> List.groupBy _.requirement
        |> List.choose (fun (key, replays) ->
            requirements.TryFind key
            |> Option.bind _.amountToday
            |> Option.map (fun amount -> key, replays |> List.filter (fun r -> r.amountToday = amount)))
        |> Map.ofList
      failing = report.failingAbovePassing |> List.map (fun f -> (f.requirement, f.correlation), f.amountsToday) |> Map.ofList }

/// The report as one self-contained HTML document. Reads only the stored Run, so writing it twice gives the same text.
// More money never makes a candidate worse: every pair of a search's tested amounts on which a share moved the wrong way
// beyond sampling noise, from the stored grid points.
let private sanitySection (view: View) : string =
    let steps = view.report.wrongWaySteps
    let method =
        if view.report.perLifeOutcomes then
            ""
        else
            paragraph "This Run was stored without each simulated future's outcome at every amount, so the check compared the two shares with the independent standard error, which names fewer pairs than the paired error."
    let body =
        if steps.IsEmpty then
            method
            + paragraph "More money never made a month worse: on no pair of tested amounts did the share running out of money rise, or the stress-free share fall, by more than sampling noise (two standard errors of the difference)."
        else
            method
            + paragraph
                $"<span class=\"flag\">⚠</span> On <b>{steps.Length}</b> pair(s) of tested amounts, more money gave a worse result by more than sampling noise (two standard errors of the difference, which compares each simulated future at both amounts). A model in which more money makes things worse is suspect; each is listed below. All are on the {futureSetText Validation} futures, the set the search runs on."
            + table
                "num"
                [ "Month"; "Set"; "Search"; "Correlation"; "Share"; "Lower amount"; "Share there (standard error)"; "Higher amount"; "Share there (standard error)"; "Difference (standard error)" ]
                (steps
                 |> List.map (fun w ->
                     let r = w.wrongWayRequirement
                     let st = w.wrongWayStep
                     let shareText (p: float) (se: float) =
                         let f (v: float) = v.ToString("F4", Globalization.CultureInfo.InvariantCulture)
                         $"{f p} ({f se})"
                     [ encode (Month.toString r.candidate)
                       encode $"{scopeKindToString r.kind} {r.rulesVersion} {r.assumptionSet}"
                       encode (searchToString r.search)
                       encode (string w.wrongWayCorrelation)
                       (if st.share = Sanity.BankruptcyShare then "ran out of money (rose)" else "stress-free (fell)")
                       dollars (float st.lowerAmount)
                       shareText st.lowerShare st.lowerStandardError
                       dollars (float st.higherAmount)
                       shareText st.higherShare st.higherStandardError
                       shareText st.difference st.differenceStandardError ]))
    section "more-money" "More money never worse" body

let write (report: MonteCarloReport) : string =
    let view = viewOf report
    let head =
        { charSet = "utf-8"
          title = $"Son of Leo: Financial independence test as of {dateText view.run.asOfDate}"
          baseCss = baseCssDeclarations
          specificCss = specificCss
          script = "" }
    let subtitle =
        { ordinal = 20
          elementType = NoTag $"<div class=\"range\">As of <b>{dateText view.run.asOfDate}</b> · Run {view.run.runId} · all amounts in today's dollars</div>"
          identifierType = NoIdentifier
          contents = [] }
    let header = createReportHeader "Financial independence test" subtitle
    let sections =
        [ statusBanner view
          summarySection view
          howToRead view
          curveSection view
          pathSection view
          positionSection view
          retirementSection view
          requirementsSection view
          sensitivitiesSection view
          approximationSection view
          sanitySection view
          portfolioSection view
          usedSection view
          filledSection view ]
        |> String.concat ""
    let body =
        { ordinal = 20
          elementType = NoTag sections
          identifierType = NoIdentifier
          contents = [] }
    let started = instantText view.run.startedAt
    let footerText =
        $"Run {view.run.runId} · started {started} · code {view.run.codeVersion} · model {view.run.modelVersion.major}.{view.run.modelVersion.minor}"
    let footer =
        { ordinal = 30
          elementType = Footer(encode footerText)
          identifierType = Class "report-foot"
          contents = [] }
    let page =
        { ordinal = 10
          elementType = Section
          identifierType = Class "report"
          contents = [ header; body; footer ] }
    let wrapper: HtmlWrapper =
        { language = "en"
          head = head
          body = { elements = [ page ] } }
    wrapper |> HtmlWrapper.toString

/// Writes the report into the directory as montecarlo-<as-of date>-<run id>.html and returns its full path.
let writeToDirectory (reportDirectory: string) (report: MonteCarloReport) : Result<string, IAppError> =
    let run = report.stored.run
    result {
        do! confirmDirectoryExists reportDirectory
        let! path = createFullPath reportDirectory $"montecarlo-{dateText run.asOfDate}-{run.runId}.html"
        do! report |> write |> writeTextFile path
        return path
    }

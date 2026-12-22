module Ui.InterfaceBridge.ReportWriters.MonteCarloProgressWriter

open System
open App.Utility.IAppError
open App.Utility.Json
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloResultsConverters

// An incomplete Run's provisional view, as the progress command prints it or writes it as JSON.

type private ProgressSharesJson =
    { correlation: float
      bankruptShare: float option
      stressFreeShare: float option
      fromMeasurement: bool
      // Whether this correlation value's search tested the Requirement; where it did not, there are no shares until the
      // measurement's.
      testedAtRequirement: bool
      provisional: bool }

type private ProgressRequirementJson =
    { search: string
      requirementToday: float option
      // The ceiling its search ran to; an unreachable Requirement is unreachable at it.
      ceilingToday: float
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

type private WrongWayStepJson =
    { kind: string
      rulesVersion: string
      assumptionSet: string
      candidate: string
      search: string
      correlation: float
      futureSet: string
      share: string
      lowerAmountToday: float
      higherAmountToday: float
      lowerShare: float
      lowerStandardError: float
      higherShare: float
      higherStandardError: float
      difference: float
      differenceStandardError: float
      paired: bool
      provisional: bool }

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
      candidates: ProgressCandidateJson list
      // Pairs of tested grid amounts on which more money gave a worse share beyond sampling noise.
      wrongWaySteps: WrongWayStepJson list
      // False when the stored grid points hold no per-Life outcomes, so the check used the independent error.
      wrongWayPaired: bool }

let private dollars (amount: float<usdToday>) = (float amount).ToString("N0", Globalization.CultureInfo.InvariantCulture)

let private share (value: float option) =
    value |> Option.map (fun v -> (v * 100.0).ToString("F1", Globalization.CultureInfo.InvariantCulture) + "%") |> Option.defaultValue "none"

let private amountText (amount: float<usdToday> option) =
    amount |> Option.map (fun a -> "$" + dollars a) |> Option.defaultValue "unreachable"

let private ceilingOf (progress: Progress) (search: SearchKind) =
    match search with
    | AvailableSearch -> progress.availableCeiling
    | TotalSearch -> progress.totalCeiling

// A Requirement, or unreachable at its search's ceiling.
let private requirementText (progress: Progress) (search: SearchKind) (amount: float<usdToday> option) =
    match amount with
    | Some a -> "$" + dollars a
    | None -> $"unreachable at ${dollars (ceilingOf progress search)}"

let private shareName (share: Sanity.WrongWayShare) =
    match share with
    | Sanity.BankruptcyShare -> "bankruptcy"
    | Sanity.StressFreeShare -> "stressFree"

let private ratio (v: float) = v.ToString("F4", Globalization.CultureInfo.InvariantCulture)

/// One wrong-way pair as a line of text: where, the two amounts, the two shares and their standard errors, and the
/// difference and its standard error.
let wrongWayLine (w: WrongWayStepAt) : string =
    let r = w.wrongWayRequirement
    let s = w.wrongWayStep
    let which = if s.share = Sanity.BankruptcyShare then "bankruptcy share rises" else "Stress-free share falls"
    let errorKind = if s.paired then "paired" else "independent"
    $"{scopeKindToString r.kind} {r.rulesVersion} {r.assumptionSet}, {Month.toString r.candidate}, {searchToString r.search}, correlation {w.wrongWayCorrelation}, Validation: {which} from ${dollars s.lowerAmount} to ${dollars s.higherAmount}: {ratio s.lowerShare} (standard error {ratio s.lowerStandardError}) to {ratio s.higherShare} (standard error {ratio s.higherStandardError}); difference {ratio s.difference} (standard error {ratio s.differenceStandardError}, {errorKind})"

/// The progress view as text, every figure's line marked provisional.
let toText (progress: Progress) : string =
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
                    $"Provisional: {name}, correlation {under.progressCorrelation}, {searchToString s.progressSearch}: least passing {amountText s.leastPassing}, bankrupt {share s.bankruptShare}, Stress-free {share s.stressFreeShare}; tested amounts failing above a passing one: {failing}"))
        let combined =
            c.requirements
            |> List.map (fun r ->
                let shares =
                    r.sharesByCorrelation
                    |> List.map (fun s ->
                        if not s.measured && not s.testedAtRequirement && r.requirementAmount.IsSome then
                            $"correlation {s.sharesCorrelation}: no shares yet (its search did not test this amount)"
                        else
                            let source = if s.measured then "measured" else "grid point"
                            $"correlation {s.sharesCorrelation}: bankrupt {share s.sharesBankrupt}, Stress-free {share s.sharesStressFree} ({source})")
                    |> String.concat "; "
                $"Provisional: {name}, {searchToString r.requirementSearch} Requirement {requirementText progress r.requirementSearch r.requirementAmount}; {shares}")
        split @ alone @ combined
    let splits =
        progress.splits
        |> List.map (fun split ->
            $"Provisional: Projected Split of {scopeKindToString split.kind} {split.rulesVersion} {split.assumptionSet} at {Month.toString split.candidate}: available ${dollars split.availableToday}, locked ${dollars split.lockedToday}")
    let fallback =
        if progress.perLifeOutcomes then []
        else [ "Provisional: more money never worse: the stored grid points hold no per-Life outcomes, so pairs are judged with the independent error" ]
    let wrongWay =
        fallback
        @ match progress.wrongWaySteps with
          | [] -> [ "Provisional: more money never worse: no wrong-way pair among the tested amounts" ]
          | steps -> steps |> List.map (fun w -> "Provisional: more money worse: " + wrongWayLine w)
    header @ splits @ (progress.candidates |> List.collect candidate) @ wrongWay |> String.concat Environment.NewLine

/// The progress view as JSON, every figure marked provisional, for a script to read.
let toJson (progress: Progress) : Result<string, IAppError> =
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
                          ceilingToday = float (ceilingOf progress r.requirementSearch)
                          shares =
                            r.sharesByCorrelation
                            |> List.map (fun s ->
                                { correlation = s.sharesCorrelation
                                  bankruptShare = s.sharesBankrupt
                                  stressFreeShare = s.sharesStressFree
                                  fromMeasurement = s.measured
                                  testedAtRequirement = s.testedAtRequirement
                                  provisional = true })
                          provisional = true }) })
          wrongWaySteps =
            progress.wrongWaySteps
            |> List.map (fun w ->
                let r = w.wrongWayRequirement
                let s = w.wrongWayStep
                { kind = scopeKindToString r.kind
                  rulesVersion = r.rulesVersion
                  assumptionSet = r.assumptionSet
                  candidate = Month.toString r.candidate
                  search = searchToString r.search
                  correlation = w.wrongWayCorrelation
                  futureSet = "Validation"
                  share = shareName s.share
                  lowerAmountToday = float s.lowerAmount
                  higherAmountToday = float s.higherAmount
                  lowerShare = s.lowerShare
                  lowerStandardError = s.lowerStandardError
                  higherShare = s.higherShare
                  higherStandardError = s.higherStandardError
                  difference = s.difference
                  differenceStandardError = s.differenceStandardError
                  paired = s.paired
                  provisional = true })
          wrongWayPaired = progress.perLifeOutcomes }

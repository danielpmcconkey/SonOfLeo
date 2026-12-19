module Ui.InterfaceBridge.ReportWriters.MonteCarloProgressWriter

open System
open App.Utility.IAppError
open App.Utility.Json
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarloResults.ResultsComponent
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloResultsConverters

// An incomplete Run's provisional view, as the progress command prints it or writes it as JSON.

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
                          shares =
                            r.sharesByCorrelation
                            |> List.map (fun s ->
                                { correlation = s.sharesCorrelation
                                  bankruptShare = s.sharesBankrupt
                                  stressFreeShare = s.sharesStressFree
                                  fromMeasurement = s.measured
                                  provisional = true })
                          provisional = true }) }) }

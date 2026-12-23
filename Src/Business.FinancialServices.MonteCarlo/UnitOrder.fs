module Business.FinancialServices.MonteCarlo.UnitOrder

open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.Scopes

/// A set in the sense of a Run's units: one residency group's searched variant, so an Assumption Set's
/// main search or a sensitivity.
type RunSet = { groupIndex: int; variantIndex: int }

/// One unit of a Run: what it stores as one, and what a resume skips once stored. Correlations and
/// candidates are indices into the Run's correlation values and configured candidates.
type UnitKey =
    | CandidateUnit of set: RunSet * correlation: int * candidate: int
    | AgreementUnit of set: RunSet * candidate: int
    | MeasurementUnit of set: RunSet * correlation: int * candidate: int
    | PresentUnit of set: RunSet * correlation: int
    | FinalUnit

/// A unit's kind.
type UnitKind =
    | CandidateKind
    | AgreementKind
    | MeasurementKind
    | PresentKind
    | FinalKind

let kindOf (key: UnitKey) : UnitKind =
    match key with
    | CandidateUnit _ -> CandidateKind
    | AgreementUnit _ -> AgreementKind
    | MeasurementUnit _ -> MeasurementKind
    | PresentUnit _ -> PresentKind
    | FinalUnit -> FinalKind

let private passes = [ 12; 6; 3; 1 ]

/// The candidates' indices coarse to fine: every 12th counted from the first, then every 6th, every 3rd
/// and the rest, each pass in date order and taking only those not yet taken.
let coarseToFine (count: int) : int list =
    let taken = Array.create count false
    [ for every in passes do
          for i in 0 .. count - 1 do
              if i % every = 0 && not taken.[i] then
                  taken.[i] <- true
                  yield i ]

/// The sets in the units' order: the deciding set's main search, every other Assumption Set's main search in its
/// configured order, then the sensitivities in the sensitivities' order (scheduled Social Security, the spouse's income,
/// each alternate rules set, parameter uncertainty).
let setsInOrder (groups: ResidencyGroup list) : RunSet list =
    let indexed = groups |> List.indexed
    let ofKind (kind: GroupKind) =
        indexed |> List.filter (fun (_, g) -> g.kind = kind) |> List.map (fun (i, _) -> { groupIndex = i; variantIndex = 0 })
    let mains = ofKind MainSearch
    let decidingSensitivities =
        match indexed with
        | (i, deciding) :: _ ->
            deciding.searchedVariants |> List.indexed |> List.tail |> List.map (fun (v, _) -> { groupIndex = i; variantIndex = v })
        | [] -> []
    mains @ decidingSensitivities @ ofKind AlternateRulesSensitivity @ ofKind ParameterUncertaintySensitivity

/// Only a main search's own set (not a sensitivity) runs the present-position test.
let hasPresentUnit (groups: ResidencyGroup list) (set: RunSet) : bool =
    set.variantIndex = 0 && (List.item set.groupIndex groups).kind = MainSearch

/// Every unit of a Run in the units' order. Each set runs under the first correlation value and then the second, its
/// candidates coarse to fine; a candidate's agreement follows its second correlation value's unit, its two measurement
/// units follow the agreement, and a set's present-position unit under a value follows its candidate units under that
/// value. The last unit spans the candidates.
let order (groups: ResidencyGroup list) (correlationCount: int) (candidateCount: int) (presentPosition: bool) : UnitKey list =
    let candidates = coarseToFine candidateCount
    [ for set in setsInOrder groups do
          for c in 0 .. correlationCount - 1 do
              for k in candidates do
                  yield CandidateUnit(set, c, k)
                  if c = correlationCount - 1 then
                      yield AgreementUnit(set, k)
                      for measured in 0 .. correlationCount - 1 do
                          yield MeasurementUnit(set, measured, k)
              if presentPosition && hasPresentUnit groups set then
                  yield PresentUnit(set, c)
      yield FinalUnit ]

/// The units a unit reads the results of, apart from the last unit, which reads every other and runs once they are all
/// done. A candidate unit under another correlation value than the first reads, from the first value's unit, whether the
/// replays passed at the grid amounts its search tested, and a present-position unit under another value
/// reads whether the replays passed from the first value's. An agreement reads its candidate's units under every
/// correlation value, and a measurement reads the agreement and what it reads.
let dependsOn (correlationCount: int) (key: UnitKey) : UnitKey list =
    match key with
    | CandidateUnit(set, c, k) when c > 0 -> [ CandidateUnit(set, 0, k) ]
    | PresentUnit(set, c) when c > 0 -> [ PresentUnit(set, 0) ]
    | AgreementUnit(set, k) -> [ for c in 0 .. correlationCount - 1 -> CandidateUnit(set, c, k) ]
    | MeasurementUnit(set, _, k) -> [ AgreementUnit(set, k) ]
    | CandidateUnit _
    | PresentUnit _
    | FinalUnit -> []

let private variantName (variant: ScopeVariant) : string =
    match variant with
    | Baseline -> "Baseline"
    | ScheduledSocialSecurity -> "ScheduledSocialSecurity"
    | SpouseIncome -> "SpouseIncome"
    | ParameterUncertainty -> "ParameterUncertainty"

let private kindName (kind: GroupKind) : string =
    match kind with
    | MainSearch -> "MainSearch"
    | AlternateRulesSensitivity -> "AlternateRules"
    | ParameterUncertaintySensitivity -> "ParameterUncertainty"

let private setName (groups: ResidencyGroup list) (set: RunSet) : string =
    let group = List.item set.groupIndex groups
    let variant = List.item set.variantIndex group.searchedVariants
    $"{kindName group.kind}|{group.rulesVersion}|{group.assumptionSet}|{variantName variant}"

/// A unit's name, the same for the same inputs, as the results store keeps it.
let name (groups: ResidencyGroup list) (candidates: Month.Month[]) (key: UnitKey) : string =
    match key with
    | CandidateUnit(set, c, k) -> $"candidate|{setName groups set}|c{c}|{Month.toString candidates.[k]}"
    | AgreementUnit(set, k) -> $"agreement|{setName groups set}|{Month.toString candidates.[k]}"
    | MeasurementUnit(set, c, k) -> $"measurement|{setName groups set}|c{c}|{Month.toString candidates.[k]}"
    | PresentUnit(set, c) -> $"present|{setName groups set}|c{c}"
    | FinalUnit -> "final"

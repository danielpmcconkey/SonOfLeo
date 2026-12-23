module Business.FinancialServices.MonteCarlo.Estimate

open Business.FinancialServices.MonteCarlo.UnitOrder
open Business.FinancialServices.MonteCarlo.FiTest

let warningHours = 10.0

type Estimate =
    { projectedLives: float
      projectedHours: float
      exceedsWarning: bool }

/// What one stored unit cost: its kind, its Retirement Lives, the Projection Lives stored with it, and its seconds.
type UnitCost =
    { costKind: UnitKind
      retirementLives: int64
      projectionLives: int64
      seconds: float }

/// An incomplete Run's hours left, from its stored units' costs, the kinds of the units still to run, and
/// how many groups' Projection Lives have still to run. A remaining unit's Retirement Lives are the mean of the stored
/// units of its kind (of every stored unit when none of its kind is); each group still to start adds its Projection
/// Lives; all at the seconds per Life the stored units took. None until a unit with Lives is stored.
let hoursLeft
    (stored: UnitCost list)
    (remaining: UnitKind list)
    (groupsToStart: int)
    (projectionLivesPerGroup: int64)
    : float option * float option =
    let lives = stored |> List.sumBy (fun u -> u.retirementLives + u.projectionLives)
    let secondsPerLife = if lives > 0L then Some((stored |> List.sumBy _.seconds) / float lives) else None
    let meanOf (kind: UnitKind) =
        match stored |> List.filter (fun u -> u.costKind = kind) with
        | [] -> stored |> List.averageBy (fun u -> float u.retirementLives)
        | ofKind -> ofKind |> List.averageBy (fun u -> float u.retirementLives)
    let hours =
        secondsPerLife
        |> Option.map (fun perLife ->
            let remainingLives =
                (remaining |> List.sumBy meanOf) + float groupsToStart * float projectionLivesPerGroup
            remainingLives * perLife / 3600.0)
    secondsPerLife, hours

/// Every variant searched in the Run: each Assumption Set's main search, scheduled Social Security, the spouse's
/// income when configured, each alternate rules set and parameter uncertainty.
let searchedVariantCount (inputs: FiTestInputs) : int =
    inputs.assumptionSets.Length
    + 1
    + (if inputs.spouseIncomeConfigured then 1 else 0)
    + inputs.alternateRulesVersions.Length
    + 1

/// Scales a timed sample (the deciding set's Projection Lives, and one candidate's searches, their agreement and its measurement under
/// both correlation values) to the full Run on the same threads: the Projection Lives once for each group of sets that share
/// them, the candidate's units once for each candidate of each variant, and, where the Run tests the present position,
/// one search's share of the measurement for each Assumption Set (its unit runs the household's own pair alone). The last
/// unit is left out: one Future set's Lives for the chart and three for each candidate.
let project (inputs: FiTestInputs) (sample: EstimateSample) : Estimate =
    let groups = float (groupsOfRun inputs).Length
    let candidates = float inputs.candidates.Length * float (searchedVariantCount inputs)
    let presentSets = if (presentCandidate inputs).IsSome then float inputs.assumptionSets.Length else 0.0
    let total (projection: float) (search: float) (agreement: float) (measurement: float) =
        groups * projection + candidates * (search + agreement + measurement) + presentSets * measurement / float (max 1 sample.sampleSearches)
    let projectedHours =
        total sample.sampleProjectionSeconds sample.sampleSearchSeconds sample.sampleAgreementSeconds sample.sampleMeasurementSeconds
        / 3600.0
    { projectedLives =
        total
            (float sample.sampleProjectionLives)
            (float sample.sampleSearchLives)
            (float sample.sampleAgreementLives)
            (float sample.sampleMeasurementLives)
      projectedHours = projectedHours
      exceedsWarning = projectedHours > warningHours }

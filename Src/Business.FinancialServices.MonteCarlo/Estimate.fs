module Business.FinancialServices.MonteCarlo.Estimate

open Business.FinancialServices.MonteCarlo.FiTest
open Business.FinancialServices.MonteCarlo.UnitOrder

let warningHours = 10.0

type Estimate =
    { secondsPerScanLife: float
      secondsPerReplayLife: float
      projectedLives: float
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

let private perLife (seconds: float) (lives: int64) : float = if lives > 0L then seconds / float lives else 0.0

/// Scales a timed sample (one candidate's replays and first-correlation scans) to the full Run: per variant and
/// candidate, both correlations' scans and the window-length replays, each at its own cost per Life; then, at each
/// Requirement the sample's candidate searches, the validation and test Lives under both correlations and the replays
/// lived on for the records, all full-length, at the scan Lives' cost.
let project (inputs: FiTestInputs) (sample: EstimateSample) (processors: int) : Estimate =
    let scanCost = perLife sample.scanSeconds sample.scanLives
    let replayCost = perLife sample.replaySeconds sample.replayLives
    let measurementLives = float sample.sampleSearches * (2.0 * 2.0 * float inputs.lives + float sample.sampleReplayStarts)
    let fullLengthLives = 2.0 * float sample.scanLives + measurementLives
    let perVariantAndCandidate = fullLengthLives + float sample.replayLives
    let perVariantAndCandidateSeconds = fullLengthLives * scanCost + float sample.replayLives * replayCost
    let multiplier = float inputs.candidates.Length * float (searchedVariantCount inputs)
    let projectedHours = perVariantAndCandidateSeconds * multiplier / float (max 1 processors) / 3600.0
    { secondsPerScanLife = scanCost
      secondsPerReplayLife = replayCost
      projectedLives = perVariantAndCandidate * multiplier
      projectedHours = projectedHours
      exceedsWarning = projectedHours > warningHours }

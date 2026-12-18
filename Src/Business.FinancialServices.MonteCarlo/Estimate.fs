module Business.FinancialServices.MonteCarlo.Estimate

open Business.FinancialServices.MonteCarlo.FiTest

let warningHours = 10.0

type Estimate =
    { secondsPerScanLife: float
      secondsPerReplayLife: float
      projectedLives: float
      projectedHours: float
      exceedsWarning: bool }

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

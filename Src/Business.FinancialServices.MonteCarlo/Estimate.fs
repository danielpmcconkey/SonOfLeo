module Business.FinancialServices.MonteCarlo.Estimate

open Business.FinancialServices.MonteCarlo.FiTest

let warningHours = 10.0

type Estimate =
    { secondsPerLife: float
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

/// Scales a timed sample (one candidate's replays and first-correlation scans) to the full Run: per variant and
/// candidate, both correlations' scans, the replays, and the full measurement at both Requirements.
let project (inputs: FiTestInputs) (sample: EstimateSample) (sampleSeconds: float) (processors: int) : Estimate =
    let sampleLives = float (sample.scanLives + sample.replayLives)
    let secondsPerLife = if sampleLives > 0.0 then sampleSeconds / sampleLives else 0.0
    let measurement = 2.0 * 4.0 * float inputs.lives
    let perVariantAndCandidate = 2.0 * float sample.scanLives + float sample.replayLives + measurement
    let projectedLives =
        perVariantAndCandidate * float inputs.candidates.Length * float (searchedVariantCount inputs)
    let projectedHours = projectedLives * secondsPerLife / float (max 1 processors) / 3600.0
    { secondsPerLife = secondsPerLife
      projectedLives = projectedLives
      projectedHours = projectedHours
      exceedsWarning = projectedHours > warningHours }

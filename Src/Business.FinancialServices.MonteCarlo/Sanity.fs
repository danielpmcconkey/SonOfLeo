module Business.FinancialServices.MonteCarlo.Sanity

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.FiTest

// More money never makes a candidate worse (REQ-MC-12.14): on adjacent grid amounts of one search, the bankruptcy
// share does not rise and the Stress-free share does not fall beyond sampling noise.

/// Which share moved the wrong way.
type WrongWayShare =
    | BankruptcyShare
    | StressFreeShare

/// Two adjacent grid amounts on which a share moved the wrong way by more than two standard errors of the difference.
type WrongWayStep =
    { share: WrongWayShare
      lowerAmount: float<usdToday>
      higherAmount: float<usdToday>
      lowerShare: float
      lowerStandardError: float
      higherShare: float
      higherStandardError: float }

/// A wrong-way step with where it was found.
type WrongWayAt =
    { candidate: Month.Month
      scope: Scope
      futureSet: FutureSetId
      step: WrongWayStep }

/// A share's standard error over the n Lives it was measured on: √(p(1 − p)/n); none over no Lives.
let standardError (p: float) (n: int) : float = if n <= 0 then 0.0 else sqrt (p * (1.0 - p) / float n)

/// The standard error of the difference between two independent shares: √(se₁² + se₂²).
let differenceError (lower: float) (higher: float) : float = sqrt (lower * lower + higher * higher)

/// A grid amount's measure: its amount, its share's count and the Lives it was measured on (an amount decided early
/// counts the Lives it ran).
type ShareAt =
    { at: float<usdToday>
      count: int
      lives: int }

let private shareOf (x: ShareAt) = if x.lives <= 0 then 0.0 else float x.count / float x.lives

// The steps in one series of a share, amounts ascending; `worse` says whether a rise from lower to higher is the
// wrong way.
let private stepsOf (which: WrongWayShare) (risingIsWorse: bool) (series: ShareAt[]) : WrongWayStep list =
    [ for i in 0 .. series.Length - 2 do
          let a = series[i]
          let b = series[i + 1]
          if a.lives > 0 && b.lives > 0 then
              let pa = shareOf a
              let pb = shareOf b
              let sa = standardError pa a.lives
              let sb = standardError pb b.lives
              let move = if risingIsWorse then pb - pa else pa - pb
              if move > 2.0 * differenceError sa sb then
                  yield
                      { share = which
                        lowerAmount = a.at
                        higherAmount = b.at
                        lowerShare = pa
                        lowerStandardError = sa
                        higherShare = pb
                        higherStandardError = sb } ]

/// The wrong-way steps over adjacent amounts of the bankruptcy and Stress-free series given (each ascending by amount).
let wrongWayStepsIn (bankrupt: ShareAt[]) (stressFree: ShareAt[]) : WrongWayStep list =
    stepsOf BankruptcyShare true bankrupt @ stepsOf StressFreeShare false stressFree

/// The wrong-way steps over one search's grid points (any order), each judged on the Lives it ran.
let wrongWaySteps (points: PointResult[]) : WrongWayStep list =
    let sorted = points |> Array.sortBy _.amount
    let measure (count: PointResult -> int) =
        sorted |> Array.map (fun p -> { at = p.amount; count = count p; lives = p.livesSimulated })
    wrongWayStepsIn (measure _.bankruptCount) (measure _.stressFreeCount)

/// Every wrong-way step of a Run's searches: each search's points compared only among themselves (one candidate,
/// Assumption Set, correlation value, variant and search kind). The grid is searched on the Validation set.
let wrongWayStepsOf (result: FiTestResult) : WrongWayAt list =
    [ for g in result.groups do
          for v in g.variantResults do
              for c in v.candidateResults do
                  for outcome in [ c.availableSearch; c.totalSearch ] do
                      for search in outcome.searchesByCorrelation do
                          let scope =
                              { searchKind = outcome.search
                                rulesVersion = g.group.rulesVersion
                                assumptionSet = g.group.assumptionSet
                                stockBondCorrelation = search.searchCorrelation
                                variant = v.searchedVariant }
                          for step in wrongWaySteps search.points do
                              yield
                                  { candidate = c.candidate
                                    scope = scope
                                    futureSet = Validation
                                    step = step } ]

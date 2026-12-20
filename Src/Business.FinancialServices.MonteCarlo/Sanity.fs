module Business.FinancialServices.MonteCarlo.Sanity

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.FiTest

// More money never makes a candidate worse (REQ-MC-12.14): on any two grid amounts of one search, the bankruptcy share
// does not rise and the Stress-free share does not fall beyond sampling noise, judged with the paired error.

/// Which share moved the wrong way.
type WrongWayShare =
    | BankruptcyShare
    | StressFreeShare

/// Two grid amounts of one search on which a share moved the wrong way by more than two standard errors of the
/// difference. The shares and their standard errors are each amount's own, over the Lives it ran; the difference and
/// its standard error are paired, over the Lives both ran, or (paired = false, for a stored Run that holds no per-Life
/// outcomes) the two shares' difference with the independent error.
type WrongWayStep =
    { share: WrongWayShare
      lowerAmount: float<usdToday>
      higherAmount: float<usdToday>
      lowerShare: float
      lowerStandardError: float
      higherShare: float
      higherStandardError: float
      // The higher amount's outcome less the lower's.
      difference: float
      differenceStandardError: float
      paired: bool }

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

/// The paired difference over Lives 1 to m of two Lives' outcomes (higher less lower), and its standard error √(v/m),
/// v the mean of the squared differences less the squared mean. None when m is zero.
let pairedDifference (lower: LifeBits.LifeBits) (higher: LifeBits.LifeBits) (m: int) : (float * float) option =
    if m <= 0 then
        None
    else
        let mutable rises = 0
        let mutable falls = 0
        let fullBytes = m / 8
        let add (a: byte) (b: byte) =
            rises <- rises + System.Numerics.BitOperations.PopCount(uint32 (b &&& ~~~a))
            falls <- falls + System.Numerics.BitOperations.PopCount(uint32 (a &&& ~~~b))
        for i in 0 .. fullBytes - 1 do
            add lower.bits.[i] higher.bits.[i]
        let rest = m % 8
        if rest > 0 then
            let mask = byte ((1 <<< rest) - 1)
            add (lower.bits.[fullBytes] &&& mask) (higher.bits.[fullBytes] &&& mask)
        let d = float (rises - falls) / float m
        let squares = float (rises + falls) / float m
        let v = max 0.0 (squares - d * d)
        Some(d, sqrt (v / float m))

/// A grid amount's measure: its amount, its share's count, the Lives it was measured on (an amount decided early
/// counts the Lives it ran), and each Life's outcome when kept.
type ShareAt =
    { at: float<usdToday>
      count: int
      lives: int
      outcomes: LifeBits.LifeBits option }

let private shareOf (x: ShareAt) = if x.lives <= 0 then 0.0 else float x.count / float x.lives

// Every pair of one series of a share, amounts ascending; `risingIsWorse` says whether a rise from lower to higher is
// the wrong way. A pair in which either amount ran no Life is not judged.
let private stepsOf (which: WrongWayShare) (risingIsWorse: bool) (series: ShareAt[]) : WrongWayStep list =
    [ for i in 0 .. series.Length - 2 do
          for j in i + 1 .. series.Length - 1 do
              let a = series[i]
              let b = series[j]
              if a.lives > 0 && b.lives > 0 then
                  let pa = shareOf a
                  let pb = shareOf b
                  let sa = standardError pa a.lives
                  let sb = standardError pb b.lives
                  let difference, error, paired =
                      match a.outcomes, b.outcomes with
                      | Some oa, Some ob ->
                          match pairedDifference oa ob (min a.lives b.lives) with
                          | Some(d, se) -> d, se, true
                          | None -> pb - pa, differenceError sa sb, false
                      | _ -> pb - pa, differenceError sa sb, false
                  let move = if risingIsWorse then difference else -difference
                  if move > 2.0 * error then
                      yield
                          { share = which
                            lowerAmount = a.at
                            higherAmount = b.at
                            lowerShare = pa
                            lowerStandardError = sa
                            higherShare = pb
                            higherStandardError = sb
                            difference = difference
                            differenceStandardError = error
                            paired = paired } ]

/// The wrong-way pairs over the bankruptcy and Stress-free series given (each ascending by amount).
let wrongWayStepsIn (bankrupt: ShareAt[]) (stressFree: ShareAt[]) : WrongWayStep list =
    stepsOf BankruptcyShare true bankrupt @ stepsOf StressFreeShare false stressFree

/// The wrong-way pairs over one search's grid points (any order), each judged on the Lives it ran.
let wrongWaySteps (points: PointResult[]) : WrongWayStep list =
    let sorted = points |> Array.sortBy _.amount
    let measure (count: PointResult -> int) (outcomes: PointResult -> LifeBits.LifeBits option) =
        sorted |> Array.map (fun p -> { at = p.amount; count = count p; lives = p.livesSimulated; outcomes = outcomes p })
    wrongWayStepsIn (measure _.bankruptCount _.bankruptLives) (measure _.stressFreeCount _.stressFreeLives)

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

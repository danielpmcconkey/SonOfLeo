module Business.FinancialServices.MonteCarlo.PassRule

// The shares' inequalities in counts of Lives, computed in decimal so no float rounding moves a threshold by one Life.
type Thresholds = { lives: int; maxBankrupt: int; minStressFree: int }

let thresholds (maxFailureRate: float) (minStressFreeShare: float) (lives: int) : Thresholds =
    let count = decimal lives
    { lives = lives
      maxBankrupt = int (System.Math.Floor(decimal maxFailureRate * count))
      minStressFree = int (System.Math.Ceiling(decimal minStressFreeShare * count)) }

type Decision =
    | Passes
    | Fails
    | Undecided

/// Decides a grid point from the counts of its first `evaluated` Lives once the remaining Lives cannot change the
/// answer; at evaluated = lives it is always decided.
let decide (t: Thresholds) (evaluated: int) (bankrupt: int) (stressFree: int) : Decision =
    let remaining = t.lives - evaluated
    if bankrupt > t.maxBankrupt then Fails
    elif stressFree + remaining < t.minStressFree then Fails
    elif bankrupt + remaining <= t.maxBankrupt && stressFree >= t.minStressFree then Passes
    else Undecided

let passesCounts (t: Thresholds) (bankrupt: int) (stressFree: int) : bool =
    bankrupt <= t.maxBankrupt && stressFree >= t.minStressFree

module Business.FinancialServices.MonteCarlo.PassiveLoss

open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.TaxYear

type PassiveLossResult =
    { incomeCounted: float<usd>
      allowance: float<usd>
      suspendedOut: float<usd> }

/// The active-participation allowance at the income the passive-loss rule uses; not indexed.
let allowance (rules: TaxYearRules) (modifiedAdjustedGrossIncome: float<usd>) : float<usd> =
    let excess = max 0.0<usd> (modifiedAdjustedGrossIncome - rules.passiveLossPhaseOutStart)
    max 0.0<usd> (rules.passiveLossAllowance - rules.passiveLossPhaseOutRate * excess)

/// Suspended losses are released against the year's rental profit first; a loss left over is counted only as far as
/// the allowance permits and the rest stays suspended. The income is adjusted gross income without taxable Social
/// Security and without the rental.
let apply (rules: TaxYearRules) (modifiedAdjustedGrossIncome: float<usd>) (suspendedIn: float<usd>) (rentalNetResult: float<usd>) : PassiveLossResult =
    let allowed = allowance rules modifiedAdjustedGrossIncome
    let net = rentalNetResult - max 0.0<usd> suspendedIn
    if net >= 0.0<usd> then
        { incomeCounted = net
          allowance = allowed
          suspendedOut = 0.0<usd> }
    else
        let loss = -net
        let deducted = min loss allowed
        { incomeCounted = -deducted
          allowance = allowed
          suspendedOut = loss - deducted }

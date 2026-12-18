module Business.FinancialServices.MonteCarlo.Proceeds

open Business.FinancialServices.MonteCarlo.Units

type NetProceeds =
    { net: float<usd>
      keptBack: float<usd>
      invested: float<usd>
      allowanceLeft: float<usd> }

/// Gross proceeds less any bonus deferral, taken net at the take-home rate; the year's allowance still left is kept
/// back first and the rest is invested.
let netAfterAllowance (takeHomeRate: float) (allowanceLeft: float<usd>) (gross: float<usd>) (deferred: float<usd>) : NetProceeds =
    let net = max 0.0<usd> (gross - deferred) * takeHomeRate
    let kept = min net (max 0.0<usd> allowanceLeft)
    { net = net
      keptBack = kept
      invested = net - kept
      allowanceLeft = max 0.0<usd> allowanceLeft - kept }

/// The year's spending allowance in nominal dollars: today's amount grown by the Life's inflation from the as-of date
/// to January 1 of the year (for the as-of year, the as-of rate discounted back from the as-of date).
let allowanceForYear (allowanceToday: float<usdToday>) (inflationToYear: float<usd/usdToday>) : float<usd> =
    allowanceToday * inflationToYear

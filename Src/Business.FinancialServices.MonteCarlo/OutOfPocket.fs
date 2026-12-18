module Business.FinancialServices.MonteCarlo.OutOfPocket

open Business.FinancialServices.MonteCarlo.Units

/// One Person's out-of-pocket healthcare for a month: a twelfth of the configured yearly amount in today's dollars,
/// grown by the medical trend over the Life's inflation.
let forMonth (annualToday: float<usdToday>) (growth: float<usd/usdToday>) : float<usd> = annualToday / 12.0 * growth

/// One Person's out-of-pocket healthcare for a year at the given growth.
let forYear (annualToday: float<usdToday>) (growth: float<usd/usdToday>) : float<usd> = annualToday * growth

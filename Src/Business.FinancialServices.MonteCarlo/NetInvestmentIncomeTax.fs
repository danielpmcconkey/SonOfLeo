module Business.FinancialServices.MonteCarlo.NetInvestmentIncomeTax

open Business.FinancialServices.MonteCarlo.Units

/// Interest, dividends, net gains after the loss limit, and the rental's net income when positive. Retirement-account
/// distributions are not investment income.
let netInvestmentIncome
    (interest: float<usd>)
    (dividends: float<usd>)
    (netGainsAfterLossLimit: float<usd>)
    (rentalIncomeCounted: float<usd>)
    : float<usd> =
    max 0.0<usd> interest
    + max 0.0<usd> dividends
    + max 0.0<usd> netGainsAfterLossLimit
    + max 0.0<usd> rentalIncomeCounted

/// The rate on the lesser of net investment income and income over the threshold.
let tax (rate: float) (threshold: float<usd>) (modifiedAdjustedGrossIncome: float<usd>) (netInvestmentIncome: float<usd>) : float<usd> =
    let over = max 0.0<usd> (modifiedAdjustedGrossIncome - threshold)
    rate * min (max 0.0<usd> netInvestmentIncome) over

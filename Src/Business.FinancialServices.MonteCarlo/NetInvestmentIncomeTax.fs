module Business.FinancialServices.MonteCarlo.NetInvestmentIncomeTax

open Business.FinancialServices.MonteCarlo.Units

/// Interest, dividends, net gains after the loss limit and the rental's income or loss as counted for the year, as law
/// defines net investment income: an allowed net capital loss (up to the limit) and an allowed rental loss reduce it,
/// and the total is never below zero (Treas. Reg. 1.1411-4(d), (f)). Retirement-account distributions are not
/// investment income.
let netInvestmentIncome
    (interest: float<usd>)
    (dividends: float<usd>)
    (netGainsAfterLossLimit: float<usd>)
    (rentalIncomeCounted: float<usd>)
    : float<usd> =
    max
        0.0<usd>
        (max 0.0<usd> interest + max 0.0<usd> dividends + netGainsAfterLossLimit + rentalIncomeCounted)

/// The rate on the lesser of net investment income and income over the threshold.
let tax (rate: float) (threshold: float<usd>) (modifiedAdjustedGrossIncome: float<usd>) (netInvestmentIncome: float<usd>) : float<usd> =
    let over = max 0.0<usd> (modifiedAdjustedGrossIncome - threshold)
    rate * min (max 0.0<usd> netInvestmentIncome) over

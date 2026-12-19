module Business.FinancialServices.MonteCarlo.ForcedEquitySale

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts

// Below this a net sale is floating-point noise from exchanges that leave equity unchanged.
let private tolerance = 0.001<usd>

/// The month's Drawdown: the stock index's fall below its Equity Peak, as a fraction of the Peak.
let drawdown (index: float) (peak: float) : float = if peak > 0.0 then (peak - index) / peak else 0.0

/// A Forced Equity Sale: a month from the Retirement Date in which the equity sold to fund outflows, less the equity
/// bought in the month (exchanges inside accounts counted on both sides), is positive while the Drawdown is deeper
/// than the configured depth.
let judge
    (drawdownDepth: float)
    (retirementDate: Month.Month)
    (month: Month.Month)
    (index: float)
    (peak: float)
    (stocksSold: float<usd>)
    (stocksBought: float<usd>)
    : ForcedEquitySale option =
    let net = stocksSold - stocksBought
    if month >= retirementDate && drawdown index peak > drawdownDepth && net > tolerance then
        Some { month = month; amount = net }
    else
        None

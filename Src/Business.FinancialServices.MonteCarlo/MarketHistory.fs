module Business.FinancialServices.MonteCarlo.MarketHistory

open Business.FinancialServices.MonteCarlo

// Each month's return over that month, as a fraction; index i is firstMonth + i.
type MarketHistory =
    { version: string option
      firstMonth: Month.Month
      stock: float[]
      bond: float[]
      cash: float[]
      inflation: float[] }

let months (h: MarketHistory) = h.stock.Length

let lastMonth (h: MarketHistory) = h.firstMonth |> Month.addMonths (h.stock.Length - 1)

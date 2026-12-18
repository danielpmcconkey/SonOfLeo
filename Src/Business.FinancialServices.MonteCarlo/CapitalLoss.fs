module Business.FinancialServices.MonteCarlo.CapitalLoss

open Business.FinancialServices.MonteCarlo.Units

type CapitalNetting =
    { shortTermGainAsOrdinary: float<usd>
      netCapitalGain: float<usd>
      lossDeducted: float<usd>
      carryforwardOut: float<usd> }

/// Nets the year's short- and long-term gains with the carryforward, which is taken as wholly long-term. A net gain
/// of either term is what remains after the other term's net loss; a net loss offsets ordinary income up to the
/// limit and the rest carries forward.
let net (limit: float<usd>) (carryforwardIn: float<usd>) (shortTermGains: float<usd>) (longTermGains: float<usd>) : CapitalNetting =
    let shortTerm = shortTermGains
    let longTerm = longTermGains - max 0.0<usd> carryforwardIn
    let total = shortTerm + longTerm
    if total < 0.0<usd> then
        let loss = -total
        let deducted = min loss (max 0.0<usd> limit)
        { shortTermGainAsOrdinary = 0.0<usd>
          netCapitalGain = 0.0<usd>
          lossDeducted = deducted
          carryforwardOut = loss - deducted }
    else
        { shortTermGainAsOrdinary = max 0.0<usd> (min shortTerm total)
          netCapitalGain = max 0.0<usd> (min longTerm total)
          lossDeducted = 0.0<usd>
          carryforwardOut = 0.0<usd> }

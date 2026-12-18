module Business.FinancialServices.MonteCarlo.Grid

open Business.FinancialServices.MonteCarlo.Units

/// 0, step, 2 × step, … below the ceiling, then the ceiling itself, ascending.
let amounts (step: float<usdToday>) (ceiling: float<usdToday>) : float<usdToday>[] =
    let below =
        if step <= 0.0<usdToday> then
            [||]
        else
            Seq.initInfinite (fun k -> float k * step) |> Seq.takeWhile (fun amount -> amount < ceiling) |> Seq.toArray
    Array.append below [| ceiling |]

module Business.FinancialServices.MonteCarlo.Percentile

/// The inclusive linear interpolation spreadsheets call PERCENTILE.INC, p a fraction from 0 to 1. None for no values or
/// a p outside [0, 1], where the spreadsheet gives #NUM!.
let inclusive (p: float) (values: float seq) : float option =
    let sorted = values |> Seq.toArray |> Array.sort
    if sorted.Length = 0 || not (p >= 0.0 && p <= 1.0) then
        None
    else
        let position = p * float (sorted.Length - 1)
        let lower = int (floor position)
        if lower >= sorted.Length - 1 then
            Some sorted.[sorted.Length - 1]
        else
            let fraction = position - float lower
            Some(sorted.[lower] + fraction * (sorted.[lower + 1] - sorted.[lower]))

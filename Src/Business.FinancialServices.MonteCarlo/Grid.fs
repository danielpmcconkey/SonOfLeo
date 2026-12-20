module Business.FinancialServices.MonteCarlo.Grid

open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.HouseholdConfig

/// The grid of one search (REQ-MC-12.4): zero; then, band by band, the band's start (zero, or the end of the band
/// before) plus each multiple of its step, up to and including its end and below the ceiling; then the ceiling
/// itself; ascending. Bands with a step of zero or less give nothing (the configuration refuses them).
let amounts (bands: GridBand list) (ceiling: float<usdToday>) : float<usdToday>[] =
    let below = ResizeArray<float<usdToday>>()
    below.Add 0.0<usdToday>
    let rec walk (start: float<usdToday>) (rest: GridBand list) =
        match rest with
        | [] -> ()
        | band :: more when start < ceiling ->
            let stop =
                match band.upTo with
                | Some upTo -> min upTo ceiling
                | None -> ceiling
            if band.step > 0.0<usdToday> then
                let mutable k = 1.0
                let mutable amount = start + k * band.step
                while amount <= stop && amount < ceiling do
                    below.Add amount
                    k <- k + 1.0
                    amount <- start + k * band.step
            match band.upTo with
            | Some upTo -> walk upTo more
            | None -> ()
        | _ -> ()
    walk 0.0<usdToday> bands
    let kept = below |> Seq.filter (fun a -> a < ceiling) |> Seq.distinct |> Seq.toArray
    Array.append kept [| ceiling |]

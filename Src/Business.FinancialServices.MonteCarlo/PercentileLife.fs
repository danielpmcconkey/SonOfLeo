module Business.FinancialServices.MonteCarlo.PercentileLife

/// values.[n − 1] is Life n's. The pth percentile Life is rank ⌈p × N / 100⌉ (rank 1 at least) ascending, equal values
/// ranked by lowest n. Returns its n.
let rank (percentile: int) (values: float[]) : int =
    let count = values.Length
    let position = max 1 ((percentile * count + 99) / 100)
    let ascending =
        Array.init count id
        |> Array.sortWith (fun a b ->
            let byValue = compare values.[a] values.[b]
            if byValue <> 0 then byValue else compare a b)
    ascending.[position - 1] + 1

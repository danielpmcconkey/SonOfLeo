module Business.FinancialServices.MonteCarlo.GridSearch

open Business.FinancialServices.MonteCarlo.Units

type SearchResult =
    { leastPassing: float<usdToday> option
      failingAbovePassing: float<usdToday> list }

/// amounts ascending, passed beside them. The least amount at and above which every amount passes, None when the
/// ceiling fails; and every failing amount above any passing one.
let ofDecisions (amounts: float<usdToday>[]) (passed: bool[]) : SearchResult =
    let count = amounts.Length
    let leastPassing =
        match passed |> Array.tryFindIndexBack not with
        | _ when count = 0 -> None
        | None -> Some amounts.[0]
        | Some lastFailing when lastFailing = count - 1 -> None
        | Some lastFailing -> Some amounts.[lastFailing + 1]
    let failingAbovePassing =
        match passed |> Array.tryFindIndex id with
        | None -> []
        | Some firstPassing -> [ for i in firstPassing + 1 .. count - 1 do if not passed.[i] then amounts.[i] ]
    { leastPassing = leastPassing; failingAbovePassing = failingAbovePassing }

/// Decides every amount (descending) with the oracle: no point is skipped, since more money does not always pass.
let requirement (amounts: float<usdToday>[]) (passes: float<usdToday> -> bool) : SearchResult =
    let passed = Array.zeroCreate amounts.Length
    for i in amounts.Length - 1 .. -1 .. 0 do
        passed.[i] <- passes amounts.[i]
    ofDecisions amounts passed

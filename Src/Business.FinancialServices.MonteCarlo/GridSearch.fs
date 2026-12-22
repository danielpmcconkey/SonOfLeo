module Business.FinancialServices.MonteCarlo.GridSearch

open Business.FinancialServices.MonteCarlo.Units

type SearchResult =
    { leastPassing: float<usdToday> option
      failingAbovePassing: float<usdToday> list }

/// A search's result read from the amounts it tested (ascending, the ceiling last), passed beside them: the least amount
/// at and above which every tested amount passes, None when the ceiling fails; and every tested amount failing above any
/// passing one. For amounts `bisect` tested, the least is the one it found.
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

/// What one search tested: the grid's indices in the order they were tested, and the index it found.
type Bisection =
    { testedIndices: int list
      foundIndex: int option }

/// The search for the least passing amount on a grid of `gridSize` ascending amounts, by index (REQ-MC-12.4, The
/// search). It tests the ceiling, and nothing else when that fails; then halves between the greatest known failure
/// (none at first, below the grid) and the least known pass, taking the lower of two middles, until they are
/// neighbours; then tests the `confirmationCount` amounts directly above the least pass, short of the ceiling. The
/// greatest of them to fail becomes the greatest known failure, and the search resumes between it and the ceiling.
/// `test` is asked for each index at most once. When it gives None (the Run has failed) the search stops and gives None.
let bisect (gridSize: int) (confirmationCount: int) (test: int -> bool option) : Bisection option =
    let verdicts = System.Collections.Generic.Dictionary<int, bool>()
    let testedOrder = ResizeArray<int>()
    let verdict (index: int) : bool option =
        match verdicts.TryGetValue index with
        | true, passed -> Some passed
        | _ ->
            test index
            |> Option.map (fun passed ->
                verdicts.[index] <- passed
                testedOrder.Add index
                passed)
    let ceiling = gridSize - 1
    let finished (found: int option) = Some { testedIndices = List.ofSeq testedOrder; foundIndex = found }
    let rec halve (failing: int) (passing: int) =
        if passing - failing <= 1 then
            confirm passing
        else
            let middle = failing + (passing - failing) / 2
            match verdict middle with
            | Some true -> halve failing middle
            | Some false -> halve middle passing
            | None -> None
    and confirm (found: int) =
        let confirmations = min confirmationCount (ceiling - 1 - found)
        let rec greatestFailing (next: int) (greatest: int option) =
            if next > found + confirmations then
                match greatest with
                | Some failing -> halve failing ceiling
                | None -> finished (Some found)
            else
                match verdict next with
                | Some true -> greatestFailing (next + 1) greatest
                | Some false -> greatestFailing (next + 1) (Some next)
                | None -> None
        greatestFailing (found + 1) None
    if gridSize <= 0 then
        finished None
    else
        match verdict ceiling with
        | Some true -> halve -1 ceiling
        | Some false -> finished None
        | None -> None

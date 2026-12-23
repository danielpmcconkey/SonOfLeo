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

// What one search knows of its grid: each index's verdict, asked of `test` at most once, and the indices it asked for,
// in order. `test` gives None when the Run has failed.
type private Verdicts(known: (int * bool) seq, test: int -> bool option) =
    let verdicts = System.Collections.Generic.Dictionary<int, bool>()
    let asked = ResizeArray<int>()
    do
        for index, passed in known do
            verdicts.[index] <- passed

    member _.Asked: int list = List.ofSeq asked

    member _.Of(index: int) : bool option =
        match verdicts.TryGetValue index with
        | true, passed -> Some passed
        | _ ->
            test index
            |> Option.map (fun passed ->
                verdicts.[index] <- passed
                asked.Add index
                passed)

// The least pass between a known failure and the ceiling, which passes, confirmed: halves between the greatest known
// failure and the least known pass, taking the lower of two middles, until they are neighbours; then tests the
// `confirmationCount` amounts directly above the least pass, short of the ceiling. The greatest of them to fail becomes
// the greatest known failure, and the search resumes between it and the ceiling.
let private searchAbove (gridSize: int) (confirmationCount: int) (verdicts: Verdicts) (knownFailure: int) : int option =
    let ceiling = gridSize - 1
    let rec halve (failing: int) (passing: int) =
        if passing - failing <= 1 then
            confirm passing
        else
            let middle = failing + (passing - failing) / 2
            match verdicts.Of middle with
            | Some true -> halve failing middle
            | Some false -> halve middle passing
            | None -> None
    and confirm (found: int) =
        let confirmations = min confirmationCount (ceiling - 1 - found)
        let rec greatestFailing (next: int) (greatest: int option) =
            if next > found + confirmations then
                match greatest with
                | Some failing -> halve failing ceiling
                | None -> Some found
            else
                match verdicts.Of next with
                | Some true -> greatestFailing (next + 1) greatest
                | Some false -> greatestFailing (next + 1) (Some next)
                | None -> None
        greatestFailing (found + 1) None
    halve knownFailure ceiling

/// The search for the least passing amount on a grid of `gridSize` ascending amounts, by index. It tests the
/// ceiling, and nothing else when that fails; then searches between "none known to fail", below the grid, and the
/// ceiling. `test` is asked for each index at most once. When it gives None (the Run has failed) the search stops and
/// gives None.
let bisect (gridSize: int) (confirmationCount: int) (test: int -> bool option) : Bisection option =
    let verdicts = Verdicts(Seq.empty, test)
    let finished (found: int option) = Some { testedIndices = verdicts.Asked; foundIndex = found }
    if gridSize <= 0 then
        finished None
    else
        match verdicts.Of(gridSize - 1) with
        | Some true -> searchAbove gridSize confirmationCount verdicts -1 |> Option.bind (fun found -> finished (Some found))
        | Some false -> finished None
        | None -> None

/// One correlation value's finished search, by grid index: every verdict it has, and the index it found.
type FinishedSearch =
    { verdicts: (int * bool) list
      found: int }

/// The two correlation values' searches of one grid made to agree. The value that found the smaller amount tests the
/// larger as one more confirmation; a failure there resumes its search above it, and the larger of the two is taken
/// again, until both have passed at it. Gives the index both passed at, or None when `test` does (the Run has failed).
/// `test` is given 0 for the first value or 1 for the second, and an index that value has no verdict for.
let agree (gridSize: int) (confirmationCount: int) (first: FinishedSearch) (second: FinishedSearch) (test: int -> int -> bool option) : int option =
    let verdicts = [| first; second |] |> Array.mapi (fun value searched -> Verdicts(searched.verdicts, test value))
    let rec settle (found: int[]) =
        if found.[0] = found.[1] then
            Some found.[0]
        else
            let smaller = if found.[0] < found.[1] then 0 else 1
            let larger = found.[1 - smaller]
            match verdicts.[smaller].Of larger with
            | Some true -> Some larger
            | Some false ->
                searchAbove gridSize confirmationCount verdicts.[smaller] larger
                |> Option.bind (fun resumed -> settle (found |> Array.updateAt smaller resumed))
            | None -> None
    settle [| first.found; second.found |]

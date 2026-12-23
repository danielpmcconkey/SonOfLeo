module Tests.Isolated.MonteCarlo.MoneySearch

open System
open System.Threading.Tasks
open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.FiTest
open Business.FinancialServices.MonteCarlo.Requirement
open Ui.InterfaceBridge.InterfaceContracts.MonteCarloHouseholdContracts
open Ui.InterfaceBridge.ReportWriters
open Ui.InterfaceBridge.Routes
open Tests.Isolated.MonteCarlo.HouseholdConfiguration
open Tests.Isolated.MonteCarlo.FiTestStubs

module ResultsConverters = Ui.InterfaceBridge.BoundaryConverters.MonteCarloResultsConverters
module ResultsComponent = Business.FinancialServices.MonteCarloResults.ResultsComponent
module StoredGridPoint = Business.FinancialServices.MonteCarloResults.GridPoint
module StoredMeasure = Business.FinancialServices.MonteCarloResults.RequirementMeasure
module WrongWay = Business.FinancialServices.MonteCarlo.Sanity

// The search for the least passing amount: the ceiling, halving by grid position, confirmation above, and what reads
// its results when most grid amounts were never tested. Named from the spec alone (names/f6-names.md).
//
// Most run on a stubbed pass or fail by amount: GridSearch.bisect where the name speaks only of which amounts are
// tested, and the whole Run on stand-in Lives (FiTest.runAtStatedLives, FiTestStubs) where it speaks of Lives, results,
// the two searches or the correlation values. Every expected order of amounts is worked by hand from the spec's rule.
// Every assertion goes through Check, so MC_PERTURB=n perturbs the n-th (names/f6-seen-to-fail.md).

// ---------------------------------------------------------------------------------------------
// Stubbed searches
// ---------------------------------------------------------------------------------------------

/// The position found and the positions tested, in order, of a search on `size` grid amounts, position i passing when
/// `passes i`.
let private bisected (size: int) (count: int) (passes: int -> bool) : int option * int list =
    let asked = ResizeArray<int>()
    let test (i: int) =
        asked.Add i
        Some(passes i)
    match GridSearch.bisect size count test with
    | Some b when b.testedIndices = List.ofSeq asked -> b.foundIndex, b.testedIndices
    | other -> failwith $"the search asked for {List.ofSeq asked} and reports {other}"

/// A journal of a Run that starts afresh and keeps nothing.
let private nothingStored =
    { new IUnitJournal with
        member _.Stored() = Ok Map.empty
        member _.Store _ = Ok() }

/// The least k with 2^k at least `size`: the base-2 logarithm rounded up.
let private log2Up (size: int) : int = Seq.initInfinite id |> Seq.find (fun k -> pown 2 k >= size)

/// One candidate whose searches both run on `size` grid amounts, `step` apart from zero, with the confirmation count.
/// Four Lives a Future set, so one bankrupt Life fails an amount.
let onGrid (step: float) (size: int) (count: int) : FiTestInputs =
    let ceiling = step * float (size - 1) * 1.0<usdToday>
    { oneCandidate with
        lives = 4
        gridBands = [ { step = step * 1.0<usdToday>; upTo = None } ]
        gridCeiling = ceiling
        availableCeiling = ceiling
        confirmationCount = count }

let runSplit (projection: ProjectionRequest -> ProjectionRecord) (inputs: FiTestInputs) (retirement: LifeRequest -> RetirementOutcome) =
    let stub = StubRunner(projection, retirement)
    // One thread, so the stub's record of Lives is in the order they were asked for.
    let result = FiTest.runAtStatedLives inputs stub 1 LongestFirst |> Result.defaultWith (fun e -> failwith $"the Run failed: {e}")
    result, stub

/// The default Projected Split, 100 available and 300 locked: both searches run.
let runSmall (inputs: FiTestInputs) = runSplit (defaultProjection inputs.candidates) inputs

/// Every replay fine; a Monte Carlo Life fine where `passes` its search, correlation value and tested amount.
let passesWhere (passes: SearchKind -> float -> float -> bool) (request: LifeRequest) : RetirementOutcome =
    if isReplay request || request.pair = Unrescaled || passes request.scope.searchKind request.scope.stockBondCorrelation (testedAmount request) then
        fine
    else
        bankrupt

let searchOf (kind: SearchKind) (result: FiTestResult) : SearchOutcome =
    let c = mainGroup "A" result |> baselineAt 0
    if kind = AvailableSearch then c.availableSearch else c.totalSearch

/// The validation Lives asked for in one search of the curve's under one correlation value, in the order asked.
let private validationLives (kind: SearchKind) (correlation: float) (stub: StubRunner) : LifeRequest list =
    stub.Retirements
    |> List.filter (fun r ->
        isFrom Validation r
        && r.pair <> Unrescaled
        && r.scope.variant = Baseline
        && r.scope.searchKind = kind
        && r.scope.stockBondCorrelation = correlation)

/// The amounts whose validation Lives were asked for, in the order first asked: the search's, then (when the search never
/// tested it) the Requirement, measured.
let private amountsAsked (kind: SearchKind) (correlation: float) (stub: StubRunner) : float list =
    validationLives kind correlation stub |> List.map testedAmount |> List.distinct

let bothSearches = [ AvailableSearch; TotalSearch ]
let bothValues = [ oneCandidate.firstCorrelation; oneCandidate.secondCorrelation ]

/// The amounts a search holds results for under each correlation value, ascending.
let pointAmounts (s: SearchOutcome) : float list list =
    s.searchesByCorrelation |> List.map (fun c -> c.points |> Array.map (fun p -> float p.amount) |> Array.toList)

/// Runs the search on 10-dollar steps, an amount passing when its position does, and checks the order the amounts were
/// tested in, the amounts holding results, and the Requirement, in both searches under both correlation values.
let private checkSearch (check: Check) (size: int) (count: int) (passes: int -> bool) (order: int list) (requirement: int) : FiTestResult =
    let result, stub = runSmall (onGrid 10.0 size count) (passesWhere (fun _ _ amount -> passes (int amount / 10)))
    let expected = order |> List.map (fun i -> 10.0 * float i)
    for kind in bothSearches do
        for correlation in bothValues do
            check.Equal($"the amounts tested in order, {kind} {correlation}", expected, amountsAsked kind correlation stub)
        check.Equal($"the amounts with results, {kind}", List.replicate 2 (List.sort expected), pointAmounts (searchOf kind result))
        check.Equal($"the Requirement, {kind}", reachable (10.0 * float requirement), (searchOf kind result).requirement)
    result

/// Stepping through a search with a confirmation count of zero, the grid amounts between the greatest known failure and
/// the least known pass below and above each amount tested after the ceiling. `least` is the position results pass from.
let private halvingSides (size: int) (least: int) (order: int list) : (int * int) list =
    let sides, _ =
        order.Tail
        |> List.fold (fun (sides, (failing, passing)) i ->
            sides @ [ i - failing - 1, passing - i - 1 ], (if i >= least then failing, i else i, passing)) ([], (-1, size - 1))
    sides

// =============================================================================
// REQ-MC-12.4 - the halving

[<Fact>]
let ``REQ-MC-12.4 whichever grid amount is the least to pass, every amount below it failing and every amount above it passing, the search gives that amount as the Requirement and tests at most one, plus the base-2 logarithm of the grid's size rounded up, plus the confirmation count amounts`` () =
    let check = Check()
    // Every boundary on grids of 1 to 70 amounts and around a power of two, with confirmation counts 0 to 4.
    let problems =
        [ for size in [ 1..70 ] @ [ 127; 128; 129; 200 ] do
              for count in 0..4 do
                  for least in 0 .. size - 1 do
                      let found, tested = bisected size count (fun i -> i >= least)
                      // The least passing amount, the one below it, and the confirmations below the ceiling.
                      let needed = [ max 0 (least - 1) .. min (size - 1) (least + count) ]
                      if found <> Some least
                         || tested.Head <> size - 1
                         || tested.Length > 1 + log2Up size + count
                         || (List.distinct tested).Length <> tested.Length
                         || not (needed |> List.forall (fun i -> List.contains i tested)) then
                          size, count, least, found, tested ]
    check.Equal("searches with a wrong Requirement or too many amounts", [], problems)
    // The Run's own Requirements and amounts tested, for each boundary on nine amounts: at most 1 + 4 + 2.
    let runs =
        [ for least in 0..8 do
              let result, _ = runSmall (onGrid 10.0 9 2) (passesFrom (10.0 * float least))
              for kind in bothSearches do
                  let s = searchOf kind result
                  least, s.requirement, pointAmounts s |> List.forall (fun amounts -> amounts.Length <= 7) ]
    check.Equal("the Run's Requirements", [ for least in 0..8 do for _ in bothSearches -> least, reachable (10.0 * float least), true ], runs)

[<Fact>]
let ``REQ-MC-12.4 on $50,000 steps to a $3,000,000 ceiling with a confirmation count of 2 and exactly the amounts from $2,000,000 up passing, the search tests $3,000,000, $1,450,000, $2,200,000, $1,800,000, $2,000,000, $1,900,000 and $1,950,000 in that order, then $2,050,000 and $2,100,000, and no other amount`` () =
    let check = Check()
    let result, stub = runSmall (onGrid 50000.0 61 2) (passesFrom 2000000.0)
    let expected = [ 3000000.0; 1450000.0; 2200000.0; 1800000.0; 2000000.0; 1900000.0; 1950000.0; 2050000.0; 2100000.0 ]
    for kind in bothSearches do
        for correlation in bothValues do
            check.Equal($"the amounts tested in order, {kind} {correlation}", expected, amountsAsked kind correlation stub)
        check.Equal($"the amounts with results, {kind}", List.replicate 2 (List.sort expected), pointAmounts (searchOf kind result))
        check.Equal($"the Requirement, {kind}", reachable 2000000.0, (searchOf kind result).requirement)

[<Fact>]
let ``REQ-MC-12.4 with an even number of grid amounts between the greatest known failure and the least known pass, the search tests the lower of the two middle ones next, the first halving counting zero among the amounts between`` () =
    let check = Check()
    // Five amounts, positions 0 to 4. Below the passing ceiling lie four, zero among them: the middles are 1 and 2, and 1
    // is tested. (Were zero not counted, the middle of 1, 2 and 3 would be 2.) It fails, leaving 2 and 3: 2, then 3.
    check.Equal("passing from the fourth amount", (Some 3, [ 4; 1; 2; 3 ]), bisected 5 0 (fun i -> i >= 3))
    // Every halving of an even number, on every boundary of grids to 64 amounts, leaves one fewer amount below than above.
    let evenSides =
        [ for size in 2..64 do
              for least in 0 .. size - 1 do
                  yield! halvingSides size least (snd (bisected size 0 (fun i -> i >= least))) ]
        |> List.filter (fun (below, above) -> (below + above + 1) % 2 = 0)
    check.True("no halving of an even number was seen", evenSides.Length > 1000)
    check.Equal("halvings of an even number that did not take the lower middle", [], evenSides |> List.filter (fun (below, above) -> below <> above - 1))

[<Fact>]
let ``REQ-MC-12.4 on bands of uneven steps, the search halves by grid position: the amount it tests next has as many grid amounts on one side as on the other, or one fewer below, whatever the dollars between them`` () =
    let check = Check()
    // Steps of 10 to 40, 100 to 440, then 1,000 to the ceiling, 3,440: twelve amounts.
    let grid = [ 0.0; 10.0; 20.0; 30.0; 40.0; 140.0; 240.0; 340.0; 440.0; 1440.0; 2440.0; 3440.0 ]
    let band (step: float) (upTo: float option) : HouseholdConfig.GridBand =
        { step = step * 1.0<usdToday>; upTo = upTo |> Option.map (fun u -> u * 1.0<usdToday>) }
    let inputs =
        { onGrid 10.0 9 0 with
            gridBands = [ band 10.0 (Some 40.0); band 100.0 (Some 440.0); band 1000.0 None ]
            gridCeiling = 3440.0<usdToday>
            availableCeiling = 3440.0<usdToday> }
    let orderFrom (threshold: float) = runSmall inputs (passesFrom threshold) |> snd |> amountsAsked AvailableSearch oneCandidate.firstCorrelation
    // Passing from 240 (position 6): the ceiling; of positions 0 to 10 the middle, 5 (140, where half the dollars would be
    // 1,440 or 2,440), fails; of 6 to 10 the middle, 8 (440), passes; of 6 and 7 the lower, 6 (240), passes.
    check.Equal("passing from 240", [ 3440.0; 140.0; 440.0; 240.0 ], orderFrom 240.0)
    let wrong =
        [ for least in 0..11 do
              let positions = orderFrom grid[least] |> List.map (fun amount -> grid |> List.findIndex ((=) amount))
              for below, above in halvingSides 12 least positions do
                  if below <> above && below <> above - 1 then least, below, above ]
    check.Equal("halvings away from the middle by position", [], wrong)

[<Fact>]
let ``REQ-MC-12.4 a search in which every grid amount passes tests zero itself before giving a Requirement of zero, then confirms the amounts directly above zero`` () =
    // Nine amounts. The ceiling; of 0 to 7 the lower middle 3; of 0 to 2, 1; then 0 itself; then 1 (known) and 2 confirm.
    checkSearch (Check()) 9 2 (fun _ -> true) [ 8; 3; 1; 0; 2 ] 0 |> ignore

[<Fact>]
let ``REQ-MC-12.4 a search in which only the ceiling passes gives the ceiling as the Requirement after testing the amount directly below it and finding it fails, and confirms nothing`` () =
    // Nine amounts: 3 of 0 to 7, 5 of 4 to 7, 6 of 6 and 7, then 7, directly below the ceiling.
    checkSearch (Check()) 9 2 (fun i -> i = 8) [ 8; 3; 5; 6; 7 ] 8 |> ignore

[<Fact>]
let ``REQ-MC-12.4 a search that fails at its ceiling is unreachable after testing exactly one amount, the ceiling`` () =
    let check = Check()
    // Every amount below the ceiling would pass.
    let result, stub = runSmall (onGrid 10.0 9 2) (passesWhere (fun _ _ amount -> amount < 80.0))
    for kind in bothSearches do
        for correlation in bothValues do
            check.Equal($"the amounts tested, {kind} {correlation}", [ 80.0 ], amountsAsked kind correlation stub)
        check.Equal($"the amounts with results, {kind}", [ [ 80.0 ]; [ 80.0 ] ], pointAmounts (searchOf kind result))
        check.Equal($"the Requirement, {kind}", Unreachable, (searchOf kind result).requirement)

[<Fact>]
let ``REQ-MC-12.4 a search runs each amount's Lives at most once, though the halving, the confirmations and a resumed search all come to it`` () =
    let check = Check()
    // Seventeen amounts and three confirmations; 0 to 3 and 6 fail. The ceiling 16; 7 passes, 3 fails, 5 and 4 pass. The
    // confirmations of 4: 5 and 7 (known) pass, 6 fails. Resumed above 6: 11, 8 and 7 (known) pass, so 7, which the
    // halving, a confirmation and the resumed search all came to. Its confirmations: 8 (known), 9 and 10.
    let inputs = { onGrid 10.0 17 3 with replayStartMonths = [ m 1966 1 ] }
    let order = [ 160.0; 70.0; 30.0; 50.0; 40.0; 60.0; 110.0; 80.0; 90.0; 100.0 ]
    let fails (amount: float) = amount <= 30.0 || amount = 60.0
    let result, stub = runSmall inputs (passesWhere (fun _ _ amount -> not (fails amount)))
    // A failing amount stops at its first (bankrupt) Life; a passing one runs all four. The measurement runs the
    // Requirement's four again.
    let expected =
        [ for amount in List.sort order do
              for n in 1 .. (if fails amount then 1 else 4) -> (amount, n), (if amount = 70.0 then 2 else 1) ]
    for kind in bothSearches do
        for correlation in bothValues do
            check.Equal($"the amounts tested in order, {kind} {correlation}", order, amountsAsked kind correlation stub)
            let times = validationLives kind correlation stub |> List.countBy (fun r -> testedAmount r, r.n) |> List.sort
            check.Equal($"how often each Life ran, {kind} {correlation}", expected, times)
        // The replay that decides an amount, lived to the window's end: once, whichever values' searches test the amount.
        let replays =
            stub.Retirements
            |> List.filter (fun r -> isReplay r && r.stopAtWindowEnd && r.scope.variant = Baseline && r.scope.searchKind = kind)
            |> List.countBy testedAmount
            |> List.sort
        check.Equal($"how often each amount's replay ran, {kind}", (List.sort order |> List.map (fun a -> a, 1)), replays)
        check.Equal($"the Requirement, {kind}", reachable 70.0, (searchOf kind result).requirement)

// =============================================================================
// REQ-MC-12.4 - the confirmations

[<Fact>]
let ``REQ-MC-12.4 a search gives a Requirement only when the configured number of grid amounts directly above it, or all up to the ceiling where fewer, were tested and passed, and it has tested above those only amounts the halving came to`` () =
    let check = Check()
    // The amounts the halving comes to above a failure (-1: none known), by the spec's rule.
    let rec halving (passes: int -> bool) (failing: int) (passing: int) : int list =
        if passing - failing <= 1 then
            []
        else
            // Of the amounts between, the lower of the two middles.
            let between = [ failing + 1 .. passing - 1 ]
            let middle = between[(between.Length - 1) / 2]
            middle :: (if passes middle then halving passes failing middle else halving passes middle passing)
    // Every pattern of passing and failing on ten amounts, the ceiling passing, with confirmation counts 0 to 3.
    let top = 9
    let problems =
        [ for pattern in 0 .. (1 <<< top) - 1 do
              let passes i = i = top || (pattern >>> i) &&& 1 = 1
              for count in 0..3 do
                  match bisected (top + 1) count passes with
                  | Some found, tested ->
                      // What every reader of the stored points derives from the tested amounts alone.
                      let ascending = tested |> List.sort |> List.toArray
                      let readBack = GridSearch.ofDecisions (ascending |> Array.map (fun i -> float i * 1.0<usdToday>)) (ascending |> Array.map passes)
                      let confirmed = [ found + 1 .. min (found + count) top ]
                      let halved =
                          -1 :: (tested |> List.filter (passes >> not)) |> List.collect (fun failing -> halving passes failing top) |> set
                      let beyond = tested |> List.filter (fun i -> i > found + count && i <> top && not (halved.Contains i))
                      if readBack.leastPassing <> Some(float found * 1.0<usdToday>)
                         || not (passes found)
                         || not (confirmed |> List.forall (fun i -> passes i && List.contains i tested))
                         || not beyond.IsEmpty then
                          pattern, count, found, tested
                  | None, tested -> pattern, count, -1, tested ]
    check.Equal("searches whose Requirement was not confirmed, or that tested other amounts above it", [], problems)
    // Of nine amounts passing from 5, one confirmation tests 6 and leaves 7 untested.
    checkSearch check 9 1 (fun i -> i >= 5) [ 8; 3; 5; 4; 6 ] 5 |> ignore

[<Fact>]
let ``REQ-MC-12.4 where fewer grid amounts than the confirmation count lie between the least passing amount and the ceiling, the search tests every one of them and nothing in place of the missing ones, and, all passing, gives that least passing amount as the Requirement`` () =
    // Nine amounts passing from 5, a count of 5: only 6 and 7 lie below the ceiling.
    checkSearch (Check()) 9 5 (fun i -> i >= 5) [ 8; 3; 5; 4; 6; 7 ] 5 |> ignore

[<Fact>]
let ``REQ-MC-12.4 a confirmation amount the halving already found passing counts toward the confirmation count, and no further amount is tested in its place`` () =
    // Nine amounts passing from 2. The halving: 8, 3 (passes), 1 (fails), 2. The two confirmations are 3, known, and 4;
    // 5 is not tested in 3's place.
    checkSearch (Check()) 9 2 (fun i -> i >= 2) [ 8; 3; 1; 2; 4 ] 2 |> ignore

[<Fact>]
let ``REQ-MC-12.4 with a confirmation count of zero, the search tests nothing after the halving ends and gives the least amount the halving found passing as the Requirement, though the amount directly above it would fail`` () =
    let check = Check()
    // Nine amounts passing from 5 but at 6.
    let passes i = i >= 5 && i <> 6
    checkSearch check 9 0 passes [ 8; 3; 5; 4 ] 5 |> ignore
    // 6 does fail: one confirmation finds it, and the Requirement is then 7.
    checkSearch check 9 1 passes [ 8; 3; 5; 4; 6; 7 ] 7 |> ignore

[<Fact>]
let ``REQ-MC-12.4 every configured confirmation amount is tested even when a lower one has failed`` () =
    // Seventeen amounts passing from 11 but at 12, a count of 3. The halving: 16, 7, 11, 9, 10. The confirmations: 12
    // fails, and 13 and 14 are tested all the same, before the search resumes above 12 (14 and 13, known, so 13). Its
    // confirmations: 14 (known) and 15.
    checkSearch (Check()) 17 3 (fun i -> i >= 11 && i <> 12) [ 16; 7; 11; 9; 10; 12; 13; 14; 15 ] 13 |> ignore

[<Fact>]
let ``REQ-MC-12.4 after a failing confirmation the search resumes with the lower middle of the grid amounts between that failure and the ceiling, and, where every amount from some amount over the failure passes and every one between fails, its Requirement is that amount, not the one that was being confirmed`` () =
    // Eighteen amounts, one confirmation; 3 passes, 4 to 6 fail, and every amount from 7 passes. The halving: 17, 8, 3, 1,
    // 2. The confirmation, 4, fails. Between it and the ceiling lie 5 to 16, twelve amounts, whose lower middle is 10; then
    // 7 of 5 to 9, 5 of 5 and 6, and 6. 7's confirmation, 8, is known.
    checkSearch (Check()) 18 1 (fun i -> i = 3 || i >= 7) [ 17; 8; 3; 1; 2; 4; 10; 7; 5; 6 ] 7 |> ignore

[<Fact>]
let ``REQ-MC-12.4 when both of two confirmation amounts fail, the search resumes above the greater and tests nothing more below it`` () =
    let check = Check()
    // Eighteen amounts; 3 passes, 4 and 5 fail, every amount from 6 passes. The halving: 17, 8, 3, 1, 2. The confirmations
    // 4 and 5 fail; above 5: 11 (above 4 it would be 10), then 8 (known), then 6; its confirmations 7 and 8 (known).
    let order = [ 17; 8; 3; 1; 2; 4; 5; 11; 6; 7 ]
    checkSearch check 18 2 (fun i -> i = 3 || i >= 6) order 6 |> ignore
    let _, tested = bisected 18 2 (fun i -> i = 3 || i >= 6)
    let after = tested |> List.skipWhile ((<>) 5) |> List.tail
    check.Equal("amounts tested below the greater failure once it is known", [], after |> List.filter (fun i -> i < 5))

[<Fact>]
let ``REQ-MC-12.4 when the greater of two confirmation amounts fails and the lesser passes, every amount above the greater passing from some amount up, the Requirement is the least of those, not the lesser`` () =
    // Seventeen amounts; 3 and 4 pass, 5 and 6 fail, every amount from 7 passes. The halving: 16, 7, 3, 1, 2. The
    // confirmations: 4 passes and 5 fails. Above 5: 10, 7 (known), 6; so 7, whose confirmations are 8 and 9.
    checkSearch (Check()) 17 2 (fun i -> i = 3 || i = 4 || i >= 7) [ 16; 7; 3; 1; 2; 4; 5; 10; 6; 8; 9 ] 7 |> ignore

[<Fact>]
let ``REQ-MC-12.4 when the lesser of two confirmation amounts fails and the greater passes, as does every amount above it, the Requirement is the greater`` () =
    // Seventeen amounts; 3 passes, 4 fails, every amount from 5 passes. The confirmations: 4 fails and 5 passes. Above 4:
    // 10, then 7 and 5 (known); so 5, whose confirmations are 6 and 7 (known).
    checkSearch (Check()) 17 2 (fun i -> i = 3 || i >= 5) [ 16; 7; 3; 1; 2; 4; 5; 10; 6 ] 5 |> ignore

[<Fact>]
let ``REQ-MC-12.4 a failing confirmation directly below the ceiling gives the ceiling as the Requirement`` () =
    // Nine amounts; 6 and the ceiling pass, 7 fails. The halving: 8, 3, 5, 6. The one confirmation below the ceiling, 7,
    // fails, and nothing lies between it and the ceiling.
    checkSearch (Check()) 9 2 (fun i -> i = 6 || i = 8) [ 8; 3; 5; 6; 7 ] 8 |> ignore

[<Fact>]
let ``REQ-MC-12.4 the least passing amount a resumed search finds is confirmed by the full confirmation count in its turn, and a failure there resumes the search again above it`` () =
    // Thirty-three amounts; 0 to 2, 4 and 6 fail. The halving: 32, 15, 7, 3, 1, 2. 3's confirmations: 4 fails, 5 passes.
    // Above 4: 18, 11, 7 and 5 (known), so 5. Its confirmations: 6 fails, 7 passes (known). Above 6: 19, 12, 9, 7 (known),
    // so 7. Its confirmations: 8 and 9 (known).
    checkSearch
        (Check())
        33
        2
        (fun i -> i = 3 || i = 5 || i >= 7)
        [ 32; 15; 7; 3; 1; 2; 4; 5; 18; 11; 6; 19; 12; 9; 8 ]
        7
    |> ignore

[<Fact>]
let ``REQ-MC-12.4 every tested amount that failed above a tested passing one is reported, whether a confirmation or a resumed halving tested it, and no amount that passed or was not tested is`` () =
    let check = Check()
    // Eighteen amounts, one confirmation; 3 passes, 4 to 6 fail, every amount from 7 passes but 14. The order is worked in
    // the resumed search's test above: the confirmation, 4, and the resumed halving's 5 and 6 failed above 3, which
    // passed. 1 and 2 failed below every passing amount; 14 was not tested.
    let result = checkSearch check 18 1 (fun i -> i = 3 || (i >= 7 && i <> 14)) [ 17; 8; 3; 1; 2; 4; 10; 7; 5; 6 ] 7
    for kind in bothSearches do
        let reported = (searchOf kind result).searchesByCorrelation |> List.map (fun s -> s.result.failingAbovePassing |> List.map float)
        check.Equal($"the failing amounts above a passing one, {kind}", List.replicate 2 [ 40.0; 50.0; 60.0 ], reported)

[<Fact>]
let ``REQ-MC-12.4 an amount that would fail above the confirmations, never tested, is not reported and leaves the Requirement as it is`` () =
    let check = Check()
    // Seventeen amounts passing from 7 but at 13. The halving: 16, 7, 3, 5, 6; the confirmations 8 and 9.
    let result = checkSearch check 17 2 (fun i -> i >= 7 && i <> 13) [ 16; 7; 3; 5; 6; 8; 9 ] 7
    for kind in bothSearches do
        let reported = (searchOf kind result).searchesByCorrelation |> List.map (fun s -> s.result.failingAbovePassing |> List.map float)
        check.Equal($"the failing amounts above a passing one, {kind}", [ []; [] ], reported)

// =============================================================================
// REQ-MC-12.4 - the two searches and the two correlation values

[<Fact>]
let ``REQ-MC-12.4 the Available search tests the Available ceiling first and never an amount above it, while the Total search tests the ceiling first and halves the grid below that`` () =
    let check = Check()
    // The ceiling 160, the Available ceiling 80, both searches passing from 40. The Available search, on nine amounts: 8,
    // 3, 5, 4, then 6 (5 is known). The Total search, on seventeen: 16, 7, 3, 5, 4, then 6.
    let inputs = { onGrid 10.0 17 2 with availableCeiling = 80.0<usdToday> }
    let _, stub = runSmall inputs (passesFrom 40.0)
    for correlation in bothValues do
        check.Equal($"the Available search {correlation}", [ 80.0; 30.0; 50.0; 40.0; 60.0 ], amountsAsked AvailableSearch correlation stub)
        check.Equal($"the Total search {correlation}", [ 160.0; 70.0; 30.0; 50.0; 40.0; 60.0 ], amountsAsked TotalSearch correlation stub)
    // An Available ceiling between two steps is the Available search's own last amount: steps of 100, the ceiling 300, the
    // Available ceiling 250, everything passing. Each search: its ceiling, then 100, then 0; 200 confirms 0 (100 is known).
    let between = { onGrid 100.0 4 2 with availableCeiling = 250.0<usdToday> }
    let _, stub = runSmall between (passesFrom 0.0)
    for correlation in bothValues do
        check.Equal($"the Available search to 250 {correlation}", [ 250.0; 100.0; 0.0; 200.0 ], amountsAsked AvailableSearch correlation stub)
        check.Equal($"the Total search to 300 {correlation}", [ 300.0; 100.0; 0.0; 200.0 ], amountsAsked TotalSearch correlation stub)

[<Fact>]
let ``REQ-MC-12.4 an Available search failing at the Available ceiling tests that one amount, and the Total search still halves to its Requirement`` () =
    let check = Check()
    // The Available search passes only above its ceiling of 80; the Total search from 40.
    let inputs = { onGrid 10.0 17 2 with availableCeiling = 80.0<usdToday> }
    let result, stub = runSmall inputs (passesWhere (fun kind _ amount -> amount >= (if kind = AvailableSearch then 90.0 else 40.0)))
    for correlation in bothValues do
        check.Equal($"the Available search {correlation}", [ 80.0 ], amountsAsked AvailableSearch correlation stub)
        check.Equal($"the Total search {correlation}", [ 160.0; 70.0; 30.0; 50.0; 40.0; 60.0 ], amountsAsked TotalSearch correlation stub)
    check.Equal("the Available Requirement", Unreachable, (searchOf AvailableSearch result).requirement)
    check.Equal("the Total Requirement", reachable 40.0, (searchOf TotalSearch result).requirement)

/// Every Projection Life holds 400 available of 400 countable: the Projected Split's locked funds are zero.
let noLockedFunds (inputs: FiTestInputs) (_: ProjectionRequest) : ProjectionRecord = flatRecord inputs.candidates 400.0 400.0 1.0

[<Fact>]
let ``REQ-MC-12.4 where the Projected Split's locked funds are zero, the one search confirms its least passing amount on the amounts directly above it even when they lie above the Available ceiling`` () =
    let check = Check()
    // The ceiling 160, the Available ceiling 80, passing from 80. The one search, on seventeen amounts: 16, 7, 11, 9, 8;
    // its confirmations 9 (known) and 10, both above the Available ceiling.
    let inputs = { onGrid 10.0 17 2 with availableCeiling = 80.0<usdToday> }
    let result, stub = runSplit (noLockedFunds inputs) inputs (passesFrom 80.0)
    for correlation in bothValues do
        check.Equal($"the one search {correlation}", [ 160.0; 70.0; 110.0; 90.0; 80.0; 100.0 ], amountsAsked AvailableSearch correlation stub)
    let r = (mainGroup "A" result |> baselineAt 0).candidateRequirement
    check.Equal("the Requirements", (reachable 80.0, reachable 80.0), (r.availableRequirement, r.totalRequirement))

[<Fact>]
let ``REQ-MC-12.4 where the Projected Split's locked funds are zero, no amount is tested but those of the one search from the ceiling`` () =
    let check = Check()
    // As above but passing from 40: a search from the Available ceiling would have tested 80 first and then 30, 50, 40, 60.
    let inputs = { onGrid 10.0 17 2 with availableCeiling = 80.0<usdToday> }
    let _, stub = runSplit (noLockedFunds inputs) inputs (passesFrom 40.0)
    let asked =
        stub.Retirements
        |> List.filter (fun r -> r.pair <> Unrescaled && (isFrom Validation r || isReplay r))
        |> List.map (fun r -> r.scope.searchKind, testedAmount r)
        |> List.distinct
    check.Equal(
        "every search and amount a replay or validation Life ran at, in the order first asked",
        [ 160.0; 70.0; 30.0; 50.0; 40.0; 60.0 ] |> List.map (fun amount -> AvailableSearch, amount),
        asked)

/// The amounts, ascending, that one correlation value's own search tested, before the two values agreed: the points of
/// the deciding set's candidate unit under that value.
let ownAmounts (units: (UnitResult * LifeRequest list) list) (kind: SearchKind) (correlation: float) : float list =
    let c = if correlation = oneCandidate.firstCorrelation then 0 else 1
    let deciding: UnitOrder.RunSet = { groupIndex = 0; variantIndex = 0 }
    units
    |> List.pick (fun (unit, _) ->
        match unit.output with
        | CandidateDone o when o.candidateSet = deciding && o.candidateCorrelation = c && o.candidateIndex = 0 ->
            o.scans |> List.find (fun (search, _) -> search = kind) |> snd |> Array.map (fun p -> float p.amount) |> Array.toList |> Some
        | _ -> None)

[<Fact>]
let ``REQ-MC-12.4 the amounts each correlation value's own search tests, before the two values agree, follow from that value's own outcomes: changing the other value's outcomes changes none of them`` () =
    let check = Check()
    // Seventeen amounts. One value's Lives pass from 40 (tested: 16, 7, 3, 5, 4, 6); the other's from 0, 20, 100 or 160, or
    // never, or from 40 but at 50.
    let others = [ (fun a -> a >= 0.0); (fun a -> a >= 20.0); (fun a -> a >= 100.0); (fun a -> a >= 160.0); (fun _ -> false); (fun a -> a >= 40.0 && a <> 50.0) ]
    let testedUnder (fixedValue: float) (other: float -> bool) =
        let inputs = { onGrid 10.0 17 2 with lives = 1000 }
        let outcome = passesWhere (fun _ correlation amount -> if correlation = fixedValue then amount >= 40.0 else other amount)
        let units = unitsWith inputs (defaultProjection inputs.candidates) outcome
        let otherValue = bothValues |> List.find ((<>) fixedValue)
        bothSearches |> List.map (fun kind -> ownAmounts units kind fixedValue, ownAmounts units kind otherValue)
    for fixedValue in bothValues do
        let runs = others |> List.map (testedUnder fixedValue)
        let own = runs |> List.collect (List.map fst)
        check.Equal($"the amounts tested under {fixedValue}", List.replicate 12 [ 30.0; 40.0; 50.0; 60.0; 70.0; 160.0 ], own)
        // The other value's outcomes did change what it tested.
        check.Int(6, runs |> List.collect (List.map snd) |> List.distinct |> List.length)

[<Fact>]
let ``REQ-MC-12.4 a search failing at its ceiling under one correlation value is still halved to its least passing amount under the other`` () =
    let check = Check()
    // Seventeen amounts; one value never passes, the other from 40.
    for failing in bothValues do
        let result, _ = runSmall (onGrid 10.0 17 2) (passesWhere (fun _ correlation amount -> correlation <> failing && amount >= 40.0))
        for kind in bothSearches do
            let s = searchOf kind result
            let under (own: bool) =
                let x = s.searchesByCorrelation |> List.find (fun x -> (x.searchCorrelation = failing) = own)
                x.points |> Array.map (fun p -> float p.amount) |> Array.toList, x.result.leastPassing |> Option.map float
            check.Equal($"{kind} under the failing value {failing}", ([ 160.0 ], None), under true)
            check.Equal($"{kind} under the other", ([ 30.0; 40.0; 50.0; 60.0; 70.0; 160.0 ], Some 40.0), under false)
            check.Equal($"the {kind} Requirement", Unreachable, s.requirement)

// =============================================================================
// REQ-MC-3.22 - the confirmation count

/// The confirmation count the Run would use, read from the exemplar with the edits: as the configuration holds it, and as
/// the test's inputs take it.
let private countRead (edits: (System.Text.Json.Nodes.JsonNode -> unit) list) : int * int =
    let h = edited edits |> read |> Result.defaultWith (fun e -> failwith (e.ToMessage()))
    let inputs = FiTest.inputsFrom h "current" [] ruleOf55Age (inventedHistory 1200) |> Result.defaultWith (fun e -> failwith $"{e}")
    (cfg h).test.confirmationCount, inputs.confirmationCount

/// The items named by the faults a configuration with this confirmation count is refused for.
let private countFaults (raw: string) : string list =
    edited [ put "test.confirmationCount" raw ]
    |> read
    |> problemsOf
    |> List.map (fun problem ->
        match problem with
        | HouseholdItemInvalid(item, _, _)
        | HouseholdValueOutOfRange(item, _, _) -> item
        | other -> $"another fault: {other}")

[<Fact>]
let ``REQ-MC-3.22 REQ-MC-12.4 with no confirmation count given, the confirmation count is 2`` () =
    let check = Check()
    check.Equal("the count", (2, 2), countRead [ remove "test.confirmationCount" ])

[<Fact>]
let ``REQ-MC-3.22 REQ-MC-12.4 a given confirmation count is the value used, replacing the default of 2`` () =
    let check = Check()
    check.Equal("the count", (5, 5), countRead [ put "test.confirmationCount" "5" ])

[<Fact>]
let ``REQ-MC-3.22 REQ-MC-12.4 a confirmation count of zero is accepted and is the value used`` () =
    let check = Check()
    check.Equal("the count", (0, 0), countRead [ put "test.confirmationCount" "0" ])

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-3.22 REQ-MC-12.4 a negative confirmation count fails the Run before any Life is simulated with an error naming the confirmation count`` () =
    let check = Check()
    check.Equal("the items named", [ "test.confirmationCount" ], countFaults "-1")

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-3.22 REQ-MC-12.4 a confirmation count that is not a whole number fails the Run before any Life is simulated with an error naming the confirmation count`` () =
    let check = Check()
    check.Equal("one and a half", [ "test.confirmationCount" ], countFaults "1.5")
    check.Equal("a tenth, not taken as zero", [ "test.confirmationCount" ], countFaults "0.1")

[<Fact>]
let ``REQ-MC-14.7 a confirmation count the configuration omitted is printed as 2, marked default`` () =
    let check = Check()
    let item = "Amounts tested above the least passing one to confirm it"
    let omitted = Report.writeConfigured (Report.configurationWithout [ [ "test"; "confirmationCount" ] ]) |> Report.parameters
    check.Equal("omitted", "2 (default)", omitted[item])
    // Given as 3, it is not marked.
    let given = Report.writeConfigured (edited [ put "test.confirmationCount" "3" ]) |> Report.parameters
    check.Equal("given", "3", given[item])

// =============================================================================
// REQ-MC-14.1, REQ-MC-12.14 - reading results with gaps

let orFail (r: Result<'T, App.Utility.IAppError.IAppError>) : 'T = r |> Result.defaultWith (fun e -> failwith (e.ToMessage()))

/// The amounts of $1,000 or more written in a text.
let dollarsIn (text: string) : string list =
    Text.RegularExpressions.Regex.Matches(text, @"\$\d{1,3}(,\d{3})+") |> Seq.map _.Value |> Seq.distinct |> Seq.toList

let private asDollars (amount: float) : string = "$" + amount.ToString("N0", Globalization.CultureInfo.InvariantCulture)

/// The invented stored Run of Report.fs as one of the current model version's, reported from the grid points given.
let reportedWith (points: StoredGridPoint.GridPoint list) (edit: ResultsConverters.MonteCarloReport -> ResultsConverters.MonteCarloReport) : string =
    let current = { Report.storedRun () with run = { Report.header () with modelVersion = ModelVersion.current } }
    { Report.reportOf current with
        failingAbovePassing = points |> ResultsConverters.``convert [GridPoint list] to [FailingAbovePassing list]`` Report.mainScopes |> orFail
        wrongWaySteps = points |> ResultsConverters.``convert [GridPoint list] to [WrongWayStepAt list]`` Report.mainScopes |> orFail }
    |> edit
    |> MonteCarloReportWriter.write

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-14.1 apart from the measurement's figures at a Requirement, the report gives a share, a verdict or a place in the failing amounts to no grid amount its search did not test`` () =
    let check = Check()
    // The deciding set's Available search at July 2030 under -0.3, as the search leaves it on the exemplar's grid: tested
    // at eight amounts, $875,000 failing above $850,000, which passed. 40 of 1,000 Lives are bankrupt at $850,000 and 300 at
    // $875,000, so that pair is also a wrong-way one. The Requirement is $900,000.
    let scope = Report.scopeIdOf ResultsComponent.ScopeKind.Main Report.rules Report.deciding Report.corr1
    let at (amount: float) (passed: bool) (bankrupt: int) =
        { Report.outcomePointOf scope Report.c1 AvailableSearch amount 1000 (fun n -> n <= bankrupt) (fun n -> n > bankrupt) with
            passed = passed }
    let points =
        [ at 700000.0 false 400; at 825000.0 false 350; at 850000.0 true 40; at 875000.0 false 300
          at 900000.0 true 30; at 925000.0 true 20; at 950000.0 true 10; at 5000000.0 true 0 ]
    let tested = points |> List.map (fun p -> asDollars (float p.amountToday)) |> set
    let measures =
        [ for kind in bothSearches do
              for c in [ Report.corr1; Report.corr2 ] do
                  for futureSet in [ Validation; Test ] -> Report.measureOf (Report.mainKey Report.deciding Report.c1 kind) c futureSet 0.05 0.9 3.0 ]
    let html = reportedWith points (fun r -> { r with stored = { r.stored with requirementMeasures = measures } })
    // Shares by amount: the measurement's, at the two Requirements.
    let measuredAt = Report.measurementRows "Vanguard (deciding)" "Jul 2030" html |> List.map (fun row -> row[1]) |> List.distinct |> List.sort
    check.Equal("the amounts with measured shares", [ "$1,400,000"; "$900,000" ], measuredAt)
    // The failing amounts above a passing one: $875,000 alone, and only for the search that tested it.
    let failing = Report.candidateBullets "Vanguard (deciding)" "Jul 2030" html |> List.filter (fun b -> b.StartsWith "In the ") |> List.collect dollarsIn
    check.Equal("the failing amounts listed", [ "$875,000" ], failing)
    // The wrong-way pairs, the only other amounts with shares: every one a tested amount.
    let pairs = (html |> Report.sectionOf "more-money" |> Report.tableWithHeader "Lower amount").rows |> List.map (fun row -> row[5], row[7]) |> List.distinct
    check.Equal("the wrong-way pairs", [ "$850,000", "$875,000" ], pairs)
    // No grid amount but a tested one or a Requirement is named where the month's results are.
    let grid = Grid.amounts HouseholdConfig.defaultGridBands 5000000.0<usdToday> |> Array.map (float >> asDollars) |> Array.toList
    let untested = grid |> List.filter (fun a -> not (tested.Contains a) && a <> "$1,400,000" && a <> "$0")
    let results = Report.groupHtml "Vanguard (deciding)" html |> Report.chunk "h4" "Jul 2030" |> Report.textOf |> dollarsIn
    let checkPairs = html |> Report.sectionOf "more-money" |> Report.textOf |> dollarsIn
    check.True($"the grid holds amounts no search tested: {untested.Length}", untested.Length > 100)
    check.Equal("untested amounts named", [], untested |> List.filter (fun a -> List.contains a results || List.contains a checkPairs))

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-14.1 the report says each Requirement is the least passing amount found by halving the grid and confirmed on the configured number of amounts above it, and nowhere says that every larger amount passes`` () =
    let check = Check()
    let textWith (count: int) =
        let json = edited [ put "test.confirmationCount" (string count) ]
        let household = json |> read |> orFail
        // The last month is unreachable: a row that once spoke of "every larger amount".
        reportedWith [] (fun r ->
            { r with
                household = household
                stored =
                    { r.stored with
                        run = { r.stored.run with householdConfig = json }
                        requirements = Report.baseRequirements |> Report.withPair Report.deciding Report.c2 None None } })
        |> Report.textOf
    for count, confirmed in
        [ 2, "Up to 2 grid amounts directly above it, as many as lie below the ceiling, were then tested to confirm it; if one failed, the search went on above it."
          7, "Up to 7 grid amounts directly above it, as many as lie below the ceiling, were then tested to confirm it; if one failed, the search went on above it."
          1, "The grid amount directly above it was then tested to confirm it, unless that is the ceiling; if it failed, the search went on above it."
          0, "No amount above it was tested to confirm it." ] do
        let text = textWith count
        check.True($"count {count}: how the Requirement was found", text.Contains "Each search tests the grid's ceiling, then halves the grid between the largest amount known to fail and the smallest known to pass until it finds the least passing amount.")
        check.True($"count {count}: {confirmed}", text.Contains confirmed)
        check.True($"count {count}: an unreachable Requirement is reported", text.Contains "Least passing amount found up to it, by correlation")
        check.Equal($"count {count}: claims about every larger amount", [], Text.RegularExpressions.Regex.Matches(text, "(?i)(every|all|any) (larger|higher|greater) (grid )?amounts?") |> Seq.map _.Value |> Seq.toList)

// Grid amounts of $100,000 to $1,600,000, 1,000 Lives. Under the first correlation value amounts pass from $1,000,000 and
// under the second from $400,000, so the second's search tests $1,600,000, $700,000, $300,000, $500,000, $400,000 and
// $600,000 and never the Requirement, $1,000,000, which only the agreement tests. There the last validation Lives are
// bankrupt, 70 under the first value and 37 under the second (neither the first value's search nor the second's agreement,
// both decided after 900 Lives, saw one), and the first 50 and 20 test Lives. The Run's result, its stub, and the amounts
// each value's own Available search tested.
let private gapAtRequirement =
    lazy
        (let bankruptAtRequirement (r: LifeRequest) =
            let first = r.scope.stockBondCorrelation = oneCandidate.firstCorrelation
            if isFrom Validation r then r.n > 1000 - (if first then 70 else 37) else r.n <= (if first then 50 else 20)
         let outcome (r: LifeRequest) =
             if isReplay r || r.pair = Unrescaled then fine
             elif testedAmount r < (if r.scope.stockBondCorrelation = oneCandidate.firstCorrelation then 1000000.0 else 400000.0) then bankrupt
             elif testedAmount r = 1000000.0 && bankruptAtRequirement r then bankrupt
             else fine
         let inputs = { onGrid 100000.0 17 2 with lives = 1000 }
         let result, stub = runSmall inputs outcome
         let units = unitsWith inputs (defaultProjection inputs.candidates) outcome
         result, stub, bothValues |> List.map (ownAmounts units AvailableSearch))

// The Requirement is no amount of the second value's own search, and the one amount its agreement added to it.
let private checkGap (check: Check) : SearchOutcome * StubRunner =
    let result, stub, own = gapAtRequirement.Value
    let s = searchOf AvailableSearch result
    check.Equal("the Requirement", reachable 1000000.0, s.requirement)
    let searched = [ 300000.0; 400000.0; 500000.0; 600000.0; 700000.0; 1600000.0 ]
    check.Equal("the second value's amounts, its own search's and with the agreement's", (searched, List.sort (1000000.0 :: searched)), (own[1], (pointAmounts s)[1]))
    s, stub

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-14.1 at a Requirement one correlation value's own search never tested, only the agreement, the report prints under that value the shares of that value's own measurement at the Requirement, over all N Lives, not the other value's shares, not those of the Lives the agreement ran, and not zero`` () =
    let check = Check()
    let s, _ = checkGap check
    // The Run's own measurement, stored as its shares and standard errors, and reported.
    let key = Report.mainKey Report.deciding Report.c1 AvailableSearch
    let measures =
        s.measurement.Value.byCorrelation
        |> List.collect (fun m ->
            [ Validation, m.validation; Test, m.test ]
            |> List.map (fun (futureSet, x) ->
                { Report.measureOf key m.measuredCorrelation futureSet x.bankrupt.share x.stressFree.share x.medianYearsShortAmongBankrupt.Value with
                    bankruptStandardError = x.bankrupt.standardError
                    stressFreeStandardError = x.stressFree.standardError }: StoredMeasure.RequirementMeasure))
    let html =
        reportedWith [] (fun r ->
            { r with
                stored =
                    { r.stored with
                        requirements = Report.baseRequirements |> Report.withPair Report.deciding Report.c1 (Some 1000000.0) None
                        requirementMeasures = measures } })
    let rows = Report.measurementRows "Vanguard (deciding)" "Jul 2030" html |> List.filter (fun row -> row[0] = "Available") |> List.map (List.skip 1 >> List.take 5)
    // Over 1,000 Lives: 70 bankrupt, 7.0% +/- sqrt(0.07 x 0.93 / 1000) = 0.8; 37, 3.7% +/- 0.6; 50, 5.0% +/- 0.7; 20, 2.0%
    // +/- 0.4. Every other Life is Stress-free.
    let row (correlation: string) (futureSet: string) (bankrupt: string) (stressFree: string) = [ "$1,000,000"; correlation; futureSet; bankrupt; stressFree ]
    check.Equal(
        "the measurement's rows",
        [ row "−0.3" "validation" "7.0% ± 0.8" "93.0% ± 0.8"
          row "−0.3" "test" "5.0% ± 0.7" "95.0% ± 0.7"
          row "+0.3" "validation" "3.7% ± 0.6" "96.3% ± 0.6"
          row "+0.3" "test" "2.0% ± 0.4" "98.0% ± 0.4" ],
        rows)

/// The pairs the check names on the Available search under the first correlation value, with which share moved.
let pairsNamed (result: FiTestResult) : (WrongWay.WrongWayShare * float * float) list =
    WrongWay.wrongWayStepsOf result
    |> List.filter (fun w -> w.scope.variant = Baseline && w.scope.searchKind = AvailableSearch && w.scope.stockBondCorrelation = oneCandidate.firstCorrelation)
    |> List.map (fun w -> w.step.share, float w.step.lowerAmount, float w.step.higherAmount)
    |> List.sort

[<Fact>]
let ``REQ-MC-12.14 two tested amounts with untested grid amounts between them are named when a share moves the wrong way between them by more than two standard errors of the difference`` () =
    let check = Check()
    // Seventeen amounts, 1,000 Lives, every amount passing: 16, 7, 3, 1, 0 and 2 are tested, and nothing between 30 and 70
    // or between 70 and 160. Lives 1 to 90 are bankrupt at 160 and Lives 1 to 3 at 70. Over the 900 Lives both ran (an
    // amount with no bankrupt Life is decided then), from 70 to 160, d = 87 / 900 = 0.097, se = sqrt(d (1 - d) / 900) =
    // 0.0098: named, on each share. From 30 to 70, d = 3 / 900 = 0.0033, se = 0.0019, twice it 0.0038: not named.
    let outcome (r: LifeRequest) =
        let bankruptLives = match testedAmount r with 160.0 -> 90 | 70.0 -> 3 | _ -> 0
        if not (isReplay r) && r.pair <> Unrescaled && r.n <= bankruptLives then bankrupt else fine
    let result, _ = runSmall { onGrid 10.0 17 2 with lives = 1000 } outcome
    check.Equal("the amounts tested", [ 0.0; 10.0; 20.0; 30.0; 70.0; 160.0 ], (pointAmounts (searchOf AvailableSearch result))[0])
    let expected =
        [ for share in [ WrongWay.BankruptcyShare; WrongWay.StressFreeShare ] do
              for lower in [ 0.0; 10.0; 20.0; 30.0; 70.0 ] -> share, lower, 160.0 ]
    check.Equal("the pairs named", List.sort expected, pairsNamed result)

[<Fact>]
let ``REQ-MC-12.14 a grid amount the search did not test is in no named pair, though its neighbours were tested`` () =
    let check = Check()
    // Nine amounts, no confirmation, 1,000 Lives, every amount passing: 8, 3, 1 and 0 are tested; 2 is not, though 1 and 3
    // are. Lives 1 to 50 are bankrupt at 30 and 80, and every Life would be at 20: with 20, 10 to 20 would be named.
    let outcome (r: LifeRequest) =
        let bankruptLives = match testedAmount r with 20.0 -> 1000 | 30.0 | 80.0 -> 50 | _ -> 0
        if not (isReplay r) && r.pair <> Unrescaled && r.n <= bankruptLives then bankrupt else fine
    let result, _ = runSmall { onGrid 10.0 9 0 with lives = 1000 } outcome
    check.Equal("the amounts tested", [ 0.0; 10.0; 30.0; 80.0 ], (pointAmounts (searchOf AvailableSearch result))[0])
    let expected =
        [ for share in [ WrongWay.BankruptcyShare; WrongWay.StressFreeShare ] do
              for lower in [ 0.0; 10.0 ] do
                  for higher in [ 30.0; 80.0 ] -> share, lower, higher ]
    check.Equal("the pairs named", List.sort expected, pairsNamed result)

// =============================================================================
// End to end on the invented exemplar

// The exemplar as the Run's route prepares it (MonteCarloRoutes.prepareOn): one Assumption Set, one candidate (2033-01),
// steps of $500,000 to its $5,000,000 ceiling (11 amounts), and 20 Lives a Future set. Beside the Run, every grid amount of
// each search is tested here, on a runner of its own: the replays first, under the first correlation value, then validation
// Lives in ascending n until PassRule decides.

type private Walked =
    { walkedAmount: float<usdToday>
      walkedPassed: bool
      walkedOnReplay: bool
      // Each Life run: bankrupt, Stress-free.
      walkedLives: (bool * bool) list }

type private Compared =
    { comparedSearch: SearchKind
      comparedCorrelation: float
      searched: CorrelationSearch
      walked: Walked list }

/// The exemplar as the Run's route prepares it, with one Assumption Set (Vanguard) and the configuration's edits.
let exemplarPrepared (edits: (Text.Json.Nodes.JsonNode -> unit) list) : MonteCarloRoutes.PreparedRun =
    let embedded = MonteCarloRoutes.embeddedTexts () |> orFail
    let noRouteReplies: StartStateRouteJson =
        { asOf = Tests.Helpers.MonteCarloExemplar.asOf
          personList = "[]"
          holdingFetchAsOf = "[]"
          investmentAccountList = "[]"
          accountFetchAll = "[]"
          accountFetchBalances = "[]"
          propertyList = "[]" }
    let sources: MonteCarloRoutes.RunSources =
        { startState = noRouteReplies
          householdJson = edited (put "test.assumptionSets" "[\"Vanguard\"]" :: edits)
          rulesJson = embedded.embeddedRulesJson
          alternateRules = []
          assumptionSetsJson = embedded.embeddedAssumptionSetsJson
          marketHistoryVersionJson = embedded.embeddedMarketHistoryVersionJson
          marketHistoryCsv = embedded.embeddedMarketHistoryCsv }
    MonteCarloRoutes.prepareOn (exemplarStartState ()) sources |> orFail

let private exemplarCompared =
    lazy
        (let prepared =
            exemplarPrepared
                [ put "test.searchStart" "\"2033-01\""
                  put "test.searchEnd" "\"2033-01\""
                  put "test.gridBands" """[ { "step": 500000, "upTo": null } ]""" ]
         let inputs = { prepared.fiTestInputs with lives = 20; spouseIncomeConfigured = false }
         let orFailMc (r: Result<'T, MonteCarloError>) = r |> Result.defaultWith (fun e -> failwith $"{e}")
         let result = FiTest.runAtStatedLives inputs (LifeRunner.create prepared.runnerInputs) 4 LongestFirst |> orFailMc
         let group = mainGroup "Vanguard" result
         let split = group.splits[0]
         let month = inputs.candidates.Head
         let window = Replay.windowEnd inputs.replayMinimumWindowYears inputs.horizonLastMonth month
         let thresholds = PassRule.thresholds inputs.maxFailureRate inputs.minStressFreeShare inputs.lives
         let runner = LifeRunner.create prepared.runnerInputs :> ILifeRunner
         let live (kind: SearchKind) (correlation: float) (source: FutureSource) (n: int) (amount: float<usdToday>) =
             runner.runRetirement
                 { scope =
                     { searchKind = kind
                       rulesVersion = prepared.rulesVersion
                       assumptionSet = "Vanguard"
                       stockBondCorrelation = correlation
                       variant = Baseline }
                   source = source
                   n = n
                   candidate = month
                   pair = ProjectedSplit.pair kind split amount
                   stopAtWindowEnd = (match source with Replay _ -> true | FromFutureSet _ -> false) }
             |> orFailMc
         let walkAmount (kind: SearchKind) (correlation: float) (amount: float<usdToday>) : Walked =
             let replaysPass =
                 group.qualifyingReplayStarts[0]
                 |> List.forall (fun start ->
                     live kind inputs.firstCorrelation (Replay start) split.medianLife amount |> Replay.passes inputs.fundedRatioMinimum window)
             let rec validate (lived: (bool * bool) list) =
                 let count (f: bool * bool -> bool) = lived |> List.filter f |> List.length
                 match PassRule.decide thresholds lived.Length (count fst) (count snd) with
                 | PassRule.Undecided ->
                     let o = live kind correlation (FromFutureSet Validation) (lived.Length + 1) amount
                     validate (lived @ [ o.bankruptcy.IsSome, o.stressFree ])
                 | decision -> decision = PassRule.Passes, lived
             let passed, lived = if replaysPass then validate [] else false, []
             { walkedAmount = amount
               walkedPassed = passed
               walkedOnReplay = not replaysPass
               walkedLives = lived }
         let work =
             [| for kind in ProjectedSplit.searches split do
                    for correlation in [ inputs.firstCorrelation; inputs.secondCorrelation ] do
                        for amount in Grid.amounts inputs.gridBands inputs.gridCeiling -> kind, correlation, amount |]
         let walked: Walked[] = Array.zeroCreate work.Length
         Parallel.For(0, work.Length, fun i -> walked[i] <- (let kind, correlation, amount = work[i] in walkAmount kind correlation amount)) |> ignore
         let candidateResult = group |> baselineAt 0
         [ for kind in ProjectedSplit.searches split do
               let outcome = if kind = AvailableSearch then candidateResult.availableSearch else candidateResult.totalSearch
               for searched in outcome.searchesByCorrelation do
                   { comparedSearch = kind
                     comparedCorrelation = searched.searchCorrelation
                     searched = searched
                     walked =
                       Array.zip work walked
                       |> Array.filter (fun ((k, c, _), _) -> k = kind && c = searched.searchCorrelation)
                       |> Array.map snd
                       |> Array.toList } ])

let private nameOf (c: Compared) = $"{c.comparedSearch} {c.comparedCorrelation}"

[<Fact>]
let ``REQ-MC-12.4 on the invented exemplar, each search whose results, had every grid amount been tested, would pass at every amount above the least that passes gives the same Requirement as testing every grid amount does, and at least one search is such a search`` () =
    let check = Check()
    let compared = exemplarCompared.Value
    check.Int(4, compared.Length)
    // The searches whose exhaustive results pass at every amount above the least that passes, with that amount.
    let monotone =
        compared
        |> List.choose (fun c ->
            match c.walked |> List.tryFindIndex _.walkedPassed with
            | Some least when c.walked |> List.skip least |> List.forall _.walkedPassed -> Some(c, float c.walked[least].walkedAmount)
            | _ -> None)
    // At least one such search, its Requirement neither zero nor the ceiling.
    check.True("no search passes at every amount above an inner least one", monotone |> List.exists (fun (_, least) -> least > 0.0 && least < 5000000.0))
    check.Equal(
        "the Requirements",
        monotone |> List.map (fun (c, least) -> nameOf c, Some least),
        monotone |> List.map (fun (c, _) -> nameOf c, c.searched.result.leastPassing |> Option.map float))

[<Fact>]
let ``REQ-MC-12.4 on the invented exemplar, each amount a search tests has the same Life-by-Life outcomes and verdict as when every grid amount is tested`` () =
    let check = Check()
    let compared = exemplarCompared.Value
    let ofSearch =
        [ for c in compared do
              for p in c.searched.points ->
                  let lives = [ for n in 1 .. p.livesSimulated -> LifeBits.get p.bankruptLives.Value n, LifeBits.get p.stressFreeLives.Value n ]
                  nameOf c, { walkedAmount = p.amount; walkedPassed = p.passed; walkedOnReplay = p.failedOnReplay; walkedLives = lives } ]
    let ofWalk =
        [ for c in compared do
              for p in c.searched.points -> nameOf c, c.walked |> List.find (fun w -> w.walkedAmount = p.amount) ]
    check.Equal("the tested amounts' outcomes and verdicts", ofWalk, ofSearch)
    // The outcomes compared vary: Lives Stress-free and not, and amounts that fail and pass. (No Life is bankrupt at an
    // amount a search tests: here the Stress-free share decides.)
    let stressFree = ofSearch |> List.collect (fun (_, w) -> w.walkedLives |> List.map snd)
    check.Equal("the kinds of Life compared", [ false; true ], stressFree |> List.distinct |> List.sort)
    check.Int(2, ofSearch |> List.map (fun (_, w) -> w.walkedPassed) |> List.distinct |> List.length)

[<Fact>]
let ``REQ-MC-12.4 on the invented exemplar, a search with no failing confirmation tests at most one, plus the base-2 logarithm of its grid's size rounded up, plus the confirmation count amounts, plus one in agreement where the other correlation value's amount is larger, where testing every grid amount tests its grid's size`` () =
    let check = Check()
    // 11 amounts: 1 + 4 (2^4 = 16) + 2 = 7 at most, and an eighth, the Requirement, for a value that found a smaller amount.
    let most (c: Compared) =
        let others = exemplarCompared.Value |> List.filter (fun x -> x.comparedSearch = c.comparedSearch) |> List.map _.searched.result.leastPassing
        if c.searched.result.leastPassing < List.max others then 8 else 7
    let unfailing = exemplarCompared.Value |> List.filter (fun c -> c.searched.result.failingAbovePassing.IsEmpty)
    check.True("every search has a failing confirmation", not unfailing.IsEmpty)
    check.Equal("the amounts tested exhaustively", unfailing |> List.map (fun c -> nameOf c, 11), unfailing |> List.map (fun c -> nameOf c, c.walked.Length))
    check.Equal("searches that tested more than that", [], unfailing |> List.filter (fun c -> c.searched.points.Length > most c) |> List.map nameOf)

[<Fact>]
let ``REQ-MC-12.6 REQ-MC-12.4 at a Requirement one correlation value's own search never tested, only the agreement, all N validation Lives are run under that value beside the agreement's and its validation shares are theirs`` () =
    let check = Check()
    let s, stub = checkGap check
    let lived = validationLives AvailableSearch oneCandidate.secondCorrelation stub |> List.filter (fun r -> testedAmount r = 1000000.0) |> List.map _.n
    // The agreement's Lives 1 to 900, no bankrupt Life among them; then the measurement's, all 1,000.
    check.Equal("the validation Lives run there under the second value", [ 1..900 ] @ [ 1..1000 ], lived)
    // Its last 37 are bankrupt and the rest Stress-free.
    let measured = s.measurement.Value.byCorrelation |> List.find (fun m -> m.measuredCorrelation = oneCandidate.secondCorrelation)
    check.Equal("the counts", (37, 963), (measured.validation.bankrupt.count, measured.validation.stressFree.count))
    check.Near(0.037, measured.validation.bankrupt.share)
    check.Near(0.963, measured.validation.stressFree.share)

// =============================================================================
// Beside the names of names/f6-names.md

[<Fact>]
let ``REQ-MC-6.4 REQ-MC-12.4 a Run whose Lives fail in both of a candidate's searches names the same Life on one thread, on several and in shuffled task orders`` () =
    let check = Check()
    // Seventeen amounts passing from 40. The Total search's second Life at its first amount, 160, fails at once. The
    // Available search's third Life fails at the fifth amount it comes to, 40, and only after a pause, so on several threads
    // the Total search's failure is recorded first. The Run's order puts the Available search first.
    let chosen (r: LifeRequest) =
        r.scope.stockBondCorrelation = oneCandidate.firstCorrelation
        && isFrom Validation r
        && r.scope.variant = Baseline
        && ((r.scope.searchKind = AvailableSearch && testedAmount r = 40.0 && r.n = 3)
            || (r.scope.searchKind = TotalSearch && testedAmount r = 160.0 && r.n = 2))
    let runner =
        { new ILifeRunner with
            member _.runProjection request = Ok(defaultProjection oneCandidate.candidates request)
            member _.runRetirement request =
                if request.scope.searchKind = AvailableSearch && testedAmount request = 160.0 && request.n = 1 then
                    Threading.Thread.Sleep 50
                if chosen request then Error(RulesRowNotFound $"{request.scope.searchKind} {testedAmount request} {request.n}")
                else Ok(passesFrom 40.0 request) }
    let named =
        [ 1, LongestFirst; 4, LongestFirst; 8, Shuffled 11UL; 3, Shuffled 29UL; 1, Shuffled 11UL; 1, Shuffled 12UL; 1, Shuffled 13UL ]
        |> List.map (fun (threads, order) ->
            match FiTest.runAtStatedLives (onGrid 10.0 17 2) runner threads order with
            | Ok _ -> "no failure"
            | Error e -> $"{e}")
    check.Equal("the Life each Run names", List.replicate 7 $"""{RulesRowNotFound "AvailableSearch 40 3"}""", named)

[<Fact>]
let ``REQ-MC-14.1 a stored Run of a model version before the halving search is reported as having tested every amount on its grid`` () =
    let check = Check()
    let textOf (version: ModelVersion.ModelVersion) =
        reportedWith [] (fun r -> { r with stored = { r.stored with run = { r.stored.run with modelVersion = version } } }) |> Report.textOf
    let walked = "This Run tested every amount on the grid; the Requirement is the least amount from which every larger amount on the grid passed."
    check.Equal("said by 3.0, 3.1", [ true; false ], [ { ModelVersion.major = 3; ModelVersion.minor = 0 }; { ModelVersion.major = 3; ModelVersion.minor = 1 } ] |> List.map (fun v -> (textOf v).Contains walked))

[<Fact>]
let ``the run-time estimate is the sampled candidate's searches, their agreement and its measurement times the Run's candidates and searched variants, plus each group's Projection Lives and each Assumption Set's present position`` () =
    let check = Check()
    // Two Assumption Sets, one alternate rules set and the spouse's income: 6 searched variants (A, B, scheduled Social
    // Security, the spouse's income, the alternate rules, parameter uncertainty) and 4 groups of Projection Lives (A, B,
    // the alternate rules, parameter uncertainty). Two candidates, the first the present position: 12 candidate searches.
    let inputs = { inputs [ m 2027 1; m 2027 2 ] with assumptionSets = [ "A"; "B" ]; alternateRulesVersions = [ "alt" ]; spouseIncomeConfigured = true }
    let sample: EstimateSample =
        { sampleCandidate = m 2027 2
          sampleReachable = true
          sampleSearches = 2
          sampleAmountsTested = 9
          sampleGridAmounts = 16
          sampleProjectionLives = 4000L
          sampleProjectionSeconds = 8.0
          sampleSearchLives = 500L
          sampleSearchSeconds = 100.0
          sampleAgreementLives = 300L
          sampleAgreementSeconds = 40.0
          sampleMeasurementLives = 8000L
          sampleMeasurementSeconds = 200.0 }
    // The present position runs one pair where the measurement ran two searches' pairs, so it costs half.
    // Lives: 4 x 4,000 + 12 x (500 + 300 + 8,000) + 2 x 4,000 = 129,600. Seconds: 4 x 8 + 12 x (100 + 40 + 200)
    // + 2 x 100 = 4,312.
    let e = Estimate.project inputs sample
    check.Near(129600.0, e.projectedLives)
    check.Near(4312.0 / 3600.0, e.projectedHours)
    check.True("1.2 hours exceeds the warning", not e.exceedsWarning)
    // Ten times slower, 12 hours is past the 10 it warns above.
    let slow =
        Estimate.project inputs { sample with sampleProjectionSeconds = 80.0; sampleSearchSeconds = 1000.0; sampleAgreementSeconds = 400.0; sampleMeasurementSeconds = 2000.0 }
    check.Near(43120.0 / 3600.0, slow.projectedHours)
    check.True("12 hours does not exceed the warning", slow.exceedsWarning)
    // With no present-position candidate its measurements drop out: 129,600 - 8,000.
    check.Near(121600.0, (Estimate.project { inputs with candidates = [ m 2027 2; m 2027 3 ] } sample).projectedLives)

[<Fact>]
let ``the run-time estimate's sample is the middle candidate's own units under both correlation values, or, where a search there is unreachable, those of the candidate halfway on to the last`` () =
    let check = Check()
    let candidates = [ m 2030 7; m 2030 8; m 2030 9; m 2030 10; m 2030 11 ]
    // Passing from 40 in the Available search and from 70 in the Total under the first value, 20 dearer under the second.
    let outcome (unreachable: Month.Month list) (r: LifeRequest) =
        let dearer = if r.scope.stockBondCorrelation = oneCandidate.firstCorrelation then 0.0 else 20.0
        let least = (if r.scope.searchKind = AvailableSearch then 40.0 else 70.0) + dearer
        if isReplay r || r.pair = Unrescaled then fine
        elif List.contains r.candidate unreachable || testedAmount r < least then bankrupt
        else fine
    let sampleOf (unreachable: Month.Month list) =
        let inputs = { onGrid 10.0 17 2 with candidates = candidates; lives = 1000 }
        let stub = StubRunner(defaultProjection candidates, outcome unreachable)
        let sample = FiTest.estimateSample inputs stub 2 (fun work -> work (); 1.0) |> Result.defaultWith (fun e -> failwith $"{e}")
        let run = FiTest.runUnits inputs (StubRunner(defaultProjection candidates, outcome unreachable)) 2 LongestFirst (fun () -> 0.0) id nothingStored
        let units = (run |> Result.defaultWith (fun e -> failwith $"{e}")).results
        // The Run's own count of those units' Lives.
        let livesOf (kind: UnitOrder.UnitKind) =
            units
            |> List.filter (fun u ->
                UnitOrder.kindOf u.unitKey = kind
                && (match u.unitKey with
                    | UnitOrder.CandidateUnit(set, _, k)
                    | UnitOrder.MeasurementUnit(set, _, k) -> set.groupIndex = 0 && set.variantIndex = 0 && candidates[k] = sample.sampleCandidate
                    | _ -> false))
            |> List.sumBy _.unitLives
        sample, livesOf UnitOrder.CandidateKind, livesOf UnitOrder.MeasurementKind
    let middle, searchLives, measurementLives = sampleOf []
    check.Equal("the candidate", (m 2030 9, true, 2), (middle.sampleCandidate, middle.sampleReachable, middle.sampleSearches))
    check.Equal("its searches' Lives", searchLives, middle.sampleSearchLives)
    check.Equal("its measurement's Lives", (8000L, 8000L), (measurementLives, middle.sampleMeasurementLives))
    check.Equal("the Projection Lives", 4000L, middle.sampleProjectionLives)
    // From 160: 70, 30, 50, 40, 60 (Available, first value); 70, 30, 50, 60, 80 (second); 70, 30, 50, 60, 80, 90 (Total,
    // first); 70, 110, 90, 80, 100 (second). With the ceiling, 6 + 6 + 7 + 6 of the four searches' 17 amounts each.
    check.Equal("the amounts tested, and on the grids", (25, 68), (middle.sampleAmountsTested, middle.sampleGridAmounts))
    let later, laterSearch, _ = sampleOf [ m 2030 7; m 2030 8; m 2030 9 ]
    check.Equal("past an unreachable middle", (m 2030 10, true, laterSearch), (later.sampleCandidate, later.sampleReachable, later.sampleSearchLives))
    let none, _, _ = sampleOf candidates
    check.Equal("none reachable", (m 2030 11, false, 0L), (none.sampleCandidate, none.sampleReachable, none.sampleMeasurementLives))

[<Fact>]
let ``REQ-MC-14.7 a stored Run of a model version before the halving search is given no confirmation count`` () =
    let check = Check()
    let item = "Amounts tested above the least passing one to confirm it"
    let shown (version: ModelVersion.ModelVersion) =
        (reportedWith [] (fun r -> { r with stored = { r.stored with run = { r.stored.run with modelVersion = version } } }) |> Report.parameters)[item]
    check.Equal("3.0, 3.1", [ "not used: this Run tested every amount"; "2" ], [ shown { major = 3; minor = 0 }; shown { major = 3; minor = 1 } ])

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.4 a stored Run of model version 3.1 is reported as not having tested whether both correlations pass at its Requirements, and Runs of 3.0 and 3.2 are not`` () =
    let check = Check()
    let textOf (minor: int) =
        reportedWith [] (fun r -> { r with stored = { r.stored with run = { r.stored.run with modelVersion = { major = 3; minor = minor } } } }) |> Report.textOf
    let untested = "this Run did not test whether the one that found the smaller amount also passes at the larger, so the Requirement may not hold under both."
    check.Equal("said by 3.0, 3.1, 3.2", [ false; true; false ], [ 0; 1; 2 ] |> List.map (fun minor -> (textOf minor).Contains untested))
    // A 3.2 Run says that they agreed; neither earlier version does.
    let agreed = "until both have passed at the Requirement."
    check.Equal("agreement, said by 3.0, 3.1, 3.2", [ false; false; true ], [ 0; 1; 2 ] |> List.map (fun minor -> (textOf minor).Contains agreed))

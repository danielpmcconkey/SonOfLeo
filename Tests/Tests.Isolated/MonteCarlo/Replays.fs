module Tests.Isolated.MonteCarlo.Replays

open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.FiTest
open Business.FinancialServices.MonteCarlo.Replay
open Business.FinancialServices.MonteCarlo.Requirement
open Tests.Isolated.MonteCarlo.FiTestStubs

// Historical replays (REQ-MC-12.7) through FiTest.run with stand-in Lives (FiTestStubs). The invented market history
// runs 1926-01 to 2025-12 (1,200 months); the configured minimum window is 30 years (360 months); the candidate is
// 2030-07, so a window from it ends 2060-06 unless the Horizon comes first. What a replay Life does with the history it
// is given (which month it lives, where it stops, its Funded Ratio) is the Life's, tested on the real Life (slice 10).

let private withReplays (starts: Month.Month list) (inputs: FiTestInputs) = { inputs with replayStartMonths = starts }

// The replays that decide a grid point (lived to the window's end) of the main searches' Baseline.
let private decidingReplays (stub: StubRunner) =
    stub.Retirements
    |> List.filter (fun r -> isReplay r && r.stopAtWindowEnd && r.scope.variant = Baseline && r.scope.rulesVersion = "current")

let private startOf (request: LifeRequest) =
    match request.source with
    | Replay start -> start
    | FromFutureSet _ -> failwith "not a replay"

let private pairOf (request: LifeRequest) =
    match request.pair with
    | Pair(a, l) -> float a, float l
    | Unrescaled -> failwith "a replay at a tested pair was not rescaled"

// The default Projected Split, 100 : 300, and grid 0, 100, 200, 300: four Available pairs and four Total pairs.
let private testedPairs =
    [ 0.0, 300.0; 100.0, 300.0; 200.0, 300.0; 300.0, 300.0; 0.0, 0.0; 25.0, 75.0; 50.0, 150.0; 75.0, 225.0 ] |> List.sort

[<Fact>]
let ``REQ-MC-12.7 a replay start month whose history covers the minimum window gives one replay Life for each candidate, tested pair and Assumption Set`` () =
    let inputs = { inputs [ m 2030 7; m 2030 8 ] with assumptionSets = [ "A"; "B" ] } |> withReplays [ m 1966 1; m 1973 1 ]
    let _, stub = run inputs (passesFrom 0.0)
    let asked =
        decidingReplays stub
        |> List.groupBy (fun r -> r.scope.assumptionSet, r.candidate, pairOf r)
        |> List.map (fun (key, rs) -> key, rs |> List.map startOf |> List.sort)
        |> List.sort
    let expected =
        [ for set in [ "A"; "B" ] do
              for c in [ m 2030 7; m 2030 8 ] do
                  for p in testedPairs -> (set, c, p), [ m 1966 1; m 1973 1 ] ]
        |> List.sort
    Assert.Equal<((string * Month.Month * (float * float)) * Month.Month list) list>(expected, asked)

[<Fact>]
let ``REQ-MC-12.7 a replay start month whose history covers exactly the minimum window gives a replay`` () =
    // 1996-01 to 2025-12 is 360 months.
    let _, stub = run (oneCandidate |> withReplays [ m 1996 1 ]) (passesFrom 0.0)
    Assert.Equal<Month.Month list>([ m 1996 1 ], decidingReplays stub |> List.map startOf |> List.distinct)

[<Fact>]
let ``REQ-MC-12.7 a replay start month whose history covers one month less than the minimum window gives no replay`` () =
    // 1996-02 to 2025-12 is 359 months.
    let _, stub = run (oneCandidate |> withReplays [ m 1996 2 ]) (passesFrom 0.0)
    Assert.Empty(stub.Retirements |> List.filter isReplay)

[<Fact>]
let ``REQ-MC-12.7 a replay start month whose history covers the window cut short at the Horizon, though less than the configured minimum window, gives a replay`` () =
    // The Horizon's last month 2040-06: the window from 2030-07 is cut to 120 months. 2010-01 to 2025-12 holds 192
    // months: more than the cut window, less than the configured 360.
    let inputs = { oneCandidate with horizonLastMonth = m 2040 6 } |> withReplays [ m 2010 1 ]
    let _, stub = run inputs (passesFrom 0.0)
    Assert.Equal<Month.Month list>([ m 2010 1 ], decidingReplays stub |> List.map startOf |> List.distinct)

[<Fact>]
let ``REQ-MC-12.7 a replay starts from the state at the candidate of the validation median Life by countable wealth, rescaled to the tested pair`` () =
    // Validation Lives under the first correlation: Life n holds 1,000 n countable, so the median (rank 500) is Life 500;
    // every other Life set is ordered the other way (Life n holds 1,000 (1,001 − n): median Life 501). Each replay is
    // asked of Life 500 at the candidate, at a tested pair. (The rescaling itself is the Retirement Life's.)
    let cs = oneCandidate.candidates
    let projection (r: ProjectionRequest) =
        let rank = if r.futureSet = Validation && r.scope.stockBondCorrelation < 0.0 then r.n else 1001 - r.n
        flatRecord cs (250.0 * float rank) (1000.0 * float rank) 1.0
    let _, stub = runWith (oneCandidate |> withReplays [ m 1966 1 ]) projection (passesFrom 0.0)
    let replays = decidingReplays stub
    Assert.Equal<(int * Month.Month) list>([ 500, m 2030 7 ], replays |> List.map (fun r -> r.n, r.candidate) |> List.distinct)
    // The Split is then 125,000 : 375,000 (one quarter available): Available pairs (a, 375,000), Total (a/4, 3a/4).
    let expectedPairs =
        [ 0.0, 375000.0; 100.0, 375000.0; 200.0, 375000.0; 300.0, 375000.0; 0.0, 0.0; 25.0, 75.0; 50.0, 150.0; 75.0, 225.0 ]
        |> List.sort
    Assert.Equal<(float * float) list>(expectedPairs, replays |> List.map pairOf |> List.distinct |> List.sort)

[<Fact>]
let ``REQ-MC-12.7 each Assumption Set's replays start from that set's own validation median Life under the first correlation value`` () =
    // Set A's validation Lives under the first correlation rank by n (median Life 500); set B's the other way (median
    // Life 501). Under the second correlation, and on the test set, each set's order is reversed.
    let inputs = { oneCandidate with assumptionSets = [ "A"; "B" ] } |> withReplays [ m 1966 1 ]
    let cs = inputs.candidates
    let projection (r: ProjectionRequest) =
        let ascending = (r.scope.assumptionSet = "A") = (r.futureSet = Validation && r.scope.stockBondCorrelation < 0.0)
        let rank = if ascending then r.n else 1001 - r.n
        flatRecord cs (250.0 * float rank) (1000.0 * float rank) 1.0
    let _, stub = runWith inputs projection (passesFrom 0.0)
    let bySet = decidingReplays stub |> List.map (fun r -> r.scope.assumptionSet, r.n) |> List.distinct |> List.sort
    Assert.Equal<(string * int) list>([ "A", 500; "B", 501 ], bySet)

[<Fact(Skip = "carried to slice 10: which month of history a replay Life lives in each month is the Retirement Life's (it builds the replay Future from the request)")>]
let ``REQ-MC-12.7 a replay's month at the candidate lives the history of the replay start month, and each later month the next month of history`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact(Skip = "carried to slice 10: how long a replay Life lives is the Retirement Life's")>]
let ``REQ-MC-12.7 a replay whose history ends before the Horizon lives as many months as history holds`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact(Skip = "carried to slice 10: how long a replay Life lives is the Retirement Life's")>]
let ``REQ-MC-12.7 a replay whose history runs past the Horizon stops at the Horizon`` () =
    Assert.Fail "placeholder: not yet written"

// One replay (1966-01) whose outcome is chosen; every Monte Carlo Life fine.
let private judged (horizonLastMonth: Month.Month) (replay: RetirementOutcome) =
    let inputs = { oneCandidate with horizonLastMonth = horizonLastMonth } |> withReplays [ m 1966 1 ]
    let result, _ = run inputs (fun r -> if isReplay r then replay else fine)
    (mainGroup "A" result |> baselineAt 0).availableSearch

let private atWindowEnd (fundedRatio: float) =
    { fine with replayWindow = Some { windowEnd = m 2060 6; fundedRatioAtWindowEnd = fundedRatio } }

// Passing, every grid amount passes and the Requirement is zero; failing, every grid amount fails on the replay.
let private verdict (search: SearchOutcome) =
    search.requirement, search.searchesByCorrelation |> List.map (fun c -> c.points |> Array.forall _.failedOnReplay)

[<Fact>]
let ``REQ-MC-12.7 a replay never bankrupt whose Funded Ratio at the window's end equals K passes`` () =
    Assert.Equal((reachable 0.0, [ false; false ]), judged (m 2070 6) (atWindowEnd 1.0) |> verdict)

[<Fact>]
let ``REQ-MC-12.7 a replay never bankrupt whose Funded Ratio at the window's end is below K fails`` () =
    Assert.Equal((Unreachable, [ true; true ]), judged (m 2070 6) (atWindowEnd 0.99) |> verdict)

[<Fact>]
let ``REQ-MC-12.7 a replay whose Funded Ratio falls below K inside the window but is at least K at the window's end passes`` () =
    let dipping =
        { atWindowEnd 1.2 with
            lowestFundedRatio = 0.5
            lowestFundedRatioMonth = m 2045 1
            stressFree = false }
    Assert.Equal((reachable 0.0, [ false; false ]), judged (m 2070 6) dipping |> verdict)

[<Fact>]
let ``REQ-MC-12.7 a replay bankrupt in the window's last month fails`` () =
    let bankruptLast = { bankruptAt (m 2060 6) 10.0 with replayWindow = Some { windowEnd = m 2060 6; fundedRatioAtWindowEnd = 1.5 } }
    Assert.Equal((Unreachable, [ true; true ]), judged (m 2070 6) bankruptLast |> verdict)

[<Fact>]
let ``REQ-MC-12.7 a replay bankrupt in the month after the window ends passes when its Funded Ratio at the window's end is at least K`` () =
    let bankruptAfter = { bankruptAt (m 2060 7) 10.0 with replayWindow = Some { windowEnd = m 2060 6; fundedRatioAtWindowEnd = 1.0 } }
    Assert.Equal((reachable 0.0, [ false; false ]), judged (m 2070 6) bankruptAfter |> verdict)

[<Fact>]
let ``REQ-MC-12.7 the window is the configured minimum window counted from the candidate, not from the replay start month`` () =
    // Replays from 1966-01 and 1973-01 at the 2030-07 candidate: both windows end 2060-06 (2030-07 + 359 months), not
    // 1995-12 or 2002-12.
    let inputs = oneCandidate |> withReplays [ m 1966 1; m 1973 1 ]
    let result, _ = run inputs (passesFrom 0.0)
    let records = (mainGroup "A" result |> baselineAt 0).availableSearch.measurement.Value.replaysAtRequirement
    Assert.Equal<(Month.Month * Month.Month) list>([ m 1966 1, m 2060 6; m 1973 1, m 2060 6 ], records |> List.map (fun r -> r.startMonth, r.windowEnd))

[<Fact>]
let ``REQ-MC-12.7 when the Horizon comes before the window's end the window ends at the Horizon and the replay is judged there`` () =
    // The Horizon's last month 2040-06, before 2060-06: the replay's window ends there, and it passes on its Funded
    // Ratio of 1.0 (= K) there.
    let replay = { fine with replayWindow = Some { windowEnd = m 2040 6; fundedRatioAtWindowEnd = 1.0 } }
    let search = judged (m 2040 6) replay
    Assert.Equal((reachable 0.0, [ false; false ]), search |> verdict)
    Assert.Equal<(Month.Month * bool) list>([ m 2040 6, true ], search.measurement.Value.replaysAtRequirement |> List.map (fun r -> r.windowEnd, r.passed))

[<Fact(Skip = "carried to slice 10: how far a replay Life lives past its window is the Retirement Life's")>]
let ``REQ-MC-12.7 a replay's recorded Life continues past the window's end until history runs out or the Horizon, whichever comes first`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact(Skip = "carried to slice 10: the Funded Ratio is computed by the Retirement Life")>]
let ``REQ-MC-12.7 the same replay judged under two Assumption Sets with different expected inflation gets, under each, the Funded Ratio computed at that set's expected inflation`` () =
    Assert.Fail "placeholder: not yet written"

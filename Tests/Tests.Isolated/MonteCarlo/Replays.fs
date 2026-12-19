module Tests.Isolated.MonteCarlo.Replays

open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.FiTest
open Business.FinancialServices.MonteCarlo.Replay
open Business.FinancialServices.MonteCarlo.Requirement
open Tests.Isolated.MonteCarlo.FiTestStubs

module WL = Tests.Isolated.MonteCarlo.WorkingLife
module RS = Tests.Isolated.MonteCarlo.Rescale
module RL = Tests.Isolated.MonteCarlo.RetirementLife
module RPL = Tests.Isolated.MonteCarlo.ReplayLife
module RMT = Tests.Isolated.MonteCarlo.RetirementMonth
module F = Tests.Isolated.MonteCarlo.Funding
module LS = Business.FinancialServices.MonteCarlo.LifeState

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

// ---------------------------------------------------------------------------------------------
// The real replay Life (slice 10): the Future the Life runner builds for a replay (LifeRunner.replayFuture) and the
// Retirement Life lived on it, on ReplayLife.fs's household (born 15 January 1970, the Horizon at 80: its last month
// January 2050), retiring at the candidate with household cash 100,000 and nothing charged; or the runner itself.
// ---------------------------------------------------------------------------------------------

/// The replay Life from the start month at the candidate, traced (not rescaled).
let private tracedReplay (start: Month.Month) (candidate: Month.Month) =
    let c, i = RPL.replayLife (RPL.replayHousehold ()) (RMT.zeroFuture ()) start candidate (fun fx -> F.putCash fx 100000.0)
    RS.traceWith i c Unrescaled

/// The history's last month.
let private historyLast () = RPL.history.Value.firstMonth |> Month.addMonths (RPL.history.Value.stock.Length - 1)

/// The runner on the plain household (the Horizon at 80) with the configuration changed as given; the Start State's
/// own money.
let private replayRunner (configure: HouseholdConfig.Configuration -> HouseholdConfig.Configuration) =
    let x = F.setup F.bornJan1970 |> RS.horizon 80 (m 2029 6) |> RMT.configure configure
    let ctx = (RMT.buildOn x (RMT.zeroFuture ())).ctx
    ctx, LifeRunner.create (RL.runnerInputsFor ctx)

let private replayRequest (scope: Scope) (start: Month.Month) (candidate: Month.Month) (stop: bool) : LifeRequest =
    { RL.requestFor scope 1 candidate Unrescaled with
        source = Replay start
        stopAtWindowEnd = stop }

/// The last year whose December the Life lived (ruling 4: a year-end is recorded only for such a year).
let private lastYearEnd (o: RetirementOutcome) = (List.last o.yearEnds).year

[<Fact>]
let ``REQ-MC-12.7 a replay's month at the candidate lives the history of the replay start month, and each later month the next month of history`` () =
    let check = WL.Check()
    // Replay start 1973-01 at the candidate 2027-06. The runner's replay Future holds, from the candidate's month on,
    // the history from 1973-01 month by month (stock, bond, bill returns and inflation), and before it the starting
    // Projection Life's (zero) Future. The Life's first month, June 2027, earns household cash 100,000 × 1973-01's
    // bill return.
    let start = m 1973 1
    let candidate = m 2027 6
    let future, _, _ = RPL.replayOn (RPL.replayHousehold ()) (RMT.zeroFuture ()) start candidate
    let h = RPL.history.Value
    let k = RPL.historyIndex start
    let first = Month.monthsFrom future.firstMonth candidate
    check.Near(0.0, future.stockTotal[first - 1])
    for j in 0..23 do
        check.Near(h.stock[k + j], future.stockTotal[first + j])
        check.Near(h.bond[k + j], future.bondTotal[first + j])
        check.Near(h.cash[k + j], future.cash[first + j])
        check.Near(h.inflation[k + j], future.inflation[first + j])
    let t = tracedReplay start candidate
    check.True("the Life's first month is the candidate's", (t.months.Head.month = candidate))
    check.Near(100000.0 * h.cash[k], float t.months.Head.growth.interest)

[<Fact>]
let ``REQ-MC-12.7 a replay whose history ends before the Horizon lives as many months as history holds`` () =
    let check = WL.Check()
    // Replay start 100 months before history's last month, at the candidate 2027-01: 100 months of history, so the
    // Life lives 2027-01 to 2035-04 (100 months), short of the Horizon (January 2050), and is not bankrupt.
    let start = historyLast () |> Month.addMonths -99
    let t = tracedReplay start (m 2027 1)
    check.Int(100, t.months.Length)
    check.True("the last month is April 2035", ((List.last t.months).month = m 2035 4))
    check.True("not bankrupt", t.outcome.bankruptcy.IsNone)

[<Fact>]
let ``REQ-MC-12.7 a replay whose history runs past the Horizon stops at the Horizon`` () =
    let check = WL.Check()
    // Replay start 1950-01 at the candidate 2027-01: history holds far more than the 277 months to the Horizon's last
    // month, January 2050, where the Life stops.
    let t = tracedReplay (m 1950 1) (m 2027 1)
    check.True("history holds more months than the Life lives", (Month.monthsFrom (m 1950 1) (historyLast ()) + 1 > 277))
    check.Int(277, t.months.Length)
    check.True("the last month is January 2050", ((List.last t.months).month = m 2050 1))

// One replay (1966-01) whose outcome is chosen; every Monte Carlo Life fine.
let private judged (horizonLastMonth: Month.Month) (replay: RetirementOutcome) =
    let inputs = { oneCandidate with horizonLastMonth = horizonLastMonth } |> withReplays [ m 1966 1 ]
    let result, _ = run inputs (fun r -> if isReplay r then replay else fine)
    (mainGroup "A" result |> baselineAt 0).availableSearch

let private atWindowEnd (fundedRatio: float) =
    { fine with replayWindow = Some { windowEnd = m 2060 6; fundedRatioAtEndOfLivedWindow = fundedRatio } }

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
    let bankruptLast = { bankruptAt (m 2060 6) 10.0 with replayWindow = Some { windowEnd = m 2060 6; fundedRatioAtEndOfLivedWindow = 1.5 } }
    Assert.Equal((Unreachable, [ true; true ]), judged (m 2070 6) bankruptLast |> verdict)

[<Fact>]
let ``REQ-MC-12.7 a replay bankrupt in the month after the window ends passes when its Funded Ratio at the window's end is at least K`` () =
    let bankruptAfter = { bankruptAt (m 2060 7) 10.0 with replayWindow = Some { windowEnd = m 2060 6; fundedRatioAtEndOfLivedWindow = 1.0 } }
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
    let replay = { fine with replayWindow = Some { windowEnd = m 2040 6; fundedRatioAtEndOfLivedWindow = 1.0 } }
    let search = judged (m 2040 6) replay
    Assert.Equal((reachable 0.0, [ false; false ]), search |> verdict)
    Assert.Equal<(Month.Month * bool) list>([ m 2040 6, true ], search.measurement.Value.replaysAtRequirement |> List.map (fun r -> r.windowEnd, r.passed))

[<Fact>]
let ``REQ-MC-12.7 a replay's recorded Life continues past the window's end until history runs out or the Horizon, whichever comes first`` () =
    let check = WL.Check()
    // The real runner; the minimum window configured as 5 years, so a replay at the candidate 2027-06 has its window
    // end 2032-05 (before the Horizon's January 2050). Lives are seen through their year-end records (a year's is
    // recorded only when its December is lived).
    // - From 120 months before history's last month: history runs out in May 2037. The recorded Life (not stopped at
    //   the window's end) lives Decembers to 2036; the deciding Life (stopped there) only to 2031.
    // - From 1950-01: history outlasts the Horizon; the recorded Life lives to January 2050, its last December 2049.
    let ctx, runner = replayRunner (fun c -> { c with test = { c.test with replays = { c.test.replays with minimumWindowYears = 5 } } })
    let scope = RL.scopeFor ctx "Vanguard" -0.3
    let candidate = m 2027 6
    let shortHistory = historyLast () |> Month.addMonths -119
    let recorded = runner.RunRetirement(replayRequest scope shortHistory candidate false) |> WL.orFail
    let deciding = runner.RunRetirement(replayRequest scope shortHistory candidate true) |> WL.orFail
    check.True("the window ends May 2032", (recorded.replayWindow |> Option.map _.windowEnd = Some(m 2032 5)))
    check.True("the recorded Life is not bankrupt", recorded.bankruptcy.IsNone)
    check.Int(2036, lastYearEnd recorded)
    check.Int(2031, lastYearEnd deciding)
    let longHistory = runner.RunRetirement(replayRequest scope (m 1950 1) candidate false) |> WL.orFail
    check.True("the long replay is not bankrupt", longHistory.bankruptcy.IsNone)
    check.Int(2049, lastYearEnd longHistory)

[<Fact>]
let ``REQ-MC-12.7 the same replay judged under two Assumption Sets with different expected inflation gets, under each, the Funded Ratio computed at that set's expected inflation`` () =
    let check = WL.Check()
    // The real runner; a fixed Floor of 10,000 a month (more than Social Security, so the Funded Ratio is finite) and
    // the minimum window configured as 5 years. The replay from 1966-01 at the candidate 2027-06, judged to its window's end (May 2032, before the
    // Horizon, where the Funded Ratio has the Floor still to come), under Vanguard (expected inflation
    // 2.0%) and J.P. Morgan (2.4%). Each set's Funded Ratio at the window's end is the one of the Life lived here on
    // that set's replay Future from that set's Projection Life 1, with the Funded Ratio at that set's expected
    // inflation, and not the one at the other set's.
    let ctx, runner =
        replayRunner (
            RMT.withFloor [ RMT.fixedLine "Example groceries" 10000.0 ]
            >> fun c -> { c with test = { c.test with replays = { c.test.replays with minimumWindowYears = 5 } } }
        )
    let candidate = m 2027 6
    let start = m 1966 1
    let c = HouseholdConfig.configuration ctx.household
    let livedAt (set: string) (inflation: float) =
        let s = RL.setNamed set
        let scope = RL.scopeFor ctx set -0.3
        let projection, tables = LifeRunner.futureFor ctx s scope Validation 1 |> WL.orFail
        let output = ProjectionLife.run ctx projection tables 1 |> WL.orFail
        let snapshot = output.snapshots[Month.monthsFrom output.record.firstCandidate candidate]
        let path = DeterministicPath.forAssumptionSet s c.economy.inflationAtAsOf |> WL.orFail
        let future, replayTables, historyEnds =
            LifeRunner.replayFuture (RL.runnerInputsFor ctx) ctx path projection start candidate |> WL.orFail
        let i: Life.RetirementInputs =
            { ctx = ctx
              future = future
              tables = replayTables
              path = path
              fundedRatioRates = FundedRatio.rates inflation c.test.realDiscountRate ctx.settings.medicalTrend ctx.settings.realWageDifferential
              retirementDate = candidate
              socialSecurityPaid = RetirementMonth.Payable
              spouseIncomeCounted = false
              replayWindowEnd = Some(m 2032 5)
              stopAtWindowEnd = true
              historyEnds = Some historyEnds
              life = "independent" }
        (Life.runRetirement i snapshot Unrescaled |> WL.orFail).replayWindow.Value.fundedRatioAtEndOfLivedWindow
    for set, own, other in [ "Vanguard", 0.02, 0.024; "J.P. Morgan", 0.024, 0.02 ] do
        let byRunner =
            (runner.RunRetirement(replayRequest (RL.scopeFor ctx set -0.3) start candidate true) |> WL.orFail).replayWindow.Value
        check.True(sprintf "%s's window ends May 2032" set, (byRunner.windowEnd = m 2032 5))
        check.True(sprintf "%s's Funded Ratio is finite" set, (System.Double.IsFinite byRunner.fundedRatioAtEndOfLivedWindow))
        check.Near(livedAt set own, byRunner.fundedRatioAtEndOfLivedWindow)
        check.True(sprintf "%s's is not the Funded Ratio at the other set's expected inflation" set, (abs (livedAt set other - byRunner.fundedRatioAtEndOfLivedWindow) > 1e-6))

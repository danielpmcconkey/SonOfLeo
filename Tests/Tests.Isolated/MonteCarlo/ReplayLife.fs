module Tests.Isolated.MonteCarlo.ReplayLife

// A historical replay Life (REQ-MC-5.9, 12.7, 12.10): the Future the Life runner builds for a replay
// (LifeRunner.replayFuture: the starting Projection Life's Future to the candidate, then the market history from the
// replay start month) and the Life lived on it. The expected figures are read from the market history itself
// (MarketHistory.csv, through the embedded copy) and the Historical Assumption Set's income yields, never from the
// code under test.
//
// The default household of Rescale.fs with the Horizon at 80 (January 2050) retires in January 2027; the starting Projection Life's
// Future is zero in every series (so its stock index is 1 at its Peak, and its cumulative inflation 1, at the
// candidate) unless the test sets it. Replay start month 1990-01 unless the test says otherwise.

open System
open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Ui.InterfaceBridge.BoundaryConverters
open Tests.Isolated.MonteCarlo.WorkingLife
open Tests.Isolated.MonteCarlo.Rescale
open Tests.Isolated.MonteCarlo.RetirementLife

module LS = Business.FinancialServices.MonteCarlo.LifeState
module F = Tests.Isolated.MonteCarlo.Funding
module RMT = Tests.Isolated.MonteCarlo.RetirementMonth

let history = lazy (MonteCarloDataConverters.embeddedMarketHistory () |> orFailApp)

/// The history's index of a month.
let historyIndex (month: Month.Month) = Month.monthsFrom history.Value.firstMonth month

let historical = lazy (setNamed "Historical")

/// The replay's Future from the candidate given, on the household's context: the projection's Future (zero, or as
/// given) to the candidate, then history from the start month.
let replayOn (setup: F.Setup) (projection: Future) (start: Month.Month) (candidate: Month.Month) =
    let fx = RMT.buildOn setup projection
    let path = DeterministicPath.forAssumptionSet historical.Value (configuration fx.ctx.household).economy.inflationAtAsOf |> orFail
    LifeRunner.replayFuture (runnerInputsFor fx.ctx) fx.ctx path projection start candidate |> orFail

/// The replay Life: the household on the replay's Future (its money the test's), lived from the candidate as the
/// runner lives it (the window to the Horizon, history's last month).
let replayLife (setup: F.Setup) (projection: Future) (start: Month.Month) (candidate: Month.Month) (money: F.Fx -> unit) =
    let future, _, historyEnds = replayOn setup projection start candidate
    let c = lifeCase setup future candidate money
    c, { inputs c with replayWindowEnd = Some c.fx.ctx.runTables.lastMonth; historyEnds = Some historyEnds }

let start1990 = Month.create 1990 1

/// The default household with the Horizon at 80 (15 January 2050), so the replay's Future reaches every rules year its
/// tables need.
let replayHousehold () = F.setup F.bornJan1970 |> horizon 80 (m 2029 6)

[<Fact>]
let ``REQ-MC-5.9 a replay Life's stocks and bonds grow in each month by that history month's stock and government bond total returns`` () =
    let check = Check()
    // Roth IRA stocks 100,000 and bonds 50,000 (all basis); nothing charged, so nothing is withdrawn. Each holding grows
    // by its history month's return first; the month's arrangement then exchanges the Roth bonds into stocks (no bond
    // bucket is set), so after January the Roth holds 100,000(1 + stock) + 50,000(1 + bond) in stocks, and after
    // February that sum times February's (1 + stock).
    let c, i =
        replayLife (replayHousehold ()) (zeroFuture ()) start1990 (m 2027 1) (fun fx ->
            F.put fx F.acctRothIra Stocks 100000.0
            F.put fx F.acctRothIra Bonds 50000.0
            F.putBasis fx F.acctRothIra 150000.0)
    let h = history.Value
    let k = historyIndex start1990
    let pair = pairOf 150000.0 0.0
    let january = 100000.0 * (1.0 + h.stock[k]) + 50000.0 * (1.0 + h.bond[k])
    let _, afterJanuary = liveWith { i with historyEnds = Some(m 2027 1) } c pair
    check.Near(january, classOf c afterJanuary F.acctRothIra Stocks + classOf c afterJanuary F.acctRothIra Bonds)
    let _, afterFebruary = liveWith { i with historyEnds = Some(m 2027 2) } c pair
    check.Near(january * (1.0 + h.stock[k + 1]), classOf c afterFebruary F.acctRothIra Stocks + classOf c afterFebruary F.acctRothIra Bonds)

[<Fact>]
let ``REQ-MC-5.9 a replay Life's inflation in each month is that history month's change in consumer prices`` () =
    let check = Check()
    let future, tables, _ = replayOn (replayHousehold ()) (zeroFuture ()) start1990 (m 2027 1)
    let h = history.Value
    let k = historyIndex start1990
    let first = Month.monthsFrom future.firstMonth (m 2027 1)
    for j in 0..35 do
        check.Near(h.inflation[k + j], future.inflation[first + j])
    // The Life's year end 2027 is at the product of 1990's twelve months (the projection's December 2026 had none).
    let c, i = replayLife (replayHousehold ()) (zeroFuture ()) start1990 (m 2027 1) (fun fx -> F.putCash fx 10000.0)
    let outcome, _ = liveWith i c (pairOf 10000.0 0.0)
    let byHand = [ 0..11 ] |> List.fold (fun acc j -> acc * (1.0 + h.inflation[k + j])) 1.0
    check.Within(1e-12, byHand, outcome.yearEnds.Head.cumulativeInflation)
    check.Within(1e-12, byHand, tables.cumulativeInflation[first + 12])

[<Fact>]
let ``REQ-MC-5.9 a replay Life's household cash earns that history month's Treasury bill return, not inflation plus the real cash spread`` () =
    let check = Check()
    let c, i = replayLife (replayHousehold ()) (zeroFuture ()) start1990 (m 2027 1) (fun fx -> F.putCash fx 100000.0)
    let h = history.Value
    let k = historyIndex start1990
    let t = traceWith { i with historyEnds = Some(m 2027 2) } c (pairOf 100000.0 0.0)
    check.Near(100000.0 * h.cash[k], float t.months.Head.growth.interest)
    let _, s = liveWith { i with historyEnds = Some(m 2027 2) } c (pairOf 100000.0 0.0)
    check.Near(100000.0 * (1.0 + h.cash[k]) * (1.0 + h.cash[k + 1]), cashIn s)
    // The bill return is not the month's inflation plus any spread the Historical set would add.
    check.True("the bill return differs from inflation", h.cash[k] <> h.inflation[k])

[<Fact>]
let ``REQ-MC-5.9 a replay Life's brokerage stock income is the Historical Assumption Set's stock income yield over twelve, the rest of the history's total return being price return`` () =
    let check = Check()
    let y = historical.Value.stocks.incomeYield.value / 12.0
    let c, i = replayLife (replayHousehold ()) (zeroFuture ()) start1990 (m 2027 1) (fun fx -> F.put fx F.acctBrokerage Stocks 100000.0)
    let h = history.Value
    let k = historyIndex start1990
    let cutJanuary = { i with historyEnds = Some(m 2027 1) }
    let t = traceWith cutJanuary c (pairOf 100000.0 0.0)
    check.True("the Historical set has a stock income yield", y > 0.0)
    check.Near(100000.0 * y, float t.months.Head.growth.qualifiedDividends)
    let _, s = liveWith cutJanuary c (pairOf 100000.0 0.0)
    check.Near(100000.0 * (1.0 + h.stock[k] - y), classOf c s F.acctBrokerage Stocks)

[<Fact>]
let ``REQ-MC-5.9 a replay Life's brokerage bond income is the Historical Assumption Set's bond income yield over twelve, the rest of the history's total return being price return`` () =
    let check = Check()
    let y = historical.Value.bonds.incomeYield.value / 12.0
    // The brokerage's bonds are kept at the arrangement.
    let c, i = replayLife (replayHousehold ()) (zeroFuture ()) start1990 (m 2027 1) (fun fx -> F.put fx F.acctBrokerage Bonds 100000.0)
    let h = history.Value
    let k = historyIndex start1990
    let cutJanuary = { i with historyEnds = Some(m 2027 1) }
    let t = traceWith cutJanuary c (pairOf 100000.0 0.0)
    check.True("the Historical set has a bond income yield", y > 0.0)
    check.Near(100000.0 * y, float t.months.Head.growth.interest)
    let _, s = liveWith cutJanuary c (pairOf 100000.0 0.0)
    check.Near(100000.0 * (1.0 + h.bond[k] - y), classOf c s F.acctBrokerage Bonds)

[<Fact>]
let ``REQ-MC-12.7 a replay Life carries the starting Life's stock index and Equity Peak at the candidate and moves the index on from there by the history's stock returns`` () =
    let check = Check()
    // The starting Life's stocks fall 30% in December 2026: at the candidate's start its index is 0.7 and its Peak 1.
    let projection = stocksAt [ 0, -0.30 ]
    let _, tables, _ = replayOn (replayHousehold ()) projection start1990 (m 2027 1)
    let h = history.Value
    let k = historyIndex start1990
    let j = at 2027 1
    let january = 0.7 * (1.0 + h.stock[k])
    let february = january * (1.0 + h.stock[k + 1])
    check.Near(0.7, tables.stockIndex[j - 1])
    check.Near(january, tables.stockIndex[j])
    check.Near(february, tables.stockIndex[j + 1])
    check.Near(max 1.0 january, tables.equityPeak[j])
    check.Near(max 1.0 (max january february), tables.equityPeak[j + 1])

[<Fact>]
let ``REQ-MC-12.7 a replay Life started from a Projection Life's state rescaled to a tested pair holds that pair at the candidate`` () =
    let check = Check()
    // The starting state: household cash 10,000, brokerage stocks 40,000 (available 50,000) and Rollover IRA 100,000
    // (locked); the starting Life's cumulative inflation at the candidate 1.02 (December 2026). Pair (80,000; 30,000):
    // 81,600 available and 30,600 locked at the candidate.
    let projection = inflatedFuture 0.02
    let c, i =
        replayLife (replayHousehold () |> F.noRuleOf55) projection start1990 (m 2027 1) (fun fx ->
            F.putCash fx 10000.0
            F.put fx F.acctBrokerage Stocks 40000.0
            F.put fx F.acctRolloverIra Stocks 100000.0)
    let s = LS.ofSnapshot c.fx.ctx.layout c.snapshot
    let rescaling = Life.start i (pairOf 80000.0 30000.0) s |> orFail
    check.Near(81600.0, cashIn s + balIn c s F.acctBrokerage)
    check.Near(30600.0, balIn c s F.acctRolloverIra)
    check.Near(81600.0, float rescaling.Value.target.available)
    check.Near(30600.0, float rescaling.Value.target.locked)

[<Fact>]
let ``REQ-MC-12.10 a replay started from the median Life's own state at the candidate lives the history from exactly that state, not rescaled`` () =
    let check = Check()
    // Through the runner: the replay from 1990-01 of Projection Life 2 (as if it were the median Life), not rescaled,
    // against the same Life lived here from Projection Life 2's own state on the replay's Future.
    let ctx = runnerContext ()
    let set = setNamed "Vanguard"
    let scope = scopeFor ctx "Vanguard" -0.3
    let inputs = runnerInputsFor ctx
    let runner = LifeRunner.create inputs
    let candidate = m 2027 6
    let future, tables = LifeRunner.futureFor ctx set scope Validation 2 |> orFail
    let output = ProjectionLife.run ctx future tables 2 |> orFail
    let own = output.snapshots[Month.monthsFrom output.record.firstCandidate candidate]
    let path = DeterministicPath.forAssumptionSet set (configuration ctx.household).economy.inflationAtAsOf |> orFail
    let replayFuture, replayTables, historyEnds = LifeRunner.replayFuture inputs ctx path future start1990 candidate |> orFail
    let c = configuration ctx.household
    let lifeInputs: Life.RetirementInputs =
        { ctx = ctx
          future = replayFuture
          tables = replayTables
          path = path
          fundedRatioRates = FundedRatio.rates set.inflationRate.value c.test.realDiscountRate ctx.settings.medicalTrend ctx.settings.realWageDifferential
          retirementDate = candidate
          socialSecurityPaid = Business.FinancialServices.MonteCarlo.RetirementMonth.Payable
          spouseIncomeCounted = false
          replayWindowEnd = Some(LifeRunner.windowEnd c.test.replays.minimumWindowYears ctx.runTables.lastMonth candidate)
          stopAtWindowEnd = false
          historyEnds = Some historyEnds
          life = "independent replay" }
    let request = { requestFor scope 2 candidate Unrescaled with source = Replay start1990 }
    let byRunner = runner.RunRetirement request |> orFail
    let traced = Life.traceRetirement lifeInputs own Unrescaled |> orFail
    check.True("not rescaled", traced.rescaling.IsNone)
    check.True("the runner's replay is the Life from the median Life's own state", (byRunner = traced.outcome))
    let rescaled = Life.runRetirement lifeInputs own (pairOf 100000.0 100000.0) |> orFail
    check.True("and not a rescaled one", (byRunner <> rescaled))


module Tests.Isolated.MonteCarlo.Rescale

// Rescaling a Projection Life's state to a tested pair (REQ-MC-6.2), and starting from a Life's own state not rescaled
// (REQ-MC-12.10, REQ-MC-12.13).
//
// Each test builds the exemplar household on RetirementMonth.fs's harness (Funding.fs's setup, the quiet configuration
// made `plain`: no Floor, Lump Sums, healthcare cost, rental or spouse income unless the test gives them), lives the
// working months from the as-of month (December 2026) to the month before the Retirement Date through
// WorkingLife.step, then empties every holding, household cash and contribution basis and puts in only the money the
// test is about (cost basis equal to value). That state stands for Projection Life n's state at the Retirement Date.
// The Life is started from it by Life.start (the rescaling, with the Life's own cumulative inflation) or lived by
// Life.traceRetirement / Life.runRetirementOn. Expected figures are by hand beside each test.
//
// Persons (REQ-MC-6.5, a Person's age in a month is their age on its first day): the primary Person born 15 January
// 1970 (57 in 2027, turned 55 in 2025, 59½ on 15 July 2029) and the exemplar spouse born 3 September 1978 (48 in 2027),
// unless the test says otherwise. The named last employer plan (Example 401k) permits partial withdrawals after
// separation in the exemplar; the policy rolls the Roth 401k into the Roth IRA at the Retirement Date.

open System
open Xunit
open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Tests.Isolated.MonteCarlo.WorkingLife

module Exemplar = Tests.Helpers.MonteCarloExemplar
module LS = Business.FinancialServices.MonteCarlo.LifeState
module Ctx = Business.FinancialServices.MonteCarlo.InitialState
module RM = Business.FinancialServices.MonteCarlo.RetirementMonth
module DP = Business.FinancialServices.MonteCarlo.DeterministicPath
module F = Tests.Isolated.MonteCarlo.Funding
module RMT = Tests.Isolated.MonteCarlo.RetirementMonth

// ---------------------------------------------------------------------------------------------
// Harness (also used by FundedRatio.fs, RetirementLife.fs and ReplayLife.fs; Check is WorkingLife.fs's)
// ---------------------------------------------------------------------------------------------

let usd (x: float) = x * 1.0<usd>
let today (x: float) = x * 1.0<usdToday>

/// The plan's path with every expected value zero.
let flatPath: DP.DeterministicPath =
    { stock = 0.0
      bond = 0.0
      inflation = 0.0
      cash = 0.0
      stockYield = 0.0
      bondYield = 0.0 }

/// A Future from December 2026 (its month 0) with every series zero for 360 months.
let zeroFuture () = RMT.zeroFuture ()

/// The Future's index of a month.
let at (year: int) (month: int) = RMT.at year month

/// The primary Person's Horizon at the age given, the search ending at the month given (before the Horizon).
let horizon (age: int) (searchEnd: Month.Month) (x: F.Setup) : F.Setup =
    x |> RMT.configure (fun c -> { c with horizonAge = age; test = { c.test with searchEnd = searchEnd } })

/// The default household: the primary Person born 15 January 1970 with the Horizon at 60 (15 January 2030), so a Life's
/// last month is January 2030.
let lifeHousehold () = F.setup F.bornJan1970 |> horizon 60 (m 2029 6)

type LifeCase =
    { fx: F.Fx
      future: Future
      retirementDate: Month.Month
      snapshot: float[] }

/// Empties every holding, household cash and contribution basis (the working months' money).
let emptyMoney (fx: F.Fx) =
    let s = fx.s
    for slot in 0 .. s.layout.slotCount - 1 do
        LS.setSlotValue slot 0.0<usd> s
        LS.setSlotBasis slot 0.0<usd> s
    LS.setHouseholdCash 0.0<usd> s
    for a in 0 .. fx.ctx.runTables.accounts.Length - 1 do
        LS.setContributionBasis a 0.0<usd> s
    LS.setHsaUnreimbursed 0.0<usd> s

/// The household on the Future, lived from the as-of month to the month before the Retirement Date, its money replaced
/// by the test's (prior December 31 balances recorded with it); the primary Person's earnings of years not lived taken
/// as 100,000. The state is kept as the Projection Life's at the Retirement Date.
let lifeCaseWith (keepMoney: bool) (setup: F.Setup) (future: Future) (retirementDate: Month.Month) (money: F.Fx -> unit) : LifeCase =
    let fx = RMT.buildOn setup future
    let first = m 2026 12
    if retirementDate > first then
        RMT.work fx future (RMT.monthsBetween first (retirementDate |> Month.addMonths -1)) |> ignore
    if not keepMoney then emptyMoney fx
    money fx
    LS.recordDecember31Balances fx.s
    for year in Month.year first .. Month.year retirementDate - 1 do
        if Double.IsNaN(float (LS.earnings year fx.s)) then
            LS.setEarnings year (usd 100000.0) fx.s
    { fx = fx
      future = future
      retirementDate = retirementDate
      snapshot = LS.snapshot fx.s }

let lifeCase (setup: F.Setup) (future: Future) (retirementDate: Month.Month) (money: F.Fx -> unit) : LifeCase =
    lifeCaseWith false setup future retirementDate money

/// The Funded Ratio's rates at an expected inflation, with the configuration's real discount rate and the rules data's
/// medical trend and real-wage differential.
let ratesAt (expectedInflation: float) (ctx: Ctx.Context) : FundedRatio.Rates =
    FundedRatio.rates
        expectedInflation
        (configuration ctx.household).test.realDiscountRate
        ctx.settings.medicalTrend
        ctx.settings.realWageDifferential

/// The Life's inputs: the flat path, the Funded Ratio at zero expected inflation, Social Security payable; lived to the
/// Horizon unless `lastLived` cuts it short.
let inputsOf (c: LifeCase) (lastLived: Month.Month option) : Life.RetirementInputs =
    { ctx = c.fx.ctx
      future = c.future
      tables = c.fx.tables
      path = flatPath
      fundedRatioRates = ratesAt 0.0 c.fx.ctx
      retirementDate = c.retirementDate
      socialSecurityPaid = RM.Payable
      spouseIncomeCounted = false
      replayWindowEnd = None
      stopAtWindowEnd = false
      historyEnds = lastLived
      life = "Life 3 of the test set" }

let inputs (c: LifeCase) = inputsOf c None

/// The Life traced month by month.
let traceWith (i: Life.RetirementInputs) (c: LifeCase) (pair: TestedPair) : Life.Traced =
    Life.traceRetirement i c.snapshot pair |> orFail

let trace (c: LifeCase) (pair: TestedPair) = traceWith (inputs c) c pair

/// The Life's outcome and its state after its last month.
let liveWith (i: Life.RetirementInputs) (c: LifeCase) (pair: TestedPair) : RetirementOutcome * LS.LifeState =
    let s = LS.ofSnapshot c.fx.ctx.layout c.snapshot
    let outcome = Life.runRetirementOn s i c.snapshot pair |> orFail
    outcome, s

/// The state at the Life's start: Projection Life n's state at the Retirement Date, started (rescaled to the pair, or
/// not) by Life.start.
let started (c: LifeCase) (pair: TestedPair) : LS.LifeState * Rescale.Rescaling option =
    let s = LS.ofSnapshot c.fx.ctx.layout c.snapshot
    let rescaling = Life.start (inputs c) pair s |> orFail
    s, rescaling

let pairOf (available: float) (locked: float) = Pair(today available, today locked)

let balIn (c: LifeCase) (s: LS.LifeState) (name: string) = float (LS.accountBalance (F.idx c.fx name) s)
let basisIn (c: LifeCase) (s: LS.LifeState) (name: string) = float (LS.contributionBasis (F.idx c.fx name) s)
let classOf (c: LifeCase) (s: LS.LifeState) (name: string) (cls: AssetClass) =
    float (LS.slotValue (Ctx.positionSlot c.fx.ctx (F.idx c.fx name) cls) s)
let costBasisOf (c: LifeCase) (s: LS.LifeState) (name: string) (cls: AssetClass) =
    float (LS.slotBasis (Ctx.positionSlot c.fx.ctx (F.idx c.fx name) cls) s)
let cashIn (s: LS.LifeState) = float (LS.householdCash s)

/// A Future from December 2026 whose first month's (December 2026's) inflation is the rate given and every other
/// series zero: the Life's cumulative inflation at January 2027 is 1 + rate.
let inflatedFuture (rate: float) =
    let f = zeroFuture ()
    { f with inflation = Array.init f.months (fun i -> if i = 0 then rate else 0.0) }

// ---------------------------------------------------------------------------------------------
// The standard case: Retirement Date January 2027; December 2026's inflation 2%, so the Life's cumulative inflation at
// the Retirement Date is 1.02; the rule of 55 off (the 401k, empty, is locked). Money:
//   household cash 10,000; brokerage stocks 30,000 and bonds 20,000; Rollover IRA stocks 60,000 and bonds 40,000;
//   Spouse IRA stocks 30,000; Roth IRA stocks 50,000 with contribution basis 20,000; HSA stocks 8,000.
// Available funds (both Persons under 59½): cash 10,000 + brokerage 50,000 + Roth IRA basis 20,000 = 80,000.
// Locked funds: Rollover IRA 100,000 + Spouse IRA 30,000 + the Roth IRA's other 30,000 = 160,000.
// The pair (120,000; 80,000) today: targets 122,400 and 81,600 in January 2027's dollars, factors 1.53 and 0.51.
// ---------------------------------------------------------------------------------------------

let private standardMoney (fx: F.Fx) =
    F.putCash fx 10000.0
    F.put fx F.acctBrokerage Stocks 30000.0
    F.put fx F.acctBrokerage Bonds 20000.0
    F.put fx F.acctRolloverIra Stocks 60000.0
    F.put fx F.acctRolloverIra Bonds 40000.0
    F.put fx F.acctSpouseIra Stocks 30000.0
    F.put fx F.acctRothIra Stocks 50000.0
    F.putBasis fx F.acctRothIra 20000.0
    F.put fx F.acctHsa Stocks 8000.0

let private standardWith (money: F.Fx -> unit) =
    lifeCase (lifeHousehold () |> F.noRuleOf55) (inflatedFuture 0.02) (m 2027 1) (fun fx -> standardMoney fx; money fx)

let private standard () = standardWith ignore

let private standardPair = pairOf 120000.0 80000.0

[<Fact>]
let ``REQ-MC-6.2 every available holding is multiplied by one factor so that available funds equal the available amount converted to the Retirement Date's dollars by Projection Life n's cumulative inflation`` () =
    let check = Check()
    let c = standard ()
    let s, _ = started c standardPair
    // Factor 122,400 / 80,000 = 1.53 on every available holding.
    check.Near(15300.0, cashIn s)
    check.Near(45900.0, classOf c s F.acctBrokerage Stocks)
    check.Near(30600.0, classOf c s F.acctBrokerage Bonds)
    check.Near(30600.0, basisIn c s F.acctRothIra)
    // Available funds: 15,300 + 76,500 + 30,600 = 122,400 = 120,000 × 1.02.
    check.Near(122400.0, cashIn s + balIn c s F.acctBrokerage + basisIn c s F.acctRothIra)

[<Fact>]
let ``REQ-MC-6.2 every locked holding is multiplied by one factor so that locked funds equal the locked amount converted to the Retirement Date's dollars by Projection Life n's cumulative inflation`` () =
    let check = Check()
    let c = standard ()
    let s, _ = started c standardPair
    // Factor 81,600 / 160,000 = 0.51 on every locked holding.
    check.Near(30600.0, classOf c s F.acctRolloverIra Stocks)
    check.Near(20400.0, classOf c s F.acctRolloverIra Bonds)
    check.Near(15300.0, balIn c s F.acctSpouseIra)
    check.Near(15300.0, balIn c s F.acctRothIra - basisIn c s F.acctRothIra)
    // Locked funds: 51,000 + 15,300 + 15,300 = 81,600 = 80,000 × 1.02.
    check.Near(81600.0, balIn c s F.acctRolloverIra + balIn c s F.acctSpouseIra + (balIn c s F.acctRothIra - basisIn c s F.acctRothIra))

[<Fact>]
let ``REQ-MC-6.2 two available holdings keep their ratio to each other after rescaling, and so do two locked holdings`` () =
    let check = Check()
    let c = standard ()
    let s, _ = started c standardPair
    // Available: brokerage stocks : bonds = 30,000 : 20,000 = 1.5; cash : brokerage stocks = 1 : 3.
    check.Near(1.5, classOf c s F.acctBrokerage Stocks / classOf c s F.acctBrokerage Bonds)
    check.Near(3.0, classOf c s F.acctBrokerage Stocks / cashIn s)
    // Locked: Rollover IRA : Spouse IRA = 100,000 : 30,000; Rollover IRA stocks : bonds = 1.5.
    check.Near(100.0 / 30.0, balIn c s F.acctRolloverIra / balIn c s F.acctSpouseIra)
    check.Near(1.5, classOf c s F.acctRolloverIra Stocks / classOf c s F.acctRolloverIra Bonds)

[<Fact>]
let ``REQ-MC-6.2 raising the available amount alone leaves every locked holding as it was at the lower amount`` () =
    let check = Check()
    let c = standard ()
    let low, _ = started c (pairOf 120000.0 80000.0)
    let high, _ = started c (pairOf 240000.0 80000.0)
    // The locked factor is 0.51 at both: Rollover IRA 30,600 + 20,400, Spouse IRA 15,300, the Roth IRA's locked part
    // 15,300 (its basis 30,600 at the lower amount, 61,200 at the higher).
    for s in [ low; high ] do
        check.Near(30600.0, classOf c s F.acctRolloverIra Stocks)
        check.Near(20400.0, classOf c s F.acctRolloverIra Bonds)
        check.Near(15300.0, balIn c s F.acctSpouseIra)
        check.Near(15300.0, balIn c s F.acctRothIra - basisIn c s F.acctRothIra)
    check.Near(61200.0, basisIn c high F.acctRothIra)

[<Fact>]
let ``REQ-MC-6.2 a holding's cost basis is multiplied by the same factor as the holding`` () =
    let check = Check()
    // The brokerage's stocks bought for 12,000 (value 30,000); the Rollover IRA's stocks at basis 60,000.
    let c =
        standardWith (fun fx -> LS.setSlotBasis (Ctx.positionSlot fx.ctx (F.idx fx F.acctBrokerage) Stocks) (usd 12000.0) fx.s)
    let s, _ = started c standardPair
    // 12,000 × 1.53 = 18,360 (value 45,900); bonds 20,000 × 1.53 = 30,600; IRA stocks 60,000 × 0.51 = 30,600.
    check.Near(18360.0, costBasisOf c s F.acctBrokerage Stocks)
    check.Near(45900.0, classOf c s F.acctBrokerage Stocks)
    check.Near(30600.0, costBasisOf c s F.acctBrokerage Bonds)
    check.Near(30600.0, costBasisOf c s F.acctRolloverIra Stocks)

[<Fact>]
let ``REQ-MC-6.2 a Roth IRA's contribution basis is multiplied by the available factor and the rest of its balance by the locked factor`` () =
    let check = Check()
    let c = standard ()
    let s, _ = started c standardPair
    // Basis 20,000 × 1.53 = 30,600; the rest 30,000 × 0.51 = 15,300; balance 45,900.
    check.Near(30600.0, basisIn c s F.acctRothIra)
    check.Near(45900.0, balIn c s F.acctRothIra)

[<Fact>]
let ``REQ-MC-6.2 a Roth IRA whose contribution basis exceeds its balance at the Retirement Date is rescaled with its basis no higher than its rescaled balance`` () =
    let check = Check()
    // Roth IRA 15,000 with basis 20,000 (a loss): its available part is 15,000, its locked part 0. Cash 10,000; Rollover
    // IRA 100,000. Available 25,000, locked 100,000; the pair (50,000; 50,000) with no inflation: factors 2 and 0.5.
    let c =
        lifeCase (lifeHousehold () |> F.noRuleOf55) (zeroFuture ()) (m 2027 1) (fun fx ->
            F.putCash fx 10000.0
            F.put fx F.acctRothIra Stocks 15000.0
            F.putBasis fx F.acctRothIra 20000.0
            F.put fx F.acctRolloverIra Stocks 100000.0)
    let s, _ = started c (pairOf 50000.0 50000.0)
    // Balance 15,000 × 2 = 30,000; basis 20,000 × 2 = 40,000 held to the balance, 30,000.
    check.Near(30000.0, balIn c s F.acctRothIra)
    check.Near(30000.0, basisIn c s F.acctRothIra)
    check.Near(20000.0, cashIn s)
    check.Near(50000.0, balIn c s F.acctRolloverIra)

[<Fact>]
let ``REQ-MC-6.2 the HSA's holdings are the Projection Life's at the Retirement Date whatever the tested pair`` () =
    let check = Check()
    let c = standard ()
    for pair in [ standardPair; pairOf 0.0 500000.0; pairOf 900000.0 0.0 ] do
        let s, _ = started c pair
        check.Near(8000.0, classOf c s F.acctHsa Stocks)
        check.Near(8000.0, balIn c s F.acctHsa)

[<Fact>]
let ``REQ-MC-6.2 where the Projection Life has no available funds at the Retirement Date, the available amount enters the brokerage at its configured target mix with cost basis equal to the amount`` () =
    let check = Check()
    // Only the Rollover IRA (100,000) and the HSA hold money. The pair (50,000; 80,000) at cumulative inflation 1.02:
    // 51,000 enters the brokerage at its target mix (90% stocks, 10% bonds); the IRA is scaled by 81,600 / 100,000.
    let c =
        lifeCase (lifeHousehold () |> F.noRuleOf55) (inflatedFuture 0.02) (m 2027 1) (fun fx ->
            F.put fx F.acctRolloverIra Stocks 100000.0
            F.put fx F.acctHsa Stocks 8000.0)
    let s, _ = started c (pairOf 50000.0 80000.0)
    check.Near(45900.0, classOf c s F.acctBrokerage Stocks)
    check.Near(5100.0, classOf c s F.acctBrokerage Bonds)
    check.Near(0.0, classOf c s F.acctBrokerage Cash)
    check.Near(45900.0, costBasisOf c s F.acctBrokerage Stocks)
    check.Near(5100.0, costBasisOf c s F.acctBrokerage Bonds)
    check.Near(0.0, cashIn s)
    check.Near(81600.0, balIn c s F.acctRolloverIra)

[<Fact>]
let ``REQ-MC-6.2 where the Projection Life has no locked funds at the Retirement Date, the locked amount enters the primary Person's employer plan at its configured target mix`` () =
    let check = Check()
    // Only household cash 10,000 and brokerage stocks 40,000 (the 401k, empty, would be locked). The pair
    // (100,000; 60,000) at 1.02: 61,200 enters the 401k at its target mix (80% stocks, 20% bonds); the available
    // holdings are scaled by 102,000 / 50,000 = 2.04.
    let c =
        lifeCase (lifeHousehold () |> F.noRuleOf55) (inflatedFuture 0.02) (m 2027 1) (fun fx ->
            F.putCash fx 10000.0
            F.put fx F.acctBrokerage Stocks 40000.0)
    let s, _ = started c (pairOf 100000.0 60000.0)
    check.Near(48960.0, classOf c s F.acct401k Stocks)
    check.Near(12240.0, classOf c s F.acct401k Bonds)
    check.Near(0.0, classOf c s F.acct401k Cash)
    check.Near(20400.0, cashIn s)
    check.Near(81600.0, classOf c s F.acctBrokerage Stocks)
    check.Near(0.0, balIn c s F.acctRolloverIra)

[<Fact>]
let ``REQ-MC-6.2 REQ-MC-6.5 where the Projection Life has no locked funds and the primary Person's employer plan is available by the rule of 55, the locked amount enters a locked account, so the Life holds the tested pair`` () =
    let check = Check()
    // As above, but the rule of 55 on: the primary Person (born 15 January 1970) turned 55 in 2025, so his empty 401k is
    // available at the Retirement Date. The pair (100,000; 60,000) at 1.02: the 61,200 locked enters the first account
    // locked then, the Rollover IRA, at its target mix (70% stocks, 30% bonds); the 401k stays empty; available funds
    // 102,000 and locked funds 61,200, the pair tested.
    let c =
        lifeCase (lifeHousehold ()) (inflatedFuture 0.02) (m 2027 1) (fun fx ->
            F.putCash fx 10000.0
            F.put fx F.acctBrokerage Stocks 40000.0)
    let classes = Rescale.classifyAccounts c.fx.ctx c.retirementDate
    check.True("the 401k is available by the rule of 55", (classes[F.idx c.fx F.acct401k] = Availability.Available))
    let s, _ = started c (pairOf 100000.0 60000.0)
    check.Near(0.0, balIn c s F.acct401k)
    check.Near(42840.0, classOf c s F.acctRolloverIra Stocks)
    check.Near(18360.0, classOf c s F.acctRolloverIra Bonds)
    let split = Rescale.split c.fx.ctx c.retirementDate s
    check.Near(102000.0, float split.available)
    check.Near(61200.0, float split.locked)

[<Fact>]
let ``REQ-MC-6.2 a positive locked amount for a household with no account locked at the Retirement Date fails the Life, naming the Retirement Date and the amount`` () =
    let check = Check()
    // Both Persons past 59½ (born 10 January 1961 and 20 December 1961): every account is available, none locked. The
    // FI test cannot test a positive locked amount for such a household; given one, the Life fails rather than put
    // the money where it would be available.
    let x = F.setup (LocalDate(1961, 1, 10)) |> F.withSpouse (LocalDate(1961, 12, 20)) |> horizon 70 (m 2030 6)
    let c = lifeCase x (zeroFuture ()) (m 2027 1) (fun fx -> F.putCash fx 10000.0)
    let s = LS.ofSnapshot c.fx.ctx.layout c.snapshot
    match Life.start (inputs c) (pairOf 10000.0 5000.0) s with
    | Error(MonteCarloError.RescaleLockedAmountWithoutLockedAccount(month, amount)) ->
        check.True("names January 2027", (month = Month.toString (m 2027 1)))
        check.Near(5000.0, amount)
    | other -> Assert.Fail(sprintf "expected the locked amount refused, got %A" other)
    // A locked amount of zero is accepted.
    check.True("a zero locked amount starts", (Result.isOk (Life.start (inputs c) (pairOf 10000.0 0.0) (LS.ofSnapshot c.fx.ctx.layout c.snapshot))))

[<Fact>]
let ``REQ-MC-6.2 a tested pair of zero available and zero locked leaves every holding of countable wealth at zero`` () =
    let check = Check()
    let c = standard ()
    let s, _ = started c (pairOf 0.0 0.0)
    for name in [ F.acctBrokerage; F.acct401k; F.acctRoth401k; F.acctRolloverIra; F.acctSpouseIra; F.acctRothIra; F.acctSpouseRothIra ] do
        check.Near(0.0, balIn c s name)
    check.Near(0.0, cashIn s)
    check.Near(0.0, basisIn c s F.acctRothIra)
    // The HSA, not countable, keeps its 8,000.
    check.Near(8000.0, balIn c s F.acctHsa)

[<Fact>]
let ``REQ-MC-6.2 REQ-MC-6.5 before either Person is 59½, household cash, the brokerage and Roth IRA contribution basis are rescaled as available funds and every IRA as locked`` () =
    let check = Check()
    // Both under 59½ in January 2027 (57 and 48): each holding's factor is 1.53 if available, 0.51 if locked.
    let c = standard ()
    let s, _ = started c standardPair
    check.Near(1.53, cashIn s / 10000.0)
    check.Near(1.53, balIn c s F.acctBrokerage / 50000.0)
    check.Near(1.53, basisIn c s F.acctRothIra / 20000.0)
    check.Near(0.51, balIn c s F.acctRolloverIra / 100000.0)
    check.Near(0.51, balIn c s F.acctSpouseIra / 30000.0)

// The rule of 55: cash 10,000, 401k stocks 40,000, Rollover IRA stocks 50,000; no inflation; Retirement Date January
// 2027. Available as the rule applies: 50,000 (locked 50,000); as it does not: 10,000 (locked 90,000).
let private ruleOf55Case (setup: F.Setup) =
    lifeCase setup (zeroFuture ()) (m 2027 1) (fun fx ->
        F.putCash fx 10000.0
        F.put fx F.acct401k Stocks 40000.0
        F.put fx F.acctRolloverIra Stocks 50000.0)

// Born 10 June 1972: turns 55 on 10 June 2027. Born 10 June 1973: turns 55 in 2028.
let private turns55In2027 = LocalDate(1972, 6, 10)
let private turns55In2028 = LocalDate(1973, 6, 10)

[<Fact>]
let ``REQ-MC-6.2 the named last employer plan is rescaled as available when the Retirement Date is in the calendar year the primary Person turns 55 and the plan permits partial withdrawals after separation`` () =
    let check = Check()
    let c = ruleOf55Case (F.setup turns55In2027 |> horizon 60 (m 2031 6))
    // Pair (100,000; 25,000): factors 100,000 / 50,000 = 2 and 25,000 / 50,000 = 0.5. The 401k: 40,000 × 2.
    let s, _ = started c (pairOf 100000.0 25000.0)
    check.Near(80000.0, balIn c s F.acct401k)
    check.Near(20000.0, cashIn s)
    check.Near(25000.0, balIn c s F.acctRolloverIra)

[<Fact>]
let ``REQ-MC-6.2 the named last employer plan is rescaled as locked when the Retirement Date is in the calendar year before the primary Person turns 55`` () =
    let check = Check()
    let c = ruleOf55Case (F.setup turns55In2028 |> horizon 60 (m 2032 6))
    // Pair (100,000; 45,000): factors 100,000 / 10,000 = 10 and 45,000 / 90,000 = 0.5. The 401k: 40,000 × 0.5.
    let s, _ = started c (pairOf 100000.0 45000.0)
    check.Near(20000.0, balIn c s F.acct401k)
    check.Near(100000.0, cashIn s)
    check.Near(25000.0, balIn c s F.acctRolloverIra)

[<Fact>]
let ``REQ-MC-6.2 the named last employer plan is rescaled as locked when it does not permit partial withdrawals after separation, though the primary Person turned 55 that year`` () =
    let check = Check()
    let c = ruleOf55Case (F.setup turns55In2027 |> horizon 60 (m 2031 6) |> F.noRuleOf55)
    // As the year before: factors 10 and 0.5; the 401k 40,000 × 0.5.
    let s, _ = started c (pairOf 100000.0 45000.0)
    check.Near(20000.0, balIn c s F.acct401k)
    check.Near(100000.0, cashIn s)

[<Fact>]
let ``REQ-MC-6.2 REQ-MC-6.5 an employer plan other than the named last one is rescaled as locked while its owner is under 59½`` () =
    let check = Check()
    // The spouse (48) has her own employer plan (Example Spouse 401k). The primary Person (turned 55 in 2025) has the
    // rule of 55 on the named plan. Cash 10,000 + 401k 30,000 available (40,000); Spouse 401k 20,000 + Rollover IRA
    // 20,000 locked (40,000). Pair (80,000; 20,000): factors 2 and 0.5.
    let c =
        lifeCase { lifeHousehold () with extra = [ F.spouse401k () ] } (zeroFuture ()) (m 2027 1) (fun fx ->
            F.putCash fx 10000.0
            F.put fx F.acct401k Stocks 30000.0
            F.put fx F.acctSpouse401k Stocks 20000.0
            F.put fx F.acctRolloverIra Stocks 20000.0)
    let s, _ = started c (pairOf 80000.0 20000.0)
    check.Near(10000.0, balIn c s F.acctSpouse401k)
    check.Near(60000.0, balIn c s F.acct401k)
    check.Near(10000.0, balIn c s F.acctRolloverIra)

[<Fact>]
let ``REQ-MC-6.2 REQ-MC-6.5 an IRA whose owner has reached 59½ by the Retirement Date is rescaled as available while the other Person's IRA, its owner under 59½, is rescaled as locked`` () =
    let check = Check()
    // The primary Person born 10 March 1965 (59½ on 10 September 2024); the spouse 48. Cash 50,000 + Rollover IRA
    // 50,000 available (100,000); Spouse IRA 50,000 locked. Pair (50,000; 100,000): factors 0.5 and 2.
    let c =
        lifeCase (F.setup F.bornMar1965 |> horizon 70 (m 2034 6)) (zeroFuture ()) (m 2027 1) (fun fx ->
            F.putCash fx 50000.0
            F.put fx F.acctRolloverIra Stocks 50000.0
            F.put fx F.acctSpouseIra Stocks 50000.0)
    let s, _ = started c (pairOf 50000.0 100000.0)
    check.Near(25000.0, balIn c s F.acctRolloverIra)
    check.Near(100000.0, balIn c s F.acctSpouseIra)
    check.Near(25000.0, cashIn s)

[<Fact>]
let ``REQ-MC-6.2 REQ-MC-6.5 an IRA whose owner reaches 59½ in the month after the Retirement Date is rescaled as locked`` () =
    let check = Check()
    // The primary Person born 10 July 1967: 59½ on 10 January 2027, so 59½ on a month's first day from February 2027.
    // Retirement Date January 2027. Cash 50,000 available; Rollover IRA 50,000 locked. Pair (100,000; 25,000): factors
    // 2 and 0.5.
    let c =
        lifeCase (F.setup (LocalDate(1967, 7, 10)) |> horizon 65 (m 2031 6)) (zeroFuture ()) (m 2027 1) (fun fx ->
            F.putCash fx 50000.0
            F.put fx F.acctRolloverIra Stocks 50000.0)
    let s, _ = started c (pairOf 100000.0 25000.0)
    check.Near(25000.0, balIn c s F.acctRolloverIra)
    check.Near(100000.0, cashIn s)

[<Fact>]
let ``REQ-MC-6.2 REQ-MC-9.11 the basis of a Roth employer plan the policy rolls into the Roth IRA at the Retirement Date is rescaled as available contribution basis`` () =
    let check = Check()
    // The policy rolls the Roth 401k (40,000, basis 10,000) into the Roth IRA at the Retirement Date, so it counts as
    // the Roth IRA it becomes: basis 10,000 available, the other 30,000 locked. Cash 10,000; Rollover IRA 30,000.
    // Available 20,000, locked 60,000; pair (40,000; 30,000): factors 2 and 0.5.
    let c =
        lifeCase (lifeHousehold ()) (zeroFuture ()) (m 2027 1) (fun fx ->
            F.putCash fx 10000.0
            F.put fx F.acctRoth401k Stocks 40000.0
            F.putBasis fx F.acctRoth401k 10000.0
            F.put fx F.acctRolloverIra Stocks 30000.0)
    let s, _ = started c (pairOf 40000.0 30000.0)
    // Basis 10,000 × 2 = 20,000; balance 20,000 + 30,000 × 0.5 = 35,000.
    check.Near(20000.0, basisIn c s F.acctRoth401k)
    check.Near(35000.0, balIn c s F.acctRoth401k)
    check.Near(20000.0, cashIn s)
    check.Near(15000.0, balIn c s F.acctRolloverIra)

[<Fact>]
let ``REQ-MC-6.2 REQ-MC-7.10 rescaling leaves the Projection Life's outstanding grants, Social Security earnings record and the year's wages at the Retirement Date unchanged`` () =
    let check = Check()
    // The exemplar's grants switched on; worked December 2026 to June 2027 at 120,000 a year; Retirement Date July
    // 2027. Cash 10,000 and Rollover IRA 10,000; rescaled to (50,000; 70,000).
    let withGrants (c: Configuration) = { c with employment = { c.employment with grants = exemplarConfig.Value.employment.grants } }
    let c =
        lifeCaseWith true (lifeHousehold () |> RMT.configure withGrants) (zeroFuture ()) (m 2027 7) (fun fx ->
            emptyMoney fx
            F.putCash fx 10000.0
            F.put fx F.acctRolloverIra Stocks 10000.0)
    let s = LS.ofSnapshot c.fx.ctx.layout c.snapshot
    let before = LS.ofSnapshot c.fx.ctx.layout c.snapshot
    let r = Rescale.forRetirement c.fx.ctx c.retirementDate 1.0<usd/usdToday> (today 50000.0) (today 70000.0) s |> orFail
    // The rescaling did happen: factors 5 and 7.
    check.Near(5.0, r.availableFactor |> Option.defaultValue nan)
    check.Near(70000.0, balIn c s F.acctRolloverIra)
    // January to June 2027's base salary: 6 × 10,000.
    check.Near(60000.0, float (LS.baseSalaryPaid s))
    check.True("an outstanding grant holds value at the Retirement Date", ([ 0 .. s.layout.grantCount - 1 ] |> List.exists (fun g -> LS.grantValue g before > 0.0<usd>)))
    for g in 0 .. s.layout.grantCount - 1 do
        check.Near(float (LS.grantValue g before), float (LS.grantValue g s))
    // The state's earnings record holds the years from the as-of year (2026: 184,500; 2027: not yet recorded, 0).
    check.True("2026's earnings are recorded", (float (LS.earnings 2026 before) > 0.0))
    for year in [ 2026; 2027 ] do
        check.Near(float (LS.earnings year before), float (LS.earnings year s))
    check.Near(float (LS.wagesSoFar before), float (LS.wagesSoFar s))
    check.Near(float (LS.grossWagesSoFar before), float (LS.grossWagesSoFar s))
    check.Near(float (LS.priorYearWages before), float (LS.priorYearWages s))

[<Fact>]
let ``REQ-MC-12.10 REQ-MC-12.13 a Life asked to start from a Projection Life's own state at the candidate holds exactly that state's holdings, cost basis and contribution basis, not rescaled`` () =
    let check = Check()
    let c = standardWith (fun fx -> LS.setSlotBasis (Ctx.positionSlot fx.ctx (F.idx fx F.acctBrokerage) Stocks) (usd 12000.0) fx.s)
    let s, rescaling = started c Unrescaled
    let own = LS.ofSnapshot c.fx.ctx.layout c.snapshot
    check.True("no rescaling is made", (rescaling.IsNone))
    // The standard case's money, as put in.
    check.Near(10000.0, cashIn s)
    check.Near(30000.0, classOf c s F.acctBrokerage Stocks)
    check.Near(12000.0, costBasisOf c s F.acctBrokerage Stocks)
    check.Near(20000.0, basisIn c s F.acctRothIra)
    check.Near(100000.0, balIn c s F.acctRolloverIra)
    for slot in 0 .. s.layout.slotCount - 1 do
        check.Near(float (LS.slotValue slot own), float (LS.slotValue slot s))
        check.Near(float (LS.slotBasis slot own), float (LS.slotBasis slot s))
    for a in 0 .. c.fx.ctx.runTables.accounts.Length - 1 do
        check.Near(float (LS.contributionBasis a own), float (LS.contributionBasis a s))


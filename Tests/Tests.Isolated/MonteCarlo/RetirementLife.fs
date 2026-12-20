module Tests.Isolated.MonteCarlo.RetirementLife

// A Retirement Life's course, order, Future, purity and records (REQ-MC-5.5, 6.2, 6.3, 7.1, 9.1, 11.1, 11.2), lived on
// Rescale.fs's harness (Life.traceRetirement / Life.runRetirementOn from an invented state at the Retirement Date),
// through the Life runner (LifeRunner) where the test is about which Future or Projection Life a Life uses, and through
// ProjectionLife.run for a Projection Life's records. Expected figures are by hand beside each test.
//
// The default household: the primary Person born 15 January 1970 (under 59½ until August 2029), the exemplar spouse
// (48), the Horizon at 60 (15 January 2030: a Life's last month is January 2030); the plain configuration (no Floor,
// healthcare cost, rent or spouse income unless the test gives them). Futures run from December 2026 (month 0) and are
// zero in every series unless the test sets one; the stock index is 1 at the Future's start and the Equity Peak is
// its running maximum from there (the as-of date). Configuration: drawdown depth 20%, K = 1, cash bucket 1 year, bond
// bucket 4 years, tax rate on withdrawal 15%.

open System
open Xunit
open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Ui.InterfaceBridge.BoundaryConverters
open Tests.Isolated.MonteCarlo.WorkingLife
open Tests.Isolated.MonteCarlo.Rescale
open Tests.Isolated.MonteCarlo.FundedRatio

module Exemplar = Tests.Helpers.MonteCarloExemplar
module LS = Business.FinancialServices.MonteCarlo.LifeState
module Ctx = Business.FinancialServices.MonteCarlo.InitialState
module FR = Business.FinancialServices.MonteCarlo.FundedRatio
module RM = Business.FinancialServices.MonteCarlo.RetirementMonth
module F = Tests.Isolated.MonteCarlo.Funding
module RMT = Tests.Isolated.MonteCarlo.RetirementMonth

// ---------------------------------------------------------------------------------------------
// Harness (also used by ReplayLife.fs and the carried names in AnnualPlan.fs)
// ---------------------------------------------------------------------------------------------

let withPolicy (f: Policy -> Policy) (c: Configuration) = { c with policy = f c.policy }

/// No cash or bond bucket: the arrangement and refills place nothing.
let noBuckets = withPolicy (fun p -> { p with cashBucketYears = 0.0; bondBucketYears = 0.0 })

let floorOf (monthly: float) = RMT.withFloor [ RMT.fixedLine "Example groceries" monthly ]

let withTest (f: TestParameters -> TestParameters) (c: Configuration) = { c with test = f c.test }

let minimumK (k: float) = withTest (fun t -> { t with fundedRatioMinimum = k })

/// A zero Future with the stock returns given at the Future's indexes.
let stocksAt (returns: (int * float) list) : Future =
    let f = zeroFuture ()
    let stocks = Array.copy f.stockTotal
    for i, r in returns do
        stocks[i] <- r
    { f with stockTotal = stocks }

/// Roth IRA stocks of the amount, all of it contribution basis.
let rothOnly (amount: float) (fx: F.Fx) =
    F.put fx F.acctRothIra Stocks amount
    F.putBasis fx F.acctRothIra amount

/// The default household made by `configure`, retiring January 2027 on the Future with the money given.
let lifeOf (configure: Configuration -> Configuration) (future: Future) (money: F.Fx -> unit) =
    lifeCase (lifeHousehold () |> RMT.configure configure) future (m 2027 1) money

let cut (c: LifeCase) (last: Month.Month) = inputsOf c (Some last)

let monthsOfTrace (t: Life.Traced) = t.months |> List.map _.month

/// The Portfolio and countable wealth of a state, summed by hand: household cash and every account; countable wealth
/// without the HSA.
let portfolioOf (c: LifeCase) (s: LS.LifeState) =
    let accounts = c.fx.ctx.runTables.accounts
    let total = float (LS.householdCash s) + (accounts |> Array.sumBy (fun a -> float (LS.accountBalance a.index s)))
    let hsa = accounts |> Array.filter (fun a -> a.kind = Hsa) |> Array.sumBy (fun a -> float (LS.accountBalance a.index s))
    total, total - hsa

// The Life runner on a household's context: the exemplar Assumption Sets, the Historical set and the market history.
let rulesVersionOf (ctx: Ctx.Context) = RulesData.version ctx.rules |> Option.defaultValue "current"

let assumptionSets = lazy (MonteCarloDataConverters.embeddedAssumptionSets () |> orFailApp |> AssumptionSet.sets)

let setNamed (name: string) = assumptionSets.Value |> List.find (fun s -> s.name = name)

let runnerInputsFor (ctx: Ctx.Context) : LifeRunner.RunnerInputs =
    { contexts = Map [ rulesVersionOf ctx, ctx ]
      assumptionSets = assumptionSets.Value
      historicalSet = setNamed "Historical"
      marketHistory = MonteCarloDataConverters.embeddedMarketHistory () |> orFailApp }

let scopeFor (ctx: Ctx.Context) (set: string) (correlation: float) : Scope =
    { searchKind = AvailableSearch
      rulesVersion = rulesVersionOf ctx
      assumptionSet = set
      stockBondCorrelation = correlation
      variant = Baseline }

let requestFor (scope: Scope) (n: int) (candidate: Month.Month) (pair: TestedPair) : LifeRequest =
    { scope = scope
      source = FromFutureSet Validation
      n = n
      candidate = candidate
      pair = pair
      stopAtWindowEnd = false }

/// A Retirement Life lived here, independently of the runner, on Future n of the Validation set (regenerated) from the
/// Projection Life's state given, judged under the set's expected inflation.
let lifeOnFuture (ctx: Ctx.Context) (set: AssumptionSet.AssumptionSet) (future: Future) (tables: FutureTables) (snapshot: float[]) (candidate: Month.Month) (pair: TestedPair) =
    let c = configuration ctx.household
    let i: Life.RetirementInputs =
        { ctx = ctx
          future = future
          tables = tables
          path = DeterministicPath.forAssumptionSet set c.economy.inflationAtAsOf |> orFail
          fundedRatioRates = FR.rates set.inflationRate.value c.test.realDiscountRate ctx.settings.medicalTrend ctx.settings.realWageDifferential
          retirementDate = candidate
          socialSecurityPaid = RM.Payable
          spouseIncomeCounted = false
          replayWindowEnd = None
          stopAtWindowEnd = false
          historyEnds = None
          life = "independent" }
    Life.runRetirement i snapshot pair |> orFail

/// The plain household (the Horizon at 80, 2050) with the Start State's own money (as the Projection Life holds it),
/// for the runner.
let runnerContext () =
    let x = F.setup F.bornJan1970 |> horizon 80 (m 2029 6)
    let fx = RMT.buildOn x (zeroFuture ())
    fx.ctx

// ---------------------------------------------------------------------------------------------
// The Life's course (REQ-MC-6.2)
// ---------------------------------------------------------------------------------------------

[<Fact>]
let ``REQ-MC-6.2 a Retirement Life on Future n starts from Projection Life n's state at the Retirement Date, not another Life's of the same set`` () =
    let check = Check()
    let ctx = runnerContext ()
    let set = setNamed "Vanguard"
    let scope = scopeFor ctx "Vanguard" -0.3
    let runner = LifeRunner.create (runnerInputsFor ctx)
    let candidate = m 2027 6
    let projected n =
        let future, tables = LifeRunner.futureFor ctx set scope Validation n |> orFail
        let output = ProjectionLife.run ctx future tables n |> orFail
        future, tables, output.snapshots[Month.monthsFrom output.record.firstCandidate candidate]
    let future2, tables2, own = projected 2
    let _, _, other = projected 1
    // Not rescaled, so the state it starts from is all that differs.
    let byRunner = runner.RunRetirement(requestFor scope 2 candidate Unrescaled) |> orFail
    let fromOwn = lifeOnFuture ctx set future2 tables2 own candidate Unrescaled
    let fromOther = lifeOnFuture ctx set future2 tables2 other candidate Unrescaled
    check.True("the runner's Life 2 is the Life from Projection Life 2's state", (byRunner = fromOwn))
    check.True("and not the Life from Projection Life 1's state on the same Future", (byRunner <> fromOther))
    check.True("the two Projection Lives' states differ", (own <> other))

[<Fact>]
let ``REQ-MC-6.2 a Retirement Life that is never bankrupt steps through the last month that begins before the Horizon birthday and no further`` () =
    let check = Check()
    // Horizon birthday 15 January 2030: January 2030 begins before it; February 2030 does not.
    let c = lifeOf id (zeroFuture ()) (fun fx -> F.putCash fx 100000.0)
    let t = trace c (pairOf 100000.0 0.0)
    check.True("not bankrupt", (t.outcome.bankruptcy.IsNone))
    check.True("the first month is January 2027", (t.months.Head.month = m 2027 1))
    check.True("the last month is January 2030", (List.last t.months).month = m 2030 1)
    check.Int(37, t.months.Length)

[<Fact>]
let ``REQ-MC-9.2 a Retirement Life's outcome counts its plans, one in the Retirement Date's month and one each January after, none unsettled when each converges`` () =
    let check = Check()
    // January 2027 to January 2030: plans in January 2027 (the Retirement Date's month), 2028, 2029 and 2030.
    let c = lifeOf id (zeroFuture ()) (fun fx -> F.putCash fx 100000.0)
    let t = trace c (pairOf 100000.0 0.0)
    check.Int(4, t.outcome.plans)
    check.Int(4, t.months |> List.filter (fun r -> r.plan.IsSome) |> List.length)
    check.Int(0, t.outcome.unsettledPlans)

[<Fact>]
let ``REQ-MC-9.2 a Retirement Life whose plan for a year does not settle goes on to its Horizon with that year's least favourable iterate, and counts one unsettled plan`` () =
    let check = Check()
    // The Life of the test above, January 2027 to January 2030. Its January 2028 plan is solved by the Life's own
    // solver through the real step, except that each pass's planned withdrawal is moved $3 × the pass number down, so
    // no pass converges and the plan is unsettled after 100 passes. Every other year's plan is the Life's own.
    let c = lifeOf id (zeroFuture ()) (fun fx -> F.putCash fx 100000.0)
    let iterates = Collections.Generic.List<AnnualPlan.Plan>()
    let mutable chosen: AnnualPlan.Solved option = None
    let solverFor (month: Month.Month) step initial =
        if Month.year month <> 2028 then
            AnnualPlan.planSolver step initial
        else
            let drifting (plan: AnnualPlan.Plan) =
                step plan
                |> Result.map (fun stepped ->
                    let moved = { stepped with plannedWithdrawal = stepped.plannedWithdrawal - 3.0<usd> * float (iterates.Count + 1) }
                    iterates.Add moved
                    moved)
            let solved = AnnualPlan.planSolver drifting initial
            solved |> Result.iter (fun s -> chosen <- Some s)
            solved
    let t = Life.traceRetirementWith solverFor (inputs c) c.snapshot (pairOf 100000.0 0.0) |> orFail
    check.Int(4, t.outcome.plans)
    check.Int(1, t.outcome.unsettledPlans)
    check.True("not bankrupt", t.outcome.bankruptcy.IsNone)
    check.True("the Life goes on to January 2030, its last month", (List.last t.months).month = m 2030 1)
    check.Int(100, iterates.Count)
    // The least favourable of the last 20 iterates: the smallest expected credit, then the largest tax estimate, then the
    // largest planned withdrawal.
    let expected =
        iterates
        |> Seq.skip 80
        |> Seq.sortBy (fun p -> float p.expectedCredit, -(float p.taxEstimate), -(float p.plannedWithdrawal))
        |> Seq.head
    let solved = chosen |> Option.defaultWith (fun () -> failwith "the 2028 plan was not solved")
    check.True("the 2028 plan is unsettled", not solved.settled)
    check.True(
        "the 2028 plan is the least favourable of its last 20 iterates",
        (solved.plan.plannedWithdrawal, solved.plan.taxEstimate, solved.plan.expectedCredit) = (expected.plannedWithdrawal, expected.taxEstimate, expected.expectedCredit))
    check.True(
        "and not merely the last",
        (solved.plan.plannedWithdrawal <> iterates.[99].plannedWithdrawal))
    let planIn2028 = t.months |> List.find (fun r -> r.month = m 2028 1) |> _.plan
    check.True("the Life's January 2028 month runs on that plan", (planIn2028 = Some solved.plan))

[<Fact>]
let ``REQ-MC-6.2 when the Horizon birthday falls on the 1st of a month, the Life's last month is the month before`` () =
    let check = Check()
    let lastFor (born: LocalDate) =
        let c = lifeCase (F.setup born |> horizon 60 (m 2029 6)) (zeroFuture ()) (m 2027 1) (fun fx -> F.putCash fx 100000.0)
        (trace c (pairOf 100000.0 0.0)).months |> List.last |> _.month
    // Born 1 February 1970: the Horizon birthday 1 February 2030 begins February, so January 2030 is the last month.
    check.True("born on the 1st: January 2030", (lastFor (LocalDate(1970, 2, 1)) = m 2030 1))
    // Born 2 February 1970: February 2030 begins before the birthday, and is lived.
    check.True("born on the 2nd: February 2030", (lastFor (LocalDate(1970, 2, 2)) = m 2030 2))

[<Fact>]
let ``REQ-MC-6.2 a Retirement Life steps no month after the month it becomes bankrupt`` () =
    let check = Check()
    // Floor 10,000 a month, household cash 25,000 and nothing else: January and February paid, March short.
    let c = lifeOf (floorOf 10000.0) (zeroFuture ()) (fun fx -> F.putCash fx 25000.0)
    let t = trace c (pairOf 25000.0 0.0)
    check.True("bankrupt in March 2027", (t.outcome.bankruptcy |> Option.exists (fun b -> b.month = m 2027 3)))
    check.True("the months lived are January to March 2027", (monthsOfTrace t = [ m 2027 1; m 2027 2; m 2027 3 ]))

[<Fact>]
let ``REQ-MC-6.2 REQ-MC-11.1 a household whose spouse's Social Security indexing year falls after the Horizon runs its Lives through the runner, the spouse paid nothing and counted for nothing before the Horizon`` () =
    let check = Check()
    // The plain household with the Horizon at 60 (15 January 2030; the Future ends January 2030). The spouse (born
    // 3 September 1978) has eligibility year 2040 and indexing year 2038, whose wage index the Future cannot settle;
    // the primary Person claims at 70 (2040). Neither is paid before the Horizon.
    let x = F.setup F.bornJan1970 |> horizon 60 (m 2029 6)
    let ctx = (RMT.buildOn x (zeroFuture ())).ctx
    let set = setNamed "Vanguard"
    let scope = scopeFor ctx "Vanguard" -0.3
    let runner = LifeRunner.create (runnerInputsFor ctx)
    let projected = runner.RunProjection({ scope = scope; futureSet = Validation; n = 1 })
    check.True("the Projection Life runs", (Result.isOk projected))
    let outcome = runner.RunRetirement(requestFor scope 1 (m 2027 6) (pairOf 500000.0 100000.0))
    check.True("the Retirement Life runs", (Result.isOk outcome))
    check.True("to the Horizon", (outcome |> Result.toOption |> Option.exists (fun o -> o.bankruptcy.IsNone)))
    // The Life's Retirement on the runner's Future: the spouse's entitlement pays nothing before the Horizon, and the
    // Funded Ratio counts no benefit.
    let future, tables = LifeRunner.futureFor ctx set scope Validation 1 |> orFail
    let output = ProjectionLife.run ctx future tables 1 |> orFail
    let snapshot = output.snapshots[Month.monthsFrom output.record.firstCandidate (m 2027 6)]
    let r = RM.prepare ctx future tables (m 2027 6) RM.Payable false (LS.ofSnapshot ctx.layout snapshot) |> orFail
    check.Near(0.0, float r.spouseEntitlement.piaAtEligibility)
    check.True("the spouse's first benefit month is after the Horizon", (r.spouseEntitlement.firstBenefitMonth > m 2030 1))
    let levels = FR.socialSecurityLevels r (ratesAt 0.025 ctx) (m 2027 6) |> orFail
    check.Int(0, levels.Length)

// ---------------------------------------------------------------------------------------------
// The month's order (REQ-MC-7.1)
// ---------------------------------------------------------------------------------------------

[<Fact>]
let ``REQ-MC-7.1 a month's growth applies to the holdings as they stood at the month's start, before that month's contributions, income or withdrawals`` () =
    let check = Check()
    // Roth IRA stocks 100,000, all basis; a fixed Floor of 1,000 drawn from the Roth basis each month (no cash, no
    // brokerage). Stocks return 10% in February 2027 only. January: 100,000 − 1,000 = 99,000. February: growth on
    // February's opening 99,000 = 108,900, then the 1,000 withdrawal: 107,900 (withdrawing first would give 107,800).
    let c = lifeOf (floorOf 1000.0) (stocksAt [ at 2027 2, 0.10 ]) (rothOnly 100000.0)
    let _, january = liveWith (cut c (m 2027 1)) c (pairOf 100000.0 0.0)
    check.Near(99000.0, balIn c january F.acctRothIra)
    let _, february = liveWith (cut c (m 2027 2)) c (pairOf 100000.0 0.0)
    check.Near(107900.0, balIn c february F.acctRothIra)

// A working month's deposits on a Future whose bonds return 10% in one month: lived twice, with and without that
// return; what a holding gains from the return is 10% of the bonds it held at the month's start, whatever it receives
// in the month.
let private depositsEarnNothing (configure: Configuration -> Configuration) (month: Month.Month) (account: string) =
    let h = household young (quiet () |> configure)
    let futureWith (r: float) =
        let f = futureFrom (firstMonth h) flat 40
        { f with bondTotal = Array.init f.months (fun i -> if i = Month.monthsFrom f.firstMonth month then r else 0.0) }
    let withReturn = liveFuture (futureWith 0.10) h month
    let without = liveFuture (futureWith 0.0) h month
    let bondsBefore = classValue withReturn account Bonds (stateBefore withReturn month)
    let gained = added withReturn account month - added without account month
    bondsBefore, gained, added without account month

[<Fact>]
let ``REQ-MC-7.1 before the Retirement Date, a month's salary contribution arrives after that month's growth and earns no return in that month`` () =
    let check = Check()
    // A 10% pre-tax deferral of a 120,000 salary: 1,000 into the 401k each month (80% stocks, 20% bonds). In March 2027
    // the bonds return 10%: the 401k gains 10% of its bonds at March's start and nothing on March's 1,000.
    let bondsBefore, gained, deposited =
        depositsEarnNothing (withPlan (fun p -> { p with pretaxDeferralPercent = 0.10 })) (m 2027 3) plan
    check.Near(1000.0, deposited)
    check.Near(0.10 * bondsBefore, gained)

[<Fact>]
let ``REQ-MC-7.1 before the Retirement Date, a month's bonus and vesting proceeds arrive after that month's growth and earn no return in that month`` () =
    let check = Check()
    // The bonus (15% of the prior year's base, paid in March) with a 10% bonus deferral into the 401k: 1,800 in March
    // 2027. The bonds return 10% in March: the 401k gains 10% of its opening bonds and nothing on the 1,800.
    let withBonus (c: Configuration) =
        c
        |> withPlan (fun p -> { p with bonusDeferralPercent = 0.10 })
        |> withEmployment (fun e -> { e with bonus = Some { percentOfPriorYearBase = 0.15; paidMonth = 3 } })
    let bondsBefore, gained, deposited = depositsEarnNothing withBonus (m 2027 3) plan
    check.Near(1800.0, deposited)
    check.Near(0.10 * bondsBefore, gained)
    // The exemplar's grant vesting 15 March 2027: its net proceeds reach the brokerage (90% stocks, 10% bonds) in March.
    // The bonds return 10% in March: the brokerage gains 10% of its opening bonds and nothing on the proceeds.
    let withGrant (c: Configuration) =
        let g = exemplarConfig.Value.employment.grants |> Option.get
        c |> withEmployment (fun e -> { e with grants = Some { g with annual = None } })
    let bondsBefore, gained, deposited = depositsEarnNothing withGrant (m 2027 3) brokerage
    check.True("vesting proceeds reach the brokerage in March", (deposited > 0.0))
    check.Near(0.10 * bondsBefore, gained)

let private withRentOf (monthly: float) (c: Configuration) =
    { c with
        rental =
            Some
                { property = "Example Rental Duplex"
                  rent = [ { from = m 2026 1; monthly = usd monthly } ]
                  depreciationAssets = [] } }

[<Fact>]
let ``REQ-MC-7.1 income received in a month is in household cash before that month's outflows are funded, so it funds them before any withdrawal`` () =
    let check = Check()
    // Rent of 1,000 a month (12,000 a year: below the standard deduction, so no tax) and a fixed Floor of 800; brokerage
    // stocks 50,000 and no household cash. No bucket. Each month the rent pays the Floor: the brokerage is never drawn
    // and household cash rises by 200 a month.
    let c = lifeOf (withRentOf 1000.0 >> floorOf 800.0 >> noBuckets) (zeroFuture ()) (fun fx -> F.put fx F.acctBrokerage Stocks 50000.0)
    let t = traceWith (cut c (m 2027 3)) c (pairOf 50000.0 0.0)
    for r in t.months do
        check.Near(0.0, float r.outcome.funded.funded.brokerageProceeds)
    let _, s = liveWith (cut c (m 2027 3)) c (pairOf 50000.0 0.0)
    check.Near(50000.0, balIn c s F.acctBrokerage)
    check.Near(600.0, cashIn s)

// Two Persons of RMD age in 2038 (born 15 January 1963 and 10 June 1963: 75 and 74), neither paid Social Security (no
// earnings record), both on Medicare; Retirement Date January 2038; the Horizon at 77 (15 January 2040). The primary
// Person's Rollover IRA holds stocks; the spouse's IRA 300,000 of stocks, from which the policy draws nothing before
// December (the primary Person's account is drawn first), so December tops up the spouse's minimum.
let private noBenefits (c: Configuration) =
    { c with
        socialSecurity =
            { c.socialSecurity with
                primary = { c.socialSecurity.primary with earningsRecord = Map.empty }
                spouse = { c.socialSecurity.spouse with earningsRecord = Map.empty } } }

let private rmdCase (configure: Configuration -> Configuration) (future: Future) (money: F.Fx -> unit) =
    let x =
        F.setup (LocalDate(1963, 1, 15))
        |> F.withSpouse (LocalDate(1963, 6, 10))
        |> horizon 77 (m 2039 6)
        |> RMT.configure (noBenefits >> configure)
    lifeCase x future (m 2038 1) money

let private rmdMoney (fx: F.Fx) =
    F.put fx F.acctRolloverIra Stocks 400000.0
    F.put fx F.acctSpouseIra Stocks 300000.0

let private bucketCash (c: LifeCase) (s: LS.LifeState) =
    let accounts = c.fx.ctx.runTables.accounts |> Array.filter (fun a -> a.kind <> Hsa)
    cashIn s + (accounts |> Array.sumBy (fun a -> classOf c s (List.head a.memberAccounts) Cash))

[<Fact>]
let ``REQ-MC-7.1 REQ-MC-9.14 a required minimum distribution topped up in December, with the tax withheld from it, counts toward the cash bucket that December's refill fills`` () =
    let check = Check()
    // A Floor of 15,000 a month: the Persons' Social Security (paid on the earnings the harness gives the working years,
    // about 4,000 a month) meets far less than the Floor and Medicare, so the Net Need of 2039, and the cash target
    // December 2038's refill fills, are above zero; the tested pair of 2,000,000 leaves stocks enough for the refill
    // after the arrangement's cash and bonds. Stocks fall 5% in February 2038 and rise 6% in December (0.95 × 1.06 =
    // 1.007, a new Equity Peak): the months between spend the cash bucket, and December refills it. December's top-up
    // (the spouse's IRA, not drawn before) has the plan's withholding share withheld into household cash before the
    // refill (REQ-MC-7.1 step 6, REQ-MC-9.14); the refill raises the cash bucket, household cash counted, to its target;
    // the settlement's true-up is then paid from household cash (a refund added to it). Had the withheld tax not counted
    // toward the bucket, the bucket would hold the target plus that tax.
    let c = rmdCase (floorOf 15000.0) (stocksAt [ 134, -0.05; 144, 0.06 ]) rmdMoney
    let i = cut c (m 2038 12)
    let t = traceWith i c (pairOf 2000000.0 0.0)
    let december = List.last t.months
    let topUp = december.outcome.december.Value.rmdTopUp
    let refill = december.outcome.december.Value.refill.Value
    let settlement = december.outcome.settlement.Value
    let placedInCash =
        float refill.boughtCash
        + (refill.exchanges |> List.filter (fun e -> e.intoClass = Cash) |> List.sumBy (fun e -> float e.amount))
    check.True("December tops up a minimum distribution", (float topUp.total > 0.0))
    check.True("tax is withheld from the top-up into household cash", (float topUp.withheld > 0.0))
    check.True("the refill's cash target is above zero", (float refill.targets.cash > 0.0))
    check.True("the refill raises the cash bucket", (placedInCash > 0.0))
    let _, s = liveWith i c (pairOf 2000000.0 0.0)
    check.Near(float refill.targets.cash - float settlement.trueUp, bucketCash c s)

[<Fact>]
let ``REQ-MC-7.1 the tax on December's required minimum distribution top-up is settled in that December, not the next year`` () =
    let check = Check()
    let c = rmdCase (floorOf 2000.0) (zeroFuture ()) rmdMoney
    let t = traceWith (cut c (m 2039 1)) c (pairOf 700000.0 0.0)
    let december = t.months |> List.find (fun r -> r.month = m 2038 12)
    let topUp = float december.outcome.december.Value.rmdTopUp.total
    check.True("December tops up a minimum distribution", (topUp > 0.0))
    // The year settled in December 2038 counts every tax-deferred distribution of 2038, the top-up included.
    let drawn =
        t.months
        |> List.filter (fun r -> Month.year r.month = 2038)
        |> List.sumBy (fun r -> float r.outcome.funded.funded.taxDeferredDistributions)
    let settlement = december.outcome.settlement.Value
    check.Near(drawn + topUp, float settlement.closing.income.taxDeferredDistributions)
    // January 2039's year carries none of it.
    let january = t.months |> List.find (fun r -> r.month = m 2039 1)
    check.Near(float january.outcome.funded.funded.taxDeferredDistributions, float january.taxState.income.taxDeferredDistributions)
    check.Int(2038, settlement.closing.year)

// Both Persons 65 or older all 2027 (born 10 January 1961 and 20 December 1961), on Medicare, no Social Security; the
// Horizon at 70 (10 January 2031). No ACA cap applies, so a brokerage sale is not limited by one.
let private seniors (configure: Configuration -> Configuration) (future: Future) (money: F.Fx -> unit) =
    let x =
        F.setup (LocalDate(1961, 1, 10))
        |> F.withSpouse (LocalDate(1961, 12, 20))
        |> horizon 70 (m 2030 6)
        |> RMT.configure (noBenefits >> configure)
    lifeCase x future (m 2027 1) money

/// Brokerage stocks of the value given, bought for the basis given.
let brokerageStocks (value: float) (basis: float) (fx: F.Fx) =
    F.put fx F.acctBrokerage Stocks value
    LS.setSlotBasis (Ctx.positionSlot fx.ctx (F.idx fx F.acctBrokerage) Stocks) (usd basis) fx.s

[<Fact>]
let ``REQ-MC-7.1 the tax on the gains of December's refill brokerage sale is settled in that December, not the next year`` () =
    let check = Check()
    // Brokerage stocks 500,000 bought for 200,000; a fixed Floor of 1,000. Stocks fall 5% in February 2027 (so the
    // months spend the cash bucket) and rise 6% in December (0.95 × 1.06 = 1.007, a new Peak), so December refills the
    // cash bucket by selling brokerage stocks, realising 60% of the sale as gain.
    let c = seniors (floorOf 1000.0) (stocksAt [ at 2027 2, -0.05; at 2027 12, 0.06 ]) (brokerageStocks 500000.0 200000.0)
    let t = traceWith (cut c (m 2028 1)) c (pairOf 500000.0 0.0)
    let year2027 = t.months |> List.filter (fun r -> Month.year r.month = 2027)
    let december = year2027 |> List.last
    let refill = december.outcome.december.Value.refill.Value
    check.True("December's refill sells brokerage stocks", (refill.sale.IsSome))
    check.True("at a gain", (float refill.longTermGain > 0.0))
    // The year settled in December 2027 counts every long-term gain of 2027: the arrangement's, the months' funding and
    // the refill's.
    let arrangement = year2027.Head.arrangement.Value
    let funded = year2027 |> List.sumBy (fun r -> float r.outcome.funded.funded.longTermGain)
    let settlement = december.outcome.settlement.Value
    // (and the true-up's own funding, sold after the refill)
    let trueUpFunding = settlement.funded |> Option.map (fun f -> float f.longTermGain) |> Option.defaultValue 0.0
    check.Near(float arrangement.longTermGain + funded + float refill.longTermGain + trueUpFunding, float settlement.closing.income.longTermGains)
    // January 2028's tax year begins with none of it.
    let january = t.months |> List.last
    check.Near(float january.outcome.funded.funded.longTermGain, float january.taxState.income.longTermGains)

[<Fact>]
let ``REQ-MC-7.1 a Retirement Date of December 1 settles that year's taxes in its own month`` () =
    let check = Check()
    // Retirement Date December 2027 (worked January to November). Household cash 50,000.
    let c = lifeCase (lifeHousehold ()) (zeroFuture ()) (m 2027 12) (fun fx -> F.putCash fx 50000.0)
    let t = traceWith (cut c (m 2028 1)) c (pairOf 50000.0 0.0)
    let first = t.months.Head
    check.True("the first month is December 2027", (first.month = m 2027 12))
    check.True("it settles", (first.outcome.settlement.IsSome && List.last first.steps = Life.SettlementStep))
    check.Int(2027, first.outcome.settlement.Value.closing.year)

[<Fact>]
let ``REQ-MC-7.1 in the Retirement Date's month the Roth employer plan rolled into the Roth IRA carries its balance after that month's growth`` () =
    let check = Check()
    // Roth 401k stocks 40,000 with basis 10,000 (available 10,000, locked 30,000: the pair keeps both); stocks return 10%
    // in January 2027. The rollover carries 44,000, basis 10,000, after January's growth.
    let c = lifeOf id (stocksAt [ at 2027 1, 0.10 ]) (fun fx -> F.put fx F.acctRoth401k Stocks 40000.0; F.putBasis fx F.acctRoth401k 10000.0)
    let t = traceWith (cut c (m 2027 1)) c (pairOf 10000.0 30000.0)
    let january = t.months.Head
    let rolled = january.rollover.Value
    check.Near(44000.0, float rolled.value)
    check.Near(10000.0, float rolled.contributionBasis)
    check.True("growth, then the rollover, the arrangement and the plan", (List.take 4 january.steps = [ Life.GrowthStep; Life.RolloverStep; Life.ArrangementStep; Life.PlanStep ]))

[<Fact>]
let ``REQ-MC-7.1 in the Retirement Date's month the buckets are arranged from the holdings after that month's growth and before its outflows are funded`` () =
    let check = Check()
    // The primary Person born 10 March 1965 (62: past 59½, the IRA available). Rollover IRA stocks 100,000; a fixed
    // Floor of 1,000 (need 12,000 a year; targets 12,000 × 1.15 = 13,800 of cash and 4 × 13,800 = 55,200 of bonds).
    // Stocks fall 10% in January 2027 (below the Peak, so outflows spend cash first). After growth the IRA holds 90,000
    // of stocks; the arrangement exchanges 69,000 of them: 21,000 stocks are left (arranging before growth would leave
    // 27,900). The month's withdrawals spend the IRA's cash, not its stocks.
    let c =
        lifeCase (F.setup F.bornMar1965 |> horizon 70 (m 2034 6) |> RMT.configure (floorOf 1000.0)) (stocksAt [ at 2027 1, -0.10 ]) (m 2027 1) (fun fx ->
            F.put fx F.acctRolloverIra Stocks 100000.0)
    let i = cut c (m 2027 1)
    let t = traceWith i c (pairOf 100000.0 0.0)
    let january = t.months.Head
    check.Near(13800.0, float january.arrangement.Value.targets.cash)
    check.Near(55200.0, float january.arrangement.Value.targets.bonds)
    let _, s = liveWith i c (pairOf 100000.0 0.0)
    check.Near(21000.0, classOf c s F.acctRolloverIra Stocks)
    let position step = january.steps |> List.findIndex ((=) step)
    check.True("growth before the arrangement before the funding", (position Life.GrowthStep < position Life.ArrangementStep && position Life.ArrangementStep < position Life.FundingStep))

[<Fact>]
let ``REQ-MC-7.1 REQ-MC-10.3 the Retirement Date's month's first plan counts the bucket arrangement's brokerage gains as year-to-date income`` () =
    let check = Check()
    // Brokerage stocks 100,000 bought for 40,000; stocks fall 10% in January 2027 (90,000, basis 40,000), so the index
    // stays below its Peak all 2027 and no refill is made or projected. The arrangement sells brokerage stocks for the
    // buckets, each dollar sold carrying 5/9 of gain; the year's funding spends the cash and bonds it bought, at no gain.
    let c = seniors (floorOf 1000.0) (stocksAt [ at 2027 1, -0.10 ]) (brokerageStocks 100000.0 40000.0)
    let t = traceWith (cut c (m 2027 1)) c (pairOf 100000.0 0.0)
    let january = t.months.Head
    let placed = january.arrangement.Value
    let sold = float placed.boughtCash + float placed.boughtBonds
    let gain = sold * 5.0 / 9.0
    check.True("the arrangement sells brokerage stocks", (sold > 0.0))
    check.Near(gain, float placed.longTermGain + float placed.shortTermGain)
    let plan = january.plan.Value
    check.Near(gain, float plan.projectedIncome.longTermGains + float plan.projectedIncome.shortTermGains)

[<Fact>]
let ``REQ-MC-7.1 each January after the Retirement Date's year, the year's plan is made from the holdings after January's growth`` () =
    let check = Check()
    // Brokerage stocks 100,000 and household cash 10,000; no outflows and no bucket, so the holdings stand still through
    // 2027. Stocks return 20% in January 2028. The plan's path pays a 0.2% monthly stock yield and nothing else, so the
    // plan projects February to December 2028's dividends on January's holdings after growth (120,000):
    // 120,000 × (1 − 0.998^11). (On 100,000 they would be 100,000 × (1 − 0.998^11).)
    let c = lifeOf noBuckets (stocksAt [ at 2028 1, 0.20 ]) (fun fx -> F.putCash fx 10000.0; F.put fx F.acctBrokerage Stocks 100000.0)
    let i = { cut c (m 2028 1) with path = { flatPath with stockYield = 0.002 } }
    let t = traceWith i c (pairOf 110000.0 0.0)
    let january = List.last t.months
    check.True("January 2028 makes a plan", (january.month = m 2028 1 && january.plan.IsSome))
    check.Near(120000.0 * (1.0 - Math.Pow(0.998, 11.0)), float january.plan.Value.projectedIncome.qualifiedDividends)

[<Fact>]
let ``REQ-MC-7.1 a Retirement Date in January makes one plan for that year, not two`` () =
    let check = Check()
    let c = lifeOf (floorOf 1000.0) (zeroFuture ()) (fun fx -> F.putCash fx 100000.0)
    let t = traceWith (cut c (m 2027 12)) c (pairOf 100000.0 0.0)
    let planned = t.months |> List.filter (fun r -> r.plan.IsSome) |> List.map _.month
    check.True("the one plan of 2027 is January's", (planned = [ m 2027 1 ]))
    check.Int(1, t.months.Head.steps |> List.filter ((=) Life.PlanStep) |> List.length)

// ---------------------------------------------------------------------------------------------
// The identical Future (REQ-MC-5.5)
// ---------------------------------------------------------------------------------------------

/// Projection Life n's Future, tables and output, regenerated here.
let private projection (ctx: Ctx.Context) (set: AssumptionSet.AssumptionSet) (scope: Scope) (n: int) =
    let future, tables = LifeRunner.futureFor ctx set scope Validation n |> orFail
    future, tables, ProjectionLife.run ctx future tables n |> orFail

let private snapshotAt (output: ProjectionLife.ProjectionOutput) (candidate: Month.Month) =
    output.snapshots[Month.monthsFrom output.record.firstCandidate candidate]

[<Fact>]
let ``REQ-MC-5.5 a Retirement Life on Future n lives the same returns, inflation and stock index as Projection Life n in every month from the Retirement Date`` () =
    let check = Check()
    let ctx = runnerContext ()
    let set = setNamed "Vanguard"
    let scope = scopeFor ctx "Vanguard" -0.3
    let runner = LifeRunner.create (runnerInputsFor ctx)
    let candidate = m 2027 6
    let pair = pairOf 200000.0 300000.0
    let future, tables, output = projection ctx set scope 3
    let byRunner = runner.RunRetirement(requestFor scope 3 candidate pair) |> orFail
    let onProjectionsFuture = lifeOnFuture ctx set future tables (snapshotAt output candidate) candidate pair
    check.True("the runner's Life 3 is the Life lived on Projection Life 3's Future", (byRunner = onProjectionsFuture))
    // Each year end's cumulative inflation is Projection Life 3's Future's at that December's end.
    for y in byRunner.yearEnds do
        let i = Month.monthsFrom tables.firstMonth (m y.year 12) + 1
        let byHand = [ 0 .. i - 1 ] |> List.fold (fun acc k -> acc * (1.0 + future.inflation[k])) 1.0
        check.Within(1e-12, byHand, y.cumulativeInflation)
    let _, _, other = projection ctx set scope 4
    let otherFuture, otherTables, _ = projection ctx set scope 4
    ignore other
    check.True("and not the Life on Future 4", (byRunner <> lifeOnFuture ctx set otherFuture otherTables (snapshotAt output candidate) candidate pair))

[<Fact>]
let ``REQ-MC-5.5 two Retirement Lives on Future n with different Retirement Dates live the same returns, inflation, stock index and Equity Peak in every month both live`` () =
    let check = Check()
    let ctx = runnerContext ()
    let set = setNamed "Vanguard"
    let scope = scopeFor ctx "Vanguard" -0.3
    let runner = LifeRunner.create (runnerInputsFor ctx)
    let pair = pairOf 200000.0 300000.0
    let future, tables, output = projection ctx set scope 5
    let early = runner.RunRetirement(requestFor scope 5 (m 2027 3) pair) |> orFail
    let late = runner.RunRetirement(requestFor scope 5 (m 2028 1) pair) |> orFail
    // Each is the Life lived on the one Future 5 (its returns, inflation, stock index and Peak), from its own date.
    check.True("the early Life lives Future 5", (early = lifeOnFuture ctx set future tables (snapshotAt output (m 2027 3)) (m 2027 3) pair))
    check.True("the late Life lives Future 5", (late = lifeOnFuture ctx set future tables (snapshotAt output (m 2028 1)) (m 2028 1) pair))
    // Both record each common year end at the same cumulative inflation.
    for y in late.yearEnds do
        let e = early.yearEnds |> List.find (fun x -> x.year = y.year)
        check.Near(e.cumulativeInflation, y.cumulativeInflation)

/// The household's context under another policy (2 years of cash, 3 of bonds, the bracket fill to 22%).
let private otherPolicyContext () =
    let x = F.setup F.bornJan1970 |> horizon 80 (m 2029 6) |> RMT.configure (withPolicy (fun p -> { p with cashBucketYears = 2.0; bondBucketYears = 3.0; bracketFillTopRate = 0.22 }))
    (RMT.buildOn x (zeroFuture ())).ctx

let private sameFuture (check: Check) (a: Future * FutureTables) (b: Future * FutureTables) =
    let fa, ta = a
    let fb, tb = b
    check.True("the same stock returns", (fa.stockTotal = fb.stockTotal))
    check.True("the same bond returns", (fa.bondTotal = fb.bondTotal))
    check.True("the same cash returns", (fa.cash = fb.cash))
    check.True("the same inflation", (fa.inflation = fb.inflation && ta.cumulativeInflation = tb.cumulativeInflation))
    check.True("the same stock index and Equity Peak", (ta.stockIndex = tb.stockIndex && ta.equityPeak = tb.equityPeak))

[<Fact>]
let ``REQ-MC-5.5 two Retirement Lives on Future n under different policies live the same returns, inflation, stock index and Equity Peak in every month`` () =
    let check = Check()
    let ctxA = runnerContext ()
    let ctxB = otherPolicyContext ()
    let set = setNamed "Vanguard"
    let futureA = LifeRunner.futureFor ctxA set (scopeFor ctxA "Vanguard" -0.3) Validation 6 |> orFail
    let futureB = LifeRunner.futureFor ctxB set (scopeFor ctxB "Vanguard" -0.3) Validation 6 |> orFail
    sameFuture check futureA futureB
    // The Life under policy B, run by its own runner, is the Life lived on that same Future.
    let pair = pairOf 200000.0 300000.0
    let runnerB = LifeRunner.create (runnerInputsFor ctxB)
    let outputB = ProjectionLife.run ctxB (fst futureA) (snd futureA) 6 |> orFail
    let lifeB = runnerB.RunRetirement(requestFor (scopeFor ctxB "Vanguard" -0.3) 6 (m 2027 6) pair) |> orFail
    check.True("policy B's Life lives Future 6", (lifeB = lifeOnFuture ctxB set (fst futureA) (snd futureA) (snapshotAt outputB (m 2027 6)) (m 2027 6) pair))

[<Fact>]
let ``REQ-MC-5.5 two Lives on Future n under different rules sets live the same returns, inflation, stock index and Equity Peak in every month`` () =
    let check = Check()
    let ctxA = runnerContext ()
    // An alternate rules set: the current one under another version.
    let rulesB = RulesData.create (Some "alternate") (RulesData.rows ctxA.rules |> List.ofArray) (RulesData.tables ctxA.rules) |> orFail
    let settingsB = RulesProjection.settings rulesB None None None |> orFail
    let ctxB = Ctx.prepare ctxA.household rulesB settingsB |> orFail
    let set = setNamed "Vanguard"
    let futureA = LifeRunner.futureFor ctxA set (scopeFor ctxA "Vanguard" 0.3) Validation 7 |> orFail
    let futureB = LifeRunner.futureFor ctxB set (scopeFor ctxB "Vanguard" 0.3) Validation 7 |> orFail
    check.True("the rules sets differ", (RulesData.version ctxA.rules <> RulesData.version ctxB.rules))
    sameFuture check futureA futureB

[<Fact>]
let ``REQ-MC-5.5 a Retirement Life's Equity Peak in its first month is the highest the stock index reached in Projection Life n from the as-of date`` () =
    let check = Check()
    // Stocks rise 20% in March 2027 and fall 30% in May 2027: in September 2027 the index is 0.84 against a Peak of 1.2
    // (Drawdown 30%, deeper than 20%). Retirement Date September 2027; Roth IRA stocks 100,000, all basis; a Floor of
    // 1,000 drawn from them. September's sale is a Forced Equity Sale only against the Peak reached before the
    // Retirement Date.
    let c = lifeCase (lifeHousehold () |> RMT.configure (floorOf 1000.0)) (stocksAt [ at 2027 3, 0.20; at 2027 5, -0.30 ]) (m 2027 9) (rothOnly 100000.0)
    check.Within(1e-12, 1.2, c.fx.tables.equityPeak[at 2027 9])
    let t = traceWith (cut c (m 2027 9)) c (pairOf 100000.0 0.0)
    check.True("September's sale is a Forced Equity Sale", (t.outcome.forcedEquitySales |> List.exists (fun s -> s.month = m 2027 9)))
    check.Near(1000.0, float (t.outcome.forcedEquitySales |> List.find (fun s -> s.month = m 2027 9)).amount)

// ---------------------------------------------------------------------------------------------
// A pure function (REQ-MC-6.3)
// ---------------------------------------------------------------------------------------------

// A Life with something in every step: both Persons on the marketplace (benchmark 420), household cash 900,000 earning
// 0.3% a month, a fixed Floor of 2,000, brokerage stocks 100,000 bought for 60,000 and an IRA; stocks rising and
// falling.
let private busyLife () =
    let future =
        let f = stocksAt [ at 2027 2, 0.05; at 2027 6, -0.25; at 2028 3, 0.40 ]
        { f with cash = Array.create f.months 0.003 }
    lifeOf (RMT.withHealthcare 420.0 1200.0 >> floorOf 2000.0) future (fun fx ->
        F.putCash fx 900000.0
        brokerageStocks 100000.0 60000.0 fx
        F.put fx F.acctRolloverIra Stocks 200000.0)

let private busyInputs (c: LifeCase) = { inputs c with path = { flatPath with cash = 0.003 } }

[<Fact>]
let ``REQ-MC-6.3 simulating the same Retirement Life twice gives identical records`` () =
    let check = Check()
    let c = busyLife ()
    let pair = pairOf 1000000.0 200000.0
    let first, s1 = liveWith (busyInputs c) c pair
    let second, s2 = liveWith (busyInputs c) c pair
    check.True("the same outcome", (first = second))
    check.True("the same final state", (s1.values = s2.values))
    check.True("a Life that did something", (first.yearEnds.Length = 3))

[<Fact>]
let ``REQ-MC-6.3 simulating the same Projection Life twice gives identical records`` () =
    let check = Check()
    let c = busyLife ()
    let first = ProjectionLife.run c.fx.ctx c.future c.fx.tables 1 |> orFail
    let second = ProjectionLife.run c.fx.ctx c.future c.fx.tables 1 |> orFail
    check.True("the same record", (first.record = second.record))
    check.True("the same states", (first.snapshots = second.snapshots))

[<Fact>]
let ``REQ-MC-6.3 a Retirement Life simulated after other Lives with different Futures, policies and tested pairs gives the records it gives simulated first`` () =
    let check = Check()
    let c = busyLife ()
    let pair = pairOf 1000000.0 200000.0
    let alone, _ = liveWith (busyInputs c) c pair
    // One state serving Life after Life, as the runner's does: first a Life on another Future with another pair, then a
    // Life under another policy, then the Life again.
    let s = LS.ofSnapshot c.fx.ctx.layout c.snapshot
    let otherFuture = lifeOf (floorOf 500.0) (stocksAt [ at 2027 1, -0.40 ]) (rothOnly 50000.0)
    Life.runRetirementOn s (inputs otherFuture) otherFuture.snapshot (pairOf 30000.0 0.0) |> orFail |> ignore
    let otherPolicy =
        lifeOf (floorOf 2000.0 >> withPolicy (fun p -> { p with cashBucketYears = 3.0; bracketFillTopRate = 0.22 })) (zeroFuture ()) (fun fx -> F.putCash fx 400000.0)
    Life.runRetirementOn s (inputs otherPolicy) otherPolicy.snapshot (pairOf 400000.0 0.0) |> orFail |> ignore
    let after = Life.runRetirementOn s (busyInputs c) c.snapshot pair |> orFail
    check.True("the same outcome after other Lives", (after = alone))

[<Fact>]
let ``REQ-MC-6.4 the runner gives a Retirement Life the same outcome whether its Projection Life is kept, dropped for another group's, never projected, or the Lives are run in parallel`` () =
    let check = Check()
    let ctx = runnerContext ()
    let scope = scopeFor ctx "Vanguard" -0.3
    let other = { scope with assumptionSet = "BlackRock" }
    let requests =
        [ for n in 0..3 do
              for candidate in [ m 2027 6; m 2028 1 ] do
                  for pair in [ Unrescaled; pairOf 600000.0 200000.0 ] do
                      requestFor scope n candidate pair ]
    let project (runner: LifeRunner.LifeRunner) (sc: Scope) =
        for n in 0..3 do
            runner.RunProjection({ scope = sc; futureSet = Validation; n = n }) |> orFail |> ignore
    let outcomes (runner: LifeRunner.LifeRunner) = requests |> List.map (fun r -> runner.RunRetirement r |> orFail)
    // Never projected: every Projection Life simulated again for its Retirement Lives.
    let recomputed = outcomes (LifeRunner.create (runnerInputsFor ctx))
    // Kept: the Projection Lives run first and read from the store.
    let kept =
        let runner = LifeRunner.create (runnerInputsFor ctx)
        project runner scope
        outcomes runner
    // Dropped: kept, then another Assumption Set's Projection Life drops them before the Retirement Lives.
    let dropped =
        let runner = LifeRunner.create (runnerInputsFor ctx)
        project runner scope
        runner.RunProjection({ scope = other; futureSet = Validation; n = 0 }) |> orFail |> ignore
        outcomes runner
    // In parallel: the Projection Lives kept, every Retirement Life four times over on eight threads, in reverse order.
    let inParallel =
        let runner = LifeRunner.create (runnerInputsFor ctx)
        project runner scope
        let all = Array.ofList (List.replicate 4 requests |> List.concat |> List.rev)
        let results = Array.zeroCreate all.Length
        System.Threading.Tasks.Parallel.For(
            0,
            all.Length,
            System.Threading.Tasks.ParallelOptions(MaxDegreeOfParallelism = 8),
            fun i -> results[i] <- runner.RunRetirement all[i] |> orFail
        )
        |> ignore
        results |> Array.rev |> Array.chunkBySize requests.Length
    check.True("the Lives differ from one another", (recomputed |> List.distinct |> List.length > 1))
    check.True("kept as recomputed", (kept = recomputed))
    check.True("dropped as recomputed", (dropped = recomputed))
    for i in 0 .. inParallel.Length - 1 do
        check.True(sprintf "parallel pass %d as recomputed" i, (List.ofArray inParallel[i] = recomputed))

// ---------------------------------------------------------------------------------------------
// The policy (REQ-MC-9.1)
// ---------------------------------------------------------------------------------------------

[<Fact>]
let ``REQ-MC-9.1 a Retirement Life records the name, version and parameters of the policy it ran under`` () =
    let check = Check()
    let policy (p: Policy) =
        { p with
            cashBucketYears = 2.0
            bondBucketYears = 3.0
            acaCapMargin = usd 1500.0
            bracketFillTopRate = 0.22
            rothConversions = Map [ 2028, usd 10000.0 ]
            rollRothEmployerPlanAtRetirement = false }
    let c = lifeOf (withPolicy policy) (zeroFuture ()) (fun fx -> F.putCash fx 100000.0)
    let outcome, _ = liveWith (inputs c) c (pairOf 100000.0 0.0)
    let recorded = outcome.policy
    check.True("the policy's name", (recorded.policy.name = "baseline"))
    check.Int(1, recorded.policy.version)
    let parameter name = recorded.parameters |> List.find (fun (n, _) -> n = name) |> snd
    check.Near(2.0, parameter "cashBucketYears")
    check.Near(3.0, parameter "bondBucketYears")
    check.Near(1500.0, parameter "acaCapMargin")
    check.Near(0.22, parameter "bracketFillTopRate")
    check.Near(0.0, parameter "rollRothEmployerPlanAtRetirement")
    check.Near(10000.0, parameter "rothConversion.2028")
    // The exemplar's annual plan method, projection, recorded as annualPlanMethod.projection = 1 (step 9, f2-names.md).
    check.Near(1.0, parameter "annualPlanMethod.projection")
    check.Int(7, recorded.parameters.Length)

// ---------------------------------------------------------------------------------------------
// A Projection Life's records (REQ-MC-11.1)
// ---------------------------------------------------------------------------------------------

/// A Projection Life of the household (its Start State's own money) on a Future with 0.1% inflation a month, and the
/// same household lived here through WorkingLife.step for the states at each month's start.
let private projectionCase (setup: F.Setup) =
    let future =
        let f = zeroFuture ()
        { f with
            inflation = Array.create f.months 0.001
            stockTotal = Array.create f.months 0.004 }
    let fx = RMT.buildOn setup future
    let output = ProjectionLife.run fx.ctx future fx.tables 1 |> orFail
    let s = Ctx.create fx.ctx fx.tables.rulesYears[0] |> orFail
    let states =
        [ for k in 0 .. Month.monthsFrom (m 2026 12) (searchEnd fx.ctx.household) do
              let month = m 2026 12 |> Month.addMonths k
              yield month, LS.snapshot s
              WorkingLife.step fx.ctx future fx.tables month s |> orFail |> ignore ]
        |> Map.ofList
    fx, output, (fun month -> LS.ofSnapshot fx.ctx.layout states[month])

let private balanceOf (fx: F.Fx) (s: LS.LifeState) (name: string) = float (LS.accountBalance (F.idx fx name) s)
let private rothBasisPart (fx: F.Fx) (s: LS.LifeState) (name: string) =
    max 0.0 (min (float (LS.contributionBasis (F.idx fx name) s)) (balanceOf fx s name))

let private countableByHand (fx: F.Fx) (s: LS.LifeState) =
    float (LS.householdCash s)
    + (fx.ctx.runTables.accounts |> Array.filter (fun a -> a.kind <> Hsa) |> Array.sumBy (fun a -> float (LS.accountBalance a.index s)))

[<Fact>]
let ``REQ-MC-11.1 a Projection Life records its available funds, countable wealth and cumulative inflation at the first of each candidate month and at no other month`` () =
    let check = Check()
    // Candidates January 2027 to June 2029 (the search range): 30 months.
    let fx, output, stateAt = projectionCase (lifeHousehold ())
    let record = output.record
    check.True("the first candidate is January 2027", (record.firstCandidate = m 2027 1))
    check.Int(30, record.countableWealth.Length)
    check.Int(30, record.availableFunds.Length)
    check.Int(30, record.cumulativeInflation.Length)
    for k in [ 0; 7; 29 ] do
        let month = m 2027 1 |> Month.addMonths k
        // Cumulative inflation at the month's first day: December 2026 to the month before, 0.1% each.
        check.Within(1e-12, Math.Pow(1.001, float (k + 1)), record.cumulativeInflation[k])
        check.Near(countableByHand fx (stateAt month), float record.countableWealth[k])

[<Fact>]
let ``REQ-MC-11.1 a Projection Life's recorded available funds at a candidate judge each account by its owner's age at that candidate`` () =
    let check = Check()
    // The primary Person born 10 July 1967: 59½ on a month's first day from February 2027 (the rule of 55 applies to the
    // 401k: 55 in 2022); the spouse 48. In January 2027 the primary Person's Rollover IRA is locked and their Roth
    // accounts count only their basis (the Roth 401k as the Roth IRA it is rolled into); in February all the primary
    // Person's accounts are available. The spouse's IRA stays locked and her Roth IRA counts its basis.
    let fx, output, stateAt = projectionCase (F.setup (LocalDate(1967, 7, 10)) |> horizon 65 (m 2029 6))
    let byHand (s: LS.LifeState) (primaryPast59Half: bool) =
        let primaryRoth name = if primaryPast59Half then balanceOf fx s name else rothBasisPart fx s name
        float (LS.householdCash s)
        + balanceOf fx s F.acctBrokerage
        + balanceOf fx s F.acct401k
        + primaryRoth F.acctRothIra
        + primaryRoth F.acctRoth401k
        + rothBasisPart fx s F.acctSpouseRothIra
        + (if primaryPast59Half then balanceOf fx s F.acctRolloverIra else 0.0)
    let january = stateAt (m 2027 1)
    let february = stateAt (m 2027 2)
    check.True("the Rollover IRA holds money", (balanceOf fx february F.acctRolloverIra > 0.0))
    check.Near(byHand january false, float output.record.availableFunds[0])
    check.Near(byHand february true, float output.record.availableFunds[1])

[<Fact>]
let ``REQ-MC-11.1 a Projection Life's recorded countable wealth leaves out the HSA`` () =
    let check = Check()
    let fx, output, stateAt = projectionCase (lifeHousehold ())
    let s = stateAt (m 2027 4)
    let hsaBalance = balanceOf fx s F.acctHsa
    check.True("the HSA holds money", (hsaBalance > 0.0))
    let all = float (LS.householdCash s) + (fx.ctx.runTables.accounts |> Array.sumBy (fun a -> float (LS.accountBalance a.index s)))
    check.Near(all - hsaBalance, float output.record.countableWealth[3])

// ---------------------------------------------------------------------------------------------
// Bankruptcy and Years Short (REQ-MC-11.1)
// ---------------------------------------------------------------------------------------------

[<Fact>]
let ``REQ-MC-11.1 a Retirement Life that cannot meet a month's required outflows from permitted withdrawals records itself bankrupt in that month`` () =
    let check = Check()
    // Floor 10,000 a month; household cash 25,000 and a Rollover IRA of 100,000 locked before 59½ (no withdrawal from it
    // is permitted without additional tax). January and February paid from cash; March is 5,000 short.
    let c = lifeOf (floorOf 10000.0) (zeroFuture ()) (fun fx -> F.putCash fx 25000.0; F.put fx F.acctRolloverIra Stocks 100000.0)
    let t = trace c (pairOf 25000.0 100000.0)
    check.True("bankrupt in March 2027", (t.outcome.bankruptcy |> Option.exists (fun b -> b.month = m 2027 3)))
    check.True("not in January or February", (t.months |> List.take 2 |> List.forall (fun r -> not r.bankrupt)))

[<Fact>]
let ``REQ-MC-11.1 a Retirement Life that can pay a December's other outflows but not that December's tax true-up is bankrupt in that December`` () =
    let check = Check()
    // Household cash 100,000; a fixed Floor of 11,990. Cash earns 50% in February 2027 only, which January's plan (on a
    // path with no cash return) did not foresee: 0.5 × 88,010 = 44,005 of interest and no instalment for its tax.
    // Cash after December's Floor: 132,015 − 11 × 11,990 = 125. The true-up is the tax on 44,005: federal 10% of
    // (44,005 − 33,200) = 1,080.50 and North Carolina 3.49% of (44,005 − 25,500) = 645.82, 1,726.32 — more than 125.
    let future =
        let f = zeroFuture ()
        { f with cash = Array.init f.months (fun i -> if i = at 2027 2 then 0.5 else 0.0) }
    let c = lifeOf (floorOf 11990.0 >> noBuckets) future (fun fx -> F.putCash fx 100000.0)
    let t = traceWith (cut c (m 2028 1)) c (pairOf 100000.0 0.0)
    let december = t.months |> List.find (fun r -> r.month = m 2027 12)
    check.True("December's own outflows are met", (not december.outcome.funded.funded.bankrupt))
    check.Near(1726.32, Math.Round(float december.outcome.settlement.Value.trueUp, 2))
    check.True("the true-up is not", (december.outcome.settlement.Value.bankrupt))
    check.True("the Life is bankrupt in December 2027", (t.outcome.bankruptcy |> Option.exists (fun b -> b.month = m 2027 12)))

[<Fact>]
let ``REQ-MC-11.1 a bankrupt Life nine months before a Horizon birthday on the 1st records Years Short of 0.8, rounded half up from 0.75`` () =
    let check = Check()
    // Born 1 February 1970: the Horizon birthday 1 February 2030. Floor 1,000 a month, household cash 28,500: January 2027
    // to April 2029 (28 months) paid, May 2029 short. From May 2029 to the Horizon: May 2029 to January 2030, 9 months,
    // 0.75 years, 0.8 rounded half up.
    let c = lifeCase (F.setup (LocalDate(1970, 2, 1)) |> horizon 60 (m 2029 1) |> RMT.configure (floorOf 1000.0)) (zeroFuture ()) (m 2027 1) (fun fx -> F.putCash fx 28500.0)
    let outcome, _ = liveWith (inputs c) c (pairOf 28500.0 0.0)
    let b = outcome.bankruptcy.Value
    check.True("bankrupt in May 2029", (b.month = m 2029 5))
    check.Near(0.8, b.yearsShort)

[<Fact>]
let ``REQ-MC-11.1 a Retirement Life that reaches the Horizon records not bankrupt and Years Short of zero`` () =
    let check = Check()
    let c = lifeOf (floorOf 1000.0) (zeroFuture ()) (fun fx -> F.putCash fx 100000.0)
    let t = trace c (pairOf 100000.0 0.0)
    check.True("it reaches January 2030", (List.last t.months).month = m 2030 1)
    check.True("not bankrupt", (t.outcome.bankruptcy.IsNone))
    check.Near(0.0, t.outcome.bankruptcy |> Option.map _.yearsShort |> Option.defaultValue 0.0)

[<Fact>]
let ``REQ-MC-11.1 a bankrupt Life's Funded Ratio is measured at the end of its bankrupt month, and a replay bankrupt within its window records that ratio as the ratio at the end of its lived window`` () =
    let check = Check()
    // Floor 10,000 a month; household cash 25,000 and a Rollover IRA of 100,000 in stocks, locked before 59½; no
    // buckets. The IRA's stocks rise 50% in March 2027, the month the Life is bankrupt (5,000 short), so March's ratio
    // is above February's, the lowest. March's ratio: the Portfolio at its end (summed from the Life's state, the IRA
    // less 15%) over 10,000 × Σ 1.02^(−j/12), j = 1 … 34 (April 2027 to January 2030). Judged as a replay whose window
    // ends December 2028, the ratio recorded for the window is March's, not the lowest.
    let c =
        lifeOf (floorOf 10000.0 >> noBuckets) (stocksAt [ at 2027 3, 0.50 ]) (fun fx ->
            F.putCash fx 25000.0
            F.put fx F.acctRolloverIra Stocks 100000.0)
    let pair = pairOf 25000.0 100000.0
    let i = { inputs c with replayWindowEnd = Some(m 2028 12) }
    let t = traceWith i c pair
    let _, s = liveWith i c pair
    let a34 = [ 1..34 ] |> List.sumBy (fun j -> Math.Pow(1.02, -float j / 12.0))
    let march = weightedPortfolio c s / (10000.0 * a34)
    check.True("bankrupt in March 2027", (t.outcome.bankruptcy |> Option.exists (fun b -> b.month = m 2027 3)))
    check.Near(march, FR.toFloat (List.last t.months).fundedRatio)
    check.True("February's is the lowest", (t.outcome.lowestFundedRatioMonth = m 2027 2))
    check.Near(march, t.outcome.replayWindow.Value.fundedRatioAtEndOfLivedWindow)
    check.True("the window is December 2028's", (t.outcome.replayWindow.Value.windowEnd = m 2028 12))

// ---------------------------------------------------------------------------------------------
// Forced Equity Sales (REQ-MC-11.1)
// ---------------------------------------------------------------------------------------------

/// Roth IRA stocks 100,000, all basis, and a fixed Floor of 1,000 drawn from them each month; the stock index falls
/// by `fall` in December 2026 and stays there.
let private equityCase (configure: Configuration -> Configuration) (fall: float) =
    lifeOf (floorOf 1000.0 >> configure) (stocksAt [ 0, -fall ]) (rothOnly 100000.0)

let private salesThrough (c: LifeCase) (last: Month.Month) =
    let t = traceWith (cut c last) c (pairOf 100000.0 0.0)
    t, t.outcome.forcedEquitySales |> List.map (fun s -> s.month, Math.Round(float s.amount, 6))

[<Fact>]
let ``REQ-MC-11.1 equity reduced, net of equity bought, to fund outflows in a month after the Retirement Date's month with Drawdown deeper than the configured depth is recorded as a Forced Equity Sale of that month and net amount`` () =
    let check = Check()
    // Drawdown 30% from December 2026 on; each month 1,000 of stocks sold to fund the Floor, none bought.
    let _, sales = salesThrough (equityCase id 0.30) (m 2027 3)
    check.True("February's sale is recorded", (sales |> List.exists (fun (month, _) -> month = m 2027 2)))
    check.Near(1000.0, sales |> List.find (fun (month, _) -> month = m 2027 2) |> snd)
    check.Near(1000.0, sales |> List.find (fun (month, _) -> month = m 2027 3) |> snd)

[<Fact>]
let ``REQ-MC-11.1 equity reduced, net of equity bought, to fund outflows in the Retirement Date's own month with Drawdown deeper than the configured depth is recorded as a Forced Equity Sale of that month`` () =
    let check = Check()
    let _, sales = salesThrough (equityCase id 0.30) (m 2027 1)
    check.True("January 2027 (the Retirement Date's month) is recorded", (sales |> List.map fst = [ m 2027 1 ]))
    check.Near(1000.0, snd sales.Head)

[<Fact>]
let ``REQ-MC-11.1 equity sold to fund outflows with Drawdown exactly at the configured depth is not a Forced Equity Sale`` () =
    let check = Check()
    // Depth 25%; the index falls exactly 25% (0.75 against a Peak of 1). Stocks are sold each month, none is a Forced
    // Equity Sale. A fall of 26% is.
    let depth = withTest (fun t -> { t with drawdownDepth = 0.25 })
    let t, sales = salesThrough (equityCase depth 0.25) (m 2027 3)
    check.True("stocks are sold to fund the Floor", (t.months |> List.forall (fun r -> float r.outcome.funded.funded.stocksSold > 0.0)))
    check.Int(0, sales.Length)
    let _, deeper = salesThrough (equityCase depth 0.26) (m 2027 3)
    check.Int(3, deeper.Length)

[<Fact>]
let ``REQ-MC-11.1 equity sold to fund outflows while the stock index is at its Equity Peak is not a Forced Equity Sale`` () =
    let check = Check()
    let t, sales = salesThrough (equityCase id 0.0) (m 2027 3)
    check.True("stocks are sold to fund the Floor", (t.months |> List.forall (fun r -> float r.outcome.funded.funded.stocksSold > 0.0)))
    check.Int(0, sales.Length)

/// Retirement Date September 2027, after eight months' wages (80,000); the ACA cap's margin set to 6,560, so the cap is
/// 86,560 − 6,560 = 80,000 and the arrangement's room is zero: it sells nothing in the brokerage (its stocks, bought for
/// nothing, are all gain). Brokerage stocks 50,000; the Rollover IRA (locked) holds the cash given, which the
/// arrangement keeps as the cash bucket; a Floor of 1,000. Before 59½ the tax policy draws the brokerage while the
/// bucket rule spends cash: the brokerage sells 1,000 of stocks and the IRA exchanges cash for stocks as far as its cash
/// allows.
let mirroredCase (iraCash: float) (fall: float) =
    let x = lifeHousehold () |> RMT.configure (floorOf 1000.0 >> withPolicy (fun p -> { p with acaCapMargin = usd 6560.0 }))
    lifeCase x (stocksAt [ 0, -fall ]) (m 2027 9) (fun fx ->
        brokerageStocks 50000.0 0.0 fx
        F.put fx F.acctRolloverIra Cash iraCash)

[<Fact>]
let ``REQ-MC-11.1 equity bought in a month to at least the value of equity sold is not a Forced Equity Sale, however deep the Drawdown`` () =
    let check = Check()
    // Drawdown 50%; the IRA's 5,500 of cash mirrors September's and October's sales in full.
    let c = mirroredCase 5500.0 0.50
    let t = traceWith (cut c (m 2027 10)) c (pairOf 50000.0 5500.0)
    // Each month the brokerage sells the Floor and the month's tax instalment in stocks, and the IRA buys as much.
    for r in t.months do
        check.True("stocks are sold to fund the month", float r.outcome.funded.funded.stocksSold > 1000.0)
        check.Near(float r.outcome.funded.funded.stocksSold, float r.outcome.funded.funded.stocksBought)
    check.Int(0, t.outcome.forcedEquitySales.Length)

[<Fact>]
let ``REQ-MC-11.1 Forced Equity Sales in two months are each recorded with their own month and amount`` () =
    let check = Check()
    // Drawdown 30%; the Floor of 1,000 and a Lump Sum of 2,000 in February 2027: 1,000, 3,000 and 1,000 of stocks sold.
    let c = lifeOf (floorOf 1000.0 >> RMT.withLumpSums [ RMT.lumpSum 2000.0 (m 2027 2) Portfolio ]) (stocksAt [ 0, -0.30 ]) (rothOnly 100000.0)
    let _, sales = salesThrough c (m 2027 3)
    check.True("three months recorded, each its own", (sales |> List.map fst = [ m 2027 1; m 2027 2; m 2027 3 ]))
    check.Near(1000.0, snd sales[0])
    check.Near(3000.0, snd sales[1])
    check.Near(1000.0, snd sales[2])

[<Fact>]
let ``REQ-MC-11.1 equity the bucket arrangement sells in the Retirement Date's month is not a Forced Equity Sale, however deep the Drawdown`` () =
    let check = Check()
    // Both Persons over 65; brokerage stocks 100,000 bought for 40,000 and a fixed Floor of 1,000. Stocks fall 30% in
    // December 2026 and stay there. In January 2027 the arrangement sells brokerage stocks for the cash and bond buckets
    // (positioning, made before any outflow is funded); the month's Floor is then paid from the cash it bought, no
    // equity sold to fund it: no Forced Equity Sale.
    let c = seniors (floorOf 1000.0) (stocksAt [ 0, -0.30 ]) (brokerageStocks 100000.0 40000.0)
    let t = traceWith (cut c (m 2027 1)) c (pairOf 100000.0 0.0)
    let january = t.months.Head
    let placed = january.arrangement.Value
    check.True("the arrangement sells brokerage stocks", (float placed.boughtCash + float placed.boughtBonds > 0.0))
    check.Near(0.0, float january.outcome.funded.funded.stocksSold)
    check.Int(0, t.outcome.forcedEquitySales.Length)

[<Fact>]
let ``REQ-MC-11.1 equity sold to fund December's tax true-up with Drawdown deeper than the configured depth is a Forced Equity Sale`` () =
    let check = Check()
    // Household cash 100,000 and Roth IRA stocks 10,000 (all basis); a fixed Floor of 11,990; no buckets. Stocks fall 30%
    // in December 2026 and stay there. Cash earns 50% in February 2027 only, which January's plan did not foresee: the
    // Floor is paid from cash every month, and after December's 125 is left (132,015 − 11 × 11,990). December's tax
    // true-up (the tax on 44,005 of interest, 1,726.32) takes the 125 and sells the rest from the Roth IRA's stocks:
    // December's only Forced Equity Sale, of that rest.
    let future =
        let f = stocksAt [ 0, -0.30 ]
        { f with cash = Array.init f.months (fun i -> if i = at 2027 2 then 0.5 else 0.0) }
    let c =
        lifeOf (floorOf 11990.0 >> noBuckets) future (fun fx ->
            F.putCash fx 100000.0
            rothOnly 10000.0 fx)
    let t = traceWith (cut c (m 2027 12)) c (pairOf 110000.0 0.0)
    let december = t.months |> List.find (fun r -> r.month = m 2027 12)
    let trueUp = float december.outcome.settlement.Value.trueUp
    check.Near(1726.32, Math.Round(trueUp, 2))
    check.Near(0.0, float december.outcome.funded.funded.stocksSold)
    check.True("December's sale alone is recorded", (t.outcome.forcedEquitySales |> List.map _.month = [ m 2027 12 ]))
    check.Near(trueUp - 125.0, float t.outcome.forcedEquitySales.Head.amount)

// ---------------------------------------------------------------------------------------------
// The lowest Funded Ratio and the Stress-free Life (REQ-MC-11.1)
// ---------------------------------------------------------------------------------------------

/// A Life whose Funded Ratio moves: Roth IRA stocks 100,000 (all basis), stocks rising and falling, a fixed Floor of
/// 1,000.
let private swingingLife (configure: Configuration -> Configuration) =
    lifeOf (floorOf 1000.0 >> configure) (stocksAt [ at 2027 3, -0.15; at 2027 9, 0.10; at 2028 2, -0.12; at 2028 8, 0.30 ]) (rothOnly 100000.0)

let private ratios (t: Life.Traced) = t.months |> List.map (fun r -> r.month, FR.toFloat r.fundedRatio)

[<Fact>]
let ``REQ-MC-11.1 a Retirement Life records the lowest of its month-end Funded Ratios and the month it occurred`` () =
    let check = Check()
    // Household cash 100,000 against a price-indexed Floor of 1,000; prices rise 20% in June 2027 alone. Judged at zero
    // expected inflation, so d = 1.02^(1/12) − 1 and a(n) = Σ (1 + d)^−j, j = 1 … n. January to May pay 1,000 a month
    // and their ratios rise: (100,000 − 1,000k) / (1,000 a(37 − k)), k = 1 … 5. June's Floor is 1,200 and from its end
    // 31 months (July 2027 to January 2030) remain at 1,200: cash 93,800, ratio 93,800 / (1,200 a(31)) ≈ 2.59, below
    // January's ≈ 2.84; each later month's is higher again, its cash and present value both falling by 1,200 a month.
    let future =
        let f = zeroFuture ()
        { f with inflation = Array.init f.months (fun i -> if i = at 2027 6 then 0.2 else 0.0) }
    let c = lifeOf (RMT.withFloor [ RMT.pricedLine "Example groceries" 1000.0 ]) future (fun fx -> F.putCash fx 100000.0)
    let t = trace c (pairOf 100000.0 0.0)
    let a (n: int) = [ 1..n ] |> List.sumBy (fun j -> Math.Pow(1.02, -float j / 12.0))
    check.Near(93800.0 / (1200.0 * a 31), t.outcome.lowestFundedRatio)
    check.True("the month of the lowest, June 2027", (t.outcome.lowestFundedRatioMonth = m 2027 6))
    check.Near(99000.0 / (1000.0 * a 36), FR.toFloat t.months.Head.fundedRatio)

[<Fact>]
let ``REQ-MC-11.1 when two months tie for a Retirement Life's lowest Funded Ratio, the earlier month is recorded`` () =
    let check = Check()
    // Rent of 2,000 against a Floor of 1,000: every month fully funded, all tied.
    let c = lifeOf (withRentOf 2000.0 >> floorOf 1000.0) (zeroFuture ()) (fun fx -> F.putCash fx 10000.0)
    let t = trace c (pairOf 10000.0 0.0)
    check.True("every month ties", (t.months |> List.forall (fun r -> r.fundedRatio = FR.FullyFunded)))
    check.True("the earliest, January 2027, is recorded", (t.outcome.lowestFundedRatioMonth = m 2027 1))

[<Fact>]
let ``REQ-MC-11.1 a Life not bankrupt, with no Forced Equity Sale and Funded Ratio never below K, is Stress-free`` () =
    let check = Check()
    let c = lifeOf (floorOf 1000.0) (zeroFuture ()) (fun fx -> F.putCash fx 500000.0)
    let t = trace c (pairOf 500000.0 0.0)
    check.True("not bankrupt", (t.outcome.bankruptcy.IsNone))
    check.Int(0, t.outcome.forcedEquitySales.Length)
    check.True("never below K = 1", (t.months |> List.forall (fun r -> FR.toFloat r.fundedRatio >= 1.0)))
    check.True("Stress-free", (t.outcome.stressFree))

[<Fact>]
let ``REQ-MC-11.1 a Life whose lowest Funded Ratio equals K, and otherwise Stress-free, is Stress-free`` () =
    let check = Check()
    let lowest = (trace (swingingLife id) (pairOf 100000.0 0.0)).outcome.lowestFundedRatio
    let atK = trace (swingingLife (minimumK lowest)) (pairOf 100000.0 0.0)
    check.Near(lowest, atK.outcome.lowestFundedRatio)
    check.True("no Forced Equity Sale and not bankrupt", (atK.outcome.forcedEquitySales.IsEmpty && atK.outcome.bankruptcy.IsNone))
    check.True("Stress-free at K equal to its lowest ratio", (atK.outcome.stressFree))
    let aboveK = trace (swingingLife (minimumK (lowest * (1.0 + 1e-12)))) (pairOf 100000.0 0.0)
    check.True("not Stress-free at K just above it", (not aboveK.outcome.stressFree))

[<Fact>]
let ``REQ-MC-11.1 a Life whose Funded Ratio falls below K at one month's end only is not Stress-free`` () =
    let check = Check()
    let sorted = trace (swingingLife id) (pairOf 100000.0 0.0) |> ratios |> List.map snd |> List.sort
    let k = (sorted[0] + sorted[1]) / 2.0
    let t = trace (swingingLife (minimumK k)) (pairOf 100000.0 0.0)
    check.Int(1, ratios t |> List.filter (fun (_, r) -> r < k) |> List.length)
    check.True("no Forced Equity Sale and not bankrupt", (t.outcome.forcedEquitySales.IsEmpty && t.outcome.bankruptcy.IsNone))
    check.True("not Stress-free", (not t.outcome.stressFree))

[<Fact>]
let ``REQ-MC-11.1 a Funded Ratio below K at the end of the Retirement Date's month makes the Life not Stress-free`` () =
    let check = Check()
    // Household cash 100,000 earning 1% a month against a Floor of 1,000: the ratio rises every month, so January
    // 2027's is the lowest. K between January's and February's ratios.
    let future =
        let f = zeroFuture ()
        { f with cash = Array.create f.months 0.01 }
    let life k = lifeOf (floorOf 1000.0 >> minimumK k) future (fun fx -> F.putCash fx 100000.0)
    let first = trace (life 1.0) (pairOf 100000.0 0.0)
    let r = ratios first
    check.True("January 2027's ratio is the lowest", (first.outcome.lowestFundedRatioMonth = m 2027 1))
    let k = (snd r[0] + snd r[1]) / 2.0
    let t = trace (life k) (pairOf 100000.0 0.0)
    check.Int(1, ratios t |> List.filter (fun (_, x) -> x < k) |> List.length)
    check.True("not Stress-free", (not t.outcome.stressFree))

[<Fact>]
let ``REQ-MC-11.1 a Life with one Forced Equity Sale, otherwise Stress-free, is not Stress-free`` () =
    let check = Check()
    // Stocks fall 30% in March 2027 and rise 50% in April (to 1.05, a new Peak): March alone is deeper than 20%.
    let c = lifeOf (floorOf 1000.0) (stocksAt [ at 2027 3, -0.30; at 2027 4, 0.50 ]) (rothOnly 100000.0)
    let t = trace c (pairOf 100000.0 0.0)
    check.True("one Forced Equity Sale, in March 2027", (t.outcome.forcedEquitySales |> List.map _.month = [ m 2027 3 ]))
    check.True("not bankrupt", (t.outcome.bankruptcy.IsNone))
    check.True("never below K", (t.outcome.lowestFundedRatio >= 1.0))
    check.True("not Stress-free", (not t.outcome.stressFree))

[<Fact>]
let ``REQ-MC-11.1 a bankrupt Life whose Funded Ratio was never below K is not Stress-free`` () =
    let check = Check()
    // K = 0; the Floor of 10,000 against 25,000 of cash: bankrupt in March 2027.
    let c = lifeOf (floorOf 10000.0 >> minimumK 0.0) (zeroFuture ()) (fun fx -> F.putCash fx 25000.0)
    let t = trace c (pairOf 25000.0 0.0)
    check.True("bankrupt", (t.outcome.bankruptcy.IsSome))
    check.True("never below K = 0", (t.months |> List.forall (fun r -> FR.toFloat r.fundedRatio >= 0.0)))
    check.Int(0, t.outcome.forcedEquitySales.Length)
    check.True("not Stress-free", (not t.outcome.stressFree))

// ---------------------------------------------------------------------------------------------
// Year-end records (REQ-MC-11.1, 11.2)
// ---------------------------------------------------------------------------------------------

/// Household cash 100,000, HSA 5,000 and a locked Rollover IRA of 50,000 in stocks, stocks returning 0.5% a month;
/// a fixed Floor of 1,000.
let private yearEndLife (future: Future) =
    lifeOf (floorOf 1000.0) future (fun fx ->
        F.putCash fx 100000.0
        F.put fx F.acctHsa Stocks 5000.0
        F.put fx F.acctRolloverIra Stocks 50000.0)

let private yearEndFuture (inflation: float) =
    let f = zeroFuture ()
    { f with
        stockTotal = Array.create f.months 0.005
        inflation = Array.create f.months inflation }

[<Fact>]
let ``REQ-MC-11.1 a Retirement Life records the Portfolio and countable wealth at each year end it lives through, countable wealth being the Portfolio less the HSA`` () =
    let check = Check()
    let c = yearEndLife (yearEndFuture 0.0)
    let pair = pairOf 100000.0 50000.0
    let outcome, _ = liveWith (inputs c) c pair
    check.True("year ends 2027, 2028 and 2029", (outcome.yearEnds |> List.map _.year = [ 2027; 2028; 2029 ]))
    for year in [ 2027; 2028 ] do
        let _, s = liveWith (cut c (m year 12)) c pair
        let portfolio, countable = portfolioOf c s
        let recorded = outcome.yearEnds |> List.find (fun y -> y.year = year)
        check.Near(portfolio, float recorded.portfolio)
        check.Near(countable, float recorded.countableWealth)
        check.True("the HSA is left out", (portfolio - countable > 5000.0))

[<Fact>]
let ``REQ-MC-11.1 a Retirement Life that ends before a year's December records no year-end Portfolio or countable wealth for that year`` () =
    let check = Check()
    // The Life ends in January 2030 (the Horizon): no 2030 record.
    let outcome, _ = liveWith (inputs (yearEndLife (yearEndFuture 0.0))) (yearEndLife (yearEndFuture 0.0)) (pairOf 100000.0 50000.0)
    check.True("no 2030 record", (outcome.yearEnds |> List.forall (fun y -> y.year <> 2030)))
    check.Int(3, outcome.yearEnds.Length)
    // A Life bankrupt in March 2027 records none.
    let c = lifeOf (floorOf 10000.0) (zeroFuture ()) (fun fx -> F.putCash fx 25000.0)
    let bankrupt, _ = liveWith (inputs c) c (pairOf 25000.0 0.0)
    check.Int(0, bankrupt.yearEnds.Length)

/// The marketplace Life (both Persons on the marketplace in 2027, benchmark 420, out-of-pocket 1,200 a year each),
/// household cash 900,000 earning 0.3% a month: the household gets a credit.
let private marketplaceLife (inflation: float) =
    let future =
        let f = zeroFuture ()
        { f with
            cash = Array.create f.months 0.003
            inflation = Array.create f.months inflation }
    let c = lifeOf (RMT.withHealthcare 420.0 1200.0) future (fun fx -> F.putCash fx 900000.0)
    c, { inputs c with path = { flatPath with cash = 0.003; inflation = inflation } }

let private yearSums (t: Life.Traced) (year: int) =
    let months = t.months |> List.filter (fun r -> Month.year r.month = year)
    let health (h: RM.PersonHealthcare) =
        float h.marketplace + float h.outOfPocket + (h.medicare |> Option.map (fun p -> float (Medicare.total p)) |> Option.defaultValue 0.0)
    let healthcare = months |> List.sumBy (fun r -> health r.outcome.funded.outflows.primaryHealthcare + health r.outcome.funded.outflows.spouseHealthcare)
    let settlement = (List.last months).outcome.settlement.Value
    let instalments = months |> List.sumBy (fun r -> float r.outcome.funded.outflows.taxInstalment)
    healthcare, instalments + float settlement.trueUp, float settlement.actual.credit

[<Fact>]
let ``REQ-MC-11.1 a Retirement Life records each year's taxes, healthcare costs and premium tax credit received`` () =
    let check = Check()
    let c, i = marketplaceLife 0.0
    let t = traceWith i c (pairOf 900000.0 0.0)
    for year in [ 2027; 2028 ] do
        let healthcare, taxes, credit = yearSums t year
        let recorded = t.outcome.yearEnds |> List.find (fun y -> y.year = year)
        check.True("a credit is received", (credit > 0.0))
        check.Near(healthcare, float recorded.healthcare)
        check.Near(taxes, float recorded.taxes)
        check.Near(credit, float recorded.premiumTaxCredit)

[<Fact>]
let ``REQ-MC-11.2 each year end's Portfolio and countable wealth are recorded in nominal dollars beside the Life's cumulative inflation at that year end`` () =
    let check = Check()
    // Inflation 0.5% a month: at December 2027's end prices have grown 1.005^13 (December 2026 to December 2027).
    let c = yearEndLife (yearEndFuture 0.005)
    let pair = pairOf 100000.0 50000.0
    let outcome, _ = liveWith (inputs c) c pair
    let _, s = liveWith (cut c (m 2027 12)) c pair
    let portfolio, countable = portfolioOf c s
    let recorded = outcome.yearEnds.Head
    check.Within(1e-12, Math.Pow(1.005, 13.0), recorded.cumulativeInflation)
    check.Near(portfolio, float recorded.portfolio)
    check.Near(countable, float recorded.countableWealth)
    check.Within(1e-12, Math.Pow(1.005, 25.0), outcome.yearEnds[1].cumulativeInflation)

[<Fact>]
let ``REQ-MC-11.2 a year's taxes, healthcare costs and credit are recorded in nominal dollars with that year end's cumulative inflation`` () =
    let check = Check()
    let c, i = marketplaceLife 0.002
    let t = traceWith i c (pairOf 900000.0 0.0)
    let healthcare, taxes, credit = yearSums t 2027
    let recorded = t.outcome.yearEnds.Head
    check.Within(1e-12, Math.Pow(1.002, 13.0), recorded.cumulativeInflation)
    check.Near(healthcare, float recorded.healthcare)
    check.Near(taxes, float recorded.taxes)
    check.Near(credit, float recorded.premiumTaxCredit)

[<Fact>]
let ``REQ-MC-11.2 two Lives with the same holdings at a year end but different cumulative inflation record the same nominal values and different cumulative inflation`` () =
    let check = Check()
    // Life A: no inflation. Life B: 2% inflation in December 2026 only, its pair 1/1.02 of A's, so both start from the
    // same nominal holdings and live the same nominal months (a fixed Floor, no income, no price-indexed flow).
    let futureB =
        let f = zeroFuture ()
        { f with inflation = Array.init f.months (fun i -> if i = 0 then 0.02 else 0.0) }
    let money (fx: F.Fx) = F.putCash fx 100000.0
    let a = lifeOf (floorOf 1000.0) (zeroFuture ()) money
    let b = lifeOf (floorOf 1000.0) futureB money
    let outcomeA, _ = liveWith (inputs a) a (pairOf 100000.0 0.0)
    let outcomeB, _ = liveWith (inputs b) b (pairOf (100000.0 / 1.02) 0.0)
    let ya = outcomeA.yearEnds.Head
    let yb = outcomeB.yearEnds.Head
    check.Near(float ya.portfolio, float yb.portfolio)
    check.Near(float ya.countableWealth, float yb.countableWealth)
    check.Near(1.0, ya.cumulativeInflation)
    check.Near(1.02, yb.cumulativeInflation)

// =============================================================================
// REQ-MC-9.1 — the annual plan's method recorded with the policy (follow-up build)
// =============================================================================

/// The annual plan's method of the exemplar configuration read with no policy.annualPlanMethod item: the method a
/// household that names none runs under.
let unconfiguredPlanMethod () : PlanMethod =
    HouseholdConfiguration.edited [ HouseholdConfiguration.remove "policy.annualPlanMethod" ]
    |> MonteCarloHouseholdConverters.readHouseholdConfiguration
    |> Result.defaultWith (fun e -> failwith (e.ToMessage()))
    |> _.policy.planMethod

// The method's parameters among the recorded ones (the policy records it as annualPlanMethod.<name> = 1).
let private methodParameters (outcome: RetirementOutcome) =
    outcome.policy.parameters |> List.filter (fun (name, _) -> name.StartsWith "annualPlanMethod")

[<Fact>]
let ``REQ-MC-9.1 REQ-MC-9.2 a Retirement Life run under the projection method records projection as the annual plan's method among its policy's parameters`` () =
    let check = Check()
    let c = lifeOf (withPolicy (fun p -> { p with planMethod = Projection })) (zeroFuture ()) (fun fx -> F.putCash fx 100000.0)
    let outcome, _ = liveWith (inputs c) c (pairOf 100000.0 0.0)
    let recorded = methodParameters outcome
    check.True($"annualPlanMethod.projection = 1 and no other method; recorded %A{recorded}", (recorded = [ "annualPlanMethod.projection", 1.0 ]))

[<Fact>]
let ``REQ-MC-9.1 REQ-MC-9.2 a Retirement Life run with no annual plan method configured records estimate as the annual plan's method among its policy's parameters`` () =
    let check = Check()
    let c = lifeOf (withPolicy (fun p -> { p with planMethod = unconfiguredPlanMethod () })) (zeroFuture ()) (fun fx -> F.putCash fx 100000.0)
    let outcome, _ = liveWith (inputs c) c (pairOf 100000.0 0.0)
    let recorded = methodParameters outcome
    check.True($"annualPlanMethod.estimate = 1 and no other method; recorded %A{recorded}", (recorded = [ "annualPlanMethod.estimate", 1.0 ]))

// ---------------------------------------------------------------------------------------------
// Forced Equity Sales: only the bucket rule's stocks, outside the HSA (§1 as edited 2026-12-19)
// ---------------------------------------------------------------------------------------------

/// Both Persons over 65 (seniors), on Medicare, out-of-pocket 2,400 a year each; no buckets; a fixed Floor of 1,000;
/// the HSA (the primary Person's) holds 20,000 of stocks, so from 65 it pays the qualified costs each month by selling
/// stocks. Stocks fall 30% in December 2026 and stay there: every month is deeper in Drawdown than the 20% depth.
let private hsaCase (money: F.Fx -> unit) =
    seniors (floorOf 1000.0 >> noBuckets >> RMT.withHealthcare 0.0 2400.0) (stocksAt [ 0, -0.30 ]) (fun fx ->
        F.put fx F.acctHsa Stocks 20000.0
        money fx)

let private hsaPaid (c: LifeCase) (r: Life.MonthRecord) =
    r.outcome.funded.funded.withdrawnByAccount[F.idx c.fx F.acctHsa] |> float

[<Fact>]
let ``REQ-MC-11.1 from 65, in a month deeper in Drawdown than the configured depth, stocks the HSA sells to pay qualified medical costs are not a Forced Equity Sale`` () =
    let check = Check()
    // Household cash 300,000 pays everything the HSA does not: the only equity sold in any month is the HSA's.
    let c = hsaCase (fun fx -> F.putCash fx 300000.0)
    let t = traceWith (cut c (m 2027 6)) c (pairOf 300000.0 0.0)
    for r in t.months do
        check.True($"the HSA pays medical costs in {Month.toString r.month}", hsaPaid c r > 0.0)
        check.True($"no Forced Equity Sale in {Month.toString r.month}", r.forcedEquitySale.IsNone)
    check.Int(0, t.outcome.forcedEquitySales.Length)

[<Fact>]
let ``REQ-MC-11.1 in a month deeper in Drawdown than the configured depth in which the HSA also sells stocks, the Forced Equity Sale's amount is the stocks the bucket rule spent, net of equity bought, without the HSA's`` () =
    let check = Check()
    // No household cash, cash or bonds outside the HSA: the Roth IRA's stocks (100,000, all basis) fund what the HSA
    // does not, the bucket rule spending stocks; the Roth IRA sells nothing else. Each month's sale is the Roth IRA's
    // withdrawal, the HSA's stocks not in it.
    let c = hsaCase (rothOnly 100000.0)
    let t = traceWith (cut c (m 2027 3)) c (pairOf 100000.0 0.0)
    for r in t.months do
        let roth = float r.outcome.funded.funded.withdrawnByAccount[F.idx c.fx F.acctRothIra]
        check.True($"the HSA pays medical costs in {Month.toString r.month}", hsaPaid c r > 0.0)
        check.True($"the Roth IRA's stocks fund the rest in {Month.toString r.month}", roth >= 1000.0)
        check.True($"a Forced Equity Sale in {Month.toString r.month}", r.forcedEquitySale.IsSome)
        check.Near(roth, r.forcedEquitySale |> Option.map (fun s -> float s.amount) |> Option.defaultValue 0.0)

[<Fact>]
let ``REQ-MC-11.1 REQ-MC-10.4 in a month deeper in Drawdown than the configured depth, stocks the bucket rule spends because household cash, cash and bonds outside the HSA are exhausted are a Forced Equity Sale of that month and net amount`` () =
    let check = Check()
    // Before 59½, no buckets; household cash 1,500, brokerage bonds 1,000 (no gain), Roth IRA stocks 100,000 (all
    // basis); a Floor of 1,000; Drawdown 30% throughout. January: cash 1,000. February: cash 500, bonds 500. March: bonds
    // 500, then stocks 500, the cash and bond buckets exhausted. April: stocks 1,000. Sales in March (500) and April
    // (1,000) only.
    let c =
        lifeOf (floorOf 1000.0 >> noBuckets) (stocksAt [ 0, -0.30 ]) (fun fx ->
            F.putCash fx 1500.0
            F.put fx F.acctBrokerage Bonds 1000.0
            rothOnly 100000.0 fx)
    let t = traceWith (cut c (m 2027 4)) c (pairOf 102500.0 0.0)
    let sales = t.outcome.forcedEquitySales |> List.map (fun s -> s.month, float s.amount)
    check.True("sales in March and April 2027 only", (sales |> List.map fst = [ m 2027 3; m 2027 4 ]))
    check.Near(500.0, sales |> List.tryFind (fun (month, _) -> month = m 2027 3) |> Option.map snd |> Option.defaultValue 0.0)
    check.Near(1000.0, sales |> List.tryFind (fun (month, _) -> month = m 2027 4) |> Option.map snd |> Option.defaultValue 0.0)

[<Fact>]
let ``REQ-MC-11.1 stocks the bucket rule spends because the cash and bond buckets are exhausted, in a month deeper in Drawdown than the configured depth, are a Forced Equity Sale even when the Life's countable wealth is a hundred times the year's need`` () =
    let check = Check()
    // Roth IRA stocks 3,000,000 (all basis), nothing else; no buckets; a Floor of 1,000; Drawdown 30% throughout. The
    // year's need (the arrangement's: Net Need × (1 + withdrawal tax rate)) is about 13,800; the Life holds over a
    // hundred times it, and every month's 1,000 of stocks is a Forced Equity Sale.
    let c = lifeOf (floorOf 1000.0 >> noBuckets) (stocksAt [ 0, -0.30 ]) (rothOnly 3000000.0)
    let t = traceWith (cut c (m 2027 3)) c (pairOf 3000000.0 0.0)
    let yearNeed = float t.months.Head.arrangement.Value.targets.yearNeed
    let _, countable = portfolioOf c (fst (started c (pairOf 3000000.0 0.0)))
    check.True($"countable wealth {countable} is at least a hundred times the year's need {yearNeed}", yearNeed > 0.0 && countable >= 100.0 * yearNeed)
    let sales = t.outcome.forcedEquitySales |> List.map (fun s -> s.month, float s.amount)
    check.True("a sale in each of January to March 2027", (sales |> List.map fst = [ m 2027 1; m 2027 2; m 2027 3 ]))
    for _, amount in sales do
        check.Near(1000.0, amount)

[<Fact>]
let ``REQ-MC-11.1 a Life whose only equity sales in months deeper in Drawdown than the configured depth are the HSA's, not bankrupt and with Funded Ratio never below K, is Stress-free`` () =
    let check = Check()
    // hsaCase with household cash 300,000, lived to the Horizon (January 2031): the HSA sells stocks for medical costs in
    // a deep Drawdown every month while it holds any.
    let c = hsaCase (fun fx -> F.putCash fx 300000.0)
    let t = trace c (pairOf 300000.0 0.0)
    check.True("the HSA sells stocks in months deeper than the depth", (t.months |> List.filter (fun r -> hsaPaid c r > 0.0) |> List.length) > 12)
    check.True("not bankrupt", t.outcome.bankruptcy.IsNone)
    check.True($"never below K = 1 (lowest {t.outcome.lowestFundedRatio})", t.outcome.lowestFundedRatio >= 1.0)
    check.True("Stress-free", t.outcome.stressFree)

// ---------------------------------------------------------------------------------------------
// REQ-MC-9.14 and §1 Forced Equity Sale: the planned move (excess or RMD top-up sold, tax withheld, rest reinvested)
// ---------------------------------------------------------------------------------------------
// Named before Src was read (names/f3-names.md). Both Persons 65 or older (seniors, 2027; rmdCase, 2038, both 75 and
// so taking RMDs), no buckets, stocks falling 30% in December 2026 and staying there: every month is deeper in Drawdown
// than the 20% depth. From 65 the plan fills the bracket, so each month's planned part runs beyond its outflows; that
// excess is sold from the IRA's stocks and reinvested (REQ-MC-9.5).

let private plannedMoveCase (money: F.Fx -> unit) =
    seniors (floorOf 1000.0 >> noBuckets) (stocksAt [ 0, -0.30 ]) (fun fx ->
        F.put fx F.acctRolloverIra Stocks 1000000.0
        money fx)

let private rmdMoveCase () =
    rmdCase (floorOf 2000.0 >> noBuckets) (stocksAt [ 0, -0.30 ]) (fun fx ->
        rmdMoney fx
        F.putCash fx 500000.0)

let private saleIn (t: Life.Traced) (month: Month.Month) =
    t.outcome.forcedEquitySales |> List.tryFind (fun s -> s.month = month) |> Option.map (fun s -> float s.amount)

[<Fact>]
let ``REQ-MC-9.14 every month's excess and December's RMD top-up in one plan year are withheld from at the same share, the plan's withholding share`` () =
    // rmdMoveCase on a zero Future, lived through 2038: January's plan sets the share; each month's withheld tax is that
    // share of its excess (withheld plus what is reinvested), and December's top-up has the same share withheld.
    let check = Check()
    let c = rmdCase (floorOf 2000.0 >> noBuckets) (zeroFuture ()) (fun fx -> rmdMoney fx; F.putCash fx 500000.0)
    let t = traceWith (cut c (m 2038 12)) c (pairOf 1200000.0 0.0)
    let share = (t.months.Head.plan |> Option.get).withholdingShare
    check.True($"the plan's share is above 0 and below 1 ({share})", share > 0.0 && share < 1.0)
    for r in t.months do
        let f = r.outcome.funded.funded
        let excess = float (f.withheld + f.reinvested)
        check.True($"an excess in {Month.toString r.month}", excess > 0.0)
        check.Within(0.01, share * excess, float f.withheld)
    let top = (List.last t.months).outcome.december.Value.rmdTopUp
    check.True("December tops up an RMD", float top.total > 0.0)
    check.Within(0.01, share * float top.total, float top.withheld)

[<Fact>]
let ``REQ-MC-9.14 REQ-MC-11.1 in a month deeper in Drawdown than the configured depth whose outflows household cash meets, a planned part's excess sold from stocks, its withheld tax and its reinvestment in brokerage stocks are not a Forced Equity Sale`` () =
    // plannedMoveCase with household cash 300,000, which meets every month's outflows: the whole planned part is excess,
    // sold from the IRA's stocks; nothing else is sold. No month is a Forced Equity Sale.
    let check = Check()
    let c = plannedMoveCase (fun fx -> F.putCash fx 300000.0)
    let t = traceWith (cut c (m 2027 6)) c (pairOf 1300000.0 0.0)
    for r in t.months do
        let f = r.outcome.funded.funded
        check.True($"household cash meets the outflows in {Month.toString r.month}", float f.householdCashUsed >= float r.outcome.funded.outflows.total - 0.01)
        // The IRA holds only stocks: what it pays is stocks sold.
        check.True($"the planned part is taken from the IRA and reinvested in {Month.toString r.month}", float f.plannedWithdrawalTaken > 1000.0 && float f.reinvested > 0.0)
        check.True($"no Forced Equity Sale in {Month.toString r.month}", r.forcedEquitySale.IsNone)
    check.Int(0, t.outcome.forcedEquitySales.Length)

[<Fact>]
let ``REQ-MC-9.14 REQ-MC-11.1 in a month deeper in Drawdown than the configured depth with the cash and bond buckets exhausted, the planned move's reinvestment in brokerage stocks does not net against the stocks the bucket rule spends: the Forced Equity Sale's amount is the bucket rule's stocks alone`` () =
    // plannedMoveCase with no household cash, cash or bonds: each month's planned part first funds what household cash
    // (only the tax withheld in earlier months) leaves of the outflows, the bucket rule spending the IRA's stocks, and
    // the rest is the planned move. The Forced Equity Sale is the outflows less household cash used (all of them in
    // January, when household cash is empty): neither the planned move's sale nor its reinvestment moves it.
    let check = Check()
    let c = plannedMoveCase ignore
    let t = traceWith (cut c (m 2027 3)) c (pairOf 1000000.0 0.0)
    let january = t.months.Head.outcome.funded
    check.True("in January the bucket rule spends stocks for all the outflows", float january.funded.householdCashUsed = 0.0 && float january.outflows.total > 1000.0)
    for r in t.months do
        let f = r.outcome.funded.funded
        let bucketStocks = float r.outcome.funded.outflows.total - float f.householdCashUsed
        check.True($"a planned move is reinvested in {Month.toString r.month}", float f.reinvested > 0.0)
        check.Within(0.01, bucketStocks, saleIn t r.month |> Option.defaultValue 0.0)

[<Fact>]
let ``REQ-MC-9.14 REQ-MC-11.1 in a December deeper in Drawdown than the configured depth, an RMD top-up sold from stocks, its withheld tax and its reinvestment in the brokerage are not a Forced Equity Sale`` () =
    // rmdMoveCase through December 2038: household cash 500,000 meets every outflow and December tops up the spouse's
    // RMD, sold from the spouse's IRA's stocks. December is not a Forced Equity Sale.
    let check = Check()
    let c = rmdMoveCase ()
    let t = traceWith (cut c (m 2038 12)) c (pairOf 1200000.0 0.0)
    let december = List.last t.months
    let top = december.outcome.december.Value.rmdTopUp
    // The IRAs hold only stocks: the top-up is stocks sold.
    check.True("December tops up an RMD", float top.total > 0.0)
    check.True("no Forced Equity Sale in December 2038", december.forcedEquitySale.IsNone)
    check.Int(0, t.outcome.forcedEquitySales.Length)

[<Fact>]
let ``REQ-MC-9.14 REQ-MC-11.1 in a December deeper in Drawdown than the configured depth with the cash and bond buckets exhausted, stocks sold to fund the true-up beyond the tax withheld and paid are a Forced Equity Sale of that amount`` () =
    // Both 65 or older (seniors), no buckets, IRA stocks 1,000,000; household cash 400,000 that earns 100% in February
    // 2027, which January's plan did not foresee; a Floor of 54,900 (outflows about 60,900 a month with Medicare and
    // the instalment). Household cash, with the tax withheld from each month's excess, meets every month's outflows to
    // December (about 800,000 − 13 × 60,900 ≈ 8,300 left before any withholding, more with it), then December's
    // true-up (the tax on about 339,000 of unforeseen interest, about 56,400) takes what household cash has left and
    // sells the brokerage's stocks (the reinvested excess) for the rest. December's Forced Equity Sale is
    // that rest, the true-up less household cash used for it; no earlier month has one.
    let check = Check()
    let future =
        let f = stocksAt [ 0, -0.30 ]
        { f with cash = Array.init f.months (fun i -> if i = at 2027 2 then 1.0 else 0.0) }
    let c =
        seniors (floorOf 54900.0 >> noBuckets) future (fun fx ->
            F.put fx F.acctRolloverIra Stocks 1000000.0
            F.putCash fx 400000.0)
    let t = traceWith (cut c (m 2027 12)) c (pairOf 1400000.0 0.0)
    let december = t.months |> List.find (fun r -> r.month = m 2027 12)
    let settlement = december.outcome.settlement.Value
    let settled = settlement.funded.Value
    let beyondCash = float settlement.trueUp - float settled.householdCashUsed
    for r in t.months do
        check.True($"household cash meets the outflows of {Month.toString r.month}", float r.outcome.funded.funded.householdCashUsed >= float r.outcome.funded.outflows.total - 0.01)
    check.True($"the true-up ({settlement.trueUp}) is beyond household cash ({settled.householdCashUsed})", beyondCash > 1000.0)
    check.True("December's sale alone is recorded", (t.outcome.forcedEquitySales |> List.map _.month = [ m 2027 12 ]))
    check.Within(0.01, beyondCash, saleIn t (m 2027 12) |> Option.defaultValue 0.0)

[<Fact>]
let ``REQ-MC-9.14 REQ-MC-11.1 a Life whose only equity sales in months deeper in Drawdown than the configured depth are planned moves (excess or RMD top-up, withheld tax, reinvestment), not bankrupt and with Funded Ratio never below K, is Stress-free`` () =
    // rmdMoveCase lived to the Horizon (its last month January 2040): every month sells the planned part's excess from stocks, December
    // 2038 also the RMD top-up; household cash meets every outflow.
    let check = Check()
    let c = rmdMoveCase ()
    let t = trace c (pairOf 1200000.0 0.0)
    for r in t.months do
        let f = r.outcome.funded.funded
        check.True($"household cash meets the outflows of {Month.toString r.month}", float f.householdCashUsed >= float r.outcome.funded.outflows.total - 0.01)
        // The IRAs hold only stocks: what they pay is stocks sold.
        check.True($"a planned excess is taken and reinvested in {Month.toString r.month}", float f.plannedWithdrawalTaken > 0.0 && float f.reinvested > 0.0)
    let december = t.months |> List.find (fun r -> r.month = m 2038 12)
    check.True("December 2038 tops up an RMD", float december.outcome.december.Value.rmdTopUp.total > 0.0)
    check.True("not bankrupt", t.outcome.bankruptcy.IsNone)
    check.True($"never below K = 1 (lowest {t.outcome.lowestFundedRatio})", t.outcome.lowestFundedRatio >= 1.0)
    check.True("Stress-free", t.outcome.stressFree)

[<Fact>]
let ``REQ-MC-11.1 REQ-MC-9.11 without the rollover, a Retirement Date in or after the year the primary Person turns 55, with a plan permitting partial withdrawals, counts the designated Roth employer plan's whole balance in available funds`` () =
    // The primary Person born 15 January 1970 (55 in 2025; 57 at the first candidate, January 2027), the plan
    // permitting partial withdrawals, the policy not rolling: at January 2027 the rule of 55 reaches the 401k and the
    // designated Roth 401k, so both count whole; the Roth IRAs count their basis; the Rollover IRA is locked.
    let check = Check()
    let fx, output, stateAt = projectionCase (lifeHousehold () |> F.withoutRollover)
    let s = stateAt (m 2027 1)
    check.True("the Roth 401k holds more than its basis", balanceOf fx s F.acctRoth401k > rothBasisPart fx s F.acctRoth401k + 1.0)
    let byHand =
        float (LS.householdCash s)
        + balanceOf fx s F.acctBrokerage
        + balanceOf fx s F.acct401k
        + balanceOf fx s F.acctRoth401k
        + rothBasisPart fx s F.acctRothIra
        + rothBasisPart fx s F.acctSpouseRothIra
    check.Near(byHand, float output.record.availableFunds[0])

[<Fact>]
let ``REQ-MC-11.1 REQ-MC-9.11 without the rollover, a Retirement Date before the year the primary Person turns 55 counts none of the designated Roth employer plan in available funds while its owner is under 59½`` () =
    // The primary Person born 10 March 1975 (55 in 2030; 51 at the first candidate, January 2027), the plan permitting
    // partial withdrawals, the policy not rolling: no candidate to June 2029 is in the year of 55, so neither the 401k
    // nor the designated Roth 401k counts, not even the Roth 401k's basis; the Roth IRAs count their basis.
    let check = Check()
    let fx, output, stateAt = projectionCase (F.setup (LocalDate(1975, 3, 10)) |> horizon 60 (m 2029 6) |> F.withoutRollover)
    for k in [ 0; 29 ] do
        let month = m 2027 1 |> Month.addMonths k
        let s = stateAt month
        check.True($"the Roth 401k holds money at {Month.toString month}", balanceOf fx s F.acctRoth401k > 0.0)
        let byHand =
            float (LS.householdCash s)
            + balanceOf fx s F.acctBrokerage
            + rothBasisPart fx s F.acctRothIra
            + rothBasisPart fx s F.acctSpouseRothIra
        check.Near(byHand, float output.record.availableFunds[k])

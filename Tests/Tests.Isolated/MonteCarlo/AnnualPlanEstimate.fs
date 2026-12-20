module Tests.Isolated.MonteCarlo.AnnualPlanEstimate

// The annual plan's method (REQ-MC-9.2 *Method*, *The estimate*, *How the estimate computes these*; REQ-MC-3.22):
// the estimate, the default, which plans the year on its totals; and which method a Life follows. Everything else in
// REQ-MC-9.2 is held under the projection by AnnualPlan.fs and applies under both. Named from the spec alone
// (names/f2-names.md).
//
// The harness is AnnualPlan.fs's (the `plain` quiet exemplar of RetirementMonth.fs, every holding emptied and the
// test's own money put in, cost basis equal to value and shares long-term unless the test says otherwise; the Life's
// Future zero), with the policy's method set to `estimate`. Hand computations and the 2027 rules are AnnualPlan.fs's
// (federal2027, ordinaryTax2027, premiums1965, credit, fixedPoint, cap2027). Every expected figure is worked by hand
// beside its test from the spec and MonteCarloRules.md, never from the code under test.
//
// The estimate refills the buckets only when the expected path's stock index is at its Equity Peak in December; on the
// flat path it is (the index never falls). Tests not about the refill whose holdings would make it sell from the
// brokerage use `noRefill`, the flat path with stocks falling 0.1% a month: the estimate reads the path's stock return
// for nothing else (it earns income on the balances at the plan's start).

open System
open Xunit
open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Tests.Isolated.MonteCarlo.WorkingLife
open Tests.Isolated.MonteCarlo.AnnualPlan

module LS = Business.FinancialServices.MonteCarlo.LifeState
module RM = Business.FinancialServices.MonteCarlo.RetirementMonth
module TS = Business.FinancialServices.MonteCarlo.TaxSettlement
module PV = Business.FinancialServices.MonteCarlo.PlanValues
module AP = Business.FinancialServices.MonteCarlo.AnnualPlan
module DP = Business.FinancialServices.MonteCarlo.DeterministicPath
module MS = Business.FinancialServices.MonteCarlo.MonthSequence
module F = Tests.Isolated.MonteCarlo.Funding
module RMT = Tests.Isolated.MonteCarlo.RetirementMonth
module RS = Tests.Isolated.MonteCarlo.Rescale
module RL = Tests.Isolated.MonteCarlo.RetirementLife

// ----- Harness -----

let private method (planMethod: PlanMethod) (c: Configuration) = { c with policy = { c.policy with planMethod = planMethod } }

/// The household planning by the estimate.
let private estimating (setup: F.Setup) = setup |> RMT.configure (method Estimate)

/// The flat path with stocks falling 0.1% a month: December is below the Equity Peak, so the estimate makes no refill.
let private noRefill: DP.DeterministicPath = { flat with stock = -0.001 }

let private floorOf (monthly: float) = RMT.configure (RMT.withFloor [ RMT.fixedLine "Example living" monthly ])

let private income (p: AP.Plan) = p.projectedIncome

/// Sets the brokerage's stocks' cost basis and the fraction of their shares that are long-term.
let private brokerageStocks (fx: F.Fx) (value: float) (basis: float) (longTerm: float) =
    F.put fx brokerage Stocks value
    RMT.setBasis fx brokerage Stocks basis
    LS.setLongTermFraction (RMT.slotOf fx brokerage Stocks) longTerm fx.s

/// A case retired in January 2027 whose Retirement Life counts the spouse's income (its sensitivity, REQ-MC-12.12).
let private caseCountingSpouseIncome (setup: F.Setup) (money: F.Fx -> unit) : Case =
    let future = RMT.zeroFuture ()
    let fx = RMT.buildOn setup future
    LS.setHouseholdCash 0.0<usd> fx.s
    money fx
    LS.recordDecember31Balances fx.s
    { fx = fx
      future = future
      r = RMT.retire fx future (m 2027 1) true
      t = RMT.taxStart fx (m 2027 1) }

/// The invented Assumption Set's monthly expected cash return (REQ-MC-5.3): inflation 2.5% and real spread 1%.
let private setCash = Math.Pow(1.025, 1.0 / 12.0) - 1.0 + Math.Pow(1.01, 1.0 / 12.0) - 1.0

// =============================================================================
// REQ-MC-9.2 *Method* — the method a Life follows
// =============================================================================

// A Retirement Life (Rescale.fs's harness, not rescaled) retiring January 2027, 100,000 of brokerage stocks its money,
// nothing to fund, on the zero Future, lived to January 2028: plans in January 2027 and January 2028, each from the same
// 100,000 (the Future pays nothing and nothing is sold). The plan's path: stocks +1% and a 0.2% yield a month. The two
// methods' plans differ there: the estimate earns 100,000 × 0.002 for each of February to December, 2,200; the
// projection grows the holding month by month (projectedYields, by hand), about 2,300.
let private lifePlans (planMethod: PlanMethod) =
    let c = RS.lifeCase (RS.lifeHousehold () |> RMT.configure (method planMethod)) (RMT.zeroFuture ()) (m 2027 1) (fun fx -> F.put fx brokerage Stocks 100000.0)
    let path = { flat with stock = 0.01; stockYield = 0.002 }
    let traced = RS.traceWith { RS.inputsOf c (Some(m 2028 1)) with path = path } c Unrescaled
    traced.months |> List.choose (fun r -> r.plan |> Option.map (fun p -> r.month, float p.projectedIncome.qualifiedDividends))

[<Fact>]
let ``REQ-MC-9.2 a Retirement Life configured with the projection method follows the projection's plan each year, not the estimate's, in a year where the two differ`` () =
    let check = Check()
    let projected, _ = projectedYields { flat with stock = 0.01; stockYield = 0.002 } 100000.0 0.0 0.0
    check.True($"the projection's dividends differ from the estimate's 2,200 (by hand {projected})", abs (projected - 2200.0) > 50.0)
    let plans = lifePlans Projection
    check.True($"plans in January 2027 and January 2028; got %A{plans |> List.map fst}", (plans |> List.map fst = [ m 2027 1; m 2028 1 ]))
    for _, dividends in plans do
        check.Near(projected, dividends)

[<Fact>]
let ``REQ-MC-9.2 a Retirement Life configured with no plan method follows the estimate's plan each year, not the projection's, in a year where the two differ`` () =
    // The method is the one the exemplar configuration gives when read without policy.annualPlanMethod.
    let check = Check()
    let plans = lifePlans (RL.unconfiguredPlanMethod ())
    check.True($"plans in January 2027 and January 2028; got %A{plans |> List.map fst}", (plans |> List.map fst = [ m 2027 1; m 2028 1 ]))
    for _, dividends in plans do
        check.Near(2200.0, dividends)

// =============================================================================
// REQ-MC-9.2 *The estimate* — the expected values
// =============================================================================

[<Fact>]
let ``REQ-MC-9.2 two Futures with the same state at the plan's start but different past and drawn returns make the same plan under the estimate, value for value`` () =
    // Between 59½ and 65; Floor 2,000 a month; IRA 200,000 and brokerage stocks 50,000 at plan start, on the invented
    // set's path. Future A is zero; Future B's December 2026 and January 2027 return stocks −10%, bonds +2%, cash 1%,
    // and its later months stocks +5%, bonds −3%. The plans' values are equal.
    let check = Check()
    let setup = persons middle F.exemplarSpouseBorn |> estimating |> floorOf 2000.0
    let money (fx: F.Fx) =
        F.put fx ira Stocks 200000.0
        F.put fx brokerage Stocks 50000.0
    let path = pathOf (inventedSet ())
    let a = caseAt setup (m 2027 1) money
    let futureB = RMT.zeroFuture ()
    for i in 0 .. futureB.months - 1 do
        futureB.stockTotal[i] <- if i <= 1 then -0.10 else 0.05
        futureB.bondTotal[i] <- if i <= 1 then 0.02 else -0.03
        futureB.cash[i] <- if i <= 1 then 0.01 else 0.0
    let b = caseOn setup futureB (m 2027 1) money
    let pa = planAt a path (m 2027 1) a.t
    let pb = planAt b path (m 2027 1) b.t
    check.True("the plan withdraws", w pa > 20000.0)
    check.Near(float pa.plannedWithdrawal, float pb.plannedWithdrawal)
    check.Near(float pa.taxEstimate, float pb.taxEstimate)
    check.Near(float pa.expectedCredit, float pb.expectedCredit)
    check.Near(float pa.expectedRequiredOutflows, float pb.expectedRequiredOutflows)
    check.Near(float (income pa).qualifiedDividends, float (income pb).qualifiedDividends)
    check.Near(float (income pa).interest, float (income pb).interest)

[<Fact>]
let ``REQ-MC-9.2 in a historical replay the estimate is made at the Assumption Set's expected values, not the replayed returns, inflation or cash return`` () =
    // The replay's months: stocks +3%, inflation 1%, cash 2%, yields 0.5% a month. Household cash 100,000, brokerage
    // stocks 100,000 and a price-indexed Floor Line of 500 at plan start. By the set: dividends 11 × 100,000 × 0.2%
    // = 2,200; interest 11 × 100,000 × the set's cash return; the Floor at the price level the Life reached by the
    // plan's start (the replay's December and January, 1.01²), then grown by the set's i = 1.025^(1/12) − 1 a month:
    // 500 × 1.01² × (1 + i)^k in month k (the outflows; no tax: AGI under 25,500).
    let check = Check()
    let path = pathOf (inventedSet ())
    let i = Math.Pow(1.025, 1.0 / 12.0) - 1.0
    let replay =
        let f = RMT.zeroFuture ()
        { f with
            stockTotal = Array.create f.months 0.03
            cash = Array.create f.months 0.02
            inflation = Array.create f.months 0.01
            stockYield = 0.005
            bondYield = 0.005 }
    let setup = persons under59 F.exemplarSpouseBorn |> estimating |> RMT.configure (RMT.withFloor [ RMT.pricedLine "Example living" 500.0 ])
    let c =
        caseOn setup replay (m 2027 1) (fun fx ->
            F.putCash fx 100000.0
            F.put fx brokerage Stocks 100000.0)
    let p = planAt c path (m 2027 1) c.t
    check.Near(2200.0, float (income p).qualifiedDividends)
    check.Near(11.0 * 100000.0 * setCash, float (income p).interest)
    check.Near(0.0, float p.taxEstimate)
    check.Near([ 0..11 ] |> List.sumBy (fun k -> 500.0 * 1.01 * 1.01 * Math.Pow(1.0 + i, float k)), float p.expectedRequiredOutflows)

// =============================================================================
// REQ-MC-9.2 *The estimate* — outflows
// =============================================================================

[<Fact>]
let ``REQ-MC-9.2 the estimate's expected required outflows hold the Floor Lines, Loan payments and Lump Sums due in each of the plan's months, each grown at the expected inflation as the month rules grow it`` () =
    // Under 59½, retired January 2027, on the invented set's path (inflation i = 1.025^(1/12) − 1 a month). A
    // price-indexed Floor Line of 1,000 today: January (the plan's first month, already grown) charges 1,000 and month k
    // after it 1,000 × (1 + i)^k. A Loan paying 1,000 a month at 0% (fixed nominal): 12,000. A Lump Sum of 5,000 today
    // from the Portfolio in September: 5,000 × (1 + i)^8. Brokerage stocks 300,000 (no gain): its dividends, 6,600, owe
    // no tax, so the tax estimate is 0.
    let check = Check()
    let path = pathOf (inventedSet ())
    let i = Math.Pow(1.025, 1.0 / 12.0) - 1.0
    let loan =
        { name = "Example car loan"
          balance = usd 100000.0
          annualRate = 0.0
          monthlyPayment = usd 1000.0
          nextPaymentMonth = m 2027 1
          financesRental = None
          ledgerLiability = None }
    let setup =
        persons under59 F.exemplarSpouseBorn
        |> estimating
        |> RMT.configure (
            RMT.withFloor [ RMT.pricedLine "Example living" 1000.0 ]
            >> RMT.withLumpSums [ RMT.lumpSum 5000.0 (m 2027 9) Portfolio ]
            >> fun c -> { c with loans = [ loan ] }
        )
    let c = caseAt setup (m 2027 1) (fun fx -> F.put fx brokerage Stocks 300000.0)
    let p = planAt c path (m 2027 1) c.t
    let floor = [ 0..11 ] |> List.sumBy (fun k -> 1000.0 * Math.Pow(1.0 + i, float k))
    check.Near(0.0, float p.taxEstimate)
    check.Within(0.01, floor + 12000.0 + 5000.0 * Math.Pow(1.0 + i, 8.0), float p.expectedRequiredOutflows)

[<Fact>]
let ``REQ-MC-9.2 the estimate's expected required outflows hold each covered Person's marketplace premium in full, not reduced by the expected credit`` () =
    // Between 59½ and 65, both on the marketplace at the age-21 benchmark 420 (the year's premiums ΣP, premiums1965);
    // Floor 2,000 a month; the IRA 300,000 alone. The outflows are 24,000 + ΣP + the tax estimate, the premiums not
    // reduced by the credit, and the planned withdrawal funds them: W = 24,000 + ΣP + tax(W) (W the only income), by
    // hand. The plan still expects a credit.
    let check = Check()
    let premiums = premiums1965 420.0 [ 1..12 ] |> List.sum
    let c = caseAt (persons middle F.exemplarSpouseBorn |> estimating |> RMT.configure (benchmark 420.0) |> floorOf 2000.0) (m 2027 1) (fun fx -> F.put fx ira Stocks 300000.0)
    let p = planOf c
    let expected = fixedPoint (fun x -> 24000.0 + premiums + ordinaryTax2027 0 x) 40000.0
    check.True($"the plan expects a credit ({float p.expectedCredit})", p.expectedCredit > 1000.0<usd>)
    check.Within(1.0, expected, float p.expectedRequiredOutflows)
    check.Within(1.0, expected, w p)

[<Fact>]
let ``REQ-MC-9.2 from 65 the estimate's expected required outflows hold the Medicare premiums and out-of-pocket costs in full, a funded HSA taking nothing off them`` () =
    // Both 65 or older all 2027, on Medicare; out-of-pocket 2,400 a year each; Floor 1,000 a month; IRA 1,000,000. The
    // HSA holds 50,000 in one case and nothing in the other. The month rules' Medicare premiums and out-of-pocket costs
    // H (read month by month, nothing planned); the planned withdrawal is the bracket fill, 170,650 / 1.12 (AnnualPlan.fs),
    // its tax ordinaryTax2027 for two spouses 65 or older. The outflows: 12,000 + H + that tax, in both cases.
    let check = Check()
    let setup = retirees () |> estimating |> RMT.configure (RMT.withHealthcare 0.0 2400.0) |> floorOf 1000.0
    let caseWith (hsa: float) =
        caseAt setup (m 2027 1) (fun fx ->
            F.put fx ira Stocks 1000000.0
            if hsa > 0.0 then F.put fx hsaAccount Cash hsa)
    let funded = caseWith 50000.0
    let empty = caseWith 0.0
    let healthcare =
        monthsOf 2027
        |> List.sumBy (fun month ->
            let o = RMT.outflowsIn funded.r month PV.nothingPlanned funded.t
            float (o.medicarePremiums + o.outOfPocket))
    let fill = 170650.0 / 1.12
    let expected = 12000.0 + healthcare + ordinaryTax2027 2 fill
    check.True($"Medicare and out-of-pocket costs are charged ({healthcare})", healthcare > 4800.0)
    check.Within(1.0, fill, w (planOf funded))
    check.Within(1.0, expected, float (planOf funded).expectedRequiredOutflows)
    check.Within(1.0, expected, float (planOf empty).expectedRequiredOutflows)

[<Fact>]
let ``REQ-MC-9.2 a true-up owed and carried into January is in that January estimate's expected required outflows at its full amount`` () =
    // January 2028's plan, Floor 1,000 a month between 59½ and 65: outflows 12,000 with nothing carried, 17,000 with
    // 5,000 carried into January (no tax either way: AGI under 25,500).
    let check = Check()
    let c = caseAt (persons middle F.exemplarSpouseBorn |> estimating |> floorOf 1000.0) (m 2027 5) (fun fx -> F.put fx ira Stocks 100000.0)
    let t = januaryState c 2028 0
    check.Within(1.0, 12000.0, float (planAt c flat (m 2028 1) t).expectedRequiredOutflows)
    check.Within(1.0, 17000.0, float (planAt c flat (m 2028 1) { t with carriedToJanuary = usd 5000.0 }).expectedRequiredOutflows)

[<Fact>]
let ``REQ-MC-9.2 a refund carried from December reduces that January estimate's need by its full amount`` () =
    // As above, 5,000 refunded into January instead: the need, and so the planned withdrawal, 12,000 − 5,000 = 7,000;
    // the outflows are still 12,000.
    let check = Check()
    let c = caseAt (persons middle F.exemplarSpouseBorn |> estimating |> floorOf 1000.0) (m 2027 5) (fun fx -> F.put fx ira Stocks 100000.0)
    let t = januaryState c 2028 0
    let refunded = planAt c flat (m 2028 1) { t with carriedToJanuary = usd -5000.0 }
    check.Within(1.0, 12000.0, w (planAt c flat (m 2028 1) t))
    check.Within(1.0, 7000.0, w refunded)
    check.Within(1.0, 12000.0, float refunded.expectedRequiredOutflows)

// =============================================================================
// REQ-MC-9.2 *The estimate* — solving
// =============================================================================

[<Fact>]
let ``REQ-MC-9.2 between 59½ and 65, within the ACA room, the estimate's solved planned withdrawal is within $1 of the need: the outflows with full premiums and the tax estimate, less the year's income to household cash and household cash at the plan's start`` () =
    // Both on the marketplace at the benchmark 420 (ΣP); Floor 2,000 a month; rent 500 a month (no rental expense);
    // household cash 10,000; the IRA 300,000. Need = 24,000 + ΣP + tax − 6,000 − 10,000, the tax on W + 6,000 of rent:
    // W = 8,000 + ΣP + tax(W + 6,000), by hand; ACA income W + 6,000, well under the cap.
    let check = Check()
    let premiums = premiums1965 420.0 [ 1..12 ] |> List.sum
    let setup = persons middle F.exemplarSpouseBorn |> estimating |> RMT.configure (benchmark 420.0 >> withRent 500.0) |> floorOf 2000.0
    let c =
        caseAt setup (m 2027 1) (fun fx ->
            F.putCash fx 10000.0
            F.put fx ira Stocks 300000.0)
    let p = planOf c
    let expected = fixedPoint (fun x -> 8000.0 + premiums + ordinaryTax2027 0 (x + 6000.0)) 30000.0
    check.True("within the ACA room", expected + 6000.0 < cap2027)
    check.Within(1.0, expected, w p)

// Before and after 59½ in one year: the primary Person born 15 January 1968, 59½ on 15 July 2027, so January to July
// (7 months) draw the brokerage first and August to December (5) tax-deferred accounts. Floor 3,000 a month; the
// brokerage's stocks 200,000 with basis 100,000, every share short-term (a gain of half of what is sold, ordinary
// income); the IRA 300,000. The need N = 36,000 + tax; by months, 7/12 of it sold (gains 7N/24) and 5/12 met by the
// planned withdrawal; the year's ordinary income 5N/12 + 7N/24 = 17N/24 and N = 36,000 + tax(17N/24), by hand.
let private twoBandCase () =
    let setup = persons reaches59HalfInJuly F.exemplarSpouseBorn |> estimating |> floorOf 3000.0
    caseAt setup (m 2027 1) (fun fx ->
        F.put fx ira Stocks 300000.0
        brokerageStocks fx 200000.0 100000.0 0.0)

let private twoBandNeed = fixedPoint (fun n -> 36000.0 + ordinaryTax2027 0 (17.0 * n / 24.0)) 36000.0

[<Fact>]
let ``REQ-MC-9.2 the estimate's solved tax estimate is within $1 of the tax on the year's estimated income, the planned withdrawal and the sales' gains included`` () =
    let check = Check()
    let c = twoBandCase ()
    let p = planAt c noRefill (m 2027 1) c.t
    check.True("the year has both a planned withdrawal and sales' gains", w p > 10000.0 && (income p).shortTermGains > 5000.0<usd>)
    check.Within(1.0, ordinaryTax2027 0 (17.0 * twoBandNeed / 24.0), float p.taxEstimate)

[<Fact>]
let ``REQ-MC-9.2 the estimate's solved expected credit is within $1 of the credit on the year's estimated ACA income, figured on the benchmark premiums of the plan's months on the expected path`` () =
    // Between 59½ and 65, both on the marketplace at the benchmark 420; Floor 3,000; the IRA 300,000 alone. ACA income is
    // the planned withdrawal W = 36,000 + ΣP + tax(W), by hand; the credit at it on the twelve months' benchmark
    // premiums (premiums1965, the flat path's).
    let check = Check()
    let premiums = premiums1965 420.0 [ 1..12 ]
    let c = caseAt (persons middle F.exemplarSpouseBorn |> estimating |> RMT.configure (benchmark 420.0) |> floorOf 3000.0) (m 2027 1) (fun fx -> F.put fx ira Stocks 300000.0)
    let p = planOf c
    let x = fixedPoint (fun x -> 36000.0 + List.sum premiums + ordinaryTax2027 0 x) 50000.0
    check.Within(1.0, x, float p.projectedTax.acaIncome)
    check.Within(1.0, credit premiums x povertyTwo, float p.expectedCredit)

[<Fact>]
let ``REQ-MC-9.2 under the estimate, a plan not converged after 100 iterations is unsettled and takes, among its last 20 iterations, the one with the smallest expected credit`` () =
    // The estimate's own step (AP.makeWith, the Life's solver), each pass's values replaced after it: pass k solves the
    // withdrawal 2k (never converging), the tax estimate 100 and the credit 1,000 + 10 × |k − 90|. Among passes 81 to
    // 100 the smallest credit is pass 90's. Between 59½ and 65, Floor 1,000, brokerage stocks 100,000 on a path paying a
    // 0.2% yield (stocks +1%): the plan chosen is the estimate's, its dividends 11 × 200 = 2,200 and its outflows the
    // Floor's 12,000 and the tax estimate's 100.
    let check = Check()
    let c =
        caseAt (persons middle F.exemplarSpouseBorn |> estimating |> floorOf 1000.0) (m 2027 1) (fun fx ->
            F.put fx ira Stocks 100000.0
            F.put fx brokerage Stocks 100000.0)
    let solver (step: AP.Plan -> Result<AP.Plan, MonteCarloError.MonteCarloError>) (initial: AP.Plan) =
        let mutable k = 0
        let replaced (plan: AP.Plan) =
            step plan
            |> Result.map (fun real ->
                k <- k + 1
                { real with
                    plannedWithdrawal = usd (2.0 * float k)
                    taxEstimate = usd 100.0
                    expectedCredit = usd (1000.0 + 10.0 * float (abs (k - 90))) })
        AP.planSolver replaced initial
    let path = { flat with stock = 0.01; stockYield = 0.002 }
    let solved = AP.makeWith solver (AP.scratchFor c.r c.fx.s) c.r path (m 2027 1) c.t c.fx.s |> orFail
    check.True("the plan is unsettled", not solved.settled)
    check.Int(90, solved.plan.iterations)
    check.Near(1000.0, float solved.plan.expectedCredit)
    check.Near(180.0, w solved.plan)
    check.Near(2200.0, float (income solved.plan).qualifiedDividends)
    check.Within(0.01, 12100.0, float solved.plan.expectedRequiredOutflows)

// =============================================================================
// REQ-MC-9.2 *How the estimate computes these* — the refill
// =============================================================================

// Under 59½; Floor 1,000 a month, so the next year's need is 12,000 and the targets cash 13,800 and bonds 55,200 (1.15
// × 12,000, 1 and 4 years). Household cash 20,000 (which fills the cash bucket and the year's need); the brokerage's
// stocks with basis half their value, long-term, nothing else. The refill sells 55,200 of stocks for bonds, realising
// 27,600 long-term. No other income: the year's tax is NC 3.49% on what the gains exceed 25,500 (federal 0).
let private refillCase (stocks: float) (basis: float) (bonds: float) (cash: float) (floor: float) =
    caseAt (persons under59 F.exemplarSpouseBorn |> estimating |> floorOf floor) (m 2027 1) (fun fx ->
        F.putCash fx cash
        brokerageStocks fx stocks basis 1.0
        if bonds > 0.0 then F.put fx brokerage Bonds bonds)

[<Fact>]
let ``REQ-MC-9.2 when the expected path's stock index is at its Equity Peak in December, the estimate sells for the bucket refill and counts the gains that sale realises in the year's income`` () =
    let check = Check()
    let c = refillCase 200000.0 100000.0 0.0 20000.0 1000.0
    let p = planAt c flat (m 2027 1) c.t
    check.Within(1.0, 27600.0, float (income p).longTermGains)
    check.Near(0.0, float (income p).shortTermGains)
    check.Within(1.0, 0.0349 * (27600.0 - 25500.0), float p.taxEstimate)

[<Fact>]
let ``REQ-MC-9.2 when the expected path's stock index is below its Equity Peak in December, the estimate makes no refill: no refill sale and no refill gains`` () =
    // The same case on the path whose stocks fall 0.1% a month: no gains and so no tax.
    let check = Check()
    let c = refillCase 200000.0 100000.0 0.0 20000.0 1000.0
    let p = planAt c noRefill (m 2027 1) c.t
    check.Near(0.0, float (income p).longTermGains)
    check.Near(0.0, float (income p).shortTermGains)
    check.Near(0.0, float p.taxEstimate)

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.7 in a marketplace year, the estimate's refill sale is limited to the room the ACA cap leaves after the year's other estimated income`` () =
    // The same case with 70,000 of interest already in the year (the exemplar spouse on the marketplace, so the cap
    // 85,560 applies): the refill's gains are limited to 15,560, the year's ACA income reaching the cap.
    let check = Check()
    let c = refillCase 200000.0 100000.0 0.0 20000.0 1000.0
    let t = c.t |> withIncome (fun i -> { i with interest = usd 70000.0 })
    let p = planAt c flat (m 2027 1) t
    check.Within(1.0, cap2027 - 70000.0, float (income p).longTermGains)
    check.Within(1.0, cap2027, float p.projectedTax.acaIncome)

[<Fact>]
let ``REQ-MC-9.2 the estimate's refill gains are those its own sale realises on the brokerage holdings it sells, not its sale times the brokerage's unrealised gain fraction`` () =
    // Floor 5,000: targets cash 69,000 and bonds 276,000. Household cash 80,000 fills the cash bucket and the year's need;
    // the brokerage holds bonds 100,000 (no gain) and stocks 100,000 with basis 50,000. The refill sells every stock,
    // 100,000, realising their own 50,000 (the brokerage's gain fraction, 50,000 / 200,000, would give 25,000).
    let check = Check()
    let c = refillCase 100000.0 50000.0 100000.0 80000.0 5000.0
    let p = planAt c flat (m 2027 1) c.t
    check.Within(1.0, 50000.0, float (income p).longTermGains)

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.7 in a marketplace year the ACA room the estimate's planned withdrawal is held to is figured on the year without the refill's gains, so a refill wanting more than the room left takes only that room and the withdrawal still meets the band's need`` () =
    // Renamed at step 9 (F2-1, f2-names.md). Between 59½ and 65, the exemplar spouse on the marketplace (cap 85,560);
    // Floor 4,000 a month; the IRA holds 600,000 of bonds and no stocks; the brokerage 300,000 of stocks with no basis.
    // The refill's targets, cash 55,200 and bonds 220,800: the bonds are held, so it would sell 55,200 of stocks for
    // cash, all gain, but only the room the year leaves is taken. The withdrawal is the band's need in full,
    // N = 48,000 + tax: the year's ACA income is the cap (N + the refill's gains), so the NC tax is 3.49% × (85,560 −
    // 25,500) and the gains are at 0% federally (taxable income 52,360, under 102,100): N = 48,000 + federal(N −
    // 33,200) + 2,096.094, by hand; the refill's gains 85,560 − N.
    let check = Check()
    let c =
        caseAt (persons middle F.exemplarSpouseBorn |> estimating |> floorOf 4000.0) (m 2027 1) (fun fx ->
            F.put fx ira Bonds 600000.0
            brokerageStocks fx 300000.0 0.0 1.0)
    let p = planOf c
    let need = fixedPoint (fun n -> 48000.0 + federal2027 (n - 33200.0) + 0.0349 * (cap2027 - 25500.0)) 50000.0
    check.True("the refill wants more than the room left", 55200.0 > cap2027 - need)
    check.Within(1.0, need, w p)
    // The gains follow the withdrawal of the pass before the last, so they carry its slack too: within $2.
    check.Within(2.0, cap2027 - need, float (income p).longTermGains)
    check.Within(1.0, cap2027, float p.projectedTax.acaIncome)

// =============================================================================
// REQ-MC-9.2 *How the estimate computes these* — income
// =============================================================================

[<Fact>]
let ``REQ-MC-9.2 the estimate takes Social Security and rent for the plan's months at their scheduled amounts`` () =
    // Between 59½ and 65; the spouse (born 10 April 1964) claims at 62 and is paid all 2027; rent 1,000 a month; Floor
    // 2,500 a month. Rent 12,000; benefits the twelve months' scheduled B (the Life's own schedule); the planned
    // withdrawal 30,000 − 12,000 − B (no tax: provisional income under 32,000, AGI under both standard deductions).
    let check = Check()
    let setup =
        persons middle spouseClaiming62
        |> estimating
        |> RMT.configure (spouseClaimsAt62 >> withRent 1000.0)
        |> floorOf 2500.0
    let c = caseAt setup (m 2027 1) (fun fx -> F.put fx ira Stocks 300000.0)
    let benefits = benefitsPaid setup (m 2027 1) (monthsOf 2027)
    check.True("the spouse is paid a benefit in 2027", benefits > 0.0)
    let p = planOf c
    check.Near(12000.0, float (income p).rent)
    check.Near(benefits, float (income p).socialSecurityBenefits)
    check.Within(1.0, 30000.0 - 12000.0 - benefits, w p)

[<Fact>]
let ``REQ-MC-9.2 the estimate's investment income is the brokerage's stocks at their income yield as qualified dividends, its bonds at theirs and its cash at the expected cash return as interest, each on its balance at the plan's start`` () =
    // Under 59½, nothing to fund, on the invented set's path (stock yield 0.2%, bond yield 0.3% a month). The
    // brokerage's stocks 100,000, bonds 50,000 and cash 20,000, for February to December: dividends 11 × 200 = 2,200;
    // interest 11 × (150 + 20,000 × the set's cash return).
    let check = Check()
    let c =
        caseAt (persons under59 F.exemplarSpouseBorn |> estimating) (m 2027 1) (fun fx ->
            F.put fx brokerage Stocks 100000.0
            F.put fx brokerage Bonds 50000.0
            F.put fx brokerage Cash 20000.0)
    let p = planAt c (pathOf (inventedSet ())) (m 2027 1) c.t
    check.Near(2200.0, float (income p).qualifiedDividends)
    check.Near(11.0 * (150.0 + 20000.0 * setCash), float (income p).interest)

[<Fact>]
let ``REQ-MC-9.2 the estimate counts household cash at the plan's start at the expected cash return as interest`` () =
    // Household cash 100,000, nothing to fund, on the invented set's path: 11 × 100,000 × the set's cash return (not
    // compounded month on month).
    let check = Check()
    let c = caseAt (persons under59 F.exemplarSpouseBorn |> estimating) (m 2027 1) (fun fx -> F.putCash fx 100000.0)
    let p = planAt c (pathOf (inventedSet ())) (m 2027 1) c.t
    check.Near(11.0 * 100000.0 * setCash, float (income p).interest)

[<Fact>]
let ``REQ-MC-9.2 balances in tax-deferred accounts, Roth accounts and the HSA add nothing to the estimate's income for the year`` () =
    // The IRA's stocks 100,000, the Roth IRA's bonds 100,000 and the HSA's cash 50,000, beside the brokerage's stocks
    // 10,000, on the invented set's path: dividends are the brokerage's alone, 11 × 20 = 220, and there is no interest.
    let check = Check()
    let c =
        caseAt (persons under59 F.exemplarSpouseBorn |> estimating) (m 2027 1) (fun fx ->
            F.put fx ira Stocks 100000.0
            F.put fx rothIra Bonds 100000.0
            F.put fx hsaAccount Cash 50000.0
            F.put fx brokerage Stocks 10000.0)
    let p = planAt c (pathOf (inventedSet ())) (m 2027 1) c.t
    check.Near(220.0, float (income p).qualifiedDividends)
    check.Near(0.0, float (income p).interest)

[<Fact>]
let ``REQ-MC-9.2 a January estimate earns investment income for February to December and none for January`` () =
    // Retired May 2027; January 2028's plan with the brokerage's stocks 100,000 at a 0.2% yield: 11 × 200 = 2,200
    // (twelve months would be 2,400).
    let check = Check()
    let c = caseAt (persons under59 F.exemplarSpouseBorn |> estimating) (m 2027 5) (fun fx -> F.put fx brokerage Stocks 100000.0)
    let p = planAt c { flat with stockYield = 0.002 } (m 2028 1) (januaryState c 2028 0)
    check.Near(2200.0, float (income p).qualifiedDividends)

[<Fact>]
let ``REQ-MC-9.2 an estimate made in the Retirement Date's month earns investment income for the months after it to December and none for that month`` () =
    // Retired May 2027, the plan at May: June to December, 7 × 200 = 1,400 (with May, 1,600).
    let check = Check()
    let c = caseAt (persons under59 F.exemplarSpouseBorn |> estimating) (m 2027 5) (fun fx -> F.put fx brokerage Stocks 100000.0)
    let p = planAt c { flat with stockYield = 0.002 } (m 2027 5) c.t
    check.Near(1400.0, float (income p).qualifiedDividends)

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-12.12 in the spouse-income sensitivity, the estimate counts the spouse's income in the plan's months as wages at its scheduled amount`` () =
    // Under 59½; the spouse's income 3,000 a month, fixed nominal, to 2030; the Life counting it: 36,000 of wages.
    let check = Check()
    let setup = persons under59 F.exemplarSpouseBorn |> estimating |> RMT.configure (RMT.withSpouseIncome 3000.0 FixedNominal (m 2030 12))
    let c = caseCountingSpouseIncome setup (fun fx -> F.put fx brokerage Stocks 100000.0)
    let p = planOf c
    check.Near(36000.0, float (income p).wages)

// =============================================================================
// REQ-MC-9.2 *How the estimate computes these* — sales and their gains
// =============================================================================

// Under 59½; Floor 2,000 a month; rent 500 a month; household cash 5,000; the IRA 100,000; the brokerage as the test
// gives it. The need N = 24,000 − 6,000 − 5,000 = 13,000, all sold from the brokerage (no tax: AGI under 25,500 and the
// standard deduction). On the path with no refill.
let private underFiftyNine (money: F.Fx -> unit) =
    let setup = persons under59 F.exemplarSpouseBorn |> estimating |> RMT.configure (withRent 500.0) |> floorOf 2000.0
    let c =
        caseAt setup (m 2027 1) (fun fx ->
            F.putCash fx 5000.0
            F.put fx ira Stocks 100000.0
            money fx)
    planAt c noRefill (m 2027 1) c.t

[<Fact>]
let ``REQ-MC-9.2 before 59½ the estimate sells from the brokerage the whole need left after the year's income and household cash, and plans no tax-deferred withdrawal`` () =
    // The brokerage's stocks 300,000 with basis 150,000, short-term: selling 13,000 realises 6,500.
    let check = Check()
    let p = underFiftyNine (fun fx -> brokerageStocks fx 300000.0 150000.0 0.0)
    check.Near(0.0, w p)
    check.Near(0.0, float (income p).taxDeferredDistributions)
    check.Within(0.01, 6500.0, float (income p).shortTermGains)

[<Fact>]
let ``REQ-MC-9.2 the estimate's realised gains are its brokerage sales times the brokerage's unrealised gain as a fraction of its value at the plan's start`` () =
    // The brokerage's stocks 200,000 with basis 100,000 (short-term) and bonds 100,000 (no gain): the gain fraction
    // 100,000 / 300,000, so selling 13,000 realises 13,000 / 3.
    let check = Check()
    let p =
        underFiftyNine (fun fx ->
            brokerageStocks fx 200000.0 100000.0 0.0
            F.put fx brokerage Bonds 100000.0)
    check.Within(0.01, 13000.0 / 3.0, float ((income p).shortTermGains + (income p).longTermGains))

[<Fact>]
let ``REQ-MC-9.2 the estimate splits its realised gains between short- and long-term in the proportion of the brokerage's unrealised short- and long-term gains at the plan's start`` () =
    // The brokerage's stocks 200,000 with basis 100,000, a quarter of the shares long-term: unrealised 25,000 long-term
    // and 75,000 short-term. Selling 13,000 realises 6,500: 1,625 long-term and 4,875 short-term.
    let check = Check()
    let p = underFiftyNine (fun fx -> brokerageStocks fx 200000.0 100000.0 0.25)
    check.Within(0.01, 1625.0, float (income p).longTermGains)
    check.Within(0.01, 4875.0, float (income p).shortTermGains)

[<Fact>]
let ``REQ-MC-9.2 the part of the estimate's sales beyond the brokerage's balance at the plan's start is counted in the year's ordinary income as a tax-deferred distribution`` () =
    // Under 59½; Floor 2,500 a month; the brokerage's stocks 10,000 (no gain) and nothing else: 30,000 to sell, 20,000
    // beyond the brokerage, counted as a tax-deferred distribution (no tax: AGI under 25,500 and the standard
    // deduction). No planned withdrawal.
    let check = Check()
    let c = caseAt (persons under59 F.exemplarSpouseBorn |> estimating |> floorOf 2500.0) (m 2027 1) (fun fx -> F.put fx brokerage Stocks 10000.0)
    let p = planAt c noRefill (m 2027 1) c.t
    check.Near(0.0, w p)
    check.Within(0.01, 20000.0, float (income p).taxDeferredDistributions)

[<Fact>]
let ``REQ-MC-9.2 between 59½ and 65 the estimate meets the need with the planned withdrawal first and sells from the brokerage only what the ACA room leaves unmet`` () =
    // Floor 10,000 a month (N = 120,000 + tax); the exemplar spouse on the marketplace (cap 85,560); the IRA 500,000 and
    // the brokerage's stocks 300,000 with basis 150,000, long-term. The withdrawal W comes first and the rest, N − W, is
    // sold, its gain half of it: ACA income W + (N − W) / 2 = 85,560, so W = 171,120 − N. The tax: federal on W − 33,200
    // (the gains at 0%: taxable income 52,360), NC 3.49% × (85,560 − 25,500) = 2,096.094: W = 51,120 − 2,096.094 −
    // federal(W − 33,200), by hand; the gains 85,560 − W.
    let check = Check()
    let c =
        caseAt (persons middle F.exemplarSpouseBorn |> estimating |> floorOf 10000.0) (m 2027 1) (fun fx ->
            F.put fx ira Stocks 500000.0
            brokerageStocks fx 300000.0 150000.0 1.0)
    let p = planAt c noRefill (m 2027 1) c.t
    let expected = fixedPoint (fun x -> 51120.0 - 2096.094 - federal2027 (x - 33200.0)) 45000.0
    check.Within(1.0, expected, w p)
    check.Within(1.0, cap2027 - expected, float (income p).longTermGains)
    check.Within(1.0, cap2027, float p.projectedTax.acaIncome)

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-7.10 the estimate for the Retirement Date's year counts the year-to-date wages and the bucket arrangement's realised gains in the year's income beside its estimates for the remaining months`` () =
    // Between 59½ and 65, worked December 2026 to June 2027 at 120,000 a year (wages 60,000), retired July; Floor 10,000
    // a month. The arrangement (targets cash 138,000 and bonds 552,000) exchanges the IRA's 650,000 and sells the
    // brokerage's 40,000 of stocks (basis 20,000) for bonds, realising 20,000 long-term. The year's ACA income holds
    // both, so the withdrawal is held to 85,560 − 60,000 − 20,000 = 5,560 (the brokerage's bonds, no gain, fund the
    // rest).
    let check = Check()
    let c =
        caseWorked (persons middle F.exemplarSpouseBorn |> estimating |> floorOf 10000.0) (RMT.zeroFuture ()) (RMT.monthsBetween (m 2026 12) (m 2027 6)) (m 2027 7) (fun fx ->
            F.put fx ira Stocks 650000.0
            F.put fx brokerage Stocks 40000.0
            RMT.setBasis fx brokerage Stocks 20000.0)
    let targets = Buckets.arrangementTargets c.r c.t |> orFail
    let room = AcaCap.roomBeforePlan c.r c.t |> orFail
    let placed = Buckets.arrange c.fx.ctx (m 2027 7) targets room c.fx.s
    let t = Buckets.recordPlacement placed c.t
    let p = planAt c flat (m 2027 7) t
    check.Near(60000.0, float (income p).wages)
    check.Within(1.0, 20000.0, float (income p).longTermGains)
    check.Within(1.0, cap2027 - 80000.0, w p)

// =============================================================================
// REQ-MC-9.2 *How the estimate computes these* — the caps, the RMD and the conversion
// =============================================================================

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.7 in a marketplace year the estimate's planned withdrawal keeps the year's estimated ACA income at or below the credit cutoff less the margin`` () =
    // Between 59½ and 65, Floor 10,000 a month (a need over 120,000); the IRA 300,000 and the brokerage 300,000 (no gain):
    // W = 85,560, and the year's ACA income 85,560 (the brokerage's sales add none).
    let check = Check()
    let c =
        caseAt (persons middle F.exemplarSpouseBorn |> estimating |> floorOf 10000.0) (m 2027 1) (fun fx ->
            F.put fx ira Stocks 300000.0
            F.put fx brokerage Stocks 300000.0)
    let p = planAt c noRefill (m 2027 1) c.t
    check.Within(1.0, cap2027, w p)
    check.Within(1.0, cap2027, float p.projectedTax.acaIncome)

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.5 from 65 the estimate's planned withdrawal brings the year's estimated ordinary taxable income to the top of the configured bracket, even where that exceeds the need`` () =
    // Both 65 or older; the bracket fill to the 10% bracket: 25,600 + 48,600 = 74,200, far above the year's need.
    let check = Check()
    let c = caseAt (retirees () |> estimating |> floorOf 1000.0 |> RMT.configure (bracketRate 0.10)) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    let p = planOf c
    check.Within(1.0, 74200.0, w p)
    check.Within(1.0, 25600.0, float p.projectedTax.result.ordinaryTaxableIncome)

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.9 under the estimate, an RMD the planned withdrawal does not meet is planned for December at the amount left unmet and counted in the year's income`` () =
    // January 2038: the primary Person (born 10 May 1990) is 47, under 59½, so the year plans no withdrawal; the spouse
    // (born 15 January 1963) reaches 75, her RMD age, her IRA's prior December 31 balance 2,460,000: RMD 2,460,000 /
    // 24.6 = 100,000, all unmet. The brokerage (500,000, no gain) funds the year's need. The year's tax-deferred
    // income is the RMD, and it is income still planned from every month, December included.
    let check = Check()
    let setup = persons (LocalDate(1990, 5, 10)) spouseEligible2025 |> estimating
    let c =
        caseAt setup (m 2027 1) (fun fx ->
            F.put fx spouseIra Stocks 2460000.0
            F.put fx brokerage Stocks 500000.0)
    let p = planAt c noRefill (m 2038 1) (januaryState c 2038 1)
    check.Near(0.0, w p)
    check.Within(1.0, 100000.0, float p.requiredMinimumDistributions)
    check.Within(1.0, 100000.0, float (income p).taxDeferredDistributions)
    check.Within(1.0, 100000.0, float p.taxDeferredStillPlanned[11])
    check.Within(1.0, 100000.0, float p.taxDeferredStillPlanned[0])

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.10 under the estimate, a scheduled Roth conversion is taken at the plan's start and counted in the year's ordinary income at its full amount`` () =
    // Under 59½; the conversion parameter names 2027 at 50,000; the IRA 100,000; household cash 10,000, which pays the
    // year's tax (so nothing is drawn beyond the brokerage). Tax on 50,000 ordinary: taxable 16,800 → 1,680; NC 3.49% ×
    // 24,500 = 855.05; 2,535.05.
    let check = Check()
    let c =
        caseAt (persons under59 F.exemplarSpouseBorn |> estimating |> RMT.configure (conversions [ 2027, 50000.0 ])) (m 2027 1) (fun fx ->
            F.putCash fx 10000.0
            F.put fx ira Stocks 100000.0)
    let p = planOf c
    check.Near(50000.0, float p.rothConversion)
    check.Near(50000.0, float (income p).rothConversions)
    check.Within(1.0, 2535.05, float p.taxEstimate)

// =============================================================================
// REQ-MC-9.2 *Age bands* under the estimate
// =============================================================================

[<Fact>]
let ``REQ-MC-9.2 in the year the primary Person reaches 59½, with level monthly outflows, the estimate splits the need by months: the months before 59½ have their share sold from the brokerage and the later months have theirs met by the planned withdrawal`` () =
    // twoBandCase: W = 5N/12; sold 7N/12, its gain (short-term) 7N/24.
    let check = Check()
    let c = twoBandCase ()
    let p = planAt c noRefill (m 2027 1) c.t
    check.Within(1.0, 5.0 * twoBandNeed / 12.0, w p)
    check.Within(1.0, 7.0 * twoBandNeed / 24.0, float (income p).shortTermGains)
    check.Within(1.0, 5.0 * twoBandNeed / 12.0, float (income p).taxDeferredDistributions)

[<Fact>]
let ``REQ-MC-9.2 under the estimate, in the year the primary Person reaches 59½, the planned withdrawal is taken in equal monthly parts over the plan's months from 59½ and none in the months before`` () =
    // twoBandCase: parts of W / 5 from August, none January to July.
    let check = Check()
    let c = twoBandCase ()
    let p = planAt c noRefill (m 2027 1) c.t
    check.True("a withdrawal is planned", w p > 10000.0)
    for month in 1..12 do
        let part = float (AP.valuesFor p (m 2027 month) c.t).plannedWithdrawal
        check.Within(0.2, (if month >= 8 then 5.0 * twoBandNeed / 12.0 / 5.0 else 0.0), part)

// The primary Person born 10 June 1962 (65 on 10 June 2027: on Medicare from June, so no one is on the marketplace from
// June and no ACA cap applies), the spouse 65 all year, neither paid a benefit; retired June 2027, so the plan's months
// are June (between 59½ and 65: the primary is 64 on its first day) and July to December (from 65); Floor 1,000 a
// month; a Lump Sum in June; the IRA 2,000,000 alone.
let private turning65 (lump: float) =
    persons turns65InJuly spouseOver65
    |> estimating
    |> RMT.configure (noPrimaryBenefit >> noSpouseBenefit >> claimAt70 >> RMT.withLumpSums [ RMT.lumpSum lump (m 2027 6) Portfolio ])
    |> floorOf 1000.0

/// The month rules' healthcare (Medicare premiums, out-of-pocket costs and marketplace premiums) in the months given.
let private healthcareIn (c: Case) (months: Month.Month list) =
    months
    |> List.sumBy (fun month ->
        let o = RMT.outflowsIn c.r month PV.nothingPlanned c.t
        float (o.medicarePremiums + o.outOfPocket + o.marketplacePremium))

/// The year's 59½-to-65 and from-65 parts of a plan's planned withdrawal.
let private partsOf (p: AP.Plan) = float (AP.middlePartOf p), w p - float (AP.middlePartOf p)

/// Retired January 2027 under the estimate; the primary Person born 10 June 1962 (59½–65 January to June, from 65 July
/// to December; on the marketplace to May), the exemplar spouse on the marketplace all year (room 85,560), no
/// benchmark premium; Floor 1,000 a month; the IRA 1,000,000 alone.
let private turning65OnMarketplace () =
    let setup = persons turns65InJuly F.exemplarSpouseBorn |> estimating |> RMT.configure noPrimaryBenefit |> floorOf 1000.0
    caseAt setup (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)

// =============================================================================
// REQ-MC-9.2 the room rule under the estimate: income still planned
// =============================================================================

[<Fact>]
let ``REQ-MC-9.2 under the estimate, the income still planned seen from a month is the planned withdrawal's parts, Social Security, rent less the rental's expenses and the spouse's income in that month and every later one, investment income in every later month, and any RMD still due in December`` () =
    // Between 59½ and 65 all year (W in twelve equal parts); the spouse (born 10 April 1964) claims at 62, paid B_j in
    // month j; rent 1,000 a month with a rental Floor Line of 200 (its expense); the spouse's income 500 a month,
    // counted; Floor 3,000 more; the brokerage's stocks 100,000 at a 0.2% yield (200 a month, February to December).
    // Seen from month k: the sum over j ≥ k of (B_j + 1,000 − 200 + 500 + W/12), and 200 for each later month j > k.
    // In tax-deferred income alone: W × (12 − k) / 12. (No RMD is due here; REQ-MC-9.9's test holds December's.) The
    // income still planned follows the withdrawal of the plan's last pass, within $1 of the one it settled on.
    let check = Check()
    let setup =
        persons middle spouseClaiming62
        |> estimating
        |> RMT.configure (
            spouseClaimsAt62
            >> withRent 1000.0
            >> RMT.withSpouseIncome 500.0 FixedNominal (m 2030 12)
            >> RMT.withFloor
                [ RMT.fixedLine "Example living" 3000.0
                  { RMT.fixedLine "Example rental upkeep" 200.0 with rentalExpenseOf = Some "Example Rental Duplex" } ]
        )
    let c =
        caseCountingSpouseIncome setup (fun fx ->
            F.put fx ira Stocks 300000.0
            F.put fx brokerage Stocks 100000.0)
    let p = planAt c { noRefill with stockYield = 0.002 } (m 2027 1) c.t
    let benefits = monthsOf 2027 |> List.map (fun month -> benefitsPaid setup (m 2027 1) [ month ])
    check.True("the spouse is paid a benefit every month", benefits |> List.forall (fun b -> b > 0.0))
    for k in 0..11 do
        let own = [ k..11 ] |> List.sumBy (fun j -> benefits[j] + 1000.0 - 200.0 + 500.0 + w p / 12.0)
        check.Within(1.0, own + 200.0 * float (11 - k), float p.acaStillPlanned[k])
        check.Within(1.0, w p * float (12 - k) / 12.0, float p.taxDeferredStillPlanned[k])

[<Fact>]
let ``REQ-MC-9.2 under the estimate, brokerage sales and draws beyond the planned withdrawal are in no month's income still planned`` () =
    // Between 59½ and 65 at the cap with sales realising gains (the case of "meets the need with the planned withdrawal
    // first"): from month k only the withdrawal's parts, W × (12 − k) / 12. Under 59½ with draws beyond the brokerage
    // (the case of "the part of the sales beyond the brokerage's balance"): nothing at all.
    let check = Check()
    let sales =
        caseAt (persons middle F.exemplarSpouseBorn |> estimating |> floorOf 10000.0) (m 2027 1) (fun fx ->
            F.put fx ira Stocks 500000.0
            brokerageStocks fx 300000.0 150000.0 1.0)
    let p = planAt sales noRefill (m 2027 1) sales.t
    check.True("the year sells with gains", (income p).longTermGains > 10000.0<usd>)
    for k in 0..11 do
        check.Within(1.0, w p * float (12 - k) / 12.0, float p.acaStillPlanned[k])
    let beyond = caseAt (persons under59 F.exemplarSpouseBorn |> estimating |> floorOf 2500.0) (m 2027 1) (fun fx -> F.put fx brokerage Stocks 10000.0)
    let q = planAt beyond noRefill (m 2027 1) beyond.t
    check.True("the year draws beyond the brokerage", (income q).taxDeferredDistributions > 10000.0<usd>)
    for k in 0..11 do
        check.Near(0.0, float q.acaStillPlanned[k])
        check.Near(0.0, float q.taxDeferredStillPlanned[k])

[<Fact>]
let ``REQ-MC-9.2 under the estimate, a month's unplanned tax-deferred withdrawal in a marketplace year is limited to the cap less the year-to-date actual ACA income and the estimate's income still planned from that month on`` () =
    // Between 59½ and 65, the exemplar spouse on the marketplace (cap 85,560); Floor 4,000 a month; the IRA 300,000; the
    // brokerage's stocks 600,000 (no gain), which the plan's path pays a 0.5% yield (3,000 a month, 33,000 February to
    // December) and the Life's Future nothing; X of interest already in the year. The plan's need: 48,000 + tax −
    // 33,000; with X + W = 85,560 − 33,000 − 2,000 = 50,560 the tax is federal(50,560 − 33,200) = 1,736 plus NC 3.49% ×
    // (83,560 − 25,500) = 2,026.294 (the dividends at 0%), so W = 18,762.294 and X = 31,797.706. Seen from January the
    // income still planned is W + 33,000, leaving 85,560 − X − W − 33,000 = 2,000 of room. January is lived on the
    // zero Future: outflows 4,000 + the instalment 3,762.294 / 12, no household cash, the part W / 12; of the 2,750 left,
    // 2,000 is drawn from the IRA unplanned and 750 sold from the brokerage.
    let check = Check()
    let c =
        caseAt (persons middle F.exemplarSpouseBorn |> estimating |> floorOf 4000.0) (m 2027 1) (fun fx ->
            F.put fx ira Stocks 300000.0
            F.put fx brokerage Stocks 600000.0)
    let x = 31797.706
    let t = c.t |> withIncome (fun i -> { i with interest = usd x })
    let p = planAt c { noRefill with stockYield = 0.005 } (m 2027 1) t
    check.Within(1.0, 18762.294, w p)
    let outcome, _ = MS.afterGrowth true c.r (m 2027 1) (AP.monthPlan p (m 2027 1)) t c.fx.s |> orFail
    let funded = outcome.funded.funded
    // The room follows the plan's values, each solved to within $1: within $2.
    check.Within(2.0, 2000.0, float (funded.taxDeferredDistributions - funded.plannedWithdrawalTaken))
    check.Within(2.0, 750.0, float funded.brokerageProceeds)

// REQ-MC-9.14 withholding (third build, second test pass): named before Src was read (names/f3-names.md).

[<Fact>]
let ``REQ-MC-9.14 under the estimate, the withholding share is the year's estimated tax less the estimated tax of the same year without the plan's expected excess and RMD top-up, divided by that expected excess and top-up`` () =
    // Both 65 or older, no benefit; the bracket fill to the 10% bracket: W = 25,600 + 48,600 = 74,200 (deductions
    // 33,200 + 2 × 1,700 + 2 × 6,000), the year's only income. Floor 2,000 a month, no household cash: the need is
    // 12 × (2,000 + M) + T, M January's Medicare premiums for both (read from January's outflows with nothing planned,
    // the same every month on the zero path) and T the year's tax on W, tax(74,200) = 2,560 + 3.49% × (74,200 −
    // 25,500) = 4,259.63. The planned withdrawal meets the need; the expected excess E is W − need, and there is no
    // RMD. The share is (tax(W) − tax(W − E)) / E, about 0.099 — not the average rate tax(W) / W (0.057).
    let check = Check()
    let c = caseAt (retirees () |> estimating |> floorOf 2000.0 |> RMT.configure (bracketRate 0.10)) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    let medicare = float (RMT.outflowsIn c.r (m 2027 1) PV.nothingPlanned c.t).medicarePremiums
    let withdrawal = 74200.0
    let tax = ordinaryTax2027 2 withdrawal
    let need = 12.0 * (2000.0 + medicare) + tax
    let excess = withdrawal - need
    let expected = (tax - ordinaryTax2027 2 need) / excess
    let p = planOf c
    check.Within(1.0, withdrawal, w p)
    check.Within(1.0, tax, float p.taxEstimate)
    check.Within(0.0005, expected, p.withholdingShare)

[<Fact>]
let ``REQ-MC-9.14 under the estimate, a plan expecting no planned withdrawal beyond the outflows and no RMD top-up has a withholding share of zero`` () =
    // Both 65 or older, Floor 20,000 a month, IRA 2,000,000: the year's need is far above the bracket fill, so the
    // planned withdrawal (positive, taxed) is all used by the outflows; no RMD. The share is 0.
    let check = Check()
    let c = caseAt (retirees () |> estimating |> floorOf 20000.0) (m 2027 1) (fun fx -> F.put fx ira Stocks 2000000.0)
    let p = planOf c
    check.True($"a taxed planned withdrawal ({w p}, tax {p.taxEstimate})", w p > 0.0 && float p.taxEstimate > 0.0)
    check.Near(0.0, p.withholdingShare)

[<Fact>]
let ``REQ-MC-9.2 under the estimate, in the year the primary Person reaches 65, the 59½-to-65 part of the planned withdrawal is the need times the months before 65 over the plan's months, within the ACA room`` () =
    // (a) turning65 with a Lump Sum of 1,200,000, retired June (1 of 7 months 59½–65, no ACA room): the need
    // N = 1,207,000 + H + tax, all of it tax-deferred income (the brokerage is empty), N = 1,207,000 + H + tax(N) for two
    // spouses 65 or older, by hand (H the month rules' healthcare). The 59½-to-65 part is N / 7.
    let check = Check()
    let large = caseAt (turning65 1200000.0) (m 2027 6) (fun fx -> F.put fx ira Stocks 2000000.0)
    let healthcare = healthcareIn large (RMT.monthsBetween (m 2027 6) (m 2027 12))
    let need = fixedPoint (fun n -> 1207000.0 + healthcare + ordinaryTax2027 2 n) 1300000.0
    check.Within(1.0, need / 7.0, float (AP.middlePartOf (planOf large)))
    // (b) turning65OnMarketplace (6 of 12 months 59½–65, room 85,560): the planned withdrawal is the room (the
    // from-65 part takes what the 59½-to-65 part leaves, the fill 144,950 being beyond it), so the tax is on 85,560 for
    // one spouse 65 by year end, and N = 12,000 + H + that tax. The 59½-to-65 part is N × 6/12, below the room.
    let c = turning65OnMarketplace ()
    let need = 12000.0 + healthcareIn c (monthsOf 2027) + ordinaryTax2027 1 cap2027
    check.True("the share is below the room", need / 2.0 < cap2027)
    check.Within(1.0, need / 2.0, float (AP.middlePartOf (planOf c)))

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.5 under the estimate, in the year the primary Person reaches 65, the from-65 part is what fills the bracket beyond the 59½-to-65 part, and zero when that part alone reaches the bracket's top`` () =
    // (a) turning65 with no Lump Sum, retired June: the planned withdrawal is the bracket fill, AGI 170,650 / 1.12 =
    // 152,366.07, so the tax is on that; N = 7,000 + H + tax, the 59½-to-65 part N / 7 and the from-65 part the fill
    // beyond it, 152,366.07 − N / 7.
    let check = Check()
    let fill = 170650.0 / 1.12
    let small = caseAt (turning65 0.0) (m 2027 6) (fun fx -> F.put fx ira Stocks 2000000.0)
    let need = 7000.0 + healthcareIn small (RMT.monthsBetween (m 2027 6) (m 2027 12)) + ordinaryTax2027 2 fill
    let middle, fromSixtyFive = partsOf (planOf small)
    check.Within(1.0, need / 7.0, middle)
    check.Within(1.0, fill - need / 7.0, fromSixtyFive)
    // (b) A Lump Sum of 1,200,000: N / 7 alone is past the fill's AGI; the from-65 part is zero.
    let large = caseAt (turning65 1200000.0) (m 2027 6) (fun fx -> F.put fx ira Stocks 2000000.0)
    let middle, fromSixtyFive = partsOf (planOf large)
    check.True($"the 59½-to-65 part ({middle}) reaches the bracket's top", middle > fill)
    check.Within(1.0, 0.0, fromSixtyFive)

[<Fact>]
let ``REQ-MC-9.2 under the estimate, in the year the primary Person reaches 65, each band's share of the need is met first by that band's part, and only what that part leaves is sold from the brokerage`` () =
    // turning65, retired June, the IRA 2,000,000 and the brokerage's stocks 2,000,000 with basis 1,000,000, every share
    // short-term (a gain of half of what is sold, ordinary income); the path without a refill.
    // (a) A Lump Sum of 1,200,000: the 59½-to-65 part is June's share N / 7 (past the fill, so the from-65 part is
    // zero); June's share is met by it and nothing of it sold; the from-65 months' share 6N / 7 is all sold, its gain
    // 3N / 7. Ordinary income N / 7 + 3N / 7, the gain also net investment income (3.8% of the lesser of it and AGI
    // over 250,000): N = 1,207,000 + H + tax(4N / 7) + 3.8% × min(3N / 7, 4N / 7 − 250,000), by hand.
    let check = Check()
    let money (fx: F.Fx) =
        F.put fx ira Stocks 2000000.0
        brokerageStocks fx 2000000.0 1000000.0 0.0
    let large = caseAt (turning65 1200000.0) (m 2027 6) money
    let healthcare = healthcareIn large (RMT.monthsBetween (m 2027 6) (m 2027 12))
    let niit (n: float) = 0.038 * min (3.0 * n / 7.0) (4.0 * n / 7.0 - 250000.0)
    let need = fixedPoint (fun n -> 1207000.0 + healthcare + ordinaryTax2027 2 (4.0 * n / 7.0) + niit n) 1300000.0
    let p = planAt large noRefill (m 2027 6) large.t
    check.Within(1.0, need / 7.0, w p)
    check.Within(1.0, 3.0 * need / 7.0, float (income p).shortTermGains)
    check.Within(1.0, need / 7.0, float (income p).taxDeferredDistributions)
    // (b) No Lump Sum: the from-65 part (the fill beyond the 59½-to-65 part) exceeds the from-65 months' share, and the
    // 59½-to-65 part is June's share: nothing is sold, though the brokerage holds 2,000,000.
    let small = caseAt (turning65 0.0) (m 2027 6) money
    let p = planAt small noRefill (m 2027 6) small.t
    check.Within(1.0, 0.0, float (income p).shortTermGains)
    check.Within(1.0, 170650.0 / 1.12, w p)

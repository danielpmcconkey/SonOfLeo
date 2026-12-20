module Tests.Isolated.MonteCarlo.PlanFunding

open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Tests.Isolated.MonteCarlo.WorkingLife
open Tests.Isolated.MonteCarlo.AnnualPlan

module LS = Business.FinancialServices.MonteCarlo.LifeState
module AP = Business.FinancialServices.MonteCarlo.AnnualPlan
module MS = Business.FinancialServices.MonteCarlo.MonthSequence
module F = Tests.Isolated.MonteCarlo.Funding
module RMT = Tests.Isolated.MonteCarlo.RetirementMonth

// A month funded with a real plan (REQ-MC-9.2's funding and room clauses, build plan PR-9): the plan made by
// AnnualPlan.make at the month's start, then the month lived through MonthSequence after its growth (the Life's
// Future zero, so growth changes nothing), on AnnualPlan.fs's harness. Where the test is about what the plan did not
// foresee, the state or the year so far is changed after the plan is made. Expected figures by hand; a month's
// outflow total, where a figure depends on it, is read from the month's own outflows (slice 8's, tested there).

/// Lives the month after its growth with the plan, the year so far given.
let private liveMonth (c: Case) (p: AP.Plan) (month: Month.Month) (t: Business.FinancialServices.MonteCarlo.TaxSettlement.TaxState) =
    MS.afterGrowth true c.r month (AP.monthPlan p month) t c.fx.s |> orFail |> fst

let private floorOf (amount: float) = RMT.configure (RMT.withFloor [ RMT.fixedLine "Example living" amount ])

let private hsaPaid (o: MS.MonthOutcome) =
    o.funded.funded.hsaWithdrawals |> List.sumBy (fun (_, w) -> float (w.paysOutOfPocket + w.paysMedicare))

[<Fact>]
let ``REQ-MC-9.2 household cash, having received the month's income, funds the month's outflows before any account is drawn`` () =
    // Under 59½; the spouse (claiming at 62) is paid b in January; household cash 500 before it. The Floor is
    // 500 + b/2: more than the cash held before the income, less than after it. Household cash funds it all and the
    // brokerage's 100,000 is untouched; cash after is 500 + b − (500 + b/2) = b/2.
    let check = Check()
    let base' = persons under59 spouseClaiming62 |> RMT.configure spouseClaimsAt62
    let b = benefitsPaid base' (m 2027 1) [ m 2027 1 ]
    let floor = 500.0 + b / 2.0
    let c =
        caseAt (base' |> floorOf floor) (m 2027 1) (fun fx ->
            F.putCash fx 500.0
            F.put fx brokerage Stocks 100000.0)
    let p = planOf c
    let o = liveMonth c p (m 2027 1) c.t
    check.True("the benefit is paid", b > 0.0)
    check.Near(floor, float o.funded.funded.householdCashUsed)
    check.Near(100000.0, F.bal c.fx brokerage)
    check.Near(b / 2.0, RMT.cash c.fx)

[<Fact>]
let ``REQ-MC-9.2 a month whose household cash meets its outflows draws no account beyond its planned part`` () =
    // Between 59½ and 65; Floor 1,000; IRA 100,000 and brokerage 100,000; the plan made with no household cash takes
    // 12,000, 1,000 a month. 5,000 of household cash then arrives unforeseen: January's 1,000 is met from it, the IRA
    // gives only its planned 1,000, nothing is sold in the brokerage.
    let check = Check()
    let c =
        caseAt (persons middle F.exemplarSpouseBorn |> floorOf 1000.0) (m 2027 1) (fun fx ->
            F.put fx ira Stocks 100000.0
            F.put fx brokerage Stocks 100000.0)
    let p = planOf c
    F.putCash c.fx 5000.0
    let o = liveMonth c p (m 2027 1) c.t
    check.Within(0.01, 1000.0, float o.funded.funded.taxDeferredDistributions)
    check.Near(1000.0, float o.funded.funded.householdCashUsed)
    check.Near(0.0, float o.funded.funded.brokerageProceeds)

[<Fact>]
let ``REQ-MC-9.2 from 65 the HSA pays the month's qualified medical costs before household cash funds any outflow`` () =
    // Both 65 or older, the primary Person holding the HSA (50,000); out-of-pocket 1,200 a year each; household cash
    // 10,000; Floor 1,000. The HSA pays January's out-of-pocket and both Persons' Medicare Parts B and D; household cash
    // the rest of the month's outflows.
    let check = Check()
    let setup = retirees () |> floorOf 1000.0 |> RMT.configure (RMT.withHealthcare 0.0 1200.0)
    let c =
        caseAt setup (m 2027 1) (fun fx ->
            F.put fx hsaAccount Stocks 50000.0
            F.putCash fx 10000.0
            F.put fx ira Stocks 1000000.0)
    let p = planOf c
    let o = liveMonth c p (m 2027 1) c.t
    let out = o.funded.outflows
    let partsBAndD =
        [ out.primaryHealthcare; out.spouseHealthcare ]
        |> List.sumBy (fun h -> h.medicare |> Option.map (fun m -> float (Medicare.partsBAndD m)) |> Option.defaultValue 0.0)
    check.Near(float out.outOfPocket + partsBAndD, hsaPaid o)
    check.Near(float out.total - float out.outOfPocket - partsBAndD, float o.funded.funded.householdCashUsed)

[<Fact>]
let ``REQ-MC-9.2 before 65 the HSA pays none of the month's qualified medical costs, household cash funding them`` () =
    // Between 59½ and 65, the primary Person holding the HSA (50,000); out-of-pocket 1,200 a year each; household cash
    // 10,000. January's outflows all from household cash; the HSA still 50,000.
    let check = Check()
    let setup = persons middle F.exemplarSpouseBorn |> floorOf 1000.0 |> RMT.configure (RMT.withHealthcare 0.0 1200.0)
    let c =
        caseAt setup (m 2027 1) (fun fx ->
            F.put fx hsaAccount Stocks 50000.0
            F.putCash fx 10000.0)
    let p = planOf c
    let o = liveMonth c p (m 2027 1) c.t
    check.Near(0.0, hsaPaid o)
    check.Near(float o.funded.outflows.total, float o.funded.funded.householdCashUsed)
    check.Near(50000.0, F.bal c.fx hsaAccount)

[<Fact>]
let ``REQ-MC-9.2 after household cash, the month's planned tax-deferred part funds what the month lacks before any other source`` () =
    // Between 59½ and 65 below the cap (Floor 3,000); IRA and brokerage 300,000 each. 1,000 of household cash arrives
    // after the plan: January's outflows take it, then the IRA's planned part (W / 12); nothing is sold in the brokerage.
    let check = Check()
    let c =
        caseAt (persons middle F.exemplarSpouseBorn |> floorOf 3000.0) (m 2027 1) (fun fx ->
            F.put fx ira Stocks 300000.0
            F.put fx brokerage Stocks 300000.0)
    let p = planOf c
    F.putCash c.fx 1000.0
    let o = liveMonth c p (m 2027 1) c.t
    check.Near(1000.0, float o.funded.funded.householdCashUsed)
    check.Within(0.01, w p / 12.0, float o.funded.funded.taxDeferredDistributions)
    check.Near(0.0, float o.funded.funded.brokerageProceeds)

/// Between 59½ and 65 at the cap (Floor 10,000): the plan takes 85,560, 7,130 a month, leaving no room in January.
let private atCap (money: F.Fx -> unit) =
    let c = caseAt (persons middle F.exemplarSpouseBorn |> floorOf 10000.0) (m 2027 1) money
    c, planOf c

[<Fact>]
let ``REQ-MC-9.2 between 59½ and 65, what a month lacks after household cash and its planned part comes from tax-deferred accounts up to the ACA room, then the brokerage, then Roth`` () =
    // IRA 1,000,000, brokerage 1,000, the Roth IRA 100,000 of contribution basis. January: the planned 7,130 from the
    // IRA, nothing more from it (no room), the brokerage's 1,000, the rest of the month's outflows from Roth basis.
    let check = Check()
    let c, p =
        atCap (fun fx ->
            F.put fx ira Stocks 1000000.0
            F.put fx brokerage Stocks 1000.0
            F.put fx rothIra Stocks 100000.0
            F.putBasis fx rothIra 100000.0)
    let o = liveMonth c p (m 2027 1) c.t
    let total = float o.funded.outflows.total
    check.Within(0.5, cap2027 / 12.0, float o.funded.funded.taxDeferredDistributions)
    check.Near(1000.0, float o.funded.funded.brokerageProceeds)
    check.Within(0.5, total - cap2027 / 12.0 - 1000.0, 100000.0 - F.basisOf c.fx rothIra)

[<Fact>]
let ``REQ-MC-9.2 before 59½, what a month lacks after household cash and its planned part comes from the brokerage before any tax-deferred account`` () =
    // Under 59½ (the 401k open under the rule of 55); brokerage 50,000, 401k 200,000; Floor 3,000. January's outflows
    // all from the brokerage; the 401k untouched.
    let check = Check()
    let c =
        caseAt (persons under59 F.exemplarSpouseBorn |> floorOf 3000.0) (m 2027 1) (fun fx ->
            F.put fx brokerage Stocks 50000.0
            F.put fx plan401k Stocks 200000.0)
    let p = planOf c
    let o = liveMonth c p (m 2027 1) c.t
    check.Near(float o.funded.outflows.total, float o.funded.funded.brokerageProceeds)
    check.Near(200000.0, F.bal c.fx plan401k)

[<Fact>]
let ``REQ-MC-9.2 in a marketplace year an unplanned tax-deferred withdrawal is limited to the cap less the year-to-date actual ACA income and the ACA income still planned for the year's remaining months`` () =
    // At the cap (7,130 a month). In June the year so far holds 34,650 of distributions (1,000 less than the plan's five
    // parts); still planned: June to December, 7 × 7,130 = 49,910. Room: 85,560 − 34,650 − 49,910 = 1,000. June's
    // outflows beyond its planned part: 1,000 more from the IRA, the rest from the brokerage.
    let check = Check()
    let c, p =
        atCap (fun fx ->
            F.put fx ira Stocks 1000000.0
            F.put fx brokerage Stocks 100000.0)
    let june = c.t |> withIncome (fun i -> { i with taxDeferredDistributions = usd 34650.0 })
    let o = liveMonth c p (m 2027 6) june
    let total = float o.funded.outflows.total
    check.Within(0.5, 7130.0 + 1000.0, float o.funded.funded.taxDeferredDistributions)
    check.Within(0.5, total - 8130.0, float o.funded.funded.brokerageProceeds)

[<Fact>]
let ``REQ-MC-9.2 from 65 an unplanned tax-deferred withdrawal is limited to the bracket top less the year-to-date ordinary income and the ordinary income still planned for the remaining months`` () =
    // Both 65 or older, Floor 20,000; the plan fills the bracket: 152,366.07, 12,697.17 a month. The brokerage
    // (1,000,000) funds every projected month's rest, so the projection draws nothing from the IRA beyond the parts.
    // In June the year so far holds five parts less 1,000; still planned seven parts: room 1,000. June: 1,000 more
    // from the IRA, the rest from the brokerage.
    let check = Check()
    let c =
        caseAt (retirees () |> floorOf 20000.0) (m 2027 1) (fun fx ->
            F.put fx ira Stocks 2000000.0
            F.put fx brokerage Stocks 1000000.0)
    let p = planOf c
    let part = 170650.0 / 1.12 / 12.0
    let june = c.t |> withIncome (fun i -> { i with taxDeferredDistributions = usd (5.0 * part - 1000.0) })
    let o = liveMonth c p (m 2027 6) june
    let total = float o.funded.outflows.total
    check.Within(0.5, part + 1000.0, float o.funded.funded.taxDeferredDistributions)
    check.Within(0.5, total - part - 1000.0, float o.funded.funded.brokerageProceeds)

[<Fact>]
let ``REQ-MC-9.2 an unplanned tax-deferred withdrawal adds no tax to its month's outflows, its tax falling to the December true-up`` () =
    // Between 59½ and 65, Floor 5,000; the plan is made with 60,000 of household cash, so it plans no withdrawal and no
    // tax. The cash is then gone: every month draws 5,000 unplanned from the IRA with no instalment, and December's
    // true-up is the tax on 60,000: 2,560 + 12% × 1,200 = 2,704, NC 3.49% × 34,500 = 1,204.05; 3,908.05.
    let check = Check()
    let c = caseAt (persons middle F.exemplarSpouseBorn |> floorOf 5000.0) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0; F.putCash fx 60000.0)
    let p = planOf c
    check.Near(0.0, float p.taxEstimate)
    F.putCash c.fx 0.0
    let outcomes, _ = liveYear c p c.t
    let january = List.head outcomes
    check.Near(0.0, float january.funded.outflows.taxInstalment)
    check.Within(0.01, 5000.0, float january.funded.funded.taxDeferredDistributions)
    check.Within(1.0, 3908.05, float (List.last outcomes).settlement.Value.trueUp)

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-7.10 in a year whose wages alone exceed the credit cutoff, an unplanned tax-deferred withdrawal between 59½ and 65 is limited by no cap`` () =
    // Worked December 2026 to September (2027 wages 90,000 > 86,560), retired October; Floor 5,000; the plan made with 15,000 of
    // household cash plans nothing. With the cash gone, October's 5,000 comes from the IRA, past where a cap would
    // allow (85,560 − 90,000 leaves no room); the brokerage is untouched.
    let check = Check()
    let c =
        caseWorked (persons middle F.exemplarSpouseBorn |> floorOf 5000.0) (RMT.zeroFuture ()) (RMT.monthsBetween (m 2026 12) (m 2027 9)) (m 2027 10) (fun fx ->
            F.put fx ira Stocks 300000.0
            F.put fx brokerage Stocks 300000.0
            F.putCash fx 15000.0)
    let p = planOf c
    F.putCash c.fx 0.0
    let o = liveMonth c p (m 2027 10) c.t
    check.Within(0.01, 5000.0, float o.funded.funded.taxDeferredDistributions)
    check.Near(300000.0, F.bal c.fx brokerage)

[<Fact>]
let ``REQ-MC-9.5 from 65, a month's planned part beyond its outflows is reinvested in the brokerage, raising its balance by the excess`` () =
    // Both 65 or older, Floor 1,000; IRA 1,000,000, an empty brokerage. January's planned part, 152,366.07 / 12 =
    // 12,697.17, less January's outflows goes to the brokerage.
    let check = Check()
    let c = caseAt (retirees () |> floorOf 1000.0) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    let p = planOf c
    let o = liveMonth c p (m 2027 1) c.t
    let excess = 170650.0 / 1.12 / 12.0 - float o.funded.outflows.total
    check.Within(0.5, excess, float o.funded.funded.reinvested)
    check.Within(0.5, excess, F.bal c.fx brokerage)

[<Fact>]
let ``REQ-MC-9.5 from 65, what a month lacks after household cash and its planned part comes from tax-deferred accounts up to the bracket room, then the brokerage, then Roth`` () =
    // Both 65 or older, Floor 20,000; the plan fills the bracket (no room left in January). IRA 2,000,000, brokerage
    // 1,000, Roth IRA 100,000 of contribution basis: the planned part, then the brokerage's 1,000, then Roth.
    let check = Check()
    let c =
        caseAt (retirees () |> floorOf 20000.0) (m 2027 1) (fun fx ->
            F.put fx ira Stocks 2000000.0
            F.put fx brokerage Stocks 1000.0
            F.put fx rothIra Stocks 100000.0
            F.putBasis fx rothIra 100000.0)
    let p = planOf c
    let o = liveMonth c p (m 2027 1) c.t
    let part = 170650.0 / 1.12 / 12.0
    let total = float o.funded.outflows.total
    check.Within(0.5, part, float o.funded.funded.taxDeferredDistributions)
    check.Near(1000.0, float o.funded.funded.brokerageProceeds)
    check.Within(0.5, total - part - 1000.0, 100000.0 - F.basisOf c.fx rothIra)

[<Fact>]
let ``REQ-MC-9.7 between 59½ and 65 in a marketplace year, when the brokerage and Roth are empty and the ACA room is used, tax-deferred accounts fund the month beyond the cap and the year's settled credit is zero`` () =
    // At the cap with the benchmark 420 and only the IRA: the year's distributions pass 86,560 and the credit settled
    // in December is 0.
    let check = Check()
    let c = caseAt (persons middle F.exemplarSpouseBorn |> floorOf 10000.0 |> RMT.configure (benchmark 420.0)) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    let p = planOf c
    let outcomes, _ = liveYear c p c.t
    let settled = (List.last outcomes).settlement.Value
    check.True("the year's distributions pass the cutoff", float settled.actual.acaIncome > 86560.0)
    check.Near(0.0, float settled.actual.credit)

[<Fact>]
let ``REQ-MC-9.7 before 59½ in a marketplace year, the rule-of-55 employer plan is drawn only up to the ACA room, the rest of the month's need from Roth contribution basis`` () =
    // Under 59½, separated in 2027 after turning 55 in 2025; no brokerage; 401k 200,000; Roth IRA 300,000 of basis,
    // enough for the whole year's outflows; Floor 5,000; 80,000 of interest already in the year. Nothing is planned,
    // so January's room is 85,560 − 80,000 = 5,560: the 401k gives 5,560 and Roth basis the rest of January's
    // outflows.
    let check = Check()
    let c =
        caseAt (persons under59 F.exemplarSpouseBorn |> floorOf 5000.0) (m 2027 1) (fun fx ->
            F.put fx plan401k Stocks 200000.0
            F.put fx rothIra Stocks 300000.0
            F.putBasis fx rothIra 300000.0)
    let t = c.t |> withIncome (fun i -> { i with interest = usd 80000.0 })
    let p = planAt c flat (m 2027 1) t
    let o = liveMonth c p (m 2027 1) t
    let total = float o.funded.outflows.total
    check.Within(0.5, 5560.0, float o.funded.funded.taxDeferredDistributions)
    check.Within(0.5, total - 5560.0, 300000.0 - F.basisOf c.fx rothIra)

// ---------------------------------------------------------------------------------------------
// REQ-MC-9.14 — the tax withheld from a planned withdrawal's excess and from December's RMD top-up
// ---------------------------------------------------------------------------------------------
//
// The plan is AnnualPlan.make's, its withholding share then set to an invented 0.25 so that the month's funding is
// tested apart from how the share is computed (AnnualPlan.fs and AnnualPlanEstimate.fs test that). Excess, withheld
// tax and the rest are worked from the planned part (W / 12, read from the plan, the input to the funding under test)
// and the month's outflows (read from the month's own record, as the tests above do).

// Needs AnnualPlan.Plan.withholdingShare; uncomment with the tests below.
// let private share = 0.25
//
// let private withShare (p: AP.Plan) = { p with withholdingShare = share }

[<Fact>]
let ``REQ-MC-9.14 from 65, of a month's planned part beyond its outflows, the plan's withholding share of that excess is withheld into household cash and only the rest is reinvested in the brokerage`` () =
    Assert.Fail "needs Src: AnnualPlan.Plan.withholdingShare, Funding.FundedMonth.withheld"
    // The body to switch on once Src has it (delete the line above, uncomment the lines below):
    // // Both 65 or older, Floor 1,000; IRA 1,000,000, an empty brokerage, no household cash. January's planned part
    // // W / 12 less January's outflows is the excess: a quarter of it is left in household cash, three quarters bought
    // // into the brokerage.
    // let check = Check()
    // let c = caseAt (retirees () |> floorOf 1000.0) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    // let p = planOf c |> withShare
    // let o = liveMonth c p (m 2027 1) c.t
    // let excess = w p / 12.0 - float o.funded.outflows.total
    // check.True($"January has an excess ({excess})", excess > 1000.0)
    // check.Within(0.01, share * excess, float o.funded.funded.withheld)
    // check.Within(0.01, share * excess, RMT.cash c.fx)
    // check.Within(0.01, (1.0 - share) * excess, F.bal c.fx brokerage)

[<Fact>]
let ``REQ-MC-9.14 between 59½ and 65, of a month's planned part beyond its outflows, the plan's withholding share of that excess is withheld into household cash and only the rest is reinvested in the brokerage`` () =
    Assert.Fail "needs Src: AnnualPlan.Plan.withholdingShare, Funding.FundedMonth.withheld"
    // The body to switch on once Src has it (delete the line above, uncomment the lines below):
    // // Between 59½ and 65, Floor 1,000; IRA 1,000,000, an empty brokerage. The plan, made with no household cash, takes
    // // the year's need in twelve parts; 5,000 of household cash then arrives unforeseen and meets January's outflows,
    // // so January's whole planned part is excess: a quarter of it stays in household cash (5,000 − outflows + the
    // // quarter), three quarters are bought into the brokerage.
    // let check = Check()
    // let c = caseAt (persons middle F.exemplarSpouseBorn |> floorOf 1000.0) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    // let p = planOf c |> withShare
    // F.putCash c.fx 5000.0
    // let o = liveMonth c p (m 2027 1) c.t
    // let part = w p / 12.0
    // let outflows = float o.funded.outflows.total
    // check.True($"household cash meets January's outflows ({outflows})", outflows < 5000.0 && part > 0.0)
    // check.Within(0.01, share * part, float o.funded.funded.withheld)
    // check.Within(0.01, 5000.0 - outflows + share * part, RMT.cash c.fx)
    // check.Within(0.01, (1.0 - share) * part, F.bal c.fx brokerage)

[<Fact>]
let ``REQ-MC-9.14 a month whose planned part is wholly used by its outflows withholds nothing: household cash keeps no withheld tax and nothing is reinvested`` () =
    Assert.Fail "needs Src: AnnualPlan.Plan.withholdingShare, Funding.FundedMonth.withheld"
    // The body to switch on once Src has it (delete the line above, uncomment the lines below):
    // // Both 65 or older, Floor 20,000: January's outflows exceed its planned part (W / 12), the rest drawn beyond it.
    // // Nothing is withheld, household cash stays empty and the brokerage (empty) buys nothing.
    // let check = Check()
    // let c = caseAt (retirees () |> floorOf 20000.0) (m 2027 1) (fun fx -> F.put fx ira Stocks 2000000.0)
    // let p = planOf c |> withShare
    // let o = liveMonth c p (m 2027 1) c.t
    // check.True("January's outflows exceed its planned part", float o.funded.outflows.total > w p / 12.0 && w p > 0.0)
    // check.Near(0.0, float o.funded.funded.withheld)
    // check.Near(0.0, RMT.cash c.fx)
    // check.Near(0.0, F.bal c.fx brokerage)

[<Fact>]
let ``REQ-MC-9.14 of a month's planned part that exceeds its outflows, only the excess is withheld from: the withheld tax is the share times the planned part less the outflows, not the share times the whole planned part`` () =
    Assert.Fail "needs Src: AnnualPlan.Plan.withholdingShare, Funding.FundedMonth.withheld"
    // The body to switch on once Src has it (delete the line above, uncomment the lines below):
    // // Both 65 or older, Floor 1,000; IRA 1,000,000. 1,000 of household cash arrives after the plan: it meets 1,000 of
    // // January's outflows, the planned part the rest; the excess is W / 12 − (outflows − 1,000), and a quarter of that
    // // is withheld. Household cash ends holding the withheld tax alone.
    // let check = Check()
    // let c = caseAt (retirees () |> floorOf 1000.0) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    // let p = planOf c |> withShare
    // F.putCash c.fx 1000.0
    // let o = liveMonth c p (m 2027 1) c.t
    // let outflows = float o.funded.outflows.total
    // let excess = w p / 12.0 - (outflows - 1000.0)
    // check.True($"household cash meets part of the outflows ({outflows}) and the planned part the rest", outflows > 1000.0 && excess > 0.0)
    // check.Within(0.01, share * excess, float o.funded.funded.withheld)
    // check.Within(0.01, share * excess, RMT.cash c.fx)
    // check.Within(0.01, (1.0 - share) * excess, F.bal c.fx brokerage)

[<Fact>]
let ``REQ-MC-9.14 the withheld tax is part of the month's tax-deferred distribution, not added to it: the distribution is the planned part, whatever the withholding share`` () =
    Assert.Fail "needs Src: AnnualPlan.Plan.withholdingShare, Funding.FundedMonth.withheld"
    // The body to switch on once Src has it (delete the line above, uncomment the lines below):
    // // Both 65 or older, Floor 1,000; IRA 1,000,000. January distributes its planned part W / 12 and no more: the IRA
    // // falls by W / 12, and the year's tax-deferred income rises by it.
    // let check = Check()
    // let c = caseAt (retirees () |> floorOf 1000.0) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    // let p = planOf c |> withShare
    // let o = liveMonth c p (m 2027 1) c.t
    // let part = w p / 12.0
    // check.True("something is withheld", float o.funded.funded.withheld > 0.0)
    // check.Within(0.01, part, float o.funded.funded.taxDeferredDistributions)
    // check.Within(0.01, 1000000.0 - part, F.bal c.fx ira)

[<Fact>]
let ``REQ-MC-9.14 of December's RMD top-up, the plan's withholding share is withheld into household cash and only the rest is bought into the brokerage, adding only that rest to cost basis`` () =
    Assert.Fail "needs Src: AnnualPlan.Plan.withholdingShare, Funding.FundedMonth.withheld, Rmd.TopUp.withheld"
    // The body to switch on once Src has it (delete the line above, uncomment the lines below):
    // // 2038: the primary Person (born 10 May 1990) is under 59½, so nothing is planned from tax-deferred accounts; the
    // // spouse (born 15 January 1963) reaches 75, her IRA's prior December 31 balance 2,460,000: RMD 2,460,000 / 24.6 =
    // // 100,000, all of it December's top-up. Household cash 1,000,000 funds every outflow of the year, so the brokerage
    // // (empty) only receives the top-up's rest: 75,000 of stocks, cost basis 75,000; 25,000 is withheld.
    // let check = Check()
    // let setup = persons (NodaTime.LocalDate(1990, 5, 10)) spouseEligible2025
    // let c =
    //     caseAt setup (m 2027 1) (fun fx ->
    //         F.put fx spouseIra Stocks 2460000.0
    //         F.putCash fx 1000000.0)
    // let p = planAt c flat (m 2038 1) (januaryState c 2038 1) |> withShare
    // let outcomes, _ = liveYear c p (januaryState c 2038 1)
    // let top = (List.last outcomes).december.Value.rmdTopUp
    // check.Within(0.01, 100000.0, float top.total)
    // check.Within(0.01, 25000.0, float top.withheld)
    // check.Within(0.01, 75000.0, F.bal c.fx brokerage)
    // check.Within(0.01, 75000.0, RMT.basisIn c.fx brokerage Stocks)

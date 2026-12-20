module Tests.Isolated.MonteCarlo.TaxSettlement

open Xunit
open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.SharedContracts
open Tests.Isolated.MonteCarlo.WorkingLife
open Tests.Isolated.MonteCarlo.RetirementMonth

module Exemplar = Tests.Helpers.MonteCarloExemplar
module LS = Business.FinancialServices.MonteCarlo.LifeState
module RM = Business.FinancialServices.MonteCarlo.RetirementMonth
module TS = Business.FinancialServices.MonteCarlo.TaxSettlement
module PV = Business.FinancialServices.MonteCarlo.PlanValues
module F = Tests.Isolated.MonteCarlo.Funding

// The year's tax: monthly instalments of the plan's estimate, December's settlement and true-up, the carry into
// January (REQ-MC-7.9), and the Retirement Date's year's wages (REQ-MC-7.10).
//
// On RetirementMonth.fs's harness. December's settlement is read through TaxSettlement.december (as the
// retirement month's settle step calls it) on a tax year started at the Retirement Date and given the income
// and instalments the test is about. The Retirement Date's year's wages are lived through WorkingLife.step from
// the as-of month to the month before the Retirement Date, with a young primary Person (born 10 May 1990: no
// catch-up) and the quiet 120,000 base salary (10,000 a month, effective 1 January 2026, no raise).
//
// Tax by hand, 2027, joint, both Persons under 65 (MonteCarloRules.md §1, §7.1): federal 10% of taxable income
// up to 25,600 and 12% to 104,050 over the 33,200 standard deduction; North Carolina 3.49% of AGI over 25,500.
// - 40,000 of ordinary income: federal 6,800 × 10% = 680; state 14,500 × 3.49% = 506.05; together 1,186.05.
// - 70,000: federal 2,560 + 12% × 11,200 = 3,904; state 44,500 × 3.49% = 1,553.05; together 5,457.05.
// - 86,000: federal 2,560 + 12% × 27,200 = 5,824; state 60,500 × 3.49% = 2,111.45; together 7,935.45.
// The premium tax credit for 2027 (§9): the 2026 poverty line for two, 21,640, so 400% is 86,560; from 300% to
// 400% the applicable percentage is 10.22%.

// A primary Person in the 59½–65 band (born 10 March 1966: 61 in 2027), whose tax-deferred accounts fund
// outflows first.
let private bornMar1966 = LocalDate(1966, 3, 10)

/// A tax year started at a January 2027 Retirement Date holding the given tax-deferred distributions and
/// instalments paid.
let private settledYear (fx: F.Fx) (distributions: float) (instalments: float) : TS.TaxState =
    let t = taxStart fx (m 2027 1)
    { t with
        income = { t.income with taxDeferredDistributions = usd distributions }
        instalmentsPaid = usd instalments }

let private decemberOf (fx: F.Fx) (future: Future) (t: TS.TaxState) =
    let r = retire fx future (m 2027 1) false
    r, RM.settle r None t fx.s |> orFail

// =============================================================================
// REQ-MC-7.9 — instalments
// =============================================================================

[<Fact>]
let ``REQ-MC-7.9 in a year after the Retirement Date's, each month's tax instalment is one twelfth of the tax the January plan estimated`` () =
    // A January 2028 plan estimating 12,000: 1,000 a month.
    near 1000.0 (float (TS.instalment (usd 12000.0) (m 2028 1)))

[<Fact>]
let ``REQ-MC-7.9 in the Retirement Date's year the estimate made in its month is paid in equal instalments over the months from that month to December, that month included`` () =
    // Retirement Date June 2027, estimate 7,000: June to December is seven months, 1,000 each.
    near 1000.0 (float (TS.instalment (usd 7000.0) (m 2027 6)))

[<Fact>]
let ``REQ-MC-7.9 a Retirement Date of January 1 pays its year's estimate in twelve equal instalments`` () =
    // Estimate 6,000 made in January 2027: 500 a month.
    near 500.0 (float (TS.instalment (usd 6000.0) (m 2027 1)))

[<Fact>]
let ``REQ-MC-7.9 a Retirement Date of December 1 pays its year's whole estimate as December's one instalment`` () =
    // Estimate 5,000 made in December 2027: 5,000.
    near 5000.0 (float (TS.instalment (usd 5000.0) (m 2027 12)))

[<Fact>]
let ``REQ-MC-7.9 the tax on a withdrawal the plan did not foresee raises no month's instalment and is paid in December's true-up`` () =
    // Primary 61; the Rollover IRA 100,000; nothing planned (no instalment); a 40,000 Portfolio Lump Sum in June
    // 2027 is withdrawn from the IRA. Every month's instalment stays 0, June's included; December's true-up is
    // the tax on the 40,000, 1,186.05.
    let future = zeroFuture ()
    let fx =
        buildOn (F.setup bornMar1966 |> configure (withLumpSums [ lumpSum 40000.0 (m 2027 6) Portfolio ])) future
    F.put fx F.acctRolloverIra Stocks 100000.0
    let r = retire fx future (m 2027 1) false
    let t, results = retireThrough r PV.nothingPlanned (monthsOf 2027) (taxStart fx (m 2027 1)) fx.s
    for result in results do
        near 0.0 (float result.outflows.taxInstalment)
    near 40000.0 (float t.income.taxDeferredDistributions)
    let settlement, _ = RM.settle r None t fx.s |> orFail
    near 1186.05 (float settlement.trueUp)

// =============================================================================
// REQ-MC-7.9 — December's settlement
// =============================================================================

[<Fact>]
let ``REQ-MC-7.9 when the year's actual tax exceeds the instalments paid, the difference is a December required outflow`` () =
    // Tax on 40,000 is 1,186.05; instalments paid 600: 586.05 owed, paid from household cash 1,000 → 413.95.
    let future = zeroFuture ()
    let fx = buildOn (F.setup bornMar1966) future
    F.putCash fx 1000.0
    let _, (settlement, _) = decemberOf fx future (settledYear fx 40000.0 600.0)
    near 586.05 (float settlement.trueUp)
    near 413.95 (cash fx)

[<Fact>]
let ``REQ-MC-7.9 when the instalments paid exceed the year's actual tax, the difference is refunded to household cash in December`` () =
    // Instalments paid 1,800 against 1,186.05: 613.95 refunded; household cash 1,000 → 1,613.95.
    let future = zeroFuture ()
    let fx = buildOn (F.setup bornMar1966) future
    F.putCash fx 1000.0
    let _, (settlement, _) = decemberOf fx future (settledYear fx 40000.0 1800.0)
    near -613.95 (float settlement.trueUp)
    near 1613.95 (cash fx)

[<Fact>]
let ``REQ-MC-7.9 when the year's actual tax equals the instalments paid, December's settlement pays and refunds nothing`` () =
    // Instalments paid 1,186.05: true-up 0, household cash 1,000 unchanged, nothing withdrawn.
    let future = zeroFuture ()
    let fx = buildOn (F.setup bornMar1966) future
    F.putCash fx 1000.0
    F.put fx F.acctRolloverIra Stocks 100000.0
    let _, (settlement, _) = decemberOf fx future (settledYear fx 40000.0 1186.05)
    near 0.0 (float settlement.trueUp)
    near 1000.0 (cash fx)
    near 100000.0 (F.bal fx F.acctRolloverIra)

[<Fact>]
let ``REQ-MC-7.9 a December true-up owed that household cash cannot cover is withdrawn from the next source in the age band's order`` () =
    // 1,186.05 owed, nothing paid in instalments; household cash 500 pays first, then the 59½–65 band draws the
    // tax-deferred account before the brokerage: the IRA 100,000 → 99,313.95, the brokerage 50,000 unchanged.
    let future = zeroFuture ()
    let fx = buildOn (F.setup bornMar1966) future
    F.putCash fx 500.0
    F.put fx F.acctRolloverIra Stocks 100000.0
    F.put fx F.acctBrokerage Stocks 50000.0
    decemberOf fx future (settledYear fx 40000.0 0.0) |> ignore
    near 0.0 (cash fx)
    near 99313.95 (F.bal fx F.acctRolloverIra)
    near 50000.0 (F.bal fx F.acctBrokerage)

[<Fact>]
let ``REQ-MC-7.9 the further tax arising from the withdrawals made to fund December's true-up is a required outflow of the next January`` () =
    // As above, the IRA pays 686.05 of the true-up: federal 10% and state 3.49% on it, 686.05 × 0.1349 =
    // 92.548145, carried. January 2028's required outflows are that amount alone.
    let future = zeroFuture ()
    let fx = buildOn (F.setup bornMar1966) future
    F.putCash fx 500.0
    F.put fx F.acctRolloverIra Stocks 100000.0
    let r, (settlement, next) = decemberOf fx future (settledYear fx 40000.0 0.0)
    near 92.548145 (float settlement.carriedToJanuary)
    let out = outflowsIn r (m 2028 1) PV.nothingPlanned next
    near 92.548145 (float out.carriedIn)
    near 92.548145 (float out.total)

[<Fact>]
let ``REQ-MC-7.9 the premium tax credit lost through the withdrawals made to fund December's true-up is a required outflow of the next January`` () =
    // Both Persons on the marketplace all year at a 2,000 monthly benchmark (24,000). Distributions 86,000
    // (397% of the poverty line): credit 24,000 − 10.22% × 86,000 = 15,210.80, all of it advanced. Instalments
    // 6,935.45 against the tax of 7,935.45: 1,000 owed, drawn from the IRA, which takes income to 87,000, over
    // 400% (86,560): the whole credit is lost (15,210.80) and the further tax is 1,000 × (12% + 3.49%) = 154.90.
    // January 2028 carries 15,365.70.
    let future = zeroFuture ()
    let fx = buildOn (F.setup bornMar1966) future
    F.put fx F.acctRolloverIra Stocks 100000.0
    let t =
        { settledYear fx 86000.0 6935.45 with
            marketplaceBenchmark = List.replicate 12 (usd 2000.0)
            creditAdvanced = usd 15210.8 }
    let r, (settlement, next) = decemberOf fx future t
    near 1000.0 (float settlement.trueUp)
    near 15210.8 (float (settlement.actual.credit - settlement.after.credit))
    near 15365.7 (float settlement.carriedToJanuary)
    near 15365.7 (float (outflowsIn r (m 2028 1) PV.nothingPlanned next).carriedIn)

[<Fact>]
let ``REQ-MC-7.9 the amount carried into January is charged in that January alone and in no later month`` () =
    // As above: 92.548145 carried. January 2028 funds it from the IRA (99,313.95 → 99,221.401855) and the state
    // after January carries nothing more; February 2028 charges nothing and the IRA stays 99,221.401855.
    let future = zeroFuture ()
    let fx = buildOn (F.setup bornMar1966) future
    F.putCash fx 500.0
    F.put fx F.acctRolloverIra Stocks 100000.0
    let r, (_, next) = decemberOf fx future (settledYear fx 40000.0 0.0)
    let january, afterJanuary = RM.fundStep r (m 2028 1) PV.nothingPlanned next fx.s |> orFail
    near 92.548145 (float january.outflows.carriedIn)
    near 99221.401855 (F.bal fx F.acctRolloverIra)
    near 0.0 (float afterJanuary.carriedToJanuary)
    let february, _ = RM.fundStep r (m 2028 2) PV.nothingPlanned afterJanuary fx.s |> orFail
    near 0.0 (float february.outflows.carriedIn)
    near 0.0 (float february.outflows.total)
    near 99221.401855 (F.bal fx F.acctRolloverIra)

[<Fact>]
let ``REQ-MC-7.9 a negative amount carried into January, tax that December's withdrawals lowered, is refunded to household cash in January and charged as no outflow`` () =
    // A tax state for 2028 carrying −100 into January, household cash 0, nothing else charged: January 2028's
    // required outflows are 0 and household cash rises to 100; nothing is withdrawn.
    let future = zeroFuture ()
    let fx = buildOn (F.setup bornMar1966) future
    F.put fx F.acctRolloverIra Stocks 100000.0
    let r, (_, next) = decemberOf fx future (settledYear fx 0.0 0.0)
    let january, _ = RM.fundStep r (m 2028 1) PV.nothingPlanned { next with carriedToJanuary = usd -100.0 } fx.s |> orFail
    near 0.0 (float january.outflows.total)
    near 100.0 (cash fx)
    near 100000.0 (F.bal fx F.acctRolloverIra)

[<Fact>]
let ``REQ-MC-7.7 a capital loss beyond the year's limit is carried into the next year's tax as its capital loss carryforward`` () =
    // 2027: interest 50,000 and a long-term loss of 10,000, no carryforward configured. The year deducts 3,000
    // (the limit) from ordinary income; the 7,000 left is the 2028 tax state's capital loss carryforward.
    let future = zeroFuture ()
    let fx = buildOn (F.setup bornMar1966) future
    F.putCash fx 100000.0
    let t = taxStart fx (m 2027 1)
    let t =
        { t with
            income =
                { t.income with
                    interest = usd 50000.0
                    longTermGains = usd -10000.0 } }
    let _, (_, next) = decemberOf fx future t
    near 7000.0 (float next.carriedTax.capitalLossCarryforward)

[<Fact>]
let ``REQ-MC-7.9 an amount still carried when the Life reaches the Horizon is never charged and does not make the Life bankrupt`` () =
    let check = Check()
    // A Retirement Life (Rescale.fs's harness, not rescaled) of a primary Person born 20 December 1968, the Horizon at
    // 61 (20 December 2029, so the Life's last month is December 2029), retiring January 2029 (60, in the 59½–65 band
    // all year: the Rollover IRA funds outflows first). The Rollover IRA's 42,540.76 of stocks is the only money; a
    // price-indexed Floor of 3,000 a month. Prices are flat to December 2028 and rise 2% a month from January 2029,
    // which the plan (on the flat path) does not foresee: the year's withdrawals exceed the plan's, December's
    // true-up is owed and, household cash being empty, drawn from the IRA, and the further tax on that draw, at
    // 10% federal and 3.49% state, is carried towards January 2030, after the Horizon. The IRA then holds less
    // than the amount carried, so charging it would leave the Life short; the Life ends in December 2029,
    // not bankrupt, with the amount never charged.
    let x =
        F.setup (LocalDate(1968, 12, 20))
        |> Rescale.horizon 61 (m 2029 6)
        |> configure (withFloor [ pricedLine "Example groceries" 3000.0 ])
    let f = zeroFuture ()
    let future = { f with inflation = Array.init f.months (fun i -> if i >= at 2029 1 then 0.02 else 0.0) }
    let c = Rescale.lifeCase x future (m 2029 1) (fun fx -> F.put fx F.acctRolloverIra Stocks 42540.763437)
    let t = Rescale.trace c Unrescaled
    let last = List.last t.months
    check.True("the Life's last month is the Horizon's, December 2029", (last.month = m 2029 12))
    let settled = last.outcome.settlement.Value
    let drawn = float settled.funded.Value.taxDeferredDistributions
    check.True("December's true-up is drawn from the IRA", drawn > 0.0)
    check.Near(drawn * 0.1349, float settled.carriedToJanuary)
    let outcome, s = Rescale.liveWith (Rescale.inputs c) c Unrescaled
    let left = Rescale.balIn c s F.acctRolloverIra + Rescale.cashIn s
    check.True("what is left is less than the amount carried", left < float settled.carriedToJanuary)
    check.True("the Life is not bankrupt", outcome.bankruptcy.IsNone)

// =============================================================================
// REQ-MC-7.10 — the Retirement Date's year's wages
// =============================================================================

let private young () = F.setup young

/// Lives the working months from the as-of month (December 2026) to the month before the Retirement Date.
let private workTo (fx: F.Fx) (future: Future) (retirementDate: Month.Month) =
    work fx future (monthsBetween (m 2026 12) (retirementDate |> Month.addMonths -1)) |> ignore

let private hsaMonthly (amount: float) (c: Configuration) =
    c
    |> withAccount
        F.acctHsa
        (fun a ->
            { a with
                monthlyContribution =
                    Some
                        { amountToday = today amount
                          indexation = FixedNominal } })

let private bonusIn (paidMonth: int) (c: Configuration) =
    c
    |> withEmployment (fun e ->
        { e with
            bonus =
                Some
                    { percentOfPriorYearBase = 0.15
                      paidMonth = paidMonth } })

let private grantVesting (vesting: LocalDate) (c: Configuration) =
    c
    |> withEmployment (fun e ->
        { e with
            grants =
                Some
                    { outstanding =
                        [ { grantDate = LocalDate(2025, 3, 15)
                            valueOnAsOf = usd 30000.0
                            vestingDate = vesting } ]
                      annual = None } })

let private wagesAt (setup: F.Setup) (retirementDate: Month.Month) : float =
    let future = zeroFuture ()
    let fx = buildOn setup future
    workTo fx future retirementDate
    float (taxStart fx retirementDate).income.wages

[<Fact>]
let ``REQ-MC-7.10 the Retirement Date's year's salary wages are the base salary of that year's months before the Retirement Date less its employee pre-tax plan contributions, and no salary from the Retirement Date on`` () =
    // 6% pre-tax; Retirement Date May 2027: January to April, 4 × 10,000 × 0.94 = 37,600. May and June from the
    // Retirement Date add nothing: still 37,600.
    let future = zeroFuture ()
    let fx = buildOn (young () |> configure (withPlan (fun p -> { p with pretaxDeferralPercent = 0.06 }))) future
    workTo fx future (m 2027 5)
    let t = taxStart fx (m 2027 5)
    near 37600.0 (float t.income.wages)
    let r = retire fx future (m 2027 5) false
    let t', _ = retireThrough r PV.nothingPlanned [ m 2027 5; m 2027 6 ] t fx.s
    near 37600.0 (float t'.income.wages)

[<Fact>]
let ``REQ-MC-7.10 employee Roth plan contributions do not lower the Retirement Date's year's wages`` () =
    // 5% Roth deferral, Retirement Date May 2027: 4 × 10,000 = 40,000.
    near 40000.0 (wagesAt (young () |> configure (withPlan (fun p -> { p with rothDeferralPercent = 0.05 }))) (m 2027 5))

[<Fact>]
let ``REQ-MC-7.10 contributions to the primary Person's own HSA before the Retirement Date lower that year's wages by their amount`` () =
    // 500 a month to the primary Person's HSA, Retirement Date May 2027: 40,000 − 4 × 500 = 38,000.
    near 38000.0 (wagesAt (young () |> configure (hsaMonthly 500.0)) (m 2027 5))

[<Fact>]
let ``REQ-MC-7.10 contributions to a spouse's HSA do not lower the Retirement Date's year's wages`` () =
    // The HSA the spouse's, 500 a month to it: 40,000.
    near 40000.0 (wagesAt (young () |> withHsaOwner Exemplar.spouseName |> configure (hsaMonthly 500.0)) (m 2027 5))

[<Fact>]
let ``REQ-MC-7.10 the bonus and vesting proceeds paid in the Retirement Date's year count in full in that year's wages`` () =
    // A March bonus of 15% of 2026's 120,000 (18,000) and a 30,000 grant vesting 15 March 2027 (the stock index
    // flat), Retirement Date May 2027: 40,000 + 18,000 + 30,000 = 88,000.
    near 88000.0 (wagesAt (young () |> configure (bonusIn 3 >> grantVesting (LocalDate(2027, 3, 15)))) (m 2027 5))

[<Fact>]
let ``REQ-MC-7.10 no salary, bonus or vesting proceeds paid in a year before the Retirement Date's year count in the Retirement Date's year's wages`` () =
    // December 2026 pays 10,000 of salary, an 18,000 bonus and a 30,000 vesting (20 December 2026); Retirement
    // Date February 2027: only January 2027's 10,000.
    near 10000.0 (wagesAt (young () |> configure (bonusIn 12 >> grantVesting (LocalDate(2026, 12, 20)))) (m 2027 2))

/// Retirement Date May 2027 after four working months (wages 40,000); stocks 100,000 in the brokerage with a
/// 0.2% yield and household cash 10,000, in a Future whose returns are the months given.
let private mayRetirement (returnMonths: int list) =
    let future = { zeroFuture () with stockYield = 0.002 }
    for k in returnMonths do
        future.stockTotal[k] <- 0.002
        future.cash[k] <- 0.004
    let fx = buildOn (young ()) future
    F.put fx F.acctBrokerage Stocks 100000.0
    F.putCash fx 10000.0
    workTo fx future (m 2027 5)
    let r = retire fx future (m 2027 5) false
    fx, r

[<Fact>]
let ``REQ-MC-7.10 the Retirement Date's year's taxed income is its wages plus its investment income from the Retirement Date on`` () =
    // Returns in May 2027 only: 200 of dividends and 40 of interest. AGI 40,000 + 200 + 40 = 40,240.
    let fx, r = mayRetirement [ at 2027 5 ]
    let t, _ = retireThrough r PV.nothingPlanned [ m 2027 5 ] (taxStart fx (m 2027 5)) fx.s
    near 40240.0 (float (TS.yearTax r.settings t |> orFail).result.adjustedGrossIncome)

[<Fact>]
let ``REQ-MC-7.10 brokerage income and cash interest earned in the Retirement Date's year before the Retirement Date are not in that year's taxed income`` () =
    // Returns January to April 2027 only (each month 200 of yield reinvested and 40 of interest): at the May
    // Retirement Date the year holds no dividends or interest, and its AGI is the wages, 40,000.
    let fx, r = mayRetirement [ at 2027 1 .. at 2027 4 ]
    let t = taxStart fx (m 2027 5)
    near 0.0 (float t.income.qualifiedDividends)
    near 0.0 (float t.income.interest)
    near 40000.0 (float (TS.yearTax r.settings t |> orFail).result.adjustedGrossIncome)

[<Fact>]
let ``REQ-MC-7.10 the Retirement Date's year's ACA income includes its wages, so wages alone above the credit's upper limit leave that year with no premium tax credit`` () =
    // Retirement Date November 2027: wages 10 × 10,000 = 100,000, above 400% of the poverty line (86,560). On
    // the marketplace in November and December at 2,000 a month: ACA income 100,000, credit 0.
    let future = zeroFuture ()
    let fx = buildOn (young ()) future
    workTo fx future (m 2027 11)
    let r = retire fx future (m 2027 11) false
    let t = { taxStart fx (m 2027 11) with marketplaceBenchmark = [ usd 2000.0; usd 2000.0 ] }
    let year = TS.yearTax r.settings t |> orFail
    near 100000.0 (float year.acaIncome)
    near 0.0 (float year.credit)

[<Fact>]
let ``REQ-MC-7.10 the Retirement Date's year's Medicare income is its wages plus its investment income from the Retirement Date on`` () =
    // As the taxed-income case: 40,000 + 200 + 40 = 40,240.
    let fx, r = mayRetirement [ at 2027 5 ]
    let t, _ = retireThrough r PV.nothingPlanned [ m 2027 5 ] (taxStart fx (m 2027 5)) fx.s
    near 40240.0 (float (TS.yearTax r.settings t |> orFail).medicareIncome)

/// Wages 40,000 (Retirement Date May 2027) and 30,000 of tax-deferred distributions after it.
let private wagesAndDistributions () =
    let future = zeroFuture ()
    let fx = buildOn (young ()) future
    workTo fx future (m 2027 5)
    let r = retire fx future (m 2027 5) false
    let t = taxStart fx (m 2027 5)
    let t = { t with income = { t.income with taxDeferredDistributions = usd 30000.0 } }
    TS.yearTax r.settings t |> orFail

[<Fact>]
let ``REQ-MC-7.10 the tax the Life pays for the Retirement Date's year is the year's whole tax less the tax on its wages alone`` () =
    // Whole year 70,000: 5,457.05; wages alone 40,000: 1,186.05. The Life pays 4,271.00.
    near 4271.0 (float (wagesAndDistributions ()).lifeTax)

[<Fact>]
let ``REQ-MC-7.10 the tax on the wages alone is the federal and state income tax on them as the year's only income, with the full standard deductions`` () =
    // 40,000 as the only income: 680 + 506.05 = 1,186.05, the distributions not counted.
    near 1186.05 (float (wagesAndDistributions ()).wagesAloneTax)

[<Fact>]
let ``REQ-MC-7.10 a Retirement Date of January 1 has no wages for its year, and the Life pays that year's whole tax`` () =
    // December 2026 worked; Retirement Date January 2027: wages 0, no wages-alone tax, and with 40,000 of
    // distributions the Life pays the whole 1,186.05.
    let future = zeroFuture ()
    let fx = buildOn (young ()) future
    workTo fx future (m 2027 1)
    let r = retire fx future (m 2027 1) false
    let t = taxStart fx (m 2027 1)
    near 0.0 (float t.income.wages)
    let year = TS.yearTax r.settings { t with income = { t.income with taxDeferredDistributions = usd 40000.0 } } |> orFail
    near 0.0 (float year.wagesAloneTax)
    near 1186.05 (float year.lifeTax)

[<Fact>]
let ``REQ-MC-7.10 when the Retirement Date is in the as-of year, the months of that year before the as-of date add the configured monthly salary to its wages`` () =
    // As of 15 December 2026, Retirement Date December 2026: January to November 2026 at the configured 120,000
    // a year, 11 × 10,000 = 110,000.
    let fx = buildOn (young ()) (zeroFuture ())
    near 110000.0 (float (taxStart fx (m 2026 12)).income.wages)

[<Fact>]
let ``REQ-MC-7.10 when the Retirement Date is in the as-of year, a configured bonus whose paid month is before the as-of date counts in that year's wages`` () =
    // A March bonus of 15% of 2025's base (120,000, the configured amount before its effective date): 18,000.
    // 110,000 + 18,000 = 128,000.
    let fx = buildOn (young () |> configure (bonusIn 3)) (zeroFuture ())
    near 128000.0 (float (taxStart fx (m 2026 12)).income.wages)

// =============================================================================
// Carried here from earlier slices
// =============================================================================

[<Fact>]
let ``REQ-MC-7.7 the income of every month in a calendar year is taxed together on the year's total, not month by month`` () =
    // (From slice 4.) Primary 61, the IRA 100,000; Portfolio Lump Sums of 20,000 in June and November 2027 are
    // withdrawn from it. Each month's 20,000 alone is under the 33,200 deduction; the year's 40,000 together is
    // taxed 1,186.05.
    let future = zeroFuture ()
    let fx =
        buildOn
            (F.setup bornMar1966
             |> configure (withLumpSums [ lumpSum 20000.0 (m 2027 6) Portfolio; lumpSum 20000.0 (m 2027 11) Portfolio ]))
            future
    F.put fx F.acctRolloverIra Stocks 100000.0
    let r = retire fx future (m 2027 1) false
    let t, _ = retireThrough r PV.nothingPlanned (monthsOf 2027) (taxStart fx (m 2027 1)) fx.s
    let settlement, _ = RM.settle r None t fx.s |> orFail
    near 1186.05 (float settlement.actual.result.totalTax)

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 the standard deduction grows by the additional 65-or-older amount for each spouse 65 or older by year end`` () =
    // (From slice 4.) 2027, 60,000 of distributions. Primary born 10 March 1962 (65 in 2027). A spouse born
    // 1 January 1963 attains 65 the day before her birthday, 31 December 2027, so counts: 33,200 + 2 × 1,700 +
    // 2 × 6,000 senior deduction = 48,600. A spouse born 2 January 1963 attains it on 1 January 2028: 33,200 +
    // 1,700 + 6,000 = 40,900.
    let deductions (spouseBorn: LocalDate) =
        let future = zeroFuture ()
        let fx = buildOn (F.setup (LocalDate(1962, 3, 10)) |> F.withSpouse spouseBorn) future
        let r = retire fx future (m 2027 1) false
        let t = settledYear fx 60000.0 0.0
        float (TS.yearTax r.settings t |> orFail).result.deductions
    near 48600.0 (deductions (LocalDate(1963, 1, 1)))
    near 40900.0 (deductions (LocalDate(1963, 1, 2)))

/// The primary Person's earnings record at a Retirement Date after living to it.
let private recordAt (setup: F.Setup) (retirementDate: Month.Month) : Map<int, float<usd>> =
    let future = zeroFuture ()
    let fx = buildOn setup future
    workTo fx future retirementDate
    let r = retire fx future retirementDate false
    RM.primaryEarningsRecord fx.ctx r.settings.valueOf retirementDate fx.s |> orFail

[<Fact>]
let ``REQ-MC-3.19 REQ-MC-7.10 earnings for the Retirement Date's year equal the REQ-MC-7.10 wages paid before the Retirement Date with the employee's pre-tax plan deferrals from salary and bonus added back`` () =
    let check = Check()
    // Retirement Date May 2027: salary 40,000 less 6% pre-tax (2,400) and 4 × 500 to the primary Person's HSA (2,000),
    // plus an 18,000 March bonus less 10% of it pre-tax (1,800) and a 30,000 March vesting: REQ-MC-7.10 wages 81,800.
    // With the 2,400 and 1,800 added back (F4-7): 86,000, under the wage base.
    let setup =
        young ()
        |> configure (
            withPlan (fun p -> { p with pretaxDeferralPercent = 0.06; bonusDeferralPercent = 0.10 })
            >> hsaMonthly 500.0
            >> bonusIn 3
            >> grantVesting (LocalDate(2027, 3, 15))
        )
    check.Near(81800.0, wagesAt setup (m 2027 5))
    check.Near(86000.0, float (recordAt setup (m 2027 5)).[2027])

[<Fact>]
let ``REQ-MC-3.19 REQ-MC-7.10 while the Retirement Date's year wages are below the wage base, raising the pre-tax deferral percentage leaves that year's earnings unchanged`` () =
    let check = Check()
    // Retirement Date May 2027: 6% and 10% both record 40,000 (the deferrals added back, F4-7), while the REQ-MC-7.10
    // wages fall from 37,600 to 36,000.
    let setupAt (percent: float) = young () |> configure (withPlan (fun p -> { p with pretaxDeferralPercent = percent }))
    let at (percent: float) = float (recordAt (setupAt percent) (m 2027 5)).[2027]
    check.Near(1600.0, wagesAt (setupAt 0.06) (m 2027 5) - wagesAt (setupAt 0.10) (m 2027 5))
    check.Near(40000.0, at 0.06)
    check.Near(40000.0, at 0.10)

[<Fact>]
let ``REQ-MC-3.19 REQ-MC-7.10 a Retirement Date of January 1 records zero earnings for its year`` () =
    // (From slice 5.) December 2026 worked; Retirement Date January 2027: 2027 records 0.
    near 0.0 (float (recordAt (young ()) (m 2027 1)).[2027])

[<Fact>]
let ``REQ-MC-3.19 the spouse's record is used exactly as configured, with zero earnings for the as-of year and every later year`` () =
    // (From slice 5.) A spouse born 15 June 1963 (60 in 2023, eligible in 2025) whose configured record is 42,000
    // in 2024 alone, a year after her indexing year, so not indexed: AIME 42,000 / 420 = 100; PIA 90% × 100 =
    // 90.00. Any earnings added for 2026 on would raise it.
    let spouseRecord (c: Configuration) =
        let ss = c.socialSecurity
        { c with socialSecurity = { ss with spouse = { ss.spouse with earningsRecord = Map.ofList [ 2024, usd 42000.0 ] } } }
    let future = zeroFuture ()
    let fx = buildOn (young () |> F.withSpouse (LocalDate(1963, 6, 15)) |> configure spouseRecord) future
    let r = retire fx future (m 2027 1) false
    near 90.0 (float r.spouseEntitlement.piaAtEligibility)

[<Fact>]
let ``REQ-MC-3.19 a bonus paid before the Retirement Date adds its pre-tax deferral back into that year's earnings`` () =
    let check = Check()
    // Retirement Date May 2027, no salary deferral: salary 40,000 and an 18,000 March bonus, 20% of it (3,600) deferred
    // pre-tax. REQ-MC-7.10 wages 54,400; the earnings record 58,000, as with no bonus deferral.
    let setupAt (bonusPercent: float) =
        young () |> configure (withPlan (fun p -> { p with pretaxDeferralPercent = 0.0; bonusDeferralPercent = bonusPercent }) >> bonusIn 3)
    check.Near(54400.0, wagesAt (setupAt 0.20) (m 2027 5))
    check.Near(58000.0, float (recordAt (setupAt 0.20) (m 2027 5)).[2027])
    check.Near(58000.0, float (recordAt (setupAt 0.0) (m 2027 5)).[2027])

[<Fact>]
let ``REQ-MC-3.19 HSA contributions are not added back: while the Retirement Date's year's earnings are below the wage base, raising the HSA contribution lowers them by exactly the extra contribution`` () =
    let check = Check()
    // Retirement Date May 2027: 500 a month to the primary Person's HSA records 40,000 − 2,000 = 38,000; 700 a month
    // records 40,000 − 2,800 = 37,200: lower by the extra 4 × 200 = 800.
    let at (monthly: float) = float (recordAt (young () |> configure (hsaMonthly monthly)) (m 2027 5)).[2027]
    check.Near(38000.0, at 500.0)
    check.Near(800.0, at 500.0 - at 700.0)

[<Fact>]
let ``REQ-MC-3.19 a Retirement Date's year whose wages are below the wage base but exceed it with the pre-tax deferrals added back records earnings of exactly the wage base`` () =
    let check = Check()
    // Retirement Date December 2027: salary January to November 110,000 with 20% deferred pre-tax (22,000), an 18,000
    // March bonus and an 80,000 March vesting. REQ-MC-7.10 wages 110,000 − 22,000 + 18,000 + 80,000 = 186,000, below
    // 2027's wage base of 192,300 (MonteCarloRules.md, socialSecurity.wageBase); with the 22,000 added back 208,000,
    // above it: the record holds 192,300.
    let vesting80k (c: Configuration) =
        c
        |> withEmployment (fun e ->
            { e with
                grants =
                    Some
                        { outstanding =
                            [ { grantDate = LocalDate(2025, 3, 15)
                                valueOnAsOf = usd 80000.0
                                vestingDate = LocalDate(2027, 3, 15) } ]
                          annual = None } })
    let setup = young () |> configure (withPlan (fun p -> { p with pretaxDeferralPercent = 0.20 }) >> bonusIn 3 >> vesting80k)
    check.Near(186000.0, wagesAt setup (m 2027 12))
    check.Near(192300.0, float (recordAt setup (m 2027 12)).[2027])

[<Fact>]
let ``REQ-MC-3.19 REQ-MC-7.10 adding the pre-tax deferrals back to the earnings record leaves the Retirement Date's year's REQ-MC-7.10 taxable wages net of those deferrals, unchanged`` () =
    let check = Check()
    // Retirement Date May 2027, 6% pre-tax: the REQ-MC-7.10 wages are 40,000 − 2,400 = 37,600, at the Retirement Date
    // and still in the year's taxed income at December's settlement; the earnings record 40,000.
    let setup = young () |> configure (withPlan (fun p -> { p with pretaxDeferralPercent = 0.06 }))
    check.Near(37600.0, wagesAt setup (m 2027 5))
    let future = zeroFuture ()
    let fx = buildOn setup future
    workTo fx future (m 2027 5)
    let t = taxStart fx (m 2027 5)
    let r = retire fx future (m 2027 5) false
    let months = monthsBetween (m 2027 5) (m 2027 12)
    let t', _ = retireThrough r PV.nothingPlanned months t fx.s
    check.Near(37600.0, float t'.income.wages)
    check.Near(40000.0, float (RM.primaryEarningsRecord fx.ctx r.settings.valueOf (m 2027 5) fx.s |> orFail).[2027])

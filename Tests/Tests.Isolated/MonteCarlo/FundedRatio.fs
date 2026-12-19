module Tests.Isolated.MonteCarlo.FundedRatio

// The Funded Ratio (§1, recorded by REQ-MC-11.1): FundedRatio.compute on invented schedules, levels and rates, and the
// month-end ratios a Retirement Life records (Life.traceRetirement on Rescale.fs's harness). Expected figures are worked
// beside each test from §1's arithmetic: the nominal rate (1 + real)(1 + expected inflation) − 1 applied monthly as
// (1 + rate)^(1/12) − 1; prices grow monthly at (1 + expected inflation)^(1/12); healthcare at that times
// (1 + medical trend)^(1/12); a benefit before entitlement at ((1 + inflation)(1 + real-wage differential))^(1/12).
// Each sum is taken term by term over the months after the month measured, never by the code under test.
//
// The Life-level tests start with household cash only; the Portfolio the ratio divides is summed by hand from the
// Life's state after the month measured (the Life cut there by historyEnds, which changes nothing before it), each
// tax-deferred balance less 15%. Configuration (exemplar): real discount rate 2%, tax rate on withdrawal 15%, K = 1; medical trend
// 4.5% (rules data default).

open System
open Xunit
open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Tests.Isolated.MonteCarlo.WorkingLife
open Tests.Isolated.MonteCarlo.Rescale

module LS = Business.FinancialServices.MonteCarlo.LifeState
module FR = Business.FinancialServices.MonteCarlo.FundedRatio
module RM = Business.FinancialServices.MonteCarlo.RetirementMonth
module F = Tests.Isolated.MonteCarlo.Funding
module RMT = Tests.Isolated.MonteCarlo.RetirementMonth

// ---------------------------------------------------------------------------------------------
// Harness (also used by RetirementLife.fs and ReplayLife.fs)
// ---------------------------------------------------------------------------------------------

let monthly (annual: float) = Math.Pow(1.0 + annual, 1.0 / 12.0) - 1.0

/// A schedule from January 2027 of the months given: price-indexed amounts in today's dollars, fixed nominal amounts,
/// and Social Security's payable fraction.
let scheduleOf (priced: float list) (fixedNominal: float list) (payable: float list) : FR.Schedule =
    let first = m 2027 1
    { first = first
      last = first |> Month.addMonths (priced.Length - 1)
      priceIndexedToday = priced |> List.map today |> Array.ofList
      fixedNominal = fixedNominal |> List.map usd |> Array.ofList
      payableFraction = payable |> Array.ofList }

let noSocialSecurity (n: int) = List.replicate n 0.0

let levelsOf (prices: float) (healthcare: float) (ss: FR.SocialSecurityLevel list) : FR.Levels =
    { prices = prices * 1.0<usd/usdToday>
      healthcare = usd healthcare
      socialSecurity = ss }

let ratioOf (v: FR.Value) = FR.toFloat v

/// The Portfolio with each tax-deferred balance (employer plans and IRAs) reduced by 15%, summed from the state.
let weightedPortfolio (c: LifeCase) (s: LS.LifeState) : float =
    let accounts = c.fx.ctx.runTables.accounts
    let mutable total = float (LS.householdCash s)
    for a in accounts do
        let balance = float (LS.accountBalance a.index s)
        match a.kind with
        | EmployerPlan
        | Ira -> total <- total + 0.85 * balance
        | _ -> total <- total + balance
    total

/// The Funded Ratio a Life records at the end of the month given and its Portfolio then (tax-deferred balances less
/// 15%), summed from the Life's state: the Life lived to that month and no further.
let ratioAt (i: Life.RetirementInputs) (c: LifeCase) (pair: TestedPair) (month: Month.Month) : FR.Value * float =
    let cut = { i with historyEnds = Some month }
    let traced = traceWith cut c pair
    let record = traced.months |> List.last
    Assert.Equal(month, record.month)
    let _, s = liveWith cut c pair
    record.fundedRatio, weightedPortfolio c s

/// Σ over j = 1 … n of x^j.
let geometric (x: float) (n: int) = [ 1..n ] |> List.sumBy (fun j -> Math.Pow(x, float j))

/// The default Life (primary Person born 15 January 1970, Horizon 15 January 2030, last month January 2030), retiring
/// January 2027 with household cash only; nothing else charged unless the configuration says.
let cashLife (configure: Configuration -> Configuration) (future: Future) (cash: float) =
    lifeCase (lifeHousehold () |> RMT.configure configure) future (m 2027 1) (fun fx -> F.putCash fx cash)

// From the end of January 2027 to the Horizon: February 2027 to January 2030, 36 months.
let monthsAfterJanuary2027 = 36

// ---------------------------------------------------------------------------------------------

[<Fact>]
let ``REQ-MC-11.1 the Funded Ratio's Portfolio counts each tax-deferred balance reduced by the configured tax rate on withdrawal and every other balance, the HSA included, at face value`` () =
    let check = Check()
    let c =
        lifeCase (lifeHousehold ()) (zeroFuture ()) (m 2027 1) (fun fx ->
            F.putCash fx 10000.0
            F.put fx F.acctBrokerage Stocks 20000.0
            F.put fx F.acctRolloverIra Stocks 40000.0
            F.put fx F.acct401k Bonds 10000.0
            F.put fx F.acctRothIra Stocks 5000.0
            F.put fx F.acctHsa Cash 3000.0)
    let s = LS.ofSnapshot c.fx.ctx.layout c.snapshot
    let rate = (configuration c.fx.ctx.household).test.withdrawalTaxRate
    check.Near(0.15, rate)
    // 10,000 + 20,000 + (40,000 + 10,000) × 0.85 + 5,000 + 3,000 = 80,500.
    let assets = FR.assets rate s
    check.Near(80500.0, float assets)
    // Over one later month's flow of 1,000 at zero rates: 80.5.
    let a = FR.annuities (FR.rates 0.0 0.0 0.0 0.0) (scheduleOf [ 0.0; 0.0 ] [ 0.0; 1000.0 ] (noSocialSecurity 2))
    check.Near(80.5, ratioOf (FR.compute a (m 2027 1) (levelsOf 1.0 0.0 []) assets))

[<Fact>]
let ``REQ-MC-11.1 the Funded Ratio discounts each month's flow at the nominal rate (1 + real discount rate)(1 + expected inflation) − 1 applied monthly as (1 + rate)^(1/12) − 1`` () =
    let check = Check()
    // Real 2%, expected inflation 3%: nominal 1.02 × 1.03 − 1 = 5.06%; monthly d = 1.0506^(1/12) − 1. Two fixed flows of
    // 1,000 in the two months after January: PV = 1,000 / (1 + d) + 1,000 / (1 + d)².
    let d = Math.Pow(1.0506, 1.0 / 12.0) - 1.0
    let pv = 1000.0 / (1.0 + d) + 1000.0 / Math.Pow(1.0 + d, 2.0)
    let a = FR.annuities (FR.rates 0.03 0.02 0.0 0.0) (scheduleOf [ 0.0; 0.0; 0.0 ] [ 0.0; 1000.0; 1000.0 ] (noSocialSecurity 3))
    check.Near(pv, float (FR.presentValue a (m 2027 1) (levelsOf 1.0 0.0 [])))
    check.Near(10000.0 / pv, ratioOf (FR.compute a (m 2027 1) (levelsOf 1.0 0.0 []) (usd 10000.0)))

[<Fact>]
let ``REQ-MC-11.1 the Funded Ratio measured at a month's end counts the flows of the months after it and not that month's own`` () =
    let check = Check()
    // Fixed flows of 500, 1,000 and 2,000 in January, February and March; zero rates; assets 6,000.
    let a = FR.annuities (FR.rates 0.0 0.0 0.0 0.0) (scheduleOf [ 0.0; 0.0; 0.0 ] [ 500.0; 1000.0; 2000.0 ] (noSocialSecurity 3))
    // At January's end: 1,000 + 2,000 = 3,000 (not 3,500), ratio 2. At February's end: 2,000, ratio 3.
    check.Near(2.0, ratioOf (FR.compute a (m 2027 1) (levelsOf 1.0 0.0 []) (usd 6000.0)))
    check.Near(3.0, ratioOf (FR.compute a (m 2027 2) (levelsOf 1.0 0.0 []) (usd 6000.0)))

[<Fact>]
let ``REQ-MC-11.1 the Funded Ratio counts no flow for a month beginning on or after the Horizon birthday`` () =
    let check = Check()
    // The Horizon birthday is 15 January 2030: January 2030 begins before it, February 2030 after. A fixed Floor Line
    // of 1,000 a month from the Retirement Date (January 2027). Zero rates.
    let c = cashLife (RMT.withFloor [ RMT.fixedLine "Example groceries" 1000.0 ]) (zeroFuture ()) 100000.0
    let schedule = FR.scheduleFor c.fx.ctx (m 2027 1)
    check.True("the schedule ends with January 2030", (schedule.last = m 2030 1))
    check.Int(37, schedule.fixedNominal.Length)
    let a = FR.annuities (FR.rates 0.0 0.0 0.0 0.0) schedule
    // At December 2029's end only January 2030's 1,000 is left; at January 2030's end nothing.
    check.Near(1000.0, float (FR.presentValue a (m 2029 12) (levelsOf 1.0 0.0 [])))
    check.Near(0.0, float (FR.presentValue a (m 2030 1) (levelsOf 1.0 0.0 [])))

[<Fact>]
let ``REQ-MC-11.1 a price-indexed Floor Line enters the Funded Ratio at its level in the Life that month and grows at the Assumption Set's expected inflation, whatever the Future's later inflation`` () =
    let check = Check()
    // A price-indexed Floor Line of 1,000 today. December 2026's inflation 1%, January 2027's 0.5%: the line's level
    // in January 2027 is 1,000 × 1.01 × 1.005 = 1,015.05. Future A has no inflation after; Future B 1% every month from
    // February 2027. Judged at expected inflation 3% (real 2%): g = 1.03^(1/12), d = (1.02 × 1.03)^(1/12) − 1.
    let futureWith (later: float) =
        let f = zeroFuture ()
        { f with inflation = Array.init f.months (fun i -> if i = 0 then 0.01 elif i = 1 then 0.005 else later) }
    let line = RMT.withFloor [ RMT.pricedLine "Example groceries" 1000.0 ]
    let ratioOn (future: Future) =
        let c = cashLife line future 100000.0
        let i = { inputs c with fundedRatioRates = ratesAt 0.03 c.fx.ctx }
        ratioAt i c (pairOf 100000.0 0.0) (m 2027 1)
    let ratioA, cashA = ratioOn (futureWith 0.0)
    let ratioB, cashB = ratioOn (futureWith 0.01)
    let g = Math.Pow(1.03, 1.0 / 12.0)
    let d = Math.Pow(1.02 * 1.03, 1.0 / 12.0) - 1.0
    let pv = 1015.05 * geometric (g / (1.0 + d)) monthsAfterJanuary2027
    // The pair's 100,000 at cumulative inflation 1.01 is 101,000; January's line 1,015.05 paid from it.
    check.Near(101000.0 - 1015.05, cashA)
    check.Near(cashA / pv, ratioOf ratioA)
    check.Near(ratioOf ratioA, ratioOf ratioB)
    check.Near(cashA, cashB)

[<Fact>]
let ``REQ-MC-11.1 a fixed nominal Floor Line enters the Funded Ratio at the same amount in every remaining month`` () =
    let check = Check()
    // A fixed Floor Line of 1,000; prices rising 1% a month in the Future and 3% a year expected: the line stays 1,000.
    let future =
        let f = zeroFuture ()
        { f with inflation = Array.create f.months 0.01 }
    let c = cashLife (RMT.withFloor [ RMT.fixedLine "Example mortgage" 1000.0 ]) future 100000.0
    let schedule = FR.scheduleFor c.fx.ctx (m 2027 1)
    for k in 0 .. schedule.fixedNominal.Length - 1 do
        check.Near(1000.0, float schedule.fixedNominal[k])
    let i = { inputs c with fundedRatioRates = ratesAt 0.03 c.fx.ctx }
    let ratio, cash = ratioAt i c (pairOf 100000.0 0.0) (m 2027 1)
    let d = Math.Pow(1.02 * 1.03, 1.0 / 12.0) - 1.0
    let pv = 1000.0 * geometric (1.0 / (1.0 + d)) monthsAfterJanuary2027
    // Cash: 100,000 × 1.01 (December's inflation) less January's 1,000.
    check.Near(100000.0 * 1.01 - 1000.0, cash)
    check.Near(cash / pv, ratioOf ratio)

[<Fact>]
let ``REQ-MC-11.1 healthcare enters the Funded Ratio at the month's full premium and costs, with no premium tax credit and no income-related surcharge`` () =
    let check = Check()
    // The level counts the marketplace premium in full and Medicare's Part B, Part D and supplemental coverage without
    // their surcharges, with the month's out-of-pocket.
    let onMarketplace: RM.PersonHealthcare = { marketplace = usd 1000.0; medicare = None; outOfPocket = usd 200.0 }
    let onMedicare: RM.PersonHealthcare =
        { marketplace = 0.0<usd>
          medicare =
            Some
                { partB = usd 200.0
                  partD = usd 50.0
                  partBSurcharge = usd 300.0
                  partDSurcharge = usd 80.0
                  supplemental = usd 220.0 }
          outOfPocket = usd 200.0 }
    check.Near(1200.0, float (FR.healthcareLevel onMarketplace))
    check.Near(670.0, float (FR.healthcareLevel onMedicare))
    // In a Life: both Persons on the marketplace in 2027 (57 and 48), benchmark 420 at 21, no out-of-pocket; household
    // cash 900,000 earning 0.3% a month (as the plan's path expects), about 32,400 of interest a year, so the household
    // receives a credit share each month. January 2027's full premium: 420 × (2.333 + 1.635) × 1.045^(1/12). At zero
    // expected inflation healthcare grows at 1.045^(1/12) a month, discounted at d = 1.02^(1/12) − 1.
    let future =
        let f = zeroFuture ()
        { f with cash = Array.create f.months 0.003 }
    let c = cashLife (RMT.withHealthcare 420.0 0.0) future 900000.0
    let i = { inputs c with path = { flatPath with cash = 0.003 } }
    let traced = traceWith { i with historyEnds = Some(m 2027 1) } c (pairOf 900000.0 0.0)
    let january = traced.months.Head
    check.True("the month's marketplace premium is net of a credit share", (float january.outcome.funded.outflows.creditShare > 0.0))
    let ratio, cash = ratioAt i c (pairOf 900000.0 0.0) (m 2027 1)
    let h = 420.0 * (2.333 + 1.635) * Math.Pow(1.045, 1.0 / 12.0)
    let pv = h * geometric (Math.Pow(1.045, 1.0 / 12.0) / Math.Pow(1.02, 1.0 / 12.0)) monthsAfterJanuary2027
    check.Near(cash / pv, ratioOf ratio)

[<Fact>]
let ``REQ-MC-11.1 healthcare in the Funded Ratio grows at expected inflation plus the medical trend, with no age-curve change and no switch to Medicare in later months`` () =
    let check = Check()
    // The primary Person born 10 June 1962: 64 in January 2027, 65 from July 2027 (Medicare); the spouse 48, 49 from
    // October. Horizon 69: 10 June 2031, so the last month is June 2031 and 53 months follow January 2027 (the primary
    // Person claims Social Security at 70 and the spouse at 67, both after it). Benchmark 420; household cash 500,000.
    // January's full premium 420 × (3.000 + 1.635) × 1.045^(1/12), growing every later month at (1.03)^(1/12) ×
    // 1.045^(1/12) with expected inflation 3%; discounted at (1.02 × 1.03)^(1/12) − 1.
    let born1962 = LocalDate(1962, 6, 10)
    let c =
        lifeCase (F.setup born1962 |> horizon 69 (m 2030 12) |> RMT.configure (RMT.withHealthcare 420.0 0.0)) (zeroFuture ()) (m 2027 1) (fun fx ->
            F.putCash fx 500000.0)
    let i = { inputs c with fundedRatioRates = ratesAt 0.03 c.fx.ctx }
    let ratio, cash = ratioAt i c (pairOf 500000.0 0.0) (m 2027 1)
    let h = 420.0 * (3.000 + 1.635) * Math.Pow(1.045, 1.0 / 12.0)
    let growthOverDiscount = Math.Pow(1.03 * 1.045, 1.0 / 12.0) / Math.Pow(1.02 * 1.03, 1.0 / 12.0)
    let pv = h * geometric growthOverDiscount 53
    check.Near(cash / pv, ratioOf ratio)

[<Fact>]
let ``REQ-MC-11.1 rent reduces the Funded Ratio's present value from its level in the month, a price-indexed rent growing at expected inflation`` () =
    Assert.Fail "step-9 concern (s10-step9-concerns.md): rent is fixed nominal by REQ-MC-3.18; a price-indexed rent cannot be configured"

[<Fact>]
let ``REQ-MC-11.1 an entitled Person's Social Security reduces the Funded Ratio's present value at the month's payable benefit, not the scheduled one, growing at expected inflation`` () =
    let check = Check()
    // A Person entitled before January 2027, scheduled benefit 2,000, payable fraction 0.8: 1,600 a month after
    // January, growing at g = 1.03^(1/12), discounted at d = (1.02 × 1.03)^(1/12) − 1. A fixed Floor of 5,000 a month.
    // Thirteen months, January 2027 to January 2028: twelve flows after January.
    let n = 13
    let schedule = scheduleOf (List.replicate n 0.0) (List.replicate n 5000.0) (List.replicate n 0.8)
    let a = FR.annuities (FR.rates 0.03 0.02 0.0 0.0) schedule
    let person: FR.SocialSecurityLevel =
        { ownBenefit = usd 2000.0
          combinedBenefit = usd 2000.0
          firstBenefitMonth = m 2026 6
          spousalStart = m 2026 6 }
    let g = Math.Pow(1.03, 1.0 / 12.0)
    let d = Math.Pow(1.02 * 1.03, 1.0 / 12.0) - 1.0
    let floor = 5000.0 * geometric (1.0 / (1.0 + d)) 12
    let benefit = 1600.0 * geometric (g / (1.0 + d)) 12
    check.Near(floor - benefit, float (FR.presentValue a (m 2027 1) (levelsOf 1.0 0.0 [ person ])))

[<Fact>]
let ``REQ-MC-11.1 a Person not yet entitled reduces the Funded Ratio's present value from their entitlement month by their primary insurance amount projected to entitlement at expected inflation plus the real-wage differential`` () =
    let check = Check()
    // A Person entitled from January 2028 whose primary insurance amount at January 2027's level is 2,000; payable
    // fraction 1. Expected inflation 3%, real-wage differential 1.2%: before entitlement the amount grows at
    // w = (1.03 × 1.012)^(1/12) a month, from entitlement at g = 1.03^(1/12). Twenty-five months, January 2027 to
    // January 2029: the benefit is paid in the thirteen months January 2028 to January 2029, the month k after January
    // 2027 at 2,000 × w^12 × g^(k − 12), discounted (1 + d)^k. No Floor.
    let n = 25
    let schedule = scheduleOf (List.replicate n 0.0) (List.replicate n 0.0) (List.replicate n 1.0)
    let a = FR.annuities (FR.rates 0.03 0.02 0.0 0.012) schedule
    let person: FR.SocialSecurityLevel =
        { ownBenefit = usd 2000.0
          combinedBenefit = usd 2000.0
          firstBenefitMonth = m 2028 1
          spousalStart = m 2028 1 }
    let w = Math.Pow(1.03 * 1.012, 1.0 / 12.0)
    let g = Math.Pow(1.03, 1.0 / 12.0)
    let d = Math.Pow(1.02 * 1.03, 1.0 / 12.0) - 1.0
    let benefits = [ 12..24 ] |> List.sumBy (fun k -> 2000.0 * Math.Pow(w, 12.0) * Math.Pow(g, float (k - 12)) / Math.Pow(1.0 + d, float k))
    check.Near(-benefits, float (FR.presentValue a (m 2027 1) (levelsOf 1.0 0.0 [ person ])))
    // Nothing is counted for the months before entitlement: at December 2027's end, the amount at December's level
    // again 2,000, the same thirteen months remain, the first a month away: 2,000 × w × g^(k − 1) / (1 + d)^k.
    let atDecember = [ 1..13 ] |> List.sumBy (fun k -> 2000.0 * w * Math.Pow(g, float (k - 1)) / Math.Pow(1.0 + d, float k))
    check.Near(-atDecember, float (FR.presentValue a (m 2027 12) (levelsOf 1.0 0.0 [ person ])))

[<Fact>]
let ``REQ-MC-11.1 the Funded Ratio's growth and discount use the expected inflation of the Assumption Set the Life is judged under, not the Future's realised inflation`` () =
    let check = Check()
    // A price-indexed Floor Line of 1,000 today; the Future's inflation 0.5% every month (6.2% a year). Judged at
    // expected inflation 2%, then 4%: PV = 1,000 × 1.005² × Σ (g / (1 + d))^j over the 36 months after January 2027,
    // g = (1 + π)^(1/12), d = (1.02 × (1 + π))^(1/12) − 1. The level is the Life's own: through January 2027's end
    // prices have grown 1.005² (December 2026 and January 2027).
    let future =
        let f = zeroFuture ()
        { f with inflation = Array.create f.months 0.005 }
    let c = cashLife (RMT.withFloor [ RMT.pricedLine "Example groceries" 1000.0 ]) future 100000.0
    let level = 1000.0 * 1.005 * 1.005
    for expected in [ 0.02; 0.04 ] do
        let i = { inputs c with fundedRatioRates = ratesAt expected c.fx.ctx }
        let ratio, cash = ratioAt i c (pairOf 100000.0 0.0) (m 2027 1)
        let g = Math.Pow(1.0 + expected, 1.0 / 12.0)
        let d = Math.Pow(1.02 * (1.0 + expected), 1.0 / 12.0) - 1.0
        check.Near(cash / (level * geometric (g / (1.0 + d)) monthsAfterJanuary2027), ratioOf ratio)

[<Fact>]
let ``REQ-MC-11.1 when rent and Social Security equal or exceed the remaining flows, the present value is zero or less and the Life is fully funded, passing any minimum K`` () =
    let check = Check()
    // Rent of 1,000 a month against a fixed Floor of 1,000 (present value 0) and of 800 (negative), with no assets.
    let equal = FR.annuities (FR.rates 0.0 0.02 0.0 0.0) (scheduleOf [ 0.0; 0.0; 0.0 ] [ 0.0; 0.0; 0.0 ] (noSocialSecurity 3))
    let below = FR.annuities (FR.rates 0.0 0.02 0.0 0.0) (scheduleOf [ 0.0; 0.0; 0.0 ] [ -200.0; -200.0; -200.0 ] (noSocialSecurity 3))
    check.True("a present value of zero is fully funded", (FR.compute equal (m 2027 1) (levelsOf 1.0 0.0 []) 0.0<usd> = FR.FullyFunded))
    check.True("a negative present value is fully funded", (FR.compute below (m 2027 1) (levelsOf 1.0 0.0 []) 0.0<usd> = FR.FullyFunded))
    // A Life whose rent (2,000 a month) exceeds its Floor (1,000 fixed) in every month, judged against K = 1,000,000:
    // fully funded at every month's end, so Stress-free and its lowest ratio unbounded.
    let rented (c: Configuration) =
        { c with
            floor = [ RMT.fixedLine "Example groceries" 1000.0 ]
            rental =
                Some
                    { property = "Example Rental Duplex"
                      rent = [ { from = m 2026 1; monthly = usd 2000.0 } ]
                      depreciationAssets = [] }
            test = { c.test with fundedRatioMinimum = 1000000.0 } }
    let c = cashLife rented (zeroFuture ()) 20000.0
    let traced = trace c (pairOf 20000.0 0.0)
    check.True("every month fully funded", (traced.months |> List.forall (fun r -> r.fundedRatio = FR.FullyFunded)))
    check.True("Stress-free against K = 1,000,000", (traced.outcome.stressFree))
    check.True("no month bankrupt", (traced.outcome.bankruptcy.IsNone))

[<Fact>]
let ``REQ-MC-11.1 the Funded Ratio at the end of the Life's last month, with no flows after it, is fully funded`` () =
    let check = Check()
    // A fixed Floor of 1,000 a month to the Horizon; the Life's last month is January 2030.
    let c = cashLife (RMT.withFloor [ RMT.fixedLine "Example groceries" 1000.0 ]) (zeroFuture ()) 100000.0
    let traced = trace c (pairOf 100000.0 0.0)
    let last = traced.months |> List.last
    check.True("the Life's last month is January 2030", (last.month = m 2030 1))
    check.True("its Funded Ratio is fully funded", (last.fundedRatio = FR.FullyFunded))
    // The month before still has January 2030's 1,000 to fund: a finite ratio.
    let before = traced.months[traced.months.Length - 2]
    check.True("December 2029's ratio is finite", (FR.toFloat before.fundedRatio < Double.PositiveInfinity))


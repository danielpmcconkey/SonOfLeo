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
      payableFraction = payable |> Array.ofList
      // Two Persons with no healthcare in any month (neither on the marketplace's curve nor on Medicare).
      persons = List.replicate 2 { marketplaceRatio = Array.zeroCreate priced.Length; onMedicare = Array.zeroCreate priced.Length } }

/// A Person's healthcare levels of zero.
let noHealth: FR.PersonHealthLevel = { benchmarkAge21 = 0.0<usd>; medicare = 0.0<usd>; outOfPocket = 0.0<usd> }

let noSocialSecurity (n: int) = List.replicate n 0.0

/// The levels with no healthcare (both Persons' levels zero; every caller passes 0.0).
let levelsOf (prices: float) (healthcare: float) (ss: FR.SocialSecurityLevel list) : FR.Levels =
    if healthcare <> 0.0 then failwith "levelsOf: healthcare is given per Person; use FR.PersonHealthLevel"
    { prices = prices * 1.0<usd/usdToday>
      healthcare = [ noHealth; noHealth ]
      socialSecurity = ss }

/// FundedRatio.scheduleFor, which fails only on a rules data age without an age-curve ratio.
let scheduleFor ctx (retirementDate: Month.Month) (paid: RM.SocialSecurityPaid) : FR.Schedule =
    FR.scheduleFor ctx retirementDate paid |> Result.defaultWith (fun e -> failwith $"{e}")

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

// ----- healthcare in the present value, worked by hand (F4-8) -----

/// x = ((1 + expected inflation)(1 + medical trend) / ((1 + real discount rate)(1 + expected inflation)))^(1/12): a
/// healthcare amount's growth over the discount for one month, the trend 4.5% and the real rate 2% (expected inflation
/// cancels).
let healthOverDiscount = Math.Pow(1.045 / 1.02, 1.0 / 12.0)

/// The exemplar spouse's birthdate.
let exemplarSpouse = LocalDate(1978, 9, 3)

/// The age on the first day of the month j months after January 2027 (no birthday here falls on the 1st or 2nd).
let ageAfterJanuary2027 (born: LocalDate) (j: int) : int =
    let month = m 2027 1 |> Month.addMonths j
    let y, mo = Month.year month, Month.monthOfYear month
    y - born.Year - (if mo < born.Month || (mo = born.Month && born.Day > 1) then 1 else 0)

/// The age curve's ratios (MonteCarloRules.md §9.5) for the ages these tests reach; 64 and over 3.000.
let curveRatio (age: int) : float =
    match age with
    | 48 -> 1.635
    | 49 -> 1.706
    | 50 -> 1.786
    | 51 -> 1.865
    | 52 -> 1.952
    | 53 -> 2.040
    | 56 -> 2.333
    | 57 -> 2.437
    | 58 -> 2.548
    | 59 -> 2.603
    | a when a >= 64 -> 3.0
    | a -> failwith $"no ratio written down for age {a}"

/// Σ over j = 1 … n of the marketplace premium at an age-21 level, each Person at their age in month j, × x^j.
let marketplacePv (age21Level: float) (persons: LocalDate list) (n: int) : float =
    [ 1..n ]
    |> List.sumBy (fun j ->
        persons |> List.sumBy (fun born -> age21Level * curveRatio (ageAfterJanuary2027 born j)) |> fun premium -> premium * Math.Pow(healthOverDiscount, float j))

/// Σ over j = a … b of level × x^j.
let flowPv (level: float) (a: int) (b: int) : float = [ a..b ] |> List.sumBy (fun j -> level * Math.Pow(healthOverDiscount, float j))

/// One Person's healthcare levels.
let healthLevel (age21: float) (medicare: float) (outOfPocket: float) : FR.PersonHealthLevel =
    { benchmarkAge21 = age21 * 1.0<usd>; medicare = medicare * 1.0<usd>; outOfPocket = outOfPocket * 1.0<usd> }

/// The present value at January 2027's end of healthcare alone, both Persons' levels given (primary, spouse), on a
/// Life's own schedule, at expected inflation 3%, real rate 2% and the 4.5% trend.
let healthPvOn (c: LifeCase) (primary: FR.PersonHealthLevel) (spouse: FR.PersonHealthLevel) (at: Month.Month) : float =
    let a = FR.annuities (FR.rates 0.03 0.02 0.045 0.0) (scheduleFor c.fx.ctx (m 2027 1) RM.Payable)
    let levels: FR.Levels = { prices = 1.0<usd/usdToday>; healthcare = [ primary; spouse ]; socialSecurity = [] }
    float (FR.presentValue a at levels)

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
    let schedule = scheduleFor c.fx.ctx (m 2027 1) RM.Payable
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
    let schedule = scheduleFor c.fx.ctx (m 2027 1) RM.Payable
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
    // The level, from a Life in which the household pays a surcharge: the primary Person born 10 May 1960 (on Medicare),
    // supplemental coverage 220 today, a configured salary of 750,000 for 2025 (the lookback year of 2027's tier, the
    // top one), benchmark 420; January 2027 on a flat Future, × 1.045^(1/12) of medical trend. The level takes Part B
    // 209.40 and Part D 41.33 (MonteCarloRules.md, 2027) and the supplemental 220 × 1.045^(1/12), without the
    // surcharges the Life charges; and the age-21 benchmark 420 × 1.045^(1/12) in full.
    let g1 = Math.Pow(1.045, 1.0 / 12.0)
    let surcharged =
        RMT.basic ()
        |> RMT.primaryBorn (LocalDate(1960, 5, 10))
        |> RMT.configure (
            RMT.withHealthcare 420.0 0.0
            >> fun c -> { c with healthcare = { c.healthcare with supplementalPerPersonMonthlyToday = RMT.today 220.0 } }
            >> withEmployment (fun e -> { e with baseSalary = salary 750000.0 (LocalDate(2025, 1, 1)) 0.0 })
        )
    let fxS = RMT.buildOn surcharged (RMT.zeroFuture ())
    let rS = RMT.retire fxS (RMT.zeroFuture ()) (m 2027 1) false
    let paid =
        RM.personHealthcare fxS.ctx fxS.tables rS.settings.valueOf (m 2027 1) (RMT.taxStart fxS (m 2027 1)) (LocalDate(1960, 5, 10)) (m 2027 1)
        |> orFail
    let surcharge = paid.medicare |> Option.map (fun p -> float (p.partBSurcharge + p.partDSurcharge)) |> Option.defaultValue 0.0
    check.True($"the Life charges a surcharge ({surcharge})", (surcharge > 0.0))
    let level = FR.personHealthLevel rS (m 2027 1) |> orFail
    check.Near(209.40 + 41.33 + 220.0 * g1, float level.medicare)
    check.Near(420.0 * g1, float level.benchmarkAge21)
    // In a Life: both Persons on the marketplace (the primary Person born 15 January 1970, 56 in January 2027, 57 from
    // February; the spouse born 3 September 1978, 48, 49 from October 2027), benchmark 420 at 21, no out-of-pocket;
    // household cash 900,000 earning 0.3% a month (as the plan's path expects), about 32,400 of interest a year, so
    // the household receives a credit share each month. The Funded Ratio takes each Person's full premium in each month
    // after January: 420 × 1.045^(1/12) × the age-curve ratio for their age that month (F4-8: by age, where this test
    // took January's ratios for every month before the fourth build), growing at 1.045^(1/12) a month at zero expected
    // inflation, discounted at 1.02^(1/12) − 1.
    let future =
        let f = zeroFuture ()
        { f with cash = Array.create f.months 0.003 }
    let c = cashLife (RMT.withHealthcare 420.0 0.0) future 900000.0
    let i = { inputs c with path = { flatPath with cash = 0.003 } }
    let traced = traceWith { i with historyEnds = Some(m 2027 1) } c (pairOf 900000.0 0.0)
    let january = traced.months.Head
    check.True("the month's marketplace premium is net of a credit share", (float january.outcome.funded.outflows.creditShare > 0.0))
    let ratio, cash = ratioAt i c (pairOf 900000.0 0.0) (m 2027 1)
    let pv = marketplacePv (420.0 * g1) [ F.bornJan1970; exemplarSpouse ] monthsAfterJanuary2027
    check.Near(cash / pv, ratioOf ratio)

[<Fact>]
let ``REQ-MC-11.1 REQ-MC-3.18 rent reduces the Funded Ratio's present value as a fixed nominal flow, discounted at the nominal rate`` () =
    let check = Check()
    // Rent of 600 a month (fixed nominal, from January 2026) against a fixed Floor of 1,000; prices rising 1% a month
    // in the Future and 3% a year expected: rent stays 600 in every month and the net flow is 400. At January 2027's
    // end, judged at expected inflation 3% (real 2%), d = (1.02 × 1.03)^(1/12) − 1:
    // PV = (1,000 − 600) × Σ (1 + d)^−j over the 36 months after January, rent's own part 600 × Σ (1 + d)^−j.
    let future =
        let f = zeroFuture ()
        { f with inflation = Array.create f.months 0.01 }
    let rented (rent: float) (c: Configuration) =
        { c with
            floor = [ RMT.fixedLine "Example groceries" 1000.0 ]
            rental =
                Some
                    { property = "Example Rental Duplex"
                      rent = [ { from = m 2026 1; monthly = usd rent } ]
                      depreciationAssets = [] } }
    let c = cashLife (rented 600.0) future 100000.0
    let schedule = scheduleFor c.fx.ctx (m 2027 1) RM.Payable
    for k in 0 .. schedule.fixedNominal.Length - 1 do
        check.Near(400.0, float schedule.fixedNominal[k])
    let d = Math.Pow(1.02 * 1.03, 1.0 / 12.0) - 1.0
    let annuity = geometric (1.0 / (1.0 + d)) monthsAfterJanuary2027
    let a = FR.annuities (ratesAt 0.03 c.fx.ctx) schedule
    check.Near(400.0 * annuity, float (FR.presentValue a (m 2027 1) (levelsOf 1.0 0.0 [])))
    // The Life's own ratio at January's end: its Portfolio (household cash, from its state) over that present value.
    let i = { inputs c with fundedRatioRates = ratesAt 0.03 c.fx.ctx }
    let ratio, cash = ratioAt i c (pairOf 100000.0 0.0) (m 2027 1)
    check.Near(cash / (400.0 * annuity), ratioOf ratio)
    // Without the rent the present value is 600 × Σ (1 + d)^−j higher.
    let unrented = cashLife (rented 0.0) future 100000.0
    let b = FR.annuities (ratesAt 0.03 c.fx.ctx) (scheduleFor unrented.fx.ctx (m 2027 1) RM.Payable)
    check.Near(1000.0 * annuity, float (FR.presentValue b (m 2027 1) (levelsOf 1.0 0.0 [])))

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
    // Fixed nominal flows net of rent: a Floor of 1,000 less rent of 1,000 (0 in every month: present value 0), and a
    // Floor of 800 less rent of 1,000 (−200 in every month: negative), with no assets.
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


// ---------------------------------------------------------------------------------------------
// Social Security in a Life's Funded Ratio
// ---------------------------------------------------------------------------------------------

/// The primary Person's Social Security: the claiming age (whole years) and the configured record (years before the
/// as-of year); the spouse keeps the exemplar's.
let private primaryClaims (age: int) (record: (int * float) list) (c: Configuration) =
    let ss = c.socialSecurity
    { c with
        socialSecurity =
            { ss with
                primary =
                    { ss.primary with
                        claimingAge = { years = age; months = 0 }
                        earningsRecord = record |> List.map (fun (y, a) -> y, usd a) |> Map.ofList } } }

/// The Retirement the Life prepares at its start.
let private retirementOf (c: LifeCase) (paid: RM.SocialSecurityPaid) =
    RM.prepare c.fx.ctx c.future c.fx.tables c.retirementDate paid false (LS.ofSnapshot c.fx.ctx.layout c.snapshot) |> orFail

// The primary Person born 10 June 1964 (62 in 2026, the eligibility year; indexing year 2024; full retirement age 67,
// attained 9 June 2031), claiming at 63: attained 9 June 2027, so first paid in July 2027, 47 months before June 2031.
// Earnings: 150,000 in 2025 (configured) and in 2026 (the working year), nothing in 2027; both after the indexing
// year, so at face value: AIME = ⌊300,000 / 420⌋ = 714, below 2026's first bend point (1,286): PIA = 0.9 × 714 =
// 642.60. 2026's cost-of-living increase (3.6%, from December 2026): 642.60 × 1.036 = 665.73, 665.70 rounded down to
// $0.10. Reduction: 36 × 5/9% + 11 × 5/12% = 24.5833%; the benefit ⌊665.70 × 0.7541667⌋ = 502 at January 2027's level.
// The spouse (born 3 September 1978, indexing year 2038) is paid nothing before the Horizon. A fixed Floor of 3,000;
// household cash 100,000; the Future flat; judged at expected inflation 3% with the rules data's real-wage
// differential 1.14%.
let private born1964 = LocalDate(1964, 6, 10)

let private claimantLife (horizonAge: int) =
    lifeCase
        (F.setup born1964
         |> horizon horizonAge (m 2029 6)
         |> RMT.configure (primaryClaims 63 [ 2025, 150000.0 ] >> RMT.withFloor [ RMT.fixedLine "Example groceries" 3000.0 ]))
        (zeroFuture ())
        (m 2027 1)
        (fun fx ->
            F.putCash fx 100000.0
            LS.setEarnings 2026 (usd 150000.0) fx.s)

/// The present value at January 2027's end of the Floor less the benefit of 502 from July 2027 (month 6), over the
/// months 1 … last after January: the benefit grows at the wage rate to July 2027 and at prices after, each month's
/// paid at `paid` of its year.
let private claimantPv (last: int) (paid: int -> float) =
    let d = Math.Pow(1.02 * 1.03, 1.0 / 12.0) - 1.0
    let g = Math.Pow(1.03, 1.0 / 12.0)
    let w = Math.Pow(1.03 * 1.0114, 1.0 / 12.0)
    let floor = 3000.0 * geometric (1.0 / (1.0 + d)) last
    // Healthcare (F4-8): no benchmark, out-of-pocket or supplemental here, but from June 2029 (65 on 10 June 2029,
    // attained the 9th: month 29 after January 2027) the primary Person's Part B 209.40 and Part D 41.33 at January
    // 2027's level, growing at expected inflation plus the trend. Before the fourth build the Funded Ratio held
    // January's healthcare (none) for every month and this term was absent.
    let medicare = flowPv (209.40 + 41.33) 29 last
    let benefit =
        [ 6..last ]
        |> List.sumBy (fun j ->
            let year = Month.year (m 2027 1 |> Month.addMonths j)
            502.0 * Math.Pow(w, 6.0) * Math.Pow(g, float (j - 6)) * paid year / Math.Pow(1.0 + d, float j))
    floor + medicare - benefit

[<Fact>]
let ``REQ-MC-11.1 a Person entitled after the month and before the Horizon enters the Funded Ratio at the benefit their primary insurance amount gives at the month's level`` () =
    let check = Check()
    let c = claimantLife 66
    check.Near(0.0114, c.fx.ctx.settings.realWageDifferential)
    let r = retirementOf c RM.Payable
    let levels = FR.socialSecurityLevels r (ratesAt 0.03 c.fx.ctx) (m 2027 1) |> orFail
    // The spouse is left out; the primary Person's own benefit, with no spousal part before the Horizon.
    check.Int(1, levels.Length)
    check.Near(502.0, float levels.Head.ownBenefit)
    check.True("first paid July 2027", (levels.Head.firstBenefitMonth = m 2027 7))

[<Fact>]
let ``REQ-MC-11.1 a Life's Funded Ratio counts a Person's benefit that starts after the month and before the Horizon, growing at the wage rate to its first month and at expected inflation after`` () =
    let check = Check()
    // The Horizon at 66: 10 June 2030, the last month June 2030, 41 months after January 2027. Cash at January's end:
    // 100,000 less January's Floor.
    let c = claimantLife 66
    let i = { inputs c with fundedRatioRates = ratesAt 0.03 c.fx.ctx }
    let ratio, cash = ratioAt i c (pairOf 100000.0 0.0) (m 2027 1)
    check.Near(97000.0, cash)
    check.Near(97000.0 / claimantPv 41 (fun _ -> 1.0), ratioOf ratio)

[<Fact>]
let ``REQ-MC-12.12 in the scheduled-benefits sensitivity a Life's Funded Ratio counts each Person's scheduled Social Security, not the payable fraction of it`` () =
    let check = Check()
    // The Horizon at 71: 10 June 2035, the last month June 2035, 101 months after January 2027. The rules data's
    // payable fraction is 1 to 2033, 0.83 in 2034 and 0.834 in 2035; the scheduled benefit is paid whole.
    let c = claimantLife 71
    let schedule (paid: RM.SocialSecurityPaid) = scheduleFor c.fx.ctx (m 2027 1) paid
    let at (s: FR.Schedule) (month: Month.Month) = s.payableFraction[Month.monthsFrom s.first month]
    check.Near(0.83, at (schedule RM.Payable) (m 2034 6))
    check.Near(1.0, at (schedule RM.Scheduled) (m 2034 6))
    check.Near(1.0, at (schedule RM.Scheduled) (m 2035 6))
    let payable year = if year = 2034 then 0.83 elif year = 2035 then 0.834 else 1.0
    let ratioUnder (paid: RM.SocialSecurityPaid) =
        let i = { inputs c with fundedRatioRates = ratesAt 0.03 c.fx.ctx; socialSecurityPaid = paid }
        ratioAt i c (pairOf 100000.0 0.0) (m 2027 1)
    let scheduled, cashS = ratioUnder RM.Scheduled
    let payableRatio, cashP = ratioUnder RM.Payable
    check.Near(97000.0, cashS)
    check.Near(97000.0, cashP)
    check.Near(97000.0 / claimantPv 101 (fun _ -> 1.0), ratioOf scheduled)
    check.Near(97000.0 / claimantPv 101 payable, ratioOf payableRatio)

// The primary Person born 15 January 1970 (eligibility year 2032, indexing year 2030), claiming at 62: attained 14
// January 2032, first paid February 2032, 59 months before full retirement age (January 2037): reduction 36 × 5/9% +
// 23 × 5/12% = 29.5833%. Earnings: 210,000 in 2025 (configured), nothing in 2026 or 2027. The Horizon at 66 (15
// January 2036). In January 2027 the primary insurance amount is not fixed: 2030's wage index is still to come.
let private unfixedLife (future: Future) =
    lifeCase
        (F.setup F.bornJan1970 |> horizon 66 (m 2029 6) |> RMT.configure (primaryClaims 62 [ 2025, 210000.0 ]))
        future
        (m 2027 1)
        (fun fx ->
            F.putCash fx 100000.0
            LS.setEarnings 2026 0.0<usd> fx.s)

/// A month's level by hand, at expected inflation 3% and the as-of inflation 2.7%: 2030's wage index is 2025's
/// (72,800.33) grown by the as-of inflation from January 2025 to the Future's start (December 2026, 23 months:
/// 1.027 × 1.027^(11/12)), by the Life's own inflation from December 2026 through the month (none), by expected
/// inflation in the `expected` months after it to December 2029, and by 1.0114^5, to the cent. 2025's 210,000 is indexed
/// by it to the cent; AIME the total over 420, rounded down to the dollar; the PIA 90% of it (below 2032's first bend
/// point, 180 × that index / 9,779.44), rounded down to $0.10: January 2032's amount. Brought back the `back` months
/// from January 2032 to the month at w = (1.03 × 1.0114)^(1/12), times the reduction factor, rounded down to the dollar.
/// January 2027: 35 months expected, 60 back; June 2027: 30 and 55.
let private unfixedLevelAt (expected: int) (back: int) =
    let p = Math.Pow(1.03, 1.0 / 12.0)
    let growth = 1.027 * Math.Pow(1.027, 11.0 / 12.0) * Math.Pow(p, float expected)
    let awi2030 = Math.Round(72800.33 * growth * Math.Pow(1.0114, 5.0), 2)
    let indexed = Math.Round(210000.0 * awi2030 / 72800.33, 2)
    let aime = Math.Floor(indexed / 420.0)
    Assert.True(aime < Math.Round(180.0 * awi2030 / 9779.44), "below the first bend point")
    let pia = Math.Floor(0.9 * aime * 10.0 + 1e-6) / 10.0
    let w = Math.Pow(1.03 * 1.0114, 1.0 / 12.0)
    Math.Floor(pia / Math.Pow(w, float back) * (1.0 - (36.0 * 5.0 / 9.0 + 23.0 * 5.0 / 12.0) / 100.0))

[<Fact>]
let ``REQ-MC-11.1 a primary insurance amount not yet fixed in the month enters the Funded Ratio projected on the Life's inflation through the month and expected inflation plus the real-wage differential after it, brought back to the month at that wage rate`` () =
    let check = Check()
    let c = unfixedLife (zeroFuture ())
    check.Near(0.027, (configuration c.fx.ctx.household).economy.inflationAtAsOf)
    let r = retirementOf c RM.Payable
    let levels = FR.socialSecurityLevels r (ratesAt 0.03 c.fx.ctx) (m 2027 1) |> orFail
    check.Int(1, levels.Length)
    check.True("first paid February 2032", (levels.Head.firstBenefitMonth = m 2032 2))
    check.Near(unfixedLevelAt 35 60, float levels.Head.ownBenefit)
    // In June 2027 the amount is projected from June's end and brought back to June.
    let june = FR.socialSecurityLevels r (ratesAt 0.03 c.fx.ctx) (m 2027 6) |> orFail
    check.Near(unfixedLevelAt 30 55, float june.Head.ownBenefit)

[<Fact>]
let ``REQ-MC-11.1 a not-yet-fixed primary insurance amount's level in the Funded Ratio does not depend on the Future's inflation after the month`` () =
    let check = Check()
    // The same Life on a Future whose inflation is 1% every month from February 2027 (and so whose own 2030 wage index,
    // and the primary insurance amount it pays, are higher): January 2027's level is unchanged.
    let later =
        let f = zeroFuture ()
        { f with inflation = Array.init f.months (fun i -> if i >= at 2027 2 then 0.01 else 0.0) }
    let flat = unfixedLife (zeroFuture ())
    let inflated = unfixedLife later
    let paidPia (c: LifeCase) = float (retirementOf c RM.Payable).primaryEntitlement.piaAtEligibility
    check.True("the Life's own primary insurance amount differs", (paidPia inflated > paidPia flat))
    let levelOn (c: LifeCase) =
        (FR.socialSecurityLevels (retirementOf c RM.Payable) (ratesAt 0.03 c.fx.ctx) (m 2027 1) |> orFail).Head.ownBenefit
    check.Near(float (levelOn flat), float (levelOn inflated))
    check.Near(unfixedLevelAt 35 60, float (levelOn inflated))


// Persons for the healthcare names: the primary Person born 10 June 1962 (64 in January 2027; 65 on 10 June 2027,
// attained the 9th, so on Medicare from June 2027, month 5 after January 2027), the Horizon at 69 (10 June 2031: the
// last month June 2031, month 53). The spouse as the test says.
let private born1962 = LocalDate(1962, 6, 10)

let private medicareLife (spouseBorn: LocalDate) =
    lifeCase (F.setup born1962 |> F.withSpouse spouseBorn |> horizon 69 (m 2030 12)) (zeroFuture ()) (m 2027 1) (fun fx -> F.putCash fx 100000.0)

[<Fact>]
let ``REQ-MC-11.1 before the month a Person's Medicare begins, the Funded Ratio takes that Person's marketplace premium at full price, the month's age-21 benchmark premium times the age-curve ratio for the Person's age in each later month`` () =
    let check = Check()
    // The default Life (Horizon January 2030, 36 months after January 2027), neither Person reaching Medicare. Each
    // Person's age-21 level 400 alone, the other's zero: the primary Person (born 15 January 1970) is 57 from February
    // 2027, 58 from February 2028, 59 from February 2029 (2.437, 2.548, 2.603); the spouse (born 3 September 1978) 48
    // to September 2027, then 49, 50 and from October 2029 51 (1.635, 1.706, 1.786, 1.865).
    let c = cashLife id (zeroFuture ()) 0.0
    let none = healthLevel 0.0 0.0 0.0
    check.Within(1e-6, marketplacePv 400.0 [ F.bornJan1970 ] 36, healthPvOn c (healthLevel 400.0 0.0 0.0) none (m 2027 1))
    check.Within(1e-6, marketplacePv 400.0 [ exemplarSpouse ] 36, healthPvOn c none (healthLevel 400.0 0.0 0.0) (m 2027 1))
    // At December 2028's end, 13 months left: the primary Person 58 for January 2029, then 59.
    let fromDecember2028 =
        [ 24..36 ] |> List.sumBy (fun j -> 400.0 * curveRatio (ageAfterJanuary2027 F.bornJan1970 j) * Math.Pow(healthOverDiscount, float (j - 23)))
    check.Within(1e-6, fromDecember2028, healthPvOn c (healthLevel 400.0 0.0 0.0) none (m 2028 12))

[<Fact>]
let ``REQ-MC-11.1 from the month a Person's Medicare begins, the Funded Ratio takes that Person's Part B and Part D premiums with no surcharge and their supplemental coverage, and no marketplace premium`` () =
    let check = Check()
    // The primary Person born 10 June 1962: marketplace February to May 2027 (64: 3.000), Medicare from June 2027 to
    // June 2031 (months 5 to 53). Levels: age-21 400, Medicare (Part B, Part D and supplemental, the level's sum) 300;
    // the spouse none. At January 2027's end: 400 × 3 × Σ x^j (j = 1 … 4) + 300 × Σ x^j (j = 5 … 53).
    let c = medicareLife exemplarSpouse
    let none = healthLevel 0.0 0.0 0.0
    check.Within(1e-6, flowPv 1200.0 1 4 + flowPv 300.0 5 53, healthPvOn c (healthLevel 400.0 300.0 0.0) none (m 2027 1))
    // From June 2027's end, all Medicare: 300 × Σ x^j over the 48 months left, whatever the age-21 level.
    check.Within(1e-6, flowPv 300.0 1 48, healthPvOn c (healthLevel 999.0 300.0 0.0) none (m 2027 6))
    // The level the Life gives the Medicare months is Part B and Part D with no surcharge, plus supplemental coverage:
    // in January 2027, 209.40 + 41.33 + 220 × 1.045^(1/12), the supplemental configured at 220.
    let withSupplemental =
        lifeCase
            (F.setup born1962 |> horizon 69 (m 2030 12) |> RMT.configure (fun cfg -> { cfg with healthcare = { cfg.healthcare with supplementalPerPersonMonthlyToday = RMT.today 220.0 } }))
            (zeroFuture ())
            (m 2027 1)
            (fun fx -> F.putCash fx 100000.0)
    let level = FR.personHealthLevel (retirementOf withSupplemental RM.Payable) (m 2027 1) |> orFail
    check.Near(209.40 + 41.33 + 220.0 * Math.Pow(1.045, 1.0 / 12.0), float level.medicare)

[<Fact>]
let ``REQ-MC-11.1 the Funded Ratio moves each Person to Medicare at their own Medicare month: with one Person on Medicare, it holds the other's marketplace premium only until the other's Medicare month`` () =
    let check = Check()
    // The primary Person born 10 June 1962 (Medicare from June 2027); the spouse born 20 November 1963 (65 on 20
    // November 2028: Medicare from November 2028). Both levels: age-21 400, Medicare 300. At December 2027's end (42
    // months left, to June 2031) the primary Person is on Medicare: 300 × Σ x^j (j = 1 … 42); the spouse (64: 3.000) on
    // the marketplace January to October 2028, 1,200 × Σ x^j (j = 1 … 10), then Medicare, 300 × Σ x^j (j = 11 … 42).
    let c = medicareLife (LocalDate(1963, 11, 20))
    let both = healthLevel 400.0 300.0 0.0
    let expected = flowPv 300.0 1 42 + flowPv 1200.0 1 10 + flowPv 300.0 11 42
    check.Within(1e-6, expected, healthPvOn c both both (m 2027 12))
    // The spouse alone: her marketplace premium stops at her own Medicare month, not at the primary Person's.
    check.Within(1e-6, flowPv 1200.0 1 10 + flowPv 300.0 11 42, healthPvOn c (healthLevel 0.0 0.0 0.0) both (m 2027 12))

[<Fact>]
let ``REQ-MC-11.1 the Funded Ratio takes each Person's out-of-pocket costs in every month to the Horizon, before and after their Medicare month`` () =
    let check = Check()
    // The primary Person born 10 June 1962 (Medicare from June 2027), the Horizon June 2031: out-of-pocket 100 a month
    // for the primary Person and 50 for the spouse, nothing else: 150 × Σ x^j (j = 1 … 53) at January 2027's end, and
    // 150 × Σ x^j (j = 1 … 48) at June 2027's.
    let c = medicareLife exemplarSpouse
    check.Within(1e-6, flowPv 150.0 1 53, healthPvOn c (healthLevel 0.0 0.0 100.0) (healthLevel 0.0 0.0 50.0) (m 2027 1))
    check.Within(1e-6, flowPv 150.0 1 48, healthPvOn c (healthLevel 0.0 0.0 100.0) (healthLevel 0.0 0.0 50.0) (m 2027 6))

[<Fact>]
let ``REQ-MC-11.1 a premium a Person does not pay yet enters the Funded Ratio at the level the Life's rules give it in the month, grown from there at expected inflation plus the medical trend`` () =
    let check = Check()
    // A Life: the primary Person born 10 June 1962 on the marketplace in January 2027, on Medicare from June 2027 (not
    // yet paid in January); the spouse (born 3 September 1978) on the marketplace throughout. Benchmark 420, no
    // out-of-pocket or supplemental; household cash 500,000; judged at expected inflation 3%. At January 2027's end the
    // Medicare months (5 to 53) enter at January 2027's Part B 209.40 and Part D 41.33, grown at x a month (not at the
    // rules data's later years' premiums); the marketplace months at 420 × 1.045^(1/12) × each Person's ratio.
    let c =
        lifeCase (F.setup born1962 |> horizon 69 (m 2030 12) |> RMT.configure (RMT.withHealthcare 420.0 0.0)) (zeroFuture ()) (m 2027 1) (fun fx ->
            F.putCash fx 500000.0)
    let i = { inputs c with fundedRatioRates = ratesAt 0.03 c.fx.ctx }
    let ratio, cash = ratioAt i c (pairOf 500000.0 0.0) (m 2027 1)
    let level21 = 420.0 * Math.Pow(1.045, 1.0 / 12.0)
    let pv = marketplacePv level21 [ born1962 ] 4 + flowPv (209.40 + 41.33) 5 53 + marketplacePv level21 [ exemplarSpouse ] 53
    check.Near(cash / pv, ratioOf ratio)
    // The Medicare level at January 2027 is the Life's rules' for that month, though the primary Person pays none yet.
    let r = retirementOf c RM.Payable
    let january = FR.personHealthLevel r (m 2027 1) |> orFail
    check.Near(209.40 + 41.33, float january.medicare)

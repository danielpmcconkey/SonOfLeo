module Tests.Isolated.MonteCarlo.RetirementMonth

open Xunit
open NodaTime
open App.Utility.IAppError
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Tests.Isolated.MonteCarlo.WorkingLife

module Exemplar = Tests.Helpers.MonteCarloExemplar
module LS = Business.FinancialServices.MonteCarlo.LifeState
module Ctx = Business.FinancialServices.MonteCarlo.InitialState
module Start = Business.FinancialServices.MonteCarlo.StartState
module WLife = Business.FinancialServices.MonteCarlo.WorkingLife
module RM = Business.FinancialServices.MonteCarlo.RetirementMonth
module TS = Business.FinancialServices.MonteCarlo.TaxSettlement
module PV = Business.FinancialServices.MonteCarlo.PlanValues
module F = Tests.Isolated.MonteCarlo.Funding

// The retirement month (slice 8): what each step of a month does after, and before, the Retirement Date.
// The order of the steps is REQ-MC-7.1's, tested on the whole Life in slice 10.
//
// Each test lives the exemplar household (as of 15 December 2026) on Funding.fs's harness: the `quiet`
// configuration made `plain` (no Floor Lines, Lump Sums, Loans, rental, spouse income, carried losses or
// healthcare cost) and then given only what the test is about; every holding, household cash and Roth basis
// emptied (each account's prior December 31 balance with them) and the test's own money put in. The Future
// starts in December 2026 (its month 0; January 2027 is month 1, December 2027 month 12) and is zero in every
// series unless the test sets one. Months before the
// Retirement Date are lived through the working life's step (WorkingLife.step); months from it through the
// retirement month's steps (RetirementMonth.grow, .income, .outflows, .fundStep), on a tax year started at
// the Retirement Date (TaxSettlement.start). Expected figures are by hand beside each test.
//
// Persons: the primary Person born 15 January 1970 (57 in 2027, under 59½) and the exemplar spouse born
// 3 September 1978 (48, 49 from September 2027) unless the test says otherwise. Neither claims Social Security
// before 2040.
//
// Rules data (MonteCarloRules.md): federal 2027 joint standard deduction 33,200, 10% to 25,600 of taxable
// income, then 12% to 104,050; North Carolina 2027 flat 3.49% on federal AGI less its joint standard
// deduction 25,500; the age curve (§9.5): 49 → 1.706, 56 → 2.333, 57 → 2.437; the default medical trend
// 4.5% a year over consumer prices (§10.1), so twelve months from the as-of month grow a healthcare amount by
// exactly 1.045 when prices are flat.

// ---------------------------------------------------------------------------------------------
// Harness (also used by TaxSettlement.fs and RmdConversion.fs)
// ---------------------------------------------------------------------------------------------

let usd (x: float) = x * 1.0<usd>

let today (x: float) = x * 1.0<usdToday>

/// The quiet exemplar with nothing charged after the Retirement Date.
let plain (c: Configuration) : Configuration =
    { c with
        floor = []
        lumpSums = []
        loans = []
        ledger = { c.ledger with excludedLiabilities = c.ledger.excludedLiabilities @ [ "X-2100" ] }
        rental = None
        spouseIncome = None
        carriedFromWorkingLife = noneCarried
        healthcare =
            { c.healthcare with
                benchmarkPremiumAge21Today = today 0.0
                outOfPocketPerPersonYearToday = today 0.0
                supplementalPerPersonMonthlyToday = today 0.0 } }

let futureMonths = 360

/// A Future from December 2026 with every series zero; a test sets the months it is about.
let zeroFuture () : Future =
    { firstMonth = m 2026 12
      months = futureMonths
      stockTotal = Array.zeroCreate futureMonths
      bondTotal = Array.zeroCreate futureMonths
      cash = Array.zeroCreate futureMonths
      inflation = Array.zeroCreate futureMonths
      stockYield = 0.0
      bondYield = 0.0 }

/// The Future's index of a month.
let at (year: int) (month: int) = Month.monthsFrom (m 2026 12) (m year month)

/// Funding.fs's build on the plain configuration and the Future given.
let buildOn (x: F.Setup) (future: Future) : F.Fx =
    let persons =
        Exemplar.persons
        |> List.map (fun p ->
            if p.name = Exemplar.primaryName then { p with birthdate = x.primaryBorn }
            elif p.name = Exemplar.spouseName then { p with birthdate = x.spouseBorn }
            else p)
    let investment =
        (Exemplar.investmentAccounts
         |> List.map (fun a -> if a.accountName = F.acctHsa then { a with owners = [ x.hsaOwner ] } else a))
        @ (x.extra |> List.map fst)
    let start =
        Start.create Exemplar.asOf persons investment Exemplar.cashAccounts Exemplar.liabilities Exemplar.properties
        |> Result.defaultWith (fun ps -> failwith ((toAppError (StartStateInvalid ps)).ToMessage()))
    let c0 = plain (quiet ())
    let c = x.configure { c0 with accounts = c0.accounts @ (x.extra |> List.map snd) }
    let h =
        HouseholdConfig.create start c
        |> Result.defaultWith (fun ps -> failwith ((toAppError (HouseholdConfigurationInvalid ps)).ToMessage()))
    let ctx = Ctx.prepare h rules.Value settings.Value |> orFail
    let tables = tablesFor h future
    let s = Ctx.create ctx tables.rulesYears[0] |> orFail
    for slot in 0 .. s.layout.slotCount - 1 do
        LS.setSlotValue slot 0.0<usd> s
        LS.setSlotBasis slot 0.0<usd> s
    LS.setHouseholdCash 0.0<usd> s
    for a in 0 .. ctx.runTables.accounts.Length - 1 do
        LS.setContributionBasis a 0.0<usd> s
    LS.setHsaUnreimbursed 0.0<usd> s
    LS.recordDecember31Balances s
    { ctx = ctx; tables = tables; s = s }

let configure (f: Configuration -> Configuration) (x: F.Setup) : F.Setup = { x with configure = x.configure >> f }

let withHsaOwner (owner: string) (x: F.Setup) : F.Setup = { x with hsaOwner = owner }

let primaryBorn (born: LocalDate) (x: F.Setup) : F.Setup = { x with primaryBorn = born }

let basic () = F.setup F.bornJan1970

/// The retirement month's fixed inputs for a Retirement Date. The primary Person's earnings for the years the
/// state has not lived are taken as 100,000 (they only enter Social Security, which no test here pays before 2040
/// unless it says so).
let retire (fx: F.Fx) (future: Future) (retirementDate: Month.Month) (spouseIncomeCounted: bool) : RM.Retirement =
    for year in Month.year (firstMonth fx.ctx.household) .. Month.year retirementDate - 1 do
        if System.Double.IsNaN(float (LS.earnings year fx.s)) then
            LS.setEarnings year (usd 100000.0) fx.s
    RM.prepare fx.ctx future fx.tables retirementDate RM.Payable spouseIncomeCounted fx.s |> orFail

let taxStart (fx: F.Fx) (retirementDate: Month.Month) : TS.TaxState = TS.start fx.ctx retirementDate fx.s

/// Lives the working months given through WorkingLife.step, returning the last month's result.
let work (fx: F.Fx) (future: Future) (months: Month.Month list) : WLife.WorkingMonth list =
    months |> List.map (fun month -> WLife.step fx.ctx future fx.tables month fx.s |> orFail)

let monthsBetween (first: Month.Month) (last: Month.Month) : Month.Month list =
    [ 0 .. Month.monthsFrom first last ] |> List.map (fun k -> first |> Month.addMonths k)

/// The retirement month's steps 1 to 5 for each month given, nothing planned unless the plan says.
let retireThrough (r: RM.Retirement) (plan: PV.PlanValues) (months: Month.Month list) (t: TS.TaxState) (s: LS.LifeState) =
    months
    |> List.fold
        (fun (t, results) month ->
            let _, result, t' = RM.step r month plan t s |> orFail
            t', results @ [ result ])
        (t, [])

let cash (fx: F.Fx) = float (LS.householdCash fx.s)

let slotOf (fx: F.Fx) (name: string) (c: AssetClass) = Ctx.positionSlot fx.ctx (F.idx fx name) c

let basisIn (fx: F.Fx) (name: string) (c: AssetClass) = float (LS.slotBasis (slotOf fx name c) fx.s)

let setBasis (fx: F.Fx) (name: string) (c: AssetClass) (amount: float) =
    LS.setSlotBasis (slotOf fx name c) (usd amount) fx.s

let fixedLine (name: string) (monthly: float) : FloorLine =
    { name = name
      monthlyToday = today monthly
      indexation = FixedNominal
      startsAt = StartsAtRetirementDate
      endsAt = NoEnd
      rentalExpenseOf = None }

let pricedLine (name: string) (monthly: float) : FloorLine = { fixedLine name monthly with indexation = ConsumerPrices }

let lumpSum (amount: float) (month: Month.Month) (funding: LumpSumFunding) : LumpSum =
    { name = "Example lump sum"
      amountToday = today amount
      month = month
      funding = funding }

let withFloor (lines: FloorLine list) (c: Configuration) = { c with floor = lines }

let withLumpSums (sums: LumpSum list) (c: Configuration) = { c with lumpSums = sums }

let withSpouseIncome (monthly: float) (indexation: Indexation) (endMonth: Month.Month) (c: Configuration) =
    { c with
        spouseIncome =
            Some
                { monthlyToday = today monthly
                  indexation = indexation
                  endMonth = endMonth } }

let withHealthcare (benchmark: float) (outOfPocketYear: float) (c: Configuration) =
    { c with
        healthcare =
            { c.healthcare with
                benchmarkPremiumAge21Today = today benchmark
                outOfPocketPerPersonYearToday = today outOfPocketYear } }

let planWith (instalment: float) (creditShare: float) : PV.PlanValues =
    { PV.nothingPlanned with
        taxInstalment = usd instalment
        creditShare = usd creditShare }

let outflowsIn (r: RM.Retirement) (month: Month.Month) (plan: PV.PlanValues) (t: TS.TaxState) : RM.MonthOutflows =
    RM.outflows r month plan t |> orFail

let isFalse (message: string) (condition: bool) = Assert.False(condition, message)

// =============================================================================
// REQ-MC-3.12 — the spouse's income
// =============================================================================

[<Fact>]
let ``REQ-MC-3.12 outside the spouse-income sensitivity a configured spouse income stream adds nothing to household cash in any month`` () =
    // A 3,000-a-month fixed spouse income to 2040-08, not counted: each month of 2027 from a January Retirement
    // Date adds nothing to household cash (0), and the month's income records no spouse income.
    let future = zeroFuture ()
    let fx = buildOn (basic () |> configure (withSpouseIncome 3000.0 FixedNominal (m 2040 8))) future
    let r = retire fx future (m 2027 1) false
    for month in monthsOf 2027 do
        let income = RM.income r month fx.s |> orFail
        near 0.0 (cash fx)
        near 0.0 (float income.spouseIncome)

[<Fact>]
let ``REQ-MC-3.12 REQ-MC-3.4 in the spouse-income sensitivity the spouse's income is paid to household cash in each month from the Retirement Date's month to its end month inclusive, and in no other month`` () =
    // Fixed 3,000 a month ending 2027-08; Retirement Date 2027-03. January and February 2027 are working
    // months: household cash stays 0. March to August each add 3,000 (6,000 … 18,000 cumulative); September to
    // December add nothing (18,000).
    let future = zeroFuture ()
    let fx = buildOn (basic () |> configure (withSpouseIncome 3000.0 FixedNominal (m 2027 8))) future
    work fx future [ m 2027 1; m 2027 2 ] |> ignore
    near 0.0 (cash fx)
    let r = retire fx future (m 2027 3) true
    let expected = [ 3000.0; 6000.0; 9000.0; 12000.0; 15000.0; 18000.0; 18000.0; 18000.0; 18000.0; 18000.0 ]
    for month, total in List.zip (monthsBetween (m 2027 3) (m 2027 12)) expected do
        RM.income r month fx.s |> orFail |> ignore
        near total (cash fx)

[<Fact>]
let ``REQ-MC-3.12 in the spouse-income sensitivity a fixed spouse income is paid at its configured amount in every month whatever the Life's inflation`` () =
    // Fixed 3,000 a month; prices rise 1% every month. June 2027, December 2028 and June 2030 each pay 3,000.
    let future = { zeroFuture () with inflation = Array.create futureMonths 0.01 }
    let fx = buildOn (basic () |> configure (withSpouseIncome 3000.0 FixedNominal (m 2040 8))) future
    let r = retire fx future (m 2027 1) true
    for month in [ m 2027 6; m 2028 12; m 2030 6 ] do
        near 3000.0 (float (RM.income r month fx.s |> orFail).spouseIncome)

[<Fact>]
let ``REQ-MC-3.12 REQ-MC-3.3 in the spouse-income sensitivity a price-indexed spouse income is paid at its configured amount compounded by the Life's monthly inflation from the as-of date`` () =
    // 3,000 today, indexed by prices; inflation 1% in January 2027, 2% in February, −0.5% in March, none in
    // any other month. June 2027: 3,000 × 1.01 × 1.02 × 0.995 = 3,075.147.
    let future = zeroFuture ()
    future.inflation[at 2027 1] <- 0.01
    future.inflation[at 2027 2] <- 0.02
    future.inflation[at 2027 3] <- -0.005
    let fx = buildOn (basic () |> configure (withSpouseIncome 3000.0 ConsumerPrices (m 2040 8))) future
    let r = retire fx future (m 2027 1) true
    near 3075.147 (float (RM.income r (m 2027 6) fx.s |> orFail).spouseIncome)

[<Fact>]
let ``REQ-MC-3.3 REQ-MC-3.12 in the spouse-income sensitivity a price-indexed spouse income paid in a month includes that month's own inflation`` () =
    // 3,000 today, indexed by prices; inflation 1% in June 2027 alone: May 2027 pays 3,000, June 3,030.
    let future = zeroFuture ()
    future.inflation[at 2027 6] <- 0.01
    let fx = buildOn (basic () |> configure (withSpouseIncome 3000.0 ConsumerPrices (m 2040 8))) future
    let r = retire fx future (m 2027 1) true
    near 3000.0 (float (RM.income r (m 2027 5) fx.s |> orFail).spouseIncome)
    near 3030.0 (float (RM.income r (m 2027 6) fx.s |> orFail).spouseIncome)

[<Fact>]
let ``REQ-MC-3.12 in the spouse-income sensitivity the year's spouse income is taxed as wages, raising the year's ordinary income by its amount and leaving net investment income unchanged`` () =
    // Fixed 3,000 a month, counted, Retirement Date January 2027, nothing else earned: the year's wages are
    // 36,000, its ordinary taxable income 36,000 − 33,200 = 2,800, and its net investment income 0.
    let future = zeroFuture ()
    let fx = buildOn (basic () |> configure (withSpouseIncome 3000.0 FixedNominal (m 2040 8))) future
    let r = retire fx future (m 2027 1) true
    let t, _ = retireThrough r PV.nothingPlanned (monthsOf 2027) (taxStart fx (m 2027 1)) fx.s
    let year = TS.yearTax r.settings t |> orFail
    near 36000.0 (float t.income.wages)
    near 2800.0 (float year.result.ordinaryTaxableIncome)
    near 0.0 (float year.result.netInvestmentIncome)

// =============================================================================
// REQ-MC-3.14 — Lump Sums
// =============================================================================

[<Fact>]
let ``REQ-MC-3.14 a Lump Sum's charge in its month is its today's-dollar amount grown by the Life's inflation from the as-of date to that month`` () =
    // 20,000 today in June 2027, Retirement Date January 2027; prices rise 1% in each month January to June
    // 2027 and are flat before. The charge includes June's own inflation (slice 8 ruling 3): 20,000 × 1.01⁶ =
    // 21,230.403012.
    let future = zeroFuture ()
    for k in at 2027 1 .. at 2027 6 do
        future.inflation[k] <- 0.01
    let fx = buildOn (basic () |> configure (withLumpSums [ lumpSum 20000.0 (m 2027 6) Portfolio ])) future
    let r = retire fx future (m 2027 1) false
    near 21230.403012 (float (outflowsIn r (m 2027 6) PV.nothingPlanned (taxStart fx (m 2027 1))).lumpSums)

/// Brokerage 50,000 in stocks, the 401k 30,000, the Rollover IRA 20,000, household cash 5,000.
let private pots (fx: F.Fx) (brokerage: float) =
    F.put fx F.acctBrokerage Stocks brokerage
    F.put fx F.acct401k Stocks 30000.0
    F.put fx F.acctRolloverIra Stocks 20000.0
    F.putCash fx 5000.0

[<Fact>]
let ``REQ-MC-3.14 before the Retirement Date a Portfolio Lump Sum is paid in its month by selling brokerage holdings worth its amount, no other account drawn`` () =
    // A 10,000 Portfolio Lump Sum in March 2027, a working month. The brokerage 50,000 → 40,000; the 401k
    // 30,000, the IRA 20,000 and household cash 5,000 unchanged.
    let future = zeroFuture ()
    let fx = buildOn (basic () |> configure (withLumpSums [ lumpSum 10000.0 (m 2027 3) Portfolio ])) future
    pots fx 50000.0
    let w = work fx future [ m 2027 3 ] |> List.head
    near 10000.0 (float w.lumpSum)
    near 40000.0 (F.bal fx F.acctBrokerage)
    near 30000.0 (F.bal fx F.acct401k)
    near 20000.0 (F.bal fx F.acctRolloverIra)
    near 5000.0 (cash fx)

[<Fact>]
let ``REQ-MC-3.3 REQ-MC-3.14 before the Retirement Date a Portfolio Lump Sum's amount in its month is its today's-dollar amount grown by the Life's inflation from the as-of date through that month`` () =
    // 10,000 today in March 2027, a working month; prices rise 1% in each month January to March 2027. March's
    // own inflation included: 10,000 × 1.01³ = 10,303.01 sold, the brokerage 50,000 → 39,696.99.
    let future = zeroFuture ()
    for k in at 2027 1 .. at 2027 3 do
        future.inflation[k] <- 0.01
    let fx = buildOn (basic () |> configure (withLumpSums [ lumpSum 10000.0 (m 2027 3) Portfolio ])) future
    pots fx 50000.0
    let w = work fx future [ m 2027 3 ] |> List.head
    near 10303.01 (float w.lumpSum)
    near 39696.99 (F.bal fx F.acctBrokerage)

[<Fact>]
let ``REQ-MC-3.14 before the Retirement Date a Portfolio Lump Sum larger than the brokerage empties the brokerage, draws neither household cash nor any other account, and does not make the Life bankrupt`` () =
    // 10,000 in March 2027 against a 6,000 brokerage: the brokerage 0, the remaining 4,000 paid from earnings
    // (not modelled); household cash 5,000, the 401k 30,000 and the IRA 20,000 unchanged; April's working month
    // follows as usual (the step succeeds, nothing more sold).
    let future = zeroFuture ()
    let fx = buildOn (basic () |> configure (withLumpSums [ lumpSum 10000.0 (m 2027 3) Portfolio ])) future
    pots fx 6000.0
    let w = work fx future [ m 2027 3; m 2027 4 ]
    near 0.0 (F.bal fx F.acctBrokerage)
    near 4000.0 (float w.Head.lumpSumFromEarnings)
    near 5000.0 (cash fx)
    near 30000.0 (F.bal fx F.acct401k)
    near 20000.0 (F.bal fx F.acctRolloverIra)
    near 0.0 (float w[1].lumpSum)

[<Fact>]
let ``REQ-MC-3.14 before the Retirement Date an Earnings Lump Sum sells nothing and leaves every Portfolio balance unchanged`` () =
    // A 10,000 Earnings Lump Sum in March 2027: nothing charged (0); brokerage 50,000, 401k 30,000, IRA 20,000,
    // household cash 5,000.
    let future = zeroFuture ()
    let fx = buildOn (basic () |> configure (withLumpSums [ lumpSum 10000.0 (m 2027 3) Earnings ])) future
    pots fx 50000.0
    let w = work fx future [ m 2027 3 ] |> List.head
    near 0.0 (float w.lumpSum)
    near 50000.0 (F.bal fx F.acctBrokerage)
    near 30000.0 (F.bal fx F.acct401k)
    near 20000.0 (F.bal fx F.acctRolloverIra)
    near 5000.0 (cash fx)

[<Fact>]
let ``REQ-MC-3.14 before the Retirement Date selling appreciated brokerage holdings for a Portfolio Lump Sum adds no tax to any required outflow`` () =
    // Brokerage 50,000 of stocks with cost basis 10,000 (a gain of 40,000); a 10,000 Portfolio Lump Sum in March
    // 2027. The month's required outflow is the 10,000 alone and exactly 10,000 is sold: brokerage 40,000,
    // household cash 5,000 unchanged.
    let future = zeroFuture ()
    let fx = buildOn (basic () |> configure (withLumpSums [ lumpSum 10000.0 (m 2027 3) Portfolio ])) future
    pots fx 50000.0
    setBasis fx F.acctBrokerage Stocks 10000.0
    let w = work fx future [ m 2027 3 ] |> List.head
    near 10000.0 (float w.lumpSum)
    near 40000.0 (F.bal fx F.acctBrokerage)
    near 5000.0 (cash fx)

[<Fact>]
let ``REQ-MC-3.14 REQ-MC-7.10 a gain realised selling brokerage holdings for a Portfolio Lump Sum before the Retirement Date, in the Retirement Date's year, is not in that year's taxed income`` () =
    // As above: 10,000 sold in March 2027 from 50,000 with basis 10,000 realises a long-term gain of 8,000
    // (basis sold 2,000). Retirement Date June 2027: the year's taxed income starts with no gain, long or short.
    let future = zeroFuture ()
    let fx = buildOn (basic () |> configure (withLumpSums [ lumpSum 10000.0 (m 2027 3) Portfolio ])) future
    pots fx 50000.0
    setBasis fx F.acctBrokerage Stocks 10000.0
    let w = work fx future [ m 2027 3; m 2027 4; m 2027 5 ]
    near 8000.0 (w.Head.lumpSumSale |> Option.map (fun s -> float (s.longTermGain + s.shortTermGain)) |> Option.defaultValue 0.0)
    let t = taxStart fx (m 2027 6)
    near 0.0 (float t.income.longTermGains)
    near 0.0 (float t.income.shortTermGains)

[<Fact>]
let ``REQ-MC-3.14 from the Retirement Date an Earnings Lump Sum is a required outflow of its month at the same amount as a Portfolio Lump Sum`` () =
    // 10,000 today in June 2027, prices flat, Retirement Date January 2027: charged 10,000 in June whether its
    // configured funding is Earnings or Portfolio, and the month's required outflows total 10,000.
    for funding in [ Earnings; Portfolio ] do
        let future = zeroFuture ()
        let fx = buildOn (basic () |> configure (withLumpSums [ lumpSum 10000.0 (m 2027 6) funding ])) future
        let r = retire fx future (m 2027 1) false
        let out = outflowsIn r (m 2027 6) PV.nothingPlanned (taxStart fx (m 2027 1))
        near 10000.0 (float out.lumpSums)
        near 10000.0 (float out.total)

[<Fact>]
let ``REQ-MC-3.14 an Earnings Lump Sum in the Retirement Date's own month is a required outflow of that month at the same amount as a Portfolio Lump Sum`` () =
    // 10,000 today in June 2027, the Retirement Date's month, prices flat: 10,000 charged in June for either
    // funding.
    for funding in [ Earnings; Portfolio ] do
        let future = zeroFuture ()
        let fx = buildOn (basic () |> configure (withLumpSums [ lumpSum 10000.0 (m 2027 6) funding ])) future
        let r = retire fx future (m 2027 6) false
        let out = outflowsIn r (m 2027 6) PV.nothingPlanned (taxStart fx (m 2027 6))
        near 10000.0 (float out.lumpSums)
        near 10000.0 (float out.total)

[<Fact>]
let ``REQ-MC-3.14 a Lump Sum still to come adds the present value of its inflated amount in its month to the Funded Ratio's present value, and a Lump Sum already paid adds nothing`` () =
    let check = Check()
    // A 10,000 (today) Portfolio Lump Sum in March 2028; Retirement Date January 2027; expected inflation 3%, the
    // configured real discount rate r. The Funded Ratio's present value at a month's end (price level 1 there, no
    // healthcare, no Social Security counted) with the Lump Sum less the one without it: for a month m months before
    // March 2028, 10,000 grown m months at expected inflation, 1.03^(m/12), and discounted m months at
    // ((1 + r) × 1.03)^(m/12): 10,000 / (1 + r)^(m/12). December 2027 (m = 3) and February 2028 (m = 1) add that;
    // March 2028's own end and June 2028's add nothing, the Lump Sum paid.
    let pvAt (sums: LumpSum list) (month: Month.Month) =
        let fx = buildOn (basic () |> configure (withLumpSums sums)) (zeroFuture ())
        let r = (configuration fx.ctx.household).test.realDiscountRate
        let rates = FundedRatio.rates 0.03 r fx.ctx.settings.medicalTrend fx.ctx.settings.realWageDifferential
        let a = FundedRatio.annuities rates (FundedRatio.scheduleFor fx.ctx (m 2027 1) RM.Payable |> Result.defaultWith (fun e -> failwith $"{e}"))
        let noHealth: FundedRatio.PersonHealthLevel = { benchmarkAge21 = 0.0<usd>; medicare = 0.0<usd>; outOfPocket = 0.0<usd> }
        let levels: FundedRatio.Levels =
            { prices = 1.0<usd/usdToday>
              healthcare = [ noHealth; noHealth ]
              socialSecurity = [] }
        r, float (FundedRatio.presentValue a month levels)
    let added (month: Month.Month) =
        let r, withLump = pvAt [ lumpSum 10000.0 (m 2028 3) Portfolio ] month
        let _, without = pvAt [] month
        r, withLump - without
    let r, december = added (m 2027 12)
    check.Near(10000.0 / System.Math.Pow(1.0 + r, 3.0 / 12.0), december)
    check.Near(10000.0 / System.Math.Pow(1.0 + r, 1.0 / 12.0), snd (added (m 2028 2)))
    check.Near(0.0, snd (added (m 2028 3)))
    check.Near(0.0, snd (added (m 2028 6)))

// =============================================================================
// REQ-MC-7.4 — returns, income and their tax
// =============================================================================

/// January 2027: stocks return 2% in total with a 0.2% income yield; bonds 1% with 0.3%; cash 0.4%.
let private januaryReturns () =
    let f = zeroFuture ()
    f.stockTotal[at 2027 1] <- 0.02
    f.bondTotal[at 2027 1] <- 0.01
    f.cash[at 2027 1] <- 0.004
    { f with stockYield = 0.002; bondYield = 0.003 }

[<Fact>]
let ``REQ-MC-7.4 a brokerage stock or bond holding before the Retirement Date ends the month at its value grown by the month's total return, the income yield not added on top`` () =
    // Brokerage stocks 100,000 and bonds 50,000 grow in January 2027 to 102,000 and 50,500 (not 102,200 and
    // 50,650).
    let future = januaryReturns ()
    let fx = buildOn (basic ()) future
    F.put fx F.acctBrokerage Stocks 100000.0
    F.put fx F.acctBrokerage Bonds 50000.0
    WLife.grow future (m 2027 1) fx.s
    near 102000.0 (F.classIn fx F.acctBrokerage Stocks)
    near 50500.0 (F.classIn fx F.acctBrokerage Bonds)

[<Fact>]
let ``REQ-MC-7.4 before the Retirement Date a brokerage holding's month's income, its value times the asset class's monthly income yield, raises its cost basis by that amount and leaves household cash unchanged`` () =
    // Stocks 100,000 (basis 100,000) earn 200, bonds 50,000 (basis 50,000) earn 150: bases 100,200 and 50,150;
    // household cash 1,000 with a zero cash return stays 1,000.
    let future = { januaryReturns () with cash = Array.zeroCreate futureMonths }
    let fx = buildOn (basic ()) future
    F.put fx F.acctBrokerage Stocks 100000.0
    F.put fx F.acctBrokerage Bonds 50000.0
    F.putCash fx 1000.0
    WLife.grow future (m 2027 1) fx.s
    near 100200.0 (basisIn fx F.acctBrokerage Stocks)
    near 50150.0 (basisIn fx F.acctBrokerage Bonds)
    near 1000.0 (cash fx)

[<Fact>]
let ``REQ-MC-7.4 from the Retirement Date a brokerage holding ends the month at its value grown by the price return alone, the total return less the monthly income yield`` () =
    // Retirement Date January 2027: stocks 100,000 × (1 + 0.02 − 0.002) = 101,800; bonds 50,000 × (1 + 0.01 −
    // 0.003) = 50,350.
    let future = januaryReturns ()
    let fx = buildOn (basic ()) future
    F.put fx F.acctBrokerage Stocks 100000.0
    F.put fx F.acctBrokerage Bonds 50000.0
    RM.grow future (m 2027 1) fx.s |> ignore
    near 101800.0 (F.classIn fx F.acctBrokerage Stocks)
    near 50350.0 (F.classIn fx F.acctBrokerage Bonds)

[<Fact>]
let ``REQ-MC-7.4 from the Retirement Date a brokerage holding's month's income, its value times the asset class's monthly income yield, is paid to household cash and leaves its cost basis unchanged`` () =
    // Stocks' 200 and bonds' 150 go to household cash: 1,000 → 1,350 (its own cash return zero); bases stay
    // 100,000 and 50,000.
    let future = { januaryReturns () with cash = Array.zeroCreate futureMonths }
    let fx = buildOn (basic ()) future
    F.put fx F.acctBrokerage Stocks 100000.0
    F.put fx F.acctBrokerage Bonds 50000.0
    F.putCash fx 1000.0
    RM.grow future (m 2027 1) fx.s |> ignore
    near 1350.0 (cash fx)
    near 100000.0 (basisIn fx F.acctBrokerage Stocks)
    near 50000.0 (basisIn fx F.acctBrokerage Bonds)

[<Fact>]
let ``REQ-MC-7.4 brokerage stock income from the Retirement Date counts in its year's taxed income as qualified dividends, not ordinary income`` () =
    // Stocks 100,000 alone, January 2027 from a January Retirement Date: 200 of qualified dividends, no interest.
    let future = januaryReturns ()
    let fx = buildOn (basic ()) future
    F.put fx F.acctBrokerage Stocks 100000.0
    let r = retire fx future (m 2027 1) false
    let _, t = RM.growStep r (m 2027 1) (taxStart fx (m 2027 1)) fx.s
    near 200.0 (float t.income.qualifiedDividends)
    near 0.0 (float t.income.interest)

[<Fact>]
let ``REQ-MC-7.4 brokerage bond income from the Retirement Date counts in its year's taxed income as ordinary income, not as qualified dividends`` () =
    // Bonds 50,000 alone: 150 of interest, no qualified dividends.
    let future = januaryReturns ()
    let fx = buildOn (basic ()) future
    F.put fx F.acctBrokerage Bonds 50000.0
    let r = retire fx future (m 2027 1) false
    let _, t = RM.growStep r (m 2027 1) (taxStart fx (m 2027 1)) fx.s
    near 150.0 (float t.income.interest)
    near 0.0 (float t.income.qualifiedDividends)

[<Fact>]
let ``REQ-MC-7.4 brokerage income paid to household cash in a month funds that month's outflows before any account is drawn`` () =
    // Stocks 100,000 return 0.3% in total, all of it a 0.3% yield: 300 to household cash, the holding stays
    // 100,000. A fixed 300 Floor Line from a January 2027 Retirement Date: household cash pays it (0 left),
    // stocks stay 100,000, the 401k's bonds (no return) 30,000, and no account is drawn.
    let future = { zeroFuture () with stockYield = 0.003 }
    future.stockTotal[at 2027 1] <- 0.003
    let fx = buildOn (basic () |> configure (withFloor [ fixedLine "Example fixed" 300.0 ])) future
    F.put fx F.acctBrokerage Stocks 100000.0
    F.put fx F.acct401k Bonds 30000.0
    let r = retire fx future (m 2027 1) false
    let _, result, _ = RM.step r (m 2027 1) PV.nothingPlanned (taxStart fx (m 2027 1)) fx.s |> orFail
    near 0.0 (cash fx)
    near 100000.0 (F.bal fx F.acctBrokerage)
    near 30000.0 (F.bal fx F.acct401k)
    near 0.0 (result.funded.withdrawnByAccount |> Array.sumBy float)

[<Fact>]
let ``REQ-MC-7.4 household cash outside tax-advantaged accounts earns the month's cash return on its balance, paid into household cash`` () =
    // Household cash 10,000 at January's 0.4%: 10,040.
    let future = januaryReturns ()
    let fx = buildOn (basic ()) future
    F.putCash fx 10000.0
    RM.grow future (m 2027 1) fx.s |> ignore
    near 10040.0 (cash fx)

[<Fact>]
let ``REQ-MC-7.4 the cash return household cash earns from the Retirement Date counts in its year's taxed income as ordinary interest, not as qualified dividends`` () =
    // Household cash 10,000 at 0.4% from a January 2027 Retirement Date: 40 of interest, no qualified dividends.
    let future = januaryReturns ()
    let fx = buildOn (basic ()) future
    F.putCash fx 10000.0
    let r = retire fx future (m 2027 1) false
    let _, t = RM.growStep r (m 2027 1) (taxStart fx (m 2027 1)) fx.s
    near 40.0 (float t.income.interest)
    near 0.0 (float t.income.qualifiedDividends)

/// Stocks in the 401k (100,000), bonds in the Rollover IRA (50,000), stocks in the Roth IRA (20,000), cash in the
/// HSA (10,000).
let private advantaged (fx: F.Fx) =
    F.put fx F.acct401k Stocks 100000.0
    F.put fx F.acctRolloverIra Bonds 50000.0
    F.put fx F.acctRothIra Stocks 20000.0
    F.put fx F.acctHsa Cash 10000.0

[<Fact>]
let ``REQ-MC-7.4 a month's negative cash return lowers household cash and the year's interest by its amount, so the year's interest is the net of its months`` () =
    // Household cash 10,000 from a January 2027 Retirement Date; the cash return 0.4% in January, −0.1% in
    // February. January: +40 (10,040); February: −10.04 (10,029.96). The year's interest 40 − 10.04 = 29.96.
    let future = januaryReturns ()
    future.cash[at 2027 2] <- -0.001
    let fx = buildOn (basic ()) future
    F.putCash fx 10000.0
    let r = retire fx future (m 2027 1) false
    let _, t = RM.growStep r (m 2027 1) (taxStart fx (m 2027 1)) fx.s
    let _, t = RM.growStep r (m 2027 2) t fx.s
    near 10029.96 (cash fx)
    near 29.96 (float t.income.interest)

[<Fact>]
let ``REQ-MC-7.4 from the Retirement Date a brokerage cash holding's month's return is paid to household cash as interest, the holding and its cost basis unchanged`` () =
    // Brokerage cash 10,000 (basis 10,000) at January's 0.4%: 40 to household cash, all of it interest; the holding
    // stays 10,000 at basis 10,000.
    let future = januaryReturns ()
    let fx = buildOn (basic ()) future
    F.put fx F.acctBrokerage Cash 10000.0
    setBasis fx F.acctBrokerage Cash 10000.0
    let r = retire fx future (m 2027 1) false
    let _, t = RM.growStep r (m 2027 1) (taxStart fx (m 2027 1)) fx.s
    near 40.0 (cash fx)
    near 40.0 (float t.income.interest)
    near 10000.0 (F.classIn fx F.acctBrokerage Cash)
    near 10000.0 (basisIn fx F.acctBrokerage Cash)

[<Fact>]
let ``REQ-MC-7.4 a holding in a tax-deferred, Roth or HSA account grows by the month's total return and pays nothing to household cash`` () =
    // January 2027 from a January Retirement Date: 401k 102,000; IRA 50,500; Roth IRA 20,400; HSA cash 10,040;
    // household cash stays 0.
    let future = januaryReturns ()
    let fx = buildOn (basic ()) future
    advantaged fx
    RM.grow future (m 2027 1) fx.s |> ignore
    near 102000.0 (F.bal fx F.acct401k)
    near 50500.0 (F.bal fx F.acctRolloverIra)
    near 20400.0 (F.bal fx F.acctRothIra)
    near 10040.0 (F.bal fx F.acctHsa)
    near 0.0 (cash fx)

[<Fact>]
let ``REQ-MC-7.4 the returns of holdings in tax-deferred, Roth and HSA accounts add nothing to the year's taxed income`` () =
    // The same month: no interest and no qualified dividends recorded for the year.
    let future = januaryReturns ()
    let fx = buildOn (basic ()) future
    advantaged fx
    let r = retire fx future (m 2027 1) false
    let _, t = RM.growStep r (m 2027 1) (taxStart fx (m 2027 1)) fx.s
    near 0.0 (float t.income.interest)
    near 0.0 (float t.income.qualifiedDividends)

[<Fact>]
let ``REQ-MC-7.4 brokerage income and cash interest before the Retirement Date add no tax to any month's required outflows`` () =
    // Working month January 2027: brokerage stocks 100,000 earn their 0.2% yield (200, reinvested: 102,000 at
    // the 2% total return) and household cash 10,000 earns 40 (10,040). A 10,000 Portfolio Lump Sum that month
    // is the month's whole required outflow: exactly 10,000 is sold (brokerage 92,000), household cash 10,040.
    let future = januaryReturns ()
    let fx = buildOn (basic () |> configure (withLumpSums [ lumpSum 10000.0 (m 2027 1) Portfolio ])) future
    F.put fx F.acctBrokerage Stocks 100000.0
    F.putCash fx 10000.0
    let w = work fx future [ m 2027 1 ] |> List.head
    near 10000.0 (float w.lumpSum)
    near 92000.0 (F.bal fx F.acctBrokerage)
    near 10040.0 (cash fx)

// =============================================================================
// REQ-MC-7.5 — the Floor's indexation
// =============================================================================

[<Fact>]
let ``REQ-MC-7.5 a fixed nominal Floor Line charges its configured amount in every month, whatever the Life's inflation`` () =
    // A fixed 500 line from a January 2027 Retirement Date; prices rise 1% every month: 500 in June 2027,
    // December 2028 and June 2030.
    let future = { zeroFuture () with inflation = Array.create futureMonths 0.01 }
    let fx = buildOn (basic () |> configure (withFloor [ fixedLine "Example contract" 500.0 ])) future
    for month in [ m 2027 6; m 2028 12; m 2030 6 ] do
        near 500.0 (float (RM.floorCharge fx.ctx fx.tables (m 2027 1) month).total)

[<Fact>]
let ``REQ-MC-7.5 a price-indexed Floor Line's charge in a month is its configured amount compounded by each month's inflation of the Future from the as-of date to that month`` () =
    // 1,000 today, indexed by prices; 1% inflation in each month January to June 2027, none before. June 2027's
    // charge includes June's own inflation (slice 8 ruling 3): 1,000 × 1.01⁶ = 1,061.520150601.
    let future = zeroFuture ()
    for k in at 2027 1 .. at 2027 6 do
        future.inflation[k] <- 0.01
    let fx = buildOn (basic () |> configure (withFloor [ pricedLine "Example groceries" 1000.0 ])) future
    near 1061.520150601 (float (RM.floorCharge fx.ctx fx.tables (m 2027 1) (m 2027 6)).total)

// =============================================================================
// REQ-MC-7.6 — the month's required outflows
// =============================================================================

/// A Floor of 1,000 today indexed and 200 fixed; a 5,000 Portfolio Lump Sum in December 2027; an age-21 benchmark
/// premium of 400 today and out-of-pocket 2,400 a year per Person.
let private fullMonth (extra: FloorLine list) =
    basic ()
    |> configure (
        withFloor ([ pricedLine "Example living" 1000.0; fixedLine "Example contract" 200.0 ] @ extra)
        >> withLumpSums [ lumpSum 5000.0 (m 2027 12) Portfolio ]
        >> withHealthcare 400.0 2400.0
    )

[<Fact>]
let ``REQ-MC-7.6 a month's required outflows after the Retirement Date are the sum of the Floor Lines due, the Lump Sums, the healthcare premiums net of the month's credit share, the out-of-pocket costs and the month's tax instalment`` () =
    // December 2027 from a January 2027 Retirement Date, prices flat, twelve months of medical trend (× 1.045).
    // Floor 1,000 + 200 = 1,200; Lump Sum 5,000; marketplace: primary 57 (2.437) and spouse 49 (1.706), 400 ×
    // 4.143 × 1.045 = 1,731.774; credit share 300; out-of-pocket 2 × 200 × 1.045 = 418; tax instalment 250.
    // 1,200 + 5,000 + 1,731.774 − 300 + 418 + 250 = 8,299.774.
    let future = zeroFuture ()
    let fx = buildOn (fullMonth []) future
    let r = retire fx future (m 2027 1) false
    let out = outflowsIn r (m 2027 12) (planWith 250.0 300.0) (taxStart fx (m 2027 1))
    near 8299.774 (float out.total)

[<Fact>]
let ``REQ-MC-7.6 the Retirement Date's own month's required outflows are the full post-retirement sum: Floor Lines due, Lump Sums, healthcare and its tax instalment`` () =
    // The same December 2027 as the Retirement Date's own month, with a 500 line charged in that month alone:
    // 8,299.774 + 500 = 8,799.774.
    let future = zeroFuture ()
    let once =
        { pricedLine "Example transition" 500.0 with
            endsAt = EndsAtRetirementDate }
    let fx = buildOn (fullMonth [ once ]) future
    let r = retire fx future (m 2027 12) false
    let out = outflowsIn r (m 2027 12) (planWith 250.0 300.0) (taxStart fx (m 2027 12))
    near 8799.774 (float out.total)

[<Fact>]
let ``REQ-MC-7.6 a month's required outflows after the Retirement Date include the Medicare premiums of a Person on Medicare in place of that Person's marketplace premium`` () =
    // The household of the sum above with the primary Person born 10 May 1960 (on Medicare; the lookback year
    // 2025 at the configured 120,000, no surcharge): December 2027 from a January Retirement Date, prices flat.
    // Floor 1,200; Lump Sum 5,000; marketplace for the spouse alone, 49 (1.706): 400 × 1.706 × 1.045 = 713.108;
    // credit share 300; Medicare Part B 209.40 + Part D 41.33 = 250.73; out-of-pocket 418; tax instalment 250.
    // 1,200 + 5,000 + 713.108 − 300 + 250.73 + 418 + 250 = 7,531.838.
    let future = zeroFuture ()
    let fx = buildOn (fullMonth [] |> primaryBorn (LocalDate(1960, 5, 10))) future
    let r = retire fx future (m 2027 1) false
    let out = outflowsIn r (m 2027 12) (planWith 250.0 300.0) (taxStart fx (m 2027 1))
    near 250.73 (float out.medicarePremiums)
    near 713.108 (float out.marketplacePremium)
    near 7531.838 (float out.total)

[<Fact>]
let ``REQ-MC-7.6 before the Retirement Date a month's required outflows are its Portfolio Lump Sums alone: no Floor Line, healthcare cost or tax is charged to the Portfolio`` () =
    // Working month March 2027 (Retirement Date later) with Floor Lines dated from January 2027, healthcare
    // configured and a 10,000 Portfolio Lump Sum: only the 10,000 is sold. Brokerage 50,000 → 40,000; household
    // cash 5,000, the 401k 30,000 and the IRA 20,000 unchanged.
    let dated =
        { pricedLine "Example dated living" 1000.0 with
            startsAt = StartsInMonth(m 2027 1) }
    let future = zeroFuture ()
    let fx =
        buildOn
            (basic ()
             |> configure (
                 withFloor [ dated; fixedLine "Example contract" 200.0 ]
                 >> withLumpSums [ lumpSum 10000.0 (m 2027 3) Portfolio ]
                 >> withHealthcare 400.0 2400.0
             ))
            future
    pots fx 50000.0
    let w = work fx future [ m 2027 3 ] |> List.head
    near 10000.0 (float w.lumpSum)
    near 40000.0 (F.bal fx F.acctBrokerage)
    near 5000.0 (cash fx)
    near 30000.0 (F.bal fx F.acct401k)
    near 20000.0 (F.bal fx F.acctRolloverIra)

[<Fact>]
let ``REQ-MC-7.6 a month before the Retirement Date with no Portfolio Lump Sum has no required outflow and draws nothing from the Portfolio`` () =
    // The same household in February 2027 (its Lump Sum is March's): nothing charged, every balance unchanged.
    let dated =
        { pricedLine "Example dated living" 1000.0 with
            startsAt = StartsInMonth(m 2027 1) }
    let future = zeroFuture ()
    let fx =
        buildOn
            (basic ()
             |> configure (
                 withFloor [ dated ]
                 >> withLumpSums [ lumpSum 10000.0 (m 2027 3) Portfolio ]
                 >> withHealthcare 400.0 2400.0
             ))
            future
    pots fx 50000.0
    let w = work fx future [ m 2027 2 ] |> List.head
    near 0.0 (float w.lumpSum)
    near 50000.0 (F.bal fx F.acctBrokerage)
    near 5000.0 (cash fx)
    near 30000.0 (F.bal fx F.acct401k)
    near 20000.0 (F.bal fx F.acctRolloverIra)

// =============================================================================
// Carried here from earlier slices
// =============================================================================

[<Fact>]
let ``REQ-MC-3.3 REQ-MC-3.13 a consumer-price-indexed Floor Line's charge in a month is its today's-dollar amount grown by the Life's inflation from the as-of date to that month, not from the Retirement Date`` () =
    // (From slice 3.) 1,000 today, indexed; 1% inflation in each month January to June 2027, none in any other
    // month. Retirement Date January 2028: January 2028 charges 1,000 × 1.01⁶ = 1,061.520150601, not the 1,000
    // that growth from the Retirement Date would give.
    let future = zeroFuture ()
    for k in at 2027 1 .. at 2027 6 do
        future.inflation[k] <- 0.01
    let fx = buildOn (basic () |> configure (withFloor [ pricedLine "Example groceries" 1000.0 ])) future
    near 1061.520150601 (float (RM.floorCharge fx.ctx fx.tables (m 2028 1) (m 2028 1)).total)

[<Fact>]
let ``REQ-MC-3.3 REQ-MC-3.22 the configured age-21 benchmark marketplace premium is in the as-of date's dollars, grown by the configured medical trend over the Life's consumer-price inflation from the as-of date`` () =
    // (From slice 3.) Age-21 benchmark 400 today; prices up 2% in March 2027 and 1% in June 2027 (1.0302), flat
    // otherwise; December 2027 is twelve months from the as-of month (medical trend × 1.045). The primary Person,
    // 57: 400 × 2.437 × 1.0302 × 1.045 = 1,049.4297132.
    let future = zeroFuture ()
    future.inflation[at 2027 3] <- 0.02
    future.inflation[at 2027 6] <- 0.01
    let fx = buildOn (basic () |> configure (withHealthcare 400.0 0.0)) future
    let r = retire fx future (m 2027 1) false
    let h =
        RM.personHealthcare fx.ctx fx.tables r.settings.valueOf (m 2027 1) (taxStart fx (m 2027 1)) F.bornJan1970 (m 2027 12)
        |> orFail
    near 1049.4297132 (float h.marketplace)

[<Fact>]
let ``REQ-MC-3.3 REQ-MC-8.2 a month's marketplace premium is grown by the Life's inflation from the as-of date through that month, the month's own inflation included`` () =
    // Age-21 benchmark 400 today; prices up 1% in December 2027 alone; twelve months of medical trend (× 1.045).
    // The primary Person, 57, in December 2027: 400 × 2.437 × 1.045 × 1.01 = 1,028.85266.
    let future = zeroFuture ()
    future.inflation[at 2027 12] <- 0.01
    let fx = buildOn (basic () |> configure (withHealthcare 400.0 0.0)) future
    let r = retire fx future (m 2027 1) false
    let h =
        RM.personHealthcare fx.ctx fx.tables r.settings.valueOf (m 2027 1) (taxStart fx (m 2027 1)) F.bornJan1970 (m 2027 12)
        |> orFail
    near 1028.85266 (float h.marketplace)

[<Fact>]
let ``REQ-MC-3.3 REQ-MC-8.4 a month's supplemental coverage is grown by the Life's inflation from the as-of date through that month, the month's own inflation included`` () =
    // Supplemental coverage 220 a month today; the primary Person born 10 May 1960, on Medicare; prices up 1% in
    // December 2027 alone, × 1.045 of medical trend: 220 × 1.045 × 1.01 = 232.199.
    let born = LocalDate(1960, 5, 10)
    let supplemental (c: Configuration) =
        { c with healthcare = { c.healthcare with supplementalPerPersonMonthlyToday = today 220.0 } }
    let future = zeroFuture ()
    future.inflation[at 2027 12] <- 0.01
    let fx = buildOn (basic () |> primaryBorn born |> configure supplemental) future
    let r = retire fx future (m 2027 1) false
    let h =
        RM.personHealthcare fx.ctx fx.tables r.settings.valueOf (m 2027 1) (taxStart fx (m 2027 1)) born (m 2027 12)
        |> orFail
    near 232.199 (h.medicare |> Option.map (fun p -> float p.supplemental) |> Option.defaultValue -1.0)

[<Fact>]
let ``REQ-MC-8.2 REQ-MC-6.5 the premium's age is the Person's age on the month's first day, so a birthday on the 2nd keeps the previous age's ratio for that month`` () =
    // (From slice 5.) Born 2 December 1970: on 1 December 2027 still 56 (2.333), turning 57 on the 2nd.
    // December 2027, prices flat, × 1.045: 400 × 2.333 × 1.045 = 975.194 (57's ratio would give 1,018.666).
    let born = LocalDate(1970, 12, 2)
    let future = zeroFuture ()
    let fx = buildOn (basic () |> primaryBorn born |> configure (withHealthcare 400.0 0.0)) future
    let r = retire fx future (m 2027 1) false
    let h =
        RM.personHealthcare fx.ctx fx.tables r.settings.valueOf (m 2027 1) (taxStart fx (m 2027 1)) born (m 2027 12)
        |> orFail
    near 975.194 (float h.marketplace)

[<Fact>]
let ``REQ-MC-8.4 REQ-MC-7.10 for a lookback year that is the Retirement Date's year the surcharge tier uses the Medicare income REQ-MC-7.10 computes for that year: wages before the Retirement Date plus investment income from it on`` () =
    // (From slice 5.) Primary born 10 March 1962 (on Medicare from March 2027), salary 750,000 a year, Retirement
    // Date May 2027. Wages before it: January to April 2027, 4 × 62,500 = 250,000; household cash 100,000 earns
    // 0.4% in May (400), nothing else. The 2027 Medicare income is 250,400 (not the configured salary's
    // 750,000). January 2029's surcharge looks back to 2027: prices flat, so the joint thresholds are 2027's and
    // 250,400 is the first tier (224,000 to 282,000): Part B surcharge 0.4 × the 2029 Part B premium, 209.40 ×
    // 1.045² = 228.67 → 228.70, so 91.48 (the top tier, for 750,000, would be 2.4 × 228.70 = 548.88).
    let born = LocalDate(1962, 3, 10)
    let future = zeroFuture ()
    future.cash[at 2027 5] <- 0.004
    let fx =
        buildOn
            (basic ()
             |> primaryBorn born
             |> configure (withEmployment (fun e -> { e with baseSalary = salary 750000.0 (LocalDate(2026, 1, 1)) 0.0 })))
            future
    work fx future (monthsBetween (m 2026 12) (m 2027 4)) |> ignore
    F.putCash fx 100000.0
    let r = retire fx future (m 2027 5) false
    let t, _ = retireThrough r PV.nothingPlanned (monthsBetween (m 2027 5) (m 2027 12)) (taxStart fx (m 2027 5)) fx.s
    let _, t2028 = RM.settle r None t fx.s |> orFail
    near 250400.0 (float (RM.medicareIncomeOf fx.ctx (m 2027 5) t2028 2027))
    let h = RM.personHealthcare fx.ctx fx.tables r.settings.valueOf (m 2027 5) t2028 born (m 2029 1) |> orFail
    near 91.48 (h.medicare |> Option.map (fun p -> float p.partBSurcharge) |> Option.defaultValue -1.0)

[<Fact>]
let ``REQ-MC-8.4 each Person on Medicare pays their own premiums and surcharges, so two Persons on Medicare pay both`` () =
    // (From slice 5.) Both Persons on Medicare (born 10 May 1960 and 10 May 1961), December 2027, the lookback
    // year 2025 at the configured 120,000 (no surcharge): each pays Part B 209.40 and Part D 41.33, so the
    // household's Medicare premiums are 2 × 250.73 = 501.46.
    let future = zeroFuture ()
    let fx = buildOn (basic () |> primaryBorn (LocalDate(1960, 5, 10)) |> F.withSpouse (LocalDate(1961, 5, 10))) future
    let r = retire fx future (m 2027 1) false
    near 501.46 (float (outflowsIn r (m 2027 12) PV.nothingPlanned (taxStart fx (m 2027 1))).medicarePremiums)

[<Fact>]
let ``REQ-MC-8.5 REQ-MC-8.1 in the Retirement Date's year out-of-pocket is charged for the months from the Retirement Date's month only, none before`` () =
    // (From slice 5.) Out-of-pocket 2,400 a year per Person; Retirement Date December 2027, prices flat:
    // November 2027 charges 0; December 2 × 200 × 1.045 = 418.
    let future = zeroFuture ()
    let fx = buildOn (basic () |> configure (withHealthcare 0.0 2400.0)) future
    let r = retire fx future (m 2027 12) false
    let t = taxStart fx (m 2027 12)
    near 0.0 (float (outflowsIn r (m 2027 11) PV.nothingPlanned t).outOfPocket)
    near 418.0 (float (outflowsIn r (m 2027 12) PV.nothingPlanned t).outOfPocket)

[<Fact>]
let ``REQ-MC-8.5 the household's out-of-pocket cost for a year is the configured per-Person amount counted once for each Person`` () =
    // (From slice 5.) 2,400 a year per Person, two Persons, Retirement Date January 2028, prices flat: each month
    // k months from the as-of month charges 2 × 200 × 1.045^(k/12). Over 2028 (k = 13 … 24):
    // 400 × Σ 1.045^(k/12) = 5,137.4428188 (computed independently; one Person's alone would be half).
    let future = zeroFuture ()
    let fx = buildOn (basic () |> configure (withHealthcare 0.0 2400.0)) future
    let r = retire fx future (m 2028 1) false
    let t = taxStart fx (m 2028 1)
    near 5137.4428188 (monthsOf 2028 |> List.sumBy (fun month -> float (outflowsIn r month PV.nothingPlanned t).outOfPocket))

[<Fact>]
let ``REQ-MC-3.3 REQ-MC-8.5 a month's out-of-pocket cost is grown by the Life's inflation from the as-of date through that month, the month's own inflation included`` () =
    // 2,400 a year per Person, two Persons; prices up 1% in December 2027 alone, × 1.045 of medical trend:
    // December 2027 charges 2 × 200 × 1.045 × 1.01 = 422.18.
    let future = zeroFuture ()
    future.inflation[at 2027 12] <- 0.01
    let fx = buildOn (basic () |> configure (withHealthcare 0.0 2400.0)) future
    let r = retire fx future (m 2027 1) false
    near 422.18 (float (outflowsIn r (m 2027 12) PV.nothingPlanned (taxStart fx (m 2027 1))).outOfPocket)

[<Fact>]
let ``REQ-MC-6.5 REQ-MC-3.20 each Person's Social Security benefit is first paid in the month the rules data gives for that Person's own claiming age and birthdate, whatever the other Person's age`` () =
    // (From slice 7.) Primary born 10 May 1963 claims at 67, his full retirement age: first paid in the month he
    // attains it (9 May 2030), May 2030, nothing in April. The spouse, born 15 August 1965, claims at 65, before
    // her full retirement age: first paid in the first month she is 65 throughout, September 2030 (attained 14
    // August), nothing in August.
    let future = zeroFuture ()
    let claim (primaryAge: int) (spouseAge: int) (c: Configuration) =
        let ss = c.socialSecurity
        { c with
            socialSecurity =
                { ss with
                    primary = { ss.primary with claimingAge = { years = primaryAge; months = 0 } }
                    spouse = { ss.spouse with claimingAge = { years = spouseAge; months = 0 } } } }
    let fx =
        buildOn
            (basic ()
             |> primaryBorn (LocalDate(1963, 5, 10))
             |> F.withSpouse (LocalDate(1965, 8, 15))
             |> configure (claim 67 65))
            future
    let r = retire fx future (m 2027 1) false
    let paid (month: Month.Month) = RM.income r month fx.s |> orFail
    near 0.0 (float (paid (m 2030 4)).primarySocialSecurity.paid)
    isTrue "primary paid in May 2030" ((paid (m 2030 5)).primarySocialSecurity.paid > 0.0<usd>)
    near 0.0 (float (paid (m 2030 8)).spouseSocialSecurity.paid)
    isTrue "spouse paid in September 2030" ((paid (m 2030 9)).spouseSocialSecurity.paid > 0.0<usd>)

// The rental (from slice 4): rent 2,000 a month; a tagged line of 300 a month; an untagged line of 500; a Loan of
// 100,000 at 6% (0.5% a month) paying 1,000 a month from January 2027, whose interest is the amortisation
// schedule's (500, 497.50, … ; 5,832.2188136 over 2027 and 2,869.9697529 over July to December, computed
// independently); depreciation 27.5 years (330 months), half a month in the month placed in service.

let private rentalName = "Example Rental Duplex"

let private withRental (assets: (float * Month.Month) list) (c: Configuration) =
    { c with
        rental =
            Some
                { property = rentalName
                  rent = [ { from = m 2026 1; monthly = usd 2000.0 } ]
                  depreciationAssets =
                    assets
                    |> List.mapi (fun i (basis, placed) ->
                        { name = $"Example asset {i}"
                          basis = usd basis
                          placedInService = placed }) } }

let private withRentalLoan (c: Configuration) =
    { c with
        loans =
            [ { name = "Example rental loan"
                balance = usd 100000.0
                annualRate = 0.06
                monthlyPayment = usd 1000.0
                nextPaymentMonth = m 2027 1
                financesRental = Some rentalName
                ledgerLiability = None } ] }

let private taggedLine = { pricedLine "Example rental insurance" 300.0 with rentalExpenseOf = Some rentalName }

let private rentalYear (setup: F.Setup) (retirementDate: Month.Month) =
    let future = zeroFuture ()
    let fx = buildOn setup future
    let r = retire fx future retirementDate false
    let t, _ = retireThrough r PV.nothingPlanned (monthsBetween retirementDate (m 2027 12)) (taxStart fx retirementDate) fx.s
    (TS.yearTax r.settings t |> orFail).result, t

[<Fact>]
let ``REQ-MC-7.8 a Floor Line not tagged to the rental does not reduce the rental's net result`` () =
    // 2027 from a January Retirement Date: rent 24,000 less the tagged 3,600; the untagged 6,000 is not
    // counted: 20,400.
    let result, _ =
        rentalYear (basic () |> configure (withRental [] >> withFloor [ taggedLine; pricedLine "Example untagged" 500.0 ])) (m 2027 1)
    near 20400.0 (float result.rentalNetResult)

[<Fact>]
let ``REQ-MC-7.8 the principal part of the rental Loan's payments does not reduce the rental's net result while the interest part does`` () =
    // Rent 24,000 less the year's interest 5,832.2188136 (not the 12,000 paid): 18,167.7811864.
    let result, _ = rentalYear (basic () |> configure (withRental [] >> withRentalLoan)) (m 2027 1)
    near 18167.7811864 (float result.rentalNetResult)

[<Fact>]
let ``REQ-MC-7.8 in the Retirement Date's year the net result counts rent, tagged Floor Lines and Loan interest only from the Retirement Date's month`` () =
    // Retirement Date July 2027: rent 6 × 2,000 = 12,000, tagged 6 × 300 = 1,800, interest July to December
    // 2,869.9697529: 7,330.0302471.
    let result, _ =
        rentalYear (basic () |> configure (withRental [] >> withRentalLoan >> withFloor [ taggedLine ])) (m 2027 7)
    near 7330.0302471 (float result.rentalNetResult)

[<Fact>]
let ``REQ-MC-7.8 no rental net result, depreciation or suspended loss arises for any month before the Retirement Date`` () =
    // Rent, a tagged line, the Loan and an asset (33,000 placed January 2020) through working months December 2026
    // to June 2027; Retirement Date July 2027. At the Retirement Date the year holds no rent, rental expense,
    // Loan interest or depreciation, and no suspended loss; June's depreciation is 0.
    let future = zeroFuture ()
    let fx =
        buildOn (basic () |> configure (withRental [ 33000.0, m 2020 1 ] >> withRentalLoan >> withFloor [ taggedLine ])) future
    work fx future (monthsBetween (m 2026 12) (m 2027 6)) |> ignore
    let r = retire fx future (m 2027 7) false
    let t = taxStart fx (m 2027 7)
    near 0.0 (float t.income.rent)
    near 0.0 (float t.income.rentalExpenses)
    near 0.0 (float t.income.rentalLoanInterest)
    near 0.0 (float t.income.rentalDepreciation)
    near 0.0 (float t.carriedTax.suspendedPassiveLoss)
    near 0.0 (float (RM.depreciationFor r (m 2027 6)))

[<Fact>]
let ``REQ-MC-7.8 each asset depreciates from its own basis and month placed in service, and the year's depreciation is the sum over the assets`` () =
    // 2027 from a January Retirement Date: 33,000 placed January 2020, 100 a month, 1,200; 66,000 placed April
    // 2027, 200 a month: half in April (100) and 8 × 200 = 1,600 May to December, 1,700. Sum 2,900.
    let _, t = rentalYear (basic () |> configure (withRental [ 33000.0, m 2020 1; 66000.0, m 2027 4 ])) (m 2027 1)
    near 2900.0 (float t.income.rentalDepreciation)

module Tests.Isolated.MonteCarlo.Buckets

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
module AP = Business.FinancialServices.MonteCarlo.AnnualPlan
module MS = Business.FinancialServices.MonteCarlo.MonthSequence
module B = Business.FinancialServices.MonteCarlo.Buckets
module F = Tests.Isolated.MonteCarlo.Funding
module RMT = Tests.Isolated.MonteCarlo.RetirementMonth

// The buckets (slice 9): the year's need and the targets (Buckets.netNeed, .targets, .arrangementTargets,
// .refillTargets), the arrangement at the Retirement Date (Buckets.arrange, its room from AcaCap.roomBeforePlan) and
// December's refill (MonthSequence.decemberBeforeSettlement, with a plan's room), on AnnualPlan.fs's harness.
//
// Unless the test says otherwise: retired January 2027; the primary Person born 15 January 1970 (under 59½; the 401k
// open under the rule of 55, separated in 2027 after turning 55 in 2025) and the exemplar spouse, both on the
// marketplace at no premium; a fixed Floor Line of 2,000 a month, so the Net Need is 24,000, the year's need
// 24,000 × 1.15 = 27,600, the cash target 27,600 (1 year) and the bond target 110,400 (4 years). Holdings are put in
// at cost basis equal to value unless the test sets a basis; a brokerage holding's lots are long-term.

let private floorOf (amount: float) = RMT.configure (RMT.withFloor [ RMT.fixedLine "Example living" amount ])

let private household () = persons under59 F.exemplarSpouseBorn |> floorOf 2000.0

let private arrangeAt (c: Case) (t: TS.TaxState) =
    let targets = B.arrangementTargets c.r t |> orFail
    let room = AcaCap.roomBeforePlan c.r t |> orFail
    B.arrange c.fx.ctx c.r.settings.retirementDate targets room c.fx.s

let private arranged (setup: F.Setup) (money: F.Fx -> unit) =
    let c = caseAt setup (m 2027 1) money
    c, arrangeAt c c.t

let private bucket (c: Case) (cls: AssetClass) = float (B.bucketHolding c.fx.s cls)

let private netNeedOf (c: Case) (levelMonth: Month.Month) (fromMonth: Month.Month) =
    float (B.netNeed c.r levelMonth fromMonth c.t |> orFail)

let private year (c: Case) = netNeedOf c c.r.settings.retirementDate c.r.settings.retirementDate

/// Social Security paid in each month given, by the Life's schedule on the Future given.
let private benefitsOn (setup: F.Setup) (future: Future) (retirementDate: Month.Month) (months: Month.Month list) : float =
    let c = caseOn setup future retirementDate ignore
    months
    |> List.sumBy (fun month ->
        let income = RM.income c.r month c.fx.s |> orFail
        float (income.primarySocialSecurity.paid + income.spouseSocialSecurity.paid))

// =============================================================================
// REQ-MC-10.1 — the targets and the year's need
// =============================================================================

[<Fact>]
let ``REQ-MC-10.1 at the Retirement Date the cash bucket's target is the configured cash years times the year's need`` () =
    // Two years of cash configured: 2 × 27,600 = 55,200.
    let check = Check()
    let c = caseAt (household () |> RMT.configure (fun c -> { c with policy = { c.policy with cashBucketYears = 2.0 } })) (m 2027 1) ignore
    let targets = B.arrangementTargets c.r c.t |> orFail
    check.Near(27600.0, float targets.yearNeed)
    check.Near(55200.0, float targets.cash)

[<Fact>]
let ``REQ-MC-10.1 at the Retirement Date the bond bucket's target is the configured bond years times the year's need`` () =
    // Three years of bonds configured: 3 × 27,600 = 82,800.
    let check = Check()
    let c = caseAt (household () |> RMT.configure (fun c -> { c with policy = { c.policy with bondBucketYears = 3.0 } })) (m 2027 1) ignore
    let targets = B.arrangementTargets c.r c.t |> orFail
    check.Near(82800.0, float targets.bonds)

[<Fact>]
let ``REQ-MC-10.1 stocks hold the Portfolio less the HSA, the cash bucket and the bond bucket`` () =
    // IRA 500,000, brokerage 100,000, Roth IRA 50,000, HSA 10,000 (all stocks): stocks after the arrangement
    // 650,000 − 27,600 − 110,400 = 512,000, cash 27,600, bonds 110,400.
    let check = Check()
    let c, _ =
        arranged (household ()) (fun fx ->
            F.put fx ira Stocks 500000.0
            F.put fx brokerage Stocks 100000.0
            F.put fx rothIra Stocks 50000.0
            F.put fx hsaAccount Stocks 10000.0)
    check.Near(512000.0, bucket c Stocks)
    check.Near(27600.0, bucket c Cash)
    check.Near(110400.0, bucket c Bonds)

[<Fact>]
let ``REQ-MC-10.1 the HSA's balance is in no bucket and is left unchanged by the arrangement`` () =
    // The HSA holds 10,000 of bonds and 5,000 of cash; IRA 500,000. After: the HSA still 10,000 bonds and 5,000 cash,
    // and the bond bucket (without the HSA) is the full 110,400.
    let check = Check()
    let c, _ =
        arranged (household ()) (fun fx ->
            F.put fx ira Stocks 500000.0
            F.put fx hsaAccount Bonds 10000.0
            F.put fx hsaAccount Cash 5000.0)
    check.Near(10000.0, F.classIn c.fx hsaAccount Bonds)
    check.Near(5000.0, F.classIn c.fx hsaAccount Cash)
    check.Near(110400.0, bucket c Bonds)
    check.Near(27600.0, bucket c Cash)

[<Fact>]
let ``REQ-MC-10.1 the year's need is the Net Need of the twelve months from the arrangement's month times one plus the configured withdrawal tax rate`` () =
    // Retired May 2027: May 2027 to April 2028. A line of 1,000 ending December 2027 (8 months, 8,000) and a line of
    // 500 from March 2028 (2 months, 1,000): Net Need 9,000; at a configured tax rate of 20%, 10,800.
    let check = Check()
    let setup =
        persons under59 F.exemplarSpouseBorn
        |> RMT.configure (
            RMT.withFloor
                [ { RMT.fixedLine "Example ending" 1000.0 with endsAt = EndsInMonth(m 2027 12) }
                  { RMT.fixedLine "Example starting" 500.0 with startsAt = StartsInMonth(m 2028 3) } ]
            >> fun c -> { c with test = { c.test with withdrawalTaxRate = 0.20 } }
        )
    let c = caseAt setup (m 2027 5) ignore
    let targets = B.arrangementTargets c.r c.t |> orFail
    check.Near(9000.0, float targets.netNeed)
    check.Near(10800.0, float targets.yearNeed)

[<Fact>]
let ``REQ-MC-10.1 the year's need takes Floor Lines at the arrangement month's level with no inflation over the twelve months`` () =
    // A price-indexed line of 1,000 today; the Life's inflation 1% every month from December 2026. January 2027's
    // level: 1,000 × 1.01² (December's and January's inflation) = 1,020.10; twelve months at it: 12,241.20.
    let check = Check()
    let future = { RMT.zeroFuture () with inflation = Array.create RMT.futureMonths 0.01 }
    let setup = persons under59 F.exemplarSpouseBorn |> RMT.configure (RMT.withFloor [ RMT.pricedLine "Example living" 1000.0 ])
    let c = caseOn setup future (m 2027 1) ignore
    check.Near(12241.2, year c)

[<Fact>]
let ``REQ-MC-10.1 the year's need takes healthcare at full premium with no premium tax credit`` () =
    // Persons born 20 December 1966 and 20 December 1978: 60 and 48 all 2027 (ratios 2.714 and 1.635); benchmark 420.
    // January's household premium 420 × 4.349 × 1.045^(1/12), twelve times, no credit taken off.
    let check = Check()
    let setup = persons (LocalDate(1966, 12, 20)) (LocalDate(1978, 12, 20)) |> RMT.configure (benchmark 420.0)
    let c = caseAt setup (m 2027 1) ignore
    check.Near(12.0 * 420.0 * (2.714 + 1.635) * growth 1, year c)

[<Fact>]
let ``REQ-MC-10.1 the year's need takes healthcare at the arrangement or refill month's premiums, costs and coverage for all twelve months, with no medical trend and no change of coverage within them`` () =
    // Slice 9 ruling 3. The primary Person born 10 June 1962 (64 in January 2027, ratio 3.000) goes on Medicare in
    // June; the spouse born 20 December 1978 (48, 1.635); benchmark 420; out-of-pocket 1,200 a year each. January's
    // coverage and levels for all twelve months: 12 × (420 × 4.635 + 2 × 100) × 1.045^(1/12).
    let check = Check()
    let setup = persons turns65InJuly (LocalDate(1978, 12, 20)) |> RMT.configure (RMT.withHealthcare 420.0 1200.0)
    let c = caseAt setup (m 2027 1) ignore
    check.Near(12.0 * (420.0 * (3.0 + 1.635) + 200.0) * growth 1, year c)

[<Fact>]
let ``REQ-MC-10.1 Social Security beginning within the twelve months reduces the year's need by the benefit for only the months it is paid`` () =
    // The spouse born 10 February 1965 claims at 62: first paid March 2027 (§8.5). Floor 24,000 less the benefit for
    // the ten months March to December, none for January or February. The benefit is taken at January's level, before
    // December 2027's cost-of-living increase (ruling CR-5), so each of the ten months at March's amount b (her first
    // COLA is December of her eligibility year, 2027): 24,000 − 10b.
    let check = Check()
    let setup = persons under59 (LocalDate(1965, 2, 10)) |> floorOf 2000.0 |> RMT.configure spouseClaimsAt62
    let c = caseAt setup (m 2027 1) ignore
    check.Near(0.0, benefitsPaid setup (m 2027 1) [ m 2027 1; m 2027 2 ])
    let b = benefitsPaid setup (m 2027 1) [ m 2027 3 ]
    check.True("the benefit is paid from March", b > 0.0)
    check.Near(24000.0 - 10.0 * b, year c)

[<Fact>]
let ``REQ-MC-10.1 rent ending within the twelve months reduces the year's need only for the months it is received`` () =
    // Rent 1,000 a month to June 2027 (0 from July): 24,000 − 6,000 = 18,000.
    let check = Check()
    let setup =
        household ()
        |> RMT.configure (fun c ->
            { c with
                rental =
                    Some
                        { property = "Example Rental Duplex"
                          rent = [ { from = m 2026 1; monthly = usd 1000.0 }; { from = m 2027 7; monthly = usd 0.0 } ]
                          depreciationAssets = [] } })
    let c = caseAt setup (m 2027 1) ignore
    check.Near(18000.0, year c)

[<Fact>]
let ``REQ-MC-10.1 a year whose rent and Social Security exceed its Floor Lines and healthcare has a year's need of zero and zero cash and bond targets`` () =
    // Rent 2,500 a month and the spouse's benefit (claiming at 62) against the Floor 2,000: Net Need 0.
    let check = Check()
    let setup = persons under59 spouseClaiming62 |> floorOf 2000.0 |> RMT.configure (spouseClaimsAt62 >> withRent 2500.0)
    let c = caseAt setup (m 2027 1) ignore
    let targets = B.arrangementTargets c.r c.t |> orFail
    check.Near(0.0, float targets.netNeed)
    check.Near(0.0, float targets.cash)
    check.Near(0.0, float targets.bonds)

[<Fact>]
let ``REQ-MC-10.1 at a December refill the targets are recomputed from the Net Need of the next January to December`` () =
    // A line of 2,000 ending December 2027 and one of 3,000 from January 2028: December 2027's refill sizes 2028's
    // 36,000: year's need 41,400, cash 41,400, bonds 165,600.
    let check = Check()
    let setup =
        persons under59 F.exemplarSpouseBorn
        |> RMT.configure (
            RMT.withFloor
                [ { RMT.fixedLine "Example ending" 2000.0 with endsAt = EndsInMonth(m 2027 12) }
                  { RMT.fixedLine "Example starting" 3000.0 with startsAt = StartsInMonth(m 2028 1) } ]
        )
    let c = caseAt setup (m 2027 1) ignore
    let targets = B.refillTargets c.r (m 2027 12) c.t |> orFail
    check.Near(36000.0, float targets.netNeed)
    check.Near(41400.0, float targets.cash)
    check.Near(165600.0, float targets.bonds)

[<Fact>]
let ``REQ-MC-10.1 the targets are household totals: cash and bonds summed across accounts equal the targets whatever their split`` () =
    // 401k 50,000, IRA 60,000, brokerage 100,000: the cash and bonds land in three accounts and sum to 27,600 and
    // 110,400.
    let check = Check()
    let c, _ =
        arranged (household ()) (fun fx ->
            F.put fx plan401k Stocks 50000.0
            F.put fx ira Stocks 60000.0
            F.put fx brokerage Stocks 100000.0)
    check.Near(27600.0, bucket c Cash)
    check.Near(110400.0, bucket c Bonds)
    check.True("the bonds are split across accounts", F.classIn c.fx brokerage Bonds > 0.0 && F.classIn c.fx ira Bonds > 0.0)

[<Fact>]
let ``REQ-MC-10.1 the year's need takes Social Security and rent at the arrangement month's levels with no cost-of-living increase over the twelve months`` () =
    // Retired May 2027 on a Future whose inflation is 0.3% a month, so the benefit rises with January 2028's
    // cost-of-living increase. The spouse (claiming at 62) is paid b in May 2027; the window May 2027 to April 2028
    // takes b in every month: Net Need 12 × 3,000 − 12 × b.
    let check = Check()
    let future = { RMT.zeroFuture () with inflation = Array.create RMT.futureMonths 0.003 }
    let setup = persons under59 spouseClaiming62 |> floorOf 3000.0 |> RMT.configure spouseClaimsAt62
    let c = caseOn setup future (m 2027 5) ignore
    let may = benefitsOn setup future (m 2027 5) [ m 2027 5 ]
    let january = benefitsOn setup future (m 2027 5) [ m 2028 1 ]
    check.True("January 2028's benefit carries a cost-of-living increase", january > may)
    check.Near(36000.0 - 12.0 * may, year c)

// =============================================================================
// REQ-MC-10.2 — asset location
// =============================================================================

[<Fact>]
let ``REQ-MC-10.2 the cash and bond buckets are placed in the rule-of-55 employer plan before any other tax-deferred account`` () =
    // 401k 200,000 and IRA 200,000: the 401k holds cash 27,600 and bonds 110,400; the IRA none.
    let check = Check()
    let c, _ =
        arranged (household ()) (fun fx ->
            F.put fx plan401k Stocks 200000.0
            F.put fx ira Stocks 200000.0)
    check.Near(27600.0, F.classIn c.fx plan401k Cash)
    check.Near(110400.0, F.classIn c.fx plan401k Bonds)
    check.Near(0.0, F.classIn c.fx ira Cash + F.classIn c.fx ira Bonds)

[<Fact>]
let ``REQ-MC-10.2 what the rule-of-55 employer plan cannot hold of the cash and bond buckets goes to other tax-deferred accounts before the brokerage`` () =
    // 401k 50,000, IRA 200,000, brokerage 100,000: the 401k cash 27,600 and bonds 22,400; the IRA bonds 88,000; the
    // brokerage none.
    let check = Check()
    let c, _ =
        arranged (household ()) (fun fx ->
            F.put fx plan401k Stocks 50000.0
            F.put fx ira Stocks 200000.0
            F.put fx brokerage Stocks 100000.0)
    check.Near(27600.0, F.classIn c.fx plan401k Cash)
    check.Near(22400.0, F.classIn c.fx plan401k Bonds)
    check.Near(88000.0, F.classIn c.fx ira Bonds)
    check.Near(0.0, F.classIn c.fx brokerage Cash + F.classIn c.fx brokerage Bonds)

[<Fact>]
let ``REQ-MC-10.2 with no employer plan available under the rule of 55, the cash and bond buckets go to the tax-deferred accounts first`` () =
    // The plan permits no partial withdrawals after separation. 401k 200,000, IRA 200,000, brokerage 100,000: the
    // tax-deferred accounts hold the 138,000, the brokerage none.
    let check = Check()
    let c, _ =
        arranged (household () |> F.noRuleOf55) (fun fx ->
            F.put fx plan401k Stocks 200000.0
            F.put fx ira Stocks 200000.0
            F.put fx brokerage Stocks 100000.0)
    check.Near(27600.0, F.classIn c.fx plan401k Cash + F.classIn c.fx ira Cash)
    check.Near(110400.0, F.classIn c.fx plan401k Bonds + F.classIn c.fx ira Bonds)
    check.Near(0.0, F.classIn c.fx brokerage Cash + F.classIn c.fx brokerage Bonds)

[<Fact>]
let ``REQ-MC-10.2 the brokerage's cash and bonds equal the part of the buckets the tax-deferred accounts cannot hold`` () =
    // IRA 100,000 (cash 27,600, bonds 72,400), brokerage 100,000: the brokerage holds the other 38,000, as bonds.
    let check = Check()
    let c, _ =
        arranged (household ()) (fun fx ->
            F.put fx ira Stocks 100000.0
            F.put fx brokerage Stocks 100000.0)
    check.Near(38000.0, F.classIn c.fx brokerage Cash + F.classIn c.fx brokerage Bonds)
    check.Near(38000.0, F.classIn c.fx brokerage Bonds)

[<Fact>]
let ``REQ-MC-10.2 the arrangement leaves every Roth account's balance unchanged and held entirely in stocks`` () =
    // The Roth IRA holds 20,000 of bonds and 30,000 of stocks, the spouse's Roth IRA 10,000 of cash; IRA 200,000.
    // After: 50,000 and 10,000, all stocks.
    let check = Check()
    let c, _ =
        arranged (household ()) (fun fx ->
            F.put fx ira Stocks 200000.0
            F.put fx rothIra Bonds 20000.0
            F.put fx rothIra Stocks 30000.0
            F.put fx F.acctSpouseRothIra Cash 10000.0)
    check.Near(50000.0, F.bal c.fx rothIra)
    check.Near(50000.0, F.classIn c.fx rothIra Stocks)
    check.Near(10000.0, F.bal c.fx F.acctSpouseRothIra)
    check.Near(10000.0, F.classIn c.fx F.acctSpouseRothIra Stocks)

[<Fact>]
let ``REQ-MC-10.2 the brokerage's bonds and cash at the Retirement Date are kept and count toward the targets, reducing what the tax-deferred accounts hold by the same amount`` () =
    // The brokerage holds bonds 30,000, cash 5,000 and stocks 50,000; IRA 200,000. The brokerage keeps its bonds and
    // cash; the IRA holds cash 22,600 and bonds 80,400.
    let check = Check()
    let c, _ =
        arranged (household ()) (fun fx ->
            F.put fx ira Stocks 200000.0
            F.put fx brokerage Bonds 30000.0
            F.put fx brokerage Cash 5000.0
            F.put fx brokerage Stocks 50000.0)
    check.Near(30000.0, F.classIn c.fx brokerage Bonds)
    check.Near(5000.0, F.classIn c.fx brokerage Cash)
    check.Near(22600.0, F.classIn c.fx ira Cash)
    check.Near(80400.0, F.classIn c.fx ira Bonds)

[<Fact>]
let ``REQ-MC-10.2 brokerage bonds above the bond target at the Retirement Date are kept, not sold, and the tax-deferred accounts hold no bonds`` () =
    // The brokerage holds 150,000 of bonds (> 110,400); IRA 200,000: the brokerage still 150,000 of bonds; the IRA cash
    // 27,600 and no bonds.
    let check = Check()
    let c, _ =
        arranged (household ()) (fun fx ->
            F.put fx ira Stocks 200000.0
            F.put fx brokerage Bonds 150000.0)
    check.Near(150000.0, F.classIn c.fx brokerage Bonds)
    check.Near(0.0, F.classIn c.fx ira Bonds)
    check.Near(27600.0, F.classIn c.fx ira Cash)

// =============================================================================
// REQ-MC-10.3 — exchanges, brokerage sales and the refill
// =============================================================================

[<Fact>]
let ``REQ-MC-10.3 the arrangement's exchanges inside tax-deferred accounts add nothing to the year's taxable or ACA income`` () =
    // IRA 200,000 holds the buckets by exchange: no sale, no distribution, the year's ACA income still 0.
    let check = Check()
    let c, placed = arranged (household ()) (fun fx -> F.put fx ira Stocks 200000.0)
    let t = B.recordPlacement placed c.t
    check.True("no brokerage sale", placed.sale.IsNone)
    check.Near(0.0, float t.income.taxDeferredDistributions)
    check.Near(0.0, float (AcaCap.acaIncome c.r.settings t))

/// Both 65 or older (no one on the marketplace, so no cap); IRA 100,000; brokerage stocks 100,000 at basis 50,000.
/// Net Need: the Floor 24,000 and both Persons' 2027 Medicare premiums, 12 × 2 × (Part B 209.40 + Part D 41.33) =
/// 6,017.52: 30,017.52. The targets 1.15 × 30,017.52 = 34,520.15 and 4 × that = 138,080.59, 172,600.74 in all; the
/// IRA's 100,000 holds the rest by exchange, so the brokerage sells 72,600.74 of stocks (half of it gain, 36,300.37).
let private gainsSetup () = retirees () |> floorOf 2000.0

let private gainsSale = 1.15 * 5.0 * (24000.0 + 12.0 * 2.0 * (209.40 + 41.33)) - 100000.0

let private gainsMoney (fx: F.Fx) =
    F.put fx ira Stocks 100000.0
    F.put fx brokerage Stocks 100000.0
    RMT.setBasis fx brokerage Stocks 50000.0

[<Fact>]
let ``REQ-MC-10.3 where the tax-deferred accounts cannot hold the buckets, the brokerage sells stocks for the rest and the realised gain is taxable income of the year`` () =
    // The brokerage sells 72,600.74 of stocks (half of it gain) for as much in bonds: 36,300.37 of long-term gain.
    let check = Check()
    let c, placed = arranged (gainsSetup ()) gainsMoney
    let t = B.recordPlacement placed c.t
    check.Within(0.01, gainsSale, F.classIn c.fx brokerage Bonds)
    check.Within(0.01, gainsSale / 2.0, float t.income.longTermGains)

[<Fact>]
let ``REQ-MC-10.3 REQ-MC-9.7 a brokerage sale for the arrangement is limited to the ACA cap less the year-to-date income, the rest of the targets left unfilled`` () =
    // On the marketplace with 80,000 of interest already in the year: room 85,560 − 80,000 = 5,560 of gain, so the
    // brokerage sells 11,120 (half gain) and 38,000 − 11,120 = 26,880 of bonds wait.
    let check = Check()
    let c = caseAt (household ()) (m 2027 1) gainsMoney
    let t = c.t |> withIncome (fun i -> { i with interest = usd 80000.0 })
    let placed = arrangeAt c t
    check.Near(11120.0, float placed.boughtBonds)
    check.Near(26880.0, float placed.bondsShort)
    check.Near(5560.0, float (B.recordPlacement placed t).income.longTermGains)

[<Fact>]
let ``REQ-MC-10.3 an arrangement's brokerage sale in a year no Person is on the marketplace fills the targets in full, limited by no credit cutoff`` () =
    // Both 65 or older with 80,000 of interest already in the year: the sale is the full 72,600.74, nothing short.
    let check = Check()
    let c = caseAt (gainsSetup ()) (m 2027 1) gainsMoney
    let t = c.t |> withIncome (fun i -> { i with interest = usd 80000.0 })
    let placed = arrangeAt c t
    check.Within(0.01, gainsSale, float placed.boughtBonds)
    check.Near(0.0, float placed.bondsShort + float placed.cashShort)

[<Fact>]
let ``REQ-MC-10.3 REQ-MC-9.2 the first plan counts the arrangement's realised gains as year-to-date income`` () =
    // The brokerage holds only 60,000 of stocks at basis 30,000, less than the 72,600.74 the IRA cannot hold: the
    // arrangement sells all of it, 30,000 of gain recorded in the year before the plan. With no stocks left in the
    // brokerage and the path flat, no later sale realises a gain, so the plan's projected gains are the 30,000.
    let check = Check()
    let c, placed =
        arranged (gainsSetup ()) (fun fx ->
            F.put fx ira Stocks 100000.0
            F.put fx brokerage Stocks 60000.0
            RMT.setBasis fx brokerage Stocks 30000.0)
    let t = B.recordPlacement placed c.t
    check.Near(30000.0, float t.income.longTermGains)
    let p = planAt c flat (m 2027 1) t
    check.Within(0.01, 30000.0, float p.projectedIncome.longTermGains)

/// December 2027 (the stock index at its Equity Peak on the zero Future, below it on `belowPeak`), the year so far
/// given; the 2028 Floor 2,000 a month: targets 27,600 and 110,400.
let private december (c: Case) (p: MS.MonthPlan) (t: TS.TaxState) =
    MS.decemberBeforeSettlement c.r (m 2027 12) p t c.fx.s |> orFail

[<Fact>]
let ``REQ-MC-10.3 in a December with the stock index at its Equity Peak, cash and bonds are refilled to their targets from stocks`` () =
    // IRA 200,000 all stocks in December: refilled by exchange to cash 27,600 and bonds 110,400.
    let check = Check()
    let c = caseAt (household ()) (m 2027 1) (fun fx -> F.put fx ira Stocks 200000.0)
    let steps, _ = december c MS.nothingPlanned c.t
    check.True("a refill is made", steps.refill.IsSome)
    check.Near(27600.0, bucket c Cash)
    check.Near(110400.0, bucket c Bonds)

[<Fact>]
let ``REQ-MC-10.3 in a December with the stock index below its Equity Peak, cash and bonds are not refilled`` () =
    // The stock index 10% below its Peak from December 2026: no refill; the IRA still 200,000 of stocks.
    let check = Check()
    let future = RMT.zeroFuture ()
    future.stockTotal[0] <- -0.10
    let c = caseOn (household ()) future (m 2027 1) (fun fx -> F.put fx ira Stocks 200000.0)
    let steps, _ = december c MS.nothingPlanned c.t
    check.True("no refill", steps.refill.IsNone)
    check.Near(200000.0, F.classIn c.fx ira Stocks)

[<Fact>]
let ``REQ-MC-10.3 a month other than December with the stock index at its Equity Peak makes no refill`` () =
    // November 2027 at the Peak, its Floor paid from 10,000 of household cash: no December steps, the IRA still all
    // stocks.
    let check = Check()
    let c =
        caseAt (household ()) (m 2027 1) (fun fx ->
            F.put fx ira Stocks 200000.0
            F.putCash fx 10000.0)
    let outcome, _ = MS.month c.r (m 2027 11) MS.nothingPlanned c.t c.fx.s |> orFail
    check.True("no December steps", outcome.december.IsNone)
    check.Near(200000.0, F.classIn c.fx ira Stocks)

[<Fact>]
let ``REQ-MC-10.3 a refill's exchanges inside tax-deferred accounts add nothing to the year's taxable or ACA income`` () =
    let check = Check()
    let c = caseAt (household ()) (m 2027 1) (fun fx -> F.put fx ira Stocks 200000.0)
    let _, t = december c MS.nothingPlanned c.t
    check.Near(110400.0, bucket c Bonds)
    check.Near(0.0, float t.income.taxDeferredDistributions + float t.income.longTermGains + float t.income.shortTermGains)
    check.Near(0.0, float (AcaCap.acaIncome c.r.settings t))

/// December 2027 with 80,000 of interest in the year; IRA 100,000; brokerage stocks 100,000 at basis 50,000; the Floor
/// only from January 2028 (2,000 a month), so December charges nothing. The plan made in December gives the room.
let private refillCase (setup: F.Setup) =
    let setup' = setup |> RMT.configure (RMT.withFloor [ { RMT.fixedLine "Example living" 2000.0 with startsAt = StartsInMonth(m 2028 1) } ])
    let c = caseAt setup' (m 2027 1) gainsMoney
    let t = c.t |> withIncome (fun i -> { i with interest = usd 80000.0 })
    let p = planAt c flat (m 2027 12) t
    c, t, p

[<Fact>]
let ``REQ-MC-10.3 REQ-MC-9.7 a refill's brokerage sale in a marketplace year is limited to the room left under the ACA cap after the year's income`` () =
    // On the marketplace: room 85,560 − 80,000 = 5,560 of gain, a sale of 11,120; 26,880 of bonds short.
    let check = Check()
    let c, t, p = refillCase (persons under59 F.exemplarSpouseBorn)
    let steps, after = december c (AP.monthPlan p (m 2027 12)) t
    let placed = steps.refill.Value
    check.Near(11120.0, float placed.boughtBonds)
    check.Near(26880.0, float placed.bondsShort)
    check.Near(5560.0, float after.income.longTermGains)

[<Fact>]
let ``REQ-MC-10.3 a refill's brokerage sale in a year no Person is on the marketplace is not limited by the credit cutoff`` () =
    // Both 65 or older: the full 72,600.74 sold (December's premiums for the twelve months, ruling 3), nothing short.
    let check = Check()
    let c, t, p = refillCase (retirees ())
    let steps, _ = december c (AP.monthPlan p (m 2027 12)) t
    check.Within(0.01, gainsSale, float steps.refill.Value.boughtBonds)
    check.Near(0.0, float steps.refill.Value.bondsShort)

[<Fact>]
let ``REQ-MC-10.3 a target left unfilled for want of ACA room is filled at a later December refill at the Equity Peak`` () =
    // December 2027 leaves 26,880 of bonds short; December 2028, at the Peak with nothing yet earned in the year,
    // sells for them: the bond bucket 110,400.
    let check = Check()
    let c, t, p = refillCase (persons under59 F.exemplarSpouseBorn)
    december c (AP.monthPlan p (m 2027 12)) t |> ignore
    check.Near(110400.0 - 26880.0, bucket c Bonds)
    let t2028 = januaryState c 2028 0
    let p2028 = planAt c flat (m 2028 12) t2028
    MS.decemberBeforeSettlement c.r (m 2028 12) (AP.monthPlan p2028 (m 2028 12)) t2028 c.fx.s |> orFail |> ignore
    check.Near(110400.0, bucket c Bonds)

[<Fact>]
let ``REQ-MC-10.3 a refill's realised gains are taxed in that December's settlement`` () =
    // Both 65 or older with 60,000 of interest in 2027; the refill's sale realises 36,300.37 of long-term gain (the
    // 72,600.74 sale, half gain; step 6 only, so December's outflows are not funded here). The settled tax: federal on
    // ordinary 60,000 − 48,600 = 11,400 → 1,140 (the gain at 0%, taxable income under 102,100); NC 3.49% × (96,300.37
    // − 25,500) = 2,470.93; 3,610.93 (without the gain NC would be 1,204.05).
    let check = Check()
    let setup = retirees () |> RMT.configure (RMT.withFloor [ { RMT.fixedLine "Example living" 2000.0 with startsAt = StartsInMonth(m 2028 1) } ])
    let c = caseAt setup (m 2027 1) gainsMoney
    let t = c.t |> withIncome (fun i -> { i with interest = usd 60000.0 })
    let _, after = december c MS.nothingPlanned t
    check.Within(0.01, gainsSale / 2.0, float after.income.longTermGains)
    let settlement, _ = RM.settle c.r None after c.fx.s |> orFail
    check.Within(0.01, 1140.0 + 0.0349 * (60000.0 + 36300.37 - 25500.0), float settlement.actual.lifeTax)

// =============================================================================
// Carried from slice 8 (RetirementMonth.fs): Net Need and the buckets' targets
// =============================================================================

let private withSpouseIncome = RMT.configure (RMT.withSpouseIncome 3000.0 FixedNominal (m 2040 8))

[<Fact>]
let ``REQ-MC-3.12 outside the spouse-income sensitivity a configured spouse income stream leaves the year's Net Need and taxed income unchanged`` () =
    // (From slice 8.) Floor 2,000; a spouse income of 3,000 a month not counted: Net Need 24,000 as without it, and
    // January's funded month adds no wages to the year.
    let check = Check()
    let c = caseAt (household () |> withSpouseIncome) (m 2027 1) (fun fx -> F.putCash fx 10000.0)
    check.Near(24000.0, year c)
    let _, t = RM.fundStep c.r (m 2027 1) Business.FinancialServices.MonteCarlo.PlanValues.nothingPlanned c.t c.fx.s |> orFail
    check.Near(0.0, float t.income.wages)

[<Fact>]
let ``REQ-MC-3.12 in the spouse-income sensitivity the year's Net Need is the baseline Net Need less the year's spouse income`` () =
    // (From slice 8.) Floor 5,000: baseline 60,000; with 3,000 a month counted, 60,000 − 36,000 = 24,000.
    let check = Check()
    let setup = persons under59 F.exemplarSpouseBorn |> floorOf 5000.0 |> withSpouseIncome
    let fx = RMT.buildOn setup (RMT.zeroFuture ())
    let counted = RMT.retire fx (RMT.zeroFuture ()) (m 2027 1) true
    let baseline = RMT.retire fx (RMT.zeroFuture ()) (m 2027 1) false
    let t = RMT.taxStart fx (m 2027 1)
    check.Near(60000.0, float (B.netNeed baseline (m 2027 1) (m 2027 1) t |> orFail))
    check.Near(24000.0, float (B.netNeed counted (m 2027 1) (m 2027 1) t |> orFail))

[<Fact>]
let ``REQ-MC-3.14 a Lump Sum in a year leaves that year's Net Need unchanged`` () =
    // (From slice 8.) A Lump Sum of 50,000 in June 2027: Net Need still 24,000.
    let check = Check()
    let c = caseAt (household () |> RMT.configure (RMT.withLumpSums [ RMT.lumpSum 50000.0 (m 2027 6) Portfolio ])) (m 2027 1) ignore
    check.Near(24000.0, year c)

[<Fact>]
let ``REQ-MC-3.14 a Lump Sum leaves every bucket's target size unchanged`` () =
    // (From slice 8.) With the Lump Sum: cash 27,600 and bonds 110,400, as without it.
    let check = Check()
    let c = caseAt (household () |> RMT.configure (RMT.withLumpSums [ RMT.lumpSum 50000.0 (m 2027 6) Portfolio ])) (m 2027 1) ignore
    let targets = B.arrangementTargets c.r c.t |> orFail
    check.Near(27600.0, float targets.cash)
    check.Near(110400.0, float targets.bonds)

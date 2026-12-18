module Tests.Isolated.MonteCarlo.Healthcare

open System.Globalization
open NodaTime
open Xunit
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData
open Ui.InterfaceBridge.BoundaryConverters
open Tests.Helpers.Railroad

module Projection = Business.FinancialServices.MonteCarlo.RulesProjection
module IndexPath = Business.FinancialServices.MonteCarlo.RulesProjection.IndexPath

// Healthcare on the embedded rules data with invented ages, incomes, premiums and growth factors.
// Every expected figure is the arithmetic of Specs/Data/MonteCarloRules.md §2, §9 and §10 done by
// hand in exact decimal arithmetic (shown beside it); none is obtained from the code under test.

let private rules =
    lazy
        (match MonteCarloDataConverters.embeddedRulesData () with
         | Ok r -> r
         | Error e -> failwith (e.ToMessage()))

let private defaults () =
    Projection.settings rules.Value None None None |> Result.defaultWith (fun e -> failwith ((toAppError e).ToMessage()))

// As of January 2026 at 0% with no inflation after.
let private flat = IndexPath.create (Month.january 2026) 0.0 (Array.create 1200 0.0)

// As of January 2026 at 3%, then 0.25% a month: from 1 January 2027 to 1 January of year Y prices
// grow by 1.0025^(12 (Y − 2027)).
let private quarterPercentAMonth = IndexPath.create (Month.january 2026) 0.03 (Array.create 1200 0.0025)

let private valueOn (path: Projection.IndexPath) : Projection.RulesValue =
    fun year rowId -> Projection.valueOf (defaults ()) rules.Value path year rowId

let private check (railroad: Result<unit, MonteCarloError>) = railroad |> Result.mapError toAppError |> railroadWrapper

let private month (year: int) (monthOfYear: int) = Month.create year monthOfYear

let private cents (x: float<usd>) = (float x).ToString("F2", CultureInfo.InvariantCulture)

let private curve () = (RulesData.tables rules.Value).ageCurve

let private noGrowth = 1.0<usd/usdToday>

// The state the embedded rules data carries, North Carolina, which it records as a Medicaid
// expansion state (rules data §7.1).
let private northCarolina () = (RulesData.tables rules.Value).states["NC"]

// The 2027 credit on the embedded rules data for North Carolina, with a level monthly benchmark
// premium.
let private credit2027 (householdSize: int) (income: float<usd>) (monthlyBenchmark: float<usd>) =
    AcaCredit.forYear rules.Value (valueOn flat) (northCarolina ()) householdSize 2027 income (List.replicate 12 monthlyBenchmark)

let private premiumCents (growth: float<usd/usdToday>) (age: int) =
    Marketplace.premiumForMonth (curve ()) 500.0<usdToday> growth age |> Result.map cents

// =============================================================================
// REQ-MC-8.2 — the marketplace premium
// =============================================================================

[<Fact>]
let ``REQ-MC-8.2 a Person under 65 is charged the configured age-21 benchmark premium times the age-curve ratio for their age`` () =
    // Age-21 benchmark 500 a month: age 50 × 1.786 = 893.00; age 60 × 2.714 = 1,357.00; age 64 ×
    // 3.000 = 1,500.00.
    Assert.Equal<Result<string, MonteCarloError> list>(
        [ Ok "893.00"; Ok "1357.00"; Ok "1500.00" ],
        [ 50; 60; 64 ] |> List.map (premiumCents noGrowth)
    )

[<Fact(Skip = "carried to slice 8: the month's age is an input here; the retirement month's outflows rate the premium by the Person's age in the month")>]
let ``REQ-MC-8.2 REQ-MC-6.5 the premium's age is the Person's age on the month's first day, so a birthday on the 2nd keeps the previous age's ratio for that month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 the household's premium sums the age-rated premium of each Person under 65 and nothing for a Person on Medicare`` () =
    // Retired since July 2030; in March 2031 ages 60 and 63: 500 × (2.714 + 2.952) = 2,833.00.
    // Ages 60 and 66 (on Medicare since 2029): 500 × 2.714 = 1,357.00 only.
    let at60 = LocalDate(1970, 6, 15), 60
    let at63 = LocalDate(1967, 6, 15), 63
    let at66 = LocalDate(1964, 6, 15), 66
    let household persons =
        Marketplace.householdPremiumForMonth (curve ()) 500.0<usdToday> noGrowth (month 2030 7) (month 2031 3) persons
        |> Result.map cents
    Assert.Equal<Result<string, MonteCarloError> list>(
        [ Ok "2833.00"; Ok "1357.00" ],
        [ household [ at60; at63 ]; household [ at60; at66 ] ]
    )

[<Fact>]
let ``REQ-MC-8.2 marketplace premium is first charged in the Retirement Date's month and not in the month before`` () =
    // Retirement Date July 2030, one Person aged 60: June 0; July 1,357.00.
    let inMonth m =
        Marketplace.householdPremiumForMonth (curve ()) 500.0<usdToday> noGrowth (month 2030 7) m [ LocalDate(1970, 3, 15), 60 ]
        |> Result.map cents
    Assert.Equal<Result<string, MonteCarloError> list>([ Ok "0.00"; Ok "1357.00" ], [ inMonth (month 2030 6); inMonth (month 2030 7) ])

[<Fact>]
let ``REQ-MC-8.2 REQ-MC-8.4 REQ-MC-6.5 a Person turning 65 on the 15th is on Medicare from that month, with no marketplace premium, and on the marketplace the month before`` () =
    // Born 15 June 1966, retired since January 2030: attains 65 on 14 June 2031, so Medicare from
    // June 2031. May 2031 (age 64): 500 × 3.000 = 1,500.00 and not on Medicare. June 2031 (still 64
    // on the 1st): no marketplace premium, on Medicare.
    let born = LocalDate(1966, 6, 15)
    let premium m =
        Marketplace.householdPremiumForMonth (curve ()) 500.0<usdToday> noGrowth (month 2030 1) m [ born, 64 ]
        |> Result.map cents
    Assert.Equal<Result<string, MonteCarloError> list>([ Ok "1500.00"; Ok "0.00" ], [ premium (month 2031 5); premium (month 2031 6) ])
    Assert.Equal<bool list>([ false; true ], [ Medicare.isCovered born (month 2031 5); Medicare.isCovered born (month 2031 6) ])

[<Fact>]
let ``REQ-MC-8.2 REQ-MC-8.4 REQ-MC-6.5 a Person turning 65 on the 1st is on Medicare from the month before, with no marketplace premium that month`` () =
    // Born 1 June 1966, retired since January 2030: attains 65 on 31 May 2031, so Medicare from May
    // 2031. April 2031 (age 64): 1,500.00 and not on Medicare. May 2031 (64 on the 1st): no
    // marketplace premium, on Medicare.
    let born = LocalDate(1966, 6, 1)
    let premium m =
        Marketplace.householdPremiumForMonth (curve ()) 500.0<usdToday> noGrowth (month 2030 1) m [ born, 64 ]
        |> Result.map cents
    Assert.Equal<Result<string, MonteCarloError> list>([ Ok "1500.00"; Ok "0.00" ], [ premium (month 2031 4); premium (month 2031 5) ])
    Assert.Equal<bool list>([ false; true ], [ Medicare.isCovered born (month 2031 4); Medicare.isCovered born (month 2031 5) ])

[<Fact>]
let ``REQ-MC-8.2 the benchmark premium grows from the as-of date by the Life's inflation compounded with the configured medical trend`` () =
    // Prices up 10% since the as-of month, trend 4.5%. After 24 months: 1.1 × 1.045² = 1.2012275;
    // after 18 months: 1.1 × 1.045^1.5 = 1.17507915. Age 60 at 500: 1,357 × 1.2012275 = 1,630.0657
    // → 1,630.07.
    let g24 = Marketplace.medicalGrowth 1.1 0.045 24
    let g18 = Marketplace.medicalGrowth 1.1 0.045 18
    Assert.Equal(1.2012275, float g24, 10)
    Assert.Equal(1.17507915, float g18, 8)
    Assert.Equal(Ok "1630.07", premiumCents g24 60)

// =============================================================================
// REQ-MC-8.2 — the premium tax credit
// =============================================================================

// 2027 coverage uses the 2026 guidelines: two people 21,640, four 33,000.

[<Fact>]
let ``REQ-MC-8.2 the premium tax credit is the household's benchmark premium less the applicable percentage of ACA income`` () =
    // Two people, income 60,000: 60,000 ÷ 21,640 = 2.772643 of the poverty line, in the 250–300
    // band: 8.66 + (10.22 − 8.66) × 0.272643 ÷ 0.5 = 9.510647%. Benchmark 1,500 a month = 18,000 a
    // year; 18,000 − 0.09510647 × 60,000 = 18,000 − 5,706.39 = 12,293.61.
    result {
        let! c = credit2027 2 60000.0<usd> 1500.0<usd>
        Assert.Equal("12293.61", cents c.credit)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.2 within a poverty-line band the applicable percentage rises linearly from the band's initial to its final percentage`` () =
    // 2027: 175% is halfway through 150–200: 4.30 + ½ (6.78 − 4.30) = 5.54%; 225% halfway through
    // 200–250: 6.78 + ½ (8.66 − 6.78) = 7.72%; 160% a fifth through 150–200: 4.30 + 0.2 × 2.48 =
    // 4.796%.
    result {
        let! bands = Projection.applicablePercentageBands rules.Value 2027
        Assert.Equal<string list>(
            [ "0.055400"; "0.077200"; "0.047960" ],
            [ 1.75; 2.25; 1.6 ]
            |> List.map (fun r ->
                AcaCredit.applicablePercentage bands r
                |> Option.map (fun p -> p.ToString("F6", CultureInfo.InvariantCulture))
                |> Option.defaultValue "none")
        )
    }
    |> check

[<Fact>]
let ``REQ-MC-8.2 the credit is zero when the applicable percentage of ACA income exceeds the benchmark premium`` () =
    // Two people, income 85,000: 3.928 of the poverty line, 10.22% → 8,687 a year, 723.92 a month,
    // against a benchmark of 600 a month: zero, not negative.
    result {
        let! c = credit2027 2 85000.0<usd> 600.0<usd>
        Assert.Equal(Some 0.1022, c.applicablePercentage)
        Assert.Equal("0.00", cents c.credit)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.2 ACA income includes non-taxable Social Security, so adding non-taxable benefits at unchanged taxable income lowers the credit`` () =
    // AGI 50,000, no tax-exempt interest. Without benefits: income 50,000, 2.310536 of the line,
    // 6.78 + 1.88 × 0.310536 ÷ 0.5 = 7.947616%; credit 18,000 − 3,973.81 = 14,026.19. With 8,000 of
    // non-taxable benefits: income 58,000, 2.680222, 8.66 + 1.56 × 0.180222 ÷ 0.5 = 9.222292%;
    // credit 18,000 − 5,348.93 = 12,651.07.
    let without = AcaCredit.householdIncome 50000.0<usd> 0.0<usd> 0.0<usd>
    let withBenefits = AcaCredit.householdIncome 50000.0<usd> 0.0<usd> 8000.0<usd>
    result {
        let! a = credit2027 2 without 1500.0<usd>
        let! b = credit2027 2 withBenefits 1500.0<usd>
        Assert.Equal<string list>([ "50000.00"; "58000.00" ], [ cents without; cents withBenefits ])
        Assert.Equal<string list>([ "14026.19"; "12651.07" ], [ cents a.credit; cents b.credit ])
    }
    |> check

[<Fact>]
let ``REQ-MC-8.2 the credit for a coverage year measures income against the previous year's poverty line`` () =
    // Two people: 2027 coverage uses 2026's 21,640; 2026 coverage uses 2025's 21,150.
    result {
        let! for2027 = AcaCredit.povertyLine rules.Value (valueOn flat) 2027 2
        let! for2026 = AcaCredit.povertyLine rules.Value (valueOn flat) 2026 2
        let! c = credit2027 2 60000.0<usd> 1500.0<usd>
        Assert.Equal<string list>([ "21640.00"; "21150.00"; "21640.00" ], [ cents for2027; cents for2026; cents c.povertyLine ])
    }
    |> check

[<Fact(Skip = "carried to slice 9: the credit takes a household size; the annual plan computes it from the configured tax household")>]
let ``REQ-MC-8.2 with no configured tax household the credit uses the two-person poverty line`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact(Skip = "carried to slice 9: the credit takes a household size; the annual plan computes it from the configured tax household by year")>]
let ``REQ-MC-8.2 a tax household of three configured for a year uses the three-person poverty line in that year only`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 ACA income of exactly 400 percent of the poverty line receives a credit at the 300-400 band's percentage`` () =
    // Four people, income 4 × 33,000 = 132,000: 10.22%; 18,000 − 13,490.40 = 4,509.60.
    result {
        let! c = credit2027 4 132000.0<usd> 1500.0<usd>
        Assert.Equal(Some 0.1022, c.applicablePercentage)
        Assert.Equal("4509.60", cents c.credit)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.2 ACA income above 400 percent of the poverty line receives no credit`` () =
    // Four people, income 132,001: none, though 18,000 − 0.1022 × 132,001 would be positive.
    result {
        let! c = credit2027 4 132001.0<usd> 1500.0<usd>
        Assert.Equal(None, c.applicablePercentage)
        Assert.Equal("0.00", cents c.credit)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.2 ACA income below 138 percent of the poverty line receives no credit and the household pays the full premium`` () =
    // Four people, income 1.30 × 33,000 = 42,900 (the under-133 band would give 2.15%): no credit,
    // so a month's outflow is the whole 1,500 premium.
    result {
        let! c = credit2027 4 42900.0<usd> 1500.0<usd>
        Assert.Equal("0.00", cents c.credit)
        Assert.Equal("1500.00", Marketplace.outflowForMonth c.credit 12 1500.0<usd> |> cents)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.2 ACA income of exactly 138 percent of the poverty line receives no credit and the household pays the full premium`` () =
    // Four people, income 1.38 × 33,000 = 45,540: Medicaid-eligible ("up to 138%", rules data §9.3),
    // so no credit (ruled 2026-12-18), and a month's outflow is the whole 1,500 premium. (A credit at
    // the 133–150 band would be 18,000 − 0.0354471 × 45,540 = 16,385.74.)
    result {
        let! c = credit2027 4 45540.0<usd> 1500.0<usd>
        Assert.Equal("0.00", cents c.credit)
        Assert.Equal("1500.00", Marketplace.outflowForMonth c.credit 12 1500.0<usd> |> cents)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.2 ACA income of exactly 138 percent of the two-person poverty line receives no credit, though its float quotient lands just above 1.38`` () =
    // Two people, income 1.38 × 21,640 = 29,863.20; 29,863.20 ÷ 21,640 in floating point is
    // 1.3800000000000001. Still exactly the Medicaid line: no credit.
    result {
        let! c = credit2027 2 29863.2<usd> 1500.0<usd>
        Assert.Equal(None, c.applicablePercentage)
        Assert.Equal("0.00", cents c.credit)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.2 ACA income of exactly 133 percent of the poverty line takes the 133-150 band's initial percentage, though its float quotient lands just below 1.33`` () =
    // One person, 2027 coverage on 2026's 15,960: income 1.33 × 15,960 = 21,226.80, whose float
    // quotient is 1.3299999999999998. The 133–150 band's initial 3.23%, not the under-133 band's
    // 2.15%.
    result {
        let! bands = Projection.applicablePercentageBands rules.Value 2027
        let! poverty = AcaCredit.povertyLine rules.Value (valueOn flat) 2027 1
        Assert.Equal(Some 0.0323, AcaCredit.applicablePercentage bands (21226.8<usd> / poverty))
    }
    |> check

[<Fact>]
let ``REQ-MC-8.2 a tax household larger than eight uses the eight-person poverty line plus the additional-person amount for each further person`` () =
    // 2027 coverage on 2026's guidelines: ten people, 55,720 + 2 × 5,680 = 67,080.
    result {
        let! line = AcaCredit.povertyLine rules.Value (valueOn flat) 2027 10
        Assert.Equal("67080.00", cents line)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.2 a tax household of no people fails, naming the year and the size`` () =
    match AcaCredit.povertyLine rules.Value (valueOn flat) 2027 0 with
    | Error(AcaTaxHouseholdSizeNotPositive(year, size)) -> Assert.Equal((2027, 0), (year, size))
    | Error e -> Assert.Fail $"Wrong error. {e}"
    | Ok _ -> Assert.Fail "Expected failure; got success"

// =============================================================================
// REQ-MC-8.3 — the monthly outflow and its true-up
// =============================================================================

[<Fact>]
let ``REQ-MC-8.3 each month's marketplace outflow is the month's premium less one twelfth of the credit the year's plan estimated`` () =
    // January plan estimate 6,000 over its twelve months: 1,500 − 500 = 1,000.
    Assert.Equal("1000.00", Marketplace.outflowForMonth 6000.0<usd> 12 1500.0<usd> |> cents)

[<Fact(Skip = "carried to slice 9: the outflow takes the plan's month count as an input; the annual plan sets it")>]
let ``REQ-MC-8.3 in the Retirement Date's year the estimated credit is shared equally over the months from the Retirement Date's month to December`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.3 when actual income gives a larger credit than the estimate the December true-up refunds the difference`` () =
    // Estimate 5,000; actual 6,200: 1,200 refunded (−1,200 owed).
    Assert.Equal("-1200.00", AcaCredit.reconciliation 5000.0<usd> 6200.0<usd> |> cents)

[<Fact>]
let ``REQ-MC-8.3 when actual income gives a smaller credit than the estimate the December true-up charges the whole difference`` () =
    // Estimate 6,000; actual 4,000: 2,000 owed.
    Assert.Equal("2000.00", AcaCredit.reconciliation 6000.0<usd> 4000.0<usd> |> cents)

[<Fact>]
let ``REQ-MC-8.3 actual income above the income cap makes the December true-up repay the entire estimated credit, uncapped`` () =
    // Estimate 9,000; actual income 140,000 for two people (6.47 × the line): no credit, so all
    // 9,000 is repaid.
    result {
        let! actual = credit2027 2 140000.0<usd> 1500.0<usd>
        Assert.Equal("9000.00", AcaCredit.reconciliation 9000.0<usd> actual.credit |> cents)
    }
    |> check

// =============================================================================
// REQ-MC-8.4 — Medicare
// =============================================================================

// Premiums for a month whose lookback year's household Medicare income is the one given (every
// tax year has the same income).
let private premiums (path: Projection.IndexPath) (supplemental: float<usdToday>) (growth: float<usd/usdToday>) (lookbackIncome: float<usd>) (m: Month.Month) =
    Medicare.premiumsForMonth rules.Value (valueOn path) supplemental growth (fun _ -> lookbackIncome) m

let private shown (p: Medicare.MonthlyPremiums) =
    [ cents p.partB; cents p.partD; cents p.partBSurcharge; cents p.partDSurcharge; cents p.supplemental ]

[<Fact>]
let ``REQ-MC-8.4 a Person on Medicare whose household Medicare income two years earlier is in the lowest tier pays the Part B standard and Part D base premiums with no surcharge`` () =
    // 2027, income 200,000 ≤ 224,000: 209.40 and 41.33, no surcharges.
    result {
        let! p = premiums flat 0.0<usdToday> noGrowth 200000.0<usd> (month 2027 1)
        Assert.Equal<string list>([ "209.40"; "41.33"; "0.00"; "0.00"; "0.00" ], shown p)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.4 household Medicare income two years earlier in a surcharge tier adds that tier's Part B and Part D surcharges`` () =
    // 2027, income 300,000 in (282,000, 354,000]: surcharges 209.40 and 39.70.
    result {
        let! p = premiums flat 0.0<usdToday> noGrowth 300000.0<usd> (month 2027 1)
        Assert.Equal<string list>([ "209.40"; "41.33"; "209.40"; "39.70"; "0.00" ], shown p)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.4 the surcharge tier follows Medicare income from two years earlier, not the current or previous year's`` () =
    // Premiums for 2029 take the 2027 tax year's income; 2030's take 2028's. With 300,000 of income
    // in 2027 and 100,000 in every other year, on `flat`: January 2029 is in the second tier
    // (282,000 to 354,000; the thresholds do not move), so its Part B surcharge is 1.0 × the Part B
    // premium, 209.40 × 1.045² = 228.672 → 228.70. January 2028 and January 2030 have none.
    let income (taxYear: int) = if taxYear = 2027 then 300000.0<usd> else 100000.0<usd>
    let surcharge m =
        Medicare.premiumsForMonth rules.Value (valueOn flat) 0.0<usdToday> noGrowth income m
        |> Result.map (fun p -> cents p.partBSurcharge)
    Assert.Equal<int list>([ 2027; 2028 ], [ Medicare.lookbackYear rules.Value 2029; Medicare.lookbackYear rules.Value 2030 ])
    Assert.Equal<Result<string, MonteCarloError> list>(
        [ Ok "0.00"; Ok "228.70"; Ok "0.00" ],
        [ surcharge (month 2028 1); surcharge (month 2029 1); surcharge (month 2030 1) ]
    )

[<Fact>]
let ``REQ-MC-8.4 Medicare income exactly at a tier's upper threshold is charged that tier's surcharge, not the next tier's`` () =
    // 2027: 224,000 is the no-surcharge tier's top (no surcharge); 282,000 the first tier's top
    // (83.70 and 15.40, not 209.40 and 39.70).
    result {
        let! atFirst = premiums flat 0.0<usdToday> noGrowth 224000.0<usd> (month 2027 1)
        let! atSecond = premiums flat 0.0<usdToday> noGrowth 282000.0<usd> (month 2027 1)
        Assert.Equal<string list>([ "0.00"; "0.00" ], [ cents atFirst.partBSurcharge; cents atFirst.partDSurcharge ])
        Assert.Equal<string list>([ "83.70"; "15.40" ], [ cents atSecond.partBSurcharge; cents atSecond.partDSurcharge ])
    }
    |> check

[<Fact>]
let ``REQ-MC-8.4 the surcharge tier compares the two Persons' combined Medicare income with the rules data's joint thresholds, so income placing one Person alone in a surcharge tier but the couple below the joint threshold incurs no surcharge`` () =
    // 2027: combined income 150,000 is above the single first threshold (112,000) but below the
    // joint one (224,000): no surcharge.
    result {
        let! p = premiums flat 0.0<usdToday> noGrowth 150000.0<usd> (month 2027 1)
        Assert.Equal<string list>([ "0.00"; "0.00" ], [ cents p.partBSurcharge; cents p.partDSurcharge ])
    }
    |> check

[<Fact>]
let ``REQ-MC-8.4 non-taxable Social Security does not count toward the surcharge tier's income`` () =
    // AGI 220,000, no tax-exempt interest, 30,000 of non-taxable benefits: Medicare income 220,000,
    // no surcharge in 2027 (with the benefits it would be 250,000, the first tier's 83.70).
    let income = Medicare.householdIncome 220000.0<usd> 0.0<usd>
    result {
        let! p = premiums flat 0.0<usdToday> noGrowth income (month 2027 1)
        Assert.Equal("220000.00", cents income)
        Assert.Equal<string list>([ "0.00"; "0.00" ], [ cents p.partBSurcharge; cents p.partDSurcharge ])
    }
    |> check

[<Fact>]
let ``REQ-MC-8.4 for a lookback year wholly before the Retirement Date's year Medicare income is the configured base salary plus that year's bonus`` () =
    // Retirement Date's year 2030. For tax year 2028 the income is the configured salary (150,000)
    // plus bonus (20,000) = 170,000, not the Life's recorded 400,000; for 2030 it is the recorded.
    let configured (_: int) = 150000.0<usd> + 20000.0<usd>
    let recorded (_: int) = 400000.0<usd>
    Assert.Equal<string list>(
        [ "170000.00"; "170000.00"; "400000.00" ],
        [ 2028; 2029; 2030 ] |> List.map (Medicare.incomeOfTaxYear 2030 configured recorded >> cents)
    )

[<Fact(Skip = "carried to slice 8: the tier takes the year's recorded Medicare income; the retirement month computes it")>]
let ``REQ-MC-8.4 REQ-MC-7.10 for a lookback year that is the Retirement Date's year the surcharge tier uses the Medicare income REQ-MC-7.10 computes for that year: wages before the Retirement Date plus investment income from it on`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact(Skip = "carried to slice 8: premiums here are per Person; the retirement month's outflows add the household's")>]
let ``REQ-MC-8.4 each Person on Medicare pays their own premiums and surcharges, so two Persons on Medicare pay both`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.4 each Person on Medicare adds the configured supplemental coverage grown from today's dollars by inflation compounded with the medical trend`` () =
    // 300 a month today; prices up 10% and 24 months at 4.5%: 300 × 1.1 × 1.045² = 360.36825 → 360.37.
    result {
        let! p = premiums flat 300.0<usdToday> (Marketplace.medicalGrowth 1.1 0.045 24) 200000.0<usd> (month 2027 1)
        Assert.Equal("360.37", cents p.supplemental)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.4 a Part B or Part D premium or surcharge after 2027 is the 2027 value grown by the Life's inflation compounded with the configured medical trend`` () =
    // 2028 on quarterPercentAMonth: F = 1.0025¹² = 1.030416, trend 4.5% (the default).
    // Part B 209.40 × 1.030416 × 1.045 = 225.4787 → 225.50; Part D 41.33 × … = 44.5035 → 44.50.
    // Joint thresholds 2028: 2 × (141,000 × F → 145,000) = 290,000 and 2 × (177,000 × F → 182,000) =
    // 364,000, so 320,000 is the second tier: Part B surcharge 1.0 × 225.50 = 225.50, Part D
    // 24.5/25.5 × 44.50 = 42.75.
    result {
        let! p = premiums quarterPercentAMonth 0.0<usdToday> noGrowth 320000.0<usd> (month 2028 1)
        Assert.Equal<string list>([ "225.50"; "44.50"; "225.50"; "42.75"; "0.00" ], shown p)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.4 projected Part B and Part D premiums are rounded to the nearest $0.10`` () =
    // 2029 on quarterPercentAMonth: 209.40 × 1.0025²⁴ × 1.045² = 242.7920 → 242.80 (not 242.79);
    // 41.33 × 1.0025²⁴ × 1.045² = 47.9207 → 47.90 (not 47.92).
    result {
        let! p = premiums quarterPercentAMonth 0.0<usdToday> noGrowth 100000.0<usd> (month 2029 6)
        Assert.Equal<string list>([ "242.80"; "47.90" ], [ cents p.partB; cents p.partD ])
    }
    |> check

// =============================================================================
// REQ-MC-8.5 — out-of-pocket
// =============================================================================

[<Fact>]
let ``REQ-MC-8.5 each month from the Retirement Date charges each Person one twelfth of the configured yearly out-of-pocket amount grown from today's dollars by inflation compounded with the medical trend`` () =
    // 6,000 a year today; prices up 5% and 30 months at 4.5%: 500 × 1.05 × 1.045^2.5 = 500 ×
    // 1.17214145 = 586.0707 → 586.07.
    Assert.Equal("586.07", OutOfPocket.forMonth 6000.0<usdToday> (Marketplace.medicalGrowth 1.05 0.045 30) |> cents)

[<Fact(Skip = "carried to slice 8: out-of-pocket here is per month; the retirement month's outflows decide which months charge it")>]
let ``REQ-MC-8.5 REQ-MC-8.1 in the Retirement Date's year out-of-pocket is charged for the months from the Retirement Date's month only, none before`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact(Skip = "carried to slice 8: out-of-pocket here is per Person; the retirement month's outflows add the household's")>]
let ``REQ-MC-8.5 the household's out-of-pocket cost for a year is the configured per-Person amount counted once for each Person`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-8.7 — the HSA
// =============================================================================

let private withdraw (holderAge: int) (costs: Hsa.QualifiedCosts) (unreimbursed: float<usd>) (amount: float<usd>) =
    Hsa.qualifiedPayment rules.Value holderAge costs unreimbursed amount

let private noCosts = Hsa.qualifiedCosts 60 0.0<usd> 0.0<usd>

// Tax-free (costs as they arrive, then the unreimbursed total), ordinary income, the additional
// tax's base, and the unreimbursed total after.
let private split (w: Hsa.Withdrawal) =
    [ cents (w.paysOutOfPocket + w.paysMedicare + w.fromUnreimbursedTotal); cents w.ordinaryIncome; cents w.additionalTaxBase; cents w.unreimbursedTotalAfter ]

// One Person's Medicare month in 2027 with a first-tier surcharge (income 250,000): Part B 209.40 +
// 83.70, Part D 41.33 + 15.40 = 349.83, and supplemental coverage 250.
let private medicareMonth () = premiums flat 250.0<usdToday> noGrowth 250000.0<usd> (month 2027 1)

[<Fact>]
let ``REQ-MC-8.7 an HSA withdrawal paying out-of-pocket costs in the month they arrive is tax-free before 65`` () =
    // Holder 60, 800 of out-of-pocket costs arriving, no unreimbursed total, 800 withdrawn.
    result {
        let qualified = Hsa.qualifiedCosts 60 800.0<usd> 0.0<usd>
        let! w = withdraw 60 qualified 0.0<usd> 800.0<usd>
        Assert.Equal<string list>([ "800.00"; "0.00"; "0.00"; "0.00" ], split w)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.7 an HSA withdrawal paying out-of-pocket costs in the month they arrive is tax-free from 65`` () =
    result {
        let qualified = Hsa.qualifiedCosts 67 800.0<usd> 0.0<usd>
        let! w = withdraw 67 qualified 0.0<usd> 800.0<usd>
        Assert.Equal<string list>([ "800.00"; "0.00"; "0.00"; "0.00" ], split w)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.7 from the holder's 65th birthday an HSA withdrawal paying the household's Part B and Part D premiums with surcharges is tax-free`` () =
    // Holder 66; both Persons on Medicare with first-tier surcharges: 2 × 349.83 = 699.66 withdrawn.
    result {
        let! p = medicareMonth ()
        let household = 2.0 * Medicare.partsBAndD p
        let qualified = Hsa.qualifiedCosts 66 0.0<usd> household
        let! w = withdraw 66 qualified 0.0<usd> 699.66<usd>
        Assert.Equal<string list>([ "699.66"; "0.00"; "0.00"; "0.00" ], split w)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.7 an HSA withdrawal paying the spouse's Medicare premiums before the holder reaches 65 is ordinary income plus the additional tax`` () =
    // Holder 63; the spouse's Part B and D with surcharges, 349.83, withdrawn: all of it ordinary
    // income and the additional tax's base.
    result {
        let! p = medicareMonth ()
        let qualified = Hsa.qualifiedCosts 63 0.0<usd> (Medicare.partsBAndD p)
        let! w = withdraw 63 qualified 0.0<usd> 349.83<usd>
        Assert.Equal<string list>([ "0.00"; "349.83"; "349.83"; "0.00" ], split w)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.7 an HSA withdrawal paying supplemental coverage premiums before 65 is ordinary income plus the additional tax`` () =
    // Holder 64 paying the spouse's supplemental coverage, 250 (no qualified costs arriving).
    result {
        let! p = medicareMonth ()
        let qualified = Hsa.qualifiedCosts 64 0.0<usd> (Medicare.partsBAndD p)
        let! w = withdraw 64 qualified 0.0<usd> 250.0<usd>
        Assert.Equal<string list>([ "0.00"; "250.00"; "250.00"; "0.00" ], split w)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.7 an HSA withdrawal paying supplemental coverage premiums from 65 is ordinary income with no additional tax, though Part B and D premiums the same month are tax-free`` () =
    // Holder 66 withdraws his whole Medicare month, 349.83 + 250 = 599.83: 349.83 tax-free, 250
    // ordinary income with no additional tax.
    result {
        let! p = medicareMonth ()
        let qualified = Hsa.qualifiedCosts 66 0.0<usd> (Medicare.partsBAndD p)
        let! w = withdraw 66 qualified 0.0<usd> (Medicare.total p)
        Assert.Equal<string list>([ "349.83"; "250.00"; "0.00"; "0.00" ], split w)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.7 an HSA withdrawal paying marketplace premiums before 65 is ordinary income plus the 20 percent additional tax`` () =
    // Holder 60, 1,200 of marketplace premium: ordinary income 1,200 and the additional tax's base
    // 1,200 (the rate, 20%, is applied with the year's tax).
    result {
        let qualified = Hsa.qualifiedCosts 60 0.0<usd> 0.0<usd>
        let! w = withdraw 60 qualified 0.0<usd> 1200.0<usd>
        Assert.Equal<string list>([ "0.00"; "1200.00"; "1200.00"; "0.00" ], split w)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.7 an HSA withdrawal paying marketplace premiums from 65 is ordinary income with no additional tax`` () =
    // Holder 66 paying the younger spouse's marketplace premium, 1,200.
    result {
        let qualified = Hsa.qualifiedCosts 66 0.0<usd> 0.0<usd>
        let! w = withdraw 66 qualified 0.0<usd> 1200.0<usd>
        Assert.Equal<string list>([ "0.00"; "1200.00"; "0.00"; "0.00" ], split w)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.7 REQ-MC-6.5 a non-qualified HSA withdrawal in the month the holder turns 65 on the 15th bears the additional tax, and one in the next month does not`` () =
    // Holder born 15 June 1962: 64 on 1 June 2027, 65 on 1 July. 3,000 withdrawn with nothing
    // qualified, read by the holder's age in the month (HsaPolicy): in June ordinary income with the
    // additional tax's base 3,000; in July ordinary income, base 0.
    result {
        let born = LocalDate(1962, 6, 15)
        let! june = HsaPolicy.withdrawal rules.Value born (month 2027 6) 0.0<usd> 0.0<usd> 0.0<usd> 3000.0<usd>
        let! july = HsaPolicy.withdrawal rules.Value born (month 2027 7) 0.0<usd> 0.0<usd> 0.0<usd> 3000.0<usd>
        Assert.Equal<string list>([ "0.00"; "3000.00"; "3000.00"; "0.00" ], split june)
        Assert.Equal<string list>([ "0.00"; "3000.00"; "0.00"; "0.00" ], split july)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.7 a non-qualified HSA withdrawal from 65 is ordinary income with no additional tax`` () =
    // 3,000 with nothing qualified: at 65, ordinary income with no additional tax; at 64 the same
    // withdrawal carries it.
    result {
        let! at65 = withdraw 65 noCosts 0.0<usd> 3000.0<usd>
        let! at64 = withdraw 64 noCosts 0.0<usd> 3000.0<usd>
        Assert.Equal<string list>([ "0.00"; "3000.00"; "0.00"; "0.00" ], split at65)
        Assert.Equal<string list>([ "0.00"; "3000.00"; "3000.00"; "0.00" ], split at64)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.7 an HSA withdrawal within the configured unreimbursed qualified expenses is tax-free whatever it pays`` () =
    // Holder 60 with 5,000 unreimbursed, withdrawing 3,000 for a marketplace premium (nothing
    // qualified arriving): tax-free, 2,000 left.
    result {
        let! w = withdraw 60 noCosts 5000.0<usd> 3000.0<usd>
        Assert.Equal<string list>([ "3000.00"; "0.00"; "0.00"; "2000.00" ], split w)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.7 qualified out-of-pocket costs paid from other money raise the unreimbursed total by their amount`` () =
    // 5,000 plus 700 paid from other money = 5,700.
    Assert.Equal("5700.00", Hsa.addPaidFromOtherMoney 700.0<usd> 5000.0<usd> |> cents)

[<Fact>]
let ``REQ-MC-8.7 Medicare premiums paid from other money do not raise the unreimbursed total`` () =
    // Holder 66 with 5,000 unreimbursed; 300 of out-of-pocket and 349.83 of Part B and D arrive.
    // Nothing withdrawn: the 300 out-of-pocket paid from other money raises the total to 5,300, the
    // 349.83 of premiums does not (not 5,649.83). 400 withdrawn pays the 300 out-of-pocket first, then
    // 100 of premiums; the other 249.83 of premiums is paid from other money and the total stays 5,000.
    result {
        let! p = medicareMonth ()
        let costs = Hsa.qualifiedCosts 66 300.0<usd> (Medicare.partsBAndD p)
        let! none = withdraw 66 costs 5000.0<usd> 0.0<usd>
        let! some = withdraw 66 costs 5000.0<usd> 400.0<usd>
        let after (w: Hsa.Withdrawal) = Hsa.addPaidFromOtherMoney w.outOfPocketUnpaid w.unreimbursedTotalAfter |> cents
        Assert.Equal<string list>([ "5300.00"; "5000.00" ], [ after none; after some ])
    }
    |> check

[<Fact>]
let ``REQ-MC-8.7 an HSA reimbursement lowers the unreimbursed total, so a later withdrawal is tax-free only up to the remainder`` () =
    // Holder 60, 5,000 unreimbursed: 3,000 reimbursed leaves 2,000; a later 3,000 is tax-free for
    // 2,000 and leaves nothing.
    result {
        let! first = withdraw 60 noCosts 5000.0<usd> 3000.0<usd>
        let! later = withdraw 60 noCosts first.unreimbursedTotalAfter 3000.0<usd>
        Assert.Equal("2000.00", cents first.unreimbursedTotalAfter)
        Assert.Equal<string list>([ "2000.00"; "0.00" ], [ cents later.fromUnreimbursedTotal; cents later.unreimbursedTotalAfter ])
    }
    |> check

[<Fact>]
let ``REQ-MC-8.7 the part of an HSA withdrawal beyond the unreimbursed total is ordinary income plus the additional tax before 65`` () =
    // Holder 60, 1,000 unreimbursed, 2,500 withdrawn: 1,000 tax-free, 1,500 ordinary income and the
    // additional tax's base.
    result {
        let! w = withdraw 60 noCosts 1000.0<usd> 2500.0<usd>
        Assert.Equal<string list>([ "1000.00"; "1500.00"; "1500.00"; "0.00" ], split w)
    }
    |> check

[<Fact>]
let ``REQ-MC-8.7 the part of an HSA withdrawal beyond the unreimbursed total is ordinary income with no additional tax from 65`` () =
    result {
        let! w = withdraw 66 noCosts 1000.0<usd> 2500.0<usd>
        Assert.Equal<string list>([ "1000.00"; "1500.00"; "0.00"; "0.00" ], split w)
    }
    |> check

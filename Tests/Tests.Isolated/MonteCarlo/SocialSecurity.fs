module Tests.Isolated.MonteCarlo.SocialSecurity

open System.Globalization
open Xunit
open NodaTime
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Ui.InterfaceBridge.BoundaryConverters
open Tests.Helpers.Railroad

module Stubs = Tests.Isolated.MonteCarlo.FiTestStubs

module SS = Business.FinancialServices.MonteCarlo.SocialSecurity
module Earnings = Business.FinancialServices.MonteCarlo.EarningsRecord
module Projection = Business.FinancialServices.MonteCarlo.RulesProjection
module IndexPath = Business.FinancialServices.MonteCarlo.RulesProjection.IndexPath
module Ctx = Business.FinancialServices.MonteCarlo.InitialState
module WL = Tests.Isolated.MonteCarlo.WorkingLife

// Social Security on the embedded rules data, invented birthdates, earnings records and claiming
// ages. Every expected figure is the arithmetic of Specs/Data/MonteCarloRules.md §8 done by hand in
// exact decimal arithmetic (shown beside it); none is obtained from the code under test.
//
// The usual Life is `flat`: as of January 2026 at 0% and no inflation after, so every projected
// cost-of-living increase is zero and the wage index grows by the rules data's real-wage
// differential alone, 1.14% a year (rules data §12). Rules values for years law has set are used
// as published.

let private rules =
    lazy
        (match MonteCarloDataConverters.embeddedRulesData () with
         | Ok r -> r
         | Error e -> failwith (e.ToMessage()))

let private defaults () =
    Projection.settings rules.Value None None None |> Result.defaultWith (fun e -> failwith ((toAppError e).ToMessage()))

let private flat = IndexPath.create (Month.january 2026) 0.0 (Array.create 1200 0.0)

let private valueOn (path: Projection.IndexPath) : Projection.RulesValue =
    fun year rowId -> Projection.valueOf (defaults ()) rules.Value path year rowId

let private check (railroad: Result<unit, MonteCarloError>) = railroad |> Result.mapError toAppError |> railroadWrapper

let private claimAt (years: int) (months: int) : SS.ClaimingAge = { years = years; months = months }

let private month (year: int) (monthOfYear: int) = Month.create year monthOfYear

let private cents (x: float<usd>) = (float x).ToString("F2", CultureInfo.InvariantCulture)

// The National Average Wage Index as published (rules data §8.2), copied here so that an input
// record can be built from it without asking the code under test.
let private awi =
    Map
        [ 1989, 20099.55; 1990, 21027.98; 1991, 21811.60; 1992, 22935.42; 1993, 23132.67
          1994, 23753.53; 1995, 24705.66; 1996, 25913.90; 1997, 27426.00; 1998, 28861.44
          1999, 30469.84; 2000, 32154.82; 2001, 32921.92; 2002, 33252.09; 2003, 34064.95
          2004, 35648.55; 2005, 36952.94; 2006, 38651.41; 2007, 40405.48; 2008, 41334.97
          2009, 40711.61; 2010, 41673.83; 2011, 42979.61; 2012, 44321.67; 2013, 44888.16
          2014, 46481.52; 2015, 48098.63; 2016, 48642.15; 2017, 50321.89; 2018, 52145.80
          2019, 54099.99; 2020, 55628.60; 2021, 60575.07; 2022, 63795.13; 2023, 66621.80
          2024, 69846.57; 2025, 72800.33 ]

// Each year's earnings equal to that year's AWI times k, so that each indexes to k × AWI(indexing year).
let private awiRecord (k: float) (years: int list) : Map<int, float<usd>> =
    years |> List.map (fun y -> y, k * awi[y] * 1.0<usd>) |> Map.ofList

// The worker, Ann: born 15 July 1965. Eligibility year 2027 (62 on 14 July 2027), indexing year
// 2025, bend points 2027 (1,340 / 8,077), full retirement age 67, attained 14 July 2032.
// Record 1990–2024 at each year's AWI: each indexes to AWI(2025) = 72,800.33.
// AIME = ⌊35 × 72,800.33 ÷ 420⌋ = ⌊6,066.69⌋ = 6,066.
// PIA = 0.9 × 1,340 + 0.32 × (6,066 − 1,340) = 1,206 + 1,512.32 = 2,718.32 → 2,718.30.
let private annBorn = LocalDate(1965, 7, 15)
let private annBornOn2nd = LocalDate(1965, 7, 2)
let private annRecord = awiRecord 1.0 [ 1990..2024 ]

// The spouse, Ben: born 2 March 1966. Eligibility year 2028, indexing year 2026, full retirement
// age 67, attained 1 March 2033 (so March 2033). On `flat`, AWI(2026) = 72,800.33 × 1.0114 =
// 73,630.25 to the cent; the 2028 bend points are 180 and 1,085 × 73,630.25 ÷ 9,779.44 =
// 1,355.24 → 1,355 and 8,169.06 → 8,169.
// Record 1991–2025 at 10,000 a year, each indexed by 73,630.25 ÷ AWI(year) to the cent:
// sum ÷ 420 = 1,645.96 → AIME 1,645. PIA = 0.9 × 1,355 + 0.32 × (1,645 − 1,355) = 1,219.50 + 92.80
// = 1,312.30. Half Ann's PIA is 1,359.15, so the excess over Ben's own is 46.85.
let private benBorn = LocalDate(1966, 3, 2)
let private benRecord = [ 1991..2025 ] |> List.map (fun y -> y, 10000.0<usd>) |> Map.ofList

let private noRecord: Map<int, float<usd>> = Map.empty

let private entitled (claim: SS.ClaimingAge) (record: Map<int, float<usd>>) (born: LocalDate) =
    SS.entitlement rules.Value (valueOn flat) claim record born

let private benefitOn (path: Projection.IndexPath) (person: SS.Entitlement) (worker: SS.Entitlement) (m: Month.Month) =
    SS.scheduledBenefit rules.Value (valueOn path) person worker m

let private benefit person worker m = benefitOn flat person worker m

// Ann's benefit with a spouse who has no record, so no spousal benefit runs on the other side.
let private annAlone (claim: SS.ClaimingAge) (born: LocalDate) (m: Month.Month) =
    result {
        let! ann = entitled claim annRecord born
        let! spouse = entitled (claimAt 67 0) noRecord benBorn
        return! benefit ann spouse m
    }

let private startMonth (claim: SS.ClaimingAge) (born: LocalDate) =
    SS.firstBenefitMonth rules.Value claim born |> Result.map Month.toString

let private allOk (results: Result<'a, MonteCarloError> list) : Result<'a list, MonteCarloError> =
    List.foldBack
        (fun r acc ->
            match r, acc with
            | Ok v, Ok vs -> Ok(v :: vs)
            | Error e, _
            | _, Error e -> Error e)
        results
        (Ok [])

// =============================================================================
// REQ-MC-3.19 — the earnings record
// =============================================================================

// The primary Person's record as of 2026 with a Retirement Date in July 2029, on `flat`.
// Wage bases: 2026 184,500 and 2027 192,300 as published; 2028 = larger of 192,300 and
// 60,600 × AWI(2026) ÷ AWI(1992) = 60,600 × 73,630.25 ÷ 22,935.42 = 194,545.95 → 194,400 (nearest
// $300); 2029 = 60,600 × AWI(2027) ÷ AWI(1992), AWI(2027) = 72,800.33 × 1.0114² = 74,469.64,
// = 196,763.79 → 196,800.
let private configuredBefore2026 = Map [ 1995, 12345.67<usd>; 2010, 45000.0<usd>; 2025, 70000.0<usd> ]

// The Life's wage index growth from the as-of date (1 January 2026) to 1 January of the year, on
// `flat`: 1.0114^(year − 2026).
let private flatWageGrowth (year: int) : float<usd/usdToday> = pown 1.0114 (year - 2026) * 1.0<usd/usdToday>

let private recordAsOf2026
    (level: Earnings.FutureEarningsLevel)
    (retirementDate: Month.Month)
    (retirementYearWages: float<usd>)
    (configured: Map<int, float<usd>>)
    =
    Earnings.primaryRecord (valueOn flat) level flatWageGrowth 2026 retirementDate retirementYearWages configured

let private entries (years: int list) (record: Map<int, float<usd>>) =
    years |> List.map (fun y -> y, record |> Map.tryFind y |> Option.map cents |> Option.defaultValue "absent")

[<Fact>]
let ``REQ-MC-3.19 with no configured level the primary Person's earnings for the as-of year and each later year before the Retirement Date's year are each year's wage base`` () =
    // The simulator's default level is the wage-base level; the reading of an absent level into it
    // is the configuration reader's.
    result {
        let! record = recordAsOf2026 Earnings.WageBase (month 2029 7) 90000.0<usd> configuredBefore2026
        Assert.Equal<(int * string) list>(
            [ 2026, "184500.00"; 2027, "192300.00"; 2028, "194400.00" ],
            record |> entries [ 2026..2028 ]
        )
    }
    |> check

[<Fact>]
let ``REQ-MC-3.19 a configured level in today's dollars gives each pre-retirement year's earnings as that amount grown from the as-of date by the Life's wage index`` () =
    // 100,000 today: 2026 × 1 = 100,000; 2027 × 1.0114 = 101,140; 2028 × 1.0114² = 102,292.996
    // → 102,293.00 to the cent shown. Each is below its wage base.
    result {
        let! record = recordAsOf2026 (Earnings.TodayAmount 100000.0<usdToday>) (month 2029 7) 90000.0<usd> configuredBefore2026
        Assert.Equal<(int * string) list>(
            [ 2026, "100000.00"; 2027, "101140.00"; 2028, "102293.00" ],
            record |> entries [ 2026..2028 ]
        )
    }
    |> check

[<Fact>]
let ``REQ-MC-3.19 a configured level whose wage-indexed amount exceeds the year's wage base gives earnings equal to that wage base`` () =
    // 190,000 today: 2026 190,000 > 184,500 → 184,500; 2027 190,000 × 1.0114 = 192,166 < 192,300
    // → 192,166 (the cap binds only where the amount exceeds the base).
    result {
        let! record = recordAsOf2026 (Earnings.TodayAmount 190000.0<usdToday>) (month 2028 7) 90000.0<usd> configuredBefore2026
        Assert.Equal<(int * string) list>([ 2026, "184500.00"; 2027, "192166.00" ], record |> entries [ 2026; 2027 ])
    }
    |> check

[<Fact>]
let ``REQ-MC-3.19 a configured level of the wage base gives each pre-retirement year's earnings as that year's wage base, the same as no configured level`` () =
    // The exemplar configuration (as of 15 December 2026) read twice through the configuration
    // reader: once as written, with `futureEarnings: { "level": "WageBase" }`, and once with the
    // `futureEarnings` item removed. Each household's working-life earnings for 2026 and 2027 are
    // the wage bases published for those years (rules data §8.3): 184,500 and 192,300.
    let earningsOf (json: string) =
        let h = HouseholdConfiguration.read json |> WL.orFailApp
        let ctx = Ctx.prepare h WL.rules.Value WL.settings.Value |> WL.orFail
        let tables = WL.tablesFor h (WL.futureOf WL.flat 36)
        [ 2026; 2027 ] |> List.map (fun y -> y, Business.FinancialServices.MonteCarlo.WorkingLife.earningsForYear ctx tables y |> WL.orFail |> cents)
    let explicitLevel = earningsOf HouseholdConfiguration.exemplarJson
    let noLevel = earningsOf (HouseholdConfiguration.edited [ HouseholdConfiguration.remove "socialSecurity.primary.futureEarnings" ])
    Assert.Equal<(int * string) list>([ 2026, "184500.00"; 2027, "192300.00" ], explicitLevel)
    Assert.Equal<(int * string) list>([ 2026, "184500.00"; 2027, "192300.00" ], noLevel)

[<Fact>]
let ``REQ-MC-3.19 the primary Person's configured earnings for years before the as-of year enter the record unchanged`` () =
    result {
        let! record = recordAsOf2026 Earnings.WageBase (month 2029 7) 90000.0<usd> configuredBefore2026
        Assert.Equal<(int * string) list>(
            [ 1995, "12345.67"; 2010, "45000.00"; 2025, "70000.00" ],
            record |> entries [ 1995; 2010; 2025 ]
        )
    }
    |> check

[<Fact>]
let ``REQ-MC-3.19 REQ-MC-7.10 earnings for the Retirement Date's year that exceed that year's wage base are recorded as the wage base`` () =
    // Wages of 250,000 in 2029 against its wage base of 196,800; wages of 150,000 stay 150,000.
    result {
        let! over = recordAsOf2026 Earnings.WageBase (month 2029 7) 250000.0<usd> configuredBefore2026
        let! under = recordAsOf2026 Earnings.WageBase (month 2029 7) 150000.0<usd> configuredBefore2026
        Assert.Equal<(int * string) list>([ 2029, "196800.00" ], over |> entries [ 2029 ])
        Assert.Equal<(int * string) list>([ 2029, "150000.00" ], under |> entries [ 2029 ])
    }
    |> check

[<Fact>]
let ``REQ-MC-3.19 REQ-MC-7.10 when the Retirement Date falls in the as-of year that year's earnings are the wages before the Retirement Date, not the configured level`` () =
    // Retirement Date July 2026 in the as-of year 2026, wages before it 90,000, configured level
    // 150,000 today (and the wage base 184,500): 2026 is 90,000.
    result {
        let! record = recordAsOf2026 (Earnings.TodayAmount 150000.0<usdToday>) (month 2026 7) 90000.0<usd> configuredBefore2026
        Assert.Equal<(int * string) list>([ 2026, "90000.00" ], record |> entries [ 2026 ])
    }
    |> check

[<Fact>]
let ``REQ-MC-3.19 the primary Person's earnings are zero for every year after the Retirement Date's year`` () =
    // Retirement Date July 2029: no year from 2030 on carries earnings (a year absent from the
    // record is a zero, as in the AIME's 35 years).
    result {
        let! record = recordAsOf2026 Earnings.WageBase (month 2029 7) 90000.0<usd> configuredBefore2026
        Assert.Equal<(int * string) list>(
            [ 2030..2045 ] |> List.map (fun y -> y, "absent"),
            record |> entries [ 2030..2045 ] |> List.map (fun (y, v) -> y, (if v = "0.00" then "absent" else v))
        )
        Assert.Equal<(int * string) list>([ 2029, "90000.00" ], record |> entries [ 2029 ])
    }
    |> check

[<Fact>]
let ``REQ-MC-3.19 REQ-MC-3.1 a primary Person's configured earnings entry for the as-of year fails the Run before any Life is simulated, naming that entry`` () =
    let configured = configuredBefore2026 |> Map.add 2026 80000.0<usd>
    match recordAsOf2026 Earnings.WageBase (month 2029 7) 90000.0<usd> configured with
    | Error(EarningsRecordYearNotBeforeAsOfYear(year, asOfYear)) -> Assert.Equal((2026, 2026), (year, asOfYear))
    | Error e -> Assert.Fail $"Wrong error. {e}"
    | Ok _ -> Assert.Fail "Expected failure; got success"

[<Fact>]
let ``REQ-MC-3.19 REQ-MC-3.1 a primary Person's configured earnings entry for a year after the as-of year fails the Run before any Life is simulated, naming that entry`` () =
    let configured = configuredBefore2026 |> Map.add 2028 80000.0<usd>
    match recordAsOf2026 Earnings.WageBase (month 2029 7) 90000.0<usd> configured with
    | Error(EarningsRecordYearNotBeforeAsOfYear(year, asOfYear)) -> Assert.Equal((2028, 2026), (year, asOfYear))
    | Error e -> Assert.Fail $"Wrong error. {e}"
    | Ok _ -> Assert.Fail "Expected failure; got success"

// =============================================================================
// REQ-MC-3.20 — when a benefit begins (rules data §8.5)
// =============================================================================

[<Fact>]
let ``REQ-MC-3.20 REQ-MC-6.5 a claiming age before full retirement age starts the benefit in the month after the birthday month for a Person born on the 3rd or later`` () =
    // Born 15 July 1965, claiming at 62: attains 62 on 14 July 2027, so is 62 throughout August
    // first. Born 3 July 1965: attains it on 2 July, 62 throughout August first.
    result {
        let! on15th = startMonth (claimAt 62 0) (LocalDate(1965, 7, 15))
        let! on3rd = startMonth (claimAt 62 0) (LocalDate(1965, 7, 3))
        Assert.Equal<string list>([ "2027-08"; "2027-08" ], [ on15th; on3rd ])
    }
    |> check

[<Fact>]
let ``REQ-MC-3.20 REQ-MC-6.5 a claiming age before full retirement age starts the benefit in the birthday month for a Person born on the 1st or 2nd`` () =
    // Born 2 July 1965: attains 62 on 1 July 2027, so is 62 throughout July. Born 1 July 1965:
    // attains it on 30 June 2027, also 62 throughout July.
    result {
        let! on2nd = startMonth (claimAt 62 0) (LocalDate(1965, 7, 2))
        let! on1st = startMonth (claimAt 62 0) (LocalDate(1965, 7, 1))
        Assert.Equal<string list>([ "2027-07"; "2027-07" ], [ on2nd; on1st ])
    }
    |> check

[<Fact>]
let ``REQ-MC-3.20 REQ-MC-6.5 a claiming age at or after full retirement age starts the benefit in the birthday month for a Person born on the 2nd or later`` () =
    // Born 1965 (full retirement age 67). Claiming at 67: born 15 July attains it 14 July 2032;
    // born 2 July attains it 1 July 2032. Claiming at 68: born 15 July attains it 14 July 2033.
    result {
        let! on15th = startMonth (claimAt 67 0) (LocalDate(1965, 7, 15))
        let! on2nd = startMonth (claimAt 67 0) (LocalDate(1965, 7, 2))
        let! after = startMonth (claimAt 68 0) (LocalDate(1965, 7, 15))
        Assert.Equal<string list>([ "2032-07"; "2032-07"; "2033-07" ], [ on15th; on2nd; after ])
    }
    |> check

[<Fact>]
let ``REQ-MC-3.20 REQ-MC-6.5 a claiming age at or after full retirement age starts the benefit in the month before the birthday month for a Person born on the 1st`` () =
    // Born 1 July 1965, claiming at 67: attains 67 on 30 June 2032 — June.
    result {
        let! start = startMonth (claimAt 67 0) (LocalDate(1965, 7, 1))
        Assert.Equal("2032-06", start)
    }
    |> check

[<Fact>]
let ``REQ-MC-3.20 REQ-MC-6.5 a Person born on January 1 claiming at full retirement age starts in the month the previous birth year's full retirement age gives`` () =
    // Born 1 January 1960 takes the 1959 row: 66 and 10 months, attained 31 October 2026 —
    // October 2026. (On the 1960 row, 67, the claim at 66 and 10 months would be early and start
    // in November.)
    result {
        let! start = startMonth (claimAt 66 10) (LocalDate(1960, 1, 1))
        Assert.Equal("2026-10", start)
    }
    |> check

[<Fact>]
let ``REQ-MC-3.20 REQ-MC-6.5 two Persons with different claiming ages and birth months each start their benefit in the month their own age and birthdate give, not the other's`` () =
    // Ann (15 July 1965) claims at 62: August 2027. Ben (2 March 1966) claims at 67: 1 March 2033
    // — March 2033. Swapped they would be August 2028 and July 2032.
    result {
        let! ann = entitled (claimAt 62 0) annRecord annBorn
        let! ben = entitled (claimAt 67 0) benRecord benBorn
        Assert.Equal<string list>([ "2027-08"; "2033-03" ], [ Month.toString ann.firstBenefitMonth; Month.toString ben.firstBenefitMonth ])
    }
    |> check

[<Fact>]
let ``REQ-MC-3.20 a Person with no earnings record receives only the spousal benefit, with no own benefit at any age`` () =
    // Ben with no record claims at 62 (March 2028); Ann claims at 62 (August 2027), so his spousal
    // benefit starts in March 2028, 60 months before his full retirement age: 25/36 % × 36 +
    // 5/12 % × 24 = 35% → 0.65. ⌊1,359.15 × 0.65⌋ = ⌊883.4475⌋ = 883. His own PIA is zero.
    // Before Ann's benefit could carry a spousal one — with Ann claiming at 70 (July 2035), so his
    // spousal start is July 2035 — he receives nothing from his own record in any month from 62.
    result {
        let! annEarly = entitled (claimAt 62 0) annRecord annBorn
        let! annLate = entitled (claimAt 70 0) annRecord annBorn
        let! ben = entitled (claimAt 62 0) noRecord benBorn
        let! spousal = benefit ben annEarly (month 2028 3)
        let! ownOnly = [ month 2028 3; month 2030 6; month 2035 6 ] |> List.map (benefit ben annLate) |> allOk
        Assert.Equal(0.0, float ben.piaAtEligibility)
        Assert.Equal(883.0, float spousal)
        Assert.Equal<float list>([ 0.0; 0.0; 0.0 ], ownOnly |> List.map float)
    }
    |> check

// =============================================================================
// REQ-MC-7.2 — the benefit amount
// =============================================================================

[<Fact>]
let ``REQ-MC-7.2 REQ-MC-3.20 a Person receives no Social Security in the month before the start month and receives it in the start month`` () =
    // Ann claims at 62: start August 2027, 59 months before July 2032. Reduction 5/9 % × 36 +
    // 5/12 % × 23 = 20% + 9.583…% → factor 0.704166…; ⌊2,718.30 × 0.704166…⌋ = ⌊1,914.14⌋ = 1,914.
    result {
        let! july = annAlone (claimAt 62 0) annBorn (month 2027 7)
        let! august = annAlone (claimAt 62 0) annBorn (month 2027 8)
        Assert.Equal<float list>([ 0.0; 1914.0 ], [ float july; float august ])
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 earnings before the indexing year are multiplied by the indexing year's wage index over their own year's, and later years count at face value`` () =
    // Ann's indexing year is 2025. 2000: 30,000 × 72,800.33 ÷ 32,154.82 = 67,921.70 to the cent;
    // 2025 (the indexing year itself): × 1 = 50,000; 2026, after it: 60,000 at face value.
    let record = Map [ 2000, 30000.0<usd>; 2025, 50000.0<usd>; 2026, 60000.0<usd> ]
    result {
        let! indexed = SS.indexedEarnings rules.Value (valueOn flat) annBorn record
        Assert.Equal<(int * string) list>(
            [ 2000, "67921.70"; 2025, "50000.00"; 2026, "60000.00" ],
            indexed |> List.map (fun (y, v) -> y, cents v)
        )
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 REQ-MC-4.2 for an indexing year after 2025 earnings are indexed by the Life's projected wage index, so a Future with higher inflation gives a higher primary insurance amount`` () =
    // Born 15 July 1970: eligibility 2032, indexing year 2030. Record 1991–2025 at each year's AWI,
    // so each year indexes to AWI(2030). AWI(2030) = 72,800.33 × F × 1.0114⁵ to the cent, F the
    // Life's price growth from 1 January 2025 to 1 January 2030 (the year before the as-of date at
    // the as-of rate). The 2032 bend points are 180 and 1,085 × AWI(2030) ÷ 9,779.44, to $1.
    // flat (F = 1): AWI(2030) = 77,045.64; bend points 1,418 and 8,548; AIME ⌊77,045.64 ÷ 12⌋ =
    //   6,420; PIA 0.9 × 1,418 + 0.32 × 5,002 = 1,276.20 + 1,600.64 = 2,876.84 → 2,876.80.
    // steep (as of January 2026 at 3%, then 0.25% a month; F = 1.03 × 1.0025⁴⁸): AWI(2030) =
    //   89,461.39; bend points 1,647 and 9,925; AIME 7,455; PIA 0.9 × 1,647 + 0.32 × 5,808 =
    //   1,482.30 + 1,858.56 = 3,340.86 → 3,340.80.
    let born = LocalDate(1970, 7, 15)
    let record = awiRecord 1.0 [ 1991..2025 ]
    let steep = IndexPath.create (Month.january 2026) 0.03 (Array.create 1200 0.0025)
    result {
        let! low = SS.primaryInsuranceAmount rules.Value (valueOn flat) born record
        let! high = SS.primaryInsuranceAmount rules.Value (valueOn steep) born record
        Assert.Equal(2876.8, float low, 6)
        Assert.Equal(3340.8, float high, 6)
        Assert.True(high > low, $"higher inflation gave {high}, not above {low}")
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 average indexed monthly earnings are the highest 35 indexed years over 420 rounded down to the dollar, missing years counting as zero`` () =
    // 36 years: 1990–2024 each indexing to 72,800.33, and 1989 at 10,000 (indexing to about
    // 36,200): the highest 35 are the 72,800.33s; ⌊35 × 72,800.33 ÷ 420⌋ = ⌊6,066.69⌋ = 6,066.
    // 30 years (1995–2024) and five missing: ⌊30 × 72,800.33 ÷ 420⌋ = ⌊5,200.02⌋ = 5,200.
    let thirtySix = annRecord |> Map.add 1989 10000.0<usd>
    let thirty = awiRecord 1.0 [ 1995..2024 ]
    result {
        let! highest35 = SS.averageIndexedMonthlyEarnings rules.Value (valueOn flat) annBorn thirtySix
        let! withZeros = SS.averageIndexedMonthlyEarnings rules.Value (valueOn flat) annBorn thirty
        Assert.Equal<float list>([ 6066.0; 5200.0 ], [ float highest35; float withZeros ])
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 the primary insurance amount is 90, 32 and 15 percent across the eligibility year's bend points, rounded down to $0.10`` () =
    // Ann's birthdate, record 1990–2024 at twice each year's AWI: each indexes to 145,600.66;
    // AIME ⌊35 × 145,600.66 ÷ 420⌋ = 12,133. Eligibility 2027, bend points 1,340 and 8,077:
    // 0.9 × 1,340 + 0.32 × 6,737 + 0.15 × 4,056 = 1,206 + 2,155.84 + 608.40 = 3,970.24 → 3,970.20.
    // (The 2026 bend points would give 3,883.10.)
    result {
        let! pia = SS.primaryInsuranceAmount rules.Value (valueOn flat) annBorn (awiRecord 2.0 [ 1990..2024 ])
        Assert.Equal(3970.2, float pia, 6)
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 a worker claiming at full retirement age receives the unreduced primary insurance amount`` () =
    // Ann claims at 67: July 2032. ⌊2,718.30⌋ = 2,718 (no cost-of-living change on `flat`).
    result {
        let! ann = entitled (claimAt 67 0) annRecord annBorn
        let! paid = annAlone (claimAt 67 0) annBorn (month 2032 7)
        Assert.Equal(1.0, ann.ownFactor, 12)
        Assert.Equal(2718.0, float paid)
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 a worker claiming 36 months before full retirement age receives the primary insurance amount reduced by 20 percent`` () =
    // Born 2 July 1965, claiming at 64: July 2029, 36 months before July 2032. 5/9 % × 36 = 20%.
    // ⌊2,718.30 × 0.8⌋ = ⌊2,174.64⌋ = 2,174.
    result {
        let! ann = entitled (claimAt 64 0) annRecord annBornOn2nd
        let! paid = annAlone (claimAt 64 0) annBornOn2nd (month 2029 7)
        Assert.Equal(0.8, ann.ownFactor, 12)
        Assert.Equal(2174.0, float paid)
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 each early month beyond 36 reduces the worker's benefit by a further 5/12 of 1 percent`` () =
    // Born 2 July 1965. At 63 (July 2028, 48 months early): 20% + 12 × 5/12 % = 25% →
    // ⌊2,718.30 × 0.75⌋ = ⌊2,038.73⌋ = 2,038. At 62 (July 2027, 60 months): 30% → ⌊1,902.81⌋ = 1,902.
    result {
        let! at63 = entitled (claimAt 63 0) annRecord annBornOn2nd
        let! at62 = entitled (claimAt 62 0) annRecord annBornOn2nd
        let! paid63 = annAlone (claimAt 63 0) annBornOn2nd (month 2028 7)
        let! paid62 = annAlone (claimAt 62 0) annBornOn2nd (month 2027 7)
        Assert.Equal(0.75, at63.ownFactor, 12)
        Assert.Equal(0.70, at62.ownFactor, 12)
        Assert.Equal<float list>([ 2038.0; 1902.0 ], [ float paid63; float paid62 ])
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 each month a worker delays claiming past full retirement age, up to 70, adds 2/3 of 1 percent of the primary insurance amount`` () =
    // Born 2 July 1965 (full retirement age July 2032). 67 and 1 month (August 2032): 1 + 2/3 % →
    // ⌊2,736.42⌋ = 2,736. 68 (July 2033): 1.08 → ⌊2,935.76⌋ = 2,935. 70 (July 2035): 1.24 →
    // ⌊3,370.69⌋ = 3,370. 70 and 6 months (January 2036): still 1.24, no credit past 70.
    let claims = [ claimAt 67 1, month 2032 8; claimAt 68 0, month 2033 7; claimAt 70 0, month 2035 7; claimAt 70 6, month 2036 1 ]
    result {
        let! factors = claims |> List.map (fun (c, _) -> entitled c annRecord annBornOn2nd |> Result.map (fun e -> e.ownFactor)) |> allOk
        let! paid = claims |> List.map (fun (c, m) -> annAlone c annBornOn2nd m) |> allOk
        Assert.Equal<string list>(
            [ "1.006667"; "1.080000"; "1.240000"; "1.240000" ],
            factors |> List.map (fun f -> f.ToString("F6", CultureInfo.InvariantCulture))
        )
        Assert.Equal<float list>([ 2736.0; 2935.0; 3370.0; 3370.0 ], paid |> List.map float)
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 the monthly benefit is rounded down to the dollar after reductions`` () =
    // Born 2 July 1965, claiming at 64: 2,718.30 × 0.8 = 2,174.64 → 2,174 (not 2,175 to the
    // nearest dollar, nor 2,174.40 from a PIA rounded first).
    result {
        let! paid = annAlone (claimAt 64 0) annBornOn2nd (month 2029 8)
        Assert.Equal(2174.0, float paid)
    }
    |> check

// The cost-of-living Person, Cy: born 15 July 1964. Eligibility year 2026, indexing year 2024,
// bend points 2026 (1,286 / 7,749), full retirement age 67 (July 2031). Record 1989–2023 at each
// year's AWI: each indexes to AWI(2024) = 69,846.57; AIME ⌊35 × 69,846.57 ÷ 420⌋ = ⌊5,820.55⌋ =
// 5,820; PIA 0.9 × 1,286 + 0.32 × 4,534 = 1,157.40 + 1,450.88 = 2,608.28 → 2,608.20.
// December 2026's increase is the published 3.6%: 2,608.20 × 1.036 = 2,702.0952 → 2,702.00.
let private cyBorn = LocalDate(1964, 7, 15)
let private cyRecord = awiRecord 1.0 [ 1989..2023 ]

// As of January 2026; the twelve months October 2026 – September 2027 rise by `toSeptember` a
// month, October–December 2027 by 1% a month, every other month 0.
let private colaPath (toSeptember: float) =
    IndexPath.create (Month.january 2026) 0.0 (Array.init 1200 (fun i -> if i >= 9 && i < 21 then toSeptember elif i >= 21 && i < 24 then 0.01 else 0.0))

let private cy (claim: SS.ClaimingAge) (path: Projection.IndexPath) =
    SS.entitlement rules.Value (valueOn path) claim cyRecord cyBorn

[<Fact>]
let ``REQ-MC-7.2 cost-of-living increases apply to the primary insurance amount from December of the eligibility year, before the benefit is claimed`` () =
    // Cy's PIA: November 2026 2,608.20; December 2026 2,702.00 (the 2025 increase, before his
    // eligibility year, never applies). Claiming at 67 (July 2031) on `flat`: ⌊2,702.00⌋ = 2,702,
    // not ⌊2,608.20⌋ = 2,608.
    result {
        let! c = cy (claimAt 67 0) flat
        let! spouse = entitled (claimAt 67 0) noRecord benBorn
        let! november = SS.piaInMonth rules.Value (valueOn flat) c.eligibilityYear c.piaAtEligibility (month 2026 11)
        let! december = SS.piaInMonth rules.Value (valueOn flat) c.eligibilityYear c.piaAtEligibility (month 2026 12)
        let! paid = benefit c spouse (month 2031 7)
        Assert.Equal<string list>([ "2608.20"; "2702.00" ], [ cents november; cents december ])
        Assert.Equal(2702.0, float paid)
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 each cost-of-living increase is the Life's inflation over the twelve months to September rounded to 0.1 percent, paid from the following January`` () =
    // Prices rise 0.3% a month October 2026 – September 2027: 1.003¹² − 1 = 3.6600% → 3.7% (the
    // calendar year 2027, 1.003⁹ × 1.01³ − 1 = 5.85%, would give 5.8%). December 2027's PIA:
    // 2,702.00 × 1.037 = 2,801.974 → 2,801.90. Cy claims at 62 (August 2026, 59 months early,
    // factor 0.704166…): November 2027 ⌊2,702.00 × 0.704166…⌋ = ⌊1,902.66⌋ = 1,902; January 2028
    // ⌊2,801.90 × 0.704166…⌋ = ⌊1,973.00⌋ = 1,973.
    let path = colaPath 0.003
    result {
        let! c = cy (claimAt 62 0) path
        let! spouse = SS.entitlement rules.Value (valueOn path) (claimAt 67 0) noRecord benBorn
        let! cola = valueOn path 2027 "socialSecurity.cola"
        let! november = benefitOn path c spouse (month 2027 11)
        let! january = benefitOn path c spouse (month 2028 1)
        Assert.Equal(0.037, cola, 12)
        Assert.Equal<float list>([ 1902.0; 1973.0 ], [ float november; float january ])
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 a Life whose prices fall over the twelve months to September gives no cost-of-living change`` () =
    // Prices fall 0.2% a month October 2026 – September 2027: the 2027 increase is zero, so
    // December 2027's PIA stays 2,702.00 and January 2028's benefit equals November 2027's, 1,902.
    let path = colaPath -0.002
    result {
        let! c = cy (claimAt 62 0) path
        let! spouse = SS.entitlement rules.Value (valueOn path) (claimAt 67 0) noRecord benBorn
        let! december = SS.piaInMonth rules.Value (valueOn path) c.eligibilityYear c.piaAtEligibility (month 2027 12)
        let! november = benefitOn path c spouse (month 2027 11)
        let! january = benefitOn path c spouse (month 2028 1)
        Assert.Equal("2702.00", cents december)
        Assert.Equal<float list>([ 1902.0; 1902.0 ], [ float november; float january ])
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 a spouse with no record claiming at full retirement age receives half the worker's primary insurance amount`` () =
    // Ann claims at 62 (her own benefit 1,914); Ben, no record, claims at 67 (March 2033):
    // ⌊½ × 2,718.30⌋ = ⌊1,359.15⌋ = 1,359 — half her PIA, not half her reduced benefit (957).
    result {
        let! ann = entitled (claimAt 62 0) annRecord annBorn
        let! ben = entitled (claimAt 67 0) noRecord benBorn
        let! paid = benefit ben ann (month 2033 3)
        Assert.Equal(1359.0, float paid)
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 a spousal benefit begins in the month the worker's own benefit begins when the spouse's claiming month comes first`` () =
    // Ben (no record) claims at 62, March 2028; Ann claims at 67, July 2032. His spousal benefit
    // starts July 2032, 8 months before his full retirement age: 1 − 8 × 25/36 % = 0.94444…;
    // ⌊1,359.15 × 0.94444…⌋ = ⌊1,283.64⌋ = 1,283. June 2032: nothing.
    result {
        let! ann = entitled (claimAt 67 0) annRecord annBorn
        let! ben = entitled (claimAt 62 0) noRecord benBorn
        let! june = benefit ben ann (month 2032 6)
        let! july = benefit ben ann (month 2032 7)
        Assert.Equal<float list>([ 0.0; 1283.0 ], [ float june; float july ])
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 a spousal benefit claimed 36 months before the spouse's full retirement age is reduced by 25 percent`` () =
    // Ben (no record) claims at 64: March 2030, 36 months before March 2033; Ann began in August
    // 2027. 25/36 % × 36 = 25%: ⌊1,359.15 × 0.75⌋ = ⌊1,019.36⌋ = 1,019.
    result {
        let! ann = entitled (claimAt 62 0) annRecord annBorn
        let! ben = entitled (claimAt 64 0) noRecord benBorn
        let! paid = benefit ben ann (month 2030 3)
        Assert.Equal(1019.0, float paid)
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 each early month of a spousal benefit beyond 36 reduces it by a further 5/12 of 1 percent`` () =
    // Ben (no record), Ann began August 2027. At 63 (March 2029, 48 months early): 25% + 12 ×
    // 5/12 % = 30% → ⌊951.41⌋ = 951. At 62 (March 2028, 60 months): 35% → ⌊883.45⌋ = 883.
    result {
        let! ann = entitled (claimAt 62 0) annRecord annBorn
        let! at63 = entitled (claimAt 63 0) noRecord benBorn
        let! at62 = entitled (claimAt 62 0) noRecord benBorn
        let! paid63 = benefit at63 ann (month 2029 3)
        let! paid62 = benefit at62 ann (month 2028 3)
        Assert.Equal<float list>([ 951.0; 883.0 ], [ float paid63; float paid62 ])
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 a spousal benefit claimed after the spouse's full retirement age is half the worker's primary insurance amount with no delayed credit`` () =
    // Ben (no record) claims at 70: March 2036. ⌊1,359.15⌋ = 1,359, not 1,359.15 × 1.24.
    result {
        let! ann = entitled (claimAt 62 0) annRecord annBorn
        let! ben = entitled (claimAt 70 0) noRecord benBorn
        let! paid = benefit ben ann (month 2036 3)
        Assert.Equal(1359.0, float paid)
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 a Person entitled to both who claims own early is paid own reduced at the worker rate plus the excess of half the worker's primary insurance amount over own primary insurance amount, reduced at the spousal rate`` () =
    // Ben (PIA 1,312.30) claims at 62, March 2028: own ⌊1,312.30 × 0.70⌋ = ⌊918.61⌋ = 918. Ann
    // claims at 67, July 2032, so his spousal benefit starts then, 8 months early (0.94444…):
    // excess of half Ann's PIA over his, ⌊(1,359.15 − 1,312.30) × 0.94444…⌋ = ⌊44.25⌋ = 44. He is paid
    // 918 + 44 = 962 (not the reduced spousal benefit ⌊1,359.15 × 0.94444…⌋ = 1,283, F4-6).
    result {
        let! ann = entitled (claimAt 67 0) annRecord annBorn
        let! ben = entitled (claimAt 62 0) benRecord benBorn
        let! june = benefit ben ann (month 2032 6)
        let! july = benefit ben ann (month 2032 7)
        Assert.Equal<float list>([ 918.0; 962.0 ], [ float june; float july ])
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 a Person entitled to both who delays own past full retirement age is paid own with delayed credits plus the unreduced excess of half the worker's primary insurance amount over own primary insurance amount, more than the spousal benefit alone`` () =
    // Ben (PIA 1,312.30) claims at 67 and 1 month, April 2033: own ⌊1,312.30 × (1 + 2/3 %)⌋ =
    // ⌊1,321.05⌋ = 1,321. The excess (Ann began August 2027; no reduction after his full retirement
    // age) ⌊1,359.15 − 1,312.30⌋ = ⌊46.85⌋ = 46. He is paid 1,321 + 46 = 1,367, more than the spousal
    // benefit alone, ⌊1,359.15⌋ = 1,359.
    result {
        let! ann = entitled (claimAt 62 0) annRecord annBorn
        let! ben = entitled (claimAt 67 1) benRecord benBorn
        let! paid = benefit ben ann (month 2033 4)
        Assert.Equal(1367.0, float paid)
        Assert.True(float paid > 1359.0, $"{paid} is not more than the spousal benefit alone, 1,359")
    }
    |> check

[<Fact>]
let ``REQ-MC-7.2 a Person entitled to both whose own primary insurance amount exceeds half the worker's but whose early own benefit is below the reduced spousal benefit receives own`` () =
    // Ben's record 1991–2025 at 0.4 × each year's AWI indexes to 0.4 × 73,630.25 = 29,452.10 a
    // year: AIME ⌊35 × 29,452.10 ÷ 420⌋ = ⌊2,454.34⌋ = 2,454; PIA 0.9 × 1,355 + 0.32 × (2,454 −
    // 1,355) = 1,219.50 + 351.68 = 1,571.18 → 1,571.10, above half Ann's 1,359.15, so no excess.
    // He claims at 62 (March 2028): own ⌊1,571.10 × 0.70⌋ = ⌊1,099.77⌋ = 1,099. Ann claims at 67
    // (July 2032): his spousal ⌊1,359.15 × 0.94444…⌋ = 1,283. The smaller of max(1,099, 1,283) and
    // 1,099 + 0 is 1,099.
    result {
        let! ann = entitled (claimAt 67 0) annRecord annBorn
        let! ben = entitled (claimAt 62 0) (awiRecord 0.4 [ 1991..2025 ]) benBorn
        let! paid = benefit ben ann (month 2032 7)
        Assert.Equal("1571.10", cents ben.piaAtEligibility)
        Assert.Equal(1099.0, float paid)
    }
    |> check

[<Fact>]
let ``REQ-MC-3.20 a claiming age below the rules data's eligibility age fails, naming the claiming age and the eligibility age`` () =
    match SS.firstBenefitMonth rules.Value (claimAt 61 11) annBorn with
    | Error(SocialSecurityClaimingAgeBelowEligibility(years, months, eligibility)) -> Assert.Equal((61, 11, 62), (years, months, eligibility))
    | Error e -> Assert.Fail $"Wrong error. {e}"
    | Ok _ -> Assert.Fail "Expected failure; got success"

// =============================================================================
// REQ-MC-7.3 — payable benefits
// =============================================================================

let private payable (year: int) = SS.payableBenefit rules.Value year 1500.0<usd> |> cents

[<Fact>]
let ``REQ-MC-7.3 a benefit in a year before 2034 is paid at the full scheduled amount`` () =
    Assert.Equal<string list>([ "1500.00"; "1500.00" ], [ payable 2027; payable 2033 ])

[<Fact>]
let ``REQ-MC-7.3 a benefit in 2034 is paid at 83 percent of the scheduled amount`` () =
    // 1,500 × 0.83 = 1,245.
    Assert.Equal("1245.00", payable 2034)

[<Fact>]
let ``REQ-MC-7.3 a benefit in a year between listed years is paid at the linearly interpolated fraction, 82.64 percent in 2037`` () =
    // 2035 83.4%, 2040 81.5%: 83.4 − 2/5 × 1.9 = 82.64%. 1,500 × 0.8264 = 1,239.60.
    Assert.Equal("1239.60", payable 2037)

[<Fact>]
let ``REQ-MC-7.3 a benefit in a year after 2100 is paid at 65 percent of the scheduled amount`` () =
    // 1,500 × 0.65 = 975, frozen after 2100.
    Assert.Equal<string list>([ "975.00"; "975.00" ], [ payable 2101; payable 2150 ])

[<Fact>]
let ``REQ-MC-7.3 a Life records each month's scheduled benefit beside its payable benefit, the scheduled amount undivided by the payable fraction`` () =
    let check = Tests.Isolated.MonteCarlo.WorkingLife.Check()
    let m = Month.create
    // A Retirement Life (Rescale.fs's harness, not rescaled) of a primary Person born 10 March 1960, the Horizon at 80,
    // retiring January 2027 with the Roth IRA's 1,000,000 and nothing charged; every series of the Future zero, so no
    // cost-of-living increase moves the scheduled benefit. Lived to February 2034. Each month the Life records the
    // primary Person's scheduled benefit and the benefit paid: in 2033 the same (payable fraction 1); in January and
    // February 2034 the scheduled benefit is December 2033's, undivided, and the paid one 83% of it.
    let x = Tests.Isolated.MonteCarlo.Funding.setup (LocalDate(1960, 3, 10)) |> Tests.Isolated.MonteCarlo.Rescale.horizon 80 (m 2029 6)
    let c =
        Tests.Isolated.MonteCarlo.Rescale.lifeCase x (Tests.Isolated.MonteCarlo.RetirementMonth.zeroFuture ()) (m 2027 1) (fun fx ->
            Tests.Isolated.MonteCarlo.Funding.put fx Tests.Isolated.MonteCarlo.Funding.acctRothIra AssetClassMapping.Stocks 1000000.0
            Tests.Isolated.MonteCarlo.Funding.putBasis fx Tests.Isolated.MonteCarlo.Funding.acctRothIra 1000000.0)
    let t =
        Tests.Isolated.MonteCarlo.Rescale.traceWith
            (Tests.Isolated.MonteCarlo.Rescale.inputsOf c (Some(m 2034 2)))
            c
            SharedContracts.Unrescaled
    let benefit (month: Month.Month) =
        let r = t.months |> List.find (fun r -> r.month = month)
        float r.outcome.funded.income.primarySocialSecurity.scheduled, float r.outcome.funded.income.primarySocialSecurity.paid
    let december, decemberPaid = benefit (m 2033 12)
    check.True("a benefit is scheduled in December 2033", (december > 0.0))
    check.Near(december, decemberPaid)
    for month in [ m 2034 1; m 2034 2 ] do
        let scheduled, paid = benefit month
        check.Near(december, scheduled)
        check.Near(0.83 * december, paid)

[<Fact>]
let ``REQ-MC-7.3 the FI test counts payable benefits, so a Life that passes on scheduled benefits but not on payable ones fails`` () =
    // Through the FI test with stand-in Lives (slice 11): every Life asked for with scheduled benefits (the
    // scheduled-Social-Security sensitivity) is fine; every Life of the main search (payable benefits) is bankrupt. The
    // curve is unreachable; only the sensitivity passes, from zero. (That a Life pays payable benefits is the Life's.)
    let outcome (r: SharedContracts.LifeRequest) =
        if r.scope.variant = SharedContracts.ScheduledSocialSecurity then Stubs.fine else Stubs.bankrupt
    let result, _ = Stubs.run Stubs.oneCandidate outcome
    let scheduled =
        (Stubs.variant SharedContracts.ScheduledSocialSecurity (Stubs.mainGroup "A" result)).candidateResults
        |> Array.map (fun c -> c.candidateRequirement)
    let requirement available total : Requirement.CandidateRequirement =
        { availableRequirement = available; totalRequirement = total }
    Assert.Equal<Requirement.CandidateRequirement list>(
        [ requirement Requirement.Unreachable Requirement.Unreachable ], result.curve |> Array.toList)
    Assert.Equal<Requirement.CandidateRequirement list>(
        [ requirement (Stubs.reachable 0.0) (Stubs.reachable 0.0) ], scheduled |> Array.toList)

[<Fact>]
let ``REQ-MC-7.2 a Person who claims own before the worker is entitled has own reduced at the worker rate for own start month, and the excess, from the worker's start month, reduced at the spousal rate for that later month`` () =
    // Ben's record 1991–2025 at 0.1 × each year's AWI indexes to 7,363.025 a year: AIME ⌊35 × 7,363.025 ÷ 420⌋ =
    // ⌊613.59⌋ = 613; PIA 0.9 × 613 = 551.70. He claims own at 62 (March 2028, 60 months before his full retirement age,
    // March 2033): own ⌊551.70 × 0.70⌋ = ⌊386.19⌋ = 386 from March 2028. Ann claims at 67 (July 2032): the excess
    // 1,359.15 − 551.70 = 807.45 from July 2032, 8 months before his full retirement age, at the spousal rate
    // (1 − 8 × 25/36 %): ⌊807.45 × 0.94444…⌋ = ⌊762.59⌋ = 762; he is paid 386 + 762 = 1,148. (At the worker rate for
    // July 2032, 1 − 8 × 5/9 %, ⌊771.56⌋ = 771; at the spousal rate for his own start month, 35%, ⌊524.84⌋ = 524.)
    result {
        let! ann = entitled (claimAt 67 0) annRecord annBorn
        let! ben = entitled (claimAt 62 0) (awiRecord 0.1 [ 1991..2025 ]) benBorn
        let! march2028 = benefit ben ann (month 2028 3)
        let! june2032 = benefit ben ann (month 2032 6)
        let! july2032 = benefit ben ann (month 2032 7)
        let check = Stubs.Check()
        check.Equal("his primary insurance amount", "551.70", cents ben.piaAtEligibility)
        check.Near(386.0, float march2028)
        check.Near(386.0, float june2032)
        check.Near(1148.0, float july2032)
    }

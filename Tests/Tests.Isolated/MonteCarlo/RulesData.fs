module Tests.Isolated.MonteCarlo.RulesData

open System
open System.Globalization
open Xunit
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.RulesData
open Ui.InterfaceBridge.BoundaryConverters
open Tests.Helpers.Railroad

module Projection = Business.FinancialServices.MonteCarlo.RulesProjection
module IndexPath = Business.FinancialServices.MonteCarlo.RulesProjection.IndexPath
module Invented = Tests.Isolated.MonteCarlo.RulesProjection

// Version 1's rules-data rows carried into simulated years (REQ-MC-4.2, REQ-MC-4.3):
// each row's rule and rounding, the rows law derives from others, and the rows that
// state their own method. The rows are the embedded rules data; the Lives are invented.
//
// Every expected value is the arithmetic of Specs/Data/MonteCarloRules.md done by hand in exact
// decimal arithmetic (shown beside it), with the rulings of 2026-12-18 on rounding the rules data
// does not state (Medicare premiums to $0.10, other Medicare amounts and surcharges to the cent,
// poverty guidelines to the nearest $10, AWI to the cent). None is obtained from the code under test.

let private rules =
    lazy
        (match MonteCarloDataConverters.embeddedRulesData () with
         | Ok r -> r
         | Error e -> failwith (e.ToMessage()))

// No configured gap, differential or trend: 0.2 points, the rules data's 1.14% and its 4.5%.
let private defaults () =
    Projection.settings rules.Value None None None |> Result.defaultWith (fun e -> failwith ((toAppError e).ToMessage()))

let private value (path: Projection.IndexPath) (year: int) (rowId: string) =
    Projection.valueOf (defaults ()) rules.Value path year rowId

// A value as its round-trip text, so a failure shows every digit and any error by name.
let private show (r: Result<float, MonteCarloError>) =
    match r with
    | Ok v -> v.ToString("R", CultureInfo.InvariantCulture)
    | Error e -> $"Error {e}"

let private valuesOf (path: Projection.IndexPath) (year: int) (rowIds: string list) =
    rowIds |> List.map (fun rowId -> rowId, value path year rowId |> show)

let private expect (expected: (string * float) list) = expected |> List.map (fun (rowId, v) -> rowId, show (Ok v))

let private check (railroad: Result<unit, MonteCarloError>) = railroad |> Result.mapError toAppError |> railroadWrapper

// As of January 2026 at a configured 3%; the Life's prices then rise 0.25% a month. From 2027 to
// year Y the CPI factor is 1.0025^(12 (Y − 2027)); from 2026, 1.0025^(12 (Y − 2026)).
let private quarterPercentAMonth = IndexPath.create (Month.january 2026) 0.03 (Array.create 1200 0.0025)

// Two Lives far apart, for the rows no inflation may move.
let private flat = IndexPath.create (Month.january 2026) 0.0 (Array.create 1200 0.0)
let private steep = IndexPath.create (Month.january 2026) 0.08 (Array.create 1200 0.008)

let private sameUnderBothLives (years: int list) (expected: int -> (string * float) list) =
    [ flat; steep ]
    |> List.iter (fun path ->
        years
        |> List.iter (fun y ->
            let rowIds = expected y |> List.map fst
            Assert.Equal<(int * (string * string) list)>((y, expect (expected y)), (y, valuesOf path y rowIds))))

// =============================================================================
// Each row's rule and rounding (REQ-MC-4.2)
// =============================================================================

[<Fact>]
let ``REQ-MC-4.2 each federal bracket edge, standard and 65+ deduction and gains breakpoint projects from its 2027 value by Chained growth, rounded down to its row's multiple`` () =
    // 2030: factor 1.0025^36 ÷ 1.002^3 = 1.08751326233957...; MFJ and the deductions and gains
    // breakpoints down to $50, single ordinary edges down to $25.
    let expected =
        [ "federal.ordinaryBracket.mfj.10", 0.0
          "federal.ordinaryBracket.mfj.12", 27800.0 // 25,600 × f = 27,840.34
          "federal.ordinaryBracket.mfj.22", 113150.0 // 104,050 × f = 113,155.75
          "federal.ordinaryBracket.mfj.24", 237300.0 // 218,250 × f = 237,349.77
          "federal.ordinaryBracket.mfj.32", 453100.0 // 416,650 × f = 453,112.40
          "federal.ordinaryBracket.mfj.35", 575400.0 // 529,100 × f = 575,403.27
          "federal.ordinaryBracket.mfj.37", 863100.0 // 793,650 × f = 863,104.90
          "federal.ordinaryBracket.single.10", 0.0
          "federal.ordinaryBracket.single.12", 13900.0 // 12,800 × f = 13,920.17
          "federal.ordinaryBracket.single.22", 56575.0 // 52,025 × f = 56,577.88
          "federal.ordinaryBracket.single.24", 118650.0 // 109,125 × f = 118,674.88
          "federal.ordinaryBracket.single.32", 226550.0 // 208,325 × f = 226,556.20
          "federal.ordinaryBracket.single.35", 287700.0 // 264,550 × f = 287,701.63
          "federal.ordinaryBracket.single.37", 719250.0 // 661,375 × f = 719,254.08
          "federal.standardDeduction.mfj", 36100.0 // 33,200 × f = 36,105.44
          "federal.standardDeduction.single", 18050.0 // 16,600 × f = 18,052.72
          "federal.additionalDeduction65.married", 1800.0 // 1,700 × f = 1,848.77
          "federal.additionalDeduction65.unmarried", 2250.0 // 2,100 × f = 2,283.78
          "federal.capitalGainsBracket.mfj.0", 0.0
          "federal.capitalGainsBracket.mfj.15", 111000.0 // 102,100 × f = 111,035.10
          "federal.capitalGainsBracket.mfj.20", 689000.0 // 633,600 × f = 689,048.40
          "federal.capitalGainsBracket.single.0", 0.0
          "federal.capitalGainsBracket.single.15", 55500.0 // 51,050 × f = 55,517.55
          "federal.capitalGainsBracket.single.20", 612450.0 ] // 563,200 × f = 612,487.47
    Assert.Equal<(string * string) list>(expect expected, valuesOf quarterPercentAMonth 2030 (expected |> List.map fst))

[<Fact>]
let ``REQ-MC-4.2 the elective deferral, both catch-ups and the Roth catch-up wage threshold project by CPI growth, rounded down to $500, $500, $500 and $5,000`` () =
    // 2030: CPI factor 1.0025^36 = 1.09405...
    let expected =
        [ "limits.electiveDeferral", 27500.0 // 25,500 × F = 27,898.31
          "limits.catchUp50", 9000.0 // 8,500 × F = 9,299.44
          "limits.catchUp60to63", 12500.0 // 11,750 × F = 12,855.10
          "limits.rothCatchUpWageThreshold", 165000.0 ] // 155,000 × F = 169,577.97
    Assert.Equal<(string * string) list>(expect expected, valuesOf quarterPercentAMonth 2030 (expected |> List.map fst))

[<Fact>]
let ``REQ-MC-4.2 REQ-MC-4.3 the HSA self-only and family limits project by Chained growth over the span ending January 1, not March 31, rounded to the nearest $50`` () =
    // Prices rise 0.25% a month except January–March 2030, which rise 2% a month.
    // Span January 1 2027 – January 1 2030: 1.0025^36 ÷ 1.002^3. Self-only 4,500 → 4,893.81 → 4,900;
    // family 9,000 → 9,787.62 → 9,800. Over the span ending March 31 (1.0025^33 × 1.02^3 ÷ 1.002^3)
    // they would be 5,150 and 10,300.
    let path = IndexPath.create (Month.january 2026) 0.03 (Array.init 1200 (fun i -> if i >= 48 && i < 51 then 0.02 else 0.0025))
    let expected = [ "limits.hsa.selfOnly", 4900.0; "limits.hsa.family", 9800.0 ]
    Assert.Equal<(string * string) list>(expect expected, valuesOf path 2030 (expected |> List.map fst))

[<Fact>]
let ``REQ-MC-4.2 the investment income tax, Social Security taxation and passive-loss thresholds, the capital-loss limit and the HSA catch-up keep their law values in every simulated year whatever the Life's inflation`` () =
    sameUnderBothLives [ 2028..2090 ] (fun _ ->
        [ "federal.niit.threshold.mfj", 250000.0
          "federal.niit.threshold.single", 200000.0
          "socialSecurityTaxation.baseAmount.mfj", 32000.0
          "socialSecurityTaxation.baseAmount.single", 25000.0
          "socialSecurityTaxation.adjustedBaseAmount.mfj", 44000.0
          "socialSecurityTaxation.adjustedBaseAmount.single", 34000.0
          "rental.passiveLoss.allowance", 25000.0
          "rental.passiveLoss.phaseOutStart", 100000.0
          "rental.passiveLoss.phaseOutEnd", 150000.0
          "federal.capitalLoss.ordinaryIncomeLimit", 3000.0
          "federal.capitalLoss.ordinaryIncomeLimit.mfs", 1500.0
          "limits.hsa.catchUp", 1000.0 ])

[<Fact>]
let ``REQ-MC-4.2 the senior deduction is 6,000 per person through 2028 and zero from 2029 whatever the Life's inflation`` () =
    sameUnderBothLives [ 2026..2090 ] (fun y -> [ "federal.seniorDeduction.perPerson", (if y <= 2028 then 6000.0 else 0.0) ])

[<Fact>]
let ``REQ-MC-4.2 the North Carolina rate is its law-scheduled rate in each year through 2033 and 2.99% in every later year, whatever the Life's inflation`` () =
    // 2026 3.99%; 2027–2029 3.49%; 2030–2032 3.24%; 2033 on 2.99% (§7.1).
    let rate y =
        if y = 2026 then 0.0399
        elif y <= 2029 then 0.0349
        elif y <= 2032 then 0.0324
        else 0.0299
    sameUnderBothLives [ 2026..2090 ] (fun y -> [ "state.nc.rate", rate y ])

[<Fact>]
let ``REQ-MC-4.2 the North Carolina standard deduction keeps its law value in every simulated year whatever the Life's inflation`` () =
    sameUnderBothLives [ 2026..2090 ] (fun _ -> [ "state.nc.standardDeduction.mfj", 25500.0; "state.nc.standardDeduction.single", 12750.0 ])

[<Fact>]
let ``REQ-MC-4.2 the ACA applicable-percentage table for every year after 2027 is the 2027 table whatever the Life's inflation`` () =
    // §9.2, 2027 column; bounds as ratios to the poverty line, percentages as fractions.
    let table2027: ApplicableBand list =
        [ { fromRatioToPoverty = None; toRatioToPoverty = 1.33; initial = 0.0215; final = 0.0215 }
          { fromRatioToPoverty = Some 1.33; toRatioToPoverty = 1.50; initial = 0.0323; final = 0.0430 }
          { fromRatioToPoverty = Some 1.50; toRatioToPoverty = 2.00; initial = 0.0430; final = 0.0678 }
          { fromRatioToPoverty = Some 2.00; toRatioToPoverty = 2.50; initial = 0.0678; final = 0.0866 }
          { fromRatioToPoverty = Some 2.50; toRatioToPoverty = 3.00; initial = 0.0866; final = 0.1022 }
          { fromRatioToPoverty = Some 3.00; toRatioToPoverty = 4.00; initial = 0.1022; final = 0.1022 } ]
    [ 2028..2090 ]
    |> List.iter (fun y ->
        Assert.Equal<int * string>((y, $"%A{(Ok table2027: Result<ApplicableBand list, MonteCarloError>)}"), (y, $"%A{Projection.applicablePercentageBands rules.Value y}")))

[<Fact>]
let ``REQ-MC-4.2 each household size's poverty guideline projects from its own 2026 value by CPI growth, rounded to the nearest $10`` () =
    // 2030 from 2026: F = 1.0025^48 = 1.12733...
    let expected =
        [ "aca.povertyGuideline.size1", 17990.0 // 15,960 × F = 17,992.16
          "aca.povertyGuideline.size2", 24400.0 // 21,640 × F = 24,395.38
          "aca.povertyGuideline.size3", 30800.0 // 27,320 × F = 30,798.60
          "aca.povertyGuideline.size4", 37200.0 // 33,000 × F = 37,201.82
          "aca.povertyGuideline.size5", 43610.0 // 38,680 × F = 43,605.05
          "aca.povertyGuideline.size6", 50010.0 // 44,360 × F = 50,008.27
          "aca.povertyGuideline.size7", 56410.0 // 50,040 × F = 56,411.49
          "aca.povertyGuideline.size8", 62810.0 // 55,720 × F = 62,814.72
          "aca.povertyGuideline.additionalPerson", 6400.0 ] // 5,680 × F = 6,403.22
    Assert.Equal<(string * string) list>(expect expected, valuesOf quarterPercentAMonth 2030 (expected |> List.map fst))

[<Fact>]
let ``REQ-MC-4.2 each Medicare premium, deductible and the Part D cap projects from its 2027 value by F × (1 + medical trend)^t, premiums rounded to $0.10 and the rest to the cent`` () =
    // 2029: F = 1.0025^24, trend 4.5% (the rules data's default), t = 2: factor 1.15947...
    let expected =
        [ "medicare.partB.premium", 242.80 // 209.40 × f = 242.792
          "medicare.partD.basePremium", 47.90 // 41.33 × f = 47.9207 (to the cent it would be 47.92)
          "medicare.partB.deductible", 338.56 // 292 × f = 338.5638
          "medicare.partA.inpatientDeductible", 2059.21 // 1,776 × f = 2,059.2103
          "medicare.partD.deductible", 811.63 // 700 × f = 811.6257
          "medicare.partD.outOfPocketCap", 2782.72 ] // 2,400 × f = 2,782.7166
    Assert.Equal<(string * string) list>(expect expected, valuesOf quarterPercentAMonth 2029 (expected |> List.map fst))

[<Fact>]
let ``REQ-MC-4.2 the payable-benefit fraction is 100% through 2033, 83% in 2034, linear between listed years and 65% after 2100, whatever the Life's inflation`` () =
    // §8.6: 2035 83.4, 2040 81.5 → 2037 = 83.4 − 1.9 × 2/5 = 82.64; 2080 66.3, 2100 65.0 →
    // 2090 = 66.3 − 1.3 × 10/20 = 65.65.
    let expected =
        [ 2026, 1.0; 2033, 1.0; 2034, 0.83; 2035, 0.834; 2037, 0.8264; 2040, 0.815; 2090, 0.6565; 2100, 0.65; 2101, 0.65; 2150, 0.65 ]
    let actual = expected |> List.map (fun (y, _) -> y, Math.Round(Projection.payableFraction rules.Value y, 10))
    Assert.Equal<(int * float) list>(expected, actual)

[<Fact>]
let ``REQ-MC-4.2 the average wage index for a year after 2025 is the 2025 value grown by the Life's wage index, to the cent`` () =
    // From 72,800.33 (2025). 2025 lies before the as-of date: 1.03 × 1.0114. Then 1.0025^12 × 1.0114 a year.
    let expected =
        [ 2026, 75839.16 // 72,800.33 × 1.03 × 1.0114 = 75,839.1614
          2027, 79036.75 // × 1.0025^12 × 1.0114 → 79,036.7551
          2028, 82369.15 // 82,369.1576
          2030, 89461.39 ] // 89,461.3958
    let actual = expected |> List.map (fun (y, _) -> y, value quarterPercentAMonth y "socialSecurity.awi" |> show)
    Assert.Equal<(int * string) list>(expected |> List.map (fun (y, v) -> y, show (Ok v)), actual)

// =============================================================================
// Own value, derived rows and rows with their own method (REQ-MC-4.3)
// =============================================================================

[<Fact>]
let ``REQ-MC-4.3 a projected MFJ bracket edge is its own 2027 value grown and rounded down to $50, not twice the projected single edge`` () =
    // The 37% edge (MFJ 793,650; single 661,375). 2030 factor 1.0025^36 ÷ 1.002^3:
    // own: 863,104.90 → 863,100; twice the projected single would be 2 × 719,250 = 1,438,500.
    // (The lower edges' MFJ values are exactly twice the single and round alike, so only this
    // edge can tell the two apart.)
    result {
        let! v = value quarterPercentAMonth 2030 "federal.ordinaryBracket.mfj.37"
        Assert.Equal(863100.0, v)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.3 the 2026 and 2027 bend points and wage base are the published values, not the formula's`` () =
    // The published 2026–2027 figures equal what the formula gives on the published AWI, so the
    // real rows cannot show which was used; an invented row whose published value the formula
    // would not give does. AWI(2023) 10,000, AWI(2025) 12,000: the formula gives 180 × 1.2 = 216 for
    // 2027 bend point and max(prior 100,000, 60,600 × 1.2 → 72,720 → 72,600) = 100,000 for the 2027 wage base.
    let real =
        [ 2026, "socialSecurity.bendPoint.first", 1286.0
          2026, "socialSecurity.bendPoint.second", 7749.0
          2027, "socialSecurity.bendPoint.first", 1340.0
          2027, "socialSecurity.bendPoint.second", 8077.0
          2026, "socialSecurity.wageBase", 184500.0
          2027, "socialSecurity.wageBase", 192300.0 ]
    Assert.Equal<(int * string * string) list>(
        real |> List.map (fun (y, r, v) -> y, r, show (Ok v)),
        real |> List.map (fun (y, r, _) -> y, r, value quarterPercentAMonth y r |> show)
    )
    result {
        let! awi = Invented.row "invented.awi" [ 2023, 10000.0; 2024, 11000.0; 2025, 12000.0 ] Wage (Some { mode = Nearest; step = 0.01 })
        let! bend = Invented.row "invented.bend" [ 2027, 999.0 ] (BendPointsFromAwi(180.0, "invented.awi", 2023)) (Some { mode = NearestHalfUp; step = 1.0 })
        let! wageBase = Invented.row "invented.wageBase" [ 2026, 100000.0; 2027, 100500.0 ] (WageBaseFromAwi(60600.0, "invented.awi", 2023)) (Some { mode = NearestHalfUp; step = 300.0 })
        let! invented = Invented.inventedRules [ awi; bend; wageBase ]
        let! b = bend |> Projection.valueFor (defaults ()) invented quarterPercentAMonth 2027
        let! w = wageBase |> Projection.valueFor (defaults ()) invented quarterPercentAMonth 2027
        Assert.Equal(999.0, b)
        Assert.Equal(100500.0, w)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.3 the first and second bend points for an eligibility year after 2027 are 180 and 1,085, each × projected AWI two years before ÷ 9,779.44, to the nearest dollar with $0.50 rounding up`` () =
    // Eligibility year 2030: projected AWI(2028) = 82,369.15 (see the AWI test).
    // 180 × 82,369.15 ÷ 9,779.44 = 1,516.083 → 1,516; 1,085 × 82,369.15 ÷ 9,779.44 = 9,138.614 → 9,139.
    let expected = [ "socialSecurity.bendPoint.first", 1516.0; "socialSecurity.bendPoint.second", 9139.0 ]
    Assert.Equal<(string * string) list>(expect expected, valuesOf quarterPercentAMonth 2030 (expected |> List.map fst))

[<Fact>]
let ``REQ-MC-4.3 the wage base for a year after 2027 is 60,600 × projected AWI two years before ÷ AWI(1992), to the nearest $300 with $150 rounding up`` () =
    // AWI(1992) = 22,935.42. 2028: 60,600 × 75,839.16 ÷ 22,935.42 = 200,382.34 → 200,400;
    // 2029: × 79,036.75 → 208,831.02 → 208,800; 2030: × 82,369.15 → 217,635.89 → 217,500.
    let expected = [ 2028, 200400.0; 2029, 208800.0; 2030, 217500.0 ]
    let actual = expected |> List.map (fun (y, _) -> y, value quarterPercentAMonth y "socialSecurity.wageBase" |> show)
    Assert.Equal<(int * string) list>(expected |> List.map (fun (y, v) -> y, show (Ok v)), actual)

[<Fact>]
let ``REQ-MC-4.3 the wage base stays at the prior year's base when the formula gives less`` () =
    // As of January 2025, prices fall 1% a month. AWI(2026) = 72,800.33 × 0.99^12 × 1.0114 = 65,264.74;
    // the formula for 2028 gives 60,600 × 65,264.74 ÷ 22,935.42 = 172,442.59, less than 2027's 192,300.
    // AWI(2027) = 58,509.17 gives 154,593.01 for 2029, less again.
    let falling = IndexPath.create (Month.january 2025) 0.03 (Array.create 240 -0.01)
    let expected = [ 2028, 192300.0; 2029, 192300.0 ]
    let actual = expected |> List.map (fun (y, _) -> y, value falling y "socialSecurity.wageBase" |> show)
    Assert.Equal<(int * string) list>(expected |> List.map (fun (y, v) -> y, show (Ok v)), actual)

[<Fact>]
let ``REQ-MC-4.3 each projected single IRMAA threshold below the top is its 2027 value by CPI growth to the nearest $1,000`` () =
    // 2030: F = 1.0025^36 = 1.094051...
    let expected =
        [ "medicare.irmaa.threshold.single.1", 123000.0 // 112,000 × F = 122,533.76
          "medicare.irmaa.threshold.single.2", 154000.0 // 141,000 × F = 154,261.25
          "medicare.irmaa.threshold.single.3", 194000.0 // 177,000 × F = 193,647.10
          "medicare.irmaa.threshold.single.4", 232000.0 ] // 212,000 × F = 231,938.90
    Assert.Equal<(string * string) list>(expect expected, valuesOf quarterPercentAMonth 2030 (expected |> List.map fst))

[<Fact>]
let ``REQ-MC-4.3 each MFJ IRMAA threshold below the top is exactly twice the projected single threshold`` () =
    // Twice the 2030 single thresholds above: 2 × 123,000, 154,000, 194,000, 232,000. (The MFJ
    // values grown on their own and rounded would be 245,000, 309,000, 387,000, 464,000.)
    let expected =
        [ "medicare.irmaa.threshold.mfj.1", 246000.0
          "medicare.irmaa.threshold.mfj.2", 308000.0
          "medicare.irmaa.threshold.mfj.3", 388000.0
          "medicare.irmaa.threshold.mfj.4", 464000.0 ]
    Assert.Equal<(string * string) list>(expect expected, valuesOf quarterPercentAMonth 2030 (expected |> List.map fst))

[<Fact>]
let ``REQ-MC-4.3 the 2027 MFJ IRMAA thresholds are the published values, not twice the single`` () =
    // The published 2027 MFJ thresholds are exactly twice the single ones, so the real rows cannot
    // show which was used; an invented MFJ row published at 150,000 against a single 100,000 does.
    let real =
        [ "medicare.irmaa.threshold.mfj.1", 224000.0
          "medicare.irmaa.threshold.mfj.2", 282000.0
          "medicare.irmaa.threshold.mfj.3", 354000.0
          "medicare.irmaa.threshold.mfj.4", 424000.0 ]
    Assert.Equal<(string * string) list>(expect real, valuesOf quarterPercentAMonth 2027 (real |> List.map fst))
    result {
        let! single = Invented.row "invented.single" [ 2027, 100000.0 ] Cpi (Some { mode = Nearest; step = 1000.0 })
        let! mfj = Invented.row "invented.mfj" [ 2027, 150000.0 ] (IrmaaMfjFromSingle "invented.single") None
        let! invented = Invented.inventedRules [ single; mfj ]
        let! v = mfj |> Projection.valueFor (defaults ()) invented quarterPercentAMonth 2027
        Assert.Equal(150000.0, v)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.3 the single top IRMAA threshold is 500,000 through 2027 and from 2028 is its 2027 value by CPI growth to the nearest $1,000`` () =
    // 2028: 500,000 × 1.0025^12 = 515,207.98 → 515,000; 2030: × 1.0025^36 = 547,025.70 → 547,000.
    let expected = [ 2026, 500000.0; 2027, 500000.0; 2028, 515000.0; 2030, 547000.0 ]
    let actual = expected |> List.map (fun (y, _) -> y, value quarterPercentAMonth y "medicare.irmaa.threshold.single.5" |> show)
    Assert.Equal<(int * string) list>(expected |> List.map (fun (y, v) -> y, show (Ok v)), actual)

[<Fact>]
let ``REQ-MC-4.3 the MFJ top IRMAA threshold is 750,000 through 2027 and from 2028 is 750,000 grown by CPI from 2027 to the nearest $1,000, not twice the single top`` () =
    // 2028: 750,000 × 1.0025^12 = 772,811.97 → 773,000 (twice the single top: 1,030,000);
    // 2030: × 1.0025^36 = 820,538.55 → 821,000 (twice the single top: 1,094,000).
    let expected = [ 2026, 750000.0; 2027, 750000.0; 2028, 773000.0; 2030, 821000.0 ]
    let actual = expected |> List.map (fun (y, _) -> y, value quarterPercentAMonth y "medicare.irmaa.threshold.mfj.5" |> show)
    Assert.Equal<(int * string) list>(expected |> List.map (fun (y, v) -> y, show (Ok v)), actual)

[<Fact>]
let ``REQ-MC-4.3 each Part B IRMAA surcharge after 2027 is 0.4, 1.0, 1.6, 2.2 and 2.4 × that year's projected Part B premium`` () =
    // 2029 Part B premium 242.80 (see the Medicare test).
    let expected =
        [ "medicare.irmaa.partB.surcharge.1", 97.12
          "medicare.irmaa.partB.surcharge.2", 242.80
          "medicare.irmaa.partB.surcharge.3", 388.48
          "medicare.irmaa.partB.surcharge.4", 534.16
          "medicare.irmaa.partB.surcharge.5", 582.72 ]
    Assert.Equal<(string * string) list>(expect expected, valuesOf quarterPercentAMonth 2029 (expected |> List.map fst))

[<Fact>]
let ``REQ-MC-4.3 each Part D IRMAA surcharge after 2027 is 9.5, 24.5, 39.5, 54.5 and 59.5 ÷ 25.5 × that year's projected Part D base premium`` () =
    // 2029 Part D base premium 47.90 (see the Medicare test); surcharges to the cent.
    let expected =
        [ "medicare.irmaa.partD.surcharge.1", 17.85 // 9.5/25.5 × 47.90 = 17.8451
          "medicare.irmaa.partD.surcharge.2", 46.02 // 46.0216
          "medicare.irmaa.partD.surcharge.3", 74.20 // 74.1980
          "medicare.irmaa.partD.surcharge.4", 102.37 // 102.3745
          "medicare.irmaa.partD.surcharge.5", 111.77 ] // 111.7667
    Assert.Equal<(string * string) list>(expect expected, valuesOf quarterPercentAMonth 2029 (expected |> List.map fst))

[<Fact>]
let ``REQ-MC-4.3 the 2027 IRMAA surcharges are the published amounts, not the multiples of the premium`` () =
    // §10.2: the multiples give 83.76 / 209.40 / 335.04 / 460.68 / 502.56 and 15.40 / 39.71 / 64.02 / 88.33 / 96.44.
    let expected =
        [ "medicare.irmaa.partB.surcharge.1", 83.70
          "medicare.irmaa.partB.surcharge.2", 209.40
          "medicare.irmaa.partB.surcharge.3", 335.00
          "medicare.irmaa.partB.surcharge.4", 460.60
          "medicare.irmaa.partB.surcharge.5", 502.40
          "medicare.irmaa.partD.surcharge.1", 15.40
          "medicare.irmaa.partD.surcharge.2", 39.70
          "medicare.irmaa.partD.surcharge.3", 64.00
          "medicare.irmaa.partD.surcharge.4", 88.30
          "medicare.irmaa.partD.surcharge.5", 96.40 ]
    Assert.Equal<(string * string) list>(expect expected, valuesOf quarterPercentAMonth 2027 (expected |> List.map fst))

// As of January 2026. Prices rise 0.2% a month, except October–December 2027 (0.5%), January–
// September 2028 (0.3%) and October–December 2028 (1%).
let private colaPath =
    IndexPath.create
        (Month.january 2026)
        0.03
        (Array.init 120 (fun i ->
            if i >= 21 && i <= 23 then 0.005
            elif i >= 24 && i <= 32 then 0.003
            elif i >= 33 && i <= 35 then 0.01
            else 0.002))

[<Fact>]
let ``REQ-MC-4.3 the cost-of-living adjustment is the Life's inflation over the twelve months to September, rounded to 0.1%`` () =
    // COLA effective December 2028: October 2027 – September 2028 = 1.005^3 × 1.003^9 − 1 = 4.2813% → 4.3%.
    // (Calendar 2028 would give 5.8%.)
    result {
        let! v = value colaPath 2028 "socialSecurity.cola"
        Assert.Equal(0.043, v)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.3 the cost-of-living adjustment is zero when the Life's prices fell over the twelve months to September`` () =
    // Prices fall 0.3% a month: 0.997^12 − 1 = −3.54%, so zero.
    let falling = IndexPath.create (Month.january 2026) 0.03 (Array.create 120 -0.003)
    result {
        let! v = value falling 2028 "socialSecurity.cola"
        Assert.Equal(0.0, v)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.3 the months of the cost-of-living adjustment's twelve months to September that fall before the as-of date grow at the configured as-of inflation rate`` () =
    // As of April 2028 at a configured 6%; the Life's prices rise 0.1% a month. COLA effective
    // December 2028: October 2027 – March 2028 at 1.06^(6/12), April – September 2028 at 1.001^6:
    // 1.06^0.5 × 1.001^6 − 1 = 3.5756% → 3.6%. (The Life's rate throughout would give 1.2%; the
    // as-of rate throughout, 6.0%.)
    let path = IndexPath.create (Month.create 2028 4) 0.06 (Array.create 60 0.001)
    result {
        let! v = value path 2028 "socialSecurity.cola"
        Assert.Equal(0.036, v)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.3 a row stating its own period is grown over that period, not the span ending January 1 of Y`` () =
    // The COLA row's last set year is 2026. For 2028 its own period, October 2027 – September 2028,
    // gives 4.3% (as above). The span ending January 1 2028 (January 2026 – January 2028:
    // 1.002^21 × 1.005^3 − 1 = 5.857%) would give 5.9%.
    result {
        let! v = value colaPath 2028 "socialSecurity.cola"
        Assert.Equal(0.043, v)
    }
    |> check

[<Fact>]
let ``REQ-MC-4.3 a row the rules data marks with no derivation is projected from its own last value even where another row's projection would give it`` () =
    // Two invented CPI rows, nearest $1,000: A 112,000 and B 224,000 (twice A), B marked with no
    // derivation. Prices rise 3.25% in January 2027: A → 115,640 → 116,000; B → 231,280 → 231,000,
    // where twice A would give 232,000.
    let path = IndexPath.create (Month.january 2027) 0.0 (Array.init 24 (fun i -> if i = 0 then 0.0325 else 0.0))
    result {
        let! a = Invented.row "invented.a" [ 2027, 112000.0 ] Cpi (Some { mode = Nearest; step = 1000.0 })
        let! b = Invented.row "invented.b" [ 2027, 224000.0 ] Cpi (Some { mode = Nearest; step = 1000.0 })
        let! invented = Invented.inventedRules [ a; b ]
        let! va = a |> Projection.valueFor (defaults ()) invented path 2028
        let! vb = b |> Projection.valueFor (defaults ()) invented path 2028
        Assert.Equal(116000.0, va)
        Assert.Equal(231000.0, vb)
    }
    |> check

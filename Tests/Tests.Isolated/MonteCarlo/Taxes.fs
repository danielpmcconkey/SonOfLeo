module Tests.Isolated.MonteCarlo.Taxes

open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.TaxYear
open Ui.InterfaceBridge.BoundaryConverters

module Projection = Business.FinancialServices.MonteCarlo.RulesProjection
module IndexPath = Business.FinancialServices.MonteCarlo.RulesProjection.IndexPath

// The year's federal and state income tax, filing jointly, computed on an invented year's income
// with the embedded rules data's values for a year law has set (2026 or 2027), or for a projected
// year where the name is about projection.
//
// Every expected figure is worked by hand from Specs/Data/MonteCarloRules.md (the arithmetic is in
// the comment beside it); none is obtained from the code under test. The figures used:
//   MFJ ordinary brackets 2026: 10% from 0, 12% from 24,800, 22% from 100,800, 24% from 211,400,
//     32% from 403,550, 35% from 512,450, 37% from 768,700 (§1.1).
//   MFJ ordinary brackets 2027: 12% from 25,600, 22% from 104,050, 24% from 218,250 (§1.1).
//   Single ordinary brackets 2026: 12% from 12,400, 22% from 50,400, 24% from 105,700 (§1.1).
//   Standard deduction MFJ 2026 32,200, 2027 33,200; single 2026 16,100; additional 65+ per
//     married person 2026 1,650; senior deduction 6,000 per person 65+, less 6% of MAGI over
//     150,000, zero from 2029 (§1.2).
//   Gains breakpoints MFJ 2026: 15% from 98,900, 20% from 613,700 (§1.3).
//   NIIT 3.8% of the lesser of NII and MAGI over 250,000; capital loss limit 3,000 (§1.4).
//   Social Security: base 32,000, adjusted base 44,000 (§1.5).
//   Additional taxes: 10% before 59½, rule of 55, five-year conversion clock, HSA 20% before 65 (§2).
//   North Carolina: 3.99% in 2026, 3.49% in 2027, standard deduction 25,500 MFJ, Social Security
//     deducted in full, starting point federal AGI (§7.1).
// Recurring sub-results: the 2026 MFJ tax on 27,800 of ordinary taxable income (60,000 less the
// 32,200 deduction) is 10% × 24,800 + 12% × 3,000 = 2,480 + 360 = 2,840.

let private rules =
    lazy
        (match MonteCarloDataConverters.embeddedRulesData () with
         | Ok r -> r
         | Error e -> failwith (e.ToMessage()))

// No configured gap, differential or trend: the 0.2-point gap and the rules data's own values.
let private settings () =
    Projection.settings rules.Value None None None
    |> Result.defaultWith (fun e -> failwith ((toAppError e).ToMessage()))

/// The Life's consumer prices flat from January 2026 (as-of rate 0). A Chained value then moves
/// from its last law-set year by 1 ÷ 1.002^t only.
let flatPrices = IndexPath.create (Month.january 2026) 0.0 (Array.create 1200 0.0)

/// Prices rising 1% a month from January 2026 (as-of rate 12%).
let steepPrices = IndexPath.create (Month.january 2026) 0.12 (Array.create 1200 0.01)

/// The tax rules for the year, filing jointly, North Carolina, on the given price path.
let yearRulesOn (path: Projection.IndexPath) (year: int) : TaxYearRules =
    TaxForYear.yearRules (settings ()) path "NC" year rules.Value
    |> Result.defaultWith (fun e -> failwith ((toAppError e).ToMessage()))

let yearRules (year: int) : TaxYearRules = yearRulesOn flatPrices year

let computeCarrying (year: int) (carried: CarriedTaxState) (income: TaxYearIncome) : TaxYearResult =
    TaxForYear.compute (yearRules year) carried income

let compute (year: int) (income: TaxYearIncome) : TaxYearResult = computeCarrying year nothingCarried income

let eq (expected: float) (actual: float<usd>) = Assert.Equal(expected, float actual, 6)
let eqBool (expected: bool) (actual: bool) = Assert.Equal(expected, actual)
let eqText (expected: string) (actual: string) = Assert.Equal(expected, actual)

let private notYetReachable = "placeholder: not yet written (see names/s4-step9-concerns.md)"

// =============================================================================
// The year's brackets and deduction, filing jointly
// =============================================================================

[<Fact>]
let ``REQ-MC-7.7 a year's federal tax applies that year's married-filing-jointly brackets and standard deduction, so one taxable income in 2026 and 2027 is taxed by each year's own figures`` () =
    let income = { noIncome with taxDeferredDistributions = 150000.0<usd> }
    let in2026 = compute 2026 income
    let in2027 = compute 2027 income
    // 2026: 150,000 − 32,200 = 117,800 taxable.
    eq 117800.0 in2026.taxableIncome
    // 2,480 + 12% × (100,800 − 24,800) = 9,120 + 22% × (117,800 − 100,800) = 3,740 → 15,340.
    eq 15340.0 in2026.federalIncomeTax
    // 2027: 150,000 − 33,200 = 116,800 taxable.
    eq 116800.0 in2027.taxableIncome
    // 10% × 25,600 = 2,560 + 12% × (104,050 − 25,600) = 9,414 + 22% × (116,800 − 104,050) = 2,805 → 14,779.
    eq 14779.0 in2027.federalIncomeTax

[<Fact>]
let ``REQ-MC-7.7 federal tax on an income where the joint and single schedules differ equals the joint schedule's figure`` () =
    // 150,000 of ordinary income in 2026.
    // Joint: 150,000 − 32,200 = 117,800 → 2,480 + 9,120 + 22% × 17,000 = 3,740 → 15,340.
    // Single (not wanted): 150,000 − 16,100 = 133,900 → 10% × 12,400 = 1,240 + 12% × 38,000 = 4,560
    //   + 22% × 55,300 = 12,166 + 24% × 28,200 = 6,768 → 24,734.
    let result = compute 2026 { noIncome with taxDeferredDistributions = 150000.0<usd> }
    eq 15340.0 result.federalIncomeTax

[<Fact(Skip = "carried to slice 8: the year's income is summed from its months where December settles the year's tax")>]
let ``REQ-MC-7.7 the income of every month in a calendar year is taxed together on the year's total, not month by month`` () =
    Assert.Fail notYetReachable

// =============================================================================
// Ordinary income, each item stacked on the rest
// =============================================================================
// Each of these stacks 80,000 on 60,000 of other ordinary income in 2026. Without it: 27,800 taxable,
// tax 2,840. With it: 140,000 − 32,200 = 107,800 taxable → 2,480 + 9,120 + 22% × 7,000 = 1,540 →
// 13,140. The rise, 10,300, is the bracket tax on 27,800..107,800: 12% × 73,000 = 8,760 + 22% × 7,000
// = 1,540. (Alone, 80,000 would bear 2,480 + 12% × 23,000 = 5,240.)

[<Fact>]
let ``REQ-MC-7.7 a tax-deferred withdrawal adds its amount to ordinary income, so federal tax rises by the bracket tax on that amount stacked on the other ordinary income`` () =
    let without = compute 2026 { noIncome with interest = 60000.0<usd> }
    let withIt = compute 2026 { noIncome with interest = 60000.0<usd>; taxDeferredDistributions = 80000.0<usd> }
    eq 80000.0 (withIt.adjustedGrossIncome - without.adjustedGrossIncome)
    eq 2840.0 without.federalIncomeTax
    eq 10300.0 (withIt.federalIncomeTax - without.federalIncomeTax)

[<Fact>]
let ``REQ-MC-7.7 a Roth conversion adds its amount to ordinary income, so federal tax rises by the bracket tax on that amount stacked on the other ordinary income`` () =
    let without = compute 2026 { noIncome with interest = 60000.0<usd> }
    let withIt = compute 2026 { noIncome with interest = 60000.0<usd>; rothConversions = 80000.0<usd> }
    eq 80000.0 (withIt.adjustedGrossIncome - without.adjustedGrossIncome)
    eq 2840.0 without.federalIncomeTax
    eq 10300.0 (withIt.federalIncomeTax - without.federalIncomeTax)

[<Fact>]
let ``REQ-MC-7.7 interest adds its amount to ordinary income, so federal tax rises by the bracket tax on that amount stacked on the other ordinary income`` () =
    let without = compute 2026 { noIncome with taxDeferredDistributions = 60000.0<usd> }
    let withIt = compute 2026 { noIncome with taxDeferredDistributions = 60000.0<usd>; interest = 80000.0<usd> }
    eq 80000.0 (withIt.adjustedGrossIncome - without.adjustedGrossIncome)
    eq 2840.0 without.federalIncomeTax
    eq 10300.0 (withIt.federalIncomeTax - without.federalIncomeTax)

[<Fact>]
let ``REQ-MC-7.7 a short-term gain adds its amount to ordinary income, so federal tax rises by the bracket tax on that amount stacked on the other ordinary income, not by the long-term rates`` () =
    // At the long-term rates the rise would be 0% × (98,900 − 27,800) + 15% × (107,800 − 98,900) = 1,335.
    let without = compute 2026 { noIncome with interest = 60000.0<usd> }
    let withIt = compute 2026 { noIncome with interest = 60000.0<usd>; shortTermGains = 80000.0<usd> }
    eq 80000.0 (withIt.adjustedGrossIncome - without.adjustedGrossIncome)
    eq 2840.0 without.federalIncomeTax
    eq 10300.0 (withIt.federalIncomeTax - without.federalIncomeTax)

[<Fact>]
let ``REQ-MC-7.7 a positive rental net result adds its amount to ordinary income, so federal tax rises by the bracket tax on that amount stacked on the other ordinary income`` () =
    // Net result 100,000 rent − 10,000 tagged expenses − 5,000 loan interest − 5,000 depreciation = 80,000.
    let without = compute 2026 { noIncome with interest = 60000.0<usd> }
    let withIt =
        compute
            2026
            { noIncome with
                interest = 60000.0<usd>
                rent = 100000.0<usd>
                rentalExpenses = 10000.0<usd>
                rentalLoanInterest = 5000.0<usd>
                rentalDepreciation = 5000.0<usd> }
    eq 80000.0 (withIt.adjustedGrossIncome - without.adjustedGrossIncome)
    eq 2840.0 without.federalIncomeTax
    eq 10300.0 (withIt.federalIncomeTax - without.federalIncomeTax)

[<Fact>]
let ``REQ-MC-7.7 the deductible part of a rental loss reduces ordinary income by that part`` () =
    // 120,000 of interest; a rental loss of 20,000. Allowance at 120,000: 25,000 − 50% × 20,000 =
    // 15,000, so 15,000 is deducted: AGI 120,000 − 15,000 = 105,000; taxable 105,000 − 32,200 = 72,800;
    // tax 2,480 + 12% × 48,000 = 5,760 → 8,240.
    let result = compute 2026 { noIncome with interest = 120000.0<usd>; rentalExpenses = 20000.0<usd> }
    eq 105000.0 result.adjustedGrossIncome
    eq 8240.0 result.federalIncomeTax

// =============================================================================
// Taxable Social Security (2026, MFJ). Provisional income = other income + half the benefits.
// =============================================================================

[<Fact>]
let ``REQ-MC-7.7 with provisional income at or below 32,000 no Social Security is taxable`` () =
    // Benefits 40,000, interest 12,000: provisional 12,000 + 20,000 = 32,000, at the base amount.
    let atBase = compute 2026 { noIncome with interest = 12000.0<usd>; socialSecurityBenefits = 40000.0<usd> }
    eq 0.0 atBase.taxableSocialSecurity
    eq 12000.0 atBase.adjustedGrossIncome
    // Interest 2,000: provisional 22,000.
    let below = compute 2026 { noIncome with interest = 2000.0<usd>; socialSecurityBenefits = 40000.0<usd> }
    eq 0.0 below.taxableSocialSecurity

[<Fact>]
let ``REQ-MC-7.7 with provisional income between 32,000 and 44,000 taxable Social Security is the lesser of half the benefits and half the excess over 32,000`` () =
    // Benefits 40,000, interest 18,000: provisional 38,000; ½ × 6,000 = 3,000 < ½ × 40,000 = 20,000.
    let halfExcess = compute 2026 { noIncome with interest = 18000.0<usd>; socialSecurityBenefits = 40000.0<usd> }
    eq 3000.0 halfExcess.taxableSocialSecurity
    // Benefits 4,000, interest 40,000: provisional 42,000; ½ × 4,000 = 2,000 < ½ × 10,000 = 5,000.
    let halfBenefits = compute 2026 { noIncome with interest = 40000.0<usd>; socialSecurityBenefits = 4000.0<usd> }
    eq 2000.0 halfBenefits.taxableSocialSecurity

[<Fact>]
let ``REQ-MC-7.7 with provisional income above 44,000 taxable Social Security is the lesser of 85 percent of the benefits and (85 percent of the excess over 44,000 plus the lesser of the tier-one amount and 6,000)`` () =
    // Benefits 40,000, interest 50,000: provisional 70,000. Tier-one amount min(20,000, ½ × 38,000) =
    // 19,000, capped at 6,000; 85% × 26,000 = 22,100 + 6,000 = 28,100 < 85% × 40,000 = 34,000.
    let capped = compute 2026 { noIncome with interest = 50000.0<usd>; socialSecurityBenefits = 40000.0<usd> }
    eq 28100.0 capped.taxableSocialSecurity
    // Benefits 8,000, interest 42,000: provisional 46,000. Tier-one amount min(4,000, ½ × 14,000) =
    // 4,000 < 6,000; 85% × 2,000 = 1,700 + 4,000 = 5,700 < 85% × 8,000 = 6,800.
    let tierOne = compute 2026 { noIncome with interest = 42000.0<usd>; socialSecurityBenefits = 8000.0<usd> }
    eq 5700.0 tierOne.taxableSocialSecurity
    // Benefits 20,000, interest 100,000: provisional 110,000; 85% × 66,000 + 6,000 = 62,100 > 85% × 20,000 = 17,000.
    let allBenefits = compute 2026 { noIncome with interest = 100000.0<usd>; socialSecurityBenefits = 20000.0<usd> }
    eq 17000.0 allBenefits.taxableSocialSecurity

// =============================================================================
// Deductions
// =============================================================================

[<Fact(Skip = "carried to slice 8: the count of spouses 65 or older by year end is made where the year's tax is settled")>]
let ``REQ-MC-7.7 REQ-MC-6.5 the standard deduction grows by the additional 65-or-older amount for each spouse 65 or older by year end`` () =
    Assert.Fail notYetReachable

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 the senior deduction is 6,000 per spouse 65 or older less 6 percent of MAGI over 150,000`` () =
    // 2026, ordinary income 180,000: each spouse's 6,000 less 6% × 30,000 = 1,800 → 4,200.
    // Two spouses 65+: 32,200 + 2 × 1,650 + 2 × 4,200 = 43,900; one: 32,200 + 1,650 + 4,200 = 38,050.
    let at180k persons =
        compute 2026 { noIncome with taxDeferredDistributions = 180000.0<usd>; personsAge65ByYearEnd = persons }
    eq 43900.0 (at180k 2).deductions
    eq 38050.0 (at180k 1).deductions
    // At 120,000, under the threshold: 32,200 + 3,300 + 12,000 = 47,500.
    let at120k = compute 2026 { noIncome with taxDeferredDistributions = 120000.0<usd>; personsAge65ByYearEnd = 2 }
    eq 47500.0 at120k.deductions
    // At 250,000: 6,000 − 6% × 100,000 = 0 each: 32,200 + 3,300 = 35,500.
    let at250k = compute 2026 { noIncome with taxDeferredDistributions = 250000.0<usd>; personsAge65ByYearEnd = 2 }
    eq 35500.0 at250k.deductions

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 a spouse born on 1 January is 65 by the end of the year before the 65th birthday, as the rules data's day before the birthday gives it`` () =
    // Invented birthdates. Born 1 January 1961: attains 65 on 31 December 2025.
    eqBool true (Ages.attainsAgeByYearEnd (NodaTime.LocalDate(1961, 1, 1)) 65 2025)
    eqBool false (Ages.attainsAgeByYearEnd (NodaTime.LocalDate(1961, 1, 1)) 65 2024)
    // Born 2 January 1961: attains 65 on 1 January 2026, so not by the end of 2025.
    eqBool false (Ages.attainsAgeByYearEnd (NodaTime.LocalDate(1961, 1, 2)) 65 2025)
    eqBool true (Ages.attainsAgeByYearEnd (NodaTime.LocalDate(1961, 1, 2)) 65 2026)
    // Born 31 December 1961: attains 65 on 30 December 2026.
    eqBool true (Ages.attainsAgeByYearEnd (NodaTime.LocalDate(1961, 12, 31)) 65 2026)

[<Fact>]
let ``REQ-MC-7.7 the senior deduction is zero in every year from 2029`` () =
    // Flat prices: a Chained value is its 2027 value ÷ 1.002^(Y − 2027), rounded down to $50.
    // Two spouses 65+, ordinary income 120,000 (under the phase-out).
    let deductionsIn year =
        (compute year { noIncome with taxDeferredDistributions = 120000.0<usd>; personsAge65ByYearEnd = 2 }).deductions
    // 2028 (still scheduled): 33,200 ÷ 1.002 = 33,133.73 → 33,100; 1,700 ÷ 1.002 = 1,696.61 → 1,650;
    // 33,100 + 3,300 + 12,000 = 48,400.
    eq 48400.0 (deductionsIn 2028)
    // 2029: 33,200 ÷ 1.002^2 = 33,067.60 → 33,050; 1,700 ÷ 1.002^2 = 1,693.22 → 1,650; 33,050 + 3,300 = 36,350.
    eq 36350.0 (deductionsIn 2029)
    // 2033: 33,200 ÷ 1.002^6 = 32,804.37 → 32,800; 1,700 ÷ 1.002^6 = 1,679.74 → 1,650; 32,800 + 3,300 = 36,100.
    eq 36100.0 (deductionsIn 2033)
    // 2060: 33,200 ÷ 1.002^33 = 31,081.59 → 31,050; 1,700 ÷ 1.002^33 = 1,591.53 → 1,550; 31,050 + 3,100 = 34,150.
    eq 34150.0 (deductionsIn 2060)

// =============================================================================
// Qualified dividends and long-term gains (2026 MFJ breakpoints 98,900 and 613,700)
// =============================================================================

[<Fact>]
let ``REQ-MC-7.7 qualified dividends and long-term gains fill taxable income above ordinary income, so the part of them below the 15 percent breakpoint is taxed at 0 percent and the part above at 15 percent`` () =
    // Interest 60,000, long-term gains 100,000: taxable 160,000 − 32,200 = 127,800, of which 27,800 is
    // ordinary (2,840). The gains fill 27,800..127,800: 0% × 71,100 + 15% × 28,900 = 4,335. Total 7,175.
    let result = compute 2026 { noIncome with interest = 60000.0<usd>; longTermGains = 100000.0<usd> }
    eq 127800.0 result.taxableIncome
    eq 7175.0 result.federalIncomeTax

[<Fact>]
let ``REQ-MC-7.7 with all of taxable income below the 15 percent breakpoint, qualified dividends and long-term gains are taxed at 0 percent`` () =
    // Interest 40,000, dividends 30,000, gains 30,000: taxable 100,000 − 32,200 = 67,800 < 98,900.
    // Ordinary part 7,800 → 780; the 60,000 of dividends and gains at 0%.
    let result =
        compute 2026 { noIncome with interest = 40000.0<usd>; qualifiedDividends = 30000.0<usd>; longTermGains = 30000.0<usd> }
    eq 67800.0 result.taxableIncome
    eq 780.0 result.federalIncomeTax

[<Fact>]
let ``REQ-MC-7.7 with taxable income between the 15 and 20 percent breakpoints, the part of qualified dividends and long-term gains between them is taxed at 15 percent`` () =
    // Interest 60,000, dividends 100,000, gains 100,000: taxable 260,000 − 32,200 = 227,800.
    // Ordinary 27,800 → 2,840; 0% × 71,100; 15% × (227,800 − 98,900) = 128,900 × 15% = 19,335. Total 22,175.
    let result =
        compute 2026 { noIncome with interest = 60000.0<usd>; qualifiedDividends = 100000.0<usd>; longTermGains = 100000.0<usd> }
    eq 227800.0 result.taxableIncome
    eq 22175.0 result.federalIncomeTax

[<Fact>]
let ``REQ-MC-7.7 with taxable income above the 20 percent breakpoint, the part of qualified dividends and long-term gains above it is taxed at 20 percent`` () =
    // Interest 60,000, gains 700,000: taxable 760,000 − 32,200 = 727,800. Ordinary 27,800 → 2,840;
    // 0% × 71,100; 15% × (613,700 − 98,900) = 514,800 × 15% = 77,220; 20% × (727,800 − 613,700) =
    // 114,100 × 20% = 22,820. Total 102,880.
    let result = compute 2026 { noIncome with interest = 60000.0<usd>; longTermGains = 700000.0<usd> }
    eq 727800.0 result.taxableIncome
    eq 102880.0 result.federalIncomeTax

[<Fact>]
let ``REQ-MC-7.7 federal tax with qualified dividends and long-term gains never exceeds the ordinary bracket tax on the whole of taxable income`` () =
    // Interest 131,200, long-term gains 1,000: taxable 132,200 − 32,200 = 100,000, ordinary part 99,000.
    // Stacked: 2,480 + 12% × 74,200 = 8,904 → 11,384 on the ordinary part, plus 15% × 1,000 = 150 (above
    // 98,900) → 11,534. Ordinary brackets on the whole 100,000: 2,480 + 12% × 75,200 = 9,024 → 11,504.
    let result = compute 2026 { noIncome with interest = 131200.0<usd>; longTermGains = 1000.0<usd> }
    eq 100000.0 result.taxableIncome
    eq 11504.0 result.federalIncomeTax

// =============================================================================
// Capital losses (limit 3,000)
// =============================================================================

[<Fact>]
let ``REQ-MC-7.7 a net capital loss of 3,000 or less offsets ordinary income in full and leaves no carryforward`` () =
    // Interest 60,000; short-term −1,000 and long-term −2,000: a net loss of exactly 3,000.
    let atLimit = compute 2026 { noIncome with interest = 60000.0<usd>; shortTermGains = -1000.0<usd>; longTermGains = -2000.0<usd> }
    eq 57000.0 atLimit.adjustedGrossIncome
    eq 0.0 atLimit.carriedOut.capitalLossCarryforward
    // A net loss of 1,000.
    let under = compute 2026 { noIncome with interest = 60000.0<usd>; longTermGains = -1000.0<usd> }
    eq 59000.0 under.adjustedGrossIncome
    eq 0.0 under.carriedOut.capitalLossCarryforward

[<Fact>]
let ``REQ-MC-7.7 a net capital loss over 3,000 offsets 3,000 of ordinary income and carries the rest to the next year`` () =
    // Interest 60,000; long-term −10,000: 3,000 offsets income (AGI 57,000), 7,000 carries.
    let result = compute 2026 { noIncome with interest = 60000.0<usd>; longTermGains = -10000.0<usd> }
    eq 57000.0 result.adjustedGrossIncome
    eq 7000.0 result.carriedOut.capitalLossCarryforward

[<Fact>]
let ``REQ-MC-7.7 a capital loss carryforward offsets the next year's capital gains first, then up to 3,000 of ordinary income, and only what remains carries on`` () =
    // 2026: interest 60,000, long-term −10,000 → 7,000 carried into 2027.
    let first = compute 2026 { noIncome with interest = 60000.0<usd>; longTermGains = -10000.0<usd> }
    let next gains = computeCarrying 2027 first.carriedOut { noIncome with interest = 60000.0<usd>; longTermGains = gains }
    // Gains 20,000: 7,000 offsets them, 13,000 is taxed; nothing carries. AGI 73,000.
    let large = next 20000.0<usd>
    eq 13000.0 large.netCapitalGain
    eq 73000.0 large.adjustedGrossIncome
    eq 0.0 large.carriedOut.capitalLossCarryforward
    // Gains 2,000: 2,000 offsets them, 3,000 offsets income (AGI 57,000), 2,000 carries on.
    let small = next 2000.0<usd>
    eq 57000.0 small.adjustedGrossIncome
    eq 2000.0 small.carriedOut.capitalLossCarryforward
    // Gains 5,000: 5,000 offsets them, 2,000 offsets income (AGI 58,000), nothing carries.
    let middle = next 5000.0<usd>
    eq 58000.0 middle.adjustedGrossIncome
    eq 0.0 middle.carriedOut.capitalLossCarryforward

[<Fact>]
let ``REQ-MC-7.7 the 3,000 offset against ordinary income uses up carryforward only as far as taxable income before the offset absorbs it, and the rest carries on`` () =
    // Interest 33,000, long-term −10,000: 3,000 offsets income, AGI 30,000; taxable before the floor
    // 30,000 − 32,200 = −2,200, so taxable income before the offset is −2,200 + 3,000 = 800. Only 800 of the
    // 3,000 is used up: 10,000 − 800 = 9,200 carries.
    let partly = compute 2026 { noIncome with interest = 33000.0<usd>; longTermGains = -10000.0<usd> }
    eq 30000.0 partly.adjustedGrossIncome
    eq 9200.0 partly.carriedOut.capitalLossCarryforward
    // Interest 20,000, long-term −10,000: AGI 17,000; −15,200 + 3,000 is below zero, so none is used up:
    // the whole 10,000 carries.
    let none = compute 2026 { noIncome with interest = 20000.0<usd>; longTermGains = -10000.0<usd> }
    eq 17000.0 none.adjustedGrossIncome
    eq 10000.0 none.carriedOut.capitalLossCarryforward

[<Fact>]
let ``REQ-MC-7.7 a short-term loss offsets long-term gains before the long-term rates apply`` () =
    // Interest 150,000, short-term −5,000, long-term 20,000: 15,000 of long-term gain remains.
    // Taxable 165,000 − 32,200 = 132,800; ordinary 117,800 → 2,480 + 9,120 + 22% × 17,000 = 3,740 →
    // 15,340; gains 117,800..132,800 at 15% = 2,250. Total 17,590.
    let result = compute 2026 { noIncome with interest = 150000.0<usd>; shortTermGains = -5000.0<usd>; longTermGains = 20000.0<usd> }
    eq 15000.0 result.netCapitalGain
    eq 17590.0 result.federalIncomeTax

[<Fact>]
let ``REQ-MC-7.7 a long-term loss offsets short-term gains before the bracket rates apply`` () =
    // Interest 150,000, short-term 20,000, long-term −5,000: 15,000 of short-term gain, all ordinary.
    // Taxable 165,000 − 32,200 = 132,800 → 2,480 + 9,120 + 22% × 32,000 = 7,040 → 18,640.
    let result = compute 2026 { noIncome with interest = 150000.0<usd>; shortTermGains = 20000.0<usd>; longTermGains = -5000.0<usd> }
    eq 15000.0 result.shortTermGainAsOrdinary
    eq 18640.0 result.federalIncomeTax

// =============================================================================
// Net investment income tax (3.8%, MAGI over 250,000)
// =============================================================================

[<Fact>]
let ``REQ-MC-7.7 with MAGI at or below 250,000 the net investment income tax is zero however large net investment income is`` () =
    // Interest 50,000 and dividends 200,000: MAGI and NII both 250,000.
    let result = compute 2026 { noIncome with interest = 50000.0<usd>; qualifiedDividends = 200000.0<usd> }
    eq 250000.0 result.adjustedGrossIncome
    eq 250000.0 result.netInvestmentIncome
    eq 0.0 result.netInvestmentIncomeTax

[<Fact>]
let ``REQ-MC-7.7 the net investment income tax is 3.8 percent of net investment income when that is less than MAGI over 250,000`` () =
    // Distributions 400,000, interest 20,000: MAGI 420,000, over by 170,000; NII 20,000 → 3.8% = 760.
    let result = compute 2026 { noIncome with taxDeferredDistributions = 400000.0<usd>; interest = 20000.0<usd> }
    eq 760.0 result.netInvestmentIncomeTax

[<Fact>]
let ``REQ-MC-7.7 the net investment income tax is 3.8 percent of MAGI over 250,000 when that is less than net investment income`` () =
    // Interest 260,000, dividends 40,000: MAGI 300,000, over by 50,000; NII 300,000 → 3.8% × 50,000 = 1,900.
    let result = compute 2026 { noIncome with interest = 260000.0<usd>; qualifiedDividends = 40000.0<usd> }
    eq 1900.0 result.netInvestmentIncomeTax

[<Fact>]
let ``REQ-MC-7.7 net investment income is interest plus dividends plus net capital gains plus a positive rental net result, and nothing else`` () =
    // Interest 1,000 + dividends 2,000 + short-term 3,000 + long-term 4,000 + rental 5,000 = 15,000;
    // wages, distributions, Roth earnings, HSA withdrawals and Social Security are not investment income.
    let result =
        compute
            2026
            { noIncome with
                wages = 10000.0<usd>
                taxDeferredDistributions = 100000.0<usd>
                rothEarningsWithdrawn = 1000.0<usd>
                hsaNonQualifiedWithdrawals = 5000.0<usd>
                socialSecurityBenefits = 30000.0<usd>
                interest = 1000.0<usd>
                qualifiedDividends = 2000.0<usd>
                shortTermGains = 3000.0<usd>
                longTermGains = 4000.0<usd>
                rent = 5000.0<usd> }
    eq 15000.0 result.netInvestmentIncome

[<Fact>]
let ``REQ-MC-7.7 a net capital loss reduces net investment income by exactly the part of it allowed under the 3,000 limit`` () =
    // Interest 50,000 and a net loss of 2,000, all allowed: NII 48,000.
    let small = compute 2026 { noIncome with interest = 50000.0<usd>; longTermGains = -2000.0<usd> }
    eq 48000.0 small.netInvestmentIncome
    // A net loss of 10,000, of which 3,000 is allowed: NII 47,000.
    let large = compute 2026 { noIncome with interest = 50000.0<usd>; longTermGains = -10000.0<usd> }
    eq 47000.0 large.netInvestmentIncome

[<Fact>]
let ``REQ-MC-7.7 a positive rental net result adds its amount to net investment income`` () =
    // Interest 10,000; rent 30,000 less 10,000 of tagged expenses: a net result of 20,000. NII 30,000.
    let result = compute 2026 { noIncome with interest = 10000.0<usd>; rent = 30000.0<usd>; rentalExpenses = 10000.0<usd> }
    eq 30000.0 result.netInvestmentIncome

[<Fact>]
let ``REQ-MC-7.7 the deductible part of a rental loss reduces net investment income by that part`` () =
    // Interest 10,000; a rental loss of 8,000, deducted in full at MAGI 10,000 (AGI 2,000). NII 10,000 − 8,000 = 2,000.
    let whole = compute 2026 { noIncome with interest = 10000.0<usd>; rentalExpenses = 8000.0<usd> }
    eq 2000.0 whole.adjustedGrossIncome
    eq 2000.0 whole.netInvestmentIncome
    // Interest 50,000 and distributions 70,000 (MAGI 120,000); a rental loss of 20,000. Allowance at 120,000:
    // 25,000 − 50% × 20,000 = 15,000 deducted. NII 50,000 − 15,000 = 35,000 (not 30,000, not 50,000).
    let part =
        compute 2026 { noIncome with interest = 50000.0<usd>; taxDeferredDistributions = 70000.0<usd>; rentalExpenses = 20000.0<usd> }
    eq 105000.0 part.adjustedGrossIncome
    eq 35000.0 part.netInvestmentIncome

[<Fact>]
let ``REQ-MC-7.7 tax-deferred withdrawals and conversions raise MAGI for the net investment income tax but are never net investment income`` () =
    // Interest 100,000 alone: MAGI 100,000, no tax.
    let without = compute 2026 { noIncome with interest = 100000.0<usd> }
    eq 0.0 without.netInvestmentIncomeTax
    // With 200,000 withdrawn or converted: MAGI 300,000, over by 50,000; NII still 100,000 → 3.8% × 50,000 = 1,900.
    let withIt = compute 2026 { noIncome with interest = 100000.0<usd>; taxDeferredDistributions = 200000.0<usd> }
    eq 100000.0 withIt.netInvestmentIncome
    eq 1900.0 withIt.netInvestmentIncomeTax
    let converted = compute 2026 { noIncome with interest = 100000.0<usd>; rothConversions = 200000.0<usd> }
    eq 100000.0 converted.netInvestmentIncome
    eq 1900.0 converted.netInvestmentIncomeTax

// =============================================================================
// Additional taxes on early withdrawals (ages in months, as REQ-MC-6.5 gives them)
// =============================================================================

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 a distribution from a tax-deferred account before 59 and a half adds 10 percent of its taxable amount to federal tax and is counted in income once, not again for the additional tax`` () =
    let rules = yearRules 2026
    // 59 years 5 months is before 59½; 59 years 6 months is not.
    eqBool true (AdditionalTax.earlyDistributionApplies rules (59 * 12 + 5) false)
    eqBool false (AdditionalTax.earlyDistributionApplies rules (59 * 12 + 6) false)
    // Interest 60,000 and an early distribution of 20,000: AGI 80,000, not 100,000.
    let result =
        compute 2026 { noIncome with interest = 60000.0<usd>; taxDeferredDistributions = 20000.0<usd>; earlyDistributionBase = 20000.0<usd> }
    eq 80000.0 result.adjustedGrossIncome
    eq 2000.0 result.additionalTax
    // Federal: 80,000 − 32,200 = 47,800 → 2,480 + 12% × 23,000 = 2,760 → 5,240. State: 3.99% × (80,000 −
    // 25,500) = 2,174.55. Total 5,240 + 2,000 + 2,174.55 = 9,414.55.
    eq 9414.55 result.totalTax

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 an employer-plan distribution after separation in or after the calendar year the owner turns 55 adds no additional tax`` () =
    let rules = yearRules 2026
    // Born 1971: turns 55 in 2026. Separation in 2026 or 2027 qualifies; in 2025 it does not.
    let bornMidYear1971 = NodaTime.LocalDate(1971, 6, 15)
    let lastPlan: Availability.AccountFacts =
        { kind = HouseholdConfig.EmployerPlan
          ownerBirthdate = bornMidYear1971
          isPrimarysLastEmployerPlan = true
          permitsPartialWithdrawalsAfterSeparation = true }
    let separatedIn year = Availability.ruleOf55 rules.ruleOf55Age bornMidYear1971 (Month.create year 3) lastPlan
    eqBool true (separatedIn 2026)
    eqBool true (separatedIn 2027)
    eqBool false (separatedIn 2025)
    // At 55 years 0 months, a qualifying employer-plan distribution bears no additional tax.
    eqBool false (AdditionalTax.earlyDistributionApplies rules (55 * 12) true)

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 an IRA distribution after separation in the year the owner turns 55 still adds 10 percent of its taxable amount to federal tax`` () =
    // Owner born 15 June 1971: turns 55 in 2026; separated (Retirement Date) 1 March 2026; distribution in
    // September 2026, at 55 years 2 months. The funding order's judgement by account kind: from the
    // IRA it carries the additional tax; from the employer plan the configuration names as the last
    // (partial withdrawals permitted) it does not.
    let born = NodaTime.LocalDate(1971, 6, 15)
    let facts (kind: HouseholdConfig.AccountKind) (lastPlan: bool) : Availability.AccountFacts =
        { kind = kind
          ownerBirthdate = born
          isPrimarysLastEmployerPlan = lastPlan
          permitsPartialWithdrawalsAfterSeparation = lastPlan }
    let carries kind lastPlan =
        TaxDeferredOrder.carriesAdditionalTax (yearRules 2026).ruleOf55Age born (Month.create 2026 3) (Month.create 2026 9) (facts kind lastPlan)
    eqBool true (carries HouseholdConfig.Ira false)
    eqBool false (carries HouseholdConfig.EmployerPlan true)
    // So the IRA's 20,000 is the additional tax's base: 10% × 20,000 = 2,000 added to federal tax.
    let rules = yearRules 2026
    let result =
        compute 2026 { noIncome with interest = 60000.0<usd>; taxDeferredDistributions = 20000.0<usd>; earlyDistributionBase = 20000.0<usd> }
    eq 2000.0 result.additionalTax
    eqBool true (AdditionalTax.earlyDistributionApplies rules (55 * 12 + 2) false)

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 a conversion withdrawn before 59 and a half within five taxable years of the conversion year adds 10 percent of the conversion's taxable amount to federal tax and nothing to that year's ordinary income`` () =
    let rules = yearRules 2026
    // Converted in 2026: the five taxable years are 2026–2030.
    eqBool true (AdditionalTax.withinConversionPeriod rules 2026 2030)
    eqBool false (AdditionalTax.withinConversionPeriod rules 2026 2031)
    // Within the period, only before 59½: at 59 years 5 months it applies; at 59 years 6 months it does not.
    eqBool true (AdditionalTax.earlyDistributionApplies rules (59 * 12 + 5) false)
    eqBool false (AdditionalTax.earlyDistributionApplies rules (59 * 12 + 6) false)
    // Interest 60,000; 20,000 of a conversion's taxable amount withdrawn: AGI stays 60,000, additional tax 2,000.
    let result = compute 2026 { noIncome with interest = 60000.0<usd>; earlyDistributionBase = 20000.0<usd> }
    eq 60000.0 result.adjustedGrossIncome
    eq 2000.0 result.additionalTax

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 a non-qualified HSA withdrawal before 65 adds its amount to ordinary income once and 20 percent of it to federal tax`` () =
    let rules = yearRules 2026
    eqBool true (AdditionalTax.hsaNonQualifiedApplies rules (64 * 12 + 11))
    // Interest 60,000; 10,000 withdrawn: AGI 70,000 (not 80,000); additional tax 20% × 10,000 = 2,000.
    let result =
        compute 2026 { noIncome with interest = 60000.0<usd>; hsaNonQualifiedWithdrawals = 10000.0<usd>; hsaNonQualifiedBase = 10000.0<usd> }
    eq 70000.0 result.adjustedGrossIncome
    eq 2000.0 result.additionalTax

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 a non-qualified HSA withdrawal from 65 adds its amount to ordinary income and no additional tax`` () =
    let rules = yearRules 2026
    eqBool false (AdditionalTax.hsaNonQualifiedApplies rules (65 * 12))
    // Interest 60,000; 10,000 withdrawn at 65: AGI 70,000; no additional tax.
    let result = compute 2026 { noIncome with interest = 60000.0<usd>; hsaNonQualifiedWithdrawals = 10000.0<usd> }
    eq 70000.0 result.adjustedGrossIncome
    eq 0.0 result.additionalTax

// =============================================================================
// State tax
// =============================================================================

[<Fact>]
let ``REQ-MC-7.7 state tax for North Carolina is the year's scheduled flat rate on federal AGI less the state standard deduction of 25,500`` () =
    // Interest 100,000: AGI 100,000; 100,000 − 25,500 = 74,500.
    let income = { noIncome with interest = 100000.0<usd> }
    // 2026: 3.99% × 74,500 = 2,972.55.
    eq 2972.55 (compute 2026 income).stateTax
    // 2027: 3.49% × 74,500 = 2,600.05.
    eq 2600.05 (compute 2027 income).stateTax

[<Fact>]
let ``REQ-MC-7.7 North Carolina taxable income leaves out Social Security in full and is not reduced by the federal standard or senior deductions`` () =
    // 2026, both spouses 65+, interest 60,000, benefits 40,000. Provisional 60,000 + 20,000 = 80,000;
    // taxable Social Security min(85% × 40,000 = 34,000, 85% × 36,000 + 6,000 = 36,600) = 34,000.
    // AGI 94,000. State: 94,000 − 34,000 − 25,500 = 34,500 × 3.99% = 1,376.55. (The federal deductions,
    // 32,200 + 3,300 + 12,000 = 47,500, are not taken.)
    let result =
        compute 2026 { noIncome with interest = 60000.0<usd>; socialSecurityBenefits = 40000.0<usd>; personsAge65ByYearEnd = 2 }
    eq 94000.0 result.adjustedGrossIncome
    eq 1376.55 result.stateTax

[<Fact>]
let ``REQ-MC-7.7 a household configuration naming a state the rules data does not carry fails the Run with an error naming that state`` () =
    match TaxForYear.prepare "TX" rules.Value with
    | Error(TaxStateNotCarried(state, carried)) ->
        eqText "TX" state
        eqText "NC" carried
    | Error e -> Assert.Fail $"Wrong error. {(toAppError e).ToMessage()}"
    | Ok _ -> Assert.Fail "Expected failure; got success"

[<Fact>]
let ``REQ-MC-4.3 REQ-MC-7.7 the year's tax rules on a price path that ends before the year fail the Run naming an indexed row and that year`` () =
    // Consumer prices known only through January 2027; 2030's indexed tax rows need them to January 2030.
    let short = IndexPath.create (Month.january 2026) 0.0 (Array.create 12 0.0)
    match TaxForYear.yearRules (settings ()) short "NC" 2030 rules.Value with
    | Error(InflationPathTooShort(_, year, _, _)) -> Assert.Equal(2030, year)
    | Error e -> Assert.Fail $"Wrong error. {(toAppError e).ToMessage()}"
    | Ok _ -> Assert.Fail "Expected failure; got success"

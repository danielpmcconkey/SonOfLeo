module Tests.Isolated.MonteCarlo.Rental

open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.TaxYear
open Tests.Isolated.MonteCarlo.Taxes

// The rental's net result, its depreciation and the passive-loss allowance, on invented years with
// the embedded rules data's values (Specs/Data/MonteCarloRules.md §6): straight line over 27.5 years
// (330 months) with the mid-month convention; an allowance of 25,000 reduced by 50% of MAGI over
// 100,000, not indexed. Every expected figure is worked by hand in the comment beside it.
//
// A rental loss here is rent below the year's tagged expenses; MAGI for the allowance is the year's
// other income (interest), which is neither Social Security nor the rental.

let private notYetReachable = "placeholder: not yet written (see names/s4-step9-concerns.md)"

let private recoveryMonths () = Depreciation.recoveryMonths (yearRules 2026).depreciationRecoveryYears

let private asset (basis: float<usd>) (year: int) (month: int) : Depreciation.DepreciationAsset =
    { basis = basis; placedInService = Month.create year month }

let private loss (interest: float<usd>) (rentalLoss: float<usd>) =
    { noIncome with interest = interest; rentalExpenses = rentalLoss }

// =============================================================================
// The net result
// =============================================================================

[<Fact>]
let ``REQ-MC-7.8 the rental's net result for a year is its rent less its tagged Floor Lines less its Loan's interest less the year's depreciation`` () =
    // 30,000 − 6,000 − 4,000 − 3,000 = 17,000.
    let result =
        compute
            2026
            { noIncome with
                rent = 30000.0<usd>
                rentalExpenses = 6000.0<usd>
                rentalLoanInterest = 4000.0<usd>
                rentalDepreciation = 3000.0<usd> }
    eq 17000.0 result.rentalNetResult

[<Fact(Skip = "carried to slice 8: the tagged Floor Lines are chosen where the year's rental expenses are gathered")>]
let ``REQ-MC-7.8 a Floor Line not tagged to the rental does not reduce the rental's net result`` () =
    Assert.Fail notYetReachable

[<Fact(Skip = "carried to slice 8: the Loan's interest is split from principal where the year's rental expenses are gathered")>]
let ``REQ-MC-7.8 the principal part of the rental Loan's payments does not reduce the rental's net result while the interest part does`` () =
    Assert.Fail notYetReachable

[<Fact(Skip = "carried to slice 8: the Retirement Date's month starts the rental's year in the retirement month")>]
let ``REQ-MC-7.8 in the Retirement Date's year the net result counts rent, tagged Floor Lines and Loan interest only from the Retirement Date's month`` () =
    Assert.Fail notYetReachable

[<Fact(Skip = "carried to slice 8: the rental's months are counted from the Retirement Date in the retirement month")>]
let ``REQ-MC-7.8 no rental net result, depreciation or suspended loss arises for any month before the Retirement Date`` () =
    Assert.Fail notYetReachable

// =============================================================================
// Depreciation
// =============================================================================

[<Fact>]
let ``REQ-MC-7.8 an asset in service for a whole year depreciates by its basis divided by 27.5 that year`` () =
    // Placed in service March 2015; 2026 is a whole year: 275,000 ÷ 27.5 = 10,000.
    eq 10000.0 (Depreciation.forYear (recoveryMonths ()) 2026 (asset 275000.0<usd> 2015 3))

[<Fact>]
let ``REQ-MC-7.8 an asset placed in service in a month depreciates in that year by its full-year amount times the months from that month's mid-point to year end over 12`` () =
    // Placed in service April 2026: from mid-April to year end is 8.5 months. 10,000 × 8.5 ÷ 12 = 7,083.333...
    eq (10000.0 * 8.5 / 12.0) (Depreciation.forYear (recoveryMonths ()) 2026 (asset 275000.0<usd> 2026 4))
    // Placed in service December 2026: half a month. 10,000 × 0.5 ÷ 12 = 416.666...
    eq (10000.0 * 0.5 / 12.0) (Depreciation.forYear (recoveryMonths ()) 2026 (asset 275000.0<usd> 2026 12))

[<Fact(Skip = "carried to slice 8: the configured assets are summed where the year's rental figures are gathered")>]
let ``REQ-MC-7.8 each asset depreciates from its own basis and month placed in service, and the year's depreciation is the sum over the assets`` () =
    Assert.Fail notYetReachable

[<Fact>]
let ``REQ-MC-7.8 an asset's depreciation in the year its recovery period ends is the remainder that brings its total to its basis`` () =
    // Basis 330,000 (1,000 a month), placed in service April 2000. The 330 months from mid-April 2000
    // end at mid-October 2027: 2027 has January–September (9 months) and half of October: 9,500.
    let a = asset 330000.0<usd> 2000 4
    eq 9500.0 (Depreciation.forYear (recoveryMonths ()) 2027 a)
    // Every year's depreciation together is the basis.
    eq 330000.0 ([ 2000..2027 ] |> List.sumBy (fun y -> Depreciation.forYear (recoveryMonths ()) y a))

[<Fact>]
let ``REQ-MC-7.8 an asset whose recovery period has ended adds no depreciation in later years`` () =
    // The asset above ends in October 2027.
    let a = asset 330000.0<usd> 2000 4
    eq 0.0 (Depreciation.forYear (recoveryMonths ()) 2028 a)
    eq 0.0 (Depreciation.forYear (recoveryMonths ()) 2040 a)

// =============================================================================
// The passive-loss allowance (2026 unless stated)
// =============================================================================

[<Fact>]
let ``REQ-MC-7.8 with MAGI at or below 100,000 the household, taken to participate actively, deducts a rental loss of up to 25,000 in full`` () =
    // MAGI 100,000, a loss of 25,000: deducted in full; AGI 75,000; nothing suspended.
    let result = compute 2026 (loss 100000.0<usd> 25000.0<usd>)
    eq -25000.0 result.rentalIncomeCounted
    eq 75000.0 result.adjustedGrossIncome
    eq 0.0 result.carriedOut.suspendedPassiveLoss

[<Fact>]
let ``REQ-MC-7.8 with MAGI at or below 100,000 a rental loss over 25,000 is deducted to 25,000 and the rest suspended`` () =
    // MAGI 80,000, a loss of 40,000: 25,000 deducted, 15,000 suspended.
    let result = compute 2026 (loss 80000.0<usd> 40000.0<usd>)
    eq -25000.0 result.rentalIncomeCounted
    eq 15000.0 result.carriedOut.suspendedPassiveLoss

[<Fact>]
let ``REQ-MC-7.8 the allowance falls by half of MAGI over 100,000, so at 120,000 a 20,000 loss is deducted to 15,000 and 5,000 suspended`` () =
    // 25,000 − 50% × 20,000 = 15,000.
    let result = compute 2026 (loss 120000.0<usd> 20000.0<usd>)
    eq -15000.0 result.rentalIncomeCounted
    eq 5000.0 result.carriedOut.suspendedPassiveLoss

[<Fact>]
let ``REQ-MC-7.8 with MAGI of 150,000 or more no rental loss is deductible and all of it is suspended`` () =
    // 25,000 − 50% × 50,000 = 0 at 150,000; below zero, still 0, at 200,000.
    let at150k = compute 2026 (loss 150000.0<usd> 10000.0<usd>)
    eq 0.0 at150k.rentalIncomeCounted
    eq 10000.0 at150k.carriedOut.suspendedPassiveLoss
    let at200k = compute 2026 (loss 200000.0<usd> 10000.0<usd>)
    eq 0.0 at200k.rentalIncomeCounted
    eq 10000.0 at200k.carriedOut.suspendedPassiveLoss

[<Fact>]
let ``REQ-MC-7.8 two households in the phase-out range differing only in taxable Social Security deduct the same rental loss`` () =
    // Both have interest 120,000 and a loss of 20,000; one also has 40,000 of benefits. The allowance
    // is 15,000 for both. The second's provisional income is 105,000 + 20,000 = 125,000, so its taxable
    // Social Security is min(85% × 40,000 = 34,000, 85% × 81,000 + 6,000) = 34,000.
    let without = compute 2026 (loss 120000.0<usd> 20000.0<usd>)
    let withBenefits = compute 2026 { loss 120000.0<usd> 20000.0<usd> with socialSecurityBenefits = 40000.0<usd> }
    eq 34000.0 withBenefits.taxableSocialSecurity
    eq -15000.0 without.rentalIncomeCounted
    eq -15000.0 withBenefits.rentalIncomeCounted

[<Fact>]
let ``REQ-MC-7.8 the allowance is computed on MAGI before the rental loss is subtracted, so a loss that would carry MAGI below 100,000 still faces the phase-out`` () =
    // MAGI 120,000, a loss of 25,000. After the loss it would be 95,000 (allowance 25,000); before it,
    // the allowance is 25,000 − 50% × 20,000 = 15,000: 15,000 deducted, 10,000 suspended.
    let result = compute 2026 (loss 120000.0<usd> 25000.0<usd>)
    eq -15000.0 result.rentalIncomeCounted
    eq 10000.0 result.carriedOut.suspendedPassiveLoss

[<Fact>]
let ``REQ-MC-7.8 the 25,000 allowance and its phase-out from 100,000 to 150,000 are unchanged in a year decades on under high inflation`` () =
    // 2060 with prices rising 1% a month from 2026.
    let in2060 income = TaxForYear.compute (yearRulesOn steepPrices 2060) nothingCarried income
    // MAGI 100,000, loss 25,000: all deducted.
    eq -25000.0 (in2060 (loss 100000.0<usd> 25000.0<usd>)).rentalIncomeCounted
    // MAGI 120,000, loss 20,000: 15,000 deducted.
    eq -15000.0 (in2060 (loss 120000.0<usd> 20000.0<usd>)).rentalIncomeCounted
    // MAGI 150,000, loss 10,000: none deducted.
    eq 0.0 (in2060 (loss 150000.0<usd> 10000.0<usd>)).rentalIncomeCounted

// =============================================================================
// Suspended losses
// =============================================================================

let private carrying (suspended: float<usd>) = { nothingCarried with suspendedPassiveLoss = suspended }

[<Fact>]
let ``REQ-MC-7.8 a year's suspended loss is added to the configured suspended losses carried into the next year`` () =
    // 7,000 configured; MAGI 150,000, a loss of 10,000, none deductible: 17,000 carried on.
    let result = computeCarrying 2026 (carrying 7000.0<usd>) (loss 150000.0<usd> 10000.0<usd>)
    eq 17000.0 result.carriedOut.suspendedPassiveLoss

[<Fact>]
let ``REQ-MC-7.8 the configured suspended losses are released against a later year's rental profit up to that profit, whatever MAGI is`` () =
    // 7,000 configured; MAGI 300,000 (no allowance). A profit of 5,000: 5,000 released, nothing
    // counted, 2,000 still suspended.
    let smallProfit = computeCarrying 2026 (carrying 7000.0<usd>) { noIncome with interest = 300000.0<usd>; rent = 5000.0<usd> }
    eq 0.0 smallProfit.rentalIncomeCounted
    eq 2000.0 smallProfit.carriedOut.suspendedPassiveLoss
    // A profit of 10,000: all 7,000 released, 3,000 counted, nothing suspended.
    let largeProfit = computeCarrying 2026 (carrying 7000.0<usd>) { noIncome with interest = 300000.0<usd>; rent = 10000.0<usd> }
    eq 3000.0 largeProfit.rentalIncomeCounted
    eq 0.0 largeProfit.carriedOut.suspendedPassiveLoss

[<Fact>]
let ``REQ-MC-7.8 suspended losses beyond a later year's rental profit are released only as far as that year's allowance permits and the rest stays suspended`` () =
    // 30,000 configured; a profit of 5,000 releases 5,000; MAGI 120,000 allows 15,000 more; 10,000 stays.
    let result = computeCarrying 2026 (carrying 30000.0<usd>) { noIncome with interest = 120000.0<usd>; rent = 5000.0<usd> }
    eq -15000.0 result.rentalIncomeCounted
    eq 10000.0 result.carriedOut.suspendedPassiveLoss

[<Fact>]
let ``REQ-MC-7.8 in a later loss year suspended losses are released only up to the allowance left after that year's own loss`` () =
    // 10,000 configured; MAGI 120,000 (allowance 15,000); the year's own loss 8,000 uses 8,000 of it,
    // so 7,000 of the suspended losses is released: 15,000 deducted, 3,000 stays suspended.
    let result = computeCarrying 2026 (carrying 10000.0<usd>) (loss 120000.0<usd> 8000.0<usd>)
    eq -15000.0 result.rentalIncomeCounted
    eq 3000.0 result.carriedOut.suspendedPassiveLoss

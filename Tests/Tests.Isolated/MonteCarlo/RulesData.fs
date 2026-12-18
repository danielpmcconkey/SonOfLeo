module Tests.Isolated.MonteCarlo.RulesData

open Xunit

// Version 1's rules-data rows carried into simulated years (REQ-MC-4.2, REQ-MC-4.3):
// each row's rule and rounding, the rows law derives from others, and the rows that
// state their own method. Placeholders: names committed from the spec alone.

// =============================================================================
// Each row's rule and rounding (REQ-MC-4.2)
// =============================================================================

[<Fact>]
let ``REQ-MC-4.2 each federal bracket edge, standard and 65+ deduction and gains breakpoint projects from its 2027 value by Chained growth, rounded down to its row's multiple`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 the elective deferral, both catch-ups and the Roth catch-up wage threshold project by CPI growth, rounded down to $500, $500, $500 and $5,000`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 REQ-MC-4.3 the HSA self-only and family limits project by Chained growth over the span ending January 1, not March 31, rounded to the nearest $50`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 the investment income tax, Social Security taxation and passive-loss thresholds, the capital-loss limit and the HSA catch-up keep their law values in every simulated year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 the senior deduction is 6,000 per person through 2028 and zero from 2029 whatever the Life's inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 the North Carolina rate follows its schedule to 2.99% in 2033 and stays 2.99% after, and its standard deduction never changes`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 the ACA applicable-percentage table for every year after 2027 is the 2027 table`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 each household size's poverty guideline projects from its own 2026 value by CPI growth, rounded to $10`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 each Medicare premium, deductible and the Part D cap projects from its 2027 value by the configured medical trend over the Life's inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 the payable-benefit fraction is 100% through 2033, 83% in 2034, linear between listed years and 65% after 2100`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 the average wage index for a year after 2025 is the 2025 value grown by the Life's wage index, to the cent`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// Own value, derived rows and rows with their own method (REQ-MC-4.3)
// =============================================================================

[<Fact>]
let ``REQ-MC-4.3 a projected MFJ bracket edge is its own 2027 value grown and rounded down to $50, not twice the projected single edge`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 the 2026 and 2027 bend points and wage base are the published values, not the formula's`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 the bend points for an eligibility year after 2027 are 180 and 1,085 × projected AWI two years before ÷ 9,779.44, to the nearest dollar with $0.50 rounding up`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 the wage base for a year after 2027 is 60,600 × projected AWI two years before ÷ AWI(1992), to the nearest $300 with $150 rounding up`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 the wage base stays at the prior year's base when the formula gives less`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 each projected single IRMAA threshold below the top is its 2027 value by CPI growth to the nearest $1,000, and the MFJ threshold is exactly twice it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 the single top IRMAA threshold is 500,000 through 2027 and grows by CPI from 2028`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 each Part B IRMAA surcharge after 2027 is 0.4, 1.0, 1.6, 2.2 and 2.4 × that year's projected Part B premium`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 each Part D IRMAA surcharge after 2027 is 9.5, 24.5, 39.5, 54.5 and 59.5 ÷ 25.5 × that year's projected Part D base premium`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 the 2027 IRMAA surcharges are the published amounts, not the multiples of the premium`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 the cost-of-living adjustment is the Life's inflation over the twelve months to September, rounded to 0.1%`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 the cost-of-living adjustment is zero when the Life's prices fell over the twelve months to September`` () =
    Assert.Fail "placeholder: not yet written"

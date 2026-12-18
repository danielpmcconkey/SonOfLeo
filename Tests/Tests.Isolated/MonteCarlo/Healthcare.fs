module Tests.Isolated.MonteCarlo.Healthcare

open Xunit

// =============================================================================
// REQ-MC-8.2 — the marketplace premium
// =============================================================================

[<Fact>]
let ``REQ-MC-8.2 a Person under 65 is charged the configured age-21 benchmark premium times the age-curve ratio for their age`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 REQ-MC-6.5 the premium's age is the Person's age on the month's first day, so a birthday on the 2nd keeps the previous age's ratio for that month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 the household's premium sums the age-rated premium of each Person under 65 and nothing for a Person on Medicare`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 marketplace premium is first charged in the Retirement Date's month and not in the month before`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 REQ-MC-8.4 REQ-MC-6.5 a Person turning 65 on the 15th is on the marketplace that month and on Medicare from the next`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 REQ-MC-8.4 REQ-MC-6.5 a Person turning 65 on the 1st is on Medicare from that month, with no marketplace premium`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 the benchmark premium grows from the as-of date by the Life's inflation compounded with the configured medical trend`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-8.2 — the premium tax credit
// =============================================================================

[<Fact>]
let ``REQ-MC-8.2 the premium tax credit is the household's benchmark premium less the applicable percentage of ACA income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 within a poverty-line band the applicable percentage rises linearly from the band's initial to its final percentage`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 the credit is zero when the applicable percentage of ACA income exceeds the benchmark premium`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 ACA income includes non-taxable Social Security, so adding non-taxable benefits at unchanged taxable income lowers the credit`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 the credit for a coverage year measures income against the previous year's poverty line`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 with no configured tax household the credit uses the two-person poverty line`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 a tax household of three configured for a year uses the three-person poverty line in that year only`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 ACA income of exactly 400 percent of the poverty line receives a credit at the 300-400 band's percentage`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 ACA income above 400 percent of the poverty line receives no credit`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 ACA income below 138 percent of the poverty line receives no credit and the household pays the full premium`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.2 ACA income of exactly 138 percent of the poverty line receives no credit and the household pays the full premium`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-8.3 — the monthly outflow and its true-up
// =============================================================================

[<Fact>]
let ``REQ-MC-8.3 each month's marketplace outflow is the month's premium less one twelfth of the credit the year's plan estimated`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.3 in the Retirement Date's year the estimated credit is shared equally over the months from the Retirement Date's month to December`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.3 when actual income gives a larger credit than the estimate the December true-up refunds the difference`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.3 when actual income gives a smaller credit than the estimate the December true-up charges the whole difference`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.3 actual income above the income cap makes the December true-up repay the entire estimated credit, uncapped`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-8.4 — Medicare
// =============================================================================

[<Fact>]
let ``REQ-MC-8.4 a Person on Medicare whose household Medicare income two years earlier is in the lowest tier pays the Part B standard and Part D base premiums with no surcharge`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.4 household Medicare income two years earlier in a surcharge tier adds that tier's Part B and Part D surcharges`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.4 the surcharge tier follows Medicare income from two years earlier, not the current or previous year's`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.4 Medicare income exactly at a tier's upper threshold is charged that tier's surcharge, not the next tier's`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.4 the surcharge tier compares the two Persons' combined Medicare income with the rules data's joint thresholds, so income placing one Person alone in a surcharge tier but the couple below the joint threshold incurs no surcharge`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.4 non-taxable Social Security does not count toward the surcharge tier's income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.4 for a lookback year wholly before the Retirement Date's year Medicare income is the configured base salary plus that year's bonus`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.4 REQ-MC-7.10 for a lookback year that is the Retirement Date's year the surcharge tier uses the Medicare income REQ-MC-7.10 computes for that year: wages before the Retirement Date plus investment income from it on`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.4 each Person on Medicare pays their own premiums and surcharges, so two Persons on Medicare pay both`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.4 each Person on Medicare adds the configured supplemental coverage grown from today's dollars by inflation compounded with the medical trend`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.4 a Part B or Part D premium or surcharge after 2027 is the 2027 value grown by the Life's inflation compounded with the configured medical trend`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.4 projected Part B and Part D premiums are rounded to the nearest $0.10`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-8.5 — out-of-pocket
// =============================================================================

[<Fact>]
let ``REQ-MC-8.5 each month from the Retirement Date charges each Person one twelfth of the configured yearly out-of-pocket amount grown from today's dollars by inflation compounded with the medical trend`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.5 REQ-MC-8.1 in the Retirement Date's year out-of-pocket is charged for the months from the Retirement Date's month only, none before`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.5 the household's out-of-pocket cost for a year is the configured per-Person amount counted once for each Person`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-8.7 — the HSA
// =============================================================================

[<Fact>]
let ``REQ-MC-8.7 an HSA withdrawal paying out-of-pocket costs in the month they arrive is tax-free before 65`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.7 an HSA withdrawal paying out-of-pocket costs in the month they arrive is tax-free from 65`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.7 from the holder's 65th birthday an HSA withdrawal paying the household's Part B and Part D premiums with surcharges is tax-free`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.7 an HSA withdrawal paying the spouse's Medicare premiums before the holder reaches 65 is ordinary income plus the additional tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.7 an HSA withdrawal paying supplemental coverage premiums before 65 is ordinary income plus the additional tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.7 an HSA withdrawal paying supplemental coverage premiums from 65 is ordinary income with no additional tax, though Part B and D premiums the same month are tax-free`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.7 an HSA withdrawal paying marketplace premiums before 65 is ordinary income plus the 20 percent additional tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.7 an HSA withdrawal paying marketplace premiums from 65 is ordinary income with no additional tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.7 REQ-MC-6.5 a non-qualified HSA withdrawal in the month the holder turns 65 on the 15th bears the additional tax, and one in the next month does not`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.7 a non-qualified HSA withdrawal from 65 is ordinary income with no additional tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.7 an HSA withdrawal within the configured unreimbursed qualified expenses is tax-free whatever it pays`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.7 qualified out-of-pocket costs paid from other money raise the unreimbursed total by their amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.7 Medicare premiums paid from other money do not raise the unreimbursed total`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.7 an HSA reimbursement lowers the unreimbursed total, so a later withdrawal is tax-free only up to the remainder`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.7 the part of an HSA withdrawal beyond the unreimbursed total is ordinary income plus the additional tax before 65`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.7 the part of an HSA withdrawal beyond the unreimbursed total is ordinary income with no additional tax from 65`` () =
    Assert.Fail "placeholder: not yet written"

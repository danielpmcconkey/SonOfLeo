module Tests.Isolated.MonteCarlo.TaxSettlement

open Xunit

// The year's tax: monthly instalments of the plan's estimate, December's settlement and true-up, the carry into
// January (REQ-MC-7.9), and the Retirement Date's year's wages (REQ-MC-7.10).

[<Fact>]
let ``REQ-MC-7.9 the January estimate is the tax on the year's planned income, so a year that unfolds exactly as planned has a December true-up of zero`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.9 in a year after the Retirement Date's, each month's tax instalment is one twelfth of the tax the January plan estimated`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.9 in the Retirement Date's year the estimate made in its month is paid in equal instalments over the months from that month to December, that month included`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.9 a Retirement Date of January 1 pays its year's estimate in twelve equal instalments`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.9 a Retirement Date of December 1 pays its year's whole estimate as December's one instalment`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.9 the tax on a withdrawal the plan did not foresee raises no month's instalment and is paid in December's true-up`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.9 when the year's actual tax exceeds the instalments paid, the difference is a December required outflow`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.9 when the instalments paid exceed the year's actual tax, the difference is refunded to household cash in December`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.9 when the year's actual tax equals the instalments paid, December's settlement pays and refunds nothing`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.9 a December true-up owed that household cash cannot cover is withdrawn from the next source in the age band's order`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.9 the further tax arising from the withdrawals made to fund December's true-up is a required outflow of the next January`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.9 the premium tax credit lost through the withdrawals made to fund December's true-up is a required outflow of the next January`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.9 the amount carried into January is among that year's planned required outflows`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.9 an amount still carried when the Life reaches the Horizon is never charged and does not make the Life bankrupt`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.10 the Retirement Date's year's salary wages are the base salary of that year's months before the Retirement Date less its employee pre-tax plan contributions, and no salary from the Retirement Date on`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.10 employee Roth plan contributions do not lower the Retirement Date's year's wages`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.10 contributions to the primary Person's own HSA before the Retirement Date lower that year's wages by their amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.10 contributions to a spouse's HSA do not lower the Retirement Date's year's wages`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.10 the bonus and vesting proceeds paid in the Retirement Date's year count in full in that year's wages`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.10 no salary, bonus or vesting proceeds paid in a year before the Retirement Date's year count in the Retirement Date's year's wages`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.10 the Retirement Date's year's taxed income is its wages plus its investment income from the Retirement Date on`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.10 brokerage income and cash interest earned in the Retirement Date's year before the Retirement Date are not in that year's taxed income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.10 the Retirement Date's year's ACA income includes its wages, so wages alone above the credit's upper limit leave that year with no premium tax credit`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.10 the Retirement Date's year's Medicare income is its wages plus its investment income from the Retirement Date on`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.10 the tax the Life pays for the Retirement Date's year is the year's whole tax less the tax on its wages alone`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.10 the tax on the wages alone is the federal and state income tax on them as the year's only income, with the full standard deductions`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.10 the estimate paid in instalments in the Retirement Date's year is the year's estimated whole tax less the tax on its wages alone`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.10 a Retirement Date of January 1 has no wages for its year, and the Life pays that year's whole tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.10 when the Retirement Date is in the as-of year, the months of that year before the as-of date add the configured monthly salary to its wages`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.10 when the Retirement Date is in the as-of year, a configured bonus whose paid month is before the as-of date counts in that year's wages`` () =
    Assert.Fail "placeholder: not yet written"

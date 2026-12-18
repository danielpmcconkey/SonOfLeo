module Tests.Isolated.MonteCarlo.AnnualPlan

open Xunit

[<Fact>]
let ``REQ-MC-9.2 a plan is made in each January after the Retirement Date and in the Retirement Date's month, and in no other month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the Retirement Date's month's plan covers the months from that month to December, that month included`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 a January plan after the Retirement Date covers all twelve months of its year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 January's plan projects from the balances after January's growth, not from December's closing balances`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the plan's expected required outflows include a Lump Sum due later in the year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the projection grows stocks and bonds each month by (1 + G)^(1/12) − 1 with G the Assumption Set's geometric expected return`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 for an Assumption Set that gives an arithmetic expected return the projection grows by the geometric return converted from it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the projection's inflation and cash return are the Assumption Set's expected values as converted to monthly rates`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the projection's interest and dividends are at the Assumption Set's income yields`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 in a historical replay the plan projects at the Assumption Set's expected returns, not the replayed returns`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 under parameter uncertainty the plan projects at the set's expected returns, not the Future's drawn ones`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 two Futures with the same balances at the plan's start make the same plan`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 Social Security, rent and Floor Lines enter the projection at their scheduled amounts for the year's remaining months`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 a projected month whose outflow no source can fund leaves it unfunded, the projection continues to December, and the Life is not made bankrupt`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the plan's required minimum distributions are in its projected income and its tax estimate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 a Roth conversion the policy schedules for the year is in the plan's projected income and its tax estimate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 with the primary Person under 59½ and the spouse over 65, the plan takes no planned tax-deferred withdrawal`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 in the year the primary Person reaches 59½, the planned withdrawal is taken in equal monthly parts over the months from 59½ and none in the months before`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 in the year the primary Person reaches 65, the planned withdrawal is the 59½-to-65 months' need when that exceeds the bracket fill`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 in the year the primary Person reaches 65, the planned withdrawal is the bracket fill when that exceeds the 59½-to-65 months' need`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.7 in the year the primary Person reaches 65 on the marketplace, the planned withdrawal is cut to the ACA room when the larger of need and bracket fill exceeds it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the solved plan's tax estimate is within $1 of the tax on its planned income, the planned withdrawal included`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the solved plan's expected credit is within $1 of the credit on its planned ACA income, the planned withdrawal included`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 between 59½ and 65 the solved planned withdrawal funds the projected outflows, the tax estimate and the credit-reduced premium included, within $1`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 a year whose income meets its outflows and owes no tax plans no withdrawal, no tax and no credit`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the iteration stops at the first pass in which none of tax estimate, planned withdrawal and expected credit changes by $1 or more`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 a plan not converged after 100 iterations fails the Run with an error naming the Life and the year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 a plan that converges on its 100th iteration does not fail the Run`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.5 from 65 the planned withdrawal brings the year's projected ordinary taxable income to the top of the configured bracket, even where it exceeds the outflows`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.5 with no bracket configured, the bracket fill reaches the top of that year's 12% bracket`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.5 a configured 22% bracket plans a larger withdrawal than the default, filling to that bracket's top`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.5 taxable Social Security counts toward the bracket fill, so a larger taxable benefit plans a smaller withdrawal by the same amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.5 qualified dividends and long-term gains do not count toward the bracket fill`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.6 from 65, when ordinary taxable income without any tax-deferred withdrawal already exceeds the bracket top, the plan takes the RMDs and nothing beyond`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.6 from 65, when ordinary taxable income without any tax-deferred withdrawal exceeds the bracket top and no RMD is due, the plan takes no tax-deferred withdrawal`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.6 between 59½ and 65 in a marketplace year, when ACA income without any tax-deferred withdrawal exceeds the cap, the plan takes no tax-deferred withdrawal`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.6 in a year that planned no tax-deferred withdrawal, a month no other source can fund is still funded from tax-deferred accounts`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.7 between 59½ and 65 in a marketplace year, the planned withdrawal stops where ACA income reaches the credit cutoff less the configured margin, though the outflows need more`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.7 ACA income planned exactly at the credit cutoff less the margin keeps the year's credit`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.7 non-taxable Social Security counts in the ACA income the cap limits`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.7 the cap applies in a year in which only the spouse is on the marketplace`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.7 in a year neither Person is on the marketplace, the planned withdrawal is not limited by the credit cutoff`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.7 from 65 in a year the younger spouse is still on the marketplace, the bracket fill is cut to the ACA room`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.7 in the Retirement Date's year, wages below the cutoff count toward the ACA income the cap limits`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.7 in the Retirement Date's year whose wages alone exceed the credit cutoff there is no cap, and the planned withdrawal is the band's need in full`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.6 from 65 the bracket fill is taken in full even where it lifts the year's Medicare income into a higher surcharge tier`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.6 between 59½ and 65, below the ACA cap, tax-deferred accounts fund outflows before the brokerage even where brokerage funding would leave a larger credit`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-8.6 a higher configured benchmark premium changes the planned withdrawal only by the larger outflow it must fund, not the cap it is held to`` () =
    Assert.Fail "placeholder: not yet written"

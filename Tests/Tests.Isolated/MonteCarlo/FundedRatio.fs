module Tests.Isolated.MonteCarlo.FundedRatio

// The Funded Ratio (section 1), recorded by REQ-MC-11.1.
// Placeholders named from the spec alone (slice 10). Each body is written by the slice's test writer.

open Xunit

[<Fact>]
let ``REQ-MC-11.1 the Funded Ratio's Portfolio counts each tax-deferred balance reduced by the configured tax rate on withdrawal and every other balance, the HSA included, at face value`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 the Funded Ratio discounts each month's flow at the nominal rate (1 + real discount rate)(1 + expected inflation) − 1 applied monthly as (1 + rate)^(1/12) − 1`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 the Funded Ratio measured at a month's end counts the flows of the months after it and not that month's own`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 the Funded Ratio counts no flow for a month beginning on or after the Horizon birthday`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a price-indexed Floor Line enters the Funded Ratio at its level in the Life that month and grows at the Assumption Set's expected inflation, whatever the Future's later inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a fixed nominal Floor Line enters the Funded Ratio at the same amount in every remaining month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 healthcare enters the Funded Ratio at the month's full premium and costs, with no premium tax credit and no income-related surcharge`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 healthcare in the Funded Ratio grows at expected inflation plus the medical trend, with no age-curve change and no switch to Medicare in later months`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 rent reduces the Funded Ratio's present value from its level in the month, a price-indexed rent growing at expected inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 an entitled Person's Social Security reduces the Funded Ratio's present value at the month's payable benefit, not the scheduled one, growing at expected inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a Person not yet entitled reduces the Funded Ratio's present value from their entitlement month by their primary insurance amount projected to entitlement at expected inflation plus the real-wage differential`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 the Funded Ratio's growth and discount use the expected inflation of the Assumption Set the Life is judged under, not the Future's realised inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 when rent and Social Security equal or exceed the remaining flows, the present value is zero or less and the Life is fully funded, passing any minimum K`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 the Funded Ratio at the end of the Life's last month, with no flows after it, is fully funded`` () =
    Assert.Fail "placeholder: not yet written"

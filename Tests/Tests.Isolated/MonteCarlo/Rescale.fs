module Tests.Isolated.MonteCarlo.Rescale

// Rescaling a Projection Life's state to a tested pair (REQ-MC-6.2), and starting from a Life's own state not rescaled (REQ-MC-12.10, REQ-MC-12.13).
// Placeholders named from the spec alone (slice 10). Each body is written by the slice's test writer.

open Xunit

[<Fact>]
let ``REQ-MC-6.2 every available holding is multiplied by one factor so that available funds equal the available amount converted to the Retirement Date's dollars by Projection Life n's cumulative inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 every locked holding is multiplied by one factor so that locked funds equal the locked amount converted to the Retirement Date's dollars by Projection Life n's cumulative inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 two available holdings keep their ratio to each other after rescaling, and so do two locked holdings`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 raising the available amount alone leaves every locked holding as it was at the lower amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 a holding's cost basis is multiplied by the same factor as the holding`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 a Roth IRA's contribution basis is multiplied by the available factor and the rest of its balance by the locked factor`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 a Roth IRA whose contribution basis exceeds its balance at the Retirement Date is rescaled with its basis no higher than its rescaled balance`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 the HSA's holdings are the Projection Life's at the Retirement Date whatever the tested pair`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 where the Projection Life has no available funds at the Retirement Date, the available amount enters the brokerage at its configured target mix with cost basis equal to the amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 where the Projection Life has no locked funds at the Retirement Date, the locked amount enters the primary Person's employer plan at its configured target mix`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 a tested pair of zero available and zero locked leaves every holding of countable wealth at zero`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 REQ-MC-6.5 before either Person is 59½, household cash, the brokerage and Roth IRA contribution basis are rescaled as available funds and every IRA as locked`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 the named last employer plan is rescaled as available when the Retirement Date is in the calendar year the primary Person turns 55 and the plan permits partial withdrawals after separation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 the named last employer plan is rescaled as locked when the Retirement Date is in the calendar year before the primary Person turns 55`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 the named last employer plan is rescaled as locked when it does not permit partial withdrawals after separation, though the primary Person turned 55 that year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 REQ-MC-6.5 an employer plan other than the named last one is rescaled as locked while its owner is under 59½`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 REQ-MC-6.5 an IRA whose owner has reached 59½ by the Retirement Date is rescaled as available while the other Person's IRA, its owner under 59½, is rescaled as locked`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 REQ-MC-6.5 an IRA whose owner reaches 59½ in the month after the Retirement Date is rescaled as locked`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 REQ-MC-9.11 the basis of a Roth employer plan the policy rolls into the Roth IRA at the Retirement Date is rescaled as available contribution basis`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 REQ-MC-7.10 rescaling leaves the Projection Life's outstanding grants, Social Security earnings record and the year's wages at the Retirement Date unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.10 REQ-MC-12.13 a Life asked to start from a Projection Life's own state at the candidate holds exactly that state's holdings, cost basis and contribution basis, not rescaled`` () =
    Assert.Fail "placeholder: not yet written"

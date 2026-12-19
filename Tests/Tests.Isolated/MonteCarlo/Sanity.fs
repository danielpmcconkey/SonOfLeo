module Tests.Isolated.MonteCarlo.Sanity

open Xunit

[<Fact>]
let ``REQ-MC-12.14 on adjacent grid amounts, a bankruptcy share that rises by more than two standard errors of the difference is named as a wrong-way step with both amounts, both shares and their standard errors`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.14 on adjacent grid amounts, a Stress-free share that falls by more than two standard errors of the difference is named as a wrong-way step with both amounts, both shares and their standard errors`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.14 a bankruptcy share that rises by two standard errors of the difference or less is not named`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.14 a Stress-free share that falls by two standard errors of the difference or less is not named`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.14 a bankruptcy share falling and a Stress-free share rising, by any amount, are not named`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.14 a share's standard error is the square root of p(1 − p)/n over the n Lives it was measured on, and the difference's is the square root of the sum of the two squared standard errors`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.14 REQ-MC-12.6 an amount decided early is judged on the Lives it ran: its share and standard error use that count, not the Future set's N`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.14 grid amounts are compared only within one candidate, Assumption Set, correlation value and Future set, and each named step carries its candidate, set, correlation value and Future set`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.14 on the invented exemplar, on a fixed candidate, Assumption Set, correlation value and Future set, no adjacent pair of grid amounts moves the bankruptcy share up or the Stress-free share down by more than two standard errors of the difference`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.15 on the invented exemplar at a tested pair whose countable wealth is at least its first-year Net Need, grossed up by the withdrawal tax rate, divided by 3%, every candidate passes under every Assumption Set and both correlation values`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.15 on the invented exemplar at a tested pair whose countable wealth is at least its first-year Net Need, grossed up by the withdrawal tax rate, divided by 3%, every Forced Equity Sale of every Retirement Life falls in a month whose household cash, cash and bonds outside the HSA are exhausted`` () =
    Assert.Fail "placeholder: not yet written"

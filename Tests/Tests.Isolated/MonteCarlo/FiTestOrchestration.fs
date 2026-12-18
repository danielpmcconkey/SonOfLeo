module Tests.Isolated.MonteCarlo.FiTestOrchestration

open Xunit

[<Fact>]
let ``REQ-MC-12.2 the test runs once under each of the two configured correlation values`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.2 each Assumption Set under each correlation value has its own Futures and its own Projection Lives`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 a configured N of 999 fails the Run naming the number of Lives, before any Life is simulated`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 a configured N of 1,000 runs`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.10 when the first of the month after the as-of date is a candidate, the Run retires each Projection Life there from its own state, not rescaled`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.10 when the first of the month after the as-of date is not a candidate, the Run makes no retire-now test`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.10 an as-of date on the first of a month makes the first of the next month the retire-now candidate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.10 the retire-now test passes or fails by the pass rule and is reported on both the validation and test sets`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.10 the retire-now test runs under every Assumption Set and both correlation values`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.10 the retire-now replays start from the median Life's own state at the candidate, not rescaled`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.11 the curve is the Requirement found under the Assumption Set the configuration names as deciding`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.11 every other Assumption Set is searched the same way and its Requirement reported beside the curve`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.12 under the deciding set the Requirement is also found with scheduled rather than payable Social Security`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.12 under the deciding set the Requirement is also found with the spouse's income stream included`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.12 REQ-MC-4.5 under the deciding set the Requirement is also found under each named alternate rules set, each with its own Projection Lives and Projected Split`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.12 under the deciding set the Requirement is also found with parameter uncertainty on, from its own Projection Lives and Projected Split, under both correlation values`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.12 the sensitivities are run under the deciding set only`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.12 the curve is the same with every sensitivity run as with none`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.5 a Run naming an alternate rules set runs it beside the current one and the curve uses the current rules set`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.5 a Run naming two alternate rules sets reports a Requirement for each`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.5 a Run naming no alternate rules set runs the current rules set only`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.13 at each candidate the 10th, 50th and 90th percentile Lives by countable wealth of the deciding set's test-set Projection Lives under the first correlation value are retired`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.13 each percentile Life is retired from its own state, not rescaled, on its own Future only`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.13 each percentile Life is reported with whether it was bankrupt and its Years Short, whether it was Stress-free, and whether it meets the Requirement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.13 a percentile Life that meets the Requirement but goes bankrupt is reported as both`` () =
    Assert.Fail "placeholder: not yet written"

module Tests.Isolated.MonteCarlo.FiTestOrchestration

open Xunit

[<Fact>]
let ``REQ-MC-12.2 a candidate's pass verdict is reported under each configured correlation value, each judged on that value's own Lives, so two values with different outcomes give different verdicts`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.2 no two (Assumption Set, correlation value) pairs share Futures or Projection Lives: the two correlation values' Futures differ, and each set's Lives are simulated under that set's assumptions`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 a configured N of 999 fails the Run naming the number of Lives, before any Life is simulated`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 a configured N of 1,000 is accepted and each Future set has exactly 1,000 Futures`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 each Future set has exactly the configured N Futures and each candidate and tested pair exactly N Lives`` () =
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
let ``REQ-MC-12.10 the retire-now verdict is the REQ-MC-12.2 pass rule applied to the retire-now Lives, failing when their bankrupt share exceeds the maximum failure rate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.10 the retire-now verdict is reported separately for the validation and test sets, each from that set's own Lives`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.10 a retire-now verdict is reported for every Assumption Set under each correlation value`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.10 the retire-now replays start from the median Life's own state at the candidate, not rescaled`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.11 the curve is the Requirement found under the Assumption Set the configuration names as deciding`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.11 each non-deciding Assumption Set's reported Requirement equals the curve that set would give were it named deciding`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.12 the scheduled-Social-Security Requirement is found from Lives receiving scheduled benefits, differing from the curve when scheduled and payable benefits differ`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.12 the spouse's-income Requirement is found from Lives receiving the spouse's income stream, differing from the curve when that income changes the outcomes`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.12 REQ-MC-4.5 under the deciding set the Requirement under each named alternate rules set is found from that sensitivity's own Projection Lives and Projected Split, differing from the curve when those differ`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.12 under the deciding set the Requirement with parameter uncertainty on is found from that sensitivity's own Projection Lives and Projected Split, under both correlation values, differing from the curve when those differ`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.12 the parameter-uncertainty sensitivity reports replay results, test-set shares and cliffs under both correlation values, as the curve's search does`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.12 the sensitivities are run under the deciding set only`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.12 the curve is the same with every sensitivity run as with none`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.5 a Run naming an alternate rules set reports a Requirement under it beside the curve`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.5 the curve and every Assumption Set's Requirement are the same whether or not an alternate rules set is named`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.5 a Run naming two alternate rules sets reports a Requirement for each`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.5 a Run naming no alternate rules set reports no alternate-rules Requirement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.13 the Lives retired at each candidate are exactly the 10th, 50th and 90th percentile Lives by countable wealth of the deciding set's test-set Projection Lives under the first correlation value`` () =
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

[<Fact>]
let ``REQ-MC-12.13 a percentile Life that misses the Requirement but is Stress-free is reported as both`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.13 a percentile Life that meets the Requirement but is not Stress-free is reported as both`` () =
    Assert.Fail "placeholder: not yet written"

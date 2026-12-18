module Tests.Isolated.MonteCarlo.Search

open Xunit

[<Fact>]
let ``REQ-MC-12.1 the candidates are the first of every month from the configured search start to the configured search end, both ends included`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.1 with no search start configured and a 55th birthday after the first of its month, the first candidate is the first of the next month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.1 with no search start configured and a 55th birthday on the first of a month, the first candidate is that birthday`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.1 a configured search start replaces the 55th-birthday default as the first candidate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.1 with no search start configured the default comes from the primary Person's 55th birthday, not the spouse's`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.2 a candidate passes when the bankrupt share equals the maximum failure rate, the Stress-free share equals the configured share and every replay passes`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.2 a candidate fails when one more bankrupt Life puts the bankrupt share above the maximum failure rate, the Stress-free share and every replay passing`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.2 a candidate fails when one fewer Stress-free Life puts the Stress-free share below the configured share, the bankrupt share and every replay passing`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.2 a candidate fails when one historical replay fails, the bankrupt and Stress-free shares both passing`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.2 a candidate with no replay start month covering the window passes or fails on the bankrupt and Stress-free shares alone`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.3 the Projected Split is the available funds and locked funds, in today's dollars, of the validation set's median Life by countable wealth at the candidate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.3 the Projected Split is taken from the Projection Lives under the first configured correlation value, not the second`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.3 the Projected Split is taken from the validation Future set's Lives, not the test set's`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.3 each Assumption Set's Projected Split is taken from that set's own median Life`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.3 the median Life is chosen by countable wealth deflated by each Life's own inflation, so a Life with more nominal wealth but more inflation ranks below one with less`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.3 the charts are drawn from the deciding set's Projection Lives under the first correlation value`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 every Available Requirement tested pair holds the locked amount at the Projected Split's locked funds and varies only the available amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 every Total Requirement tested pair splits the total into available and locked amounts in the Projected Split's proportion`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 when the Projected Split's locked funds are zero the Available Requirement equals the Total Requirement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 when the Projected Split is zero every Total Requirement tested pair is wholly available`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 the grid amounts are every multiple of the configured step from zero up to the ceiling and none above it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 when the step does not divide the ceiling the ceiling itself is a grid amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 a candidate passing at 100 and 120 upward but failing at 110 has a Requirement of 120, not 100`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 a candidate passing at every grid amount from zero has a Requirement of zero`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 a candidate failing at the ceiling is unreachable and has no Requirement, though lower grid amounts pass`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 every grid amount failing above a passing one is reported, each of two separate cliffs included`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 a grid amount failing below every passing amount is not reported as a cliff`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 a grid amount failing above a passing one under the second correlation value only is reported`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 each tested pair under the second correlation value takes the same Projected Split as under the first`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 the Available Requirement is the first correlation value's when that one is larger`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 the Available Requirement is the second correlation value's when that one is larger`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 the Total Requirement is the first correlation value's when that one is larger`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 the Total Requirement is the second correlation value's when that one is larger`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 a candidate reachable under the first correlation value but unreachable under the second is unreachable`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 a candidate unreachable under the first correlation value but reachable under the second is unreachable`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 the Requirement is searched on the validation Future set: changing only the test set's Lives' outcomes leaves the Requirement unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 at each Requirement the reported test-set shares are those of the test Future set's Lives, differing from the validation shares when the two sets' outcomes differ`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 at each Requirement the test set's bankrupt and Stress-free shares are reported under each correlation value, each from that value's own test-set Lives`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 a share of 0.1 over 1,000 Lives is reported with a standard error of the square root of 0.09 over 1,000`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 a share of zero is reported with a standard error of zero`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 a test bankrupt share above the maximum failure rate by more than two of its standard errors is reported as failing`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 a test bankrupt share above the maximum failure rate by exactly two of its standard errors is not reported as failing`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 a test Stress-free share below the configured share by more than two of its standard errors is reported as failing`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 a test Stress-free share below the configured share by exactly two of its standard errors is not reported as failing`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 a test share missing its threshold by more than two standard errors under the first correlation value only is reported as failing`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 a test share missing its threshold by more than two standard errors under the second correlation value only is reported as failing`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 REQ-MC-14.1 the median Years Short is the inclusive-interpolation median over the bankrupt Lives only, Lives reaching the Horizon left out`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 REQ-MC-14.1 with no bankrupt Life the median Years Short is reported as none, not zero`` () =
    Assert.Fail "placeholder: not yet written"

module Tests.Isolated.MonteCarlo.Report

open Xunit

// The report (spec section 14). Placeholders named from the spec alone; slice 13's test writer writes them.

// =============================================================================
// REQ-MC-14.1 — each candidate under each Assumption Set
// =============================================================================

[<Fact>]
let ``REQ-MC-14.1 the reported Available and Total Requirement of each candidate under the deciding set are the Requirements the search found for that candidate, in today's dollars`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.11 each other Assumption Set's reported Requirements are that set's own, not the deciding set's repeated under its label`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 a candidate unreachable under an Assumption Set is reported as unreachable under that set, with no Requirement amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 a candidate unreachable under one Assumption Set keeps its Requirement under another set under which it is reachable`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.3 the reported Projected Split's available and locked funds under each Assumption Set are that set's own, in today's dollars, not another set's`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 the reported bankruptcy share at a candidate's Available Requirement under each correlation value is the share of that set's Retirement Lives at that Requirement and correlation that go bankrupt`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 the reported bankruptcy share at a candidate's Total Requirement under each correlation value is the share of that set's Retirement Lives at that Requirement and correlation that go bankrupt`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 each reported bankruptcy share carries its standard error, the square root of p times one minus p over N`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 the reported Stress-free share at a candidate's Available Requirement under each correlation value is the share of that set's Retirement Lives at that Requirement and correlation that are Stress-free`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 the reported Stress-free share at a candidate's Total Requirement under each correlation value is the share of that set's Retirement Lives at that Requirement and correlation that are Stress-free`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.6 each reported Stress-free share carries its standard error, the square root of p times one minus p over N`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 the reported median Years Short is the median over the bankrupt Lives only, a Life that reaches the Horizon not counting as zero`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 when no Life at a Requirement is bankrupt the median Years Short is reported as none, not zero`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.7 at each Requirement and correlation value the report gives every replay start month whose history covers the candidate's window, each with that replay's own pass or fail`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 a replay start month whose history does not cover the candidate's window has no replay result reported at that candidate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.6 at each Requirement and correlation value the validation-set and test-set shares are each computed from that Future set's Lives alone, not one set's figure printed under both labels`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 an unreachable candidate has no shares, Years Short or replay results reported`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 under every Assumption Set in the Run, not only the deciding set, the report gives at each Requirement and correlation value that set's own bankruptcy share with standard error, Stress-free share, median Years Short, replay results and validation and test figures`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-14.1 the report lists every grid amount that fails above a passing one`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.12 the scheduled-Social-Security sensitivity Requirement is computed from Lives run with scheduled benefits, and differs from the base Requirement when scheduled and payable benefits differ`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.12 the spouse-income sensitivity Requirement is computed from Lives that include the spouse's income stream, not the base Requirement relabelled`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.12 each alternate-rules-set Requirement is computed under that rules set, one per alternate set, not the base Requirement repeated`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 REQ-MC-12.12 the parameter-uncertainty sensitivity Requirement is computed from Lives drawn with parameter uncertainty on, not the base Requirement relabelled`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.1 the report gives the Start State's Portfolio in today's dollars by tax treatment, the parts summing to the Start State's Portfolio`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-14.2 — the chart over the candidates
// =============================================================================

[<Fact>]
let ``REQ-MC-14.2 the chart gives at each candidate the deciding Assumption Set's Available Requirement and Total Requirement, not another set's`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.2 an unreachable candidate has no Requirement point on the chart and keeps its percentile points`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.2 the chart's Pth-percentile available-funds point at each candidate is the Pth percentile of the available funds of the deciding set's Projection Lives on the test Future set, for P of 10, 25, 50, 75 and 90`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.2 the chart's Pth-percentile countable-wealth point at each candidate is the Pth percentile of the countable wealth of the deciding set's Projection Lives on the test Future set, for P of 10, 25, 50, 75 and 90`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.2 the chart's percentiles are taken over the test Future set's Projection Lives, not the validation set's`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.2 REQ-MC-12.3 the chart's percentiles are taken over the Projection Lives under the first configured correlation value, not the second`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.2 each Life's available funds and countable wealth on the chart are deflated to today's dollars by that Life's own inflation`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-14.3 — the household's path
// =============================================================================

[<Fact>]
let ``REQ-MC-14.3 the report gives for each candidate the share of the deciding set's test-set Projection Lives that have crossed by it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.3 a Life that crossed at an earlier candidate counts as crossed at every later candidate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.3 a Life that meets no candidate's Requirement counts as crossed at no candidate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.3 the report names the first candidate by which at least a quarter of the Lives have crossed, a share of exactly a quarter counting`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.3 the report names the first candidate by which at least half of the Lives have crossed, a share of exactly half counting`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.3 the report names the first candidate by which at least three quarters of the Lives have crossed, a share of exactly three quarters counting`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.3 when the share crossed never reaches three quarters the report names no three-quarters candidate and says so`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.3 when the share crossed never reaches a quarter the report names no quarter, half or three-quarters candidate and says so`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.3 when the share crossed reaches a quarter but never half the report names the quarter candidate and no half or three-quarters candidate`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-14.4 — the position check
// =============================================================================

[<Fact>]
let ``REQ-MC-14.4 REQ-MC-12.9 the Start State's reported available funds and countable wealth equal the Start State's, in today's dollars, beside each candidate's Requirement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.4 REQ-MC-12.9 REQ-MC-12.5 the report names the earliest candidate whose Available Requirement the Start State's available funds meet and whose Total Requirement its countable wealth meets`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.4 when the Start State meets no candidate's Requirement the report names no candidate and says so`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.4 REQ-MC-12.10 REQ-MC-12.2 the reported present-position verdict on each Future set, Assumption Set and correlation value is pass exactly when its bankruptcy share is at most the maximum failure rate, its Stress-free share at least the stress-free share and every replay passes, with no two-standard-error allowance`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.4 when the first of the month after the as-of date is not a candidate the report gives no present-position result`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-14.5 — the year-end wealth chart
// =============================================================================

[<Fact>]
let ``REQ-MC-14.5 the year-end chart is for the first candidate by which half the deciding set's test-set Projection Lives have crossed`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.5 the year-end chart gives at each year end the 10th, 25th, 50th, 75th and 90th percentiles of countable wealth of the deciding set's test-set Retirement Lives at that candidate's Total Requirement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.5 the year-end chart's Retirement Lives are those at the Total Requirement, not at the Available Requirement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.5 the year-end chart's Retirement Lives are those under the first configured correlation value, not the second`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.5 the year-end chart's Retirement Lives are those of the test Future set, not the validation set`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.5 the year-end chart's Retirement Lives are the deciding set's, not another set's`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.5 each Life's countable wealth on the year-end chart is deflated to today's dollars by that Life's own inflation at that year end`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.5 a bankrupt Life counts as zero countable wealth at every year end from its bankruptcy on`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.5 a bankrupt Life counts its own countable wealth at each year end before its bankruptcy`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.5 when half the Lives never cross the year-end chart is for the latest reachable candidate and the report says so`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.5 when half the Lives never cross and the last candidate is unreachable the year-end chart is for the latest candidate that is reachable`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.5 when no candidate is reachable there is no year-end chart and the report says so`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-14.7 — values used
// =============================================================================

[<Fact>]
let ``REQ-MC-14.7 the report prints every FI-test threshold the Run used, with the value used, including the maximum failure rate, the stress-free share, the Funded Ratio minimum and the drawdown depth`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.7 the report prints every parameter the Run used, the household configuration's and the Run's alike, with the value used`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.7 the report prints every Run parameter the Run used, including the number of Lives, the Horizon, the correlation values and the candidate range, with the value used`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.7 a parameter the configuration omitted is printed with the default the Run used`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.7 the report prints every value of every Assumption Set in the Run with its set's source and date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.7 a correlation the configuration overrode is printed at the overriding value the Run used, not the published one`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-14.8 — values filled and assumptions
// =============================================================================

[<Fact>]
let ``REQ-MC-14.8 an active Investment Account counted at zero for want of a snapshot on or before the as-of date is named in the report`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.8 a Roth account whose contribution basis was absent from the Start State is named in the report as given a zero contribution basis`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.8 an Assumption Set value filled from another set is named in the report with the set it was filled from`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.8 an Assumption Set value filled from an outside source is named in the report with that source`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.8 every rules data row marked as an assumption in the rules data version the Run used is named in the report`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.8 a Start State with every account's snapshot and every Roth account's contribution basis present has no filled value named in the report`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.8 a rules data row not marked as an assumption is not named as an assumption`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.8 an Assumption Set value taken from the set itself is not named as filled`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.8 REQ-MC-14.8 the report names each Investment Account left out of the Portfolio because none of its owners is the primary Person or the spouse`` () =
    Assert.Fail "placeholder: not yet written"

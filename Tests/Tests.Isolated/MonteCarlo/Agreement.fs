module Tests.Isolated.MonteCarlo.Agreement

open Xunit

// The two correlation values' searches agreeing on each Requirement, and the agreement as a unit of the Run.
// Named from the spec alone (names/f7-names.md).

// =============================================================================
// REQ-MC-12.4 - agreement, on a stubbed pass or fail by amount and correlation value

[<Fact>]
let ``REQ-MC-12.4 where the correlation value that found the smaller amount passes at the larger, which its own search did not test, the Requirement is the larger, that value tests exactly one amount more than its own search did, the larger, and the other value tests none more`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 where the correlation value that found the smaller amount fails at the larger, the next amount it tests is the lower middle, by grid position, of the grid amounts between that failure and the ceiling`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 where the correlation value that found the smaller amount fails at the larger, the Requirement is the least amount above that failure that its resumed search finds and both values have passed at`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 where a search resumed in agreement gives an amount above the other correlation value's that the other had not tested, the other value tests that new amount, and where it passes there the Requirement is that amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 where each correlation value in turn fails at the amount the other's search gave, over at least three resumptions, each failure resumes that value's own search above it, and the Requirement is the first amount both have passed at`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 the least passing amount a search resumed in agreement finds is confirmed at the configured count of grid amounts directly above it, fewer where the ceiling comes first, before the other correlation value tests it, and a failing confirmation resumes the search above it first`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 a search resumed in agreement that comes again to an amount it already tested, as a middle or as a confirmation, keeps that result, simulates no Life there again, and counts it among the confirmations`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 whichever grid amounts pass and fail under each correlation value, a reachable Requirement was tested and passed under both, every tested failure under either lies below it, and the grid amount directly below it, if any, was tested and failed under at least one`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 where both correlation values' searches found the same amount, it is the Requirement and neither value tests any amount more`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 where the correlation value that found the smaller amount already passed the larger in its own search's halving or confirmations, the Requirement is the larger and no Life is simulated again at it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 a Requirement whose search is unreachable under one correlation value, the first or the second, is unreachable, and neither value tests any amount more`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 where a search resumed in agreement passes at no amount below the ceiling, the Requirement is the ceiling, reachable, and the ceiling is not simulated again under either correlation value`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 where the Projected Split's locked funds are zero and agreement raises the one search's Requirement above the Available ceiling, the Available Requirement is unreachable at the Available ceiling and the Total Requirement is the raised amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 where a candidate's Available and Total Requirements are searched apart, agreement that raises one leaves the other's Requirement and tested amounts identical to those it has where no agreement is needed`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 where exactly one of a candidate's Available and Total Requirements is unreachable under one correlation value, whichever it is, that one is unreachable and the other is still raised by agreement to an amount both values have passed at`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 with a confirmation count of zero, the correlation value that found the smaller amount still tests the larger, and where it fails there its search resumes and the Requirement is the amount that search finds, with no amount above it tested as a confirmation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-14.1 an amount at which one correlation value fails in agreement, having passed a lower one, is reported once as failing above a passing amount, under that value and that search, and not under the value that passed it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.14 an amount only the agreement tested is paired with every other amount the same search tested under the same correlation value, and each such pair that moves the wrong way by more than two standard errors of the difference is named, and no pair across values or searches`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-12.4 - agreement across the whole test

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-12.11 REQ-MC-12.12 under every Assumption Set and every sensitivity, where the correlation value whose search found the smaller amount fails at the larger, the Requirement is the amount above that failure at which both values have passed`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 REQ-MC-12.7 REQ-MC-12.8 REQ-MC-12.9 where agreement raises a Requirement, the measured shares, the replays at it, the household's path and the position check are all those of the raised amount, not of the larger of the two searches' amounts`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-12.6 on the invented exemplar, every reachable Requirement passes REQ-MC-12.2 under both correlation values when all N validation Lives and the replays at it are judged apart from the search, and at least one is an amount that one value's own search never tested`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-13.6, REQ-MC-13.8 - the agreement among the units

[<Fact>]
let ``REQ-MC-13.6 REQ-MC-13.8 a candidate's agreement unit runs immediately after the later of its two correlation values' candidate units, and its measurement units run immediately after the agreement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.6 every candidate has exactly one agreement unit under each Assumption Set and each sensitivity, whether its two correlation values found the same amounts, different ones, or none`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``the run-time estimate includes, for every candidate and searched variant, exactly the Lives the sampled candidate's agreement ran, added to those of its searches and measurement, and adds none where that agreement tested nothing`` () =
    Assert.Fail "placeholder: not yet written"

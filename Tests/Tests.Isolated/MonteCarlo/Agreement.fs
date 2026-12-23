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
let ``REQ-MC-12.4 where the correlation value that found the smaller amount fails at the larger, its search resumes with the lower middle of the grid amounts between that failure and the ceiling, and, where it fails up to some amount and both values pass from there up, the Requirement is that amount, not the larger of the two searches'`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 where a search resumed in agreement gives an amount above the other correlation value's that the other had not tested, the other value tests that new amount, and where it passes there the Requirement is that amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 where the other correlation value fails at the amount a search resumed in agreement gave, its own search resumes above it and the first value tests what it gives, and so on by turns until both have passed at one amount, which is the Requirement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 the least passing amount a search resumed in agreement finds is confirmed by the full confirmation count before the other correlation value tests it, and a failing confirmation resumes the search above it first`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 whichever grid amounts pass and fail under each correlation value, a Requirement is an amount tested and passed under both values, with every tested amount that failed under either lying below it`` () =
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
let ``REQ-MC-12.4 where a candidate's Available and Total Requirements are searched apart, agreement that raises one leaves the other's Requirement and tested amounts as they were`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 where a candidate's Available Requirement is unreachable under one correlation value, its Total Requirement is still one both values have passed at, and the reverse`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 with a confirmation count of zero, the correlation value that found the smaller amount still tests the larger, and a failure there raises the Requirement above it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-14.1 an amount that fails in agreement, above one that correlation value passed, is reported among the failing amounts under that value and its search, and not under the other value that passed it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.14 an amount only the agreement tested is judged against every other amount the same search tested under the same correlation value, and a wrong-way pair holding it is named`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-12.4 - agreement across the whole test

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-12.11 REQ-MC-12.12 under every Assumption Set and every sensitivity, not only the deciding set, a Requirement the smaller correlation value fails at is raised by agreement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 REQ-MC-12.7 REQ-MC-12.8 REQ-MC-12.9 where agreement raises a Requirement, the measured shares, the replays at it, the household's path and the position check are all those of the raised amount, not of the larger of the two searches' amounts`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-12.6 on the invented exemplar, every Requirement passes REQ-MC-12.2 under both correlation values when all N validation Lives and the replays at it are judged apart from the search, and at least one is an amount that one value's own search never tested`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-13.6, REQ-MC-13.8 - the agreement among the units

[<Fact>]
let ``REQ-MC-13.6 REQ-MC-13.8 a candidate's agreement unit runs immediately after the later of its two correlation values' candidate units, and its measurement units run immediately after the agreement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.6 every candidate has exactly one agreement unit under each Assumption Set and each sensitivity, whether or not its two correlation values found the same amounts`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``the run-time estimate counts the Lives of the sampled candidate's agreement, beside those of its searches and measurement, once for every candidate and searched variant`` () =
    Assert.Fail "placeholder: not yet written"

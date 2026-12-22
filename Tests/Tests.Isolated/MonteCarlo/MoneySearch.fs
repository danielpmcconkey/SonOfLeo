module Tests.Isolated.MonteCarlo.MoneySearch

open Xunit

// The search for the least passing amount: the ceiling, halving by grid position, confirmation above, and what reads
// its results when most grid amounts were never tested. Named from the spec alone (names/f6-names.md).

// =============================================================================
// REQ-MC-12.4 - the halving

[<Fact>]
let ``REQ-MC-12.4 whichever grid amount is the least to pass, every amount below it failing and every amount above it passing, the search gives that amount as the Requirement and tests at most one, plus the base-2 logarithm of the grid's size rounded up, plus the confirmation count amounts`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 on $50,000 steps to a $3,000,000 ceiling with a confirmation count of 2 and exactly the amounts from $2,000,000 up passing, the search tests $3,000,000, $1,450,000, $2,200,000, $1,800,000, $2,000,000, $1,900,000 and $1,950,000 in that order, then $2,050,000 and $2,100,000, and no other amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 with an even number of grid amounts between the greatest known failure and the least known pass, the search tests the lower of the two middle ones next, the first halving counting zero among the amounts between`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 on bands of uneven steps, the search halves by grid position: the amount it tests next has as many grid amounts on one side as on the other, or one fewer below, whatever the dollars between them`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 a search in which every grid amount passes tests zero itself before giving a Requirement of zero, then confirms the amounts directly above zero`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 a search in which only the ceiling passes gives the ceiling as the Requirement after testing the amount directly below it and finding it fails, and confirms nothing`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 a search that fails at its ceiling is unreachable after testing exactly one amount, the ceiling`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 a search runs each amount's Lives at most once, though the halving, the confirmations and a resumed search all come to it`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-12.4 - the confirmations

[<Fact>]
let ``REQ-MC-12.4 a search gives a Requirement only when the configured number of grid amounts directly above it, or all up to the ceiling where fewer, were tested and passed, and it has tested above those only amounts the halving came to`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 where fewer grid amounts than the confirmation count lie between the least passing amount and the ceiling, the search tests every one of them and nothing in place of the missing ones, and, all passing, gives that least passing amount as the Requirement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 a confirmation amount the halving already found passing counts toward the confirmation count, and no further amount is tested in its place`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 with a confirmation count of zero, the search tests nothing after the halving ends and gives the least amount the halving found passing as the Requirement, though the amount directly above it would fail`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 every configured confirmation amount is tested even when a lower one has failed`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 after a failing confirmation the search resumes with the lower middle of the grid amounts between that failure and the ceiling, and, where every amount from some amount over the failure passes and every one between fails, its Requirement is that amount, not the one that was being confirmed`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 when both of two confirmation amounts fail, the search resumes above the greater and tests nothing more below it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 when the greater of two confirmation amounts fails and the lesser passes, every amount above the greater passing from some amount up, the Requirement is the least of those, not the lesser`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 when the lesser of two confirmation amounts fails and the greater passes, as does every amount above it, the Requirement is the greater`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 a failing confirmation directly below the ceiling gives the ceiling as the Requirement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 the least passing amount a resumed search finds is confirmed by the full confirmation count in its turn, and a failure there resumes the search again above it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 every tested amount that failed above a tested passing one is reported, whether a confirmation or a resumed halving tested it, and no amount that passed or was not tested is`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 an amount that would fail above the confirmations, never tested, is not reported and leaves the Requirement as it is`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-12.4 - the two searches and the two correlation values

[<Fact>]
let ``REQ-MC-12.4 the Available search tests the Available ceiling first and never an amount above it, while the Total search tests the ceiling first and halves the grid below that`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 an Available search failing at the Available ceiling tests that one amount, and the Total search still halves to its Requirement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 where the Projected Split's locked funds are zero, the one search confirms its least passing amount on the amounts directly above it even when they lie above the Available ceiling`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 where the Projected Split's locked funds are zero, no amount is tested but those of the one search from the ceiling`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 the amounts tested under each correlation value follow from that value's own outcomes: changing the other value's outcomes changes none of them`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 a search failing at its ceiling under one correlation value is still halved to its least passing amount under the other`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-3.22 - the confirmation count

[<Fact>]
let ``REQ-MC-3.22 REQ-MC-12.4 with no confirmation count given, the confirmation count is 2`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 REQ-MC-12.4 a given confirmation count is the value used, replacing the default of 2`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 REQ-MC-12.4 a confirmation count of zero is accepted and is the value used`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-3.22 REQ-MC-12.4 a negative confirmation count fails the Run before any Life is simulated with an error naming the confirmation count`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-3.22 REQ-MC-12.4 a confirmation count that is not a whole number fails the Run before any Life is simulated with an error naming the confirmation count`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.7 a confirmation count the configuration omitted is printed as 2, marked default`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-14.1, REQ-MC-12.14 - reading results with gaps

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-14.1 apart from the measurement's figures at a Requirement, the report gives a share, a verdict or a place in the failing amounts to no grid amount its search did not test`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-14.1 the report says each Requirement is the least passing amount found by halving the grid and confirmed on the configured number of amounts above it, and nowhere says that every larger amount passes`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-14.1 at a Requirement one correlation value's search never tested, the report prints under that value the shares of that value's own measurement at the Requirement, over all N Lives, not the other value's shares and not zero`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.14 two tested amounts with untested grid amounts between them are named when a share moves the wrong way between them by more than two standard errors of the difference`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.14 a grid amount the search did not test is in no named pair, though its neighbours were tested`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// End to end on the invented exemplar

[<Fact>]
let ``REQ-MC-12.4 on the invented exemplar, each search whose results, had every grid amount been tested, would pass at every amount above the least that passes gives the same Requirement as testing every grid amount does, and at least one search is such a search`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 on the invented exemplar, each amount a search tests has the same Life-by-Life outcomes and verdict as when every grid amount is tested`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.4 on the invented exemplar, a search with no failing confirmation tests at most one, plus the base-2 logarithm of its grid's size rounded up, plus the confirmation count amounts, where testing every grid amount tests its grid's size`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.6 REQ-MC-12.4 at a Requirement one correlation value's search never tested, all N validation Lives are run under that value and its validation shares are theirs`` () =
    Assert.Fail "placeholder: not yet written"

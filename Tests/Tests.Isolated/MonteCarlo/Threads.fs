module Tests.Isolated.MonteCarlo.Threads

open Xunit

// The Lives at one tested amount simulated in parallel, with nothing observable depending on the number of threads.
// Named from the spec alone (names/f7-names.md).

// =============================================================================
// REQ-MC-13.9 - the same results on any number of threads

[<Fact>]
let ``REQ-MC-13.9 REQ-MC-6.4 on one thread, two threads, eight threads and in a shuffled order, the FI test's results are identical bit for bit, each tested amount's count of Lives, its Life-by-Life outcomes and each set's count of unsettled plans included`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.9 REQ-MC-6.4 the report of the same Run made on one thread, two threads, eight threads and in a shuffled order is the same text, run id, times and thread count aside`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.9 on any number of threads the Lives counted at a tested amount are exactly Lives 1 to the one that, taking them in ascending n, settles its verdict, though later Lives finish first`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.9 REQ-MC-9.2 a Life simulated past the one that decides its amount, with an unsettled plan, adds nothing to the count of unsettled plans`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-13.9 - errors

[<Fact>]
let ``REQ-MC-13.9 a Life past the one that decides its amount that was simulated and returned an error or threw does not fail the Run, and the Run's results are those of the same Run without the error`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.9 where several Lives at one amount fail, some at or before the Life that would decide it and some past it, the Run names the lowest-numbered of them on one thread, two threads, eight threads and in a shuffled order, though a higher one fails first`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.9 REQ-MC-12.4 where Lives fail at an amount only the agreement tests, under both of a candidate's searches, the Run names the same Life on two threads, eight threads and in a shuffled order as on one thread`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-13.9 - the threads kept busy. No timing: each stubbed Life waits until as many Lives as there are threads have started

[<Fact>]
let ``REQ-MC-13.9 with eight threads configured and one search running, eight Lives at one tested amount are in progress at once: Lives that each wait for eight to have started all finish`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.9 with eight threads configured, eight Lives of one measurement are in progress at once: Lives that each wait for eight to have started all finish`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.9 with eight threads configured, eight Projection Lives are in progress at once: Lives that each wait for eight to have started all finish`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.9 never more Lives are in progress at once than the configured threads, though a candidate's two searches run together`` () =
    Assert.Fail "placeholder: not yet written"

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
let ``REQ-MC-13.9 REQ-MC-9.2 the count of unsettled plans is exactly that of the Lives up to and including the one that decides each amount, where Lives simulated past it have unsettled plans too`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-13.9 - errors

[<Fact>]
let ``REQ-MC-13.9 a Life past the one that decides its amount that was simulated and returned an error or threw does not fail the Run, and the Run's results are those of the same Run without the error`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.9 where several Lives at one amount return errors, at least one before its verdict is settled and at least one after, the Run names the lowest-numbered of them on one thread, two threads, eight threads and in a shuffled order, though a higher-numbered one errors first`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.9 REQ-MC-12.4 where Lives return errors at an amount only the agreement tests, in both of a candidate's searches, the Run names, on two threads, eight threads and in a shuffled order, the Life one thread names: the lowest-numbered failing Life of the Available search`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.9 where several Lives of one measurement return errors, the Run names the same Life on two threads, eight threads and in a shuffled order as on one thread`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.9 where several Projection Lives return errors, the Run names the same Life on two threads, eight threads and in a shuffled order as on one thread`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-13.9 - the threads kept busy. No timing: each stubbed Life waits until as many Lives as there are threads have started

[<Fact>]
let ``REQ-MC-13.9 with eight threads configured and one search running, eight Lives at one tested amount are in progress at once: Lives that each wait for eight to have started all finish`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.9 with eight threads configured, eight Lives at an amount the agreement tests are in progress at once: Lives that each wait for eight to have started all finish`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.9 with eight threads configured, eight Lives of one measurement are in progress at once: Lives that each wait for eight to have started all finish`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.9 with eight threads configured, eight Projection Lives are in progress at once: Lives that each wait for eight to have started all finish`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.9 never more Lives are in progress at once than the configured threads, in a candidate's two searches together, its agreement, a measurement or the Projection Lives`` () =
    Assert.Fail "placeholder: not yet written"

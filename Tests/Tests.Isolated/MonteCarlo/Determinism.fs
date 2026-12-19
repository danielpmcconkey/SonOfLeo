module Tests.Isolated.MonteCarlo.Determinism

open Xunit

// Lives are independent

[<Fact>]
let ``REQ-MC-6.4 a Run's results are identical, value for value, whether its Lives are simulated on one thread or on four`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.4 a Run's results are identical, value for value, whether its Lives are simulated in order or in reverse order`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.4 a Run's results are identical, value for value, whether its Lives are simulated one at a time or all in parallel`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.4 a Life simulated alone has the same record as the same Life simulated in parallel beside the Run's other Lives`` () =
    Assert.Fail "placeholder: not yet written"

// Re-running a recorded Run's inputs

[<Fact>]
let ``REQ-MC-13.4 a Run re-run from its recorded inputs under the same model version gives results identical, value for value, to the recorded results`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.4 the same recorded inputs run at two different start instants give identical results, so the day a Run is re-run changes nothing`` () =
    Assert.Fail "placeholder: not yet written"

module Tests.Isolated.MonteCarlo.RandomNumbers

open Xunit

// =============================================================================
// REQ-MC-5.4 seeds and golden draws
// =============================================================================

[<Fact>]
let ``REQ-MC-5.4 a stated set and n give the stated seed`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.4 the seed of Future n is the same whether n is asked for alone or among a thousand other Futures of the set`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.4 a stated seed gives the stated first ten standard normal draws`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.4 a stated seed gives the stated first ten Student-t draws for 5 degrees of freedom`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.4 a stated seed gives the stated first ten Student-t draws for 10 degrees of freedom`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.4 with parameter uncertainty on, a stated seed, stated set expected returns and stated standard deviations give the stated drawn stock and bond expected returns`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.4 the code version names the build's random number generator and its normal and Student-t draw algorithms`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-5.6 disjoint Future sets
// =============================================================================

[<Fact>]
let ``REQ-MC-5.6 no seed is shared between any two of the training, validation and test sets, checked over the first ten thousand Futures of each`` () =
    Assert.Fail "placeholder: not yet written"

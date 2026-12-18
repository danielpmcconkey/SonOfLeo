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
let ``REQ-MC-5.4 a stated seed gives the stated first ten Student-t draws for 5 degrees of freedom and different stated draws for 10`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.4 with parameter uncertainty on a stated seed, set values and standard deviations give the stated stock and bond expected returns`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.4 the code version names the random number generator and the normal and Student-t draw algorithm`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-5.6 disjoint Future sets
// =============================================================================

[<Fact>]
let ``REQ-MC-5.6 the seeds of the first ten thousand Futures of the training, validation and test sets share no value across sets`` () =
    Assert.Fail "placeholder: not yet written"

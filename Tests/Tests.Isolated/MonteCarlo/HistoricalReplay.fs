module Tests.Isolated.MonteCarlo.HistoricalReplay

open Xunit

// =============================================================================
// REQ-MC-5.9 a replay Future read from market history
// =============================================================================

[<Fact>]
let ``REQ-MC-5.9 a replay's first month is the configured start month's history row and each later month the next row`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.9 a replay's stock and bond returns each month are the history's stock and bond total returns`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.9 a replay's cash return each month is the history's bill return, not its inflation plus a real cash spread`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.9 a replay's inflation each month is the history's consumer price change`` () =
    Assert.Fail "placeholder: not yet written"

module Tests.Isolated.MonteCarlo.ReplayLife

// A historical replay Life (REQ-MC-5.9, with REQ-MC-12.7 and REQ-MC-12.10 for the replay Life's own behaviour).
// Placeholders named from the spec alone (slice 10). Each body is written by the slice's test writer.

open Xunit

[<Fact>]
let ``REQ-MC-5.9 a replay Life's stocks and bonds grow in each month by that history month's stock and government bond total returns`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.9 a replay Life's inflation in each month is that history month's change in consumer prices`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.9 a replay Life's household cash earns that history month's Treasury bill return, not inflation plus the real cash spread`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.9 a replay Life's brokerage stock income is the Historical Assumption Set's stock income yield over twelve, the rest of the history's total return being price return`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.9 a replay Life's brokerage bond income is the Historical Assumption Set's bond income yield over twelve, the rest of the history's total return being price return`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 a replay Life carries the starting Life's stock index and Equity Peak at the candidate and moves the index on from there by the history's stock returns`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.7 a replay Life started from a Projection Life's state rescaled to a tested pair holds that pair at the candidate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.10 a replay started from the median Life's own state at the candidate lives the history from exactly that state, not rescaled`` () =
    Assert.Fail "placeholder: not yet written"

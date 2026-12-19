module Tests.Isolated.MonteCarlo.UnitOrder

// The order a Run's units run in (REQ-MC-13.8), and that the order never changes a result (REQ-MC-13.6's
// identity under any order). Named from the spec alone (names/f2-names.md).

open Xunit

[<Fact>]
let ``REQ-MC-13.8 the deciding Assumption Set's units under the first correlation value run before any unit of another set or correlation value`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.8 within the deciding set under the first correlation value, the candidates run every 12th counted from the first, then every 6th not yet run, then every 3rd not yet run, then the rest, each pass in date order`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.8 REQ-MC-12.1 with candidate months configured, coarse to fine counts the configured candidates from the first configured one, not the calendar months between them`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.8 after the deciding set's first correlation value its second runs, then each other Assumption Set in its configured order, each under the first correlation value and then the second`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.8 the sensitivities run after every Assumption Set, in the order scheduled Social Security, the spouse's income, each alternate rules set as configured, parameter uncertainty, each under the first correlation value and then the second`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.8 REQ-MC-13.6 a candidate's measurement unit runs immediately after the later of its two correlation values' candidate units`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.8 REQ-MC-13.6 a set's present-position unit under a correlation value runs after every candidate unit of that set under that value`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.8 every unit of a Run appears in its order exactly once`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-13.8 REQ-MC-13.6 the FI test's results are identical, value for value, whether its units run in REQ-MC-13.8's order or in reverse`` () =
    Assert.Fail "placeholder: not yet written"

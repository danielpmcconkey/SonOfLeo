module Tests.Isolated.MonteCarlo.PathAndPosition

open Xunit

[<Fact>]
let ``REQ-MC-12.5 a position whose available funds equal the Available Requirement and whose countable wealth equals the Total Requirement meets it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.5 a position one cent short of the Available Requirement does not meet it, its countable wealth above the Total Requirement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.5 a position one cent short of the Total Requirement does not meet it, its available funds above the Available Requirement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.5 no position meets an unreachable candidate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.8 a Life crosses at the first candidate whose Requirement its available funds and countable wealth meet`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.8 a Life meeting the Requirement at one candidate and missing it at the next still crosses at the first`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.8 a Life's funds are deflated by its own cumulative inflation, so of two Lives with the same nominal funds only the one with less inflation crosses`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.8 a Life meeting no candidate's Requirement does not cross`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.8 the share crossed by a candidate counts every Life that crossed at or before it, over all N Lives`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.8 the path's crossing shares change when only the deciding set's test-set Lives under the first correlation value change, and not when any other set's Lives change`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.9 the position check names the earliest candidate whose Requirement the Start State's available funds and countable wealth meet`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.9 when the Start State meets no candidate's Requirement the position check names no candidate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.9 the Start State's holdings are compared at every candidate unchanged, with no growth or saving`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.9 an account whose owner reaches 59 and a half between two candidates counts as available funds at the later candidate only`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.9 each account is judged available by its own owner's age at the candidate, the spouse's by the spouse's`` () =
    Assert.Fail "placeholder: not yet written"

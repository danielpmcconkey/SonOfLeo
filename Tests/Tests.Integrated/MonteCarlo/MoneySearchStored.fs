module Tests.Integrated.MonteCarlo.MoneySearchStored

open Tests.Helpers
open Xunit

// The money search's results as stored, re-run and read by progress, when only the tested grid amounts have rows.
// Named from the spec alone (Tests.Isolated/MonteCarlo/names/f6-names.md).

[<Collection("SharedTestData")>]
type MoneySearchStoredTests(_fixture: TestDataFixture) =

    [<Fact>]
    member _.``REQ-MC-12.4 for each candidate, Assumption Set, correlation value and search, a stored Run holds a grid point for every amount that search tested and for no other grid amount`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 REQ-MC-13.4 REQ-MC-12.4 a Run given a confirmation count other than the default, re-run from its stored inputs, tests exactly the amounts the recorded Run tested`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 REQ-MC-12.4 under one correlation value alone, with untested grid amounts above and below it, progress gives as a candidate's Requirement the amount that value's search found, with the shares stored for that amount`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 REQ-MC-12.4 progress lists every tested amount that failed above a tested passing one, and no grid amount without a stored grid point`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 REQ-MC-12.4 once both correlation values are stored but not the measurement, at a Requirement one value's search never tested, progress says that value has no shares there, and gives neither the other value's shares nor shares of zero`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-12.14 REQ-MC-13.7 progress names a wrong-way pair of stored amounts that have untested grid amounts between them`` () =
        Assert.Fail "placeholder: not yet written"

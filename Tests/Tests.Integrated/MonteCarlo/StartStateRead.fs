module Tests.Integrated.MonteCarlo.StartStateRead

open Tests.Helpers
open Xunit

[<Collection("SharedTestData")>]
type StartStateReadTests(fixture: TestDataFixture) =
    do ignore fixture

    [<Fact>]
    member _.``REQ-MC-2.1 the Start State holds every Person with their name and birthdate`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-2.1 the Start State holds every Investment Account active on the as-of date and no account inactive on it`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-2.1 each account's lines are those of its latest snapshot on or before the as-of date, not an earlier snapshot and not one dated after the as-of date`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-2.1 each account carries its tax treatment, its owners and its snapshot's contribution basis`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-2.1 each line carries its Security, its Security's Benchmark, its investment type, its market value and its reported cost basis`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-2.1 a line whose snapshot carries lots carries each lot, and a line whose snapshot has none carries no lots`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-2.1 an active Investment Account with no snapshot on or before the as-of date is in the Start State with a value of zero`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-2.1 each ledger cash account and each ledger liability carries its balance as of the as-of date, excluding entries dated after it`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-2.1 the Start State holds every Property with its use`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-2.1 no Balance Account's balance appears in the Start State`` () =
        Assert.Fail "placeholder: not yet written"

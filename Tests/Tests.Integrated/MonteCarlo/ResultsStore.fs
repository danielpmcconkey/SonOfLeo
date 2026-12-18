namespace Tests.Integrated.MonteCarlo

open Xunit

// The results store uses the results database, not SonOfLeo's, so it has its own collection and
// not the SharedTestData fixture. Form 3: each test owns its transaction and rolls it back.
[<CollectionDefinition("ResultsStore")>]
type ResultsStoreCollection() = class end

[<Collection("ResultsStore")>]
type ResultsStoreTests() =

    // ---- The Run header (REQ-MC-13.2) ----

    [<Fact>]
    member _.``REQ-MC-13.2 a stored Run's start instant reads back as the same instant to the tick`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 a stored Run's as-of date reads back as the date written`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-2.2 REQ-MC-13.2 a stored Start State reads back equal to the one written, every account line, cash balance and liability included`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-2.2 a stored Start State's reported lots read back lot for lot as written`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-2.2 a value absent from the stored Start State reads back absent, not as zero`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-2.2 a Run explained after SonOfLeo's data for its as-of date has changed shows the Start State it stored, not the changed read`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 a stored household configuration reads back equal to the one written, every field included`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 a stored Run's rules data version reads back as the version written`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 each of a Run's two Assumption Sets reads back with its own values, none swapped or merged`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 an Assumption Set rate with more decimal places than a cent reads back with every digit`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 a stored Run's market history file version reads back as the version written`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 the training, validation and test Future sets each read back with the number of Lives written for that set`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 a stored Run's policy reads back with its name and every parameter value written`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 a stored Run's code version reads back as the version written`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 a model version whose major and minor numbers differ reads back with each number in its own place`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 storing a Run whose header lacks any required field is refused and stores no Run`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 two Runs stored one after the other each read back their own header, the first unchanged by the second`` () =
        Assert.Fail "placeholder: not yet written"

    // ---- Life records and aggregates (REQ-MC-11.1) ----

    [<Fact>]
    member _.``REQ-MC-11.1 a stored Projection Life reads back with its available funds, countable wealth and cumulative inflation at every candidate month written`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-11.1 a stored Retirement Life reads back under the Future, policy, Retirement Date and tested pair it was written for`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-11.1 a stored bankrupt Retirement Life reads back bankrupt, with its bankruptcy month and Years Short as written`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-11.1 a stored Retirement Life that was not bankrupt reads back not bankrupt, with no bankruptcy month and no Years Short`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-11.1 a Retirement Life reads back every Forced Equity Sale written and no other, each with its own month and amount`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-11.1 a Retirement Life with no Forced Equity Sale reads back with none`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-11.1 a stored Retirement Life's lowest Funded Ratio and its month read back as written`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-11.1 a stored Stress-free Retirement Life reads back Stress-free`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-11.1 a stored Retirement Life that was not Stress-free reads back not Stress-free`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-11.1 a stored Retirement Life's Portfolio and countable wealth read back for every year end written, in year order`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-11.1 a stored Retirement Life's taxes, healthcare costs and credit received read back for every year written, each against its own year`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-11.1 Life records stored for two Runs each read back under their own Run and not the other's`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-11.1 a Run's aggregates read back with every value written, from a store apart from its Life records, and reading the Life records returns no aggregate`` () =
        Assert.Fail "placeholder: not yet written"

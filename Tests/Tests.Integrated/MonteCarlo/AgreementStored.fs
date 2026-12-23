module Tests.Integrated.MonteCarlo.AgreementStored

open Tests.Helpers
open Xunit

// The agreement of the two correlation values as a stored unit, resumed and read by progress, and stored rows on any
// number of threads. Named from the spec alone (Tests.Isolated/MonteCarlo/names/f7-names.md).

[<Collection("SharedTestData")>]
type AgreementStoredTests(_fixture: TestDataFixture) =

    [<Fact>]
    member _.``REQ-MC-13.6 REQ-MC-12.4 a Run stopped just after an agreement that tested at least one amount holds, beyond its two correlation values' units' grid points, exactly one for each amount and value the agreement tested, and no measurement`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped just before a candidate's agreement unit holds no grid point of an amount only the agreement tests`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after both of a candidate's correlation values' units and before its agreement, resumed by its id, ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside, where the agreement resumes a search`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after a candidate's agreement and before its measurements, resumed by its id, runs no search or agreement Life for that candidate, measures it at the agreed Requirement, and ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 progress counts each candidate's agreement as exactly one unit, remaining until it is stored and done after`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 progress takes a remaining agreement's Lives as the mean of the stored agreements' Lives, where the other kinds' means differ`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 while no agreement is stored, progress takes a remaining agreement's Lives as the mean of every stored unit's`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 REQ-MC-12.4 once a candidate's agreement is stored but not its measurement, progress gives as its Requirement the amount both correlation values passed at, where agreement raised it above both searches' own amounts, with each value's shares those of its own Lives there`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.9 REQ-MC-13.4 a Run re-run on eight threads and on two stores every row, each tested amount's count of Lives included, identical bit for bit to the same Run made on one thread, ids, times and thread count aside`` () =
        Assert.Fail "placeholder: not yet written"

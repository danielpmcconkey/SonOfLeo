module Tests.Integrated.MonteCarlo.MonteCarloResume

// Save as you go, resume and progress (REQ-MC-13.6, 13.7), on a Run made through the command line against the
// SonOfLeo test database and the throwaway results database. A Run is interrupted after k units by a test seam that
// stops the Run, not by a test-only database object; resumed by its id; and compared, every stored row and the
// report with ids and times masked, with the same Run uninterrupted. Named from the spec alone (names/f2-names.md).

open Tests.Helpers
open Xunit

[<Collection("SharedTestData")>]
type MonteCarloResumeTests(fixture: TestDataFixture) =

    // REQ-MC-13.6 — save as you go and resume

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after its header and before its first unit is stored, resumed by its id, ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after its first unit is stored, resumed by its id, ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after a unit in the middle of its order, resumed by its id, ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after its last unit is stored but before it is marked complete, resumed by its id, ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after k units holds in the results database the results of exactly those k units and of no later unit`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after its first unit holds results for exactly one candidate under one Assumption Set and correlation value`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.6 a Run resumed after k units were stored runs exactly the units not stored, none of the k again`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.6 a resumed Run keeps the id it was started with, and the resume stores no second Run`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.6 a Run's header reads incomplete after every stored unit before its last, and complete once its last unit is stored`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped before it is complete has written no report`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.6 a resume under a code version other than the stored Run's is refused, simulating nothing and storing nothing`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.6 a resume whose stored inputs no longer match the fingerprint its header recorded is refused, simulating nothing and storing nothing`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.6 a resume reads nothing from SonOfLeo: SonOfLeo's data changed after the stop leaves the resumed Run identical to the same Run uninterrupted`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.6 a Run stopped after a set's first unit has stored that set's Projected Split`` () =
        Assert.Fail "placeholder: not yet written"

    // REQ-MC-13.7 — progress

    [<Fact>]
    member _.``REQ-MC-13.7 progress on a Run stopped after k units reports k units done and the Run's other units remaining`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 progress reports the hours left as the remaining units' Lives at the seconds per Life the stored units took`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 progress reports, for each candidate finished under a set and correlation value, its Available and Total Requirements, the bankruptcy and Stress-free shares at them, and every failing grid amount above a passing one`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 progress reports a finished candidate that does not pass at the ceiling under a correlation value as unreachable`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 progress reports no Requirement or shares for a candidate none of whose units is stored`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 progress reports each set's Projected Split once that set's first unit is stored`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 every figure progress reports is marked provisional`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 under one correlation value alone, progress gives as a candidate's Requirement that value's least grid amount at and above which every grid amount passes`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 under one correlation value alone, progress gives a candidate's shares as those of its grid point's Lives, a point decided early counting only the Lives it ran`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 once both correlation values are stored for a candidate, progress gives as its Requirement the larger of the two values' least passing amounts`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 once a candidate's measurement is stored, progress gives as its shares the measurement's`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 progress --json writes JSON holding the same units, hours left, figures and provisional marks as the printed progress`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 progress leaves every row of the results database as it was`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 progress read while a Run is running reports the units it has stored so far`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.7 a Run whose progress is read while it runs ends with stored rows and a report identical to the same Run never read`` () =
        Assert.Fail "placeholder: not yet written"

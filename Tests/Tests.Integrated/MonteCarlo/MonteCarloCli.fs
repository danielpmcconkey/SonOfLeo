module Tests.Integrated.MonteCarlo.MonteCarloCli

open Tests.Helpers
open Xunit

[<Collection("SharedTestData")>]
type MonteCarloCliTests(fixture: TestDataFixture) =

    // The Run's header

    [<Fact>]
    member _.``REQ-MC-13.2 a Run records a start instant no earlier than the command's invocation and no later than its exit`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 a Run given an as-of date records that date, not today, as its as-of date`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 a Run given no as-of date records today in the configured time zone as its as-of date`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-2.2 REQ-MC-13.2 the Start State stored with a Run equals the Start State read from SonOfLeo for its as-of date, every Person, account, line and balance`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-2.2 the stored Start State keeps, as read, an account the Run left out of the Portfolio because neither Person owns it`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 the household configuration stored with a Run equals, value for value, the configuration file it read`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-4.4 REQ-MC-13.2 a Run records the version its rules file states, and a rules file stating another version records that other version`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-4.4 a Run given an alternate rules set records that set's version beside the current rules set's version`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 a Run records each Assumption Set it used with every value it carried, filled values marked as filled`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-5.9 REQ-MC-13.2 a Run records the market history file's version, and a changed market history file records a different version`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 a Run records each Future set it simulated with the configured number of Lives in it`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-9.1 REQ-MC-13.2 a Run records its policy's name and version and every parameter the configuration gave it`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 a Run records the code version of the build that ran it`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.2 a Run records the model version's major and minor numbers`` () =
        Assert.Fail "placeholder: not yet written"

    // Rules data without a version

    [<Fact>]
    member _.``REQ-MC-4.4 a rules file that states no version fails the Run before any Life is simulated, naming the file, and stores no Life`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-4.4 an alternate rules file that states no version fails the Run before any Life is simulated, naming that file`` () =
        Assert.Fail "placeholder: not yet written"

    // Failures reached through the Run's validation

    [<Fact>]
    member _.``REQ-MC-12.6 a configuration giving 999 Lives per Future set fails the Run before any Life is simulated, naming the number, and stores no Life`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-7.7 a configuration naming a state the rules data does not carry fails the Run before any Life is simulated, naming the state`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-5.1 a configuration whose inflation rate at the as-of date is -100 percent or below fails the Run before any Life is simulated, naming the rate`` () =
        Assert.Fail "placeholder: not yet written"

    // Where each Life's record is kept

    [<Fact>]
    member _.``REQ-MC-11.1 after a Run the results database holds a record for each Life the Run simulated, in every Future set the report draws on`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-11.1 the aggregates a Run stores equal the aggregates recomputed from the Life records it stored`` () =
        Assert.Fail "placeholder: not yet written"

    // Explaining a Run, and re-running it

    [<Fact>]
    member _.``REQ-MC-2.2 a stored Run is explained with SonOfLeo's database unreachable, showing the Start State it stored`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.4 re-running a recorded Run from its stored inputs gives every Life record and aggregate identical to the recorded Run's`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-2.2 REQ-MC-13.4 re-running a recorded Run after SonOfLeo's data for its as-of date has changed reproduces its results exactly`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.4 re-running a recorded Run after its household configuration file has changed on disk reproduces its results exactly`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-13.4 re-running a recorded Run after its rules file has changed on disk reproduces its results exactly`` () =
        Assert.Fail "placeholder: not yet written"

    [<Fact>]
    member _.``REQ-MC-5.9 REQ-MC-13.4 re-running a recorded Run after the market history file has changed on disk reproduces its results exactly`` () =
        Assert.Fail "placeholder: not yet written"

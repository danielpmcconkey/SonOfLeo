module Tests.Isolated.MonteCarlo.HouseholdConfiguration

open Xunit

[<Fact>]
let ``REQ-MC-3.1 the exemplar household configuration is accepted with no error`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.1 for each of the primary Person, the spouse, the Horizon age and the number of Lives, a configuration missing that required item fails the Run before any Life is simulated with an error naming the missing item`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-3.13 a Floor Line missing its monthly amount fails the Run before any Life is simulated with an error naming that Floor Line's amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.1 a configuration carrying an unrecognised top-level item fails the Run before any Life is simulated with an error naming that item`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.1 a configuration carrying an unrecognised item nested inside a Floor Line fails the Run before any Life is simulated with an error naming that item`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.2 the primary Person and the spouse are the Start State Persons whose names the configuration gives`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.2 a primary Person name that matches no Person in the Start State fails the Run before any Life is simulated with an error naming that name`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.2 a spouse name that matches no Person in the Start State fails the Run before any Life is simulated with an error naming that name`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.2 the primary Person's and the spouse's birthdates in the Run are their Start State birthdates`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-3.2 a configuration giving a birthdate for the primary Person fails the Run as an unrecognised item naming the birthdate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.21 with none of the three given, the rental's suspended losses, the capital loss carryforward and the HSA's unreimbursed qualified expenses at the Retirement Date are each zero`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.21 for each of the rental's suspended losses, the capital loss carryforward and the HSA's unreimbursed qualified expenses, the amount the configuration gives is that item's amount at the Retirement Date and the other two stay zero`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 for each configured policy and test parameter without a default, the value the Run uses is the value the configuration gives, and changing it in the configuration changes the value used`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-3.22 for each policy and test parameter without a default, a configuration omitting it fails the Run before any Life is simulated with an error naming the parameter`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 the configured number of Lives is the number of Lives in each Future set`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 with no medical trend given, the medical trend over consumer prices is the rules data's Part B trend`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 a given medical trend replaces the rules data's Part B trend`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 with no chained-CPI gap given, the gap is 0.2 percentage points a year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 with no as-of inflation rate given, the inflation rate at the as-of date is the 12-month CPI-U change of the latest month in the market history before the as-of date's month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 a given as-of inflation rate replaces the market-history default`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 with no fat-tail degrees of freedom given, the degrees of freedom are 5`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 a fat-tail degrees of freedom of exactly 2 fails the Run before any Life is simulated with an error naming the degrees of freedom`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 a fat-tail degrees of freedom below 2 fails the Run before any Life is simulated with an error naming the degrees of freedom`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 a fat-tail degrees of freedom of 3 is accepted and is the value used`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 with no real-wage differential given, the real-wage differential is the rules data's`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 a given real-wage differential overrides the rules data's`` () =
    Assert.Fail "placeholder: not yet written"

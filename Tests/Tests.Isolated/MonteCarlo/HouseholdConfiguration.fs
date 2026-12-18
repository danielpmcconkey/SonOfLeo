module Tests.Isolated.MonteCarlo.HouseholdConfiguration

open Xunit

[<Fact>]
let ``REQ-MC-3.1 the exemplar household configuration is accepted, and every item the Run uses is the exemplar's value for it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.1 for each required item of the household configuration, a configuration missing it fails the Run before any Life is simulated with an error naming that item`` () =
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
let ``REQ-MC-3.1 REQ-MC-3.2 a configuration giving a birthdate for the primary Person fails the Run before any Life is simulated as an unrecognised item naming the birthdate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.21 with none of the three given, the rental's suspended losses, the capital loss carryforward and the HSA's unreimbursed qualified expenses at the Retirement Date are each zero`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.21 for each of the rental's suspended losses, the capital loss carryforward and the HSA's unreimbursed qualified expenses, the amount the configuration gives is that item's amount at the Retirement Date and the other two stay zero`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 for each item without a default (the FI test's thresholds, the two stock-bond correlations, the deciding Assumption Set, the policy's parameters, the search range, the grid's step and ceiling, the replay start months and minimum window, the Funded Ratio's real discount rate and tax rate on withdrawal, the take-home rate, the parameter-uncertainty standard deviations, the drawdown depth, the Funded Ratio minimum K, the cash and bond buckets' years, the ACA cap's margin, the bracket the bracket fill reaches, the HSA coverage tier, the primary Person's service start date and the age-21 benchmark marketplace premium), the value the Run uses is the configured value, and changing it in the configuration changes the value used`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-3.22 for each item without a default (the FI test's thresholds, the two stock-bond correlations, the deciding Assumption Set, the policy's parameters, the search range, the grid's step and ceiling, the replay start months and minimum window, the Funded Ratio's real discount rate and tax rate on withdrawal, the take-home rate, the parameter-uncertainty standard deviations, the drawdown depth, the Funded Ratio minimum K, the cash and bond buckets' years, the ACA cap's margin, the bracket the bracket fill reaches, the HSA coverage tier, the primary Person's service start date and the age-21 benchmark marketplace premium), a configuration omitting it fails the Run before any Life is simulated with an error naming that item`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 the configured number of Lives is the number of Lives in each Future set`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 with no medical trend given, the medical trend over consumer prices is the rules data's Part B trend`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 a given medical trend is the value used, replacing the rules data's Part B trend`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 with no chained-CPI gap given, the gap is 0.2 percentage points a year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 a given chained-CPI gap is the value used, replacing the 0.2 percentage-point default`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-3.22 a configuration giving no inflation rate at the as-of date fails the Run before any Life is simulated with an error naming that item`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 the given inflation rate at the as-of date is the value used, and changing it in the configuration changes the value used`` () =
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
let ``REQ-MC-3.22 a fat-tail degrees of freedom just above 2 (such as 2.5) is accepted and is the value used`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 with no real-wage differential given, the real-wage differential is the rules data's`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.22 a given real-wage differential is the value used, replacing the rules data's`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.3 REQ-MC-3.22 the configured age-21 benchmark marketplace premium is in the as-of date's dollars, grown by the Life's inflation from the as-of date`` () =
    Assert.Fail "placeholder: not yet written"

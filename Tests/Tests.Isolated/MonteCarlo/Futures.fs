module Tests.Isolated.MonteCarlo.Futures

open Xunit

// =============================================================================
// REQ-MC-5.1 the four monthly series
// =============================================================================

[<Fact>]
let ``REQ-MC-5.1 a Future has one stock, bond, cash and inflation return for each month from the as-of month to the horizon`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.1 a month's stock and bond returns are e to that month's drawn log return, less one`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.1 a month's inflation is the monthly mean plus persistence times the previous month's deviation from the mean, plus that month's shock`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.1 the deviation before the first month is the configured as-of inflation less the expected rate, both converted to monthly rates`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.1 with as-of inflation equal to the expected rate the first month's inflation is the monthly mean plus its shock`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.1 a month's cash return is that month's inflation plus the set's monthly real cash spread`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-5.2 the Assumption Set
// =============================================================================

[<Fact>]
let ``REQ-MC-5.2 each exemplar Assumption Set names its stated source and that source's stated publication date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.2 each exemplar Assumption Set gives every listed parameter, and each stock and bond expected return states whether it is geometric or arithmetic`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.2 an Assumption Set missing a listed parameter fails, naming the set and the parameter`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.2 the real cash spread is the set's expected cash return less its expected inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.2 a value filled from another set is marked filled and names that set`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.2 a value filled from an outside source is marked filled and names that source`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.2 a value the source publishes is not marked filled`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.2 REQ-MC-5.8 a stock-bond override that leaves the correlations not positive semidefinite fails the Run before any Life is simulated, naming the set and the override`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.2 a set whose own correlations are not positive semidefinite fails the Run before any Life is simulated, naming the set`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.2 REQ-MC-5.8 a stock-bond override that leaves the correlations positive semidefinite but singular lets the Run proceed to generate Futures`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-5.3 annual to monthly
// =============================================================================

[<Fact>]
let ``REQ-MC-5.3 an arithmetic mean A and volatility sigma give annual log variance s^2 = ln(1 + sigma^2 over (1 + A)^2) and log mean ln(1 + A) less half of s^2`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 a stated geometric mean and volatility solve to the stated arithmetic mean and log variance within 1e-12`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 the geometric solve iterates until A and s^2 each change by less than 1e-12, and the result satisfies both equations`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 a geometric mean G gives annual log mean ln(1 + G)`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 the monthly log mean and log variance are the annual ones divided by 12`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 inflation's monthly deviation variance is the annual variance divided by (12 plus twice the sum for k 1 to 11 of (12 - k) times persistence to the k)`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 inflation's monthly shock variance is the deviation variance times one less persistence squared`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 with zero persistence inflation's monthly deviation and shock variances both equal the annual variance over 12`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 expected inflation and the real cash spread become monthly as (1 + r) to the 1 over 12, less one`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 an income yield becomes monthly as the annual yield divided by 12`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-5.3 measured within four standard errors
// =============================================================================

[<Fact>]
let ``REQ-MC-5.3 stock monthly log returns measure the asked monthly log mean and log variance within four standard errors`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 bond monthly log returns measure the asked monthly log mean and log variance within four standard errors`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 monthly inflation measures the asked monthly mean and deviation variance within four standard errors`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 the sum of each year's twelve monthly inflation rates measures the set's annual inflation variance within four standard errors`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 monthly cash returns measure the monthly inflation mean plus the monthly real cash spread, and inflation's monthly variance, within four standard errors`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 REQ-MC-5.8 under each configured stock-bond value, the stock-bond draws measure that value and the stock-inflation and bond-inflation draws measure the set's own correlations, within four standard errors`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 REQ-MC-5.8 without an override, the stock-bond, stock-inflation and bond-inflation draws measure the set's own correlations within four standard errors`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 with fat tails on, each series' monthly log mean and log variance and its pairwise correlations measure the Assumption Set's monthly values within four standard errors`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.3 with parameter uncertainty on, the drawn stock and bond expected returns across Futures measure the set's values and the configured standard deviations within four standard errors`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-5.4 and REQ-MC-5.5 one Future whatever else is generated
// =============================================================================

[<Fact>]
let ``REQ-MC-5.4 a stated set, n and Assumption Set give the stated first twelve months of the four series`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.4 Future n of a set is identical when generated alone, after other Futures, or within a larger set`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.4 with parameter uncertainty on and zero volatility, every month's stock and bond return is the monthly form of that Future's one drawn expected return`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.5 Future n's cumulative inflation, stock index and Equity Peak are identical when generated alone, after other Futures, or within a larger set`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.5 a Future's cumulative inflation in each month is the product of one plus each month's inflation up to and including it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.5 a Future's stock index is 1 at the as-of month and each later month is the previous month's index times one plus that month's stock return`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.5 a Future's Equity Peak in each month is the highest stock index reached up to and including that month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.5 a Future whose stock returns are all negative has an Equity Peak of 1 in every month`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-5.8 the stock-bond override
// =============================================================================

[<Fact>]
let ``REQ-MC-5.8 a stock-bond override replaces the set's stock-bond correlation and leaves its stock-inflation and bond-inflation correlations`` () =
    Assert.Fail "placeholder: not yet written"

module Tests.Isolated.MonteCarlo.SocialSecurity

open Xunit

// =============================================================================
// REQ-MC-3.19 — the earnings record
// =============================================================================

[<Fact>]
let ``REQ-MC-3.19 with no configured level the primary Person's earnings for the as-of year and each later year before the Retirement Date's year are each year's wage base`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.19 a configured level in today's dollars gives each pre-retirement year's earnings as that amount grown from the as-of date by the Life's wage index`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.19 a configured level whose wage-indexed amount exceeds the year's wage base gives earnings equal to that wage base`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.19 a configured level of the wage base gives each pre-retirement year's earnings as that year's wage base, the same as no configured level`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.19 the primary Person's configured earnings for years before the as-of year enter the record unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.19 REQ-MC-7.10 earnings for the Retirement Date's year equal the REQ-MC-7.10 wages paid before the Retirement Date: base salary less pre-tax plan and HSA contributions plus bonus and vesting proceeds`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.19 REQ-MC-7.10 while the Retirement Date's year wages are below the wage base, raising the pre-tax deferral percentage lowers that year's earnings by exactly the extra deferral`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.19 REQ-MC-7.10 earnings for the Retirement Date's year that exceed that year's wage base are recorded as the wage base`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.19 REQ-MC-7.10 a Retirement Date of January 1 records zero earnings for its year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.19 REQ-MC-7.10 when the Retirement Date falls in the as-of year that year's earnings are the wages before the Retirement Date, not the configured level`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.19 the primary Person's earnings are zero for every year after the Retirement Date's year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.19 the spouse's record is used exactly as configured, with zero earnings for the as-of year and every later year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.19 REQ-MC-3.1 a primary Person's configured earnings entry for the as-of year fails the Run before any Life is simulated, naming that entry`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.19 REQ-MC-3.1 a primary Person's configured earnings entry for a year after the as-of year fails the Run before any Life is simulated, naming that entry`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-3.20 — when a benefit begins
// =============================================================================

[<Fact>]
let ``REQ-MC-3.20 REQ-MC-6.5 a claiming age before full retirement age starts the benefit in the month after the birthday month for a Person born on the 3rd or later`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.20 REQ-MC-6.5 a claiming age before full retirement age starts the benefit in the birthday month for a Person born on the 1st or 2nd`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.20 REQ-MC-6.5 a claiming age at or after full retirement age starts the benefit in the birthday month for a Person born on the 2nd or later`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.20 REQ-MC-6.5 a claiming age at or after full retirement age starts the benefit in the month before the birthday month for a Person born on the 1st`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.20 REQ-MC-6.5 a Person born on January 1 claiming at full retirement age starts in the month the previous birth year's full retirement age gives`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.20 REQ-MC-6.5 two Persons with different claiming ages and birth months each start their benefit in the month their own age and birthdate give, not the other's`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.20 a Person with no earnings record receives only the spousal benefit, with no own benefit at any age`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-7.2 — the benefit amount
// =============================================================================

[<Fact>]
let ``REQ-MC-7.2 REQ-MC-3.20 a Person receives no Social Security in the month before the start month and receives it in the start month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 earnings before the indexing year are multiplied by the indexing year's wage index over their own year's, and later years count at face value`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 REQ-MC-4.2 for an indexing year after 2025 earnings are indexed by the Life's projected wage index, so a Future with higher inflation gives a higher primary insurance amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 average indexed monthly earnings are the highest 35 indexed years over 420 rounded down to the dollar, missing years counting as zero`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 the primary insurance amount is 90, 32 and 15 percent across the eligibility year's bend points, rounded down to $0.10`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 a worker claiming at full retirement age receives the unreduced primary insurance amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 a worker claiming 36 months before full retirement age receives the primary insurance amount reduced by 20 percent`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 each early month beyond 36 reduces the worker's benefit by a further 5/12 of 1 percent`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 each month a worker delays claiming past full retirement age, up to 70, adds 2/3 of 1 percent of the primary insurance amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 the monthly benefit is rounded down to the dollar after reductions`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 cost-of-living increases apply to the primary insurance amount from December of the eligibility year, before the benefit is claimed`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 each cost-of-living increase is the Life's inflation over the twelve months to September rounded to 0.1 percent, paid from the following January`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 a Life whose prices fall over the twelve months to September gives no cost-of-living change`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 a spouse with no record claiming at full retirement age receives half the worker's primary insurance amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 a spousal benefit begins in the month the worker's own benefit begins when the spouse's claiming month comes first`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 a spousal benefit claimed 36 months before the spouse's full retirement age is reduced by 25 percent`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 each early month of a spousal benefit beyond 36 reduces it by a further 5/12 of 1 percent`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 a spousal benefit claimed after the spouse's full retirement age is half the worker's primary insurance amount with no delayed credit`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 a Person entitled to both who claims own early receives own plus the reduced excess, which is below the larger of own and spousal`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.2 a Person entitled to both whose delayed own benefit is below the spousal benefit receives the spousal benefit, which is below own plus the excess`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-7.3 — payable benefits
// =============================================================================

[<Fact>]
let ``REQ-MC-7.3 a benefit in a year before 2034 is paid at the full scheduled amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.3 a benefit in 2034 is paid at 83 percent of the scheduled amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.3 a benefit in a year between listed years is paid at the linearly interpolated fraction, 82.64 percent in 2037`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.3 a benefit in a year after 2100 is paid at 65 percent of the scheduled amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.3 a Life records each month's scheduled benefit beside its payable benefit, the scheduled amount undivided by the payable fraction`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.3 the FI test counts payable benefits, so a Life that passes on scheduled benefits but not on payable ones fails`` () =
    Assert.Fail "placeholder: not yet written"

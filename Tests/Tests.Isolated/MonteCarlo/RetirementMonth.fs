module Tests.Isolated.MonteCarlo.RetirementMonth

open Xunit

// The retirement month (slice 8): what each step of a month does after, and before, the Retirement Date.
// The order of the steps is REQ-MC-7.1's, tested on the whole Life in slice 10.

[<Fact>]
let ``REQ-MC-3.12 outside the spouse-income sensitivity a configured spouse income stream adds nothing to household cash in any month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.12 outside the spouse-income sensitivity a configured spouse income stream leaves the year's Net Need and taxed income unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.12 REQ-MC-3.4 in the spouse-income sensitivity the spouse's income is paid to household cash in each month from the Retirement Date's month to its end month inclusive, and in no other month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.12 in the spouse-income sensitivity a fixed spouse income is paid at its configured amount in every month whatever the Life's inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.12 REQ-MC-3.3 in the spouse-income sensitivity a price-indexed spouse income is paid at its configured amount compounded by the Life's monthly inflation from the as-of date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.12 in the spouse-income sensitivity the year's Net Need is the baseline Net Need less the year's spouse income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.12 in the spouse-income sensitivity the year's spouse income is taxed as wages, raising the year's ordinary income by its amount and leaving net investment income unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.14 a Lump Sum's charge in its month is its today's-dollar amount grown by the Life's inflation from the as-of date to that month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.14 before the Retirement Date a Portfolio Lump Sum is paid in its month by selling brokerage holdings worth its amount, no other account drawn`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.14 before the Retirement Date a Portfolio Lump Sum larger than the brokerage empties the brokerage, draws neither household cash nor any other account, and does not make the Life bankrupt`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.14 before the Retirement Date an Earnings Lump Sum sells nothing and leaves every Portfolio balance unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.14 before the Retirement Date selling appreciated brokerage holdings for a Portfolio Lump Sum adds no tax to any required outflow`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.14 REQ-MC-7.10 a gain realised selling brokerage holdings for a Portfolio Lump Sum before the Retirement Date, in the Retirement Date's year, is not in that year's taxed income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.14 from the Retirement Date an Earnings Lump Sum is a required outflow of its month at the same amount as a Portfolio Lump Sum`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.14 an Earnings Lump Sum in the Retirement Date's own month is a required outflow of that month at the same amount as a Portfolio Lump Sum`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.14 a Lump Sum in a year leaves that year's Net Need unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.14 a Lump Sum leaves every bucket's target size unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact(Skip = "carried to slice 10: the Funded Ratio and its present value are the Retirement Life's (slice 10)")>]
let ``REQ-MC-3.14 a Lump Sum still to come adds the present value of its inflated amount in its month to the Funded Ratio's present value, and a Lump Sum already paid adds nothing`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.4 a brokerage stock or bond holding before the Retirement Date ends the month at its value grown by the month's total return, the income yield not added on top`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.4 before the Retirement Date a brokerage holding's month's income, its value times the asset class's monthly income yield, raises its cost basis by that amount and leaves household cash unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.4 from the Retirement Date a brokerage holding ends the month at its value grown by the price return alone, the total return less the monthly income yield`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.4 from the Retirement Date a brokerage holding's month's income, its value times the asset class's monthly income yield, is paid to household cash and leaves its cost basis unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.4 brokerage stock income from the Retirement Date counts in its year's taxed income as qualified dividends, not ordinary income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.4 brokerage bond income from the Retirement Date counts in its year's taxed income as ordinary income, not as qualified dividends`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.4 brokerage income paid to household cash in a month funds that month's outflows before any account is drawn`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.4 household cash outside tax-advantaged accounts earns the month's cash return on its balance, paid into household cash`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.4 the cash return household cash earns from the Retirement Date counts in its year's taxed income as ordinary interest, not as qualified dividends`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.4 a holding in a tax-deferred, Roth or HSA account grows by the month's total return and pays nothing to household cash`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.4 the returns of holdings in tax-deferred, Roth and HSA accounts add nothing to the year's taxed income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.4 brokerage income and cash interest before the Retirement Date add no tax to any month's required outflows`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.5 a fixed nominal Floor Line charges its configured amount in every month, whatever the Life's inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.5 a price-indexed Floor Line's charge in a month is its configured amount compounded by each month's inflation of the Future from the as-of date to that month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.6 a month's required outflows after the Retirement Date are the sum of the Floor Lines due, the Lump Sums, the healthcare premiums net of the month's credit share, the out-of-pocket costs and the month's tax instalment`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.6 the Retirement Date's own month's required outflows are the full post-retirement sum: Floor Lines due, Lump Sums, healthcare and its tax instalment`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.6 before the Retirement Date a month's required outflows are its Portfolio Lump Sums alone: no Floor Line, healthcare cost or tax is charged to the Portfolio`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.6 a month before the Retirement Date with no Portfolio Lump Sum has no required outflow and draws nothing from the Portfolio`` () =
    Assert.Fail "placeholder: not yet written"

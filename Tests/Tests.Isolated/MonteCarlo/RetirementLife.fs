module Tests.Isolated.MonteCarlo.RetirementLife

// A Retirement Life's course, order, Future, purity and records (REQ-MC-5.5, 6.2, 6.3, 7.1, 9.1, 11.1, 11.2).
// Placeholders named from the spec alone (slice 10). Each body is written by the slice's test writer.

open Xunit

[<Fact>]
let ``REQ-MC-6.2 a Retirement Life on Future n starts from Projection Life n's state at the Retirement Date, not another Life's of the same set`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 a Retirement Life that is never bankrupt steps through the last month that begins before the Horizon birthday and no further`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 when the Horizon birthday falls on the 1st of a month, the Life's last month is the month before`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.2 a Retirement Life steps no month after the month it becomes bankrupt`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.1 a month's growth applies to the holdings as they stood at the month's start, before that month's contributions, income or withdrawals`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.1 before the Retirement Date, a month's salary contribution arrives after that month's growth and earns no return in that month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.1 before the Retirement Date, a month's bonus and vesting proceeds arrive after that month's growth and earn no return in that month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.1 income received in a month is in household cash before that month's outflows are funded, so it funds them before any withdrawal`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.1 a required minimum distribution topped up in December counts toward the cash bucket that December's refill fills`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.1 the tax on December's required minimum distribution top-up is settled in that December, not the next year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.1 the tax on the gains of December's refill brokerage sale is settled in that December, not the next year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.1 a Retirement Date of December 1 settles that year's taxes in its own month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.1 in the Retirement Date's month the Roth employer plan rolled into the Roth IRA carries its balance after that month's growth`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.1 in the Retirement Date's month the buckets are arranged from the holdings after that month's growth and before its outflows are funded`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.1 REQ-MC-10.3 the Retirement Date's month's first plan counts the bucket arrangement's brokerage gains as year-to-date income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.1 each January after the Retirement Date's year, the year's plan is made from the holdings after January's growth`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.1 a Retirement Date in January makes one plan for that year, not two`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.5 a Retirement Life on Future n lives the same returns, inflation and stock index as Projection Life n in every month from the Retirement Date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.5 two Retirement Lives on Future n with different Retirement Dates live the same returns, inflation, stock index and Equity Peak in every month both live`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.5 two Retirement Lives on Future n under different policies live the same returns, inflation, stock index and Equity Peak in every month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.5 two Lives on Future n under different rules sets live the same returns, inflation, stock index and Equity Peak in every month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-5.5 a Retirement Life's Equity Peak in its first month is the highest the stock index reached in Projection Life n from the as-of date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.3 simulating the same Retirement Life twice gives identical records`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.3 simulating the same Projection Life twice gives identical records`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.3 a Retirement Life simulated after other Lives with different Futures, policies and tested pairs gives the records it gives simulated first`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.1 a Retirement Life records the name, version and parameters of the policy it ran under`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.1 a Retirement Life given a policy other than the baseline makes that policy's withdrawals in each month, not the baseline's`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a Projection Life records its available funds, countable wealth and cumulative inflation at the first of each candidate month and at no other month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a Projection Life's recorded available funds at a candidate judge each account by its owner's age at that candidate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a Projection Life's recorded countable wealth leaves out the HSA`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a Retirement Life that cannot meet a month's required outflows from permitted withdrawals records itself bankrupt in that month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a Retirement Life that can pay a December's other outflows but not that December's tax true-up is bankrupt in that December`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a bankrupt Life nine months before a Horizon birthday on the 1st records Years Short of 0.8, rounded half up from 0.75`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a Retirement Life that reaches the Horizon records not bankrupt and Years Short of zero`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 equity reduced, net of equity bought, to fund outflows in a month after the Retirement Date's month with Drawdown deeper than the configured depth is recorded as a Forced Equity Sale of that month and net amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 equity reduced, net of equity bought, to fund outflows in the Retirement Date's own month with Drawdown deeper than the configured depth is recorded as a Forced Equity Sale of that month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 equity sold to fund outflows with Drawdown exactly at the configured depth is not a Forced Equity Sale`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 equity sold to fund outflows while the stock index is at its Equity Peak is not a Forced Equity Sale`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 equity bought in a month to at least the value of equity sold is not a Forced Equity Sale, however deep the Drawdown`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 Forced Equity Sales in two months are each recorded with their own month and amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a Retirement Life records the lowest of its month-end Funded Ratios and the month it occurred`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 when two months tie for a Retirement Life's lowest Funded Ratio, the earlier month is recorded`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a Life not bankrupt, with no Forced Equity Sale and Funded Ratio never below K, is Stress-free`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a Life whose lowest Funded Ratio equals K, and otherwise Stress-free, is Stress-free`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a Life whose Funded Ratio falls below K at one month's end only is not Stress-free`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a Funded Ratio below K at the end of the Retirement Date's month makes the Life not Stress-free`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a Life with one Forced Equity Sale, otherwise Stress-free, is not Stress-free`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a bankrupt Life whose Funded Ratio was never below K is not Stress-free`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a Retirement Life records the Portfolio and countable wealth at each year end it lives through, countable wealth being the Portfolio less the HSA`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a Retirement Life that ends before a year's December records no year-end Portfolio or countable wealth for that year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 a Retirement Life records each year's taxes, healthcare costs and premium tax credit received`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.2 each year end's Portfolio and countable wealth are recorded in nominal dollars beside the Life's cumulative inflation at that year end`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.2 a year's taxes, healthcare costs and credit are recorded in nominal dollars with that year end's cumulative inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.2 two Lives with the same holdings at a year end but different cumulative inflation record the same nominal values and different cumulative inflation`` () =
    Assert.Fail "placeholder: not yet written"

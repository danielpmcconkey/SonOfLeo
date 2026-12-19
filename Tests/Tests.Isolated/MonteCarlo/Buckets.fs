module Tests.Isolated.MonteCarlo.Buckets

open Xunit

[<Fact>]
let ``REQ-MC-10.1 at the Retirement Date the cash bucket's target is the configured cash years times the year's need`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.1 at the Retirement Date the bond bucket's target is the configured bond years times the year's need`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.1 stocks hold the Portfolio less the HSA, the cash bucket and the bond bucket`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.1 the HSA's balance is in no bucket and is left unchanged by the arrangement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.1 the year's need is the Net Need of the twelve months from the arrangement's month times one plus the configured withdrawal tax rate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.1 the year's need takes Floor Lines at the arrangement month's level with no inflation over the twelve months`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.1 the year's need takes healthcare at full premium with no premium tax credit`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.1 the year's need takes healthcare at the arrangement or refill month's premiums, costs and coverage for all twelve months, with no medical trend and no change of coverage within them`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.1 Social Security beginning within the twelve months reduces the year's need by the benefit for only the months it is paid`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.1 rent ending within the twelve months reduces the year's need only for the months it is received`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.1 a year whose rent and Social Security exceed its Floor Lines and healthcare has a year's need of zero and zero cash and bond targets`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.1 at a December refill the targets are recomputed from the Net Need of the next January to December`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.1 the targets are household totals: cash and bonds summed across accounts equal the targets whatever their split`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.2 the cash and bond buckets are placed in the rule-of-55 employer plan before any other tax-deferred account`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.2 what the rule-of-55 employer plan cannot hold of the cash and bond buckets goes to other tax-deferred accounts before the brokerage`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.2 with no employer plan available under the rule of 55, the cash and bond buckets go to the tax-deferred accounts first`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.2 the brokerage's cash and bonds equal the part of the buckets the tax-deferred accounts cannot hold`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.2 the arrangement leaves every Roth account's balance unchanged and held entirely in stocks`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.2 the brokerage's bonds and cash at the Retirement Date are kept and count toward the targets, reducing what the tax-deferred accounts hold by the same amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.2 brokerage bonds above the bond target at the Retirement Date are kept, not sold, and the tax-deferred accounts hold no bonds`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.3 the arrangement's exchanges inside tax-deferred accounts add nothing to the year's taxable or ACA income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.3 where the tax-deferred accounts cannot hold the buckets, the brokerage sells stocks for the rest and the realised gain is taxable income of the year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.3 REQ-MC-9.7 a brokerage sale for the arrangement is limited to the ACA cap less the year-to-date income, the rest of the targets left unfilled`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.3 REQ-MC-9.2 the first plan counts the arrangement's realised gains as year-to-date income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.3 in a December with the stock index at its Equity Peak, cash and bonds are refilled to their targets from stocks`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.3 in a December with the stock index below its Equity Peak, cash and bonds are not refilled`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.3 a month other than December with the stock index at its Equity Peak makes no refill`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.3 a refill's exchanges inside tax-deferred accounts add nothing to the year's taxable or ACA income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.3 REQ-MC-9.7 a refill's brokerage sale in a marketplace year is limited to the room left under the ACA cap after the year's income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.3 a refill's brokerage sale in a year no Person is on the marketplace is not limited by the credit cutoff`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.3 a target left unfilled for want of ACA room is filled at a later December refill at the Equity Peak`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.3 a refill's realised gains are taxed in that December's settlement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.1 the year's need takes Social Security and rent at the arrangement month's levels with no cost-of-living increase over the twelve months`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.3 an arrangement's brokerage sale in a year no Person is on the marketplace fills the targets in full, limited by no credit cutoff`` () =
    Assert.Fail "placeholder: not yet written"

module Tests.Isolated.MonteCarlo.AssetClassReduction

open Xunit

[<Fact>]
let ``REQ-MC-10.4 below the Equity Peak, while the cash bucket holds enough, a month's outflows reduce cash alone, leaving bonds and stocks unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.4 below the Equity Peak, with the cash bucket empty, outflows reduce bonds and leave stocks unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.4 below the Equity Peak, with the cash and bond buckets empty, outflows reduce stocks`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.4 with the stock index at its Equity Peak, outflows reduce stocks and leave cash and bonds unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.4 with the stock index one cent below its Equity Peak, outflows reduce cash, not stocks`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.4 when the brokerage sells stocks while the bucket rule spends bonds, an equal value of bonds is exchanged for stocks inside a tax-deferred account, leaving the household's stocks unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.4 when the brokerage sells stocks while the bucket rule spends cash, no exchange is made inside a tax-deferred account`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.4 the mirroring exchange adds nothing to the year's taxable income or ACA income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.4 the mirroring exchange leaves the tax-deferred accounts' combined balance unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.4 when the tax-deferred accounts hold fewer bonds than the brokerage sold, all their bonds are exchanged and the household's stocks fall by the rest`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.4 with the stock index at its Equity Peak, a brokerage stock sale is not mirrored`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.4 a brokerage stock sale fully mirrored by an exchange in a month deeper in Drawdown than the configured depth is not a Forced Equity Sale`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-10.4 a brokerage stock sale only partly mirrored in a month deeper in Drawdown than the configured depth is a Forced Equity Sale`` () =
    Assert.Fail "placeholder: not yet written"

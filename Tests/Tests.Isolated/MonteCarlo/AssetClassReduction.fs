module Tests.Isolated.MonteCarlo.AssetClassReduction

open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Tests.Isolated.MonteCarlo.WorkingLife
open Tests.Isolated.MonteCarlo.Funding

// Which asset class a withdrawal reduces (REQ-MC-10.4), read through Funding.fundMonth on the harness
// of Funding.fs. The primary Person is 57 (before 59½), so the brokerage funds the month: which account
// is the tax policy's, which class the bucket rule's. The household's holdings of a class are every
// account's but the HSA's. Below the Equity Peak: the stock index fell 10% in December 2026 and stays
// there. At the Peak: a flat Future. Expected figures by hand.

let private below () = build (setup bornJan1970 |> belowPeak |> noRuleOf55)

let private atPeak () = build (setup bornJan1970 |> noRuleOf55)

/// The stock index falls by one part in 10,000 in December 2026 (an index of 100.00 at its Peak to
/// 99.99, one cent below) and stays there.
let private oneCentBelow () =
    build { setup bornJan1970 with stockReturn = fun i -> if i = 0 then -0.0001 else 0.0 }

let private brokerageHolding (fx: Fx) (cash: float) (bonds: float) (stocks: float) =
    put fx acctBrokerage Cash cash
    put fx acctBrokerage Bonds bonds
    put fx acctBrokerage Stocks stocks

[<Fact>]
let ``REQ-MC-10.4 below the Equity Peak, while the cash bucket holds enough, a month's outflows reduce cash alone, leaving bonds and stocks unchanged`` () =
    // Brokerage cash 10,000, bonds 20,000, stocks 50,000; outflows 4,000: cash 6,000; bonds 20,000;
    // stocks 50,000.
    let fx = below ()
    brokerageHolding fx 10000.0 20000.0 50000.0
    fund fx (monthOf (m 2027 6) 4000.0) |> ignore
    near 6000.0 (householdClass fx Cash)
    near 20000.0 (householdClass fx Bonds)
    near 50000.0 (householdClass fx Stocks)

[<Fact>]
let ``REQ-MC-10.4 below the Equity Peak, with the cash bucket empty, outflows reduce bonds and leave stocks unchanged`` () =
    // Brokerage bonds 20,000, stocks 50,000, no cash; outflows 4,000: bonds 16,000; stocks 50,000.
    let fx = below ()
    brokerageHolding fx 0.0 20000.0 50000.0
    fund fx (monthOf (m 2027 6) 4000.0) |> ignore
    near 16000.0 (householdClass fx Bonds)
    near 50000.0 (householdClass fx Stocks)

[<Fact>]
let ``REQ-MC-10.4 below the Equity Peak, with the cash and bond buckets empty, outflows reduce stocks`` () =
    // Brokerage stocks 50,000 only; outflows 4,000: stocks 46,000.
    let fx = below ()
    brokerageHolding fx 0.0 0.0 50000.0
    fund fx (monthOf (m 2027 6) 4000.0) |> ignore
    near 46000.0 (householdClass fx Stocks)

[<Fact>]
let ``REQ-MC-10.4 with the stock index at its Equity Peak, outflows reduce stocks and leave cash and bonds unchanged`` () =
    // At the Peak. Brokerage cash 10,000, bonds 20,000, stocks 50,000; outflows 4,000: stocks 46,000;
    // cash 10,000; bonds 20,000.
    let fx = atPeak ()
    brokerageHolding fx 10000.0 20000.0 50000.0
    fund fx (monthOf (m 2027 6) 4000.0) |> ignore
    near 46000.0 (householdClass fx Stocks)
    near 10000.0 (householdClass fx Cash)
    near 20000.0 (householdClass fx Bonds)

[<Fact>]
let ``REQ-MC-10.4 with the stock index one cent below its Equity Peak, outflows reduce cash, not stocks`` () =
    // One cent below the Peak. Same holdings; outflows 4,000: cash 6,000; stocks 50,000.
    let fx = oneCentBelow ()
    brokerageHolding fx 10000.0 20000.0 50000.0
    fund fx (monthOf (m 2027 6) 4000.0) |> ignore
    near 6000.0 (householdClass fx Cash)
    near 50000.0 (householdClass fx Stocks)

[<Fact>]
let ``REQ-MC-10.4 when the brokerage sells stocks while the bucket rule spends bonds, an equal value of bonds is exchanged for stocks inside a tax-deferred account, leaving the household's stocks unchanged`` () =
    // Below the Peak. The brokerage holds only stocks, 50,000; the 401k (not drawable: no rule of 55)
    // bonds 20,000 and stocks 30,000; no cash anywhere. Outflows 4,000: the bucket spends bonds; the
    // brokerage sells 4,000 of stocks (46,000); in the 401k 4,000 of bonds become stocks (bonds 16,000,
    // stocks 34,000). Household stocks 80,000 before and after; bonds 16,000.
    let fx = below ()
    brokerageHolding fx 0.0 0.0 50000.0
    put fx acct401k Bonds 20000.0
    put fx acct401k Stocks 30000.0
    fund fx (monthOf (m 2027 6) 4000.0) |> ignore
    near 46000.0 (classIn fx acctBrokerage Stocks)
    near 16000.0 (classIn fx acct401k Bonds)
    near 34000.0 (classIn fx acct401k Stocks)
    near 80000.0 (householdClass fx Stocks)
    near 16000.0 (householdClass fx Bonds)

[<Fact>]
let ``REQ-MC-10.4 when the brokerage sells stocks while the bucket rule spends cash, an equal value of cash is exchanged for stocks inside a tax-deferred account, leaving the household's stocks unchanged`` () =
    // Below the Peak. The brokerage holds only stocks, 50,000; the 401k (not drawable: no rule of 55)
    // cash 10,000 and stocks 30,000. Outflows 4,000: the bucket spends cash; the brokerage sells 4,000
    // of stocks (46,000); in the 401k 4,000 of cash become stocks (cash 6,000, stocks 34,000), one
    // exchange. Household stocks 80,000 before and after.
    let fx = below ()
    brokerageHolding fx 0.0 0.0 50000.0
    put fx acct401k Cash 10000.0
    put fx acct401k Stocks 30000.0
    let r = fund fx (monthOf (m 2027 6) 4000.0)
    near 46000.0 (classIn fx acctBrokerage Stocks)
    sameInt 1 r.exchanges.Length
    near 6000.0 (classIn fx acct401k Cash)
    near 34000.0 (classIn fx acct401k Stocks)
    near 80000.0 (householdClass fx Stocks)

[<Fact>]
let ``REQ-MC-10.4 the mirroring exchange adds nothing to the year's taxable income or ACA income`` () =
    // The bonds case: brokerage stocks 50,000 (basis 50,000, so its sale realises no gain); 401k bonds
    // 20,000. Outflows 4,000; the 4,000 exchange in the 401k is made. Nothing is distributed from a
    // tax-deferred account (distributions 0, the 401k's withdrawals 0), no gain, no Roth earnings: the
    // month adds nothing to taxable or ACA income.
    let fx = below ()
    brokerageHolding fx 0.0 0.0 50000.0
    put fx acct401k Bonds 20000.0
    let r = fund fx (monthOf (m 2027 6) 4000.0)
    near 4000.0 (r.exchanges |> List.sumBy (fun e -> float e.amount))
    near 0.0 (float r.taxDeferredDistributions)
    near 0.0 (float r.withdrawnByAccount[idx fx acct401k])
    near 0.0 (float (r.shortTermGain + r.longTermGain))
    near 0.0 (float r.rothEarningsWithdrawn)

[<Fact>]
let ``REQ-MC-10.4 the mirroring exchange leaves the tax-deferred accounts' combined balance unchanged`` () =
    // 401k bonds 20,000 and stocks 30,000; Rollover IRA bonds 1,000; together 51,000. After the 4,000
    // exchange they still hold 51,000.
    let fx = below ()
    brokerageHolding fx 0.0 0.0 50000.0
    put fx acct401k Bonds 20000.0
    put fx acct401k Stocks 30000.0
    put fx acctRolloverIra Bonds 1000.0
    let r = fund fx (monthOf (m 2027 6) 4000.0)
    near 4000.0 (r.exchanges |> List.sumBy (fun e -> float e.amount))
    near 51000.0 (bal fx acct401k + bal fx acctRolloverIra)

[<Fact>]
let ``REQ-MC-10.4 when the tax-deferred accounts hold fewer bonds than the brokerage sold, all their bonds are exchanged and the household's stocks fall by the rest`` () =
    // The brokerage holds only stocks, 50,000; the 401k bonds 1,500 and stocks 30,000. Outflows 4,000:
    // the brokerage sells 4,000 of stocks; 1,500 of bonds are exchanged for stocks (401k bonds 0). The
    // household's stocks fall by 4,000 − 1,500 = 2,500: from 80,000 to 77,500.
    let fx = below ()
    brokerageHolding fx 0.0 0.0 50000.0
    put fx acct401k Bonds 1500.0
    put fx acct401k Stocks 30000.0
    fund fx (monthOf (m 2027 6) 4000.0) |> ignore
    near 0.0 (classIn fx acct401k Bonds)
    near 77500.0 (householdClass fx Stocks)

[<Fact>]
let ``REQ-MC-10.4 with the stock index at its Equity Peak, a brokerage stock sale is not mirrored`` () =
    // At the Peak. Brokerage stocks 50,000; 401k bonds 20,000 and stocks 30,000. Outflows 4,000: the
    // brokerage sells 4,000 of stocks (46,000); no exchange; the 401k unchanged.
    let fx = atPeak ()
    brokerageHolding fx 0.0 0.0 50000.0
    put fx acct401k Bonds 20000.0
    put fx acct401k Stocks 30000.0
    let r = fund fx (monthOf (m 2027 6) 4000.0)
    near 46000.0 (classIn fx acctBrokerage Stocks)
    sameInt 0 r.exchanges.Length
    near 20000.0 (classIn fx acct401k Bonds)

[<Fact>]
let ``REQ-MC-9.5 REQ-MC-10.4 below the Equity Peak, a planned tax-deferred withdrawal above the month's outflows reduces bonds only by the outflows, the excess taken from the account's stocks and reinvested as brokerage stocks, leaving the household's stocks unchanged`` () =
    // Primary 61 (past 59½), below the Peak. The 401k holds bonds 10,000 and stocks 50,000; nothing
    // else. A planned withdrawal of 6,000 against outflows of 4,000: the 4,000 the outflows use is
    // spent from bonds (household bonds 6,000, not 4,000); the 2,000 excess is sold from the 401k's
    // stocks (48,000) and bought as brokerage stocks (2,000). Household stocks 50,000 before and after.
    let fx = build (setup bornMar1966 |> belowPeak)
    put fx acct401k Bonds 10000.0
    put fx acct401k Stocks 50000.0
    let r = fund fx { monthOf (m 2027 6) 4000.0 with planned = 6000.0 }
    near 6000.0 (float r.plannedWithdrawalTaken)
    near 2000.0 (float r.reinvested)
    near 6000.0 (householdClass fx Bonds)
    near 48000.0 (classIn fx acct401k Stocks)
    near 2000.0 (classIn fx acctBrokerage Stocks)
    near 50000.0 (householdClass fx Stocks)

[<Fact>]
let ``REQ-MC-10.4 a brokerage stock sale fully mirrored by an exchange in a month deeper in Drawdown than the configured depth is not a Forced Equity Sale`` () =
    let check = Check()
    // RetirementLife.fs's mirrored case: a Retirement Life from September 2027, stocks 50% below their Peak (deeper than
    // the configured depth); the brokerage sells its stocks (all gain, no ACA room to sell more) to fund a Floor of
    // 1,000 and the month's tax instalment, and the Rollover IRA's 5,500 of cash is exchanged for as much stock. In
    // September and October the sale is mirrored in full: stocks sold equal stocks bought, and no Forced Equity Sale.
    let c = RetirementLife.mirroredCase 5500.0 0.50
    let t = Rescale.traceWith (RetirementLife.cut c (m 2027 10)) c (Rescale.pairOf 50000.0 5500.0)
    for r in t.months do
        let f = r.outcome.funded.funded
        check.True("brokerage stocks are sold", (float f.stocksSold > 1000.0))
        check.Near(float f.stocksSold, float f.stocksBought)
        check.True("no Forced Equity Sale in the month", r.forcedEquitySale.IsNone)
    check.Int(0, t.outcome.forcedEquitySales.Length)

[<Fact>]
let ``REQ-MC-10.4 a brokerage stock sale only partly mirrored in a month deeper in Drawdown than the configured depth is a Forced Equity Sale`` () =
    let check = Check()
    // As above with only 500 of cash in the Rollover IRA: September's brokerage sale (over 1,000) is mirrored by 500
    // of stock bought, so equity falls by the difference: a Forced Equity Sale of September at that net amount.
    let c = RetirementLife.mirroredCase 500.0 0.50
    let t = Rescale.traceWith (RetirementLife.cut c (m 2027 9)) c (Rescale.pairOf 50000.0 500.0)
    let f = t.months.Head.outcome.funded.funded
    check.True("brokerage stocks are sold", (float f.stocksSold > 1000.0))
    check.Near(500.0, float f.stocksBought)
    check.Int(1, t.outcome.forcedEquitySales.Length)
    check.True("recorded for September 2027", (t.outcome.forcedEquitySales.Head.month = m 2027 9))
    check.Near(float f.stocksSold - 500.0, float t.outcome.forcedEquitySales.Head.amount)

[<Fact>]
let ``REQ-MC-11.1 REQ-MC-10.4 in a month deeper in Drawdown than the configured depth, stocks an account pays because it holds too little of the class the bucket rule spends, with no tax-deferred account holding that class to mirror them, are not a Forced Equity Sale`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-11.1 REQ-MC-10.4 with the bucket rule spending bonds in a month deeper in Drawdown than the configured depth, a brokerage stock sale only partly mirrored by an exchange is not a Forced Equity Sale`` () =
    Assert.Fail "placeholder: not yet written"

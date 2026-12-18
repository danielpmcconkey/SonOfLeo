module Tests.Isolated.MonteCarlo.Taxes

open Xunit

[<Fact>]
let ``REQ-MC-7.7 a year's federal tax applies that year's married-filing-jointly brackets and standard deduction, so one taxable income in 2026 and 2027 is taxed by each year's own figures`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 federal tax is the married-filing-jointly figure, never the single figure, for the same income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 the income of every month in a calendar year is taxed together on the year's total, not month by month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 tax-deferred withdrawals are ordinary income taxed at the bracket rates`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 Roth conversions are ordinary income taxed at the bracket rates`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 interest is ordinary income taxed at the bracket rates`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 short-term gains are ordinary income taxed at the bracket rates, not at the long-term rates`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a positive rental net result adds to ordinary income by its amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 the deductible part of a rental loss reduces ordinary income by that part`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 with provisional income at or below 32,000 no Social Security is taxable`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 with provisional income between 32,000 and 44,000 taxable Social Security is the lesser of half the benefits and half the excess over 32,000`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 with provisional income above 44,000 taxable Social Security is the lesser of 85 percent of the benefits and 85 percent of the excess over 44,000 plus the tier-one amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 the standard deduction grows by the additional 65-or-older amount for each spouse 65 or older by year end`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 the senior deduction of 6,000 per spouse 65 or older falls by 6 percent of MAGI over 150,000 and is zero from 2029`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 qualified dividends and long-term gains stack above ordinary income: the part of taxable income below the 15 percent breakpoint is taxed at 0 percent and the part above at 15 percent`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 qualified dividends and long-term gains taxed at 0 percent when all of taxable income is below the 15 percent breakpoint`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 the part of qualified dividends and long-term gains above the 20 percent breakpoint of taxable income is taxed at 20 percent`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a net capital loss of less than 3,000 offsets ordinary income in full and leaves no carryforward`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a net capital loss over 3,000 offsets 3,000 of ordinary income and carries the rest to the next year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a capital loss carryforward offsets the next year's capital gains before they are taxed and only the unused part carries on`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 with MAGI at or below 250,000 the net investment income tax is zero however large net investment income is`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 the net investment income tax is 3.8 percent of net investment income when that is less than MAGI over 250,000`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 the net investment income tax is 3.8 percent of MAGI over 250,000 when that is less than net investment income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 net investment income counts interest, dividends and net capital gains`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a net capital loss reduces net investment income by no more than the 3,000 loss limit`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a positive rental net result is net investment income and a rental loss does not reduce net investment income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 tax-deferred withdrawals and conversions raise MAGI for the net investment income tax but are never net investment income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a distribution from a tax-deferred account before 59 and a half adds 10 percent of its taxable amount to federal tax and is counted in income once, not again for the additional tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 an employer-plan distribution after separation in or after the calendar year the owner turns 55 bears no additional tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 an IRA distribution after separation in the year the owner turns 55 still bears the 10 percent additional tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 the taxable amount of a conversion withdrawn within five taxable years of the conversion year before 59 and a half bears the 10 percent additional tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a non-qualified HSA withdrawal before 65 is ordinary income plus a 20 percent additional tax, and from 65 ordinary income only`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 state tax for North Carolina is the year's scheduled flat rate on federal AGI less the state standard deduction of 25,500`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 North Carolina taxable income leaves out Social Security in full and is not reduced by the federal standard or senior deductions`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a household configuration naming a state the rules data does not carry fails the Run with an error naming that state`` () =
    Assert.Fail "placeholder: not yet written"

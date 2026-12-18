module Tests.Isolated.MonteCarlo.Taxes

open Xunit

[<Fact>]
let ``REQ-MC-7.7 a year's federal tax applies that year's married-filing-jointly brackets and standard deduction, so one taxable income in 2026 and 2027 is taxed by each year's own figures`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 federal tax on an income where the joint and single schedules differ equals the joint schedule's figure`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 the income of every month in a calendar year is taxed together on the year's total, not month by month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a tax-deferred withdrawal adds its amount to ordinary income, so federal tax rises by the bracket tax on that amount stacked on the other ordinary income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a Roth conversion adds its amount to ordinary income, so federal tax rises by the bracket tax on that amount stacked on the other ordinary income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 interest adds its amount to ordinary income, so federal tax rises by the bracket tax on that amount stacked on the other ordinary income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a short-term gain adds its amount to ordinary income, so federal tax rises by the bracket tax on that amount stacked on the other ordinary income, not by the long-term rates`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a positive rental net result adds its amount to ordinary income, so federal tax rises by the bracket tax on that amount stacked on the other ordinary income`` () =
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
let ``REQ-MC-7.7 with provisional income above 44,000 taxable Social Security is the lesser of 85 percent of the benefits and (85 percent of the excess over 44,000 plus the lesser of the tier-one amount and 6,000)`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 the standard deduction grows by the additional 65-or-older amount for each spouse 65 or older by year end`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 the senior deduction is 6,000 per spouse 65 or older less 6 percent of MAGI over 150,000`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 the senior deduction is zero in every year from 2029`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 qualified dividends and long-term gains fill taxable income above ordinary income, so the part of them below the 15 percent breakpoint is taxed at 0 percent and the part above at 15 percent`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 with all of taxable income below the 15 percent breakpoint, qualified dividends and long-term gains are taxed at 0 percent`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 with taxable income between the 15 and 20 percent breakpoints, the part of qualified dividends and long-term gains between them is taxed at 15 percent`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 with taxable income above the 20 percent breakpoint, the part of qualified dividends and long-term gains above it is taxed at 20 percent`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a net capital loss of 3,000 or less offsets ordinary income in full and leaves no carryforward`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a net capital loss over 3,000 offsets 3,000 of ordinary income and carries the rest to the next year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a capital loss carryforward offsets the next year's capital gains first, then up to 3,000 of ordinary income, and only what remains carries on`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a short-term loss offsets long-term gains before the long-term rates apply`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a long-term loss offsets short-term gains before the bracket rates apply`` () =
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
let ``REQ-MC-7.7 net investment income is interest plus dividends plus net capital gains plus a positive rental net result, and nothing else`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a net capital loss reduces net investment income by exactly the part of it allowed under the 3,000 limit`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a positive rental net result adds its amount to net investment income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 a rental loss leaves net investment income unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 tax-deferred withdrawals and conversions raise MAGI for the net investment income tax but are never net investment income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 a distribution from a tax-deferred account before 59 and a half adds 10 percent of its taxable amount to federal tax and is counted in income once, not again for the additional tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 an employer-plan distribution after separation in or after the calendar year the owner turns 55 adds no additional tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 an IRA distribution after separation in the year the owner turns 55 still adds 10 percent of its taxable amount to federal tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 a conversion withdrawn before 59 and a half within five taxable years of the conversion year adds 10 percent of the conversion's taxable amount to federal tax and nothing to that year's ordinary income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 a non-qualified HSA withdrawal before 65 adds its amount to ordinary income once and 20 percent of it to federal tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.7 REQ-MC-6.5 a non-qualified HSA withdrawal from 65 adds its amount to ordinary income and no additional tax`` () =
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

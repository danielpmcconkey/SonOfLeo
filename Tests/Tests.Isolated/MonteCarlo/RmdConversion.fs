module Tests.Isolated.MonteCarlo.RmdConversion

open Xunit

// Required minimum distributions (REQ-MC-9.9) and Roth conversions with their five-year clock (REQ-MC-9.10).

[<Fact>]
let ``REQ-MC-9.9 an account's minimum for a year is its prior December 31 balance divided by the rules data's divisor for the age its owner reaches in the year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.9 a Person's first required distribution is in the year they reach the rules data's RMD age for their year of birth, and none is taken in any earlier year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.9 each of a Person's tax-deferred accounts has its own minimum from its own prior December 31 balance`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.9 withdrawals from one of a Person's tax-deferred accounts do not count toward another account's minimum`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.9 an account whose withdrawals in the year met its minimum distributes nothing more in December`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.9 in December an account whose withdrawals in the year fell short of its minimum distributes exactly the shortfall`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.9 the December distribution counts in the year's ordinary income and is taxed in that December's settlement`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.9 the part of a December distribution beyond the year's outflows is bought into the brokerage, adding its amount to cost basis`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.9 Roth IRA and Roth employer plan accounts distribute nothing, whatever their owner's age`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.9 no required distribution is taken before the Retirement Date, even from the accounts of a Person past their RMD age`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.9 in the Retirement Date's year an account whose owner has reached the RMD age distributes its whole year's minimum by December, not a share for the months from the Retirement Date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.10 under the baseline policy no Roth conversion is made in any year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.10 in a year the policy's conversion parameter calls for one, the tax-deferred account falls and the Roth IRA rises by the planned amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.10 a conversion parameter set for one year converts in that year and in no other`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.10 a conversion's amount counts in its year's ordinary income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.10 a withdrawal of a conversion's taxable amount before 59½, within the five taxable years beginning with the conversion year, is judged to carry the rules data's additional tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.10 a withdrawal of a conversion's taxable amount before 59½, after the five taxable years beginning with the conversion year, carries no additional tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.10 a withdrawal of a conversion's taxable amount at or after 59½, within the five taxable years beginning with the conversion year, carries no additional tax`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.10 each conversion has its own clock, so a later conversion's taxable amount still carries the additional tax when an earlier one's no longer does`` () =
    Assert.Fail "placeholder: not yet written"

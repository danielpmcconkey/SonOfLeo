module Tests.Isolated.MonteCarlo.Funding

open Xunit

[<Fact>]
let ``REQ-MC-9.3 before the primary Person is 59½, what a month lacks after household cash is drawn from the brokerage while it holds enough, and no other account is drawn`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.3 before 59½, when the brokerage empties mid-month, the rest of the month's shortfall comes from the primary Person's employer plan under the rule of 55`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.3 before 59½, the employer plan is drawn under the rule of 55 when the primary Person separated in the calendar year they turn 55, before their 55th birthday`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.3 before 59½, the employer plan is not drawn when the primary Person separated in the calendar year before the one they turned 55, and Roth contribution basis follows the brokerage`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.3 before 59½, the employer plan is not drawn when it does not permit partial withdrawals after separation, and Roth contribution basis follows the brokerage`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.3 before 59½, with the brokerage and the rule-of-55 employer plan both empty, Roth IRA contribution basis funds the rest and no Roth earnings are drawn`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.3 REQ-MC-6.5 the month in which the primary Person reaches 59½ on its 15th is funded by the before-59½ order, brokerage first`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.4 REQ-MC-6.5 from the first month on whose first day the primary Person is 59½, tax-deferred accounts are drawn before the brokerage`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.4 REQ-MC-6.5 the month in which the primary Person reaches 59½ on its 1st is funded by the 59½ to 65 order, tax-deferred accounts first`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.4 from 59½ until 65, once tax-deferred withdrawals reach the ACA cap, the rest of the month's shortfall comes from the brokerage, not from tax-deferred accounts`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.4 from 59½ until 65, with tax-deferred withdrawals at the ACA cap and the brokerage empty, Roth funds the rest`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.4 REQ-MC-6.5 the last month funded by the 59½ to 65 order is the last on whose first day the primary Person is still 64`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.8 from 59½ until 65, with tax-deferred withdrawals at the ACA cap and the brokerage and Roth empty, tax-deferred accounts are drawn beyond the cap to meet the month's outflows`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.8 REQ-MC-9.5 when every permitted source is empty or stopped at the bracket fill, tax-deferred accounts are drawn beyond the bracket fill to meet the month's outflows`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.8 before 59½, with the brokerage and Roth basis empty and the rule-of-55 employer plan at the ACA cap, that plan is drawn beyond the cap before the spouse's IRA, its owner past 59½`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.8 before 59½, once the order is exhausted, the spouse's IRA, its owner past 59½, is drawn before the spouse's Roth IRA earnings`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.8 REQ-MC-9.13 when the order is exhausted, the other permitted tax-deferred accounts are drawn employer plans first, then by older owner, then by larger balance`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.8 before 59½, the primary Person's IRA is never drawn, and the Life is bankrupt in the first month the other sources cannot meet its outflows`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.8 before 59½, an employer plan the rule of 55 does not cover is never drawn, and the Life is bankrupt in the first month the other sources cannot meet its outflows`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.8 a Life whose only remaining money is in the HSA is bankrupt in the first month its outflows other than qualified medical costs cannot be met`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.8 a Life whose permitted withdrawals fall one cent short of a month's outflows is bankrupt in that month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.8 a Life whose permitted withdrawals exactly meet a month's outflows is not bankrupt in that month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.13 an employer plan is drawn before an IRA of the same owner holding a larger balance`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.13 the younger owner's employer plan is drawn before the older owner's IRA`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.13 between two available employer plans, the older owner's is drawn before the younger owner's even when the younger owner's holds the larger balance`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.13 between two available IRAs, the older owner's is drawn before the younger owner's even when the younger owner's holds the larger balance`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.13 between one owner's two IRAs, the one with the larger balance at the withdrawal is drawn first`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.13 REQ-MC-6.5 from the primary Person's 59½, the younger spouse's IRA is not drawn while the spouse is under 59½`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.13 REQ-MC-6.5 the spouse's IRA is first drawn in the first month on whose first day the spouse is 59½, judged by the spouse's birthdate`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.5 REQ-MC-9.13 before the primary Person is 59½, the primary Person's IRA is not drawn though the older spouse is past 59½`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.5 REQ-MC-9.9 each Person's first required minimum distribution is for the calendar year that Person reaches their own birth year's RMD age, and none is required in an earlier year, whatever the other Person's age`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.5 REQ-MC-9.9 a Person's required minimum distribution is drawn only from that Person's own tax-deferred accounts, the other Person's accounts unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-6.5 REQ-MC-3.20 each Person's Social Security benefit is first paid in the month the rules data gives for that Person's own claiming age and birthdate, whatever the other Person's age`` () =
    Assert.Fail "placeholder: not yet written"

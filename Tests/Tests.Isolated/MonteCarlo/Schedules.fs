module Tests.Isolated.MonteCarlo.Schedules

open Xunit

[<Fact>]
let ``REQ-MC-3.3 REQ-MC-3.13 a consumer-price-indexed Floor Line's charge in a month is its today's-dollar amount grown by the Life's inflation from the as-of date to that month, not from the Retirement Date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.13 a fixed-nominal Floor Line is charged exactly its configured amount in every month it is charged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.13 a Floor Line starting before the Retirement Date is first charged in the Retirement Date's month, and in no month before it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.13 a Floor Line starting on a date after the Retirement Date is first charged in its start month, and in no month before it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.13 a Floor Line whose start is the Retirement Date is first charged in the Retirement Date's month, and in no month before it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.13 a Floor Line ending on a date is charged in its end month and not in the month after`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.13 a Floor Line whose end is the Retirement Date is charged in the Retirement Date's month and in no later month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.13 a Floor Line with no end is charged in every month from its start to the Life's last month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.13 a Floor Line that ends before the Retirement Date is never charged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.15 a Floor Line tagged as a rental Property's expense is that Property's expense, an untagged line is no Property's expense, and both are charged as Floor Lines`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.15 REQ-MC-3.16 for each of a Floor Line's rental tag and a Loan's financed Property, naming a Property that is not in the Start State or is not a rental fails the Run before any Life is simulated with an error naming that Property`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.16 each month's Loan interest is the outstanding balance times one twelfth of the annual rate, and the balance falls by the payment less that interest`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.16 a Loan's first payment is in its configured next payment month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.16 a Loan's payment is charged as a fixed-nominal Floor Line, not grown by inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.16 a Loan is charged in the month of the payment that brings its balance to zero and in no later month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.16 a Loan's final payment is the lesser of its monthly payment and its balance plus that month's interest`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.16 a Loan's balance at the Retirement Date is the schedule's balance after every payment before it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.16 a Loan whose next payment month precedes the Retirement Date is first charged in the Retirement Date's month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.16 a Loan paid off before the Retirement Date is never charged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.16 a Loan naming a rental Property is carried as financing that Property, and one naming none finances no Property`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.18 no rent is received in any month before the Retirement Date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.18 no rental cost, neither a rental-tagged Floor Line nor the rental's Loan payment, is charged in any month before the Retirement Date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.18 the rent received in a month from the Retirement Date is the amount of the latest schedule entry whose start month is on or before that month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.18 when two schedule entries start before the Retirement Date, the later one's amount is received from the Retirement Date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.18 a schedule entry starting after the Retirement Date is first received in its start month, the earlier entry's amount being received in the month before`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.18 rent is fixed nominal: an entry's amount is received unchanged however much inflation the Life has`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.18 no rent is received in a month after the Retirement Date that precedes the schedule's first start month`` () =
    Assert.Fail "placeholder: not yet written"

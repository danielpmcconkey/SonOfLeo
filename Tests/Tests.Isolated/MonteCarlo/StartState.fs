module Tests.Isolated.MonteCarlo.StartState

open Xunit

[<Fact>]
let ``REQ-MC-2.4 for each of stocks, bonds and cash, a line whose Security's Benchmark the mapping assigns to that class is held in that class`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.4 for each of stocks, bonds and cash, a line whose Security has no Benchmark is held in the class the mapping assigns to its investment type`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.4 a line whose Security has a Benchmark is classed by its Benchmark, not by its investment type, when the mapping assigns the two different classes`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.4 a line whose Security has no Benchmark and whose investment type the mapping does not assign fails the Run before any Life is simulated with an error naming the account and the Security`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.4 a line whose Security's Benchmark the mapping does not assign fails the Run before any Life is simulated with an error naming the account and the Security even when its investment type is mapped`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.5 a ledger cash account the configuration names as household cash contributes its Start State balance to household cash`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.5 a ledger cash account the configuration explicitly excludes contributes nothing to household cash or the Portfolio`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.5 a ledger liability the configuration names as settled at the start reduces household cash at the start by the liability's Start State balance`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.5 a ledger liability the configuration explicitly excludes neither reduces household cash nor appears as a Loan`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.5 a ledger liability named by a Loan is not settled from household cash at the start`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.5 a ledger cash account the configuration does not classify fails the Run before any Life is simulated with an error naming the account`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.5 a ledger liability that is neither settled, named by a Loan nor excluded fails the Run before any Life is simulated with an error naming the liability`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.6 a taxable line's cost basis is its reported cost basis, not its market value`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.6 a taxable line with no reported cost basis fails the Run before any Life is simulated with an error naming the account and the Security`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.6 for each non-taxable tax treatment, a line with no reported cost basis does not fail the Run`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.6 a taxable line with reported lots takes each lot's acquisition date as its holding period, so a lot acquired more than a year before the as-of date is long-term at the start`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.6 a taxable line with reported lots has a lot acquired within the year before the as-of date short-term until one year after its acquisition date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.6 a taxable line without lots is short-term on the day before twelve months after the as-of date and long-term from twelve months after the as-of date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.7 for each of a Roth IRA and a Roth employer plan, the account's contribution basis is its Start State contribution basis`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.7 a Roth account whose Start State has no contribution basis has a contribution basis of zero`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.8 for each kind, an account of that kind whose tax treatment agrees with it is accepted with that kind`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.8 two taxable accounts both of kind brokerage are one brokerage holding every line of both`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.8 the brokerage is one account for the policy, the buckets and tax: neither of two taxable accounts is carried as an account apart from the brokerage`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.8 an Investment Account the configuration gives no kind fails the Run before any Life is simulated with an error naming the account`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.8 a taxable account configured with any kind but brokerage fails the Run before any Life is simulated with an error naming the account`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.8 for each non-taxable tax treatment, an account configured with a kind at odds with it fails the Run before any Life is simulated with an error naming the account`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.17 a Loan whose balance differs from its ledger liability's Start State balance by more than the configured tolerance fails the Run with an error naming the loan, the Loan's balance and the liability's balance`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.17 a Loan whose balance differs from its ledger liability's Start State balance by exactly the configured tolerance is accepted`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.17 a Loan that names no ledger liability is accepted whatever its balance`` () =
    Assert.Fail "placeholder: not yet written"

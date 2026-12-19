module Tests.Isolated.MonteCarlo.AnnualPlanEstimate

// The annual plan's method (REQ-MC-9.2 *Method*, *The estimate*, *How the estimate computes these*; REQ-MC-3.22):
// the estimate, the default, which plans the year on its totals; and which method a Life follows. Everything else in
// REQ-MC-9.2 is held under the projection by AnnualPlan.fs and applies under both. Named from the spec alone
// (names/f2-names.md).

open Xunit

[<Fact>]
let ``REQ-MC-9.2 a Retirement Life configured with the projection method follows the projection's plan each year, not the estimate's, in a year where the two differ`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 a Retirement Life configured with no plan method follows the estimate's plan each year, not the projection's, in a year where the two differ`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 two Futures with the same state at the plan's start but different past and drawn returns make the same plan under the estimate, value for value`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 in a historical replay the estimate is made at the Assumption Set's expected values, not the replayed returns, inflation or cash return`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the estimate's expected required outflows hold the Floor Lines, Loan payments and Lump Sums due in each of the plan's months, each grown at the expected inflation as the month rules grow it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the estimate's expected required outflows hold each covered Person's marketplace premium in full, not reduced by the expected credit`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 from 65 the estimate's expected required outflows hold the Medicare premiums and out-of-pocket costs in full, a funded HSA taking nothing off them`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 a true-up owed and carried into January is in that January estimate's expected required outflows at its full amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 a refund carried from December reduces that January estimate's need by its full amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 between 59½ and 65, within the ACA room, the estimate's solved planned withdrawal is within $1 of the need: the outflows with full premiums and the tax estimate, less the year's income to household cash and household cash at the plan's start`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the estimate's solved tax estimate is within $1 of the tax on the year's estimated income, the planned withdrawal and the sales' gains included`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the estimate's solved expected credit is within $1 of the credit on the year's estimated ACA income, figured on the benchmark premiums of the plan's months on the expected path`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 under the estimate, a plan not converged after 100 iterations is unsettled and takes, among its last 20 iterations, the one with the smallest expected credit`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 when the expected path's stock index is at its Equity Peak in December, the estimate sells for the bucket refill and counts the gains that sale realises in the year's income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 when the expected path's stock index is below its Equity Peak in December, the estimate makes no refill: no refill sale and no refill gains`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.7 in a marketplace year, the estimate's refill sale is limited to the room the ACA cap leaves after the year's other estimated income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the estimate's refill gains are those its own sale realises on the brokerage holdings it sells, not its sale times the brokerage's unrealised gain fraction`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the estimate plans the same tax-deferred withdrawal for a year whether or not the expected path reaches its Equity Peak in December, the refill leaving it unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the estimate takes Social Security and rent for the plan's months at their scheduled amounts`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the estimate's investment income is the brokerage's stocks at their income yield as qualified dividends, its bonds at theirs and its cash at the expected cash return as interest, each on its balance at the plan's start`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the estimate counts household cash at the plan's start at the expected cash return as interest`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 balances in tax-deferred accounts, Roth accounts and the HSA add nothing to the estimate's income for the year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 a January estimate earns investment income for February to December and none for January`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 an estimate made in the Retirement Date's month earns investment income for the months after it to December and none for that month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-12.12 in the spouse-income sensitivity, the estimate counts the spouse's income in the plan's months as wages at its scheduled amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 before 59½ the estimate sells from the brokerage the whole need left after the year's income and household cash, and plans no tax-deferred withdrawal`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 between 59½ and 65 the estimate meets the need with the planned withdrawal first and sells from the brokerage only what the ACA room leaves unmet`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the estimate's realised gains are its brokerage sales times the brokerage's unrealised gain as a fraction of its value at the plan's start`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the estimate splits its realised gains between short- and long-term in the proportion of the brokerage's unrealised short- and long-term gains at the plan's start`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 the part of the estimate's sales beyond the brokerage's balance at the plan's start is counted in the year's ordinary income as a tax-deferred distribution`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-7.10 the estimate for the Retirement Date's year counts the year-to-date wages and the bucket arrangement's realised gains in the year's income beside its estimates for the remaining months`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.7 in a marketplace year the estimate's planned withdrawal keeps the year's estimated ACA income at or below the credit cutoff less the margin`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.5 from 65 the estimate's planned withdrawal brings the year's estimated ordinary taxable income to the top of the configured bracket, even where that exceeds the need`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.9 under the estimate, an RMD the planned withdrawal does not meet is planned for December at the amount left unmet and counted in the year's income`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.10 under the estimate, a scheduled Roth conversion is taken at the plan's start and counted in the year's ordinary income at its full amount`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 in the year the primary Person reaches 59½, with level monthly outflows, the estimate splits the need by months: the months before 59½ have their share sold from the brokerage and the later months have theirs met by the planned withdrawal`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 under the estimate, the planned withdrawal is taken in equal monthly parts over the plan's months from 59½ and none in the months before`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 under the estimate, in the year the primary Person reaches 65, the planned withdrawal is the larger of the 59½-to-65 months' share of the need and the bracket fill`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 under the estimate, the income still planned seen from a month is the planned withdrawal's parts, Social Security, rent less the rental's expenses and the spouse's income in that month and every later one, investment income in every later month, and any RMD still due in December`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 under the estimate, brokerage sales and draws beyond the planned withdrawal are in no month's income still planned`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-9.2 under the estimate, a month's unplanned tax-deferred withdrawal in a marketplace year is limited to the cap less the year-to-date actual ACA income and the estimate's income still planned from that month on`` () =
    Assert.Fail "placeholder: not yet written"

module Tests.Isolated.MonteCarlo.WorkingLife

open Xunit

// Earnings while working: what salary, deferrals, employer money, other contributions, the bonus,
// stock grants and their net proceeds put into the investment accounts before the Retirement Date.
// Placeholders named from the spec alone; each test writer replaces a body.

let private placeholder = "placeholder: not yet written"

// =============================================================================
// When the primary Person works
// =============================================================================

[<Fact>]
let ``REQ-MC-3.4 a month is a working month exactly when its first day is before the Retirement Date: with a Retirement Date of the 1st that month is not worked, with any later day in the month it is`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.4 with a Retirement Date after the 1st of a month, that month's base salary, deferrals and match are paid in full and the next month's are not`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.4 no base salary, deferral, match or other monthly contribution is paid in any month that begins on or after the Retirement Date`` () =
    Assert.Fail placeholder

// =============================================================================
// Base salary
// =============================================================================

[<Fact>]
let ``REQ-MC-3.5 each working month's base salary is one twelfth of the annual amount in force that month`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.5 a salary effective in July is first raised in the next January, by exactly the configured raise`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.5 a salary effective on January 1 is not raised in that same January`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.5 the raise compounds: N Januaries after the effective date the annual amount is the configured amount times (1 + raise) to the power N`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.5 before its effective date the base salary is the configured amount, with no raise applied backwards`` () =
    Assert.Fail placeholder

// =============================================================================
// The employer plan
// =============================================================================

[<Fact>]
let ``REQ-MC-3.6 a working month's pre-tax deferral is the pre-tax percentage of that month's base salary and is contributed to the named employer plan`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 a working month's Roth deferral is the Roth percentage of that month's base salary, contributed to the configured Roth employer plan, whose contribution basis rises by the same amount, and not to the pre-tax balance`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 with no bonus deferral configured, nothing of the bonus reaches the employer plan`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 a configured bonus deferral contributes its percentage of the bonus to the employer plan pre-tax in the bonus month`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 the employer match in a month is the schedule's employer percentage for the combined pre-tax and Roth deferral percentage, times that month's base salary`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 a deferral percentage between two schedule points earns the employer percentage of the highest point at or below it`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 a bonus deferral earns no employer match`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 in the month deferrals reach the year's limit, the match is computed on the part actually deferred, not on the configured percentage`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 in the months of a year after deferrals reached the limit, the match is zero`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 a Person's deferrals in a year stop at the deferral limit: the month that reaches it defers only the remainder and later months of the year defer nothing`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 deferrals stopped by the limit resume at the full percentages in the next January`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 within the pay period that reaches the limit, pre-tax is deferred before Roth, so the Roth deferral is only what the pre-tax deferral leaves of the limit`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 a bonus deferral counts against the limit when the bonus is paid, so salary deferrals later in the year stop sooner by exactly its amount`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 a bonus deferral larger than what remains of the year's limit defers only the remainder, and the rest of the bonus is proceeds`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 in the bonus month the month's salary deferrals count against the limit before the bonus deferral`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 REQ-MC-7.10 in the as-of year, the months before the as-of date count against the limit as deferrals at the configured salary and percentages`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 REQ-MC-6.5 a Person who turns 50 in December of the year has the age-50 catch-up in that whole year's limit, and one who turns 50 the next year does not`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 REQ-MC-6.5 for a Person who turns 60 in the year, the 60-to-63 catch-up replaces the age-50 catch-up in the limit`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 REQ-MC-6.5 for a Person who turns 64 in the year, the limit carries the age-50 catch-up, not the 60-to-63 one`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 when the prior year's wages exceed the Roth catch-up threshold, the deferrals above the base limit are Roth even though the configured deferral is pre-tax`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 when the prior year's wages equal the Roth catch-up threshold, the catch-up deferrals stay pre-tax as configured`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 in the as-of year the Roth catch-up test's prior-year wages are the configured base salary in force for the prior year plus the bonus paid in it`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 the annual employer contribution is the band's percentage of the year's base salary, paid in the configured month of the next year and in no other month`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 base salary above the configured pay cap earns no annual employer contribution`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 the annual contribution's band is chosen by age plus years of service on January 1, so a birthday later in the year that crosses into a higher band does not change that year's percentage`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 years of service count from the configured service start date: a later start date puts a Person whose sum was at a band's lower bound in the band below`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 a band includes its lower bound and excludes its upper bound`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 age and years of service count completed whole years on January 1: a service start date of January 2 counts one year fewer than one of January 1`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 REQ-MC-3.4 a Retirement Date of January 1 still pays the annual contribution for the year before, in that year's configured month after the Retirement Date`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 REQ-MC-3.4 a Retirement Date of December 1 pays no annual contribution for that year`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.6 REQ-MC-3.4 a Retirement Date of December 15 still pays that year's annual contribution in the next year's configured month`` () =
    Assert.Fail placeholder

// =============================================================================
// Other contributions
// =============================================================================

[<Fact>]
let ``REQ-MC-3.7 a fixed-nominal monthly contribution is the configured amount in every working month whatever the Life's inflation`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.7 a consumer-price-indexed monthly contribution is its today's-dollar amount grown by the Life's inflation from the as-of date to the month`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.7 a dated lump contribution enters its account in its own month and in no other`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.7 REQ-MC-3.4 a lump contribution dated in a month that begins on or after the Retirement Date is not contributed`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.7 REQ-MC-3.4 a lump contribution dated in the month before the Retirement Date's month is contributed`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.7 an HSA contribution given as the limit pays each month one twelfth of the year's limit less the employer amount, and one twelfth of the employer amount`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.7 an HSA limit for family coverage uses the family limit, not the self-only one`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.7 an HSA limit for self-only coverage uses the self-only limit, not the family one`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.7 REQ-MC-6.5 an HSA holder who turns 55 in the year has the HSA catch-up in that year's limit, and one who turns 55 the next year does not`` () =
    Assert.Fail placeholder

// =============================================================================
// The bonus
// =============================================================================

[<Fact>]
let ``REQ-MC-3.8 the bonus is the configured percentage of the previous calendar year's base salary, not the current year's raised salary`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.8 the bonus is paid in the configured month and in no other month of the year`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.8 REQ-MC-3.4 no bonus is paid in a year whose Retirement Date is the 1st of the bonus month`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.8 REQ-MC-3.4 a bonus is paid in the year when the Retirement Date is the 1st of the month after the bonus month`` () =
    Assert.Fail placeholder

// =============================================================================
// Stock grants
// =============================================================================

[<Fact>]
let ``REQ-MC-3.9 an outstanding grant vests at its as-of value times the growth of the Future's stock total-return index from the as-of date to its vesting date`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.9 a new grant of the configured value is made on the configured day of each year the primary Person works on that day`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.9 a new grant vests at its grant value times the stock total-return index growth from grant date to vesting date`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.9 with no vesting period configured, a new grant vests on its grant day three years later`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.9 a new grant vests on its grant day the configured number of years later`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.9 the configured grant value is fixed nominal: a grant made in a later year has the same value at grant whatever the Life's inflation`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.9 a grant vests all at once: its whole value is proceeds in its vesting month and nothing of it arrives in any other month`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.9 REQ-MC-3.4 no new grant is made in a year whose grant day falls in a month that begins on or after the Retirement Date`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.9 a grant whose vesting month begins on the Retirement Date is forfeited and pays nothing`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.9 a grant whose vesting month begins before the Retirement Date pays its full vesting value`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.9 every grant outstanding at the Retirement Date whose vesting month begins on or after it is forfeited, including grants vesting years later`` () =
    Assert.Fail placeholder

// =============================================================================
// Net proceeds and the spending allowance
// =============================================================================

[<Fact>]
let ``REQ-MC-3.10 bonus proceeds are the bonus less its deferral, times the take-home rate`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.10 vesting proceeds are the vesting value times the take-home rate`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.10 the year's spending allowance is kept back from the first net proceeds of the year and only their excess goes to the brokerage, in the month received`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.10 once the year's allowance has been kept back, later net proceeds of the year go whole to the brokerage in their month`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.10 a year's net proceeds below the allowance contribute nothing to the brokerage`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.10 each year keeps back a fresh allowance: an allowance a year did not use does not reduce the next year's`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.10 each year keeps back the configured allowance grown by the Life's consumer prices from the as-of date to January 1 of that year`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.10 the as-of year's allowance is the configured allowance discounted from the as-of date back to January 1 at the as-of inflation rate`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.10 proceeds paid in the as-of year before the as-of date count against that year's allowance`` () =
    Assert.Fail placeholder

// =============================================================================
// New money
// =============================================================================

[<Fact>]
let ``REQ-MC-3.11 new money in an account buys its configured target mix: each asset class receives its target fraction of the amount`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.11 with an account's holdings off its target mix, no holding's quantity falls in a working month`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.11 new money in the brokerage buys exactly one holding per asset class, raising that holding's cost basis by the amount bought`` () =
    Assert.Fail placeholder

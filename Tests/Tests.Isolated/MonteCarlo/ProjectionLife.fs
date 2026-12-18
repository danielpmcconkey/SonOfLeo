module Tests.Isolated.MonteCarlo.ProjectionLife

open Xunit

// The Projection Life: one Future lived from the as-of date with the primary Person working in every
// month of the search range, recording its state at the first of each candidate month.
// Placeholders named from the spec alone; each test writer replaces a body.

let private placeholder = "placeholder: not yet written"

// =============================================================================
// Its months
// =============================================================================

[<Fact>]
let ``REQ-MC-6.1 a Projection Life's first month is the as-of date's month and its last month is the search range's last month`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-6.1 the primary Person works in every month of a Projection Life: salary deferrals are made in the search range's last month`` () =
    Assert.Fail placeholder

// =============================================================================
// Its records
// =============================================================================

[<Fact>]
let ``REQ-MC-6.1 a state is recorded at the first of each candidate month and at no other month`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-6.1 a candidate month's recorded holdings exclude that month's own return and contributions`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-6.1 a brokerage holding's recorded cost basis is its Start State basis plus every purchase made in months before the candidate month`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-6.1 the recorded household cash is the Life's household cash at the first of the candidate month`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-6.1 a Roth IRA's recorded contribution basis is its Start State basis plus the contributions to it in months before the candidate month`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-6.1 the recorded outstanding grants are exactly those granted before and vesting after the first of the candidate month`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-6.1 the recorded earnings record is the configured record followed by a figure for each year from the as-of year to the year before the candidate month's year`` () =
    Assert.Fail placeholder

// =============================================================================
// What working life does not model
// =============================================================================

[<Fact>]
let ``REQ-MC-3.4 configured Floor Lines and earnings-funded Lump Sums take nothing from the Portfolio in a working month`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-3.4 no tax is charged to the Portfolio in a working month: each account changes by its return and contributions alone`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-8.1 no healthcare premium, out-of-pocket cost or HSA withdrawal is charged in any month before the Retirement Date`` () =
    Assert.Fail placeholder

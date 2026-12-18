module Tests.Isolated.MonteCarlo.RulesProjection

open Xunit

// Projection rules and how a rules-data value is carried into simulated years
// (REQ-MC-4.2, REQ-MC-4.3), exercised on invented rows.
// Placeholders: names committed from the spec alone; bodies not yet written.

// =============================================================================
// The six projection rules (REQ-MC-4.2)
// =============================================================================

[<Fact>]
let ``REQ-MC-4.2 a CPI-indexed value grows by exactly the factor F by which the Life's consumer prices grow over the span`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 a Chained value grows by F ÷ (1 + gap)^t over t years at the configured chained-CPI gap`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 a Chained value uses a gap of 0.2 points a year when the configuration states no gap`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 a Wage value grows by F × (1 + differential)^t over t years at the rules data's real-wage differential`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 a Wage value grows at the configured real-wage differential, not the rules data's, when the configuration states one`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 a Trend value grows by F × (1 + trend)^t over t years at the configured trend`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 a Frozen value equals its last law-set value in every later year whatever the Life's inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 a Scheduled value is the value law sets for each scheduled year whatever the Life's inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 two rows with the same last value and rule but different rounding rules (down to $50, nearest $50) project to differently rounded values, each by its own rule`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// Carrying a value forward (REQ-MC-4.3)
// =============================================================================

[<Fact>]
let ``REQ-MC-4.3 a value for a year law has set is used as it stands, ungrown and unrounded, even when that year is after the as-of date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 the value for year Y after the last law-set year L is the year-L value times the rule's index growth over the Y − L years ending January 1 of Y`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 the Life's inflation during year Y itself leaves the year-Y projected value unchanged`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 a value projected several years past L is the year-L value rounded once, and differs from rounding the value again each year where that would drift`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 a span wholly before the as-of date grows at the configured as-of inflation rate, whatever the Life's inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 a span straddling the as-of date grows at the as-of inflation rate before the as-of date and by the Life's consumer prices after it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 the chained gap still reduces growth over the part of the span before the as-of date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 the real-wage differential still adds to growth over the part of the span before the as-of date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 the configured trend still adds to growth over the part of the span before the as-of date`` () =
    Assert.Fail "placeholder: not yet written"

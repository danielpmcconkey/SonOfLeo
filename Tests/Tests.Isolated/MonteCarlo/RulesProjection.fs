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
let ``REQ-MC-4.2 REQ-MC-3.22 a Chained value with no configured gap grows by F ÷ 1.002^t`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 a Wage value grows by F × (1 + differential)^t over t years at the rules data's real-wage differential`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.2 REQ-MC-3.22 a Wage value grows at the configured real-wage differential, not the rules data's, when the configuration states one`` () =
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
let ``REQ-MC-4.3 the year-Y projected value is the same under two Lives that differ only in inflation during year Y`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 a value projected past L equals the year-L value times the whole span's index growth, rounded once, in a case where rounding each year's value would give a different result`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 a span wholly before the as-of date grows at the configured as-of inflation rate, whatever the Life's inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 a span straddling the as-of date grows at the as-of inflation rate before the as-of date and by the Life's consumer prices after it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 a Chained value over a span wholly before the as-of date grows by (1 + as-of rate)^t ÷ (1 + gap)^t`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 a Chained value over a span straddling the as-of date grows by the as-of rate before it and the Life's consumer prices after, ÷ (1 + gap)^t over the whole span`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 a Wage value over a span wholly before the as-of date grows by (1 + as-of rate)^t × (1 + differential)^t`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 a Wage value over a span straddling the as-of date grows by the as-of rate before it and the Life's consumer prices after, × (1 + differential)^t over the whole span`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 a Trend value over a span wholly before the as-of date grows by (1 + as-of rate)^t × (1 + trend)^t`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-4.3 a Trend value over a span straddling the as-of date grows by the as-of rate before it and the Life's consumer prices after, × (1 + trend)^t over the whole span`` () =
    Assert.Fail "placeholder: not yet written"

module Tests.Isolated.MonteCarlo.BrokerageSale

open Xunit

// Selling from the brokerage: the cost basis and holding period of a sale, and which holding of the
// asset class being reduced is sold first.
// Placeholders named from the spec alone; each test writer replaces a body.

let private placeholder = "placeholder: not yet written"

// =============================================================================
// Cost basis
// =============================================================================

[<Fact>]
let ``REQ-MC-2.9 a sale's cost basis is the shares sold times the holding's cost basis over its quantity`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-2.9 after a partial sale the holding's remaining cost basis per share is the same as before it`` () =
    Assert.Fail placeholder

// =============================================================================
// Holding period
// =============================================================================

[<Fact>]
let ``REQ-MC-2.9 a sale no larger than the oldest purchase, when that purchase is held more than a year and later ones are not, is long-term in full`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-2.9 a sale spanning a purchase held more than a year and a recent one is long-term for the old purchase's shares and short-term for the rest, each at average cost`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-2.9 shares an earlier sale took are not counted again: a second sale starts from the oldest shares still held`` () =
    Assert.Fail placeholder

// =============================================================================
// Which holding is sold
// =============================================================================

[<Fact>]
let ``REQ-MC-2.9 among the holdings of the asset class being reduced, the one with the least unrealised gain as a fraction of its value is sold first`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-2.9 a holding with an unrealised loss is sold before a holding of the same class with a gain`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-2.9 the order is by gain as a fraction of value, not by dollar gain: a holding with the larger dollar gain but the smaller fraction is sold first`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-2.9 when the first holding is exhausted the sale continues from the class's holding with the next least gain fraction`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-2.9 no holding of another asset class is sold to reduce one class`` () =
    Assert.Fail placeholder

[<Fact>]
let ``REQ-MC-2.9 the same holding is sold first in a year of high other income as in a year of none`` () =
    Assert.Fail placeholder

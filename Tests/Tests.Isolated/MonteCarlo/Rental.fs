module Tests.Isolated.MonteCarlo.Rental

open Xunit

[<Fact>]
let ``REQ-MC-7.8 the rental's net result for a year is its rent less its tagged Floor Lines less its Loan's interest less the year's depreciation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 a Floor Line not tagged to the rental does not reduce the rental's net result`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 the principal part of the rental Loan's payments does not reduce the rental's net result while the interest part does`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 in the Retirement Date's year the net result counts rent, tagged Floor Lines and Loan interest only from the Retirement Date's month`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 no rental net result, depreciation or suspended loss arises for any month before the Retirement Date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 an asset in service for a whole year depreciates by its basis divided by 27.5 that year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 an asset placed in service in a month depreciates in that year by its full-year amount times the months from that month's mid-point to year end over 12`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 each asset depreciates from its own basis and month placed in service, and the year's depreciation is the sum over the assets`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 an asset's depreciation in the year its recovery period ends is the remainder that brings its total to its basis`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 an asset whose recovery period has ended adds no depreciation in later years`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 with MAGI at or below 100,000 the household, taken to participate actively, deducts a rental loss of up to 25,000 in full`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 with MAGI at or below 100,000 a rental loss over 25,000 is deducted to 25,000 and the rest suspended`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 the allowance falls by half of MAGI over 100,000, so at 120,000 a 20,000 loss is deducted to 15,000 and 5,000 suspended`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 with MAGI of 150,000 or more no rental loss is deductible and all of it is suspended`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 two households in the phase-out range differing only in taxable Social Security deduct the same rental loss`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 the allowance is computed on MAGI before the rental loss is subtracted, so a loss that would carry MAGI below 100,000 still faces the phase-out`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 the 25,000 allowance and its phase-out from 100,000 to 150,000 are unchanged in a year decades on under high inflation`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 a year's suspended loss is added to the configured suspended losses carried into the next year`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 the configured suspended losses are released against a later year's rental profit up to that profit, whatever MAGI is`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 suspended losses beyond a later year's rental profit are released only as far as that year's allowance permits and the rest stays suspended`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-7.8 in a later loss year suspended losses are released only up to the allowance left after that year's own loss`` () =
    Assert.Fail "placeholder: not yet written"

module Tests.Isolated.MonteCarlo.Percentile

open Xunit

[<Fact>]
let ``REQ-MC-12.3 the p-th percentile Life of N Lives ranked by countable wealth is rank the ceiling of p times N over 100, so of 1,000 the median is rank 500 and the 10th percentile rank 100`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.3 of 1,001 Lives the median Life is rank 501, the rank rounded up from 500.5`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.3 when p times N over 100 is below one the percentile Life is rank 1`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.3 Lives with equal countable wealth rank by n, lowest first`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.6 the 10th percentile of 10, 20, 30, 40 and 50 is 14`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.6 the median of an even count of values is the mean of the middle two`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.6 the 0th percentile is the smallest value and the 100th the largest`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.6 the percentile of a single value is that value at every p`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-14.6 the percentile of values given out of order is the same as of the values sorted`` () =
    Assert.Fail "placeholder: not yet written"

module Tests.Isolated.MonteCarlo.Percentile

open Xunit

module Values = Business.FinancialServices.MonteCarlo.Percentile
module Lives = Business.FinancialServices.MonteCarlo.PercentileLife

// The Percentile Life of spec section 1 (the pth percentile Life of N is rank ⌈p × N / 100⌉, rank 1 at least, equal
// values ranked by n) and percentiles of values (REQ-MC-14.6, PERCENTILE.INC). Every expected value is worked by hand
// in the comment beside it.

let private some (value: float option) : float =
    value |> Option.defaultWith (fun () -> failwith "expected a percentile; got none")

// =============================================================================
// REQ-MC-12.3 — the percentile Life
// =============================================================================

[<Fact>]
let ``REQ-MC-12.3 the p-th percentile Life of N Lives ranked by countable wealth is rank the ceiling of p times N over 100, so of 1,000 the median is rank 500 and the 10th percentile rank 100`` () =
    // Life n's wealth is 1,001 − n, so rank r ascending is Life 1,001 − r: the median (rank ⌈50 × 1,000 / 100⌉ = 500)
    // is Life 501, the 10th percentile (rank 100) Life 901.
    let wealth = Array.init 1000 (fun i -> float (1000 - i))
    Assert.Equal<int list>([ 501; 901 ], [ Lives.rank 50 wealth; Lives.rank 10 wealth ])

[<Fact>]
let ``REQ-MC-12.3 of 1,001 Lives the median Life is rank 501, the rank rounded up from 500.5`` () =
    // Life n's wealth is 1,002 − n, so rank r is Life 1,002 − r: rank 501 is Life 501 (rank 500 would be Life 502).
    let wealth = Array.init 1001 (fun i -> float (1001 - i))
    Assert.Equal(501, Lives.rank 50 wealth)

[<Fact>]
let ``REQ-MC-12.3 when p times N over 100 is below one the percentile Life is rank 1`` () =
    // Five Lives, Life n's wealth 6 − n, so rank 1 is Life 5. p = 10 gives 0.5 and p = 0 gives 0: both rank 1.
    let wealth = [| 5.0; 4.0; 3.0; 2.0; 1.0 |]
    Assert.Equal<int list>([ 5; 5 ], [ Lives.rank 10 wealth; Lives.rank 0 wealth ])

[<Fact>]
let ``REQ-MC-12.3 Lives with equal countable wealth rank by n, lowest first`` () =
    // Wealth 5, 3, 3, 3, 9: ascending, Lives 2, 3, 4 (all 3, by n), then 1, then 5. p = 40 → rank 2 → Life 3;
    // p = 50 → rank ⌈2.5⌉ = 3 → Life 4.
    let wealth = [| 5.0; 3.0; 3.0; 3.0; 9.0 |]
    Assert.Equal<int list>([ 3; 4 ], [ Lives.rank 40 wealth; Lives.rank 50 wealth ])

// =============================================================================
// REQ-MC-14.6 — percentiles of values, PERCENTILE.INC
// =============================================================================

[<Fact>]
let ``REQ-MC-14.6 the 10th percentile of 10, 20, 30, 40 and 50 is 14`` () =
    // Position 0.1 × (5 − 1) = 0.4 between 10 and 20: 10 + 0.4 × 10 = 14.
    Assert.Equal(14.0, Values.inclusive 0.1 [ 10.0; 20.0; 30.0; 40.0; 50.0 ] |> some, 9)

[<Fact>]
let ``REQ-MC-14.6 the median of an even count of values is the mean of the middle two`` () =
    // 1, 2, 3, 4: position 0.5 × 3 = 1.5, halfway between 2 and 3 = 2.5.
    Assert.Equal(2.5, Values.inclusive 0.5 [ 1.0; 2.0; 3.0; 4.0 ] |> some, 9)

[<Fact>]
let ``REQ-MC-14.6 the 0th percentile is the smallest value and the 100th the largest`` () =
    let values = [ 7.0; 3.0; 11.0; 5.0 ]
    Assert.Equal<float list>([ 3.0; 11.0 ], [ Values.inclusive 0.0 values |> some; Values.inclusive 1.0 values |> some ])

[<Fact>]
let ``REQ-MC-14.6 the percentile of a single value is that value at every p`` () =
    Assert.Equal<float list>(
        [ 7.0; 7.0; 7.0; 7.0 ],
        [ 0.0; 0.3; 0.5; 1.0 ] |> List.map (fun p -> Values.inclusive p [ 7.0 ] |> some))

[<Fact>]
let ``REQ-MC-14.6 the percentile of values given out of order is the same as of the values sorted`` () =
    // Sorted, 10, 20, 30, 40, 50: the 10th percentile is 14 (worked above), the 75th 40 (position 3).
    let shuffled = [ 50.0; 10.0; 40.0; 20.0; 30.0 ]
    Assert.Equal(14.0, Values.inclusive 0.1 shuffled |> some, 9)
    Assert.Equal(40.0, Values.inclusive 0.75 shuffled |> some, 9)

module Tests.Isolated.MonteCarlo.RandomNumbers

open System.Globalization
open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.AssumptionSet
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.FutureGenerators

// Golden values: every expected draw below was computed by an independent Python implementation of
// the named algorithms (xoshiro256** seeded by four SplitMix64 outputs; a uniform as the top 53 bits
// times 2^-53; Marsaglia's polar method, u·f then v·f; Marsaglia–Tsang gamma, its uniforms taken from
// the generator directly), with Python's own math.log, sqrt and exp. None is obtained from the code
// under test. The Python is reproduced in Tests/Tests.Isolated/MonteCarlo/names/s2-seen-to-fail.md.
// The normal and Student-t draws match the Python bit for bit and are compared exactly.

// -----------------------------------------------------------------------------
// The invented Assumption Set the slice's tests share. Every value is invented.
// -----------------------------------------------------------------------------

let value (v: float) : AssumptionValue = { value = v; convention = None; filledFrom = None; note = None }

let withConvention (c: ReturnConvention) (v: float) : AssumptionValue = { value v with convention = Some c }

// Stocks 7% geometric, volatility 16%, yield 2%; bonds 4% arithmetic, volatility 6%, yield 3%;
// cash 3.5%; inflation 2.5%, volatility 1.5%, persistence 0.5; real cash spread 1%;
// correlations stock–bond 0.2, stock–inflation −0.1, bond–inflation −0.3.
let invented: AssumptionSet =
    { name = "Invented"
      source = "invented for tests"
      asOf = Some "2026-09-30"
      period = None
      stocks =
        { expectedReturn = withConvention Geometric 0.07
          volatility = value 0.16
          incomeYield = value 0.02 }
      bonds =
        { expectedReturn = withConvention Arithmetic 0.04
          volatility = value 0.06
          incomeYield = value 0.03 }
      cashReturn = value 0.035
      inflationRate = value 0.025
      inflationVolatility = value 0.015
      inflationPersistence = value 0.5
      realCashSpread = value 0.01
      correlations =
        { stockBond = value 0.2
          stockInflation = value -0.1
          bondInflation = value -0.3 } }

let asOfMonth = Month.create 2027 1

// As-of inflation 3%, the set's own stock–bond correlation, both switches off.
let settings: LognormalSettings =
    { firstMonth = asOfMonth
      asOfInflation = 0.03
      stockBondCorrelation = 0.2
      fatTailDegreesOfFreedom = None
      parameterUncertainty = None }

let orFail (r: Result<'T, MonteCarloError>) : 'T = r |> Result.defaultWith (fun e -> failwith ((toAppError e).ToMessage()))

let generator (set: AssumptionSet) (s: LognormalSettings) = LognormalGenerator.create set s |> orFail

let future (g: LognormalGenerator) (futureSet: FutureSetId) (n: int) (months: int) : Future =
    g |> LognormalGenerator.generate futureSet n months |> orFail

let show (xs: float seq) = xs |> Seq.map (fun x -> x.ToString("R", CultureInfo.InvariantCulture)) |> String.concat "; "

let assertClose (tolerance: float) (expected: float[]) (actual: float[]) =
    let close = expected.Length = actual.Length && Array.forall2 (fun (e: float) a -> abs (e - a) <= tolerance) expected actual
    if not close then
        Assert.Fail $"Expected (within {tolerance}): [{show expected}]\nActual: [{show actual}]"

/// The same 64 bits, element by element (NaN payloads included).
let assertBits (expected: float[]) (actual: float[]) =
    let bits (xs: float[]) = xs |> Array.map System.BitConverter.DoubleToInt64Bits
    if bits expected <> bits actual then
        Assert.Fail $"Expected (bit for bit): [{show expected}]\nActual: [{show actual}]"

// =============================================================================
// REQ-MC-5.4 seeds and golden draws
// =============================================================================

// The seed is the set's code (training 1, validation 2, test 3) in the top four bits, the draw
// stream's code (monthly 1, chi-square 2, parameters 3) from bit 52, and n in the low bits.
[<Fact>]
let ``REQ-MC-5.4 a stated set and n give the stated seed`` () =
    Assert.Equal(0x1010000000000003UL, Rng.seedFor Training Rng.Monthly 3)
    Assert.Equal(0x2030000000000007UL, Rng.seedFor Validation Rng.Parameter 7)
    Assert.Equal(0x3020000000003039UL, Rng.seedFor Test Rng.ChiSquare 12345)

// Future 500 (0x1F4) is generated alone from a fresh generator, and as the 501st of Futures 0 to 1000 from one
// generator. With every correlation zero, a month's stock log return less its monthly mean, over its
// standard deviation, is the month's first normal draw; both Futures' first months read back the first
// normal of the stated seed 0x10100000000001F4 (to 1e-9, the read-back being through log), and their
// paths are the same bits.
[<Fact>]
let ``REQ-MC-5.4 the seed of Future n is the same whether n is asked for alone or among a thousand other Futures of the set`` () =
    let uncorrelated =
        { invented with
            correlations =
                { stockBond = value 0.0
                  stockInflation = value 0.0
                  bondInflation = value 0.0 } }
    let s = { settings with stockBondCorrelation = 0.0 }
    let alone = future (generator uncorrelated s) Training 500 12
    let g = generator uncorrelated s
    let among = Array.init 1001 (fun n -> future g Training n 12) |> Array.item 500
    let p = ParameterConversion.forAssumptionSet uncorrelated 0.03 |> orFail
    let firstNormal (f: Future) = (log (1.0 + f.stockTotal[0]) - p.stock.mean) / sqrt p.stock.variance
    let stated = Normal.next (Normal.create 0x10100000000001F4UL)
    assertClose 1e-9 [| stated; stated |] [| firstNormal alone; firstNormal among |]
    assertBits (Array.concat [ alone.stockTotal; alone.bondTotal; alone.cash; alone.inflation ]) (Array.concat [ among.stockTotal; among.bondTotal; among.cash; among.inflation ])

// A negative n, widened to 64 bits, would fill the set's and stream's bits: -1 would give the same seed in
// every set. It is refused; so is Future -1 itself, before any parameter is drawn.
[<Fact>]
let ``REQ-MC-5.6 a negative Future number is given no seed, so it cannot take a seed of another set`` () =
    let refused (set: FutureSetId) =
        try
            Rng.seedFor set Rng.Monthly -1 |> ignore
            false
        with :? System.ArgumentOutOfRangeException ->
            true
    Assert.Equal<bool list>([ true; true; true ], [ Training; Validation; Test ] |> List.map refused)
    Assert.Equal(0x302000007FFFFFFFUL, Rng.seedFor Test Rng.ChiSquare System.Int32.MaxValue)

[<Fact>]
let ``REQ-MC-5.4 a negative Future number is refused, with parameter uncertainty off or on`` () =
    let uncertain = { settings with parameterUncertainty = Some { stockSd = 0.02; bondSd = 0.01 } }
    for s in [ settings; uncertain ] do
        match generator invented s |> LognormalGenerator.generate Training -1 12 with
        | Error(FutureNumberNegative n) -> Assert.Equal(-1, n)
        | Error e -> Assert.Fail $"Wrong error. {(toAppError e).ToMessage()}"
        | Ok _ -> Assert.Fail "Expected failure; got success"

// =============================================================================
// REQ-MC-5.4 the fdlibm 5.3 ports, bit for bit
// =============================================================================

// Expected bits from Java 21's StrictMath.log and StrictMath.exp, which are specified as fdlibm 5.3's
// results (the program is in names/s2-seen-to-fail.md). Arguments: one or more on each branch of
// e_log.c — zero, infinity, subnormal (rescaled by 2^54, with |f| < 2^-20 and not),
// |f| < 2^-20 with f = 0 and k = 0, f = 0 and k ≠ 0, f ≠ 0 and k = 0, f ≠ 0 and k ≠ 0, and the
// polynomial with i > 0 and i ≤ 0, each with k = 0 and k ≠ 0 — and the largest double.
let private logGolden: (float * int64) list =
    [ 0.0, 0xfff0000000000000L
      -0.0, 0xfff0000000000000L
      System.Double.PositiveInfinity, 0x7ff0000000000000L
      System.Double.Epsilon, 0xc0874385446d71c3L
      1e-310, 0xc0864e69394d9508L
      2.2250738585072014e-308, 0xc086232bdd7abcd2L
      1e-300, 0xc085963447f87fb5L
      0.1, 0xc0026bb1bbb55515L
      0.5, 0xbfe62e42fefa39efL
      0.7, 0xbfd6d3c324e13f50L
      0.75, 0xbfd269621134db92L
      0.9, 0xbfbaf8e8210a415cL
      1.0, 0x0L
      1.0000001, 0x3e7ad7f2847b6492L
      0.9999999, 0xbe7ad7f2b1049b9fL
      2.0, 0x3fe62e42fefa39efL
      2.0000002, 0x3fe62e4334aa1ef8L
      1.1, 0x3fb8663f793c46ccL
      1.3, 0x3fd0ca937be1b9dcL
      1.38, 0x3fd49d041be0ce30L
      1.4, 0x3fd588c2d913348eL
      1.42, 0x3fd6712984ec8f15L
      1.5, 0x3fd9f323ecbf984cL
      3.0, 0x3ff193ea7aad030aL
      10.0, 0x40026bb1bbb55516L
      1e300, 0x4085963447f87fb5L
      System.Double.MaxValue, 0x40862e42fefa39efL ]

// e_exp.c's branches: ±infinity (and NaN, checked as NaN), overflow (above 709.78…) and underflow (below −745.13…),
// |x| < 2^-28, |x| ≤ ½ln2 (k = 0), ½ln2 < |x| < 1.5 ln2 (k = ±1), larger |x| (k from x/ln2), a
// result scaled by 2^k with k ≥ −1021 and, for subnormal results, k < −1021; the overflow edge.
let private expGolden: (float * int64) list =
    [ System.Double.PositiveInfinity, 0x7ff0000000000000L
      System.Double.NegativeInfinity, 0x0L
      0.0, 0x3ff0000000000000L
      1e-10, 0x3ff000000006df38L
      -1e-10, 0x3feffffffff24190L
      1e-5, 0x3ff0000a7c5e340eL
      0.3, 0x3ff599058c8c1a96L
      -0.3, 0x3fe7b4c869c37c05L
      0.5, 0x3ffa61298e1e069cL
      -0.5, 0x3fe368b2fc6f960aL
      1.0, 0x4005bf0a8b14576aL
      -1.0, 0x3fd78b56362cef38L
      5.0, 0x40628d389970338fL
      -5.0, 0x3f7b993fe00d5376L
      100.0, 0x48f3494a9b171bf5L
      -100.0, 0x36ea8c1f14e2af5dL
      709.0, 0x7fdd422d2be5dc9bL
      709.782712893384, 0x7fefffffffffff2aL
      710.0, 0x7ff0000000000000L
      -708.0, 0x0017c8ab2288c9abL
      -720.0, 0x0000000993b4dc95L
      -740.0, 0x0000000000000055L
      -745.0, 0x0000000000000001L
      -745.2, 0x0L
      -746.0, 0x0L ]

let private bitsOf (f: float -> float) (golden: (float * int64) list) =
    let expected = golden |> List.map (snd >> System.BitConverter.Int64BitsToDouble) |> Array.ofList
    let actual = golden |> List.map (fst >> f) |> Array.ofList
    expected, actual

[<Fact>]
let ``REQ-MC-5.4 the build's log gives fdlibm 5.3's bits at arguments on each of its branches`` () =
    // A NaN's sign and payload are the platform's, so the negative and NaN arguments are checked as NaN.
    let expected, actual = bitsOf DeterministicMath.log logGolden
    assertBits expected actual
    Assert.True(System.Double.IsNaN(DeterministicMath.log -1.0) && System.Double.IsNaN(DeterministicMath.log nan), "log of a negative or NaN is NaN")

[<Fact>]
let ``REQ-MC-5.4 the build's exp gives fdlibm 5.3's bits at arguments on each of its branches`` () =
    let expected, actual = bitsOf DeterministicMath.exp expGolden
    assertBits expected actual
    Assert.True(System.Double.IsNaN(DeterministicMath.exp nan), "exp of NaN is NaN")

// Seed 0x1010000000000000 is training Future 0's monthly stream.
let goldenNormals =
    [| -1.144859106178613
       -0.8440741584847526
       0.7963574974044438
       0.016253561263491107
       -1.1704135812258525
       -1.6726592541069867
       0.17129948453956936
       -0.42627000886935174
       1.0352897559742797
       -0.9941719954042457 |]

[<Fact>]
let ``REQ-MC-5.4 a stated seed gives the stated first ten standard normal draws`` () =
    let stream = Normal.create 0x1010000000000000UL
    let draws = Array.init 10 (fun _ -> Normal.next stream)
    assertClose 0.0 goldenNormals draws

// A Student-t draw as the generator forms one: the normal draw times sqrt((nu − 2) / W), W a
// chi-square with nu degrees of freedom (2 × Gamma(nu/2)) from its own stream, so the draw has the
// normal's variance. Normals from seed 0x1010000000000000 (above), W from seed 0x1020000000000000.
let private studentT (degrees: float) =
    let normals = Normal.create 0x1010000000000000UL
    let chiSquare = Normal.create 0x1020000000000000UL
    Array.init 10 (fun _ ->
        let z = Normal.next normals
        z * StudentT.draw chiSquare degrees)

// Gamma(shape, 1) by Marsaglia–Tsang from the chi-square stream of training Future 0, seed
// 0x1020000000000000, its normals and uniforms from the one stream (Java reference, StrictMath).
[<Fact>]
let ``REQ-MC-5.4 a stated seed gives the stated first five Gamma draws for shapes 1, 2.5 and 5`` () =
    let draws (shape: float) =
        let stream = Normal.create 0x1020000000000000UL
        Array.init 5 (fun _ -> Gamma.next stream shape)
    assertBits
        [| 0.07408856909035; 0.3501897477107049; 0.16831403936733597; 0.1278419089508823; 0.6874323044855702
           0.7820101453093704; 1.542232537882136; 1.0923093045635717; 0.9706741983370222; 2.2039319816303102
           2.4231249478057117; 3.7174569149058008; 2.9777990491028774; 2.7658864109498604; 4.721258112060758 |]
        (Array.concat [ draws 1.0; draws 2.5; draws 5.0 ])

[<Fact>]
let ``REQ-MC-5.4 a stated seed gives the stated first ten Student-t draws for 5 degrees of freedom`` () =
    let expected =
        [| -1.5855921196076574
           -0.8324368615688242
           0.9332132279179142
           0.020204933212662438
           -0.9655747239016533
           -1.0535789034042335
           0.088389409608868
           -0.41975744623289635
           0.8342565652153503
           -0.6307704965147636 |]
    assertClose 0.0 expected (studentT 5.0)

[<Fact>]
let ``REQ-MC-5.4 a stated seed gives the stated first ten Student-t draws for 10 degrees of freedom`` () =
    let expected =
        [| -1.4709372088389834
           -0.8755634588308456
           0.9229759300110867
           0.019546155879467387
           -1.0773094669167194
           -1.2740393826877845
           0.11272212885831337
           -0.44173366340111114
           0.937728293175269
           -0.7612097601625828 |]
    assertClose 0.0 expected (studentT 10.0)

// Training Future 0's parameter stream is seed 0x1030000000000000; its first two normals are
// 0.2841271498079039 and 0.3754816431865095. With the set's stock 7% and bond 4% and standard
// deviations 2 and 1 points, the drawn returns are 0.07 + 0.02 × 0.2841271498079039 =
// 0.07568254299615808 and 0.04 + 0.01 × 0.3754816431865095 = 0.043754816431865094. With zero
// volatility a month's return is (1 + drawn)^(1/12) − 1, so the drawn return is read back as
// (1 + the month's return)^12 − 1.
[<Fact>]
let ``REQ-MC-5.4 with parameter uncertainty on, a stated seed, stated set expected returns and stated standard deviations give the stated drawn stock and bond expected returns`` () =
    let still =
        { invented with
            stocks = { invented.stocks with volatility = value 0.0 }
            bonds = { invented.bonds with volatility = value 0.0 }
            inflationVolatility = value 0.0 }
    let s = { settings with parameterUncertainty = Some { stockSd = 0.02; bondSd = 0.01 } }
    let f = future (generator still s) Training 0 1
    let drawnStock = (1.0 + f.stockTotal[0]) ** 12.0 - 1.0
    let drawnBond = (1.0 + f.bondTotal[0]) ** 12.0 - 1.0
    assertClose 1e-13 [| 0.07568254299615808; 0.043754816431865094 |] [| drawnStock; drawnBond |]

// The golden draws above are reproduced by xoshiro256** seeded through SplitMix64, Marsaglia's polar
// method and Marsaglia–Tsang's gamma, so those are the names the code version must carry.
[<Fact>]
let ``REQ-MC-5.4 the code version names the build's random number generator and its normal and Student-t draw algorithms`` () =
    let identity = (generator invented settings :> IFutureGenerator).Identity
    let named = [ "xoshiro256"; "splitmix64"; "polar"; "marsaglia-tsang" ]
    let missing = named |> List.filter (fun name -> not (ModelVersion.generatorIdentity.Contains name))
    Assert.Equal<string list>([], missing)
    Assert.StartsWith(ModelVersion.generatorIdentity, identity)

// =============================================================================
// REQ-MC-5.6 disjoint Future sets
// =============================================================================

[<Fact>]
let ``REQ-MC-5.6 no seed is shared between any two of the training, validation and test sets, checked over the first ten thousand Futures of each`` () =
    let seeds (set: FutureSetId) =
        [ Rng.Monthly; Rng.ChiSquare; Rng.Parameter ]
        |> List.collect (fun stream -> [ 0..9999 ] |> List.map (Rng.seedFor set stream))
        |> Set.ofList
    let training, validation, test = seeds Training, seeds Validation, seeds Test
    // Three streams of ten thousand Futures each: 30,000 distinct seeds per set.
    Assert.Equal(30000, training.Count)
    Assert.Equal(30000, validation.Count)
    Assert.Equal(30000, test.Count)
    Assert.Empty(Set.intersect training validation)
    Assert.Empty(Set.intersect training test)
    Assert.Empty(Set.intersect validation test)

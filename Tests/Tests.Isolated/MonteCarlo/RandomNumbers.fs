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

[<Fact>]
let ``REQ-MC-5.4 the seed of Future n is the same whether n is asked for alone or among a thousand other Futures of the set`` () =
    let alone = Rng.seedFor Training Rng.Monthly 500
    let among = [ 0..1000 ] |> List.map (Rng.seedFor Training Rng.Monthly) |> List.item 500
    // 500 is 0x1F4.
    Assert.Equal(0x10100000000001F4UL, alone)
    Assert.Equal(0x10100000000001F4UL, among)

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

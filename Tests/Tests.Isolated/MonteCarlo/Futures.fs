module Tests.Isolated.MonteCarlo.Futures

open System.Text.Json.Nodes
open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.AssumptionSet
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.FutureGenerators
open Ui.InterfaceBridge.BoundaryConverters
open Tests.Isolated.MonteCarlo.RandomNumbers

// Every expected value is the spec's arithmetic (REQ-MC-5.1, REQ-MC-5.3) on the invented set in
// RandomNumbers.fs, or a figure of Specs/Data/MonteCarloAssumptionSets.md, computed by hand or by the
// independent Python reference reproduced in names/s2-seen-to-fail.md (its own geometric solve,
// Cholesky factor, polar-method normals, Python's math.log/exp and (1 + r) ** (1/12)). The generated
// Futures' golden values, compared bit for bit, come from the independent Java reference in the same
// file (Java's StrictMath, which is fdlibm 5.3, the monthly rate by the Newton iteration it states).
// None is obtained from the code under test.
//
// The invented set, converted by hand (Python reference):
//   stock 7% geometric, sigma 16%: s^2 = 0.021645284113130783 (A = 0.08164311800390833), log mean
//     ln(1.07) = 0.06765864847381486; monthly mean 0.005638220706151238, variance 0.0018037736760942319.
//   bond 4% arithmetic, sigma 6%: s^2 = ln(1 + 0.0036/1.0816) = 0.0033228754960769546, log mean
//     ln(1.04) − s^2/2 = 0.03755927540524285; monthly 0.003129939617103571, 0.0002769062913397462.
//   inflation 2.5%: monthly mean 1.025^(1/12) − 1 = 0.002059836269842741.
//   persistence 0.5: sum_{k=1..11} (12 − k) 0.5^k = 10.00048828125, so the deviation variance is
//     0.015^2 / (12 + 2 × 10.00048828125) = 7.031035429826971e-06 and the shock variance
//     × (1 − 0.25) = 5.273276572370228e-06 (shock sd 0.0022963615944293766).
//   real cash spread 1%: monthly 1.01^(1/12) − 1 = 0.0008295381143461622.

// A monthly rate is a twelfth root near 1, less one: its last bit is 2.2e-16 (one unit in the last
// place of 1.0), and the spec does not ask for the root correctly rounded, so rates and the values
// built on them are compared within two such units. (1.025^(1/12) − 1 is 0.0020598362698428556...,
// within half a unit of the midpoint between the two nearest doubles.)
let private rateTolerance = 5e-16

let private stockMonthlyMean = 0.005638220706151238
let private stockMonthlyVariance = 0.0018037736760942319
let private bondMonthlyMean = 0.003129939617103571
let private bondMonthlyVariance = 0.0002769062913397462
let private inflationMonthlyMean = 0.002059836269842741
let private deviationVariance = 7.031035429826971e-06
let private shockVariance = 5.273276572370228e-06
let private cashSpreadMonthly = 0.0008295381143461622

let private uncorrelated =
    { invented with
        correlations =
            { stockBond = value 0.0
              stockInflation = value 0.0
              bondInflation = value 0.0 } }

let private uncorrelatedSettings = { settings with stockBondCorrelation = 0.0 }

let private exemplarSets =
    lazy
        (match MonteCarloDataConverters.embeddedAssumptionSets () with
         | Ok s -> s
         | Error e -> failwith (e.ToMessage()))

let private exemplar (name: string) =
    exemplarSets.Value |> AssumptionSet.tryFind name |> Option.defaultWith (fun () -> failwith $"no set {name}")

// Each listed parameter of a set, by name, in the order of REQ-MC-5.2.
let private parameters (set: AssumptionSet) : (string * AssumptionValue) list =
    [ "stock return", set.stocks.expectedReturn
      "stock volatility", set.stocks.volatility
      "stock income yield", set.stocks.incomeYield
      "bond return", set.bonds.expectedReturn
      "bond volatility", set.bonds.volatility
      "bond income yield", set.bonds.incomeYield
      "cash return", set.cashReturn
      "inflation rate", set.inflationRate
      "inflation volatility", set.inflationVolatility
      "inflation persistence", set.inflationPersistence
      "stock–bond", set.correlations.stockBond
      "stock–inflation", set.correlations.stockInflation
      "bond–inflation", set.correlations.bondInflation ]

let private setNames = [ "Vanguard"; "J.P. Morgan"; "BlackRock"; "Historical" ]

// Every (set, parameter, filledFrom) of the exemplar sets.
let private fills () =
    setNames
    |> List.collect (fun name -> exemplar name |> parameters |> List.map (fun (item, v) -> name, item, v.filledFrom))

// --- statistics --------------------------------------------------------------

let private mean (xs: float[]) = Array.average xs

let private variance (xs: float[]) =
    let m = mean xs
    (xs |> Array.sumBy (fun x -> (x - m) * (x - m))) / float (xs.Length - 1)

let private correlation (xs: float[]) (ys: float[]) =
    let mx, my = mean xs, mean ys
    let sxy = Array.fold2 (fun acc x y -> acc + (x - mx) * (y - my)) 0.0 xs ys
    let sxx = xs |> Array.sumBy (fun x -> (x - mx) * (x - mx))
    let syy = ys |> Array.sumBy (fun y -> (y - my) * (y - my))
    sxy / sqrt (sxx * syy)

// One check: an estimate against what was asked, within four of its standard errors.
type private Check = { label: string; asked: float; estimate: float; standardError: float }

let private assertWithinFour (checks: Check list) =
    let outside = checks |> List.filter (fun c -> abs (c.estimate - c.asked) > 4.0 * c.standardError)
    let describe (c: Check) =
        $"{c.label}: asked {c.asked}, measured {c.estimate}, {(c.estimate - c.asked) / c.standardError:F2} standard errors"
    if not outside.IsEmpty then
        Assert.Fail(outside |> List.map describe |> String.concat "\n")

// 240,000 months (20,000 years) of one Future.
let private longMonths = 240000

let private logReturns (xs: float[]) = xs |> Array.map (fun r -> log (1.0 + r))

// The inflation shock of months 2 onward: (i_t − m) − phi (i_{t−1} − m), m and phi as asked.
let private shocks (phi: float) (m: float) (inflation: float[]) =
    Array.init (inflation.Length - 1) (fun t -> (inflation[t + 1] - m) - phi * (inflation[t] - m))

// Standard errors. For n independent normal draws of variance v: the mean's is sqrt(v/n) and the sample
// variance's v sqrt(2/(n − 1)); a correlation's is (1 − rho^2)/sqrt(n). For an AR(1) series of
// persistence phi, the mean's is multiplied by sqrt((1 + phi)/(1 − phi)) and the variance's by
// sqrt((1 + phi^2)/(1 − phi^2)).
let private meanError (v: float) (n: int) (phi: float) = sqrt (v / float n * (1.0 + phi) / (1.0 - phi))
let private varianceError (v: float) (n: int) (phi: float) = v * sqrt (2.0 / float (n - 1) * (1.0 + phi * phi) / (1.0 - phi * phi))
let private correlationError (rho: float) (n: int) = (1.0 - rho * rho) / sqrt (float n)

let private correlationChecks (f: Future) (asked: float * float * float) (errorScale: float) =
    let sb, si, bi = asked
    let stock = logReturns f.stockTotal |> Array.skip 1
    let bond = logReturns f.bondTotal |> Array.skip 1
    let shock = shocks 0.5 inflationMonthlyMean f.inflation
    let n = shock.Length
    [ { label = "stock–bond"; asked = sb; estimate = correlation stock bond; standardError = errorScale * correlationError sb n }
      { label = "stock–inflation"; asked = si; estimate = correlation stock shock; standardError = errorScale * correlationError si n }
      { label = "bond–inflation"; asked = bi; estimate = correlation bond shock; standardError = errorScale * correlationError bi n } ]

// =============================================================================
// REQ-MC-5.1 the four monthly series
// =============================================================================

[<Fact>]
let ``REQ-MC-5.1 a Future has one stock, bond, cash and inflation return for each month from the as-of month to the horizon`` () =
    // A 50-year horizon from January 2027: 600 months.
    let f = future (generator invented settings) Training 0 600
    Assert.Equal(asOfMonth, f.firstMonth)
    Assert.Equal(600, f.months)
    Assert.Equal<int list>([ 600; 600; 600; 600 ], [ f.stockTotal.Length; f.bondTotal.Length; f.cash.Length; f.inflation.Length ])
    let finite = Array.forall System.Double.IsFinite
    Assert.True(finite f.stockTotal && finite f.bondTotal && finite f.cash && finite f.inflation, "every month's four values are numbers")

// Training Future 0 draws its monthly normals from seed 0x1010000000000000, the golden normals of
// RandomNumbers.fs, three a month in the order stock, bond, inflation. With every correlation zero,
// month t's stock log return is 0.005638220706151238 + sqrt(0.0018037736760942319) z(3t), and the
// bond's 0.003129939617103571 + sqrt(0.0002769062913397462) z(3t + 1); e to each, less one, is
// (Java reference, bit for bit): stock −0.042074170681603906, 0.006348590792937481, 0.012997195325890942;
// bond −0.010856515712233228, −0.0162134531340431, −0.003955563188176137.
[<Fact>]
let ``REQ-MC-5.1 a month's stock and bond returns are e to that month's drawn log return, less one`` () =
    let f = future (generator uncorrelated uncorrelatedSettings) Training 0 3
    assertBits [| -0.042074170681603906; 0.006348590792937481; 0.012997195325890942 |] f.stockTotal
    assertBits [| -0.010856515712233228; -0.0162134531340431; -0.003955563188176137 |] f.bondTotal

// The deviation before month 1 is 1.03^(1/12) − 1 − m = 0.0024662697723036864 − 0.002059836269842741.
// Each month: deviation = 0.5 × previous deviation + 0.0022963615944293766 × z(3t + 2), the golden
// normals 0.7963574974044438, −0.42627000886935174, ... ; inflation = m + deviation (Java reference,
// bit for bit): 0.004091777793548782, −0.0007652234400023, 0.0030247060496458285.
[<Fact>]
let ``REQ-MC-5.1 a month's inflation is the monthly mean plus persistence times the previous month's deviation from the mean, plus that month's shock`` () =
    let f = future (generator uncorrelated uncorrelatedSettings) Training 0 3
    assertBits [| 0.004091777793548782; -0.0007652234400023; 0.0030247060496458285 |] f.inflation

// With no inflation volatility there is no shock, so month t's deviation is 0.5^t × d0, where
// d0 = 1.06^(1/12) − 1 − 1.025^(1/12) + 1 = 0.0028077142955003076. Inflation is m + 0.5 d0,
// m + 0.25 d0, m + 0.125 d0 (Python): 0.0034636934175928946, 0.0027617648437178177, 0.0024108005567802793.
[<Fact>]
let ``REQ-MC-5.1 the deviation before the first month is the configured as-of inflation less the expected rate, both converted to monthly rates`` () =
    let calm = { invented with inflationVolatility = value 0.0 }
    let f = future (generator calm { settings with asOfInflation = 0.06 }) Training 0 3
    assertClose rateTolerance [| 0.0034636934175928946; 0.0027617648437178177; 0.0024108005567802793 |] f.inflation

// As-of inflation 2.5%, the expected rate: the deviation before month 1 is 0, so month 1's
// inflation is m + 0.0022963615944293766 × 0.7963574974044438 = 0.0038885610423181976 (Python).
[<Fact>]
let ``REQ-MC-5.1 with as-of inflation equal to the expected rate the first month's inflation is the monthly mean plus its shock`` () =
    let f = future (generator uncorrelated { uncorrelatedSettings with asOfInflation = 0.025 }) Training 0 1
    assertClose rateTolerance [| 0.0038885610423181976 |] f.inflation

[<Fact>]
let ``REQ-MC-5.1 a month's cash return is that month's inflation plus the set's monthly real cash spread`` () =
    let f = future (generator invented settings) Training 0 120
    let spreads = Array.map2 (fun c i -> c - i) f.cash f.inflation
    assertClose 1e-15 (Array.create 120 cashSpreadMonthly) spreads

// The as-of inflation becomes monthly as (1 + r)^(1/12) − 1, which has no value at or below −100%.
[<Fact>]
let ``REQ-MC-5.1 an as-of inflation of -100 percent or less is refused, as it has no monthly rate`` () =
    let refusal (asOf: float) =
        match LognormalGenerator.create invented { settings with asOfInflation = asOf } with
        | Error(AsOfInflationNotAboveMinusOne r) -> Some r
        | Error e -> Assert.Fail $"Wrong error. {(toAppError e).ToMessage()}"; None
        | Ok _ -> None
    Assert.Equal<float option list>([ Some -1.0; Some -1.5; None ], [ refusal -1.0; refusal -1.5; refusal -0.5 ])

// =============================================================================
// REQ-MC-5.2 the Assumption Set
// =============================================================================

// Specs/Data/MonteCarloAssumptionSets.md: each set's source, and the date it states for it.
[<Fact>]
let ``REQ-MC-5.2 each exemplar Assumption Set names its stated source and that source's stated publication date`` () =
    let named (name: string) (sourceText: string) (dateText: string) =
        let set = exemplar name
        name, set.source.Contains sourceText && set.source.Contains dateText
    let checks =
        [ named "Vanguard" "Vanguard Capital Markets Model" "as of September 30, 2026"
          named "J.P. Morgan" "J.P. Morgan Asset Management, 2027 Long-Term Capital Market Assumptions" "released 2026-10-19"
          named "BlackRock" "BlackRock Investment Institute, Capital Market Assumptions" "November 2026"
          named "Historical" "MarketHistory.csv" "1954-01 to 2023-06" ]
    Assert.Equal<(string * bool) list>(setNames |> List.map (fun n -> n, true), checks)
    // Every forecast is of US markets as of 2026-09-30; the Historical set covers 1954-01 to 2023-06.
    Assert.Equal<string option list>(
        [ Some "2026-09-30"; Some "2026-09-30"; Some "2026-09-30"; None ],
        setNames |> List.map (fun n -> (exemplar n).asOf))
    Assert.Equal(Some("1954-01", "2023-06"), (exemplar "Historical").period)

// The md's summary table, as fractions, in the order of `parameters`; and each stock and bond
// return's convention (Geo or Arith).
[<Fact>]
let ``REQ-MC-5.2 each exemplar Assumption Set gives every listed parameter, and each stock and bond expected return states whether it is geometric or arithmetic`` () =
    let table =
        [ "Vanguard", [ 0.057; 0.148; 0.0111; 0.056; 0.063; 0.0505; 0.037; 0.02; 0.017; 0.549; 0.03; -0.20; -0.12 ]
          "J.P. Morgan", [ 0.075; 0.1796; 0.0111; 0.056; 0.0468; 0.0505; 0.032; 0.024; 0.0187; 0.549; 0.30; -0.01; -0.24 ]
          "BlackRock", [ 0.0878; 0.1939; 0.0111; 0.0505; 0.0474; 0.0505; 0.0381; 0.02; 0.017; 0.549; -0.06; -0.20; -0.12 ]
          "Historical", [ 0.1094; 0.1702; 0.0295; 0.0549; 0.0933; 0.0561; 0.0425; 0.0356; 0.0285; 0.549; 0.03; -0.20; -0.12 ] ]
    let actual = setNames |> List.map (fun n -> n, exemplar n |> parameters |> List.map (fun (_, v) -> v.value))
    Assert.Equal<(string * float list) list>(table, actual)
    let conventions =
        setNames
        |> List.map (fun n -> let s = exemplar n in n, s.stocks.expectedReturn.convention, s.bonds.expectedReturn.convention)
    Assert.Equal<(string * ReturnConvention option * ReturnConvention option) list>(
        [ "Vanguard", Some Geometric, Some Geometric
          "J.P. Morgan", Some Geometric, Some Geometric
          "BlackRock", Some Arithmetic, Some Arithmetic
          "Historical", Some Geometric, Some Geometric ],
        conventions)

// A missing parameter is refused, naming the set and the parameter: an invented set whose stock
// return states no convention; the exemplar file with Vanguard's bond volatility removed; and with
// J.P. Morgan's whole inflation group removed, its first parameter, the inflation rate.
[<Fact>]
let ``REQ-MC-5.2 an Assumption Set missing a listed parameter fails, naming the set and the parameter`` () =
    let noConvention = { invented with stocks = { invented.stocks with expectedReturn = value 0.07 } }
    match AssumptionSet.create None [ noConvention ] with
    | Error(AssumptionSetConventionMissing(set, item)) -> Assert.Equal(("Invented", "the stock return"), (set, item))
    | Error e -> Assert.Fail $"Wrong error. {(toAppError e).ToMessage()}"
    | Ok _ -> Assert.Fail "Expected failure; got success"
    let json =
        match EmbeddedData.assumptionSetsJson () with
        | Ok j -> j
        | Error e -> failwith ((toAppError e).ToMessage())
    let without (set: int) (group: string) (field: string option) =
        let root = JsonNode.Parse json
        match field with
        | Some f -> root["sets"].[set].[group].AsObject().Remove f |> ignore
        | None -> root["sets"].[set].AsObject().Remove group |> ignore
        match MonteCarloDataConverters.readAssumptionSets (root.ToJsonString()) with
        | Error(:? MonteCarloError as e) when (e.IsAssumptionSetParameterMissing) ->
            match e with
            | AssumptionSetParameterMissing(name, item) -> Some(name, item)
            | _ -> None
        | Error e -> Assert.Fail $"Wrong error. {e.ToMessage()}"; None
        | Ok _ -> Assert.Fail "Expected failure; got success"; None
    Assert.Equal(Some("Vanguard", "bond volatility"), without 0 "bonds" (Some "volatility"))
    Assert.Equal(Some("J.P. Morgan", "inflation rate"), without 1 "inflation" None)

// Cash less inflation, by hand: Vanguard 3.70 − 2.00 = 1.70; J.P. Morgan 3.20 − 2.40 = 0.80;
// BlackRock 3.81 − 2.00 = 1.81; Historical 4.25 − 3.56 = 0.69. A generated month's cash less its
// inflation is that spread's monthly rate (Python, (1 + spread)^(1/12) − 1): 0.0014057468926966799,
// 0.0006642346436225299, 0.0014959632659397037, 0.0005731895386635877.
[<Fact>]
let ``REQ-MC-5.2 the real cash spread is the set's expected cash return less its expected inflation`` () =
    let spreads = setNames |> List.map (fun n -> (exemplar n).realCashSpread.value)
    assertClose 1e-12 [| 0.017; 0.008; 0.0181; 0.0069 |] (Array.ofList spreads)
    let monthly =
        setNames
        |> List.map (fun n ->
            let set = exemplar n
            let f = future (generator set { settings with stockBondCorrelation = set.correlations.stockBond.value }) Training 0 1
            f.cash[0] - f.inflation[0])
    assertClose 1e-15 [| 0.0014057468926966799; 0.0006642346436225299; 0.0014959632659397037; 0.0005731895386635877 |] (Array.ofList monthly)

// The md marks these values filled from another set, naming it.
[<Fact>]
let ``REQ-MC-5.2 a value filled from another set is marked filled and names that set`` () =
    let expected =
        [ "Vanguard", "inflation persistence", Some "Historical"
          "Vanguard", "stock–bond", Some "Historical"
          "Vanguard", "stock–inflation", Some "Historical"
          "Vanguard", "bond–inflation", Some "Historical"
          "J.P. Morgan", "inflation persistence", Some "Historical"
          "BlackRock", "inflation rate", Some "Vanguard"
          "BlackRock", "inflation volatility", Some "Vanguard"
          "BlackRock", "inflation persistence", Some "Historical"
          "BlackRock", "stock–inflation", Some "Historical"
          "BlackRock", "bond–inflation", Some "Historical" ]
    let fromSets = fills () |> List.filter (fun (_, _, f) -> f |> Option.exists (fun s -> List.contains s setNames))
    Assert.Equal<(string * string * string option) list>(expected, fromSets)

// The md's income yields of the three forecast sets are filled from outside sources it names: the
// S&P 500's indicated dividend yield from S&P Dow Jones Indices' factsheet, and the iShares Core U.S.
// Aggregate Bond ETF's 30-day SEC yield.
[<Fact>]
let ``REQ-MC-5.2 a value filled from an outside source is marked filled and names that source`` () =
    let names (marker: string) (f: string option) = f |> Option.exists (fun s -> s.Contains marker)
    let outside =
        [ "Vanguard"; "J.P. Morgan"; "BlackRock" ]
        |> List.collect (fun n ->
            let s = exemplar n
            [ n, "stock income yield", names "S&P Dow Jones Indices" s.stocks.incomeYield.filledFrom
              n, "bond income yield", names "iShares Core U.S. Aggregate Bond ETF" s.bonds.incomeYield.filledFrom ])
    let unnamed = outside |> List.filter (fun (_, _, ok) -> not ok)
    let describe (n, item, _) =
        let set = exemplar n
        let filled = parameters set |> List.find (fun (i, _) -> i = item) |> snd |> _.filledFrom
        $"{n} {item}: filledFrom {filled}"
    Assert.True(unnamed.IsEmpty, unnamed |> List.map describe |> String.concat "; ")

// Every value the md does not mark filled.
[<Fact>]
let ``REQ-MC-5.2 a value the source publishes is not marked filled`` () =
    let filledInMd =
        set
            [ for n in [ "Vanguard"; "J.P. Morgan"; "BlackRock" ] do
                  yield n, "stock income yield"
                  yield n, "bond income yield"
              yield! [ "Vanguard", "inflation persistence"; "Vanguard", "stock–bond"; "Vanguard", "stock–inflation"; "Vanguard", "bond–inflation" ]
              yield "J.P. Morgan", "inflation persistence"
              yield! [ "BlackRock", "inflation rate"; "BlackRock", "inflation volatility"; "BlackRock", "inflation persistence" ]
              yield! [ "BlackRock", "stock–inflation"; "BlackRock", "bond–inflation" ] ]
    let published = fills () |> List.filter (fun (n, item, _) -> not (filledInMd.Contains(n, item)))
    // 4 sets × 13 parameters, 16 of them filled: 3 × 2 yields, Vanguard 4, J.P. Morgan 1, BlackRock 5.
    Assert.Equal(36, published.Length)
    let marked = published |> List.filter (fun (_, _, f) -> f.IsSome)
    Assert.Equal<(string * string * string option) list>([], marked)
    let spreadsMarked = setNames |> List.filter (fun n -> (exemplar n).realCashSpread.filledFrom.IsSome)
    Assert.Equal<string list>([], spreadsMarked)

// The set's correlations all 0.9: determinant 1 − 3(0.81) + 2(0.729) = 0.028, positive definite.
// Stock–bond overridden to −0.9: 1 − 3(0.81) + 2(−0.9)(0.81) = −2.888, not positive semidefinite.
[<Fact>]
let ``REQ-MC-5.2 REQ-MC-5.8 a stock-bond override that leaves the correlations not positive semidefinite fails the Run before any Life is simulated, naming the set and the override`` () =
    let set =
        { invented with
            correlations =
                { stockBond = value 0.9
                  stockInflation = value 0.9
                  bondInflation = value 0.9 } }
    Assert.True(LognormalGenerator.create set { settings with stockBondCorrelation = 0.9 } |> Result.isOk, "the set's own correlations are positive definite")
    match LognormalGenerator.create set { settings with stockBondCorrelation = -0.9 } with
    | Error(AssumptionSetCorrelationsNotPositiveSemidefinite(name, overridden)) -> Assert.Equal(("Invented", -0.9), (name, overridden))
    | Error e -> Assert.Fail $"Wrong error. {(toAppError e).ToMessage()}"
    | Ok _ -> Assert.Fail "Expected failure; got success"

// The set's own stock–bond −0.9 with stock–inflation and bond–inflation 0.9: determinant −2.888.
[<Fact>]
let ``REQ-MC-5.2 a set whose own correlations are not positive semidefinite fails the Run before any Life is simulated, naming the set`` () =
    let set =
        { invented with
            correlations =
                { stockBond = value -0.9
                  stockInflation = value 0.9
                  bondInflation = value 0.9 } }
    match LognormalGenerator.create set { settings with stockBondCorrelation = -0.9 } with
    | Error(AssumptionSetCorrelationsNotPositiveSemidefinite(name, _)) -> Assert.Equal("Invented", name)
    | Error e -> Assert.Fail $"Wrong error. {(toAppError e).ToMessage()}"
    | Ok _ -> Assert.Fail "Expected failure; got success"

// Stock–inflation 0.6, bond–inflation 0.8, stock–bond overridden to 0: the determinant is
// 1 − 0 − 0.36 − 0.64 + 0 = 0, positive semidefinite and singular (inflation's shock is 0.6 of the
// stock draw plus 0.8 of the bond draw).
[<Fact>]
let ``REQ-MC-5.2 REQ-MC-5.8 a stock-bond override that leaves the correlations positive semidefinite but singular lets the Run proceed to generate Futures`` () =
    let set =
        { invented with
            correlations =
                { stockBond = value 0.5
                  stockInflation = value 0.6
                  bondInflation = value 0.8 } }
    match LognormalGenerator.create set { settings with stockBondCorrelation = 0.0 } with
    | Error e -> Assert.Fail $"Expected the Run to proceed; got {(toAppError e).ToMessage()}"
    | Ok g ->
        let f = future g Training 0 12
        Assert.Equal(12, f.months)
        let finite = Array.forall System.Double.IsFinite
        Assert.True(finite f.stockTotal && finite f.bondTotal && finite f.cash && finite f.inflation, "every month's four values are numbers")

// Cholesky–Banachiewicz on stated matrices (Java reference, StrictMath.sqrt, bit for bit):
// [[4, 2, −2], [2, 10, 2], [−2, 2, 6]] factors to [[2, 0, 0], [1, 3, 0], [−1, 1, 2]]; the invented
// set's correlations to [[1, 0, 0], [0.2, 0.9797958971132712, 0], [−0.1, −0.2857738033247041,
// 0.9530652303663865]]. Stock–bond −0.9 with the other two 0.9 (determinant −2.888) has none.
[<Fact>]
let ``REQ-MC-5.2 the Cholesky factor of a positive definite matrix is the stated lower-triangular matrix, and a matrix that is not positive semidefinite has none`` () =
    let entries (m: float[,]) = Array.init 9 (fun k -> m[k / 3, k % 3])
    let factor (m: float list list) = Cholesky.factor (array2D m) |> Option.map entries
    assertBits [| 2.0; 0.0; 0.0; 1.0; 3.0; 0.0; -1.0; 1.0; 2.0 |] (factor [ [ 4.0; 2.0; -2.0 ]; [ 2.0; 10.0; 2.0 ]; [ -2.0; 2.0; 6.0 ] ] |> Option.defaultValue [||])
    assertBits
        [| 1.0; 0.0; 0.0; 0.2; 0.9797958971132712; 0.0; -0.1; -0.2857738033247041; 0.9530652303663865 |]
        (LognormalGenerator.correlationMatrix invented 0.2 |> Cholesky.factor |> Option.map entries |> Option.defaultValue [||])
    Assert.Equal(None, factor [ [ 1.0; -0.9; 0.9 ]; [ -0.9; 1.0; 0.9 ]; [ 0.9; 0.9; 1.0 ] ])

// Design §5.5: a pivot within ±10^-12 of the largest diagonal is taken as zero, and the remainder in its
// column below must then be within 10^-6 of that diagonal. [[1, 1, 0], [1, 1, r], [0, r, 1]] has a zero
// second pivot and remainder r below it.
[<Fact>]
let ``REQ-MC-5.2 a zero pivot is accepted only when the remainder below it is within 10^-6 of the largest diagonal`` () =
    let m (r: float) = array2D [ [ 1.0; 1.0; 0.0 ]; [ 1.0; 1.0; r ]; [ 0.0; r; 1.0 ] ]
    Assert.Equal<bool list>([ true; true; false; false ], [ 0.0; 1e-7; 1e-5; -1e-5 ] |> List.map (fun r -> (Cholesky.factor (m r)).IsSome))

// =============================================================================
// REQ-MC-5.3 annual to monthly
// =============================================================================

// A = 6%, sigma = 15%: s^2 = ln(1 + 0.0225/1.1236) = 0.019827058272564903 and the log mean
// ln(1.06) − s^2/2 = 0.048355378987693376 (Python).
[<Fact>]
let ``REQ-MC-5.3 an arithmetic mean A and volatility sigma give annual log variance s^2 = ln(1 + sigma^2 over (1 + A)^2) and log mean ln(1 + A) less half of s^2`` () =
    match ParameterConversion.annual Arithmetic 0.06 0.15 with
    | Error e -> Assert.Fail $"Expected moments; got {e}"
    | Ok m -> assertClose 1e-15 [| 0.019827058272564903; 0.048355378987693376 |] [| m.variance; m.mean |]

// G = 7%, sigma = 16%: the Python solve (500 iterations of the two equations) gives
// A = 0.08164311800390833 and s^2 = 0.021645284113130783. A is read back as (1 + G) e^(s^2/2) − 1.
[<Fact>]
let ``REQ-MC-5.3 a stated geometric mean and volatility solve to the stated arithmetic mean and log variance within 1e-12`` () =
    match ParameterConversion.annual Geometric 0.07 0.16 with
    | Error e -> Assert.Fail $"Expected moments; got {e}"
    | Ok m ->
        let a = 1.07 * exp (m.variance / 2.0) - 1.0
        assertClose 1e-12 [| 0.08164311800390833; 0.021645284113130783 |] [| a; m.variance |]

// Fixed points (Python, 500 iterations): (G, sigma) -> s^2.
//   (0.07, 0.16) 0.021645284113130783; (0.03, 0.5) 0.17972251272897186;
//   (−0.2, 0.9) 0.5487612183683447; (0.1094, 0.1702) 0.02274654179585676.
// An answer taken before both values settled to 1e-12 would sit further than that from the fixed
// point; the returned s^2 must also satisfy both equations with its A.
[<Fact>]
let ``REQ-MC-5.3 the geometric solve iterates until A and s^2 each change by less than 1e-12, and the result satisfies both equations`` () =
    let cases =
        [ 0.07, 0.16, 0.021645284113130783
          0.03, 0.5, 0.17972251272897186
          -0.2, 0.9, 0.5487612183683447
          0.1094, 0.1702, 0.02274654179585676 ]
    for g, sigma, fixedPoint in cases do
        match ParameterConversion.annual Geometric g sigma with
        | Error e -> Assert.Fail $"G {g}, sigma {sigma}: {e}"
        | Ok m ->
            let a = (1.0 + g) * exp (m.variance / 2.0) - 1.0
            let s2 = log (1.0 + sigma * sigma / ((1.0 + a) * (1.0 + a)))
            assertClose 1e-12 [| fixedPoint; m.variance |] [| m.variance; s2 |]

// ln(1.07) = 0.06765864847381486, ln(0.8) = −0.2231435513142097, ln(1.1094) = 0.10381932863899707.
[<Fact>]
let ``REQ-MC-5.3 a geometric mean G gives annual log mean ln(1 + G)`` () =
    let means =
        [ 0.07, 0.16; -0.2, 0.9; 0.1094, 0.1702 ]
        |> List.map (fun (g, sigma) -> ParameterConversion.annual Geometric g sigma |> Result.map _.mean |> Result.defaultValue nan)
    assertClose 1e-15 [| 0.06765864847381486; -0.2231435513142097; 0.10381932863899707 |] (Array.ofList means)

// The invented stock and bond, divided by 12 by hand (header).
[<Fact>]
let ``REQ-MC-5.3 the monthly log mean and log variance are the annual ones divided by 12`` () =
    let stock = ParameterConversion.monthly Geometric 0.07 0.16 |> Result.defaultWith (fun e -> failwith $"{e}")
    let bond = ParameterConversion.monthly Arithmetic 0.04 0.06 |> Result.defaultWith (fun e -> failwith $"{e}")
    assertClose 1e-15 [| stockMonthlyMean; stockMonthlyVariance; bondMonthlyMean; bondMonthlyVariance |] [| stock.mean; stock.variance; bond.mean; bond.variance |]

// sigma 1.5%, phi 0.5: 0.000225 / 32.0009765625 = 7.031035429826971e-06. The Historical set's sigma
// 2.85% and phi 0.549: 2.2675296429610563e-05 (Python).
[<Fact>]
let ``REQ-MC-5.3 inflation's monthly deviation variance is the annual variance divided by (12 plus twice the sum for k 1 to 11 of (12 - k) times persistence to the k)`` () =
    assertClose 1e-20 [| deviationVariance; 2.2675296429610563e-05 |] [| ParameterConversion.inflationDeviationVariance 0.015 0.5; ParameterConversion.inflationDeviationVariance 0.0285 0.549 |]

// 7.031035429826971e-06 × 0.75 = 5.273276572370228e-06; 2.2675296429610563e-05 × (1 − 0.549^2) = 1.584093941042951e-05.
[<Fact>]
let ``REQ-MC-5.3 inflation's monthly shock variance is the deviation variance times one less persistence squared`` () =
    assertClose 1e-20 [| shockVariance; 1.584093941042951e-05 |] [| ParameterConversion.inflationShockVariance 0.015 0.5; ParameterConversion.inflationShockVariance 0.0285 0.549 |]

// 0.015^2 / 12 = 1.875e-05.
[<Fact>]
let ``REQ-MC-5.3 with zero persistence inflation's monthly deviation and shock variances both equal the annual variance over 12`` () =
    assertClose 1e-20 [| 1.875e-05; 1.875e-05 |] [| ParameterConversion.inflationDeviationVariance 0.015 0.0; ParameterConversion.inflationShockVariance 0.015 0.0 |]

// 1.025^(1/12) − 1 = 0.002059836269842741; 1.01^(1/12) − 1 = 0.0008295381143461622 (Python).
[<Fact>]
let ``REQ-MC-5.3 expected inflation and the real cash spread become monthly as (1 + r) to the 1 over 12, less one`` () =
    let p = ParameterConversion.forAssumptionSet invented 0.03 |> orFail
    assertClose rateTolerance [| inflationMonthlyMean; cashSpreadMonthly |] [| p.inflationMean; p.cashSpread |]

// 2% / 12 and 3% / 12.
[<Fact>]
let ``REQ-MC-5.3 an income yield becomes monthly as the annual yield divided by 12`` () =
    let f = future (generator invented settings) Training 0 1
    assertClose 1e-18 [| 0.02 / 12.0; 0.03 / 12.0 |] [| f.stockYield; f.bondYield |]

// An expected return of −100% or less has no log return: ln(1 + G) or ln(1 + A) is undefined.
[<Fact>]
let ``REQ-MC-5.3 an expected stock or bond return of -100 percent or less is refused, naming the set and the asset`` () =
    let stockAt (r: float) = { invented with stocks = { invented.stocks with expectedReturn = withConvention Geometric r } }
    let bondAt (r: float) = { invented with bonds = { invented.bonds with expectedReturn = withConvention Arithmetic r } }
    let refusal (set: AssumptionSet) =
        match LognormalGenerator.create set settings with
        | Error(FutureReturnOutOfRange(name, asset, r)) -> Some(name, asset, r)
        | Error e -> Assert.Fail $"Wrong error. {(toAppError e).ToMessage()}"; None
        | Ok _ -> None
    Assert.Equal<(string * AssetClass * float) option list>(
        [ Some("Invented", Stock, -1.0); Some("Invented", Bond, -1.5); None ],
        [ refusal (stockAt -1.0); refusal (bondAt -1.5); refusal (stockAt -0.9) ])

// Expected inflation and the real cash spread become monthly as (1 + r)^(1/12) − 1, which has no value
// at or below −100%.
[<Fact>]
let ``REQ-MC-5.3 an Assumption Set whose expected inflation or real cash spread is -100 percent or less is refused, naming the set and the rate`` () =
    let refusal (set: AssumptionSet) =
        match AssumptionSet.create None [ set ] with
        | Error(AssumptionSetRateNotAboveMinusOne(name, item, r)) -> Some(name, item, r)
        | Error e -> Assert.Fail $"Wrong error. {(toAppError e).ToMessage()}"; None
        | Ok _ -> None
    Assert.Equal<(string * string * float) option list>(
        [ Some("Invented", "expected inflation", -1.0); Some("Invented", "real cash spread", -1.2); None ],
        [ refusal { invented with inflationRate = value -1.0 }
          refusal { invented with realCashSpread = value -1.2 }
          refusal { invented with inflationRate = value -0.5; realCashSpread = value -0.9 } ])

// =============================================================================
// REQ-MC-5.3 measured within four standard errors
// =============================================================================

let private longFuture = lazy (future (generator invented settings) Training 1 longMonths)

[<Fact>]
let ``REQ-MC-5.3 stock monthly log returns measure the asked monthly log mean and log variance within four standard errors`` () =
    let x = logReturns longFuture.Value.stockTotal
    assertWithinFour
        [ { label = "stock log mean"; asked = stockMonthlyMean; estimate = mean x; standardError = meanError stockMonthlyVariance x.Length 0.0 }
          { label = "stock log variance"; asked = stockMonthlyVariance; estimate = variance x; standardError = varianceError stockMonthlyVariance x.Length 0.0 } ]

[<Fact>]
let ``REQ-MC-5.3 bond monthly log returns measure the asked monthly log mean and log variance within four standard errors`` () =
    let x = logReturns longFuture.Value.bondTotal
    assertWithinFour
        [ { label = "bond log mean"; asked = bondMonthlyMean; estimate = mean x; standardError = meanError bondMonthlyVariance x.Length 0.0 }
          { label = "bond log variance"; asked = bondMonthlyVariance; estimate = variance x; standardError = varianceError bondMonthlyVariance x.Length 0.0 } ]

[<Fact>]
let ``REQ-MC-5.3 monthly inflation measures the asked monthly mean and deviation variance within four standard errors`` () =
    let x = longFuture.Value.inflation
    assertWithinFour
        [ { label = "inflation mean"; asked = inflationMonthlyMean; estimate = mean x; standardError = meanError deviationVariance x.Length 0.5 }
          { label = "inflation variance"; asked = deviationVariance; estimate = variance x; standardError = varianceError deviationVariance x.Length 0.5 } ]

// A year's inflation is the sum of its twelve months; its variance is asked to be sigma^2 = 0.000225.
// Successive years' sums are correlated through the deviation: their covariance is
// v · sum_{i=1..12} sum_{j=13..24} phi^(j−i) = v · phi (1 − phi^12)^2 / (1 − phi)^2, and their variance
// v (12 + 2 × 10.00048828125), so their lag-one correlation is rho = 0.5 (1 − 0.5^12)^2 / 0.25 / 32.0009765625.
[<Fact>]
let ``REQ-MC-5.3 the sum of each year's twelve monthly inflation rates measures the set's annual inflation variance within four standard errors`` () =
    let years = longFuture.Value.inflation |> Array.chunkBySize 12 |> Array.map Array.sum
    let phi = 0.5
    let rho = phi * (1.0 - phi ** 12.0) ** 2.0 / ((1.0 - phi) ** 2.0) / 32.0009765625
    assertWithinFour [ { label = "annual inflation variance"; asked = 0.015 * 0.015; estimate = variance years; standardError = varianceError (0.015 * 0.015) years.Length rho } ]

// Cash is inflation plus a constant, so its mean is m + the monthly spread and its variance the deviation's.
[<Fact>]
let ``REQ-MC-5.3 monthly cash returns measure the monthly inflation mean plus the monthly real cash spread, and inflation's monthly variance, within four standard errors`` () =
    let x = longFuture.Value.cash
    assertWithinFour
        [ { label = "cash mean"; asked = inflationMonthlyMean + cashSpreadMonthly; estimate = mean x; standardError = meanError deviationVariance x.Length 0.5 }
          { label = "cash variance"; asked = deviationVariance; estimate = variance x; standardError = varianceError deviationVariance x.Length 0.5 } ]

// Invented configured values −0.3 and +0.4 (the exemplar configuration is slice 3's). The set's own
// stock–inflation −0.1 and bond–inflation −0.3 stay. The inflation draw is the shock, read back as
// (i_t − m) − 0.5 (i_{t−1} − m).
[<Fact>]
let ``REQ-MC-5.3 REQ-MC-5.8 under each configured stock-bond value, the stock-bond draws measure that value and the stock-inflation and bond-inflation draws measure the set's own correlations, within four standard errors`` () =
    let checks =
        [ -0.3; 0.4 ]
        |> List.collect (fun sb ->
            let f = future (generator invented { settings with stockBondCorrelation = sb }) Training 2 longMonths
            correlationChecks f (sb, -0.1, -0.3) 1.0 |> List.map (fun c -> { c with label = $"override {sb}: {c.label}" }))
    assertWithinFour checks

[<Fact>]
let ``REQ-MC-5.3 REQ-MC-5.8 without an override, the stock-bond, stock-inflation and bond-inflation draws measure the set's own correlations within four standard errors`` () =
    assertWithinFour (correlationChecks longFuture.Value (0.2, -0.1, -0.3) 1.0)

// Fat tails at 5 degrees of freedom, with persistence 0 so each series is independent month to month.
// The draws are Student-t with the normal's variances, so the asked values are unchanged: inflation's
// monthly mean m and variance 0.015^2/12 = 1.875e-05. A t with nu degrees of freedom has kurtosis
// 3 (nu − 2)/(nu − 4) = 9, so a sample variance's standard error is v sqrt((9 − 1)/n), i.e. the
// normal's times 2; a correlation's is the normal's times sqrt((nu − 2)/(nu − 4)) = sqrt 3.
[<Fact>]
let ``REQ-MC-5.3 with fat tails on, each series' monthly log mean and log variance and its pairwise correlations measure the Assumption Set's monthly values within four standard errors`` () =
    let set = { invented with inflationPersistence = value 0.0 }
    let f = future (generator set { settings with fatTailDegreesOfFreedom = Some 5.0 }) Training 3 longMonths
    let stock = logReturns f.stockTotal
    let bond = logReturns f.bondTotal
    let inflation = f.inflation
    let n = stock.Length
    let v12 = 1.875e-05
    let tailVariance (v: float) = 2.0 * varianceError v n 0.0
    let tailCorrelation (rho: float) = sqrt 3.0 * correlationError rho n
    assertWithinFour
        [ { label = "stock log mean"; asked = stockMonthlyMean; estimate = mean stock; standardError = meanError stockMonthlyVariance n 0.0 }
          { label = "stock log variance"; asked = stockMonthlyVariance; estimate = variance stock; standardError = tailVariance stockMonthlyVariance }
          { label = "bond log mean"; asked = bondMonthlyMean; estimate = mean bond; standardError = meanError bondMonthlyVariance n 0.0 }
          { label = "bond log variance"; asked = bondMonthlyVariance; estimate = variance bond; standardError = tailVariance bondMonthlyVariance }
          { label = "inflation mean"; asked = inflationMonthlyMean; estimate = mean inflation; standardError = meanError v12 n 0.0 }
          { label = "inflation variance"; asked = v12; estimate = variance inflation; standardError = tailVariance v12 }
          { label = "stock–bond"; asked = 0.2; estimate = correlation stock bond; standardError = tailCorrelation 0.2 }
          { label = "stock–inflation"; asked = -0.1; estimate = correlation stock inflation; standardError = tailCorrelation -0.1 }
          { label = "bond–inflation"; asked = -0.3; estimate = correlation bond inflation; standardError = tailCorrelation -0.3 } ]

// Standard deviations 2 points (stock) and 1 point (bond). With zero volatility each Future's drawn
// return is read back from its one month as (1 + r)^12 − 1. Over 20,000 Futures the drawn returns'
// mean is asked to be 7% and 4% (standard error sd/sqrt n) and their variance sd^2.
[<Fact>]
let ``REQ-MC-5.3 with parameter uncertainty on, the drawn stock and bond expected returns across Futures measure the set's values and the configured standard deviations within four standard errors`` () =
    let still =
        { invented with
            stocks = { invented.stocks with volatility = value 0.0 }
            bonds = { invented.bonds with volatility = value 0.0 } }
    let g = generator still { settings with parameterUncertainty = Some { stockSd = 0.02; bondSd = 0.01 } }
    let n = 20000
    let drawn = Array.init n (fun i -> future g Training i 1)
    let stock = drawn |> Array.map (fun f -> (1.0 + f.stockTotal[0]) ** 12.0 - 1.0)
    let bond = drawn |> Array.map (fun f -> (1.0 + f.bondTotal[0]) ** 12.0 - 1.0)
    assertWithinFour
        [ { label = "stock drawn mean"; asked = 0.07; estimate = mean stock; standardError = meanError (0.02 * 0.02) n 0.0 }
          { label = "stock drawn variance"; asked = 0.02 * 0.02; estimate = variance stock; standardError = varianceError (0.02 * 0.02) n 0.0 }
          { label = "bond drawn mean"; asked = 0.04; estimate = mean bond; standardError = meanError (0.01 * 0.01) n 0.0 }
          { label = "bond drawn variance"; asked = 0.01 * 0.01; estimate = variance bond; standardError = varianceError (0.01 * 0.01) n 0.0 } ]

// =============================================================================
// REQ-MC-5.4 and REQ-MC-5.5 one Future whatever else is generated
// =============================================================================

// Training Future 3 of the invented set, as-of inflation 3%, its own correlations (Java reference: the
// Cholesky factor of the correlations times the standard deviations, applied to the polar-method
// normals of seed 0x1010000000000003). Rows: stock, bond, cash, inflation. Compared bit for bit.
[<Fact>]
let ``REQ-MC-5.4 a stated set, n and Assumption Set give the stated first twelve months of the four series`` () =
    let expected =
        [| [| 0.0872294891311185; 0.036796349270998396; -0.001638343750209258; -0.00246788186455542 |]
           [| -0.006677605459058156; 0.002397017976629723; 0.005541453894842675; 0.004711915780496513 |]
           [| 0.0016735512572640943; -0.006009375664883687; 0.008543678071481018; 0.007714139957134856 |]
           [| 0.0037023110500802314; -0.027760010231697052; 0.004996796682613538; 0.004167258568267376 |]
           [| 0.04376190676499858; 0.025230139856734057; 0.003202487146976727; 0.002372949032630565 |]
           [| 0.0140422160012732; 0.024110268549347502; 0.0013613370470359496; 0.0005317989326897874 |]
           [| 0.003917778232791491; 0.004988624187944213; 0.0018678782965619813; 0.001038340182215819 |]
           [| -0.014109784763188027; 0.004985806744272514; -0.00021543850060269047; -0.0010449766149488527 |]
           [| -0.03859574930429166; -0.010538689059458428; 0.0021102276105856976; 0.0012806894962395351 |]
           [| -0.045497186819812296; -0.02428556941809812; 0.005797417569321715; 0.004967879454975553 |]
           [| -0.0016638327178291057; -0.006371544654912631; 0.0008448877011447979; 1.534958679863573e-05 |]
           [| -0.0022787255619725055; -0.0005981510156315428; 0.004569360791857655; 0.0037398226775114925 |] |]
    let f = future (generator invented settings) Training 3 12
    let actual = Array.init 12 (fun t -> [| f.stockTotal[t]; f.bondTotal[t]; f.cash[t]; f.inflation[t] |])
    assertBits (Array.concat expected) (Array.concat actual)

let private series (f: Future) = [ f.stockTotal; f.bondTotal; f.cash; f.inflation ]

// Future 5 three ways: alone from a fresh generator; from another generator after Futures 0 to 4; and
// as the sixth of Futures 0 to 19 of 600 months, cut to its first 24.
let private futureFiveThreeWays () =
    let alone = future (generator invented settings) Training 5 24
    let g = generator invented settings
    for n in 0..4 do
        future g Training n 24 |> ignore
    let after = future g Training 5 24
    let within = [ 0..19 ] |> List.map (fun n -> future (generator invented settings) Training n 600) |> List.item 5
    let withinCut = { within with months = 24; stockTotal = within.stockTotal[..23]; bondTotal = within.bondTotal[..23]; cash = within.cash[..23]; inflation = within.inflation[..23] }
    alone, after, withinCut

[<Fact>]
let ``REQ-MC-5.4 Future n of a set is identical when generated alone, after other Futures, or within a larger set`` () =
    let alone, after, within = futureFiveThreeWays ()
    Assert.Equal<float[] list>(series alone, series after)
    Assert.Equal<float[] list>(series alone, series within)
    // and it is not some other Future's path
    Assert.NotEqual<float[] list>(series alone, series (future (generator invented settings) Training 6 24))

// Training Future 0's drawn returns are 0.07568254299615808 and 0.043754816431865094 (RandomNumbers.fs);
// their monthly forms (1 + r)^(1/12) − 1 are 0.006098133688560159 and 0.0035750930977664908 (Python).
[<Fact>]
let ``REQ-MC-5.4 with parameter uncertainty on and zero volatility, every month's stock and bond return is the monthly form of that Future's one drawn expected return`` () =
    let still =
        { invented with
            stocks = { invented.stocks with volatility = value 0.0 }
            bonds = { invented.bonds with volatility = value 0.0 } }
    let f = future (generator still { settings with parameterUncertainty = Some { stockSd = 0.02; bondSd = 0.01 } }) Training 0 24
    assertClose 1e-16 (Array.create 24 0.006098133688560159) f.stockTotal
    assertClose 1e-16 (Array.create 24 0.0035750930977664908) f.bondTotal

[<Fact>]
let ``REQ-MC-5.5 Future n's cumulative inflation, stock index and Equity Peak are identical when generated alone, after other Futures, or within a larger set`` () =
    let tables (f: Future) =
        let index, peak, _ = FutureTables.stockIndexAndPeak f
        [ FutureTables.cumulativeInflation f; index; peak ]
    let alone, after, within = futureFiveThreeWays ()
    Assert.Equal<float[] list>(tables alone, tables after)
    Assert.Equal<float[] list>(tables alone, tables within)
    Assert.NotEqual<float[] list>(tables alone, tables (future (generator invented settings) Training 6 24))

let private handBuilt (stock: float[]) (inflation: float[]) : Future =
    { firstMonth = asOfMonth
      months = stock.Length
      stockTotal = stock
      bondTotal = Array.zeroCreate stock.Length
      cash = Array.zeroCreate stock.Length
      inflation = inflation
      stockYield = 0.0
      bondYield = 0.0 }

// Inflation 1%, −2%, 3%: through month 1, 1.01; month 2, 1.01 × 0.98 = 0.9898; month 3,
// 0.9898 × 1.03 = 1.019494. The table holds the value at each month boundary, 1 at the as-of month's
// start, so the value through month t is its (t + 1)th entry.
[<Fact>]
let ``REQ-MC-5.5 a Future's cumulative inflation in each month is the product of one plus each month's inflation up to and including it`` () =
    let c = FutureTables.cumulativeInflation (handBuilt [| 0.0; 0.0; 0.0 |] [| 0.01; -0.02; 0.03 |])
    assertClose 1e-15 [| 1.0; 1.01; 0.9898; 1.019494 |] c

// Stock returns 10%, −20%, 5%: 1 × 1.1 = 1.1, × 0.8 = 0.88, × 1.05 = 0.924, each month's index after its return.
[<Fact>]
let ``REQ-MC-5.5 a Future's stock index is 1 at the as-of month and each later month is the previous month's index times one plus that month's stock return`` () =
    let index, _, _ = FutureTables.stockIndexAndPeak (handBuilt [| 0.1; -0.2; 0.05 |] [| 0.0; 0.0; 0.0 |])
    assertClose 1e-15 [| 1.1; 0.88; 0.924 |] index

// Stock returns −10%, 20%, −5%, 10%: index 0.9, 1.08, 1.026, 1.1286; the highest reached, the
// starting 1 included: 1, 1.08, 1.08, 1.1286.
[<Fact>]
let ``REQ-MC-5.5 a Future's Equity Peak in each month is the highest stock index reached up to and including that month`` () =
    let _, peak, _ = FutureTables.stockIndexAndPeak (handBuilt [| -0.1; 0.2; -0.05; 0.1 |] (Array.zeroCreate 4))
    assertClose 1e-15 [| 1.0; 1.08; 1.08; 1.1286 |] peak

[<Fact>]
let ``REQ-MC-5.5 a Future whose stock returns are all negative has an Equity Peak of 1 in every month`` () =
    let _, peak, _ = FutureTables.stockIndexAndPeak (handBuilt [| -0.01; -0.02; -0.03; -0.001 |] (Array.zeroCreate 4))
    Assert.Equal<float[]>([| 1.0; 1.0; 1.0; 1.0 |], peak)

// =============================================================================
// REQ-MC-5.8 the stock-bond override
// =============================================================================

[<Fact>]
let ``REQ-MC-5.8 a stock-bond override replaces the set's stock-bond correlation and leaves its stock-inflation and bond-inflation correlations`` () =
    let m = LognormalGenerator.correlationMatrix invented -0.4
    let rows = Array.init 3 (fun i -> Array.init 3 (fun j -> m[i, j]))
    Assert.Equal<float[][]>([| [| 1.0; -0.4; -0.1 |]; [| -0.4; 1.0; -0.3 |]; [| -0.1; -0.3; 1.0 |] |], rows)

// =============================================================================
// REQ-MC-3.22 the fat-tail degrees of freedom must exceed 2
// =============================================================================

[<Fact>]
let ``REQ-MC-3.22 fat-tail degrees of freedom of 2 or less are refused, and any above 2 accepted`` () =
    let refusal (degrees: float) =
        match LognormalGenerator.create invented { settings with fatTailDegreesOfFreedom = Some degrees } with
        | Error(FatTailDegreesOfFreedomNotAboveTwo d) -> Some d
        | Error e -> Assert.Fail $"Wrong error. {(toAppError e).ToMessage()}"; None
        | Ok _ -> None
    Assert.Equal<float option list>([ Some 2.0; Some 1.5; Some -3.0; None; None ], [ 2.0; 1.5; -3.0; 2.001; 5.0 ] |> List.map refusal)

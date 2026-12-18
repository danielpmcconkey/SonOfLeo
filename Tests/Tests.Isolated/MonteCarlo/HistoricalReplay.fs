module Tests.Isolated.MonteCarlo.HistoricalReplay

open Xunit
open Business.FinancialServices.MonteCarlo
open Ui.InterfaceBridge.BoundaryConverters
open Tests.Isolated.MonteCarlo.RandomNumbers

// The embedded market history and the Historical Assumption Set. Expected values are the rows of
// Specs/Data/MarketHistory.csv, copied by hand (2008-10 is one of MarketHistory.md's check values):
//
//   month,   stock,     bond,      cash,     inflation
//   2008-10, -0.201946, 0.026574,  0.000942, -0.010101
//   2008-11, -0.086067, 0.100717,  0.000558, -0.019153
//   2008-12, -0.003527, -0.006750, 0.000158, -0.010342
//   2009-01, -0.010991, -0.028075, 0.000025, 0.004352

let private orFailApp (r: Result<'T, App.Utility.IAppError.IAppError>) = r |> Result.defaultWith (fun e -> failwith (e.ToMessage()))

let private replay =
    lazy
        (let history = MonteCarloDataConverters.embeddedMarketHistory () |> orFailApp
         let historical =
             MonteCarloDataConverters.embeddedAssumptionSets ()
             |> orFailApp
             |> AssumptionSet.tryFind "Historical"
             |> Option.defaultWith (fun () -> failwith "no Historical set")
         // Replayed from 2008-10, lived from January 2027, four months.
         HistoricalReplayGenerator.create history historical (Month.create 2008 10) asOfMonth
         |> orFail
         |> HistoricalReplayGenerator.generate 4)

let private stock = [| -0.201946; -0.086067; -0.003527; -0.010991 |]
let private bond = [| 0.026574; 0.100717; -0.006750; -0.028075 |]
let private bill = [| 0.000942; 0.000558; 0.000158; 0.000025 |]
let private consumerPrices = [| -0.010101; -0.019153; -0.010342; 0.004352 |]

// =============================================================================
// REQ-MC-5.9 a replay Future read from market history
// =============================================================================

[<Fact>]
let ``REQ-MC-5.9 a replay's first month is the configured start month's history row and each later month the next row`` () =
    let f = replay.Value
    Assert.Equal(asOfMonth, f.firstMonth)
    Assert.Equal(4, f.months)
    let rows = Array.init f.months (fun i -> [| f.stockTotal[i]; f.bondTotal[i]; f.cash[i]; f.inflation[i] |])
    let expected = Array.init 4 (fun i -> [| stock[i]; bond[i]; bill[i]; consumerPrices[i] |])
    Assert.Equal<float[][]>(expected, rows)

[<Fact>]
let ``REQ-MC-5.9 a replay's stock and bond returns each month are the history's stock and bond total returns`` () =
    let f = replay.Value
    Assert.Equal<float[]>(stock, f.stockTotal)
    Assert.Equal<float[]>(bond, f.bondTotal)

// The Historical set's real cash spread is 0.69%, monthly (1.0069)^(1/12) − 1 = 0.0005731895386635877,
// so inflation plus the spread would be, in 2008-10, −0.010101 + 0.000573 = −0.009528, not the bill's 0.000942.
[<Fact>]
let ``REQ-MC-5.9 a replay's cash return each month is the history's bill return, not its inflation plus a real cash spread`` () =
    let f = replay.Value
    Assert.Equal<float[]>(bill, f.cash)
    let spread = 0.0005731895386635877
    for i in 0 .. f.months - 1 do
        Assert.NotEqual(consumerPrices[i] + spread, f.cash[i], 6)

[<Fact>]
let ``REQ-MC-5.9 a replay's inflation each month is the history's consumer price change`` () =
    Assert.Equal<float[]>(consumerPrices, replay.Value.inflation)

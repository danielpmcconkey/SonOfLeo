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

let private history = lazy (MonteCarloDataConverters.embeddedMarketHistory () |> orFailApp)

let private historical =
    lazy
        (MonteCarloDataConverters.embeddedAssumptionSets ()
         |> orFailApp
         |> AssumptionSet.tryFind "Historical"
         |> Option.defaultWith (fun () -> failwith "no Historical set"))

let private replay =
    lazy
        // Replayed from 2008-10, lived from January 2027, four months.
        (HistoricalReplayGenerator.create history.Value historical.Value (Month.create 2008 10) asOfMonth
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

// Specs/Data/MarketHistory.csv runs from 1934-02 to 2023-06.
[<Fact>]
let ``REQ-MC-5.9 a replay start month outside the market history is refused, naming the month and the history's span`` () =
    let refusal (start: Month.Month) =
        match HistoricalReplayGenerator.create history.Value historical.Value start asOfMonth with
        | Error(MonteCarloError.ReplayStartMonthOutsideHistory(s, first, last)) -> Some(s, first, last)
        | Error e -> Assert.Fail $"Wrong error. {(MonteCarloError.toAppError e).ToMessage()}"; None
        | Ok _ -> None
    Assert.Equal<(string * string * string) option list>(
        [ Some("1934-01", "1934-02", "2023-06"); Some("2023-07", "1934-02", "2023-06"); None; None ],
        [ Month.create 1934 1; Month.create 2023 7; Month.create 1934 2; Month.create 2023 6 ] |> List.map refusal)

// From 2023-04, three rows remain (2023-04, -05, -06): asked for twelve months, the replay has three,
// the last history's 2023-06 row (stock 0.049425, bond −0.009195, bill 0.004283, inflation 0.003229).
[<Fact>]
let ``REQ-MC-5.9 a replay asked for more months than history holds after its start ends with history's last month`` () =
    let f =
        HistoricalReplayGenerator.create history.Value historical.Value (Month.create 2023 4) asOfMonth
        |> orFail
        |> HistoricalReplayGenerator.generate 12
    Assert.Equal(3, f.months)
    Assert.Equal<float[]>([| 0.039966; 0.007380; 0.049425 |], f.stockTotal)
    Assert.Equal<float[]>([| -0.009195 |], [| f.bondTotal[2] |])
    Assert.Equal<float[]>([| 0.004283; 0.003229 |], [| f.cash[2]; f.inflation[2] |])

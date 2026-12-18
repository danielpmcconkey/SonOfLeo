module Business.FinancialServices.MonteCarlo.AssetClassMapping

open Business.FinancialServices.MonteCarlo.StartState

type AssetClass =
    | Stocks
    | Bonds
    | Cash

module AssetClass =
    let all = [ Stocks; Bonds; Cash ]

    let toString (assetClass: AssetClass) =
        match assetClass with
        | Stocks -> "Stocks"
        | Bonds -> "Bonds"
        | Cash -> "Cash"

    let fromString (raw: string) : AssetClass option = all |> List.tryFind (fun c -> toString c = raw)

type AssetClassMapping =
    { byBenchmark: Map<string, AssetClass>
      byInvestmentType: Map<string, AssetClass> }

// A line with a Benchmark maps by it alone; its investment type is used only when the Security has no Benchmark.
let classify (mapping: AssetClassMapping) (line: Line) : AssetClass option =
    match line.benchmark with
    | Some benchmark -> mapping.byBenchmark |> Map.tryFind benchmark
    | None -> line.investmentType |> Option.bind (fun t -> mapping.byInvestmentType |> Map.tryFind t)

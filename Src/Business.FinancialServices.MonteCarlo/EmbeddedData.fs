module Business.FinancialServices.MonteCarlo.EmbeddedData

open System.IO
open System.Text.Json
open Business.FinancialServices.MonteCarlo.MonteCarloError

let rulesDataResource = "MonteCarlo.RulesData.json"
let assumptionSetsResource = "MonteCarlo.AssumptionSets.json"
let marketHistoryVersionResource = "MonteCarlo.MarketHistory.version.json"
let marketHistoryCsvResource = "MonteCarlo.MarketHistory.csv"

type private Marker = class end

let private read (name: string) : Result<string, MonteCarloError> =
    match typeof<Marker>.Assembly.GetManifestResourceStream name with
    | null -> Error(EmbeddedResourceMissing name)
    | stream ->
        use reader = new StreamReader(stream)
        Ok(reader.ReadToEnd())

let rulesDataJson () = read rulesDataResource
let assumptionSetsJson () = read assumptionSetsResource
let marketHistoryVersionJson () = read marketHistoryVersionResource
let marketHistoryCsv () = read marketHistoryCsvResource

/// The top-level "version" string of a data file's JSON; None when it has none or is not a string.
let versionOf (json: string) : string option =
    try
        use document = JsonDocument.Parse json
        match document.RootElement.TryGetProperty "version" with
        | true, v when v.ValueKind = JsonValueKind.String -> Some(v.GetString())
        | _ -> None
    with :? JsonException ->
        None

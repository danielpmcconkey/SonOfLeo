module Ui.InterfaceBridge.BoundaryConverters.MonteCarloDataConverters

open System
open System.Globalization
open System.Security.Cryptography
open System.Text
open System.Text.Json
open NodaTime.Text
open App.Utility.IAppError
open App.Utility.Result
open App.Utility.Json
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.RulesData
open Business.FinancialServices.MonteCarlo.AssumptionSet
open Business.FinancialServices.MonteCarlo.MarketHistory
open Ui.InterfaceBridge.InterfaceContracts.MonteCarloDataContracts

let private fail (e: MonteCarloError) : Result<'T, IAppError> = Error(toAppError e)

let private lift (r: Result<'T, MonteCarloError>) : Result<'T, IAppError> = r |> Result.mapError toAppError

let private all (items: Result<'T, IAppError> list) : Result<'T list, IAppError> = convertListOfResultsToResultsList items

let private ``convert [RoundingInput] to [Rounding]`` (rowId: string) (input: RoundingInput) : Result<Rounding, IAppError> =
    match input.mode with
    | "Down" -> Ok { mode = Down; step = input.``to`` }
    | "Nearest" -> Ok { mode = Nearest; step = input.``to`` }
    | other -> fail (RulesRoundingModeUnknown(rowId, other))

let private ``convert [ProjectionInput] to [ProjectionRule]`` (rowId: string) (p: ProjectionInput) : Result<ProjectionRule, IAppError> =
    let need (name: string) (v: 'T option) : Result<'T, IAppError> =
        match v with
        | Some x -> Ok x
        | None -> fail (RulesProjectionParameterMissing(rowId, p.rule, name))
    match p.rule with
    | "CPI" -> Ok Cpi
    | "Chained" -> Ok Chained
    | "Wage" -> Ok Wage
    | "Frozen" -> Ok Frozen
    | "Scheduled" -> Ok(Scheduled p.after)
    | "Trend" ->
        need "trend" p.trend
        |> Result.bind (function
            | "MedicalTrend" -> Ok(Trend MedicalTrend)
            | other -> fail (RulesProjectionRuleUnknown(rowId, $"Trend {other}")))
    | "ColaSeptToSept" -> Ok ColaSeptToSept
    | "BendPointsFromAwi"
    | "WageBaseFromAwi" ->
        result {
            let! baseAmount = need "baseAmount" p.baseAmount
            let! awiRow = need "awiRow" p.awiRow
            let! awiBaseYear = need "awiBaseYear" p.awiBaseYear
            return
                if p.rule = "BendPointsFromAwi" then
                    BendPointsFromAwi(baseAmount, awiRow, awiBaseYear)
                else
                    WageBaseFromAwi(baseAmount, awiRow, awiBaseYear)
        }
    | "IrmaaMfjFromSingle" -> need "singleRow" p.singleRow |> Result.map IrmaaMfjFromSingle
    | "IrmaaSurchargeMultiple" ->
        result {
            let! premiumRow = need "premiumRow" p.premiumRow
            let! numerator = need "numerator" p.numerator
            let! denominator = need "denominator" p.denominator
            return IrmaaSurchargeMultiple(premiumRow, numerator, denominator)
        }
    | other -> fail (RulesProjectionRuleUnknown(rowId, other))

let private ``convert [string] to [year]`` (rowId: string) (s: string) : Result<int, IAppError> =
    match Int32.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture) with
    | true, y -> Ok y
    | _ -> fail (RulesRowYearNotNumeric(rowId, s))

let private ``convert [RulesRowInput] to [RulesRow]`` (input: RulesRowInput) : Result<RulesRow, IAppError> =
    result {
        let! unit = RowUnit.fromString input.id input.unit |> lift
        let! values =
            input.values
            |> Map.toList
            |> List.map (fun (y, v) -> ``convert [string] to [year]`` input.id y |> Result.map (fun year -> year, v))
            |> all
        let! rule = ``convert [ProjectionInput] to [ProjectionRule]`` input.id input.projection
        let! rounding = input.projection.rounding |> convertOptionToDesiredTypeWithFallibleConverter (``convert [RoundingInput] to [Rounding]`` input.id)
        return! RulesRow.create input.id unit values rule rounding input.source input.``checked`` input.checkedNote |> lift
    }

let private ``convert [string] to [LocalDate]`` (table: string) (s: string) =
    let parsed = LocalDatePattern.Iso.Parse s
    if parsed.Success then Ok parsed.Value else fail (RulesTableBandInvalid(table, $"\"{s}\" is not a date"))

let private ``convert [string map] to [int map]`` (table: string) (m: Map<string, float>) : Result<Map<int, float>, IAppError> =
    m
    |> Map.toList
    |> List.map (fun (k, v) -> ``convert [string] to [year]`` table k |> Result.map (fun key -> key, v))
    |> all
    |> Result.map Map.ofList

let private ``convert [ApplicablePercentageInput] to [ApplicablePercentage]``
    (input: ApplicablePercentageInput)
    : Result<ApplicablePercentage, IAppError> =
    let table = "applicablePercentage"
    if input.interpolation <> "Linear" || input.projection <> "Frozen" then
        fail (RulesTableBandInvalid(table, $"interpolation {input.interpolation} and projection {input.projection}; only Linear and Frozen are known"))
    else
        let years =
            input.bands
            |> List.collect (fun (b: ApplicableBandInput) -> b.byYear |> Map.toList |> List.map fst)
            |> List.distinct
        years
        |> List.map (fun y ->
            result {
                let! year = ``convert [string] to [year]`` table y
                let! bands =
                    input.bands
                    |> List.map (fun (b: ApplicableBandInput) ->
                        match b.byYear |> Map.tryFind y with
                        | Some v ->
                            Ok
                                { fromRatioToPoverty = b.fromPercentOfPoverty |> Option.map (fun p -> p / 100.0)
                                  toRatioToPoverty = b.toPercentOfPoverty / 100.0
                                  initial = v.initial
                                  final = v.final }
                        | None -> fail (RulesTableBandInvalid(table, $"band {b.label} has no {y} entry")))
                    |> all
                return year, bands
            })
        |> all
        |> Result.map (fun byYear ->
            { byYear = Map.ofList byYear
              noCreditAboveRatioToPoverty = input.noCreditAbovePercentOfPoverty / 100.0
              interpolationChecked = input.interpolationChecked
              checkedNote = input.checkedNote })

let private ``convert [RulesTablesInput] to [RulesTables]`` (input: RulesTablesInput) : Result<RulesTables, IAppError> =
    let bracket (b: BracketEdgeInput) : BracketEdge = { BracketEdge.rate = b.rate; mfjRow = b.mfjRow; singleRow = b.singleRow }
    let rounding = ``convert [RoundingInput] to [Rounding]`` "socialSecurity"
    result {
        let! rmdAge =
            input.rmdAge
            |> List.map (fun (b: RmdAgeBandInput) ->
                result {
                    let! from = b.bornOnOrAfter |> convertOptionToDesiredTypeWithFallibleConverter (``convert [string] to [LocalDate]`` "rmdAge")
                    let! until = b.bornOnOrBefore |> convertOptionToDesiredTypeWithFallibleConverter (``convert [string] to [LocalDate]`` "rmdAge")
                    return { bornOnOrAfter = from; bornOnOrBefore = until; ageYears = b.age; proposed = b.proposed }
                })
            |> all
        let! divisors = ``convert [string map] to [int map]`` "uniformLifetime" input.uniformLifetime.divisors
        let! ratios = ``convert [string map] to [int map]`` "ageCurve" input.ageCurve.ratios
        let! payable =
            match input.payableFraction.interpolation, input.payableFraction.after with
            | "Linear", "Frozen" ->
                Ok(
                    input.payableFraction.points
                    |> List.map (fun (p: PayablePointInput) -> ({ fromYear = p.fromYear; toYear = p.toYear; fraction = p.fraction }: PayablePoint))
                )
            | i, a -> fail (RulesTableBandInvalid("payableFraction", $"interpolation {i} and after {a}; only Linear and Frozen are known"))
        let! applicable = ``convert [ApplicablePercentageInput] to [ApplicablePercentage]`` input.applicablePercentage
        let ss = input.socialSecurity
        let! indexedEarnings = rounding ss.indexedEarningsRounding
        let! aime = rounding ss.aimeRounding
        let! pia = rounding ss.piaRounding
        let! benefit = rounding ss.monthlyBenefitRounding
        let! states =
            input.states
            |> Map.toList
            |> List.map (fun (code, s: StateRulesInput) ->
                match s.startingPoint with
                | "FederalAgi" ->
                    Ok(
                        code,
                        { StateRules.rateRow = s.rateRow
                          standardDeductionMfjRow = s.standardDeductionMfjRow
                          standardDeductionSingleRow = s.standardDeductionSingleRow
                          startingPoint = FederalAgi
                          socialSecurityDeductedInFull = s.socialSecurityDeductedInFull
                          medicaidExpansion = s.medicaidExpansion
                          revenueTriggeredCutsModelled = s.revenueTriggeredCutsModelled }
                    )
                | other -> fail (RulesTableBandInvalid($"states.{code}", $"unknown starting point {other}")))
            |> all
        return
            { ordinaryBrackets = input.ordinaryBrackets |> List.map bracket
              capitalGainsBrackets = input.capitalGainsBrackets |> List.map bracket
              rmdAge = rmdAge
              uniformLifetime =
                { divisors = divisors
                  openFrom = input.uniformLifetime.openFrom
                  openDivisor = input.uniformLifetime.openDivisor }
              fullRetirementAge =
                { bands =
                    input.fullRetirementAge.bands
                    |> List.map (fun (b: FullRetirementAgeBandInput) ->
                        ({ bornFromYear = b.bornFromYear; bornToYear = b.bornToYear; ageMonths = b.ageMonths }: FullRetirementAgeBand))
                  bornOnJanuaryFirstTakesPreviousYear = input.fullRetirementAge.bornOnJanuaryFirstTakesPreviousYear }
              ageCurve = { ratios = ratios; openFrom = input.ageCurve.openFrom; openRatio = input.ageCurve.openRatio }
              payableFraction = payable
              applicablePercentage = applicable
              irmaa =
                { tiers =
                    input.irmaa.tiers
                    |> List.map (fun (t: IrmaaTierInput) ->
                        { IrmaaTier.singleThresholdRow = t.singleThresholdRow
                          mfjThresholdRow = t.mfjThresholdRow
                          partBSurchargeRow = t.partBSurchargeRow
                          partDSurchargeRow = t.partDSurchargeRow
                          atThresholdInTier = t.atThresholdInTier })
                  lookbackYears = input.irmaa.lookbackYears }
              aca =
                { povertyGuidelineLagYears = input.aca.povertyGuidelineLagYears
                  excessAdvanceCreditRepaymentCapped = input.aca.excessAdvanceCreditRepaymentCapped }
              socialSecurity =
                { indexedEarningsRounding = indexedEarnings
                  aimeRounding = aime
                  piaRounding = pia
                  monthlyBenefitRounding = benefit
                  spousalDelayedCredits = ss.spousalDelayedCredits
                  wepGpoApply = ss.wepGpoApply }
              states = Map.ofList states }
    }

let ``convert [RulesDataInput] to [RulesData]`` (input: RulesDataInput) : Result<RulesData, IAppError> =
    result {
        let! rows = input.rows |> List.map ``convert [RulesRowInput] to [RulesRow]`` |> all
        let! tables = ``convert [RulesTablesInput] to [RulesTables]`` input.tables
        return! RulesData.create input.version rows tables |> lift
    }

// The contract's version is optional, but the JSON reader refuses a record field that is absent, so a file with no
// version item is read as one stating "version": null. Text that is not a JSON object is left for the reader to refuse.
let private withVersionItem (json: string) : string =
    try
        match System.Text.Json.Nodes.JsonNode.Parse json with
        | :? System.Text.Json.Nodes.JsonObject as root when not (root.ContainsKey "version") ->
            root.["version"] <- null
            root.ToJsonString()
        | _ -> json
    with _ ->
        json

/// A rules file of the embedded schema, the current one or an alternate. Its version is None when the file has
/// none, whether it states null or has no version item; refusing such a file is the Run's check.
let readRulesData (json: string) : Result<RulesData, IAppError> =
    json |> withVersionItem |> Json.fromJson<RulesDataInput> |> Result.bind ``convert [RulesDataInput] to [RulesData]``

let private ``convert [AssumptionValueInput] to [AssumptionValue]``
    (setName: string)
    (item: string)
    (input: AssumptionValueInput)
    : Result<AssumptionValue, IAppError> =
    let convention =
        match input.convention with
        | None -> Ok None
        | Some "Geometric" -> Ok(Some Geometric)
        | Some "Arithmetic" -> Ok(Some Arithmetic)
        | Some other -> fail (AssumptionSetConventionUnknown(setName, item, other))
    convention
    |> Result.map (fun c ->
        { value = input.value
          convention = c
          filledFrom = input.filledFrom
          note = input.note })

let private ``convert [AssumptionSetInput] to [AssumptionSet]`` (input: AssumptionSetInput) : Result<AssumptionSet, IAppError> =
    let v = ``convert [AssumptionValueInput] to [AssumptionValue]`` input.name
    let asset (label: string) (a: AssetAssumptionsInput) : Result<AssetAssumptions, IAppError> =
        result {
            let! r = v $"{label} return" a.``return``
            let! vol = v $"{label} volatility" a.volatility
            let! y = v $"{label} income yield" a.incomeYield
            return { expectedReturn = r; volatility = vol; incomeYield = y }
        }
    result {
        let! stocks = asset "stock" input.stocks
        let! bonds = asset "bond" input.bonds
        let! cash = v "cash return" input.cash.``return``
        let! rate = v "inflation rate" input.inflation.rate
        let! volatility = v "inflation volatility" input.inflation.volatility
        let! persistence = v "inflation persistence" input.inflation.persistence
        let! spread = v "real cash spread" input.realCashSpread
        let! stockBond = v "stock–bond correlation" input.correlations.stockBond
        let! stockInflation = v "stock–inflation correlation" input.correlations.stockInflation
        let! bondInflation = v "bond–inflation correlation" input.correlations.bondInflation
        return
            { name = input.name
              source = input.source
              asOf = input.asOf
              period = input.period |> Option.map (fun (p: PeriodInput) -> p.from, p.``to``)
              stocks = stocks
              bonds = bonds
              cashReturn = cash
              inflationRate = rate
              inflationVolatility = volatility
              inflationPersistence = persistence
              realCashSpread = spread
              correlations =
                { stockBond = stockBond
                  stockInflation = stockInflation
                  bondInflation = bondInflation } }
    }

let ``convert [AssumptionSetsInput] to [AssumptionSets]`` (input: AssumptionSetsInput) : Result<AssumptionSets, IAppError> =
    input.sets
    |> List.map ``convert [AssumptionSetInput] to [AssumptionSet]``
    |> all
    |> Result.bind (AssumptionSet.create input.version >> lift)

// Every parameter a set gives, by its name in errors and its path in the file; each ends in a numeric "value".
let private assumptionSetParameters =
    [ "stock return", [ "stocks"; "return" ]
      "stock volatility", [ "stocks"; "volatility" ]
      "stock income yield", [ "stocks"; "incomeYield" ]
      "bond return", [ "bonds"; "return" ]
      "bond volatility", [ "bonds"; "volatility" ]
      "bond income yield", [ "bonds"; "incomeYield" ]
      "cash return", [ "cash"; "return" ]
      "inflation rate", [ "inflation"; "rate" ]
      "inflation volatility", [ "inflation"; "volatility" ]
      "inflation persistence", [ "inflation"; "persistence" ]
      "real cash spread", [ "realCashSpread" ]
      "stock–bond correlation", [ "correlations"; "stockBond" ]
      "stock–inflation correlation", [ "correlations"; "stockInflation" ]
      "bond–inflation correlation", [ "correlations"; "bondInflation" ] ]

/// The first parameter some set of the file leaves off (or gives no numeric value), named with its set; read before
/// the file is deserialised, whose own error would name only a record field.
let private ``find [missing Assumption Set parameter]`` (json: string) : MonteCarloError option =
    let rec gives (element: JsonElement) (path: string list) =
        element.ValueKind = JsonValueKind.Object
        && match path with
           | [] ->
               match element.TryGetProperty "value" with
               | true, v -> v.ValueKind = JsonValueKind.Number
               | _ -> false
           | field :: rest ->
               match element.TryGetProperty field with
               | true, child -> gives child rest
               | _ -> false
    let missingIn (set: JsonElement) =
        let name =
            match set.TryGetProperty "name" with
            | true, n when n.ValueKind = JsonValueKind.String -> n.GetString()
            | _ -> "(unnamed)"
        assumptionSetParameters
        |> List.tryFind (fun (_, path) -> not (gives set path))
        |> Option.map (fun (item, _) -> AssumptionSetParameterMissing(name, item))
    try
        use document = JsonDocument.Parse json
        match document.RootElement.ValueKind, document.RootElement.TryGetProperty "sets" with
        | JsonValueKind.Object, (true, sets) when sets.ValueKind = JsonValueKind.Array ->
            sets.EnumerateArray() |> Seq.filter (fun s -> s.ValueKind = JsonValueKind.Object) |> Seq.tryPick missingIn
        | _ -> None
    with :? JsonException ->
        None

let readAssumptionSets (json: string) : Result<AssumptionSets, IAppError> =
    match ``find [missing Assumption Set parameter]`` json with
    | Some missing -> fail missing
    | None -> json |> Json.fromJson<AssumptionSetsInput> |> Result.bind ``convert [AssumptionSetsInput] to [AssumptionSets]``

/// SHA-256 of the text with CRLF read as LF, as lowercase hex, so a Windows checkout hashes like any other.
let contentSha256 (text: string) : string =
    let bytes = Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n"))
    SHA256.HashData bytes |> Convert.ToHexString |> _.ToLowerInvariant()

let private ``convert [csv line] to [month and returns]`` (lineNumber: int) (line: string) =
    let parts = line.Split ','
    let number (s: string) =
        match Double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture) with
        | true, v -> Some v
        | _ -> None
    let month =
        match parts with
        | [| m; _; _; _; _ |] when m.Length = 7 && m[4] = '-' ->
            match Int32.TryParse(m.Substring(0, 4)), Int32.TryParse(m.Substring 5) with
            | (true, y), (true, mo) when mo >= 1 && mo <= 12 -> Some(Month.create y mo)
            | _ -> None
        | _ -> None
    match month, parts |> Array.skip (min 1 parts.Length) |> Array.map number with
    | Some m, [| Some s; Some b; Some c; Some i |] -> Ok(m, s, b, c, i)
    | _ -> fail (MarketHistoryRowMalformed(lineNumber, line))

/// The market history CSV, refused when its hash differs from the version file's.
let readMarketHistory (versionJson: string) (csv: string) : Result<MarketHistory, IAppError> =
    result {
        let! version = versionJson |> Json.fromJson<MarketHistoryVersionInput>
        let actual = contentSha256 csv
        do! if actual = version.csvSha256 then Ok() else fail (MarketHistoryHashMismatch(version.csvSha256, actual))
        let lines = csv.Replace("\r\n", "\n").TrimEnd('\n').Split '\n'
        do!
            if lines[0] = "month,stock,bond,cash,inflation" then Ok()
            else fail (MarketHistoryHeaderUnexpected lines[0])
        let! rows = lines |> Array.toList |> List.tail |> List.mapi (fun i l -> ``convert [csv line] to [month and returns]`` (i + 2) l) |> all
        match rows with
        | [] -> return! fail MarketHistoryIsEmpty
        | (first, _, _, _, _) :: _ ->
            let outOfSequence =
                rows |> List.mapi (fun i (m, _, _, _, _) -> i, m) |> List.tryFind (fun (i, m) -> m <> (first |> Month.addMonths i))
            match outOfSequence with
            | Some(i, m) -> return! fail (MarketHistoryMonthOutOfSequence(i + 2, first |> Month.addMonths i |> Month.toString, Month.toString m))
            | None ->
                return
                    { version = version.version
                      firstMonth = first
                      stock = rows |> List.map (fun (_, s, _, _, _) -> s) |> Array.ofList
                      bond = rows |> List.map (fun (_, _, b, _, _) -> b) |> Array.ofList
                      cash = rows |> List.map (fun (_, _, _, c, _) -> c) |> Array.ofList
                      inflation = rows |> List.map (fun (_, _, _, _, i) -> i) |> Array.ofList }
    }

let embeddedRulesData () : Result<RulesData, IAppError> =
    EmbeddedData.rulesDataJson () |> lift |> Result.bind readRulesData

let embeddedAssumptionSets () : Result<AssumptionSets, IAppError> =
    EmbeddedData.assumptionSetsJson () |> lift |> Result.bind readAssumptionSets

let embeddedMarketHistory () : Result<MarketHistory, IAppError> =
    result {
        let! versionJson = EmbeddedData.marketHistoryVersionJson () |> lift
        let! csv = EmbeddedData.marketHistoryCsv () |> lift
        return! readMarketHistory versionJson csv
    }

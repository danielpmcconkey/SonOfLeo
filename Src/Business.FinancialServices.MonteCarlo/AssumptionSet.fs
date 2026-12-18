module Business.FinancialServices.MonteCarlo.AssumptionSet

open Business.FinancialServices.MonteCarlo.MonteCarloError

type ReturnConvention =
    | Geometric
    | Arithmetic

// Rates, volatilities and yields are annual fractions (5.70% is 0.057). filledFrom names where a value the
// source does not publish was taken from; None for a published value.
type AssumptionValue =
    { value: float
      convention: ReturnConvention option
      filledFrom: string option
      note: string option }

type AssetAssumptions =
    { expectedReturn: AssumptionValue
      volatility: AssumptionValue
      incomeYield: AssumptionValue }

type Correlations =
    { stockBond: AssumptionValue
      stockInflation: AssumptionValue
      bondInflation: AssumptionValue }

type AssumptionSet =
    { name: string
      source: string
      asOf: string option
      period: (string * string) option
      stocks: AssetAssumptions
      bonds: AssetAssumptions
      cashReturn: AssumptionValue
      inflationRate: AssumptionValue
      inflationVolatility: AssumptionValue
      inflationPersistence: AssumptionValue
      realCashSpread: AssumptionValue
      correlations: Correlations }

type AssumptionSets = private { version: string option; sets: AssumptionSet list }

let version (s: AssumptionSets) = s.version
let sets (s: AssumptionSets) = s.sets

let tryFind (name: string) (s: AssumptionSets) : AssumptionSet option =
    s.sets |> List.tryFind (fun (set: AssumptionSet) -> set.name = name)

let private validate (set: AssumptionSet) : Result<AssumptionSet, MonteCarloError> =
    let correlations =
        [ "stock–bond", set.correlations.stockBond.value
          "stock–inflation", set.correlations.stockInflation.value
          "bond–inflation", set.correlations.bondInflation.value ]
    let volatilities =
        [ "stock", set.stocks.volatility.value
          "bond", set.bonds.volatility.value
          "inflation", set.inflationVolatility.value ]
    // Rates that become monthly as (1 + r)^(1/12) − 1, which has no value at or below −100%.
    let rates =
        [ "expected inflation", set.inflationRate.value
          "real cash spread", set.realCashSpread.value ]
    match
        set.stocks.expectedReturn.convention,
        set.bonds.expectedReturn.convention,
        correlations |> List.tryFind (fun (_, c) -> not (c >= -1.0 && c <= 1.0)),
        volatilities |> List.tryFind (fun (_, v) -> not (v >= 0.0)),
        rates |> List.tryFind (fun (_, r) -> not (r > -1.0))
    with
    | None, _, _, _, _ -> Error(AssumptionSetConventionMissing(set.name, "the stock return"))
    | _, None, _, _, _ -> Error(AssumptionSetConventionMissing(set.name, "the bond return"))
    | _, _, Some(pair, c), _, _ -> Error(AssumptionSetCorrelationOutOfRange(set.name, pair, c))
    | _, _, _, Some(item, v), _ -> Error(AssumptionSetVolatilityNegative(set.name, item, v))
    | _, _, _, _, Some(item, r) -> Error(AssumptionSetRateNotAboveMinusOne(set.name, item, r))
    | Some _, Some _, None, None, None ->
        let phi = set.inflationPersistence.value
        if phi > -1.0 && phi < 1.0 then Ok set else Error(AssumptionSetPersistenceOutOfRange(set.name, phi))

let create (version: string option) (sets: AssumptionSet list) : Result<AssumptionSets, MonteCarloError> =
    match sets |> List.countBy (fun (s: AssumptionSet) -> s.name) |> List.tryFind (fun (_, n) -> n > 1) with
    | Some(name, _) -> Error(AssumptionSetNameRepeated name)
    | None ->
        let rec all (acc: AssumptionSet list) (rest: AssumptionSet list) =
            match rest with
            | [] -> Ok(List.rev acc)
            | s :: tail ->
                match validate s with
                | Ok v -> all (v :: acc) tail
                | Error e -> Error e
        all [] sets |> Result.map (fun valid -> { version = version; sets = valid })

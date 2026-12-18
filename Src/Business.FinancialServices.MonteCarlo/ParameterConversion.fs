module Business.FinancialServices.MonteCarlo.ParameterConversion

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.AssumptionSet

type LogMoments = { mean: float; variance: float }

type ConversionFailure =
    | NoLogReturn
    | NotConverged

let private tolerance = 1e-12
let private iterationCap = 1000

/// The annual log mean and log variance of a return with this expected value and volatility. Arithmetic A:
/// s² = ln(1 + σ²/(1 + A)²), mean ln(1 + A) − s²/2. Geometric G: A and s² solved together from
/// 1 + A = (1 + G)·e^(s²/2) until both move less than 10⁻¹², mean ln(1 + G).
let annual (convention: ReturnConvention) (expected: float) (volatility: float) : Result<LogMoments, ConversionFailure> =
    let logVariance (a: float) = DeterministicMath.log (1.0 + volatility * volatility / ((1.0 + a) * (1.0 + a)))
    if not (1.0 + expected > 0.0) then
        Error NoLogReturn
    else
        match convention with
        | Arithmetic ->
            let s2 = logVariance expected
            Ok { mean = DeterministicMath.log (1.0 + expected) - s2 / 2.0; variance = s2 }
        | Geometric ->
            let rec solve (a: float) (s2: float) (iteration: int) =
                if iteration = iterationCap then
                    Error NotConverged
                else
                    let a' = (1.0 + expected) * DeterministicMath.exp (s2 / 2.0) - 1.0
                    let s2' = logVariance a'
                    if abs (a' - a) < tolerance && abs (s2' - s2) < tolerance then
                        Ok { mean = DeterministicMath.log (1.0 + expected); variance = s2' }
                    else
                        solve a' s2' (iteration + 1)
            solve expected (logVariance expected) 0

/// The annual log moments divided by 12.
let monthly (convention: ReturnConvention) (expected: float) (volatility: float) : Result<LogMoments, ConversionFailure> =
    annual convention expected volatility |> Result.map (fun m -> { mean = m.mean / 12.0; variance = m.variance / 12.0 })

/// The stationary variance of inflation's monthly deviation that gives a year's inflation (twelve monthly rates
/// summed) the annual volatility σ at persistence φ: σ² / (12 + 2·Σ_{k=1..11} (12 − k)·φ^k).
let inflationDeviationVariance (annualVolatility: float) (persistence: float) : float =
    let mutable sum = 0.0
    for k in 1 .. 11 do
        sum <- sum + float (12 - k) * DeterministicMath.intPow persistence k
    annualVolatility * annualVolatility / (12.0 + 2.0 * sum)

/// v·(1 − φ²).
let inflationShockVariance (annualVolatility: float) (persistence: float) : float =
    inflationDeviationVariance annualVolatility persistence * (1.0 - persistence * persistence)

// Monthly: log moments, rates and yields. initialDeviation is the deviation before the first month.
type MonthlyParameters =
    { stock: LogMoments
      bond: LogMoments
      inflationMean: float
      inflationShockVariance: float
      persistence: float
      initialDeviation: float
      cashSpread: float
      stockYield: float
      bondYield: float }

let private failure (set: AssumptionSet) (asset: AssetClass) (expected: float) (f: ConversionFailure) : MonteCarloError =
    match f with
    | NoLogReturn -> FutureReturnOutOfRange(set.name, asset, expected)
    | NotConverged -> FutureReturnConversionNotConverged(set.name, asset, expected)

/// The stock or bond monthly log moments at this expected annual return, in the set's own convention.
let assetMonthly (set: AssumptionSet) (asset: AssetClass) (expected: float) : Result<LogMoments, MonteCarloError> =
    let assets =
        match asset with
        | Stock -> set.stocks
        | Bond -> set.bonds
    // AssumptionSet.create refuses a stock or bond return without a convention.
    let convention = assets.expectedReturn.convention |> Option.defaultValue Geometric
    monthly convention expected assets.volatility.value |> Result.mapError (failure set asset expected)

/// The set's monthly parameters; asOfInflation is the configured annual inflation at the as-of date, refused at
/// −100% or less, which has no monthly rate.
let forAssumptionSet (set: AssumptionSet) (asOfInflation: float) : Result<MonthlyParameters, MonteCarloError> =
    match
        asOfInflation > -1.0,
        assetMonthly set Stock set.stocks.expectedReturn.value,
        assetMonthly set Bond set.bonds.expectedReturn.value
    with
    | false, _, _ -> Error(AsOfInflationNotAboveMinusOne asOfInflation)
    | _, Error e, _
    | _, _, Error e -> Error e
    | true, Ok stock, Ok bond ->
        let persistence = set.inflationPersistence.value
        let inflationMean = DeterministicMath.monthlyRate set.inflationRate.value
        Ok
            { stock = stock
              bond = bond
              inflationMean = inflationMean
              inflationShockVariance = inflationShockVariance set.inflationVolatility.value persistence
              persistence = persistence
              initialDeviation = DeterministicMath.monthlyRate asOfInflation - inflationMean
              cashSpread = DeterministicMath.monthlyRate set.realCashSpread.value
              stockYield = set.stocks.incomeYield.value / 12.0
              bondYield = set.bonds.incomeYield.value / 12.0 }

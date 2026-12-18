module Business.FinancialServices.MonteCarlo.FutureGenerators

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.AssumptionSet
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.ParameterConversion

type IFutureGenerator =
    abstract Identity: string
    abstract Generate: futureSet: FutureSetId -> n: int -> months: int -> Result<Future, MonteCarloError>

// Annual standard deviations of the stock and bond expected returns, in the set's own convention.
type ParameterUncertainty = { stockSd: float; bondSd: float }

type LognormalSettings =
    { firstMonth: Month.Month
      asOfInflation: float
      stockBondCorrelation: float
      fatTailDegreesOfFreedom: float option
      parameterUncertainty: ParameterUncertainty option }

type LognormalGenerator =
    private
        { assumptionSet: AssumptionSet
          settings: LognormalSettings
          parameters: MonthlyParameters
          correlationFactor: float[,] }

    interface IFutureGenerator with
        member _.Identity = $"{ModelVersion.generatorIdentity}/lognormal"
        // Each Future draws from three streams of its own (monthly shocks, chi-square, parameters), seeded by the
        // Future set and n alone, so a switch turned on leaves the other streams' draws unchanged.
        member g.Generate (futureSet: FutureSetId) (n: int) (months: int) =
            let set = g.assumptionSet
            let drawnParameters =
                match g.settings.parameterUncertainty with
                | None -> Ok g.parameters
                | Some uncertainty ->
                    let stream = Normal.create (Rng.seedFor futureSet Rng.Parameter n)
                    let stockExpected = set.stocks.expectedReturn.value + uncertainty.stockSd * Normal.next stream
                    let bondExpected = set.bonds.expectedReturn.value + uncertainty.bondSd * Normal.next stream
                    match assetMonthly set "stock" set.stocks stockExpected, assetMonthly set "bond" set.bonds bondExpected with
                    | Error e, _
                    | _, Error e -> Error e
                    | Ok stock, Ok bond -> Ok { g.parameters with stock = stock; bond = bond }
            match n < 0, drawnParameters with
            | true, _ -> Error(FutureNumberNegative n)
            | _, Error e -> Error e
            | false, Ok p ->
                let count = max 0 months
                let scales = [| sqrt p.stock.variance; sqrt p.bond.variance; sqrt p.inflationShockVariance |]
                let l = g.correlationFactor |> Array2D.mapi (fun i _ v -> scales[i] * v)
                let monthly = Normal.create (Rng.seedFor futureSet Rng.Monthly n)
                let chiSquare = Normal.create (Rng.seedFor futureSet Rng.ChiSquare n)
                let stockTotal = Array.zeroCreate count
                let bondTotal = Array.zeroCreate count
                let cash = Array.zeroCreate count
                let inflation = Array.zeroCreate count
                let mutable deviation = p.initialDeviation
                for t in 0 .. count - 1 do
                    let z1 = Normal.next monthly
                    let z2 = Normal.next monthly
                    let z3 = Normal.next monthly
                    let tail =
                        match g.settings.fatTailDegreesOfFreedom with
                        | Some degrees -> StudentT.draw chiSquare degrees
                        | None -> 1.0
                    let e1 = (l[0, 0] * z1) * tail
                    let e2 = (l[1, 0] * z1 + l[1, 1] * z2) * tail
                    let e3 = (l[2, 0] * z1 + l[2, 1] * z2 + l[2, 2] * z3) * tail
                    stockTotal[t] <- DeterministicMath.exp (p.stock.mean + e1) - 1.0
                    bondTotal[t] <- DeterministicMath.exp (p.bond.mean + e2) - 1.0
                    deviation <- p.persistence * deviation + e3
                    inflation[t] <- p.inflationMean + deviation
                    cash[t] <- inflation[t] + p.cashSpread
                Ok
                    { firstMonth = g.settings.firstMonth
                      months = count
                      stockTotal = stockTotal
                      bondTotal = bondTotal
                      cash = cash
                      inflation = inflation
                      stockYield = p.stockYield
                      bondYield = p.bondYield }

module LognormalGenerator =
    /// The set's correlations among the stock, bond and inflation draws, stock–bond replaced by the Run's value.
    let correlationMatrix (set: AssumptionSet) (stockBondCorrelation: float) : float[,] =
        let sb = stockBondCorrelation
        let si = set.correlations.stockInflation.value
        let bi = set.correlations.bondInflation.value
        array2D [ [ 1.0; sb; si ]; [ sb; 1.0; bi ]; [ si; bi; 1.0 ] ]

    /// Refuses a correlation matrix, after the override, that is not positive semidefinite (naming the set and
    /// the override), fat-tail degrees of freedom of 2 or less, and a return with no log mean.
    let create (set: AssumptionSet) (settings: LognormalSettings) : Result<LognormalGenerator, MonteCarloError> =
        match settings.fatTailDegreesOfFreedom with
        | Some degrees when not (degrees > 2.0) -> Error(FatTailDegreesOfFreedomNotAboveTwo degrees)
        | _ ->
            match Cholesky.factor (correlationMatrix set settings.stockBondCorrelation) with
            | None -> Error(AssumptionSetCorrelationsNotPositiveSemidefinite(set.name, settings.stockBondCorrelation))
            | Some factor ->
                forAssumptionSet set settings.asOfInflation
                |> Result.map (fun parameters ->
                    { assumptionSet = set
                      settings = settings
                      parameters = parameters
                      correlationFactor = factor })

    let generate (futureSet: FutureSetId) (n: int) (months: int) (g: LognormalGenerator) : Result<Future, MonteCarloError> =
        (g :> IFutureGenerator).Generate futureSet n months

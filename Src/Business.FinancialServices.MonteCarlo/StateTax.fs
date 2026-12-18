module Business.FinancialServices.MonteCarlo.StateTax

open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData
open Business.FinancialServices.MonteCarlo.TaxYear

/// The configured state's rules; a state the rules data does not carry fails the Run, naming it.
let check (state: string) (rules: RulesData) : Result<StateRules, MonteCarloError> =
    let states = (RulesData.tables rules).states
    match states |> Map.tryFind state with
    | Some s -> Ok s
    | None ->
        let carried = states |> Map.toList |> List.map fst |> String.concat ", "
        Error(TaxStateNotCarried(state, carried))

/// From federal adjusted gross income, less taxable Social Security where the state deducts it, less the state's
/// standard deduction, at the state's flat rate.
let forYear (rules: StateYearRules) (adjustedGrossIncome: float<usd>) (taxableSocialSecurity: float<usd>) : float<usd> =
    let socialSecurity =
        if rules.socialSecurityDeductedInFull then taxableSocialSecurity else 0.0<usd>
    let taxable = adjustedGrossIncome - socialSecurity - rules.standardDeduction
    rules.rate * max 0.0<usd> taxable

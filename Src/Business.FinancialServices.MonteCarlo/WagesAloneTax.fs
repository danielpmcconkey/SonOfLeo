module Business.FinancialServices.MonteCarlo.WagesAloneTax

open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.TaxYear

/// The federal and state income tax on the wages as the year's only income, with the full deductions and nothing
/// carried in.
let compute (rules: TaxYearRules) (personsAge65ByYearEnd: int) (wages: float<usd>) : float<usd> =
    let income =
        { noIncome with
            wages = wages
            personsAge65ByYearEnd = personsAge65ByYearEnd }
    let result = TaxForYear.compute rules nothingCarried income
    result.federalIncomeTax + result.stateTax

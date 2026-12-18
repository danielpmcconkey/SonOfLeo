module Business.FinancialServices.MonteCarlo.AdditionalTax

open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.TaxYear

/// A distribution from a qualified plan or IRA before the owner is 59½ bears the additional tax, except one from an
/// employer plan the owner separated from in or after the calendar year they turn 55.
let earlyDistributionApplies (rules: TaxYearRules) (ownerAgeMonths: int) (ruleOf55: bool) : bool =
    ownerAgeMonths < rules.earlyDistributionAgeMonths && not ruleOf55

let ruleOf55Applies (rules: TaxYearRules) (ownerBirthYear: int) (separationYear: int) : bool =
    separationYear >= ownerBirthYear + rules.ruleOf55Age

/// A conversion's taxable amount withdrawn within the five taxable years beginning with its year.
let withinConversionPeriod (rules: TaxYearRules) (conversionYear: int) (withdrawalYear: int) : bool =
    withdrawalYear < conversionYear + rules.rothConversionYears

let hsaNonQualifiedApplies (rules: TaxYearRules) (ownerAgeMonths: int) : bool =
    ownerAgeMonths < rules.hsaNonQualifiedEndsAgeMonths

/// Computed on income already counted; never added to income.
let tax (rules: TaxYearRules) (earlyDistributionBase: float<usd>) (hsaNonQualifiedBase: float<usd>) : float<usd> =
    rules.earlyDistributionRate * max 0.0<usd> earlyDistributionBase
    + rules.hsaNonQualifiedRate * max 0.0<usd> hsaNonQualifiedBase

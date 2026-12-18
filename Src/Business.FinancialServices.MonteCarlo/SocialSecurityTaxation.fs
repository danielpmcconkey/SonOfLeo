module Business.FinancialServices.MonteCarlo.SocialSecurityTaxation

open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.TaxYear

/// The taxable part of the year's benefits (26 USC 86). Provisional income is the other income in adjusted gross
/// income plus the tier-one rate times the benefits.
let taxable (rules: TaxYearRules) (otherIncome: float<usd>) (benefits: float<usd>) : float<usd> =
    let benefits = max 0.0<usd> benefits
    let provisional = otherIncome + rules.socialSecurityTierOneRate * benefits
    let baseAmount = rules.socialSecurityBaseAmount
    let adjustedBase = rules.socialSecurityAdjustedBaseAmount
    let tierOne =
        min (rules.socialSecurityTierOneRate * benefits) (rules.socialSecurityTierOneRate * (provisional - baseAmount))
    if provisional <= baseAmount then
        0.0<usd>
    elif provisional <= adjustedBase then
        tierOne
    else
        let tierOneCap = rules.socialSecurityTierOneRate * (adjustedBase - baseAmount)
        min
            (rules.socialSecurityTierTwoRate * benefits)
            (rules.socialSecurityTierTwoRate * (provisional - adjustedBase) + min tierOne tierOneCap)

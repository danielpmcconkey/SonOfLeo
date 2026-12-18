module Business.FinancialServices.MonteCarlo.TaxYear

open Business.FinancialServices.MonteCarlo.Units

/// The rate that applies to income from `start` up to the next bracket's start.
type Bracket = { start: float<usd>; rate: float }

type StateYearRules =
    { state: string
      rate: float
      standardDeduction: float<usd>
      socialSecurityDeductedInFull: bool }

/// One year's tax parameters, filing jointly, as the rules data projects them for that year.
type TaxYearRules =
    { year: int
      ordinaryBrackets: Bracket[]
      capitalGainsBrackets: Bracket[]
      standardDeduction: float<usd>
      additionalDeduction65: float<usd>
      seniorDeductionPerPerson: float<usd>
      seniorDeductionPhaseOutRate: float
      seniorDeductionPhaseOutThreshold: float<usd>
      niitRate: float
      niitThreshold: float<usd>
      capitalLossLimit: float<usd>
      socialSecurityBaseAmount: float<usd>
      socialSecurityAdjustedBaseAmount: float<usd>
      socialSecurityTierOneRate: float
      socialSecurityTierTwoRate: float
      earlyDistributionRate: float
      earlyDistributionAgeMonths: int
      ruleOf55Age: int
      rothConversionYears: int
      hsaNonQualifiedRate: float
      hsaNonQualifiedEndsAgeMonths: int
      passiveLossAllowance: float<usd>
      passiveLossPhaseOutRate: float
      passiveLossPhaseOutStart: float<usd>
      depreciationRecoveryYears: float
      stateRules: StateYearRules }

/// The year's income, nominal. Gains are net realised gains of each term, negative for a net loss. The two
/// additional-tax bases are parts of income already counted above, never more income. A Roth conversion is ordinary
/// income, recorded apart from withdrawals.
type TaxYearIncome =
    { wages: float<usd>
      taxDeferredDistributions: float<usd>
      rothConversions: float<usd>
      rothEarningsWithdrawn: float<usd>
      hsaNonQualifiedWithdrawals: float<usd>
      interest: float<usd>
      qualifiedDividends: float<usd>
      shortTermGains: float<usd>
      longTermGains: float<usd>
      socialSecurityBenefits: float<usd>
      rent: float<usd>
      rentalExpenses: float<usd>
      rentalLoanInterest: float<usd>
      rentalDepreciation: float<usd>
      earlyDistributionBase: float<usd>
      hsaNonQualifiedBase: float<usd>
      personsAge65ByYearEnd: int }

/// Both are amounts of loss, not below zero.
type CarriedTaxState =
    { capitalLossCarryforward: float<usd>
      suspendedPassiveLoss: float<usd> }

type TaxYearResult =
    { rentalNetResult: float<usd>
      rentalIncomeCounted: float<usd>
      passiveLossAllowance: float<usd>
      shortTermGainAsOrdinary: float<usd>
      netCapitalGain: float<usd>
      capitalLossDeducted: float<usd>
      taxableSocialSecurity: float<usd>
      adjustedGrossIncome: float<usd>
      deductions: float<usd>
      taxableIncome: float<usd>
      ordinaryTaxableIncome: float<usd>
      federalIncomeTax: float<usd>
      netInvestmentIncome: float<usd>
      netInvestmentIncomeTax: float<usd>
      additionalTax: float<usd>
      stateTax: float<usd>
      totalTax: float<usd>
      carriedOut: CarriedTaxState }

let noIncome: TaxYearIncome =
    { wages = 0.0<usd>
      taxDeferredDistributions = 0.0<usd>
      rothConversions = 0.0<usd>
      rothEarningsWithdrawn = 0.0<usd>
      hsaNonQualifiedWithdrawals = 0.0<usd>
      interest = 0.0<usd>
      qualifiedDividends = 0.0<usd>
      shortTermGains = 0.0<usd>
      longTermGains = 0.0<usd>
      socialSecurityBenefits = 0.0<usd>
      rent = 0.0<usd>
      rentalExpenses = 0.0<usd>
      rentalLoanInterest = 0.0<usd>
      rentalDepreciation = 0.0<usd>
      earlyDistributionBase = 0.0<usd>
      hsaNonQualifiedBase = 0.0<usd>
      personsAge65ByYearEnd = 0 }

let nothingCarried: CarriedTaxState =
    { capitalLossCarryforward = 0.0<usd>
      suspendedPassiveLoss = 0.0<usd> }

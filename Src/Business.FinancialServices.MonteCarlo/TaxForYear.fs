module Business.FinancialServices.MonteCarlo.TaxForYear

open System
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.TaxYear

module TaxRowIds =
    let standardDeduction = "federal.standardDeduction.mfj"
    let additionalDeduction65 = "federal.additionalDeduction65.married"
    let seniorDeductionPerPerson = "federal.seniorDeduction.perPerson"
    let seniorDeductionPhaseOutRate = "federal.seniorDeduction.phaseOutRate"
    let seniorDeductionPhaseOutThreshold = "federal.seniorDeduction.phaseOutThreshold.mfj"
    let niitRate = "federal.niit.rate"
    let niitThreshold = "federal.niit.threshold.mfj"
    let capitalLossLimit = "federal.capitalLoss.ordinaryIncomeLimit"
    let socialSecurityBaseAmount = "socialSecurityTaxation.baseAmount.mfj"
    let socialSecurityAdjustedBaseAmount = "socialSecurityTaxation.adjustedBaseAmount.mfj"
    let socialSecurityTierOneRate = "socialSecurityTaxation.tierOneRate"
    let socialSecurityTierTwoRate = "socialSecurityTaxation.tierTwoRate"
    let earlyDistributionRate = "additionalTax.earlyDistribution.rate"
    let earlyDistributionAge = "additionalTax.earlyDistribution.age"
    let ruleOf55Age = "additionalTax.ruleOf55.age"
    let rothConversionYears = "additionalTax.rothConversion.years"
    let hsaNonQualifiedRate = "additionalTax.hsaNonQualified.rate"
    let hsaNonQualifiedEndsAtAge = "additionalTax.hsaNonQualified.endsAtAge"
    let passiveLossAllowance = "rental.passiveLoss.allowance"
    let passiveLossPhaseOutRate = "rental.passiveLoss.phaseOutRate"
    let passiveLossPhaseOutStart = "rental.passiveLoss.phaseOutStart"
    let depreciationRecoveryYears = "rental.depreciation.recoveryYears"

(* The core's errors are not IAppError until the boundary, so Result.convertListOfResultsToResultsList does not apply. *)
let private allOk (results: Result<'T, MonteCarloError> list) : Result<'T list, MonteCarloError> =
    List.foldBack
        (fun r acc ->
            match r, acc with
            | Ok x, Ok xs -> Ok(x :: xs)
            | Error e, _ -> Error e
            | _, Error e -> Error e)
        results
        (Ok [])

/// Each tax row's position in a RulesYear's values, resolved once per Run.
type TaxRuleIndex =
    private
        { brackets: (float * int)[]
          capitalGainsBrackets: (float * int)[]
          standardDeduction: int
          additionalDeduction65: int
          seniorDeductionPerPerson: int
          seniorDeductionPhaseOutRate: int
          seniorDeductionPhaseOutThreshold: int
          niitRate: int
          niitThreshold: int
          capitalLossLimit: int
          socialSecurityBaseAmount: int
          socialSecurityAdjustedBaseAmount: int
          socialSecurityTierOneRate: int
          socialSecurityTierTwoRate: int
          earlyDistributionRate: int
          earlyDistributionAge: int
          ruleOf55Age: int
          rothConversionYears: int
          hsaNonQualifiedRate: int
          hsaNonQualifiedEndsAtAge: int
          passiveLossAllowance: int
          passiveLossPhaseOutRate: int
          passiveLossPhaseOutStart: int
          depreciationRecoveryYears: int
          state: string
          stateRate: int
          stateStandardDeduction: int
          socialSecurityDeductedInFull: bool }

/// Resolves the tax rows for the configured state; fails the Run on a state the rules data does not carry.
let prepare (state: string) (rules: RulesData) : Result<TaxRuleIndex, MonteCarloError> =
    let at rowId = rules |> RulesData.indexOf rowId
    let edges (list: BracketEdge list) =
        list
        |> List.map (fun (b: BracketEdge) -> at b.mfjRow |> Result.map (fun i -> b.rate, i))
        |> allOk
        |> Result.map Array.ofList
    let tables = RulesData.tables rules
    result {
        let! stateRules = rules |> StateTax.check state
        let! brackets = edges tables.ordinaryBrackets
        let! capitalGainsBrackets = edges tables.capitalGainsBrackets
        let! standardDeduction = at TaxRowIds.standardDeduction
        let! additionalDeduction65 = at TaxRowIds.additionalDeduction65
        let! seniorDeductionPerPerson = at TaxRowIds.seniorDeductionPerPerson
        let! seniorDeductionPhaseOutRate = at TaxRowIds.seniorDeductionPhaseOutRate
        let! seniorDeductionPhaseOutThreshold = at TaxRowIds.seniorDeductionPhaseOutThreshold
        let! niitRate = at TaxRowIds.niitRate
        let! niitThreshold = at TaxRowIds.niitThreshold
        let! capitalLossLimit = at TaxRowIds.capitalLossLimit
        let! socialSecurityBaseAmount = at TaxRowIds.socialSecurityBaseAmount
        let! socialSecurityAdjustedBaseAmount = at TaxRowIds.socialSecurityAdjustedBaseAmount
        let! socialSecurityTierOneRate = at TaxRowIds.socialSecurityTierOneRate
        let! socialSecurityTierTwoRate = at TaxRowIds.socialSecurityTierTwoRate
        let! earlyDistributionRate = at TaxRowIds.earlyDistributionRate
        let! earlyDistributionAge = at TaxRowIds.earlyDistributionAge
        let! ruleOf55Age = at TaxRowIds.ruleOf55Age
        let! rothConversionYears = at TaxRowIds.rothConversionYears
        let! hsaNonQualifiedRate = at TaxRowIds.hsaNonQualifiedRate
        let! hsaNonQualifiedEndsAtAge = at TaxRowIds.hsaNonQualifiedEndsAtAge
        let! passiveLossAllowance = at TaxRowIds.passiveLossAllowance
        let! passiveLossPhaseOutRate = at TaxRowIds.passiveLossPhaseOutRate
        let! passiveLossPhaseOutStart = at TaxRowIds.passiveLossPhaseOutStart
        let! depreciationRecoveryYears = at TaxRowIds.depreciationRecoveryYears
        let! stateRate = at stateRules.rateRow
        let! stateStandardDeduction = at stateRules.standardDeductionMfjRow
        return
            { brackets = brackets
              capitalGainsBrackets = capitalGainsBrackets
              standardDeduction = standardDeduction
              additionalDeduction65 = additionalDeduction65
              seniorDeductionPerPerson = seniorDeductionPerPerson
              seniorDeductionPhaseOutRate = seniorDeductionPhaseOutRate
              seniorDeductionPhaseOutThreshold = seniorDeductionPhaseOutThreshold
              niitRate = niitRate
              niitThreshold = niitThreshold
              capitalLossLimit = capitalLossLimit
              socialSecurityBaseAmount = socialSecurityBaseAmount
              socialSecurityAdjustedBaseAmount = socialSecurityAdjustedBaseAmount
              socialSecurityTierOneRate = socialSecurityTierOneRate
              socialSecurityTierTwoRate = socialSecurityTierTwoRate
              earlyDistributionRate = earlyDistributionRate
              earlyDistributionAge = earlyDistributionAge
              ruleOf55Age = ruleOf55Age
              rothConversionYears = rothConversionYears
              hsaNonQualifiedRate = hsaNonQualifiedRate
              hsaNonQualifiedEndsAtAge = hsaNonQualifiedEndsAtAge
              passiveLossAllowance = passiveLossAllowance
              passiveLossPhaseOutRate = passiveLossPhaseOutRate
              passiveLossPhaseOutStart = passiveLossPhaseOutStart
              depreciationRecoveryYears = depreciationRecoveryYears
              state = state
              stateRate = stateRate
              stateStandardDeduction = stateStandardDeduction
              socialSecurityDeductedInFull = stateRules.socialSecurityDeductedInFull }
    }

let private ageMonths (years: float) : int = int (Math.Round(years * 12.0))

/// The year's tax parameters from its projected rules values.
let rulesFor (index: TaxRuleIndex) (year: RulesYear) : TaxYearRules =
    let v (i: int) = year.values[i]
    let dollars (i: int) = year.values[i] * 1.0<usd>
    let brackets (edges: (float * int)[]) =
        edges |> Array.map (fun (rate, i) -> { start = dollars i; rate = rate })
    { year = year.year
      ordinaryBrackets = brackets index.brackets
      capitalGainsBrackets = brackets index.capitalGainsBrackets
      standardDeduction = dollars index.standardDeduction
      additionalDeduction65 = dollars index.additionalDeduction65
      seniorDeductionPerPerson = dollars index.seniorDeductionPerPerson
      seniorDeductionPhaseOutRate = v index.seniorDeductionPhaseOutRate
      seniorDeductionPhaseOutThreshold = dollars index.seniorDeductionPhaseOutThreshold
      niitRate = v index.niitRate
      niitThreshold = dollars index.niitThreshold
      capitalLossLimit = dollars index.capitalLossLimit
      socialSecurityBaseAmount = dollars index.socialSecurityBaseAmount
      socialSecurityAdjustedBaseAmount = dollars index.socialSecurityAdjustedBaseAmount
      socialSecurityTierOneRate = v index.socialSecurityTierOneRate
      socialSecurityTierTwoRate = v index.socialSecurityTierTwoRate
      earlyDistributionRate = v index.earlyDistributionRate
      earlyDistributionAgeMonths = ageMonths (v index.earlyDistributionAge)
      ruleOf55Age = int (Math.Round(v index.ruleOf55Age))
      rothConversionYears = int (Math.Round(v index.rothConversionYears))
      hsaNonQualifiedRate = v index.hsaNonQualifiedRate
      hsaNonQualifiedEndsAgeMonths = ageMonths (v index.hsaNonQualifiedEndsAtAge)
      passiveLossAllowance = dollars index.passiveLossAllowance
      passiveLossPhaseOutRate = v index.passiveLossPhaseOutRate
      passiveLossPhaseOutStart = dollars index.passiveLossPhaseOutStart
      depreciationRecoveryYears = v index.depreciationRecoveryYears
      stateRules =
        { state = index.state
          rate = v index.stateRate
          standardDeduction = dollars index.stateStandardDeduction
          socialSecurityDeductedInFull = index.socialSecurityDeductedInFull } }

let private rowIndices (index: TaxRuleIndex) : int list =
    [ yield! index.brackets |> Array.map snd
      yield! index.capitalGainsBrackets |> Array.map snd
      index.standardDeduction
      index.additionalDeduction65
      index.seniorDeductionPerPerson
      index.seniorDeductionPhaseOutRate
      index.seniorDeductionPhaseOutThreshold
      index.niitRate
      index.niitThreshold
      index.capitalLossLimit
      index.socialSecurityBaseAmount
      index.socialSecurityAdjustedBaseAmount
      index.socialSecurityTierOneRate
      index.socialSecurityTierTwoRate
      index.earlyDistributionRate
      index.earlyDistributionAge
      index.ruleOf55Age
      index.rothConversionYears
      index.hsaNonQualifiedRate
      index.hsaNonQualifiedEndsAtAge
      index.passiveLossAllowance
      index.passiveLossPhaseOutRate
      index.passiveLossPhaseOutStart
      index.depreciationRecoveryYears
      index.stateRate
      index.stateStandardDeduction ]

/// The year's tax parameters for the state, projecting only the tax rows for the year on the given index path. It
/// prepares the index on every call, so it is for a single year's look-up; a Life calls `prepare` once per Run and
/// then `rulesFor` on each projected year.
let yearRules
    (settings: RulesProjection.ProjectionSettings)
    (path: RulesProjection.IndexPath)
    (state: string)
    (year: int)
    (rules: RulesData)
    : Result<TaxYearRules, MonteCarloError> =
    result {
        let! index = prepare state rules
        let rows = RulesData.rows rules
        let values = Array.zeroCreate rows.Length
        let! projected =
            rowIndices index
            |> List.map (fun i -> RulesProjection.valueFor settings rules path year rows[i] |> Result.map (fun v -> i, v))
            |> allOk
        projected |> List.iter (fun (i, v) -> values[i] <- v)
        return rulesFor index { year = year; values = values }
    }

/// The household's federal and state income tax for the year, filing jointly, and what it carries into the next.
let compute (rules: TaxYearRules) (carried: CarriedTaxState) (income: TaxYearIncome) : TaxYearResult =
    let capital =
        CapitalLoss.net rules.capitalLossLimit carried.capitalLossCarryforward income.shortTermGains income.longTermGains
    let ordinaryOtherThanRental =
        income.wages
        + income.taxDeferredDistributions
        + income.rothConversions
        + income.rothEarningsWithdrawn
        + income.hsaNonQualifiedWithdrawals
        + income.interest
        + capital.shortTermGainAsOrdinary
        - capital.lossDeducted
    let preferential = income.qualifiedDividends + capital.netCapitalGain
    let incomeWithoutRental = ordinaryOtherThanRental + preferential
    let rentalNetResult =
        income.rent - income.rentalExpenses - income.rentalLoanInterest - income.rentalDepreciation
    let passive = PassiveLoss.apply rules incomeWithoutRental carried.suspendedPassiveLoss rentalNetResult
    let incomeOtherThanSocialSecurity = incomeWithoutRental + passive.incomeCounted
    let taxableSocialSecurity =
        SocialSecurityTaxation.taxable rules incomeOtherThanSocialSecurity income.socialSecurityBenefits
    let adjustedGrossIncome = incomeOtherThanSocialSecurity + taxableSocialSecurity
    let deductions = FederalTax.deductions rules income.personsAge65ByYearEnd adjustedGrossIncome
    let taxableIncomeBeforeFloor = adjustedGrossIncome - deductions
    let taxableIncome = max 0.0<usd> taxableIncomeBeforeFloor
    let preferentialTaxed = preferential |> max 0.0<usd> |> min taxableIncome
    let federalIncomeTax = FederalTax.incomeTax rules taxableIncome preferential
    let netInvestmentIncome =
        NetInvestmentIncomeTax.netInvestmentIncome
            income.interest
            income.qualifiedDividends
            (capital.shortTermGainAsOrdinary + capital.netCapitalGain - capital.lossDeducted)
            passive.incomeCounted
    let netInvestmentIncomeTax =
        NetInvestmentIncomeTax.tax rules.niitRate rules.niitThreshold adjustedGrossIncome netInvestmentIncome
    let additionalTax = AdditionalTax.tax rules income.earlyDistributionBase income.hsaNonQualifiedBase
    let stateTax = StateTax.forYear rules.stateRules adjustedGrossIncome taxableSocialSecurity
    { rentalNetResult = rentalNetResult
      rentalIncomeCounted = passive.incomeCounted
      passiveLossAllowance = passive.allowance
      shortTermGainAsOrdinary = capital.shortTermGainAsOrdinary
      netCapitalGain = capital.netCapitalGain
      capitalLossDeducted = capital.lossDeducted
      taxableSocialSecurity = taxableSocialSecurity
      adjustedGrossIncome = adjustedGrossIncome
      deductions = deductions
      taxableIncome = taxableIncome
      ordinaryTaxableIncome = taxableIncome - preferentialTaxed
      federalIncomeTax = federalIncomeTax
      netInvestmentIncome = netInvestmentIncome
      netInvestmentIncomeTax = netInvestmentIncomeTax
      additionalTax = additionalTax
      stateTax = stateTax
      totalTax = federalIncomeTax + netInvestmentIncomeTax + additionalTax + stateTax
      carriedOut =
        { capitalLossCarryforward = CapitalLoss.carryforwardAfterIncomeLimit capital taxableIncomeBeforeFloor
          suspendedPassiveLoss = passive.suspendedOut } }

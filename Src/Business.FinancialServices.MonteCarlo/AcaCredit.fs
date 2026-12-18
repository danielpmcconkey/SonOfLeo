module Business.FinancialServices.MonteCarlo.AcaCredit

open System
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData

type CreditForYear =
    { povertyLine: float<usd>
      incomeToPoverty: float
      applicablePercentage: float option
      credit: float<usd> }

module private Rows =
    let povertyGuideline (size: int) = $"aca.povertyGuideline.size{size}"
    let povertyAdditionalPerson = "aca.povertyGuideline.additionalPerson"
    let largestListedSize = 8
    let medicaidLine = "aca.medicaidLine"
    let eligibleMinimum = "aca.eligibleIncome.minimum"

/// ACA household income: AGI plus tax-exempt interest plus the Social Security benefits income tax does not count.
let householdIncome (agi: float<usd>) (taxExemptInterest: float<usd>) (nonTaxableSocialSecurity: float<usd>) : float<usd> =
    agi + taxExemptInterest + nonTaxableSocialSecurity

/// The poverty line the coverage year uses: the guideline of the year the rules data's lag gives (the prior year's),
/// for the tax household's size.
let povertyLine (rules: RulesData) (valueOf: RulesProjection.RulesValue) (coverageYear: int) (householdSize: int) : Result<float<usd>, MonteCarloError> =
    let year = coverageYear - (RulesData.tables rules).aca.povertyGuidelineLagYears
    if householdSize < 1 then
        Error(AcaTaxHouseholdSizeNotPositive(coverageYear, householdSize))
    elif householdSize <= Rows.largestListedSize then
        valueOf year (Rows.povertyGuideline householdSize) |> Result.map (fun v -> v * 1.0<usd>)
    else
        result {
            let! largest = valueOf year (Rows.povertyGuideline Rows.largestListedSize)
            let! additional = valueOf year Rows.povertyAdditionalPerson
            return (largest + additional * float (householdSize - Rows.largestListedSize)) * 1.0<usd>
        }

// Ratios and limits are compared rounded to 10⁻⁹, so income that is exactly an edge times the poverty line lands on
// the edge whatever the float quotient's last bit.
let private edge (x: float) : float = Math.Round(x, 9, MidpointRounding.AwayFromZero)

/// The required contribution's share of income at an income-to-poverty ratio; None outside the bands (no credit).
let applicablePercentage (bands: ApplicableBand list) (incomeToPoverty: float) : float option =
    let r = edge incomeToPoverty
    bands
    |> List.tryFind (fun b -> (b.fromRatioToPoverty |> Option.forall (fun f -> r >= edge f)) && r < edge b.toRatioToPoverty)
    |> Option.orElse (bands |> List.tryFind (fun b -> r = edge b.toRatioToPoverty))
    |> Option.map (fun b ->
        match b.fromRatioToPoverty with
        | Some f when b.toRatioToPoverty > f -> b.initial + (b.final - b.initial) * (r - f) / (b.toRatioToPoverty - f)
        | _ -> b.initial)

/// The year's premium tax credit: for each coverage month, the household's benchmark premium less a twelfth of the
/// applicable percentage of household income, never below zero. None above the income cap, and none at or below the
/// lower limit (the Medicaid line where the configured state's rules data says it expanded Medicaid, else the
/// eligibility minimum): Medicaid is not modelled. Both the credit and the Medicaid line measure income against the
/// one poverty line of the coverage year (the prior year's guideline), though Medicaid itself uses the current one.
let forYear
    (rules: RulesData)
    (valueOf: RulesProjection.RulesValue)
    (state: StateRules)
    (householdSize: int)
    (year: int)
    (income: float<usd>)
    (monthlyBenchmark: float<usd> list)
    : Result<CreditForYear, MonteCarloError> =
    result {
        let! poverty = povertyLine rules valueOf year householdSize
        let! bands = RulesProjection.applicablePercentageBands rules year
        let! lowerLimit =
            RulesProjection.lastSetValue (if state.medicaidExpansion then Rows.medicaidLine else Rows.eligibleMinimum) rules
        let cap = (RulesData.tables rules).applicablePercentage.noCreditAboveRatioToPoverty
        let ratio = income / poverty
        let percentage =
            if edge ratio > edge cap || edge ratio <= edge lowerLimit then None else applicablePercentage bands ratio
        let credit =
            match percentage with
            | None -> 0.0<usd>
            | Some p ->
                let monthlyContribution = p * income / 12.0
                monthlyBenchmark |> List.sumBy (fun premium -> max 0.0<usd> (premium - monthlyContribution))
        return
            { povertyLine = poverty
              incomeToPoverty = ratio
              applicablePercentage = percentage
              credit = credit }
    }

/// December's reconciliation: the estimate less the credit on actual income. Positive is repaid in full (no cap);
/// negative is refunded.
let reconciliation (estimatedCredit: float<usd>) (actualCredit: float<usd>) : float<usd> = estimatedCredit - actualCredit

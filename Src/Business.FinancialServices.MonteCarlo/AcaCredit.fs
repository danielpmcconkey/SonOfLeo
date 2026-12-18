module Business.FinancialServices.MonteCarlo.AcaCredit

open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData
open Business.FinancialServices.MonteCarlo.SocialSecurity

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
let povertyLine (rules: RulesData) (valueOf: RulesValue) (coverageYear: int) (householdSize: int) : Result<float<usd>, MonteCarloError> =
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

/// The required contribution's share of income at an income-to-poverty ratio; None outside the bands (no credit).
let applicablePercentage (bands: ApplicableBand list) (incomeToPoverty: float) : float option =
    let r = incomeToPoverty
    bands
    |> List.tryFind (fun b -> (b.fromRatioToPoverty |> Option.forall (fun f -> r >= f)) && r < b.toRatioToPoverty)
    |> Option.orElse (bands |> List.tryFind (fun b -> r = b.toRatioToPoverty))
    |> Option.map (fun b ->
        match b.fromRatioToPoverty with
        | Some f when b.toRatioToPoverty > f -> b.initial + (b.final - b.initial) * (r - f) / (b.toRatioToPoverty - f)
        | _ -> b.initial)

/// The year's premium tax credit: for each coverage month, the household's benchmark premium less a twelfth of the
/// applicable percentage of household income, never below zero. None above the income cap, and none below the
/// lower limit (the Medicaid line in an expansion state, else the eligibility minimum): Medicaid is not modelled.
let forYear
    (rules: RulesData)
    (valueOf: RulesValue)
    (medicaidExpansion: bool)
    (householdSize: int)
    (year: int)
    (income: float<usd>)
    (monthlyBenchmark: float<usd> list)
    : Result<CreditForYear, MonteCarloError> =
    result {
        let! poverty = povertyLine rules valueOf year householdSize
        let! bands = RulesProjection.applicablePercentageBands rules year
        let! lowerLimit = frozenValue (if medicaidExpansion then Rows.medicaidLine else Rows.eligibleMinimum) rules
        let cap = (RulesData.tables rules).applicablePercentage.noCreditAboveRatioToPoverty
        let ratio = income / poverty
        let percentage = if ratio > cap || ratio < lowerLimit then None else applicablePercentage bands ratio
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

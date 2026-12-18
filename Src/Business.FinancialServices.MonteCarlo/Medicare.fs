module Business.FinancialServices.MonteCarlo.Medicare

open NodaTime
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData

// One Person's Medicare costs for a month.
type MonthlyPremiums =
    { partB: float<usd>
      partD: float<usd>
      partBSurcharge: float<usd>
      partDSurcharge: float<usd>
      supplemental: float<usd> }

let partBPremiumRow = "medicare.partB.premium"
let partDBasePremiumRow = "medicare.partD.basePremium"

/// The age Medicare begins, which ends marketplace coverage. The HSA's Medicare premiums use it too.
let eligibilityAge = 65

/// The first month on Medicare: the month the Person attains 65 by the rules data's rule (the day before the
/// birthday). Born on the 1st, that is the month before the birthday month; otherwise the birthday month.
let firstMonth (birthdate: LocalDate) : Month.Month =
    birthdate |> SocialSecurity.attainsAge eligibilityAge 0 |> Month.ofDate

let isCovered (birthdate: LocalDate) (month: Month.Month) : bool = Month.index month >= Month.index (firstMonth birthdate)

/// Medicare income for the surcharge: AGI plus tax-exempt interest. Non-taxable Social Security is not added.
let householdIncome (agi: float<usd>) (taxExemptInterest: float<usd>) : float<usd> = agi + taxExemptInterest

/// The tax year whose income sets the year's surcharge tier: two years before.
let lookbackYear (rules: RulesData) (premiumYear: int) : int = premiumYear - (RulesData.tables rules).irmaa.lookbackYears

/// The household's Medicare income for a tax year: for a year wholly before the Retirement Date's year, the configured
/// base salary plus the bonus for the year; from the Retirement Date's year, the income the Life recorded.
let incomeOfTaxYear
    (retirementYear: int)
    (baseSalaryPlusBonus: int -> float<usd>)
    (recorded: int -> float<usd>)
    (taxYear: int)
    : float<usd> =
    if taxYear < retirementYear then baseSalaryPlusBonus taxYear else recorded taxYear

/// The surcharge tier (0 for none) for joint filers' Medicare income against the premium year's thresholds. Income
/// at a threshold stays in the lower tier, except where the rules data puts it in the tier (the top one).
let tier (rules: RulesData) (valueOf: RulesProjection.RulesValue) (premiumYear: int) (income: float<usd>) : Result<int, MonteCarloError> =
    let tiers = (RulesData.tables rules).irmaa.tiers
    let rec go (reached: int) (index: int) (rest: IrmaaTier list) =
        match rest with
        | [] -> Ok reached
        | t :: tail ->
            match valueOf premiumYear t.mfjThresholdRow with
            | Error e -> Error e
            | Ok threshold ->
                let inTier = if t.atThresholdInTier then float income >= threshold else float income > threshold
                go (if inTier then index else reached) (index + 1) tail
    go 0 1 tiers

/// One Person's Medicare costs for a month from 65: the year's Part B and Part D premiums from the rules data (each
/// rounded to $0.10 there), the surcharges for the tier of the household's Medicare income (by tax year) from two
/// years earlier, and the configured supplemental coverage grown by the medical trend over the Life's inflation.
let premiumsForMonth
    (rules: RulesData)
    (valueOf: RulesProjection.RulesValue)
    (supplementalToday: float<usdToday>)
    (growth: float<usd/usdToday>)
    (medicareIncomeOf: int -> float<usd>)
    (month: Month.Month)
    : Result<MonthlyPremiums, MonteCarloError> =
    let year = Month.year month
    let usd (x: float) = x * 1.0<usd>
    result {
        let! partB = valueOf year partBPremiumRow
        let! partD = valueOf year partDBasePremiumRow
        let! reached = tier rules valueOf year (medicareIncomeOf (lookbackYear rules year))
        let! surchargeB, surchargeD =
            match (RulesData.tables rules).irmaa.tiers |> List.tryItem (reached - 1) with
            | None -> Ok(0.0, 0.0)
            | Some t ->
                result {
                    let! b = valueOf year t.partBSurchargeRow
                    let! d = valueOf year t.partDSurchargeRow
                    return b, d
                }
        return
            { partB = usd partB
              partD = usd partD
              partBSurcharge = usd surchargeB
              partDSurcharge = usd surchargeD
              supplemental = supplementalToday * growth }
    }

/// Part B and Part D premiums with their surcharges: what an HSA may pay tax-free from its holder's 65th birthday.
let partsBAndD (p: MonthlyPremiums) : float<usd> = p.partB + p.partD + p.partBSurcharge + p.partDSurcharge

let total (p: MonthlyPremiums) : float<usd> = partsBAndD p + p.supplemental

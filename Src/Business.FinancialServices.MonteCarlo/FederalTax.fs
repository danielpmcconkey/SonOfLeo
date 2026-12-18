module Business.FinancialServices.MonteCarlo.FederalTax

open NodaTime
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.TaxYear

// The tax on the slice of income from `from` to `until`, each part at its bracket's rate. Brackets ascend by start.
let private taxOnSlice (brackets: Bracket[]) (from: float<usd>) (until: float<usd>) : float<usd> =
    let mutable tax = 0.0<usd>
    for i in 0 .. brackets.Length - 1 do
        let lower = max brackets[i].start from
        let upper =
            if i + 1 < brackets.Length then min brackets[i + 1].start until else until
        if upper > lower then
            tax <- tax + (upper - lower) * brackets[i].rate
    tax

let ordinaryTax (brackets: Bracket[]) (taxableIncome: float<usd>) : float<usd> =
    taxOnSlice brackets 0.0<usd> taxableIncome

/// Qualified dividends and net capital gain stack above ordinary income at their own rates, and the result never
/// exceeds the ordinary tax on the whole taxable income (26 USC 1(h)(1)).
let incomeTax (rules: TaxYearRules) (taxableIncome: float<usd>) (preferentialIncome: float<usd>) : float<usd> =
    let taxable = max 0.0<usd> taxableIncome
    let preferential = preferentialIncome |> max 0.0<usd> |> min taxable
    let ordinaryPart = taxable - preferential
    let stacked =
        ordinaryTax rules.ordinaryBrackets ordinaryPart
        + taxOnSlice rules.capitalGainsBrackets ordinaryPart taxable
    min stacked (ordinaryTax rules.ordinaryBrackets taxable)

/// The standard deduction, the additional deduction for each spouse 65 or older by year end, and the senior
/// deduction, each Person's amount reduced by the phase-out rate times income over the threshold.
let deductions (rules: TaxYearRules) (personsAge65ByYearEnd: int) (modifiedAdjustedGrossIncome: float<usd>) : float<usd> =
    let persons = float personsAge65ByYearEnd
    let excess = max 0.0<usd> (modifiedAdjustedGrossIncome - rules.seniorDeductionPhaseOutThreshold)
    let seniorEach = max 0.0<usd> (rules.seniorDeductionPerPerson - excess * rules.seniorDeductionPhaseOutRate)
    rules.standardDeduction + persons * rules.additionalDeduction65 + persons * seniorEach

/// Whether a Person has attained the age by the end of the year. A Person attains an age the day before the
/// birthday (as the rules data states; Treas. Reg. 1.151-1(c)(2) for the 65-or-older deductions), so one born on January 1 attains it on December 31
/// of the year before.
let attainsAgeByYearEnd (birthdate: LocalDate) (age: int) (year: int) : bool =
    birthdate.PlusYears(age).PlusDays(-1).Year <= year

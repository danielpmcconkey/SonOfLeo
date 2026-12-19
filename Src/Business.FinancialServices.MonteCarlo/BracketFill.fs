module Business.FinancialServices.MonteCarlo.BracketFill

open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.TaxYear

// Rates are compared to this tolerance, so 0.12 configured finds the bracket the rules data writes as 12%.
let private rateTolerance = 1e-9

// The fill is solved to within a cent of ordinary taxable income.
let private tolerance = 0.01<usd>

/// The top of the configured ordinary bracket in the year's rules: the ordinary taxable income at which the bracket
/// taxed at the configured rate ends (the next bracket's start). A rate the rules do not tax at reaches the top of the
/// highest bracket below it; None when that bracket is the last, which has no top.
let top (rules: TaxYearRules) (rate: float) : float<usd> option =
    let brackets = rules.ordinaryBrackets
    let mutable found = -1
    for i in 0 .. brackets.Length - 1 do
        if brackets[i].rate <= rate + rateTolerance then
            found <- i
    if found < 0 || found + 1 >= brackets.Length then None else Some brackets[found + 1].start

let private withTaxDeferred (income: TaxYearIncome) (extra: float<usd>) : TaxYearIncome =
    { income with taxDeferredDistributions = income.taxDeferredDistributions + extra }

/// The year's ordinary taxable income: taxable income less qualified dividends and long-term gains, taxable Social
/// Security counted.
let ordinaryTaxableIncome (rules: TaxYearRules) (carried: CarriedTaxState) (income: TaxYearIncome) : float<usd> =
    (TaxForYear.compute rules carried income).ordinaryTaxableIncome

/// The tax-deferred withdrawal that, added to the year's income, brings its ordinary taxable income to the top of the
/// bracket (taxable Social Security responding); zero when the income without it is already at or over the top.
/// warmStart is a guess (zero for none), such as the last iteration's fill.
let fill (rules: TaxYearRules) (carried: CarriedTaxState) (income: TaxYearIncome) (bracketTop: float<usd>) (warmStart: float<usd>) : float<usd> =
    let at (x: float<usd>) = TaxForYear.compute rules carried (withTaxDeferred income x)
    let start = at 0.0<usd>
    if start.ordinaryTaxableIncome >= bracketTop then
        0.0<usd>
    else
        // Ordinary taxable income never falls as the withdrawal rises, and rises at least dollar for dollar once
        // taxable income covers the preferential income; below that it is flat. Step by the gap until the top is
        // bracketed, then by false position (Illinois), which is exact on a straight piece.
        let deficit =
            max 0.0<usd> (start.deductions - start.adjustedGrossIncome)
            + (if start.ordinaryTaxableIncome <= 0.0<usd> then
                   max 0.0<usd> (income.qualifiedDividends + start.netCapitalGain)
               else
                   0.0<usd>)
        let firstGuess = bracketTop - start.ordinaryTaxableIncome + deficit
        let mutable lo = 0.0<usd>
        let mutable fLo = start.ordinaryTaxableIncome - bracketTop
        let mutable hi = -1.0<usd>
        let mutable fHi = 0.0<usd>
        let mutable x = if warmStart > 0.0<usd> then warmStart else firstGuess
        let mutable result = -1.0<usd>
        let mutable side = 0
        let mutable n = 0
        while result < 0.0<usd> && n < 200 do
            let r = at x
            let d = r.ordinaryTaxableIncome - bracketTop
            if abs d < tolerance then
                result <- x
            else
                if d < 0.0<usd> then
                    lo <- x
                    fLo <- d
                    if side = -1 then fHi <- fHi / 2.0
                    side <- -1
                else
                    hi <- x
                    fHi <- d
                    if side = 1 then fLo <- fLo / 2.0
                    side <- 1
                x <-
                    if hi < 0.0<usd> then
                        // Not yet over the top: at least the gap more (the slope is at least one where it is not
                        // flat), and past any flat stretch.
                        let flat = max 0.0<usd> (r.deductions - r.adjustedGrossIncome)
                        x - d + flat
                    else
                        let next = lo - fLo * (hi - lo) / (fHi - fLo)
                        if next > lo && next < hi then next else (lo + hi) / 2.0
                if hi >= 0.0<usd> && hi - lo < tolerance then
                    result <- lo
            n <- n + 1
        if result < 0.0<usd> then max 0.0<usd> lo else max 0.0<usd> result

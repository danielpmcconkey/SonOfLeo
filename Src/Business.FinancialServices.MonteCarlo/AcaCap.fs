module Business.FinancialServices.MonteCarlo.AcaCap

open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.TaxYear
open Business.FinancialServices.MonteCarlo.TaxSettlement
open Business.FinancialServices.MonteCarlo.RetirementMonth

/// The year's tax rules on the Life's path.
let taxRules (settings: Settings) (year: int) : TaxYearRules =
    TaxForYear.rulesFor settings.taxIndex (WorkingLife.rulesYearOf settings.tables year)

/// The premium tax credit's cutoff for the year: the rules data's no-credit ratio to the poverty line, times the
/// poverty line the coverage year uses for the tax household the configuration gives for the year.
let cutoff (r: Retirement) (year: int) : Result<float<usd>, MonteCarloError> =
    let ctx = r.settings.ctx
    let size = taxHouseholdSize year ctx.household
    AcaCredit.povertyLine ctx.rules r.settings.valueOf year size
    |> Result.map (fun poverty -> (RulesData.tables ctx.rules).applicablePercentage.noCreditAboveRatioToPoverty * poverty)

/// Whether either Person is on the marketplace in any month of the year from the Retirement Date.
let anyoneOnMarketplace (r: Retirement) (year: int) : bool =
    let ctx = r.settings.ctx
    let retirementDate = r.settings.retirementDate
    let persons = [ (primary ctx.household).birthdate; (spouse ctx.household).birthdate ]
    [ 1..12 ]
    |> List.exists (fun m ->
        let month = Month.create year m
        persons |> List.exists (Marketplace.isCovered retirementDate month))

/// The year's ACA cap: the credit cutoff less the configured margin, in a year either Person is on the marketplace;
/// none in another year, and none in a year whose wages before the Retirement Date alone exceed the cutoff.
let capFor (r: Retirement) (t: TaxState) : Result<float<usd> option, MonteCarloError> =
    if not (anyoneOnMarketplace r t.year) then
        Ok None
    else
        cutoff r t.year
        |> Result.map (fun cutoff ->
            let wages = t.retirementYearWages |> Option.defaultValue 0.0<usd>
            if wages > cutoff then
                None
            else
                Some(cutoff - (configuration r.settings.ctx.household).policy.acaCapMargin))

/// ACA income on the year's income: adjusted gross income plus the Social Security benefits income tax does not
/// count. A tax-deferred withdrawal raises it dollar for dollar (what it adds to taxable Social Security it takes
/// from the untaxed part).
let acaIncomeOf (rules: TaxYearRules) (carried: CarriedTaxState) (income: TaxYearIncome) : float<usd> =
    let taxed = TaxForYear.compute rules carried income
    AcaCredit.householdIncome taxed.adjustedGrossIncome 0.0<usd> (income.socialSecurityBenefits - taxed.taxableSocialSecurity)

/// The year's ACA income so far.
let acaIncome (settings: Settings) (t: TaxState) : float<usd> =
    acaIncomeOf (taxRules settings t.year) t.carriedTax t.income

/// ACA income counted month by month: every income the year's ACA income counts, each Social Security benefit
/// whole, summed as it arrives. The plan relates it to the exact ACA income of its projected year, so that the room
/// in a month is the cap less what has arrived and what is still planned.
let additiveIncome (i: TaxYearIncome) : float<usd> =
    i.wages
    + i.taxDeferredDistributions
    + i.rothConversions
    + i.rothEarningsWithdrawn
    + i.hsaNonQualifiedWithdrawals
    + i.interest
    + i.qualifiedDividends
    + i.shortTermGains
    + i.longTermGains
    + i.socialSecurityBenefits
    + i.rent
    - i.rentalExpenses
    - i.rentalLoanInterest
    - i.rentalDepreciation

/// The room under the cap before the year's plan is made (at the bucket arrangement): the cap less the year-to-date
/// ACA income; None when no cap applies.
let roomBeforePlan (r: Retirement) (t: TaxState) : Result<float<usd> option, MonteCarloError> =
    capFor r t
    |> Result.map (Option.map (fun cap -> max 0.0<usd> (cap - acaIncome r.settings t)))

/// The year's premium tax credit were its ACA income the amount given, on the benchmark premiums of the year's
/// marketplace months so far (newest first, as the tax state keeps them).
let creditAt (r: Retirement) (t: TaxState) (income: float<usd>) : Result<float<usd>, MonteCarloError> =
    match t.marketplaceBenchmark with
    | [] -> Ok 0.0<usd>
    | benchmark ->
        let ctx = r.settings.ctx
        AcaCredit.forYear
            ctx.rules
            r.settings.valueOf
            r.settings.stateRules
            (taxHouseholdSize t.year ctx.household)
            t.year
            income
            (List.rev benchmark)
        |> Result.map _.credit

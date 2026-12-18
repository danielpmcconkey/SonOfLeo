module Business.FinancialServices.MonteCarlo.Schedules

open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.Loan
open Business.FinancialServices.MonteCarlo.HouseholdConfig

// A month's Floor: price-indexed lines in today's dollars (the Life inflates them), fixed-nominal lines and Loan
// payments in nominal dollars, each split into a rental Property's expenses and the rest.
type FloorMonth =
    { month: Month.Month
      priceIndexedToday: float<usdToday>
      priceIndexedRentalToday: float<usdToday>
      fixedNominal: float<usd>
      fixedNominalRental: float<usd> }

type LoanSchedule = { loan: LoanConfig; payments: LoanPayment list }

let private months (firstMonth: Month.Month) (lastMonth: Month.Month) : Month.Month list =
    [ 0 .. Month.monthsFrom firstMonth lastMonth ] |> List.map (fun i -> firstMonth |> Month.addMonths i)

let floorLineStart (retirementDate: Month.Month) (line: FloorLine) : Month.Month =
    match line.startsAt with
    | StartsInMonth m -> m
    | StartsAtRetirementDate -> retirementDate

let floorLineEnd (retirementDate: Month.Month) (line: FloorLine) : Month.Month option =
    match line.endsAt with
    | NoEnd -> None
    | EndsAtRetirementDate -> Some retirementDate
    | EndsInMonth m -> Some m

// Charged in every month from its start to its end, inclusive, that falls on or after the Retirement Date.
let isFloorLineCharged (retirementDate: Month.Month) (month: Month.Month) (line: FloorLine) : bool =
    month >= retirementDate
    && month >= floorLineStart retirementDate line
    && (floorLineEnd retirementDate line |> Option.forall (fun e -> month <= e))

let loanSchedule (loan: LoanConfig) : LoanSchedule =
    let payments =
        Loan.amortisation loan.balance loan.annualRate loan.monthlyPayment loan.nextPaymentMonth
        |> Option.defaultValue []
    { loan = loan; payments = payments }

let loanPaymentInMonth (month: Month.Month) (schedule: LoanSchedule) : LoanPayment option =
    schedule.payments |> List.tryFind (fun p -> p.month = month)

let floorInMonth
    (lines: FloorLine list)
    (loans: LoanSchedule list)
    (retirementDate: Month.Month)
    (month: Month.Month)
    : FloorMonth =
    let charged = lines |> List.filter (isFloorLineCharged retirementDate month)
    let isRental (line: FloorLine) = line.rentalExpenseOf.IsSome
    let todaySum (keep: FloorLine -> bool) =
        charged |> List.filter (fun l -> keep l && l.indexation = ConsumerPrices) |> List.sumBy _.monthlyToday
    let nominalSum (keep: FloorLine -> bool) =
        charged
        |> List.filter (fun l -> keep l && l.indexation = FixedNominal)
        |> List.sumBy (fun l -> l.monthlyToday * 1.0<usd/usdToday>)
    let loanSum (rental: bool) =
        if month < retirementDate then
            0.0<usd>
        else
            loans
            |> List.filter (fun s -> s.loan.financesRental.IsSome = rental)
            |> List.sumBy (fun s -> s |> loanPaymentInMonth month |> Option.map _.payment |> Option.defaultValue 0.0<usd>)
    { month = month
      priceIndexedToday = todaySum (isRental >> not)
      priceIndexedRentalToday = todaySum isRental
      fixedNominal = nominalSum (isRental >> not) + loanSum false
      fixedNominalRental = nominalSum isRental + loanSum true }

let floorByMonth
    (lines: FloorLine list)
    (loans: LoanSchedule list)
    (retirementDate: Month.Month)
    (firstMonth: Month.Month)
    (lastMonth: Month.Month)
    : FloorMonth list =
    months firstMonth lastMonth |> List.map (floorInMonth lines loans retirementDate)

// Each step is fixed nominal from its start month until the next step; nothing before the first.
let rentInMonth (rent: RentStep list) (month: Month.Month) : float<usd> =
    rent
    |> List.filter (fun s -> s.from <= month)
    |> List.sortBy _.from
    |> List.tryLast
    |> Option.map _.monthly
    |> Option.defaultValue 0.0<usd>

// Received from the Retirement Date; before it, rent is working life's.
let rentByMonth
    (rent: RentStep list)
    (retirementDate: Month.Month)
    (firstMonth: Month.Month)
    (lastMonth: Month.Month)
    : float<usd> list =
    months firstMonth lastMonth
    |> List.map (fun m -> if m < retirementDate then 0.0<usd> else rentInMonth rent m)

let lumpSumsInMonth (lumpSums: LumpSum list) (month: Month.Month) : LumpSum list =
    lumpSums |> List.filter (fun l -> l.month = month)

// What the Portfolio pays in a month, in today's dollars: before the Retirement Date only Portfolio-funded Lump Sums;
// from it every Lump Sum, since there are no earnings.
let portfolioLumpSumsToday (lumpSums: LumpSum list) (retirementDate: Month.Month) (month: Month.Month) : float<usdToday> =
    lumpSumsInMonth lumpSums month
    |> List.filter (fun l -> month >= retirementDate || l.funding = Portfolio)
    |> List.sumBy _.amountToday

let private compoundedRaise (raise: float) (years: int) : float =
    let mutable factor = 1.0
    for _ in 1..years do
        factor <- factor * (1.0 + raise)
    factor

// The raise applies each January after the effective date.
let baseSalaryForYear (salary: BaseSalary) (year: int) : float<usd> =
    salary.annual * compoundedRaise salary.annualRaise (max 0 (year - salary.effective.Year))

let baseSalaryForMonth (salary: BaseSalary) (month: Month.Month) : float<usd> =
    baseSalaryForYear salary (Month.year month) / 12.0

let bonusForYear (salary: BaseSalary) (bonus: Bonus) (year: int) : float<usd> =
    baseSalaryForYear salary (year - 1) * bonus.percentOfPriorYearBase

let annualGrantDates (grant: AnnualGrant) (firstMonth: Month.Month) (lastMonth: Month.Month) : LocalDate list =
    [ Month.year firstMonth .. Month.year lastMonth ]
    |> List.map (fun y -> LocalDate(y, grant.monthOfYear, grant.dayOfMonth))
    |> List.filter (fun d ->
        let m = Month.ofDate d
        m >= firstMonth && m <= lastMonth)

let annualGrantVestingDate (grant: AnnualGrant) (grantDate: LocalDate) : LocalDate = grantDate.PlusYears grant.vestYears

let spouseIncomeIsPaid (income: SpouseIncome) (month: Month.Month) : bool = month <= income.endMonth

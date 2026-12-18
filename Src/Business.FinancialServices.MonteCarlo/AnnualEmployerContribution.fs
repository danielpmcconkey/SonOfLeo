module Business.FinancialServices.MonteCarlo.AnnualEmployerContribution

open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.HouseholdConfig

let private completedYears (from: LocalDate) (on: LocalDate) : int =
    let years = on.Year - from.Year
    if on < from.PlusYears years then years - 1 else years

/// The Person's age plus years of service on January 1 of the year, each in whole years completed.
let agePlusServiceOnJanuaryFirst (birthdate: LocalDate) (serviceStart: LocalDate) (year: int) : int =
    let january = LocalDate(year, 1, 1)
    max 0 (completedYears birthdate january) + max 0 (completedYears serviceStart january)

/// The percentage of the band with the highest threshold the points reach; zero below every band.
let percentFor (bands: AgePlusServiceBand list) (agePlusService: int) : float =
    bands
    |> List.filter (fun b -> b.agePlusServiceAtLeast <= float agePlusService)
    |> List.sortBy _.agePlusServiceAtLeast
    |> List.tryLast
    |> Option.map _.percent
    |> Option.defaultValue 0.0

/// The contribution earned by working in December of the year: the band's percentage of the year's base salary up
/// to the pay cap.
let forYear
    (contribution: AnnualEmployerContribution)
    (birthdate: LocalDate)
    (serviceStart: LocalDate)
    (yearBaseSalary: float<usd>)
    (year: int)
    : float<usd> =
    percentFor contribution.bands (agePlusServiceOnJanuaryFirst birthdate serviceStart year)
    * min yearBaseSalary contribution.payCap

/// The month of the next year in which the year's contribution is paid.
let paidMonth (contribution: AnnualEmployerContribution) (year: int) : Month.Month =
    Month.create (year + 1) contribution.paidMonth

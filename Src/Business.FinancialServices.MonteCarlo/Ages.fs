module Business.FinancialServices.MonteCarlo.Ages

open NodaTime
open Business.FinancialServices.MonteCarlo

let dateAtAge (birthdate: LocalDate) (years: int) (months: int) : LocalDate = birthdate.PlusMonths(12 * years + months)

let firstMonthOnOrAfter (date: LocalDate) : Month.Month =
    let month = Month.ofDate date
    if date.Day = 1 then month else month |> Month.addMonths 1

// The last month whose first day is before the date.
let lastMonthBefore (date: LocalDate) : Month.Month = date |> firstMonthOnOrAfter |> Month.addMonths -1

// A Person's age in a month is their age on its first day.
let ageInMonths (birthdate: LocalDate) (month: Month.Month) : int =
    let completed = 12 * (Month.year month - birthdate.Year) + (Month.monthOfYear month - birthdate.Month)
    if birthdate.Day > 1 then completed - 1 else completed

let firstMonthAtAge (birthdate: LocalDate) (years: int) (months: int) : Month.Month =
    dateAtAge birthdate years months |> firstMonthOnOrAfter

let hasReached (birthdate: LocalDate) (years: int) (months: int) (month: Month.Month) : bool =
    month >= firstMonthAtAge birthdate years months

/// The calendar year in which a Person attains an age. A Person attains an age the day before the birthday (as the
/// rules data states; Treas. Reg. 1.151-1(c)(2) for the 65-or-older deductions), so one born on January 1 attains it
/// on December 31 of the year before.
let yearTurning (birthdate: LocalDate) (years: int) : int = birthdate.PlusYears(years).PlusDays(-1).Year

/// Whether a Person has attained the age by the end of the year (see yearTurning).
let attainsAgeByYearEnd (birthdate: LocalDate) (age: int) (year: int) : bool = yearTurning birthdate age <= year

// A Life's last month is the last that begins before the Horizon birthday.
let horizonLastMonth (primaryBirthdate: LocalDate) (horizonAge: int) : Month.Month =
    dateAtAge primaryBirthdate horizonAge 0 |> lastMonthBefore

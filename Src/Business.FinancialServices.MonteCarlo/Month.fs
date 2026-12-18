module Business.FinancialServices.MonteCarlo.Month

open NodaTime

// Absolute month count: year × 12 + month − 1.
[<Struct>]
type Month = Month of int

let create (year: int) (monthOfYear: int) : Month = Month(year * 12 + monthOfYear - 1)

let ofDate (date: LocalDate) : Month = create date.Year date.Month

let index (Month m) = m

let year (Month m) = m / 12

let monthOfYear (Month m) = m % 12 + 1

let january (year: int) : Month = create year 1

let addMonths (n: int) (Month m) : Month = Month(m + n)

let monthsFrom (Month from) (Month until) : int = until - from

let toString (m: Month) = $"%04d{year m}-%02d{monthOfYear m}"

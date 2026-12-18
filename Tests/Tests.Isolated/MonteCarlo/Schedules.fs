module Tests.Isolated.MonteCarlo.Schedules

open System
open Xunit
open App.Utility.IAppError
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.Schedules
open Business.FinancialServices.MonteCarlo.RunTables
open Tests.Helpers.Railroad
open Tests.Isolated.MonteCarlo.HouseholdConfiguration

// Floor Lines, Loans and rent by month (REQ-MC-3.13, 3.15, 3.16, 3.18), on the exemplar
// configuration with its Floor, Loans or rent replaced by invented ones. The Floor a Life charges is
// read through RunTables.floorFor, the Floor of a Life with a given Retirement Date; rent through
// Schedules.rentByMonth. Expected charges are the configured amounts placed in the months the spec
// gives, by hand; amortisation is worked by hand in the comments.

let private m (year: int) (month: int) = Month.create year month

let private monthsFrom (first: Month.Month) (last: Month.Month) : Month.Month list =
    [ 0 .. Month.monthsFrom first last ] |> List.map (fun i -> first |> Month.addMonths i)

// The exemplar with no Loans: the home mortgage's ledger liability is then excluded so it stays classified.
let private noLoans =
    [ put "loans" "[]"; put "ledger.excludedLiabilities" "[ \"X-2900\", \"X-2100\" ]" ]

let private tablesFor (edits: (System.Text.Json.Nodes.JsonNode -> unit) list) : Result<RunTables, IAppError> =
    edited edits |> read |> Result.map RunTables.build

let private floorLine (fields: string) = $"{{ \"name\": \"Invented line\", \"monthlyToday\": 1000, {fields} }}"

// A Floor of one invented consumer-price line of 1,000 today's dollars a month with the given start and end.
let private oneLine (start: string) (finish: string) =
    noLoans @ [ put "floor" $"""[ {floorLine $"\"indexation\": \"ConsumerPrices\", \"start\": \"{start}\", \"end\": \"{finish}\""} ]""" ]

// The consumer-price Floor charged in each month, for a Life retiring in the Retirement Date's month.
let private chargedToday (t: RunTables) (retirementDate: Month.Month) (months: Month.Month list) =
    months |> List.map (fun month -> month, (floorFor t retirementDate month).priceIndexedToday)

let private chargedNominal (t: RunTables) (retirementDate: Month.Month) (months: Month.Month list) =
    months |> List.map (fun month -> month, Math.Round(float (floorFor t retirementDate month).fixedNominal, 8))

let private expectedToday (charged: Month.Month -> bool) (months: Month.Month list) =
    months |> List.map (fun month -> month, (if charged month then 1000.0<usdToday> else 0.0<usdToday>))

// =============================================================================
// REQ-MC-3.13 — when a Floor Line is charged, and how much
// =============================================================================

[<Fact(Skip = "carried to slice 8: the Life's inflation is first applied to the Floor there")>]
let ``REQ-MC-3.3 REQ-MC-3.13 a consumer-price-indexed Floor Line's charge in a month is its today's-dollar amount grown by the Life's inflation from the as-of date to that month, not from the Retirement Date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-3.13 a fixed-nominal Floor Line is charged exactly its configured amount in every month it is charged`` () =
    let edits = noLoans @ [ put "floor" $"""[ {floorLine "\"indexation\": \"FixedNominal\", \"start\": \"RetirementDate\", \"end\": \"None\""} ]""" ]
    let retirement = m 2030 1
    result {
        let! t = tablesFor edits
        // Avery is 95 on 2070-06-14; the Life's last month is 2070-06.
        let months = monthsFrom retirement (m 2070 6)
        Assert.Equal<(Month.Month * float) list>(months |> List.map (fun month -> month, 1000.0), chargedNominal t retirement months)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.13 a Floor Line starting before the Retirement Date is first charged in the Retirement Date's month, and in no month before it`` () =
    let retirement = m 2028 1
    result {
        let! t = tablesFor (oneLine "2027-03" "None")
        let months = monthsFrom (m 2026 12) (m 2028 6)
        Assert.Equal<(Month.Month * float<usdToday>) list>(expectedToday (fun month -> month >= m 2028 1) months, chargedToday t retirement months)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.13 a Floor Line starting on a date after the Retirement Date is first charged in its start month, and in no month before it`` () =
    let retirement = m 2029 1
    result {
        let! t = tablesFor (oneLine "2031-01" "None")
        let months = monthsFrom (m 2026 12) (m 2031 6)
        Assert.Equal<(Month.Month * float<usdToday>) list>(expectedToday (fun month -> month >= m 2031 1) months, chargedToday t retirement months)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.13 a Floor Line whose start is the Retirement Date is first charged in the Retirement Date's month, and in no month before it`` () =
    let retirement = m 2029 7
    result {
        let! t = tablesFor (oneLine "RetirementDate" "None")
        let months = monthsFrom (m 2026 12) (m 2029 12)
        Assert.Equal<(Month.Month * float<usdToday>) list>(expectedToday (fun month -> month >= m 2029 7) months, chargedToday t retirement months)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.13 a Floor Line ending on a date is charged in its end month and not in the month after`` () =
    let retirement = m 2030 1
    result {
        let! t = tablesFor (oneLine "RetirementDate" "2033-12")
        let months = monthsFrom (m 2033 6) (m 2034 6)
        Assert.Equal<(Month.Month * float<usdToday>) list>(expectedToday (fun month -> month <= m 2033 12) months, chargedToday t retirement months)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.13 a Floor Line whose end is the Retirement Date is charged in the Retirement Date's month and in no later month`` () =
    let retirement = m 2030 5
    result {
        let! t = tablesFor (oneLine "2027-01" "RetirementDate")
        let months = monthsFrom (m 2030 1) (m 2030 12)
        Assert.Equal<(Month.Month * float<usdToday>) list>(expectedToday (fun month -> month = m 2030 5) months, chargedToday t retirement months)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.13 a Floor Line with no end is charged in every month from its start to the Life's last month`` () =
    let retirement = m 2030 1
    result {
        let! t = tablesFor (oneLine "RetirementDate" "None")
        // Avery Example, born 1975-06-14, horizon 95: the last month beginning before 2070-06-14 is 2070-06.
        let months = monthsFrom retirement (m 2070 6)
        Assert.Equal(m 2070 6, t.lastMonth)
        Assert.Equal<(Month.Month * float<usdToday>) list>(expectedToday (fun _ -> true) months, chargedToday t retirement months)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.13 a Floor Line that ends before the Retirement Date is never charged`` () =
    let retirement = m 2030 1
    result {
        let! t = tablesFor (oneLine "2027-01" "2029-12")
        let months = monthsFrom t.firstMonth t.lastMonth
        Assert.Equal<(Month.Month * float<usdToday>) list>(expectedToday (fun _ -> false) months, chargedToday t retirement months)
        return ()
    }
    |> railroadWrapper

// =============================================================================
// REQ-MC-3.15 — a rental Property's Floor Lines
// =============================================================================

[<Fact>]
let ``REQ-MC-3.15 a Floor Line tagged as a rental Property's expense is that Property's expense, an untagged line is no Property's expense, and both are charged as Floor Lines`` () =
    let floor =
        """[ { "name": "Rental repairs", "monthlyToday": 300, "indexation": "ConsumerPrices", "start": "RetirementDate", "end": "None", "rentalExpenseOf": "Example Rental Duplex" },
             { "name": "Household", "monthlyToday": 700, "indexation": "ConsumerPrices", "start": "RetirementDate", "end": "None" } ]"""
    let retirement = m 2030 1
    result {
        let! h = edited (noLoans @ [ put "floor" floor ]) |> read
        let charged = floorFor (RunTables.build h) retirement (m 2030 1)
        Assert.Equal<(string * string option) list>(
            [ "Rental repairs", Some "Example Rental Duplex"; "Household", None ],
            (cfg h).floor |> List.map (fun l -> l.name, l.rentalExpenseOf))
        Assert.Equal((700.0<usdToday>, 300.0<usdToday>), (charged.priceIndexedToday, charged.priceIndexedRentalToday))
        return ()
    }
    |> railroadWrapper

[<Theory>]
[<InlineData("floor", "Example House")>]
[<InlineData("floor", "Example Lake Cabin")>]
[<InlineData("loan", "Example House")>]
[<InlineData("loan", "Example Lake Cabin")>]
let ``REQ-MC-3.15 REQ-MC-3.16 for each of a Floor Line's rental tag and a Loan's financed Property, naming a Property that is not in the Start State or is not a rental fails the Run before any Life is simulated with an error naming that Property`` (where: string, property: string) =
    // Example House is the Start State's primary residence; Example Lake Cabin is in no Start State.
    let path, item =
        match where with
        | "floor" -> "floor[6].rentalExpenseOf", "floor[Rental property tax and insurance].rentalExpenseOf"
        | _ -> "loans[1].financesRental", "loans[Rental mortgage].financesRental"
    let problems = edited [ put path $"\"{property}\"" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdRentalPropertyInvalid(item, property) ], problems)

// =============================================================================
// REQ-MC-3.16 — Loans
// =============================================================================

let private loanJson (balance: float) (rate: float) (payment: float) (next: string) =
    let text (x: float) = x.ToString("R", Globalization.CultureInfo.InvariantCulture)
    $"[ {{ \"name\": \"Invented loan\", \"balance\": {text balance}, \"annualRate\": {text rate}, \"monthlyPayment\": {text payment}, \"nextPaymentMonth\": \"{next}\" }} ]"

// The exemplar with no Floor Lines and the one invented Loan.
let private oneLoan balance rate payment next =
    noLoans @ [ put "floor" "[]"; put "loans" (loanJson balance rate payment next) ]

let private rounded (x: float<usd>) = Math.Round(float x, 8)

[<Fact>]
let ``REQ-MC-3.16 each month's Loan interest is the outstanding balance times one twelfth of the annual rate, and the balance falls by the payment less that interest`` () =
    // 10,000 at 6% (0.5% a month), 500 a month:
    //   2027-01 interest 50.00,      principal 450.00,       balance 9,550.00
    //   2027-02 interest 47.75,      principal 452.25,       balance 9,097.75
    //   2027-03 interest 45.48875,   principal 454.51125,    balance 8,643.23875
    result {
        let! h = edited (oneLoan 10000.0 0.06 500.0 "2027-01") |> read
        let schedule = (cfg h).loans |> List.head |> loanSchedule
        Assert.Equal<(Month.Month * float * float * float) list>(
            [ m 2027 1, 50.0, 450.0, 9550.0
              m 2027 2, 47.75, 452.25, 9097.75
              m 2027 3, 45.48875, 454.51125, 8643.23875 ],
            schedule.payments |> List.take 3 |> List.map (fun p -> p.month, rounded p.interest, rounded p.principal, rounded p.balanceAfter))
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.16 a Loan's first payment is in its configured next payment month`` () =
    result {
        let! t = tablesFor (oneLoan 10000.0 0.06 500.0 "2027-03")
        let i month = RunTables.monthIndex t month
        Assert.Equal<float<usd> list>([ 0.0<usd>; 0.0<usd>; 500.0<usd> ], [ t.loanPayment[i (m 2027 1)]; t.loanPayment[i (m 2027 2)]; t.loanPayment[i (m 2027 3)] ])
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.16 a Loan's payment is charged as a fixed-nominal Floor Line, not grown by inflation`` () =
    // 210,000 at 3.25%, 1,450 a month, from 2027-01: 185 payments, the last in 2042-05, so still paying in 2040.
    let retirement = m 2030 1
    result {
        let! t = tablesFor (oneLoan 210000.0 0.0325 1450.0 "2027-01")
        let charged month =
            let f = floorFor t retirement month
            f.fixedNominal, f.priceIndexedToday
        Assert.Equal<(float<usd> * float<usdToday>) list>(
            [ 1450.0<usd>, 0.0<usdToday>; 1450.0<usd>, 0.0<usdToday> ],
            [ charged (m 2030 1); charged (m 2040 1) ])
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.16 a Loan is charged in the month of the payment that brings its balance to zero and in no later month`` () =
    // 1,000 at 0%, 300 a month from 2029-01: 300, 300, 300, then the last 100 in 2029-04.
    let retirement = m 2028 1
    result {
        let! t = tablesFor (oneLoan 1000.0 0.0 300.0 "2029-01")
        let months = monthsFrom (m 2029 1) (m 2029 6)
        Assert.Equal<(Month.Month * float) list>(
            List.zip months [ 300.0; 300.0; 300.0; 100.0; 0.0; 0.0 ],
            chargedNominal t retirement months)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.16 a Loan's final payment is the lesser of its monthly payment and its balance plus that month's interest`` () =
    // 1,000 at 12% (1% a month), 300 a month from 2029-01:
    //   2029-01 interest 10.00    balance 710.00
    //   2029-02 interest 7.10     balance 417.10
    //   2029-03 interest 4.171    balance 121.271
    //   2029-04 interest 1.21271  balance plus interest 122.48371 < 300: the final payment is 122.48371.
    let retirement = m 2028 1
    result {
        let! t = tablesFor (oneLoan 1000.0 0.12 300.0 "2029-01")
        let months = monthsFrom (m 2029 1) (m 2029 5)
        Assert.Equal<(Month.Month * float) list>(
            List.zip months [ 300.0; 300.0; 300.0; 122.48371; 0.0 ],
            chargedNominal t retirement months)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.16 a Loan's balance at the Retirement Date is the schedule's balance after every payment before it`` () =
    // 10,000 at 6%, 500 a month from 2027-01, retiring 2027-04: three payments before it leave 8,643.23875
    // (worked above), so 2027-04's interest is 8,643.23875 × 0.005 = 43.21619375.
    let retirement = m 2027 4
    result {
        let! h = edited (oneLoan 10000.0 0.06 500.0 "2027-01") |> read
        let t = RunTables.build h
        let schedule = (cfg h).loans |> List.head |> loanSchedule
        let beforeRetirement = schedule.payments |> List.filter (fun p -> p.month < retirement)
        Assert.Equal(
            (3, 8643.23875, 43.21619375),
            (beforeRetirement.Length, beforeRetirement |> List.last |> _.balanceAfter |> rounded, rounded t.loanInterest[RunTables.monthIndex t retirement]))
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.16 a Loan whose next payment month precedes the Retirement Date is first charged in the Retirement Date's month`` () =
    let retirement = m 2028 1
    result {
        let! t = tablesFor (oneLoan 210000.0 0.0325 1450.0 "2027-01")
        let months = monthsFrom (m 2027 1) (m 2028 2)
        Assert.Equal<(Month.Month * float) list>(
            months |> List.map (fun month -> month, (if month >= retirement then 1450.0 else 0.0)),
            chargedNominal t retirement months)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.16 a Loan paid off before the Retirement Date is never charged`` () =
    // 1,000 at 0%, 500 a month from 2027-01: paid off by 2027-02's payment.
    let retirement = m 2028 1
    result {
        let! h = edited (oneLoan 1000.0 0.0 500.0 "2027-01") |> read
        let t = RunTables.build h
        let months = monthsFrom t.firstMonth t.lastMonth
        Assert.Equal<Month.Month list>([ m 2027 1; m 2027 2 ], ((cfg h).loans |> List.head |> loanSchedule).payments |> List.map _.month)
        Assert.Equal<(Month.Month * float) list>(months |> List.map (fun month -> month, 0.0), chargedNominal t retirement months)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.16 a Loan naming a rental Property is carried as financing that Property, and one naming none finances no Property`` () =
    // The exemplar's Loans: the home mortgage (1,450, no Property) and the rental mortgage (900, the duplex).
    let retirement = m 2030 1
    result {
        let! h = edited [ put "floor" "[]" ] |> read
        let charged = floorFor (RunTables.build h) retirement retirement
        Assert.Equal<(string * string option) list>(
            [ "Home mortgage", None; "Rental mortgage", Some "Example Rental Duplex" ],
            (cfg h).loans |> List.map (fun l -> l.name, l.financesRental))
        Assert.Equal((1450.0<usd>, 900.0<usd>), (charged.fixedNominal, charged.fixedNominalRental))
        return ()
    }
    |> railroadWrapper

// =============================================================================
// REQ-MC-3.18 — rent
// =============================================================================

let private rentFor (steps: string) (retirement: Month.Month) (months: Month.Month list) : Result<(Month.Month * float<usd>) list, IAppError> =
    edited [ put "rental.rent" steps ]
    |> read
    |> Result.map (fun h ->
        let rent = (cfg h).rental.Value.rent
        let first = firstMonth h
        let all = rentByMonth rent retirement first (lastMonth h)
        months |> List.map (fun month -> month, all[Month.monthsFrom first month]))

let private exemplarRent = """[ { "from": "2026-01", "monthly": 2100 }, { "from": "2029-01", "monthly": 2250 } ]"""

[<Fact>]
let ``REQ-MC-3.18 no rent is received in any month before the Retirement Date`` () =
    let retirement = m 2030 1
    let months = monthsFrom (m 2026 12) (m 2030 1)
    result {
        let! rent = rentFor exemplarRent retirement months
        Assert.Equal<(Month.Month * float<usd>) list>(
            months |> List.map (fun month -> month, (if month = retirement then 2250.0<usd> else 0.0<usd>)),
            rent)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.18 no rental cost, neither a rental-tagged Floor Line nor the rental's Loan payment, is charged in any month before the Retirement Date`` () =
    // The exemplar's rental Floor Lines (300 consumer-price, 180 fixed nominal) and the rental mortgage (900 from 2027-01).
    let retirement = m 2030 1
    result {
        let! t = tablesFor []
        let months = monthsFrom t.firstMonth (m 2029 12)
        let rentalCharged =
            months |> List.map (fun month -> let f = floorFor t retirement month in month, f.priceIndexedRentalToday, f.fixedNominalRental)
        // The rental mortgage is paying in those months: its payment is working life's.
        Assert.Equal(900.0<usd>, t.loanPaymentRental[RunTables.monthIndex t (m 2027 1)])
        Assert.Equal<(Month.Month * float<usdToday> * float<usd>) list>(
            months |> List.map (fun month -> month, 0.0<usdToday>, 0.0<usd>),
            rentalCharged)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.18 the rent received in a month from the Retirement Date is the amount of the latest schedule entry whose start month is on or before that month`` () =
    // Entries given out of order: 2029-01 2,250; 2026-01 2,100; 2033-07 2,400.
    let steps = """[ { "from": "2029-01", "monthly": 2250 }, { "from": "2026-01", "monthly": 2100 }, { "from": "2033-07", "monthly": 2400 } ]"""
    let months = [ m 2027 6; m 2028 12; m 2029 1; m 2033 6; m 2033 7; m 2050 1 ]
    result {
        let! rent = rentFor steps (m 2027 6) months
        Assert.Equal<(Month.Month * float<usd>) list>(
            List.zip months [ 2100.0<usd>; 2100.0<usd>; 2250.0<usd>; 2250.0<usd>; 2400.0<usd>; 2400.0<usd> ],
            rent)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.18 when two schedule entries start before the Retirement Date, the later one's amount is received from the Retirement Date`` () =
    // 2026-01 2,100 and 2029-01 2,250, both before a 2030-01 Retirement Date.
    result {
        let! rent = rentFor exemplarRent (m 2030 1) [ m 2030 1 ]
        Assert.Equal<(Month.Month * float<usd>) list>([ m 2030 1, 2250.0<usd> ], rent)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.18 a schedule entry starting after the Retirement Date is first received in its start month, the earlier entry's amount being received in the month before`` () =
    result {
        let! rent = rentFor exemplarRent (m 2027 6) [ m 2028 12; m 2029 1 ]
        Assert.Equal<(Month.Month * float<usd>) list>([ m 2028 12, 2100.0<usd>; m 2029 1, 2250.0<usd> ], rent)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.18 rent is fixed nominal: an entry's amount is received unchanged however much inflation the Life has`` () =
    // The 2029-01 entry's 2,250 nominal dollars in every month from 2029-01 to the Horizon, in the schedule and in the
    // month tables a Life reads, which carry it in nominal dollars, not today's dollars the Life would inflate.
    let retirement = m 2027 6
    result {
        let! h = edited [ put "rental.rent" exemplarRent ] |> read
        let t = RunTables.build h
        let months = monthsFrom (m 2029 1) (lastMonth h)
        let! scheduled = rentFor exemplarRent retirement months
        let fromTables: (Month.Month * float<usd>) list = months |> List.map (fun month -> month, RunTables.rentFor t retirement month)
        Assert.Equal<(Month.Month * float<usd>) list list>(
            [ months |> List.map (fun month -> month, 2250.0<usd>); months |> List.map (fun month -> month, 2250.0<usd>) ],
            [ scheduled; fromTables ])
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.18 the rent a Life reads for a month is nothing before its Retirement Date and the schedule's amount from it`` () =
    // The exemplar's rent: 2,100 from 2026-01, 2,250 from 2029-01. A Life retiring 2028-06 reads nothing to 2028-05,
    // 2,100 from 2028-06 and 2,250 from 2029-01.
    let retirement = m 2028 6
    result {
        let! t = tablesFor []
        let months = monthsFrom t.firstMonth (m 2029 2)
        let expected month = if month < retirement then 0.0<usd> elif month < m 2029 1 then 2100.0<usd> else 2250.0<usd>
        Assert.Equal<(Month.Month * float<usd>) list>(
            months |> List.map (fun month -> month, expected month),
            months |> List.map (fun month -> month, RunTables.rentFor t retirement month))
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.18 no rent is received in a month after the Retirement Date that precedes the schedule's first start month`` () =
    let steps = """[ { "from": "2030-01", "monthly": 2400 } ]"""
    let months = monthsFrom (m 2028 1) (m 2030 1)
    result {
        let! rent = rentFor steps (m 2028 1) months
        Assert.Equal<(Month.Month * float<usd>) list>(
            months |> List.map (fun month -> month, (if month = m 2030 1 then 2400.0<usd> else 0.0<usd>)),
            rent)
        return ()
    }
    |> railroadWrapper

// =============================================================================
// REQ-MC-6.5 — the year a Person attains an age
// =============================================================================

[<Fact>]
let ``REQ-MC-6.5 a Person born on January 1 attains an age in the year before that birthday, as the rules data's day before the birthday gives it, so the rule of 55 reaches a Retirement Date in that earlier year`` () =
    // Invented birthdates. Born 1 January 1971: attains 55 on 31 December 2025. Born 2 January 1971: on 1 January 2026.
    let januaryFirst = NodaTime.LocalDate(1971, 1, 1)
    let januarySecond = NodaTime.LocalDate(1971, 1, 2)
    Assert.Equal(2025, Ages.yearTurning januaryFirst 55)
    Assert.Equal(2026, Ages.yearTurning januarySecond 55)
    // The primary Person's last employer plan, permitting partial withdrawals, owned by that Person; the Retirement
    // Date December 2025, judged in that month (before either owner is 59½).
    let plan owner =
        { Availability.AccountFacts.kind = EmployerPlan
          Availability.AccountFacts.ownerBirthdate = owner
          Availability.AccountFacts.isPrimarysLastEmployerPlan = true
          Availability.AccountFacts.permitsPartialWithdrawalsAfterSeparation = true }
    let classifyFor owner = Availability.classify 55 owner (m 2025 12) (m 2025 12) (plan owner)
    Assert.Equal(Availability.Available, classifyFor januaryFirst)
    Assert.Equal(Availability.Locked, classifyFor januarySecond)

module Business.FinancialServices.MonteCarlo.Grants

open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.HouseholdConfig

// One grant a Life can hold: an outstanding grant at the as-of date (grantMonth None), or one of the annual grants.
type GrantSlot =
    { grantMonth: Month.Month option
      grantValue: float<usd>
      vestMonth: Month.Month }

/// The outstanding grants, then each annual grant dated after the as-of date up to the last month, in date order.
let schedule (asOf: LocalDate) (lastMonth: Month.Month) (grants: Grants option) : GrantSlot[] =
    match grants with
    | None -> [||]
    | Some g ->
        let outstanding =
            g.outstanding
            |> List.map (fun o ->
                { grantMonth = None
                  grantValue = o.valueOnAsOf
                  vestMonth = Month.ofDate o.vestingDate })
        let annual =
            match g.annual with
            | None -> []
            | Some a ->
                Schedules.annualGrantDates a (Month.ofDate asOf) lastMonth
                |> List.filter (fun d -> d > asOf)
                |> List.map (fun d ->
                    { grantMonth = Some(Month.ofDate d)
                      grantValue = a.valueNominal
                      vestMonth = Schedules.annualGrantVestingDate a d |> Month.ofDate })
        outstanding @ annual |> Array.ofList

/// The Future's stock total-return index at the start of a month: 1 at the start of its first month.
let indexAtStart (tables: FutureTables) (month: Month.Month) : float =
    let i = Month.monthsFrom tables.firstMonth month
    if i <= 0 then 1.0 else tables.stockIndex[i - 1]

/// A grant's value grown by the stock index from its reference month's start to a month's start.
let valueAt (valueAtReference: float<usd>) (referenceIndex: float) (indexNow: float) : float<usd> =
    valueAtReference * (indexNow / referenceIndex)

type Vesting =
    | Vested of float<usd>
    | Forfeited

/// A grant vests at its grown value only when the primary Person works in its vesting month.
let vest (works: bool) (valueAtReference: float<usd>) (referenceIndex: float) (indexAtVest: float) : Vesting =
    if works then Vested(valueAt valueAtReference referenceIndex indexAtVest) else Forfeited

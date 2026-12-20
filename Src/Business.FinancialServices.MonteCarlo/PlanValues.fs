module Business.FinancialServices.MonteCarlo.PlanValues

open Business.FinancialServices.MonteCarlo.Units

/// What the year's plan sets for one month. capRoom is the room left under the month's cap (the ACA cap, or the
/// bracket fill from 65, whichever is lower) for an unplanned tax-deferred withdrawal; None when no cap applies.
/// withholdingShare is the share of a planned withdrawal's excess, and of December's RMD top-up, withheld into household
/// cash for the year's tax before the rest is reinvested.
type PlanValues =
    { plannedWithdrawal: float<usd>
      capRoom: float<usd> option
      taxInstalment: float<usd>
      creditShare: float<usd>
      withholdingShare: float }

let nothingPlanned: PlanValues =
    { plannedWithdrawal = 0.0<usd>
      capRoom = None
      taxInstalment = 0.0<usd>
      creditShare = 0.0<usd>
      withholdingShare = 0.0 }

/// The room under a cap: the cap less the year-to-date actual income and the income still planned for the year's
/// remaining months, never below zero.
let roomUnderCap (cap: float<usd>) (yearToDateIncome: float<usd>) (incomeStillPlanned: float<usd>) : float<usd> =
    max 0.0<usd> (cap - yearToDateIncome - incomeStillPlanned)

/// The lower of two caps' rooms, either of which may be absent.
let tighterRoom (first: float<usd> option) (second: float<usd> option) : float<usd> option =
    match first, second with
    | Some a, Some b -> Some(min a b)
    | Some a, None -> Some a
    | None, other -> other

/// The planned tax-deferred withdrawal taken in equal parts over the months whose band draws tax-deferred first.
let monthlyPart (yearPlanned: float<usd>) (monthsDrawingTaxDeferredFirst: int) : float<usd> =
    if monthsDrawingTaxDeferredFirst <= 0 then 0.0<usd> else yearPlanned / float monthsDrawingTaxDeferredFirst

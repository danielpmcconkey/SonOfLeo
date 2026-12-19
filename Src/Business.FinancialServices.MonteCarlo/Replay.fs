module Business.FinancialServices.MonteCarlo.Replay

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MarketHistory
open Business.FinancialServices.MonteCarlo.SharedContracts

/// The window's last month: the configured window from the candidate, or the Horizon's last month if that comes first.
let windowEnd (minimumWindowYears: int) (horizonLastMonth: Month.Month) (candidate: Month.Month) : Month.Month =
    let configured = candidate |> Month.addMonths (12 * minimumWindowYears - 1)
    if configured < horizonLastMonth then configured else horizonLastMonth

/// A start month qualifies for a candidate when history from it holds at least the candidate's window: the configured
/// window, cut short at the Horizon if that comes first. So it is judged per candidate.
let qualifies
    (history: MarketHistory)
    (minimumWindowYears: int)
    (horizonLastMonth: Month.Month)
    (candidate: Month.Month)
    (startMonth: Month.Month)
    : bool =
    let monthsHeld = Month.monthsFrom startMonth (MarketHistory.lastMonth history) + 1
    let windowMonths = Month.monthsFrom candidate (windowEnd minimumWindowYears horizonLastMonth candidate) + 1
    startMonth >= history.firstMonth && monthsHeld >= windowMonths

/// Not bankrupt within the window, and the Funded Ratio at the window's end at least K. A Life that does not report
/// its Funded Ratio at the window's end fails.
let passes (fundedRatioMinimum: float) (windowEnd: Month.Month) (outcome: RetirementOutcome) : bool =
    let bankruptWithin = outcome.bankruptcy |> Option.exists (fun (b: Bankruptcy) -> b.month <= windowEnd)
    let fundedAtEnd =
        outcome.replayWindow
        |> Option.exists (fun (w: ReplayWindowEnd) -> w.fundedRatioAtEndOfLivedWindow >= fundedRatioMinimum)
    not bankruptWithin && fundedAtEnd

type ReplayRecord =
    { startMonth: Month.Month
      windowEnd: Month.Month
      passed: bool
      outcome: RetirementOutcome }

// Built whole before any scan and only read after: whether every qualifying replay passes, by
// [variant][candidate][search][grid amount].
type ReplayTable = private { allPass: bool[][][][] }

let createTable (allPass: bool[][][][]) : ReplayTable = { allPass = allPass }

let allPass (variant: int) (candidate: int) (search: int) (amount: int) (table: ReplayTable) : bool =
    table.allPass.[variant].[candidate].[search].[amount]

module Business.FinancialServices.MonteCarlo.MonthSequence

open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.LifeState
open Business.FinancialServices.MonteCarlo.PlanValues
open Business.FinancialServices.MonteCarlo.TaxSettlement
open Business.FinancialServices.MonteCarlo.RetirementMonth

/// What the year's plan gives a month, read when each step needs it: the plan values for funding (given the year so
/// far after the month's growth), and at December's end, after the RMD top-up, the room under the ACA cap for a
/// refill's sales and the room under the month's cap for the true-up's funding. refillTargets, when given, supplies a
/// December refill's targets (the plan's projection computes them once for all its iterations); otherwise they are
/// computed in the month.
type MonthPlan =
    { beforeFunding: TaxState -> PlanValues
      acaRoomAtYearEnd: TaxState -> float<usd> option
      capRoomAtYearEnd: TaxState -> float<usd> option
      refillTargets: (TaxState -> Result<Buckets.Targets, MonteCarloError>) option }

/// A month with nothing planned and no cap.
let nothingPlanned: MonthPlan =
    { beforeFunding = fun _ -> PlanValues.nothingPlanned
      acaRoomAtYearEnd = fun _ -> None
      capRoomAtYearEnd = fun _ -> None
      refillTargets = None }

/// December's steps before the settlement: the RMD top-up, then the refill when the stock index is at its Equity
/// Peak.
type DecemberSteps =
    { rmdTopUp: Rmd.TopUp
      refill: Buckets.Placement option }

type MonthOutcome =
    { growth: Growth option
      funded: MonthResult
      december: DecemberSteps option
      settlement: Settlement option }

/// Steps 2 to 5 of the month: the annual employer contribution still owed, income, the required outflows and their
/// funding, with the plan's values for the month.
let throughFunding (r: Retirement) (month: Month.Month) (plan: MonthPlan) (t: TaxState) (s: LifeState) =
    fundStep r month (plan.beforeFunding t) t s

/// Step 6 before the settlement, in December: the RMD top-up, then the refill if the stock index is at its Equity Peak
/// (the targets recomputed from the next January's twelve months), its brokerage gains added to the year.
let decemberBeforeSettlement
    (r: Retirement)
    (month: Month.Month)
    (plan: MonthPlan)
    (t: TaxState)
    (s: LifeState)
    : Result<DecemberSteps * TaxState, MonteCarloError> =
    let tables = r.settings.tables
    let atPeak = tables.atPeak[Month.monthsFrom tables.firstMonth month]
    result {
        let! top, t = rmdTopUpWithholding (plan.beforeFunding t).withholdingShare r month t s
        if atPeak then
            let! targets =
                match plan.refillTargets with
                | Some targetsFor -> targetsFor t
                | None -> Buckets.refillTargets r month t
            let placed = Buckets.refill r.settings.ctx r.settings.retirementDate month targets (plan.acaRoomAtYearEnd t) s
            return { rmdTopUp = top; refill = Some placed }, Buckets.recordPlacement placed t
        else
            return { rmdTopUp = top; refill = None }, t
    }

/// A month after its growth: steps 2 to 5, and in December the RMD top-up, the refill if at the Peak and the year's
/// settlement, in the month's order. With settle false December stops before the settlement (the plan's
/// projection, which reads the year's tax instead).
let afterGrowth
    (settle: bool)
    (r: Retirement)
    (month: Month.Month)
    (plan: MonthPlan)
    (t: TaxState)
    (s: LifeState)
    : Result<MonthOutcome * TaxState, MonteCarloError> =
    result {
        let! funded, t = throughFunding r month plan t s
        if Month.monthOfYear month <> 12 then
            return
                { growth = None
                  funded = funded
                  december = None
                  settlement = None },
                t
        else
            let! december, t = decemberBeforeSettlement r month plan t s
            if not settle then
                return
                    { growth = None
                      funded = funded
                      december = Some december
                      settlement = None },
                    t
            else
                let! settlement, next = RetirementMonth.settle r (plan.capRoomAtYearEnd t) t s
                return
                    { growth = None
                      funded = funded
                      december = Some december
                      settlement = Some settlement },
                    next
    }

/// One whole month after the Retirement Date in which no plan is made: growth, then the rest in the month's order,
/// December settled. A month whose plan is made after growth (each January, and the Retirement Date's month) is
/// lived as growStep, the plan, then afterGrowth.
let month (r: Retirement) (month: Month.Month) (plan: MonthPlan) (t: TaxState) (s: LifeState) : Result<MonthOutcome * TaxState, MonteCarloError> =
    let g, grown = growStep r month t s
    afterGrowth true r month plan grown s |> Result.map (fun (o, t) -> { o with growth = Some g }, t)

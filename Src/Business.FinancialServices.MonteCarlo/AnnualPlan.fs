module Business.FinancialServices.MonteCarlo.AnnualPlan

open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.TaxYear
open Business.FinancialServices.MonteCarlo.LifeState
open Business.FinancialServices.MonteCarlo.PlanValues
open Business.FinancialServices.MonteCarlo.Funding
open Business.FinancialServices.MonteCarlo.TaxSettlement
open Business.FinancialServices.MonteCarlo.RetirementMonth
open Business.FinancialServices.MonteCarlo.MonthSequence

/// The most iterations a plan may take; one not converged by then fails the Run.
let iterationLimit = 100

/// The plan converges when no solved value changes by this much.
let convergence = 1.0<usd>

/// After this many iterations without converging, the expected credit may only fall: around the credit's cliff the
/// iteration can otherwise step between a year just under the cutoff (with the credit) and one over it (without),
/// and the plan settles on the smaller credit, the reading least favourable to retiring early (design I-9).
let creditFallsAfter = 20

/// The year's plan, from its first month (January, or the Retirement Date's month) to December.
/// plannedWithdrawal is the year's planned tax-deferred withdrawal, taken in equal parts over the plan's months whose
/// band draws tax-deferred accounts first (taxDeferredFirstMonths); taxEstimate is paid in equal instalments and the
/// expected credit shared equally over the plan's months (`months`, to December).
/// The caps are in the measures the rooms are counted in: acaCap in ACA income counted month by month (AcaCap.
/// additiveIncome), bracketCap in the year's tax-deferred distributions; acaCapTaxDeferred is the ACA cap as the
/// year's tax-deferred distributions, which the projection counts its rooms in. Each planned array holds, by plan month, the
/// measure the projection reached after the month's growth (before its funding); the year-end figure what it reached
/// after December's refill.
type Plan =
    { year: int
      start: Month.Month
      months: int
      projectedMonths: int
      bands: AgeBand[]
      taxDeferredFirstMonths: int
      plannedWithdrawal: float<usd>
      taxEstimate: float<usd>
      expectedCredit: float<usd>
      rothConversion: float<usd>
      requiredMinimumDistributions: float<usd>
      bracketFill: float<usd>
      acaCap: float<usd> option
      bracketCap: float<usd> option
      acaCapTaxDeferred: float<usd> option
      plannedAcaAfterGrowth: float<usd>[]
      plannedAcaAtYearEnd: float<usd>
      plannedTaxDeferredAfterGrowth: float<usd>[]
      plannedTaxDeferredAtYearEnd: float<usd>
      projectedIncome: TaxYearIncome
      projectedTax: YearTax
      iterations: int }

let private planIndex (plan: Plan) (month: Month.Month) : int =
    min (plan.projectedMonths - 1) (max 0 (Month.monthsFrom plan.start month))

/// The rooms under the year's caps at a month after its growth: each cap less the year-to-date actual income and the
/// income still planned for the year's remaining months, that month's included. The bracket fill's cap applies from
/// 65.
let rooms (plan: Plan) (month: Month.Month) (t: TaxState) : float<usd> option * float<usd> option =
    let i = planIndex plan month
    let aca =
        plan.acaCap
        |> Option.map (fun cap ->
            roomUnderCap cap (AcaCap.additiveIncome t.income) (plan.plannedAcaAtYearEnd - plan.plannedAcaAfterGrowth[i]))
    let bracket =
        match plan.bands[i], plan.bracketCap with
        | FromSixtyFive, Some cap ->
            Some(
                roomUnderCap
                    cap
                    t.income.taxDeferredDistributions
                    (plan.plannedTaxDeferredAtYearEnd - plan.plannedTaxDeferredAfterGrowth[i])
            )
        | _ -> None
    aca, bracket

/// The rooms at December's end, after the RMD top-up and any refill: nothing more is planned.
let roomsAtYearEnd (plan: Plan) (t: TaxState) : float<usd> option * float<usd> option =
    let aca = plan.acaCap |> Option.map (fun cap -> roomUnderCap cap (AcaCap.additiveIncome t.income) 0.0<usd>)
    let bracket =
        match plan.bands[plan.projectedMonths - 1], plan.bracketCap with
        | FromSixtyFive, Some cap -> Some(roomUnderCap cap t.income.taxDeferredDistributions 0.0<usd>)
        | _ -> None
    aca, bracket

/// What the plan gives a month for its funding, given the year so far after the month's growth.
let valuesFor (plan: Plan) (month: Month.Month) (t: TaxState) : PlanValues =
    let i = planIndex plan month
    let aca, bracket = rooms plan month t
    { plannedWithdrawal =
        if plan.bands[i] = BeforeFiftyNineAndAHalf then
            0.0<usd>
        else
            monthlyPart plan.plannedWithdrawal plan.taxDeferredFirstMonths
      capRoom = tighterRoom aca bracket
      taxInstalment = instalment plan.taxEstimate plan.start
      creditShare = plan.expectedCredit / float plan.months }

/// The plan as MonthSequence reads it for a month.
let monthPlan (plan: Plan) (month: Month.Month) : MonthPlan =
    { beforeFunding = valuesFor plan month
      acaRoomAtYearEnd = fun t -> fst (roomsAtYearEnd plan t)
      capRoomAtYearEnd = fun t -> roomsAtYearEnd plan t ||> tighterRoom
      refillTargets = None }

// The plan as its own projection reads a month: the rooms counted in the year's tax-deferred distributions against the
// caps the iteration has reached, less the planned parts still to come, so a projection never draws beyond its own
// planned withdrawal while the cap binds.
let private projectionMonthPlan
    (plan: Plan)
    (partsFrom: int[])
    (refillTargets: TaxState -> Result<Buckets.Targets, MonteCarloError>)
    (k: int)
    : MonthPlan =
    let part = monthlyPart plan.plannedWithdrawal plan.taxDeferredFirstMonths
    let roomOf (cap: float<usd> option) (t: TaxState) (stillPlanned: float<usd>) =
        cap |> Option.map (fun c -> roomUnderCap c t.income.taxDeferredDistributions stillPlanned)
    let stillPlanned = part * float partsFrom[k]
    let fromSixtyFive = plan.bands[k] = FromSixtyFive
    { beforeFunding =
        fun t ->
            { plannedWithdrawal = if plan.bands[k] = BeforeFiftyNineAndAHalf then 0.0<usd> else part
              capRoom =
                tighterRoom
                    (roomOf plan.acaCapTaxDeferred t stillPlanned)
                    (if fromSixtyFive then roomOf plan.bracketCap t stillPlanned else None)
              taxInstalment = instalment plan.taxEstimate plan.start
              creditShare = plan.expectedCredit / float plan.months }
      acaRoomAtYearEnd = fun t -> roomOf plan.acaCapTaxDeferred t 0.0<usd>
      capRoomAtYearEnd =
        fun t ->
            tighterRoom
                (roomOf plan.acaCapTaxDeferred t 0.0<usd>)
                (if fromSixtyFive then roomOf plan.bracketCap t 0.0<usd> else None)
      refillTargets = Some refillTargets }

// The iteration's pace and safeguards on the planned withdrawal, from the last two steps (d1, then d2): where the
// steps shrink by a steady ratio in one direction the remaining steps are summed at once (Aitken's extrapolation);
// where they alternate without shrinking fast the withdrawal goes to the midpoint of the last two. Neither changes
// what the iteration converges to, only how soon.
let private paced (before: float<usd>) (last: float<usd>) (solved: float<usd>) : float<usd> =
    let d1 = last - before
    let d2 = solved - last
    if abs d1 < convergence || abs d2 < convergence then
        solved
    else
        let ratio = float (d2 / d1)
        if ratio > 0.3 && ratio < 0.95 then max 0.0<usd> (solved + d2 * ratio / (1.0 - ratio))
        elif ratio < -0.5 then (last + solved) / 2.0
        else solved

/// What a Life keeps for its plans: a copy of its Future and tables that each plan overwrites with the expected path
/// over its months, and a scratch state for the projection. Made once per Life; never shared between Lives.
type Scratch =
    { overlay: DeterministicPath.Overlay
      state: LifeState }

let scratchFor (r: Retirement) (s: LifeState) : Scratch =
    { overlay = DeterministicPath.overlayFor r.future r.settings.tables r.settings.ctx.runTables.lastMonth
      state = LifeState.create s.layout }

/// The year's remaining required minimum distributions at the plan's start: for each tax-deferred account, its minimum
/// less what the year has already withdrawn from it.
let remainingMinimums (r: Retirement) (t: TaxState) : Result<float<usd>, MonteCarloError> =
    let ctx = r.settings.ctx
    ctx.runTables.accounts
    |> Array.filter (fun a -> AccountKind.isTaxDeferred a.kind)
    |> List.ofArray
    |> List.map (fun a ->
        let owner = (ProjectionLife.accountFacts ctx a.index).ownerBirthdate
        Rmd.minimumFor ctx.rules owner t.year t.priorDecember31[a.index]
        |> Result.map (fun minimum -> max 0.0<usd> (minimum - t.withdrawnByAccount[a.index])))
    |> sequenceResults
    |> Result.map List.sum

// What one projection measured.
type private Projection =
    { income: TaxYearIncome
      tax: YearTax
      needOfMiddleBand: float<usd>
      // By plan month, in the months whose band draws tax-deferred accounts first: the brokerage's sales for the
      // month's outflows and their gain as a share of them.
      brokerageSold: float<usd>[]
      brokerageGainShare: float[]
      yearEnd: TaxState
      acaAfterGrowth: float<usd>[]
      taxDeferredAfterGrowth: float<usd>[] }

let private hsaPaid (funded: FundedMonth) : float<usd> =
    funded.hsaWithdrawals |> List.sumBy (fun (_, w) -> w.paysOutOfPocket + w.paysMedicare)

/// Makes the year's plan at its first month, after that month's growth (and in the Retirement Date's month after the
/// rollover and the arrangement): a deterministic projection of the year's remaining months, from the state given, on
/// the Assumption Set's expected path, under the Life's own rules — never bankrupt, an outflow it cannot fund left
/// unfunded. The planned tax-deferred withdrawal, the tax estimate and the expected credit are solved together from
/// none of each until none changes by $1 or more; a plan not converged in 100 iterations fails, naming `life` and the
/// year. The state and tax state given are not changed.
let make
    (scratch: Scratch)
    (r: Retirement)
    (path: DeterministicPath.DeterministicPath)
    (life: string)
    (planStart: Month.Month)
    (t: TaxState)
    (s: LifeState)
    : Result<Plan, MonteCarloError> =
    let ctx = r.settings.ctx
    let c = configuration ctx.household
    let year = Month.year planStart
    let december = Month.create year 12
    let lastMonth = if ctx.runTables.lastMonth < december then ctx.runTables.lastMonth else december
    let projectedMonths = max 1 (Month.monthsFrom planStart lastMonth + 1)
    let monthsToDecember = 13 - Month.monthOfYear planStart
    let primaryBirthdate = (primary ctx.household).birthdate
    let bands = Array.init projectedMonths (fun k -> ageBand primaryBirthdate (planStart |> Month.addMonths k))
    let taxDeferredFirstMonths = bands |> Array.filter (fun b -> b <> BeforeFiftyNineAndAHalf) |> Array.length
    let hasMiddleBand = bands |> Array.contains FiftyNineAndAHalfToSixtyFive
    let hasFromSixtyFive = bands |> Array.contains FromSixtyFive
    let overlay = DeterministicPath.apply path r.future r.settings.tables planStart lastMonth scratch.overlay
    let projected =
        { r with
            future = overlay.future
            settings = { r.settings with tables = overlay.tables } }
    let rules = AcaCap.taxRules r.settings year
    let bracketTop = BracketFill.top rules c.policy.bracketFillTopRate
    let conversion = RothConversion.amountFor c.policy year
    // December's refill targets depend on neither the plan's values nor the state, only on the year: computed once.
    let mutable refillTargets: Buckets.Targets option = None
    let refillTargetsFor (tDecember: TaxState) =
        match refillTargets with
        | Some targets -> Ok targets
        | None ->
            Buckets.refillTargets projected december tDecember
            |> Result.map (fun targets ->
                refillTargets <- Some targets
                targets)
    let startTaxDeferred = t.income.taxDeferredDistributions
    // The number of months, from each plan month to the last, whose band draws tax-deferred accounts first.
    let partsFrom =
        let a = Array.zeroCreate (projectedMonths + 1)
        for k in projectedMonths - 1 .. -1 .. 0 do
            a[k] <- a[k + 1] + (if bands[k] = BeforeFiftyNineAndAHalf then 0 else 1)
        a

    let project (plan: Plan) : Result<Projection, MonteCarloError> =
        let p = scratch.state
        resetFrom s.values p
        let acaAfterGrowth = Array.zeroCreate projectedMonths
        let taxDeferredAfterGrowth = Array.zeroCreate projectedMonths
        let t0 =
            if conversion > 0.0<usd> then snd (convertToRoth projected t p) else t
        let sold = Array.zeroCreate projectedMonths
        let gainShare = Array.zeroCreate projectedMonths
        let rec go (k: int) (need: float<usd>) (tk: TaxState) =
            if k = projectedMonths then
                Ok(need, tk)
            else
                let month = planStart |> Month.addMonths k
                let tg = if k = 0 then tk else snd (growStep projected month tk p)
                acaAfterGrowth[k] <- AcaCap.additiveIncome tg.income
                taxDeferredAfterGrowth[k] <- tg.income.taxDeferredDistributions
                match afterGrowth false projected month (projectionMonthPlan plan partsFrom refillTargetsFor k) tg p with
                | Error e -> Error e
                | Ok(outcome, next) ->
                    let f = outcome.funded
                    if bands[k] <> BeforeFiftyNineAndAHalf && f.funded.brokerageProceeds > 0.0<usd> then
                        sold[k] <- f.funded.brokerageProceeds
                        let share = float ((f.funded.shortTermGain + f.funded.longTermGain) / f.funded.brokerageProceeds)
                        gainShare[k] <- min 1.0 (max 0.0 share)
                    let monthNeed =
                        if bands[k] = FiftyNineAndAHalfToSixtyFive then
                            max 0.0<usd> (f.outflows.total - hsaPaid f.funded - f.funded.householdCashUsed)
                        else
                            0.0<usd>
                    go (k + 1) (need + monthNeed) next
        result {
            let! need, tEnd = go 0 0.0<usd> t0
            let! tax = yearTax projected.settings tEnd
            return
                { income = tEnd.income
                  tax = tax
                  needOfMiddleBand = need
                  brokerageSold = sold
                  brokerageGainShare = gainShare
                  yearEnd = tEnd
                  acaAfterGrowth = acaAfterGrowth
                  taxDeferredAfterGrowth = taxDeferredAfterGrowth }
        }

    let initial (cap: float<usd> option) (rmds: float<usd>) : Plan =
        let fillNow =
            match hasFromSixtyFive, bracketTop with
            | true, Some top -> Some(startTaxDeferred + BracketFill.fill rules t.carriedTax t.income top 0.0<usd>)
            | _ -> None
        { year = year
          start = planStart
          months = monthsToDecember
          projectedMonths = projectedMonths
          bands = bands
          taxDeferredFirstMonths = taxDeferredFirstMonths
          plannedWithdrawal = 0.0<usd>
          taxEstimate = 0.0<usd>
          expectedCredit = 0.0<usd>
          rothConversion = conversion
          requiredMinimumDistributions = rmds
          bracketFill = 0.0<usd>
          acaCap = cap
          bracketCap = fillNow
          acaCapTaxDeferred =
            cap
            |> Option.map (fun c -> startTaxDeferred + max 0.0<usd> (c - AcaCap.acaIncomeOf rules t.carriedTax t.income))
          plannedAcaAfterGrowth = Array.zeroCreate projectedMonths
          plannedAcaAtYearEnd = 0.0<usd>
          plannedTaxDeferredAfterGrowth = Array.zeroCreate projectedMonths
          plannedTaxDeferredAtYearEnd = 0.0<usd>
          projectedIncome = t.income
          projectedTax = Unchecked.defaultof<YearTax>
          iterations = 0 }

    // One iteration: project under the plan's values, then solve the next values from what the projection measured.
    let next (cap: float<usd> option) (rmds: float<usd>) (plan: Plan) (m: Projection) : Result<Plan, MonteCarloError> =
        // The year's income with the projection's tax-deferred withdrawals taken out: what the fill and the cap are
        // measured on.
        let without = { m.income with taxDeferredDistributions = startTaxDeferred }
        // The withdrawal at which the year's ACA income reaches the cap. ACA income rises with the planned withdrawal
        // by at most a dollar a dollar, less where a planned dollar replaces a brokerage sale and its gain. The slope
        // is taken from the last two projections where the withdrawal moved (bounded to [0.05, 1]); before that, from
        // this projection's sales: a step up spread equally over the months that draw tax-deferred accounts first
        // replaces, in a month that sold from the brokerage for its outflows, up to that sale and its gain; a step
        // down is taken whole.
        let drawn = m.income.taxDeferredDistributions - startTaxDeferred
        let displacedGain (step: float<usd>) =
            let part = step / float (max 1 taxDeferredFirstMonths)
            let mutable gain = 0.0<usd>
            for k in 0 .. projectedMonths - 1 do
                gain <- gain + m.brokerageGainShare[k] * min m.brokerageSold[k] part
            gain
        let stepToCap (gap: float<usd>) =
            if taxDeferredFirstMonths = 0 then
                gap
            elif gap <= 0.0<usd> then
                gap
            else
                // step − displacedGain(step) = gap; displacedGain rises by less than the step, so this converges.
                let mutable step = gap
                for _ in 1..8 do
                    step <- gap + displacedGain step
                step
        let atCap = cap |> Option.map (fun c -> max 0.0<usd> (drawn + stepToCap (c - m.tax.acaIncome)))
        let fill =
            match hasFromSixtyFive, bracketTop with
            | true, Some top -> BracketFill.fill rules t.carriedTax without top plan.bracketFill
            | _ -> 0.0<usd>
        let middle =
            match atCap with
            | Some room when hasMiddleBand -> min m.needOfMiddleBand room
            | _ when hasMiddleBand -> m.needOfMiddleBand
            | _ -> 0.0<usd>
        let sixtyFive =
            match atCap with
            | Some room when hasFromSixtyFive -> min fill room
            | _ when hasFromSixtyFive -> fill
            | _ -> 0.0<usd>
        let withinCap = max middle sixtyFive
        let withdrawal = if taxDeferredFirstMonths = 0 then 0.0<usd> else max rmds withinCap
        let acaAtYearEnd = AcaCap.additiveIncome m.income
        // Where the cap holds the planned withdrawal back, the plan takes its year to the cap, so the credit expected
        // is the credit at the cap: solved together with the withdrawal, not on a projection that has not yet reached
        // it (which would step over the credit's cliff and back).
        let middleHeld =
            hasMiddleBand
            && (match atCap with
                | Some room -> room < m.needOfMiddleBand
                | None -> false)
        let fillHeld =
            hasFromSixtyFive
            && (match atCap with
                | Some room -> room < fill
                | None -> false)
        let middleBinds = hasMiddleBand && (not hasFromSixtyFive || middle >= sixtyFive)
        let capHolds =
            taxDeferredFirstMonths > 0
            && withdrawal = withinCap
            && withinCap > 0.0<usd>
            && (if middleBinds then middleHeld else fillHeld)
        let credit =
            match cap with
            | Some c when capHolds -> AcaCap.creditAt r m.yearEnd c
            | _ -> Ok m.tax.credit
        credit
        |> Result.map (fun credit ->
        { plan with
            plannedWithdrawal = withdrawal
            taxEstimate = max 0.0<usd> m.tax.lifeTax
            expectedCredit = max 0.0<usd> credit
            bracketFill = fill
            // The cap in the month-by-month measure: where that measure and exact ACA income differ (the capital loss
            // and passive loss limits), the difference the projected year shows.
            acaCap = cap |> Option.map (fun c -> c + acaAtYearEnd - m.tax.acaIncome)
            acaCapTaxDeferred = atCap |> Option.map (fun room -> startTaxDeferred + room)
            bracketCap =
                match hasFromSixtyFive, bracketTop with
                | true, Some _ -> Some(startTaxDeferred + fill)
                | _ -> None
            plannedAcaAfterGrowth = m.acaAfterGrowth
            plannedAcaAtYearEnd = acaAtYearEnd
            plannedTaxDeferredAfterGrowth = m.taxDeferredAfterGrowth
            plannedTaxDeferredAtYearEnd = m.income.taxDeferredDistributions
            projectedIncome = m.income
            projectedTax = m.tax
            iterations = plan.iterations + 1 })

    result {
        let! cap = AcaCap.capFor r t
        let! rmds = remainingMinimums r t
        // before is the withdrawal of the iteration before the last; fresh counts the steps since a paced one.
        let rec iterate (plan: Plan) (before: float<usd>) (fresh: int) =
            if plan.iterations >= iterationLimit then
                Error(PlanDidNotConverge(life, year))
            else
                match project plan with
                | Error e -> Error e
                | Ok m ->
                    match next cap rmds plan m with
                    | Error e -> Error e
                    | Ok solved ->
                        let solved =
                            if solved.iterations > creditFallsAfter then
                                { solved with expectedCredit = min solved.expectedCredit plan.expectedCredit }
                            else
                                solved
                        if
                            abs (solved.plannedWithdrawal - plan.plannedWithdrawal) < convergence
                            && abs (solved.taxEstimate - plan.taxEstimate) < convergence
                            && abs (solved.expectedCredit - plan.expectedCredit) < convergence
                        then
                            Ok solved
                        elif fresh >= 2 then
                            let w = paced before plan.plannedWithdrawal solved.plannedWithdrawal
                            if w = solved.plannedWithdrawal then
                                iterate solved plan.plannedWithdrawal (fresh + 1)
                            else
                                iterate { solved with plannedWithdrawal = w } plan.plannedWithdrawal 0
                        else
                            iterate solved plan.plannedWithdrawal (fresh + 1)
        return! iterate (initial cap rmds) 0.0<usd> 0
    }

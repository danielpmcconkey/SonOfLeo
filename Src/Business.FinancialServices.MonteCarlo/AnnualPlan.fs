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

/// The most iterations a plan may take; one not converged by then is unsettled (solvePaced).
let iterationLimit = 100

/// The iterations an unsettled plan is chosen from: its last ones.
let unsettledChoice = 20

/// The passes after which a year's plan that has not converged is relaxed (solvePaced): past every plan the benchmark
/// saw converge on the pace alone (63 passes at most), which are unchanged, and leaving the relaxed iteration 36 passes
/// of the iteration limit (speed-pass.md §7).
let relaxedFrom = 64

/// The passes after which a year's plan that has not converged is relaxed in every value it carries (solvePaced): past
/// every plan the benchmark saw converge on the relaxed path (79 passes at most), which are unchanged (speed-pass.md §8).
let fullyRelaxedFrom = 80

/// The plan converges when no solved value changes by this much.
let convergence = 1.0<usd>

/// The year's plan, from its first month (January, or the Retirement Date's month) to December.
/// plannedWithdrawal is the year's planned tax-deferred withdrawal: its 59½–65 part (middleFraction of it) is taken in
/// equal parts over the plan's 59½–65 months (middleMonths) only, and the rest, the from-65 part, in equal parts over
/// the months from 65 only (REQ-MC-9.2, Age bands); taxDeferredFirstMonths counts both; taxEstimate is paid in equal instalments and the
/// expected credit shared equally over the plan's months (`months`, to December). expectedRequiredOutflows is the
/// projected months' required outflows, each Lump Sum due in them included.
/// The caps are in the measures the rooms are counted in: acaCap in ACA income counted month by month (AcaCap.
/// additiveIncome), bracketCap in the year's tax-deferred distributions. Each still-planned array holds, by plan month,
/// the income in that measure the projection added from the month's growth to the year's end, less what the unplanned
/// draws of that month and the later ones added (what a month's funding drew beyond its planned part, and in December
/// the refill's gains): the income still planned for the year's remaining months, seen from that month.
type Plan =
    { year: int
      start: Month.Month
      months: int
      projectedMonths: int
      bands: AgeBand[]
      taxDeferredFirstMonths: int
      middleMonths: int
      plannedWithdrawal: float<usd>
      // The 59½–65 part's share of the planned withdrawal (0 to 1).
      middleFraction: float
      taxEstimate: float<usd>
      expectedCredit: float<usd>
      rothConversion: float<usd>
      requiredMinimumDistributions: float<usd>
      bracketFill: float<usd>
      expectedRequiredOutflows: float<usd>
      acaCap: float<usd> option
      bracketCap: float<usd> option
      acaStillPlanned: float<usd>[]
      taxDeferredStillPlanned: float<usd>[]
      projectedIncome: TaxYearIncome
      projectedTax: YearTax
      projectedYearEnd: TaxState
      expectedExcess: float<usd>
      withholdingShare: float
      iterations: int }

/// expectedExcess is what the plan expects its planned withdrawal to draw beyond the outflows it funds, plus
/// December's RMD top-up; withholdingShare is the share of each withheld for the year's tax (withholdingShareOf), set
/// once the plan is solved.
///
/// A solved plan, and whether it settled: converged within the iteration limit, or, unsettled, taken from its last
/// iterations (solvePaced).
type Solved = { plan: Plan; settled: bool }

/// The share withheld from a planned withdrawal's excess and the RMD top-up: the year's tax less the tax without
/// them, over them; none when nothing is expected; held to [0, 1].
let withholdingShareOf (taxWith: float<usd>) (taxWithout: float<usd>) (expected: float<usd>) : float =
    if expected <= 0.0<usd> then 0.0 else min 1.0 (max 0.0 (float ((taxWith - taxWithout) / expected)))

/// The planned withdrawal's 59½–65 part; the rest is the from-65 part.
let middlePartOf (plan: Plan) : float<usd> = plan.plannedWithdrawal * min 1.0 (max 0.0 plan.middleFraction)

let private planIndex (plan: Plan) (month: Month.Month) : int =
    min (plan.projectedMonths - 1) (max 0 (Month.monthsFrom plan.start month))

/// The rooms under the year's caps at a month after its growth: each cap less the year-to-date actual income and the
/// income still planned for the year's remaining months, that month's planned income included. An unplanned draw (what
/// a month's funding takes beyond its planned part, and a refill's gains) is what a room limits, never income still
/// planned, so a month's draw is not charged against its own room. The bracket fill's cap applies from 65. The Life's months and the
/// plan's own projection both count their rooms here.
let rooms (plan: Plan) (month: Month.Month) (t: TaxState) : float<usd> option * float<usd> option =
    let i = planIndex plan month
    let aca =
        plan.acaCap
        |> Option.map (fun cap -> roomUnderCap cap (AcaCap.additiveIncome t.income) plan.acaStillPlanned[i])
    let bracket =
        match plan.bands[i], plan.bracketCap with
        | FromSixtyFive, Some cap -> Some(roomUnderCap cap t.income.taxDeferredDistributions plan.taxDeferredStillPlanned[i])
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
        match plan.bands[i] with
        | BeforeFiftyNineAndAHalf -> 0.0<usd>
        | FiftyNineAndAHalfToSixtyFive -> monthlyPart (middlePartOf plan) plan.middleMonths
        | FromSixtyFive -> monthlyPart (plan.plannedWithdrawal - middlePartOf plan) (plan.taxDeferredFirstMonths - plan.middleMonths)
      capRoom = tighterRoom aca bracket
      taxInstalment = instalment plan.taxEstimate plan.start
      creditShare = plan.expectedCredit / float plan.months
      withholdingShare = plan.withholdingShare }

/// The plan as MonthSequence reads it for a month.
let monthPlan (plan: Plan) (month: Month.Month) : MonthPlan =
    { beforeFunding = valuesFor plan month
      acaRoomAtYearEnd = fun t -> fst (roomsAtYearEnd plan t)
      capRoomAtYearEnd = fun t -> roomsAtYearEnd plan t ||> tighterRoom
      refillTargets = None }

/// How the iteration starts its next pass, from the planned withdrawals of the last three plans (two passes back, the
/// last, and the one the step just solved): the withdrawal the next pass is projected at.
type Pace = float<usd> -> float<usd> -> float<usd> -> float<usd>

/// Each pass starts from the withdrawal the step solved.
let unpaced: Pace = fun _ _ solved -> solved

/// A pace for the plan's own iteration: where the steps shrink by a steady ratio in one direction the remaining steps
/// are summed at once (Aitken's extrapolation); where they alternate without shrinking fast the next pass starts from
/// the midpoint of the last two. It only chooses where the next pass starts: a plan is accepted only on a pass whose
/// undamped step changes none of the three values by $1 or more, so the plan is a fixed point of the step either way
/// (design I-9).
let damped: Pace =
    fun before last solved ->
        let d1 = last - before
        let d2 = solved - last
        if abs d1 < convergence || abs d2 < convergence then
            solved
        else
            let ratio = float (d2 / d1)
            if ratio > 0.3 && ratio < 0.95 then max 0.0<usd> (solved + d2 * ratio / (1.0 - ratio))
            elif ratio < -0.5 then (last + solved) / 2.0
            else solved

// A late pass's start: `factor` of the way from the last pass's start to its step, in every value the plan carries
// into the next projection (the planned withdrawal, the tax estimate, the bracket fill, the caps and the income still
// planned); the expected credit is the step's.
let private toward (factor: float) (start: Plan) (stepped: Plan) : Plan =
    let move (a: float<usd>) (b: float<usd>) = a + (b - a) * factor
    let moveOption (a: float<usd> option) (b: float<usd> option) =
        match a, b with
        | Some a, Some b -> Some(move a b)
        | _ -> b
    let moveArray (a: float<usd>[]) (b: float<usd>[]) =
        if a.Length = b.Length then Array.map2 move a b else b
    { stepped with
        plannedWithdrawal = move start.plannedWithdrawal stepped.plannedWithdrawal
        taxEstimate = move start.taxEstimate stepped.taxEstimate
        bracketFill = move start.bracketFill stepped.bracketFill
        acaCap = moveOption start.acaCap stepped.acaCap
        bracketCap = moveOption start.bracketCap stepped.bracketCap
        acaStillPlanned = moveArray start.acaStillPlanned stepped.acaStillPlanned
        taxDeferredStillPlanned = moveArray start.taxDeferredStillPlanned stepped.taxDeferredStillPlanned }

// A late pass's start and the step's move from it, in the planned withdrawal and the tax estimate.
type private LatePass =
    { startW: float<usd>
      startT: float<usd>
      moveW: float<usd>
      moveT: float<usd> }

// How far a late pass goes toward its step: half the way on the first late pass; after it, the factor that would put
// the next start at the fixed point if the step's move were linear in the start (the secant estimate taken over the
// planned withdrawal and the tax estimate together, the Barzilai-Borwein step), bounded to [0.05, 20]. A swing about
// the fixed point gives about a half, a slow drift toward it more than one. Where the last two moves give no such
// estimate, half the way.
let private lateFactor (previous: LatePass option) (current: LatePass) : float =
    match previous with
    | None -> 0.5
    | Some p ->
        let dw = current.startW - p.startW
        let dt = current.startT - p.startT
        let across = dw * dw + dt * dt
        let along = (current.moveW - p.moveW) * dw + (current.moveT - p.moveT) * dt
        if along < 0.0<usd^2> && across > 0.0<usd^2> then min 20.0 (max 0.05 (across / -along)) else 0.5

/// The unsettled plan's choice among its last iterations: the smallest expected credit, then the largest tax estimate,
/// then the largest planned withdrawal (the least favourable to retiring early).
let private leastFavourable (a: Plan) (b: Plan) : int =
    let byCredit = compare a.expectedCredit b.expectedCredit
    if byCredit <> 0 then
        byCredit
    else
        let byTax = compare b.taxEstimate a.taxEstimate
        if byTax <> 0 then byTax else compare b.plannedWithdrawal a.plannedWithdrawal

/// Solves a plan by iteration from `initial`: each pass applies `step` (one projection, and the values solved from
/// it) to the plan. The first pass whose step changes none of the planned withdrawal, the tax estimate and the expected
/// credit by `convergence` or more gives the plan, the step's own, settled. `pace` chooses the withdrawal the next pass
/// starts from after two plain passes (unpaced: the step's). Once the expected credit comes out zero after a positive
/// pass for the second time (positive, zero, positive, zero: the year's income crossing a credit limit back and forth,
/// which has no fixed point), it is held at zero for the rest of the iteration, and the plan settles on the year without
/// the credit; the planned withdrawal and the tax estimate go on iterating with it held. A single zero pass that the
/// iteration leaves again is not held.
/// A plan not converged after `relaxFrom` passes is relaxed: each later pass starts halfway between the last pass's
/// start and its step, in the planned withdrawal and the tax estimate (a swing about the fixed point that the pace
/// does not settle, such as one carried by the tax estimate, which the pace leaves alone). One not converged after
/// `fullyRelaxFrom` passes is relaxed in every value it carries into the next projection (toward, lateFactor): a swing
/// or drift carried by the income still planned and the caps, which the projection's rooms read, is relaxed with it.
/// A plan not converged within `iterationLimit` passes is unsettled: it is, among its last `unsettledChoice` iterations
/// (each pass's step, its credit held where it is), the least favourable to retiring early (leastFavourable), and the
/// Run goes on.
let solvePaced
    (pace: Pace)
    (relaxFrom: int)
    (fullyRelaxFrom: int)
    (step: Plan -> Result<Plan, MonteCarloError>)
    (initial: Plan)
    : Result<Solved, MonteCarloError> =
    // before is the withdrawal of the plan before the last; fresh counts the passes since a paced one; drops counts the
    // passes whose step solved a zero expected credit after a pass that solved a positive one; positive is whether the
    // last pass's step solved a positive credit. The credit is held at zero from the second drop. late is the last late
    // pass, and kept the last iterations, the latest first.
    let rec iterate
        (plan: Plan)
        (before: float<usd>)
        (fresh: int)
        (drops: int)
        (positive: bool)
        (late: LatePass option)
        (kept: Plan list)
        =
        if plan.iterations >= iterationLimit then
            // A NaN would sort first and be chosen; no step yields one, so one is a programming error.
            let notANumber (p: Plan) =
                [ "expected credit", float p.expectedCredit
                  "tax estimate", float p.taxEstimate
                  "planned withdrawal", float p.plannedWithdrawal ]
                |> List.tryFind (fun (_, value) -> System.Double.IsNaN value)
            match kept |> List.tryPick notANumber with
            | Some(item, _) -> Error(PlanIterateNotANumber item)
            | None ->
                match kept |> List.sortWith leastFavourable with
                | chosen :: _ -> Ok { plan = chosen; settled = false }
                | [] -> Ok { plan = plan; settled = false }
        else
            match step plan with
            | Error e -> Error e
            | Ok stepped ->
                let drops = if positive && stepped.expectedCredit = 0.0<usd> then drops + 1 else drops
                let positive = stepped.expectedCredit > 0.0<usd>
                let held = drops >= 2
                let solved =
                    { stepped with
                        iterations = plan.iterations + 1
                        expectedCredit = if held then 0.0<usd> else stepped.expectedCredit }
                let kept = solved :: List.truncate (unsettledChoice - 1) kept
                if
                    abs (solved.plannedWithdrawal - plan.plannedWithdrawal) < convergence
                    && abs (solved.taxEstimate - plan.taxEstimate) < convergence
                    && abs (solved.expectedCredit - plan.expectedCredit) < convergence
                then
                    Ok { plan = solved; settled = true }
                elif solved.iterations >= fullyRelaxFrom then
                    let current =
                        { startW = plan.plannedWithdrawal
                          startT = plan.taxEstimate
                          moveW = solved.plannedWithdrawal - plan.plannedWithdrawal
                          moveT = solved.taxEstimate - plan.taxEstimate }
                    let factor = lateFactor late current
                    iterate (toward factor plan solved) plan.plannedWithdrawal 0 drops positive (Some current) kept
                elif solved.iterations >= relaxFrom then
                    let halfway (start: float<usd>) (stepped: float<usd>) = start + (stepped - start) / 2.0
                    iterate
                        { solved with
                            plannedWithdrawal = halfway plan.plannedWithdrawal solved.plannedWithdrawal
                            taxEstimate = halfway plan.taxEstimate solved.taxEstimate }
                        plan.plannedWithdrawal
                        0
                        drops
                        positive
                        late
                        kept
                elif fresh >= 2 then
                    let w = pace before plan.plannedWithdrawal solved.plannedWithdrawal
                    if w = solved.plannedWithdrawal then
                        iterate solved plan.plannedWithdrawal (fresh + 1) drops positive late kept
                    else
                        iterate { solved with plannedWithdrawal = w } plan.plannedWithdrawal 0 drops positive late kept
                else
                    iterate solved plan.plannedWithdrawal (fresh + 1) drops positive late kept
    iterate { initial with iterations = 0 } 0.0<usd> 0 0 false None []

/// The plan's stopping rule alone: solvePaced with each pass starting from the step's own values, never relaxed.
let solve (step: Plan -> Result<Plan, MonteCarloError>) (initial: Plan) : Result<Solved, MonteCarloError> =
    solvePaced unpaced iterationLimit iterationLimit step initial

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
      outflows: float<usd>
      // By plan month, in the months whose band draws tax-deferred accounts first: the brokerage's sales for the
      // month's outflows and their gain as a share of them.
      brokerageSold: float<usd>[]
      brokerageGainShare: float[]
      refillGains: float<usd>
      yearEnd: TaxState
      expectedExcess: float<usd>
      acaStillPlanned: float<usd>[]
      taxDeferredStillPlanned: float<usd>[] }

let private hsaPaid (funded: FundedMonth) : float<usd> =
    funded.hsaWithdrawals |> List.sumBy (fun (_, w) -> w.paysOutOfPocket + w.paysMedicare)

/// Makes the year's plan at its first month, after that month's growth (and in the Retirement Date's month after the
/// rollover and the arrangement): a deterministic projection of the year's remaining months, from the state given, on
/// the Assumption Set's expected path, under the Life's own rules — never bankrupt, an outflow it cannot fund left
/// unfunded. The planned tax-deferred withdrawal, the tax estimate and the expected credit are solved together from
/// none of each until none changes by $1 or more (solvePaced, its passes started from the damped withdrawal, relaxed
/// after `relaxedFrom` passes and relaxed in every value it carries after `fullyRelaxedFrom`, the credit held at zero
/// once it falls to zero from positive for the second time); a plan not converged within the iteration limit is
/// unsettled, and the Life goes on with it. The state and tax state given are not changed. makeWith takes the solver
/// (make's is solvePaced as above), so that a test can drive a plan's iteration through the real step.
let makeWith
    (solver: (Plan -> Result<Plan, MonteCarloError>) -> Plan -> Result<Solved, MonteCarloError>)
    (scratch: Scratch)
    (r: Retirement)
    (path: DeterministicPath.DeterministicPath)
    (planStart: Month.Month)
    (t: TaxState)
    (s: LifeState)
    : Result<Solved, MonteCarloError> =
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
    let middleMonths = bands |> Array.filter (fun b -> b = FiftyNineAndAHalfToSixtyFive) |> Array.length
    let sixtyFiveMonths = taxDeferredFirstMonths - middleMonths
    let overlay = DeterministicPath.apply path r.future r.settings.tables planStart lastMonth scratch.overlay
    let projected =
        { r with
            future = overlay.future
            settings = { r.settings with tables = overlay.tables }
            healthcareMemo = Some(MonthMemo(planStart, projectedMonths)) }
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

    // By plan month, the income the projection added from the month's growth to the year's end, less what the
    // unplanned draws of that month and the later ones added: the income still planned, seen from the month.
    let stillPlanned (atYearEnd: float<usd>) (afterGrowth: float<usd>[]) (unplanned: float<usd>[]) =
        let fromHere = Array.zeroCreate (projectedMonths + 1)
        for k in projectedMonths - 1 .. -1 .. 0 do
            fromHere[k] <- fromHere[k + 1] + unplanned[k]
        Array.init projectedMonths (fun k -> atYearEnd - afterGrowth[k] - fromHere[k])

    let project (plan: Plan) : Result<Projection, MonteCarloError> =
        let p = scratch.state
        resetFrom s.values p
        let acaAfterGrowth = Array.zeroCreate projectedMonths
        let taxDeferredAfterGrowth = Array.zeroCreate projectedMonths
        let acaUnplanned = Array.zeroCreate projectedMonths
        let taxDeferredUnplanned = Array.zeroCreate projectedMonths
        let t0 =
            if conversion > 0.0<usd> then snd (convertToRoth projected t p) else t
        let sold = Array.zeroCreate projectedMonths
        let gainShare = Array.zeroCreate projectedMonths
        let mutable excess = 0.0<usd>
        let rec go (k: int) (need: float<usd>) (outflows: float<usd>) (refillGains: float<usd>) (tk: TaxState) =
            if k = projectedMonths then
                Ok(need, outflows, refillGains, tk)
            else
                let month = planStart |> Month.addMonths k
                let tg = if k = 0 then tk else snd (growStep projected month tk p)
                acaAfterGrowth[k] <- AcaCap.additiveIncome tg.income
                taxDeferredAfterGrowth[k] <- tg.income.taxDeferredDistributions
                let read = { monthPlan plan month with refillTargets = Some refillTargetsFor }
                match afterGrowth false projected month read tg p with
                | Error e -> Error e
                | Ok(outcome, next) ->
                    let f = outcome.funded
                    excess <-
                        excess
                        + f.funded.reinvested
                        + f.funded.withheld
                        + (outcome.december |> Option.map _.rmdTopUp.total |> Option.defaultValue 0.0<usd>)
                    if bands[k] <> BeforeFiftyNineAndAHalf && f.funded.brokerageProceeds > 0.0<usd> then
                        sold[k] <- f.funded.brokerageProceeds
                        let share = float ((f.funded.shortTermGain + f.funded.longTermGain) / f.funded.brokerageProceeds)
                        gainShare[k] <- min 1.0 (max 0.0 share)
                    let refilled =
                        outcome.december
                        |> Option.bind _.refill
                        |> Option.map (fun placed -> placed.shortTermGain + placed.longTermGain)
                        |> Option.defaultValue 0.0<usd>
                    let unplannedTaxDeferred = max 0.0<usd> (f.funded.taxDeferredDistributions - f.funded.plannedWithdrawalTaken)
                    taxDeferredUnplanned[k] <- unplannedTaxDeferred
                    acaUnplanned[k] <-
                        unplannedTaxDeferred
                        + f.funded.shortTermGain
                        + f.funded.longTermGain
                        + f.funded.rothEarningsWithdrawn
                        + refilled
                    // The year's need: each month's required outflows less what household cash and the HSA paid.
                    let monthNeed = max 0.0<usd> (f.outflows.total - hsaPaid f.funded - f.funded.householdCashUsed)
                    go (k + 1) (need + monthNeed) (outflows + f.outflows.total) (refillGains + refilled) next
        result {
            let! need, outflows, refillGains, tEnd = go 0 0.0<usd> 0.0<usd> 0.0<usd> t0
            let! tax = yearTax projected.settings tEnd
            let acaAtYearEnd = AcaCap.additiveIncome tEnd.income
            let taxDeferredAtYearEnd = tEnd.income.taxDeferredDistributions
            return
                { income = tEnd.income
                  tax = tax
                  // Split between the bands by their months (REQ-MC-9.2, Age bands).
                  needOfMiddleBand = need * float middleMonths / float projectedMonths
                  outflows = outflows
                  brokerageSold = sold
                  brokerageGainShare = gainShare
                  refillGains = refillGains
                  yearEnd = tEnd
                  expectedExcess = excess
                  acaStillPlanned = stillPlanned acaAtYearEnd acaAfterGrowth acaUnplanned
                  taxDeferredStillPlanned = stillPlanned taxDeferredAtYearEnd taxDeferredAfterGrowth taxDeferredUnplanned }
        }

    // ---- the estimate: the year's totals, one calculation per iteration ----

    // What the estimate reads that no plan value changes, computed once for the plan's iterations.
    let computeEstimateBase () =
        let p = scratch.state
        resetFrom s.values p
        let t0 = if conversion > 0.0<usd> then snd (convertToRoth projected t p) else t
        let afterConversion = Array.copy p.values
        let path = overlay.future
        let monthly = Array.zeroCreate projectedMonths
        let rec months (k: int) (outflows: float<usd>) (benchmark: float<usd> list) =
            if k = projectedMonths then
                Ok(outflows, benchmark)
            else
                let month = planStart |> Month.addMonths k
                match income projected month p with
                | Error e -> Error e
                | Ok paid ->
                    match RetirementMonth.outflows projected month PlanValues.nothingPlanned t0 with
                    | Error e -> Error e
                    | Ok out ->
                        monthly[k] <- struct (paid, out, depreciationFor projected month)
                        let benchmark =
                            if out.marketplacePremium > 0.0<usd> then out.marketplacePremium :: benchmark else benchmark
                        months (k + 1) (outflows + out.total) benchmark
        // Income growth in each month after the plan's first, on the balances at the plan's start: the
        // brokerage's yields (a cash holding's positive return) and household cash's return.
        let k1 = min (projectedMonths - 1) 1
        let cashReturn = path.cash[Month.monthsFrom path.firstMonth (planStart |> Month.addMonths k1)]
        let mutable dividends = 0.0<usd>
        let mutable interest = householdCash s * cashReturn
        let mutable brokerage = 0.0<usd>
        let mutable shortTermGain = 0.0<usd>
        let mutable longTermGain = 0.0<usd>
        for slot in 0 .. s.layout.slotCount - 1 do
            if hasLots slot s then
                let v = slotValue slot s
                match s.layout.slotClass[slot] with
                | AssetClassMapping.Stocks -> dividends <- dividends + v * path.stockYield
                | AssetClassMapping.Bonds -> interest <- interest + v * path.bondYield
                | AssetClassMapping.Cash -> interest <- interest + v * max 0.0 cashReturn
                brokerage <- brokerage + v
                let gain = v - slotBasis slot s
                let longTerm = longTermFraction slot s
                shortTermGain <- shortTermGain + gain * (1.0 - longTerm)
                longTermGain <- longTermGain + gain * longTerm
        months 0 0.0<usd> t0.marketplaceBenchmark
        |> Result.map (fun (outflows, benchmark) ->
            {| t0 = t0
               afterConversion = afterConversion
               monthly = monthly
               outflows = outflows
               benchmark = benchmark
               dividendsPerMonth = dividends
               interestPerMonth = interest
               brokerage = brokerage
               shortTermShare = (if brokerage > 0.0<usd> then float (shortTermGain / brokerage) else 0.0)
               longTermShare = (if brokerage > 0.0<usd> then float (longTermGain / brokerage) else 0.0)
               refillAtPeak =
                   Month.monthOfYear lastMonth = 12
                   && overlay.tables.atPeak[Month.monthsFrom overlay.tables.firstMonth lastMonth] |})
    let estimateBase = lazy (computeEstimateBase ())

    let estimate (cap: float<usd> option) (rmds: float<usd>) (plan: Plan) : Result<Projection, MonteCarloError> =
        match estimateBase.Force() with
        | Error e -> Error e
        | Ok b ->
            let p = scratch.state
            let growthMonths = float (projectedMonths - 1)
            let mutable paidIn = 0.0<usd>
            let mutable socialSecurity = 0.0<usd>
            let mutable rent = 0.0<usd>
            let mutable spouseIncome = 0.0<usd>
            let mutable rentalExpenses = 0.0<usd>
            let mutable rentalLoanInterest = 0.0<usd>
            let mutable depreciation = 0.0<usd>
            let mutable refund = 0.0<usd>
            for k in 0 .. projectedMonths - 1 do
                let struct (paid: MonthIncome, out: MonthOutflows, dep: float<usd>) = b.monthly[k]
                let ss = paid.primarySocialSecurity.paid + paid.spouseSocialSecurity.paid
                socialSecurity <- socialSecurity + ss
                rent <- rent + paid.rent
                spouseIncome <- spouseIncome + paid.spouseIncome
                rentalExpenses <- rentalExpenses + out.floor.rentalExpenses
                rentalLoanInterest <- rentalLoanInterest + out.floor.rentalLoanInterest
                depreciation <- depreciation + dep
                refund <- refund - min 0.0<usd> out.carriedIn
                paidIn <- paidIn + ss + paid.rent + paid.spouseIncome
            let dividends = b.dividendsPerMonth * growthMonths
            let interest = b.interestPerMonth * growthMonths
            // The tax estimate is paid in its instalments in the plan's months, which stop at the Horizon.
            let outflows = b.outflows + TaxSettlement.instalment plan.taxEstimate planStart * float projectedMonths
            let need = outflows - paidIn - dividends - interest - householdCash s - refund
            let monthsBefore = projectedMonths - taxDeferredFirstMonths
            let share (count: int) = need * float count / float projectedMonths
            let soldBefore = max 0.0<usd> (share monthsBefore)
            // Each band's share is met first by that band's part of the planned withdrawal.
            let middlePart = middlePartOf plan
            let sixtyFivePart = plan.plannedWithdrawal - middlePart
            let soldMiddle = max 0.0<usd> (share middleMonths - middlePart)
            let soldSixtyFive = max 0.0<usd> (share sixtyFiveMonths - sixtyFivePart)
            let soldAfter = soldMiddle + soldSixtyFive
            let wanted = soldBefore + soldAfter
            let sold = min wanted (max 0.0<usd> b.brokerage)
            let beyond = wanted - sold
            let drawn = plan.plannedWithdrawal + beyond
            let topUp = max 0.0<usd> (rmds - drawn)
            let i = b.t0.income
            let withoutRefill =
                { i with
                    wages = i.wages + spouseIncome
                    taxDeferredDistributions = i.taxDeferredDistributions + drawn + topUp
                    interest = i.interest + interest
                    qualifiedDividends = i.qualifiedDividends + dividends
                    shortTermGains = i.shortTermGains + sold * b.shortTermShare
                    longTermGains = i.longTermGains + sold * b.longTermShare
                    socialSecurityBenefits = i.socialSecurityBenefits + socialSecurity
                    rent = i.rent + rent
                    rentalExpenses = i.rentalExpenses + rentalExpenses
                    rentalLoanInterest = i.rentalLoanInterest + rentalLoanInterest
                    rentalDepreciation = i.rentalDepreciation + depreciation }
            let refillGains =
                if b.refillAtPeak then
                    refillTargetsFor b.t0
                    |> Result.map (fun targets ->
                        let room =
                            cap |> Option.map (fun c -> max 0.0<usd> (c - AcaCap.acaIncomeOf rules b.t0.carriedTax withoutRefill))
                        resetFrom b.afterConversion p
                        let placed = Buckets.refill ctx r.settings.retirementDate december targets room p
                        if placed.sale.IsSome then placed.shortTermGain, placed.longTermGain else 0.0<usd>, 0.0<usd>)
                else
                    Ok(0.0<usd>, 0.0<usd>)
            match refillGains with
            | Error e -> Error e
            | Ok(refillGainsST, refillGainsLT) ->
            let income =
                { withoutRefill with
                    shortTermGains = withoutRefill.shortTermGains + refillGainsST
                    longTermGains = withoutRefill.longTermGains + refillGainsLT }
            let yearEnd = { b.t0 with income = income; marketplaceBenchmark = b.benchmark }
            match yearTax projected.settings yearEnd with
            | Error e -> Error e
            | Ok tax ->
            // The income still planned from each month: each month's own Social Security, rent less the rental's
            // expenses, spouse's income and planned part, every later month's investment income, and the RMD still
            // due in December.
            let middleEach = monthlyPart middlePart middleMonths
            let sixtyFiveEach = monthlyPart sixtyFivePart sixtyFiveMonths
            let acaStill = Array.zeroCreate projectedMonths
            let taxDeferredStill = Array.zeroCreate projectedMonths
            let mutable acaFrom = topUp
            let mutable taxDeferredFrom = topUp
            for k in projectedMonths - 1 .. -1 .. 0 do
                let struct (paid: MonthIncome, out: MonthOutflows, dep: float<usd>) = b.monthly[k]
                let planned =
                    match bands[k] with
                    | BeforeFiftyNineAndAHalf -> 0.0<usd>
                    | FiftyNineAndAHalfToSixtyFive -> middleEach
                    | FromSixtyFive -> sixtyFiveEach
                acaFrom <-
                    acaFrom
                    + paid.primarySocialSecurity.paid
                    + paid.spouseSocialSecurity.paid
                    + paid.rent
                    + paid.spouseIncome
                    - out.floor.rentalExpenses
                    - out.floor.rentalLoanInterest
                    - dep
                    + planned
                taxDeferredFrom <- taxDeferredFrom + planned
                acaStill[k] <- acaFrom
                taxDeferredStill[k] <- taxDeferredFrom
                if k > 0 then acaFrom <- acaFrom + b.dividendsPerMonth + b.interestPerMonth
            let gainShare = min 1.0 (max 0.0 (b.shortTermShare + b.longTermShare))
            // What the brokerage can sell after the months before 59½, shared between the bands as each wanted.
            let soldAfterHeld = min soldAfter (max 0.0<usd> (b.brokerage - soldBefore))
            let heldShare = if soldAfter > 0.0<usd> then float (soldAfterHeld / soldAfter) else 0.0
            let perMonthSold (band: AgeBand) =
                match band with
                | BeforeFiftyNineAndAHalf -> 0.0<usd>
                | FiftyNineAndAHalfToSixtyFive -> monthlyPart (soldMiddle * heldShare) middleMonths
                | FromSixtyFive -> monthlyPart (soldSixtyFive * heldShare) sixtyFiveMonths
            Ok
                { income = income
                  tax = tax
                  needOfMiddleBand = max 0.0<usd> (share middleMonths)
                  outflows = outflows
                  brokerageSold = bands |> Array.map perMonthSold
                  brokerageGainShare = Array.create projectedMonths gainShare
                  refillGains = refillGainsST + refillGainsLT
                  yearEnd = yearEnd
                  // What the planned withdrawal draws beyond the part of the year's need it meets, and the top-up.
                  expectedExcess =
                    max 0.0<usd> (middlePart - max 0.0<usd> (share middleMonths))
                    + max 0.0<usd> (sixtyFivePart - max 0.0<usd> (share sixtyFiveMonths))
                    + topUp
                  acaStillPlanned = acaStill
                  taxDeferredStillPlanned = taxDeferredStill }

    // Before any projection: no tax on the year's income yet.
    let noTax: YearTax =
        { result =
            { rentalNetResult = 0.0<usd>
              rentalIncomeCounted = 0.0<usd>
              passiveLossAllowance = 0.0<usd>
              shortTermGainAsOrdinary = 0.0<usd>
              netCapitalGain = 0.0<usd>
              capitalLossDeducted = 0.0<usd>
              taxableSocialSecurity = 0.0<usd>
              adjustedGrossIncome = 0.0<usd>
              deductions = 0.0<usd>
              taxableIncome = 0.0<usd>
              ordinaryTaxableIncome = 0.0<usd>
              federalIncomeTax = 0.0<usd>
              netInvestmentIncome = 0.0<usd>
              netInvestmentIncomeTax = 0.0<usd>
              additionalTax = 0.0<usd>
              stateTax = 0.0<usd>
              totalTax = 0.0<usd>
              carriedOut = t.carriedTax }
          wagesAloneTax = 0.0<usd>
          lifeTax = 0.0<usd>
          acaIncome = 0.0<usd>
          medicareIncome = 0.0<usd>
          credit = 0.0<usd>
          creditDetail = None }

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
          middleMonths = middleMonths
          plannedWithdrawal = 0.0<usd>
          middleFraction = if taxDeferredFirstMonths = 0 then 0.0 else float middleMonths / float taxDeferredFirstMonths
          taxEstimate = 0.0<usd>
          expectedCredit = 0.0<usd>
          rothConversion = conversion
          requiredMinimumDistributions = rmds
          bracketFill = 0.0<usd>
          expectedRequiredOutflows = 0.0<usd>
          acaCap = cap
          bracketCap = fillNow
          acaStillPlanned = Array.zeroCreate projectedMonths
          taxDeferredStillPlanned = Array.zeroCreate projectedMonths
          projectedIncome = t.income
          projectedTax = noTax
          projectedYearEnd = t
          expectedExcess = 0.0<usd>
          withholdingShare = 0.0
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
        // The refill's gains take what room the year leaves (the refill's room is the cap less the year's income at
        // December's end), so the withdrawal is solved on the year without them.
        let atCap = cap |> Option.map (fun c -> max 0.0<usd> (drawn + stepToCap (c - (m.tax.acaIncome - m.refillGains))))
        let fill =
            match hasFromSixtyFive, bracketTop with
            | true, Some top -> BracketFill.fill rules t.carriedTax without top plan.bracketFill
            | _ -> 0.0<usd>
        // The 59½–65 part: that band's share of the need, within the ACA room. The from-65 part: what fills the bracket
        // beyond it, within the room it leaves (REQ-MC-9.2, Age bands).
        let middleWanted = if hasMiddleBand then max 0.0<usd> m.needOfMiddleBand else 0.0<usd>
        let sixtyFiveWanted = if hasFromSixtyFive then max 0.0<usd> (fill - middleWanted) else 0.0<usd>
        let middle =
            match atCap with
            | Some room -> min middleWanted room
            | None -> middleWanted
        let sixtyFive =
            if not hasFromSixtyFive then 0.0<usd>
            else
                match atCap with
                | Some room -> min (max 0.0<usd> (fill - middle)) (max 0.0<usd> (room - middle))
                | None -> sixtyFiveWanted
        let withinCap = middle + sixtyFive
        let withdrawal = if taxDeferredFirstMonths = 0 then 0.0<usd> else max rmds withinCap
        // A required distribution beyond the parts falls to the from-65 months where the year has them.
        let middleAmount = if hasFromSixtyFive then middle else withdrawal
        let middleFraction =
            if withdrawal > 0.0<usd> then float (middleAmount / withdrawal)
            elif hasMiddleBand && not hasFromSixtyFive then 1.0
            elif hasFromSixtyFive && not hasMiddleBand then 0.0
            else float middleMonths / float (max 1 taxDeferredFirstMonths)
        let acaAtYearEnd = AcaCap.additiveIncome m.income
        // Where the cap holds the planned withdrawal back, the plan takes its year to the cap, so the credit expected
        // is the credit at the cap: solved together with the withdrawal, not on a projection that has not yet reached
        // it (which would step over the credit's cliff and back).
        let capHolds =
            taxDeferredFirstMonths > 0
            && withdrawal = withinCap
            && withinCap > 0.0<usd>
            && (match atCap with
                | Some room -> room < middleWanted + sixtyFiveWanted
                | None -> false)
        // The year the next pass projects is at the cap, unless outflows the cap cannot hold back take it beyond (draws
        // past the order's caps): only a planned withdrawal above the one now solved comes back. So beyond the credit's
        // cliff the credit expected is none, and from no credit the plan reaches the smaller-credit year (design I-9).
        let credit =
            match cap with
            | Some c when capHolds ->
                let expected = max c (m.tax.acaIncome - m.refillGains - max 0.0<usd> (plan.plannedWithdrawal - withdrawal))
                AcaCap.creditAt r m.yearEnd expected
            | _ -> Ok m.tax.credit
        credit
        |> Result.map (fun credit ->
        { plan with
            plannedWithdrawal = withdrawal
            middleFraction = middleFraction
            taxEstimate = max 0.0<usd> m.tax.lifeTax
            expectedCredit = max 0.0<usd> credit
            bracketFill = fill
            // The cap in the month-by-month measure: where that measure and exact ACA income differ (the capital loss
            // and passive loss limits), the difference the projected year shows.
            acaCap = cap |> Option.map (fun c -> c + acaAtYearEnd - m.tax.acaIncome)
            bracketCap =
                match hasFromSixtyFive, bracketTop with
                | true, Some _ -> Some(startTaxDeferred + fill)
                | _ -> None
            expectedRequiredOutflows = m.outflows
            acaStillPlanned = m.acaStillPlanned
            taxDeferredStillPlanned = m.taxDeferredStillPlanned
            projectedIncome = m.income
            projectedTax = m.tax
            projectedYearEnd = m.yearEnd
            expectedExcess = m.expectedExcess })

    result {
        let! cap = AcaCap.capFor r t
        let! rmds = remainingMinimums r t
        let measure =
            match c.policy.planMethod with
            | PlanMethod.Projection -> project
            | PlanMethod.Estimate -> estimate cap rmds
        let step (plan: Plan) = measure plan |> Result.bind (next cap rmds plan)
        let! solved = solver step (initial cap rmds)
        let p = solved.plan
        if p.expectedExcess <= 0.0<usd> then
            return solved
        else
            // One more tax calculation: the projected year without the expected excess and top-up.
            let income = p.projectedYearEnd.income
            let without =
                { p.projectedYearEnd with
                    income =
                        { income with
                            taxDeferredDistributions = max 0.0<usd> (income.taxDeferredDistributions - p.expectedExcess) } }
            let! taxWithout = yearTax projected.settings without
            let share = withholdingShareOf p.projectedTax.lifeTax taxWithout.lifeTax p.expectedExcess
            return { solved with plan = { p with withholdingShare = share } }
    }

/// The Life's solver: solvePaced, paced by the damped withdrawal and relaxed from relaxedFrom and fullyRelaxedFrom.
let planSolver (step: Plan -> Result<Plan, MonteCarloError>) (initial: Plan) : Result<Solved, MonteCarloError> =
    solvePaced damped relaxedFrom fullyRelaxedFrom step initial

/// The plan, solved by iteration as described at makeWith.
let make (scratch: Scratch) (r: Retirement) (path: DeterministicPath.DeterministicPath) (planStart: Month.Month) (t: TaxState) (s: LifeState) =
    makeWith planSolver scratch r path planStart t s

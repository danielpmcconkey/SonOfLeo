module Business.FinancialServices.MonteCarlo.Life

open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.LifeState
open Business.FinancialServices.MonteCarlo.InitialState
open Business.FinancialServices.MonteCarlo.TaxSettlement
open Business.FinancialServices.MonteCarlo.RetirementMonth
open Business.FinancialServices.MonteCarlo.MonthSequence

/// What a Retirement Life is run with besides its starting state and tested pair. path is the expected path of the
/// Assumption Set under test (every plan projects on it) and fundedRatioRates that set's rates for the Funded Ratio.
/// replayWindowEnd, for a historical replay, is the window's last month: the Funded Ratio at the end of the window the
/// Life lived is recorded (at the window's last month, or at the bankrupt month of a replay bankrupt within it), and
/// with stopAtWindowEnd the Life stops there. historyEnds, for a replay whose history ends before the Horizon, is
/// its last month of history: the Life lives no further (its Future runs on only for the rules values and plans of
/// that year). life names the Life.
type RetirementInputs =
    { ctx: Context
      future: Future
      tables: FutureTables
      path: DeterministicPath.DeterministicPath
      fundedRatioRates: FundedRatio.Rates
      retirementDate: Month.Month
      socialSecurityPaid: SocialSecurityPaid
      spouseIncomeCounted: bool
      replayWindowEnd: Month.Month option
      stopAtWindowEnd: bool
      historyEnds: Month.Month option
      life: string }

/// The policy a Retirement Life runs under: the baseline policy, version 1, with its configured parameters.
let policyReference (c: Configuration) : PolicyReference =
    let p = c.policy
    let conversions =
        p.rothConversions
        |> Map.toList
        |> List.map (fun (year, amount) -> $"rothConversion.{year}", float amount)
    { policy = { ModelVersion.baselinePolicy with name = p.name }
      parameters =
        [ "cashBucketYears", p.cashBucketYears
          "bondBucketYears", p.bondBucketYears
          "acaCapMargin", float p.acaCapMargin
          "bracketFillTopRate", p.bracketFillTopRate
          "rollRothEmployerPlanAtRetirement", (if p.rollRothEmployerPlanAtRetirement then 1.0 else 0.0)
          $"annualPlanMethod.{planMethodName p.planMethod}", 1.0 ]
        @ conversions }

/// The steps a month took, in the order it took them.
type LifeStep =
    | GrowthStep
    | RolloverStep
    | ArrangementStep
    | PlanStep
    | RothConversionStep
    | FundingStep
    | RmdTopUpStep
    | RefillStep
    | SettlementStep

/// One month of a traced Life.
type MonthRecord =
    { month: Month.Month
      steps: LifeStep list
      growth: Growth
      rollover: Rollover.RothRollover option
      arrangement: Buckets.Placement option
      plan: AnnualPlan.Plan option
      conversion: RothConversion.ConversionResult option
      outcome: MonthOutcome
      fundedRatio: FundedRatio.Value
      forcedEquitySale: ForcedEquitySale option
      bankrupt: bool
      taxState: TaxState }

type Traced =
    { outcome: RetirementOutcome
      rescaling: Rescale.Rescaling option
      months: MonthRecord list }

/// The Life's start at the Retirement Date, in place: the tested pair rescaled into the state (not for an Unrescaled
/// Life), and every grant still outstanding forfeited, since the primary Person does not work from the Retirement Date.
let start (inputs: RetirementInputs) (pair: TestedPair) (s: LifeState) : Result<Rescale.Rescaling option, MonteCarloError> =
    let rescaling =
        match pair with
        | Unrescaled -> Ok None
        | Pair(available, locked) ->
            let inflation = WorkingLife.inflationAt inputs.tables inputs.retirementDate
            Rescale.forRetirement inputs.ctx inputs.retirementDate inflation available locked s |> Result.map Some
    for g in 0 .. s.layout.grantCount - 1 do
        setGrantValue g 0.0<usd> s
    rescaling

/// The Life's last month: the Horizon's, or the Future's (or history's) last when it runs out first, or the replay window's end
/// when the Life stops there.
let lastMonth (inputs: RetirementInputs) : Month.Month =
    let horizon = inputs.ctx.runTables.lastMonth
    let futureEnd = inputs.future.firstMonth |> Month.addMonths (inputs.future.months - 1)
    let last = if futureEnd < horizon then futureEnd else horizon
    let last =
        match inputs.historyEnds with
        | Some ends when ends < last -> ends
        | _ -> last
    match inputs.replayWindowEnd with
    | Some window when inputs.stopAtWindowEnd && window < last -> window
    | _ -> last

let private bankruptIn (o: MonthOutcome) : bool =
    o.funded.funded.bankrupt || (o.settlement |> Option.exists _.bankrupt)

let private equityTraded (o: MonthOutcome) : float<usd> * float<usd> =
    let f = o.funded.funded
    match o.settlement |> Option.bind _.funded with
    | Some settled -> f.forcedStocksSold + settled.forcedStocksSold, 0.0<usd>
    | None -> f.forcedStocksSold, 0.0<usd>

let private portfolio (s: LifeState) : float<usd> =
    let mutable total = householdCash s
    for slot in 0 .. s.layout.slotCount - 1 do
        total <- total + slotValue slot s
    total

// The Life from its started state, month by month from the Retirement Date to its last month or until bankrupt.
let private live
    (makePlanWith: AnnualPlan.Scratch -> Retirement -> DeterministicPath.DeterministicPath -> Month.Month -> TaxState -> LifeState -> Result<AnnualPlan.Solved, MonteCarloError>)
    (inputs: RetirementInputs) (trace: bool) (s: LifeState) : Result<RetirementOutcome * MonthRecord list, MonteCarloError> =
    let ctx = inputs.ctx
    let c = configuration ctx.household
    let tables = inputs.tables
    let m0 = inputs.retirementDate
    let last = lastMonth inputs
    let horizon = ctx.runTables.lastMonth
    let t0 = TaxSettlement.start ctx m0 s
    let fundedRatioAt
        (annuities: FundedRatio.Annuities)
        (month: Month.Month)
        (health: FundedRatio.PersonHealthLevel)
        (levels: FundedRatio.SocialSecurityLevel list)
        =
        // Both Persons' healthcare levels are the household's in the month; the schedule decides who pays which.
        let health = [ health; health ]
        let levels: FundedRatio.Levels =
            { prices = WorkingLife.inflationThrough tables month
              healthcare = health
              socialSecurity = levels }
        FundedRatio.compute annuities month levels (FundedRatio.assets c.test.withdrawalTaxRate s)
    result {
        let! schedule = FundedRatio.scheduleFor ctx m0 inputs.socialSecurityPaid
        let annuities = FundedRatio.annuities inputs.fundedRatioRates schedule
        let! r =
            RetirementMonth.prepare ctx inputs.future tables m0 inputs.socialSecurityPaid inputs.spouseIncomeCounted s
        let scratch = AnnualPlan.scratchFor r s
        let records = ResizeArray<MonthRecord>()
        let sales = ResizeArray<ForcedEquitySale>()
        let yearEnds = ResizeArray<YearEndRecord>()
        let lowest = ref FundedRatio.FullyFunded
        let lowestMonth = ref m0
        let belowMinimum = ref false
        let windowRatio: float option ref = ref None
        let lastRatio = ref FundedRatio.FullyFunded
        let bankruptcy: Bankruptcy option ref = ref None
        let plans = ref 0
        let unsettledPlans = ref 0
        // Social Security's levels change only with the month's year and its cost-of-living increases (December),
        // once every primary insurance amount is fixed; before then, every month.
        let! levelsFixedFrom = FundedRatio.levelsFixedFrom r
        let levels: ((int * bool * int) * FundedRatio.SocialSecurityLevel list) option ref = ref None
        let levelsFor (month: Month.Month) =
            let key =
                Month.year month, Month.monthOfYear month = 12, (if month < levelsFixedFrom then Month.monthsFrom m0 month else -1)
            match levels.Value with
            | Some(k, l) when k = key -> Ok l
            | _ ->
                FundedRatio.socialSecurityLevels r inputs.fundedRatioRates month
                |> Result.map (fun l ->
                    levels.Value <- Some(key, l)
                    l)

        // One month: growth, then in the Retirement Date's month the rollover and arrangement, the year's plan where
        // one is made, its Roth conversion, and the rest of the month.
        let monthOf (month: Month.Month) (plan: AnnualPlan.Plan option) (t: TaxState) =
            let g, t = growStep r month t s
            let rollover, arrangement, t =
                if month = m0 then
                    let rolled = Rollover.rollRothEmployerPlan ctx s
                    match Buckets.arrangementTargets r t, AcaCap.roomBeforePlan r t with
                    | Ok targets, Ok room ->
                        let placed = Buckets.arrange ctx m0 targets room s
                        rolled, Ok(Some placed), Buckets.recordPlacement placed t
                    | Error e, _
                    | _, Error e -> rolled, Error e, t
                else
                    None, Ok None, t
            result {
                let! arrangement = arrangement
                let makesPlan = month = m0 || Month.monthOfYear month = 1
                // made is whether the month made a plan, and if so whether it settled.
                let! plan, made =
                    let makePlan () =
                        makePlanWith scratch r inputs.path month t s |> Result.map (fun p -> p.plan, Some p.settled)
                    if makesPlan then
                        makePlan ()
                    else
                        match plan with
                        | Some p -> Ok(p, None)
                        | None -> makePlan ()
                let conversion, t =
                    if made.IsSome && plan.rothConversion > 0.0<usd> then
                        let converted, t = convertToRoth r t s
                        Some converted, t
                    else
                        None, t
                let! outcome, next = afterGrowth true r month (AnnualPlan.monthPlan plan month) t s
                return g, rollover, arrangement, plan, made, conversion, { outcome with growth = Some g }, next
            }

        let rec step (month: Month.Month) (plan: AnnualPlan.Plan option) (t: TaxState) : Result<unit, MonteCarloError> =
            if month > last then
                Ok()
            else
                match
                    monthOf month plan t
                    |> Result.bind (fun m -> levelsFor month |> Result.map (fun l -> m, l))
                    |> Result.bind (fun (m, l) -> FundedRatio.personHealthLevel r month |> Result.map (fun h -> m, l, h))
                with
                | Error e -> Error e
                | Ok((g, rollover, arrangement, plan, made, conversion, outcome, next), ssLevels, health) ->
                    match made with
                    | Some settled ->
                        plans.Value <- plans.Value + 1
                        if not settled then
                            unsettledPlans.Value <- unsettledPlans.Value + 1
                    | None -> ()
                    let ratio = fundedRatioAt annuities month health ssLevels
                    let i = Month.monthsFrom tables.firstMonth month
                    let sold, bought = equityTraded outcome
                    let sale =
                        ForcedEquitySale.judge
                            c.test.drawdownDepth
                            m0
                            month
                            tables.stockIndex[i]
                            tables.equityPeak[i]
                            sold
                            bought
                    sale |> Option.iter sales.Add
                    if FundedRatio.toFloat ratio < FundedRatio.toFloat lowest.Value then
                        lowest.Value <- ratio
                        lowestMonth.Value <- month
                    if FundedRatio.toFloat ratio < c.test.fundedRatioMinimum then
                        belowMinimum.Value <- true
                    lastRatio.Value <- ratio
                    if Some month = inputs.replayWindowEnd then
                        windowRatio.Value <- Some(FundedRatio.toFloat ratio)
                    match outcome.settlement with
                    | Some settled ->
                        yearEnds.Add
                            { year = Month.year month
                              portfolio = portfolio s
                              countableWealth = countableWealth s
                              cumulativeInflation = tables.cumulativeInflation[i + 1]
                              taxes = settled.closing.taxesPaid
                              healthcare = settled.closing.healthcare
                              premiumTaxCredit = settled.actual.credit }
                    | None -> ()
                    let bankrupt = bankruptIn outcome
                    if bankrupt then
                        bankruptcy.Value <-
                            Some
                                { month = month
                                  yearsShort = YearsShort.compute month horizon }
                    if trace then
                        let december =
                            match outcome.december with
                            | Some d -> RmdTopUpStep :: (if d.refill.IsSome then [ RefillStep ] else [])
                            | None -> []
                        records.Add
                            { month = month
                              steps =
                                [ yield GrowthStep
                                  if month = m0 then
                                      if rollover.IsSome then yield RolloverStep
                                      yield ArrangementStep
                                  if made.IsSome then yield PlanStep
                                  if conversion.IsSome then yield RothConversionStep
                                  yield FundingStep
                                  yield! december
                                  if outcome.settlement.IsSome then yield SettlementStep ]
                              growth = g
                              rollover = rollover
                              arrangement = arrangement
                              plan = (if made.IsSome then Some plan else None)
                              conversion = conversion
                              outcome = outcome
                              fundedRatio = ratio
                              forcedEquitySale = sale
                              bankrupt = bankrupt
                              taxState = next }
                    if bankrupt then Ok() else step (month |> Month.addMonths 1) (Some plan) next

        do! step m0 None t0
        let bankruptcy = bankruptcy.Value
        let lowest = lowest.Value
        let outcome =
            { policy = policyReference c
              bankruptcy = bankruptcy
              forcedEquitySales = List.ofSeq sales
              lowestFundedRatio = FundedRatio.toFloat lowest
              lowestFundedRatioMonth = lowestMonth.Value
              stressFree = bankruptcy.IsNone && sales.Count = 0 && not belowMinimum.Value
              yearEnds = List.ofSeq yearEnds
              replayWindow =
                inputs.replayWindowEnd
                |> Option.bind (fun windowEnd ->
                    windowRatio.Value
                    |> Option.orElse (if bankruptcy.IsSome then Some(FundedRatio.toFloat lastRatio.Value) else None)
                    |> Option.map (fun ratio ->
                        { windowEnd = windowEnd
                          fundedRatioAtEndOfLivedWindow = ratio }))
              plans = plans.Value
              unsettledPlans = unsettledPlans.Value }
        return outcome, List.ofSeq records
    }

/// A Retirement Life on the state given, which is reset from the snapshot first (the Projection Life's state at the
/// Retirement Date): one state may serve Life after Life, since every field is overwritten.
let runRetirementOn (s: LifeState) (inputs: RetirementInputs) (snapshot: float[]) (pair: TestedPair) : Result<RetirementOutcome, MonteCarloError> =
    resetFrom snapshot s
    start inputs pair s |> Result.bind (fun _ -> live AnnualPlan.make inputs false s |> Result.map fst)

/// A Retirement Life from the Projection Life's state at the Retirement Date: rescaled to the
/// tested pair (or not, for Unrescaled), lived from the Retirement Date to the Horizon or until bankrupt, its outcome
/// recorded with the policy it ran under.
let runRetirement (inputs: RetirementInputs) (snapshot: float[]) (pair: TestedPair) : Result<RetirementOutcome, MonteCarloError> =
    runRetirementOn (LifeState.create inputs.ctx.layout) inputs snapshot pair

/// traceRetirement with each plan solved by the solver given for its first month, through the plan's real step: the
/// seam for a test that drives one year's plan to the iteration limit.
let traceRetirementWith
    (solverFor: Month.Month -> (AnnualPlan.Plan -> Result<AnnualPlan.Plan, MonteCarloError>) -> AnnualPlan.Plan -> Result<AnnualPlan.Solved, MonteCarloError>)
    (inputs: RetirementInputs)
    (snapshot: float[])
    (pair: TestedPair)
    : Result<Traced, MonteCarloError> =
    let s = LifeState.ofSnapshot inputs.ctx.layout snapshot
    let makePlan scratch r path (month: Month.Month) t s = AnnualPlan.makeWith (solverFor month) scratch r path month t s
    result {
        let! rescaling = start inputs pair s
        let! outcome, months = live makePlan inputs true s
        return
            { outcome = outcome
              rescaling = rescaling
              months = months }
    }

/// runRetirement with every month's record kept: the steps in their order, each step's result, the plan where one was
/// made, the month's Funded Ratio and any Forced Equity Sale.
let traceRetirement (inputs: RetirementInputs) (snapshot: float[]) (pair: TestedPair) : Result<Traced, MonteCarloError> =
    traceRetirementWith (fun _ -> AnnualPlan.planSolver) inputs snapshot pair

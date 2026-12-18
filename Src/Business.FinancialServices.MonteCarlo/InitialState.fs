module Business.FinancialServices.MonteCarlo.InitialState

open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.RulesProjection
open Business.FinancialServices.MonteCarlo.StartState
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.RunTables
open Business.FinancialServices.MonteCarlo.LifeState

// An account's own configured contributions (the brokerage's members each have theirs), and whose age sets an HSA's
// limit.
type AccountContributions =
    { account: int
      configuration: AccountConfig
      holder: PersonRole option }

// Built once per Run from the validated configuration, Start State and rules data.
type Context =
    { household: HouseholdConfig
      rules: RulesData
      settings: ProjectionSettings
      runTables: RunTables
      layout: Layout
      grants: Grants.GrantSlot[]
      limitRows: Deferrals.LimitRows
      wageBaseRow: int
      election: Deferrals.Election
      planAccount: int
      rothPlanAccount: int option
      targetMix: TargetMix[]
      positionSlots: int[][]
      contributions: AccountContributions list }

let private entryOf (tables: RunTables) (accountName: string) : int option =
    tables.accounts |> Array.tryFind (fun a -> a.memberAccounts |> List.contains accountName) |> Option.map _.index

let private classOrder (c: AssetClass) =
    match c with
    | Stocks -> 0
    | Bonds -> 1
    | Cash -> 2

let mixWeight (mix: TargetMix) (c: AssetClass) : float =
    match c with
    | Stocks -> mix.stocks
    | Bonds -> mix.bonds
    | Cash -> mix.cash

/// The slot that new money of the class buys in the account.
let positionSlot (ctx: Context) (account: int) (c: AssetClass) : int = ctx.positionSlots[account][classOrder c]

let prepare (household: HouseholdConfig) (rules: RulesData) (settings: ProjectionSettings) : Result<Context, MonteCarloError> =
    let c = configuration household
    let tables = RunTables.build household
    let asOf = household |> startState |> StartState.asOf
    let grants = Grants.schedule asOf (searchEnd household) c.employment.grants
    let layout =
        Layout.create tables grants.Length (Month.year (firstMonth household)) (Month.year (searchEnd household))
    let plan = c.employment.employerPlan
    let mixes =
        tables.accounts
        |> Array.map (fun e ->
            accounts household
            |> List.find (fun a -> a.accountName = List.head e.memberAccounts)
            |> _.configuration.targetMix)
    result {
        let! limitRows = Deferrals.prepare rules
        let! wageBaseRow = rules |> RulesData.indexOf EarningsRecord.wageBaseRow
        let planAccount = entryOf tables plan.account |> Option.defaultValue -1
        return
            { household = household
              rules = rules
              settings = settings
              runTables = tables
              layout = layout
              grants = grants
              limitRows = limitRows
              wageBaseRow = wageBaseRow
              election = Deferrals.election plan
              planAccount = planAccount
              rothPlanAccount = plan.rothAccount |> Option.bind (entryOf tables)
              targetMix = mixes
              positionSlots =
                tables.accounts
                |> Array.map (fun e -> AssetClass.all |> List.map (Layout.positionSlot tables e.index) |> Array.ofList)
              contributions =
                accounts household
                |> List.choose (fun a ->
                    entryOf tables a.accountName
                    |> Option.map (fun i ->
                        { account = i
                          configuration = a.configuration
                          holder =
                            match a.owner with
                            | OwnedBy role -> Some role
                            | Household -> None })) }
    }

let private today (x: float<usdToday>) : float<usd> = x * 1.0<usd/usdToday>

let private placeStartLine (ctx: Context) (state: LifeState) (slot: int) (line: Line) =
    let asOf = ctx.household |> startState |> StartState.asOf
    let asOfMonth = Month.ofDate asOf
    setSlotValue slot (today line.marketValue) state
    setSlotBasis slot (line.reportedCostBasis |> Option.map today |> Option.defaultValue 0.0<usd>) state
    let lots = lotsForHoldingPeriod asOf line
    let total = lots |> List.sumBy _.quantity
    let shares =
        if total > 0.0 then
            lots |> List.map (fun l -> Ages.firstMonthOnOrAfter l.longTermFrom, l.quantity / total)
        else
            [ Ages.firstMonthOnOrAfter (asOf.PlusMonths 12), 1.0 ]
    for longTermFrom, fraction in shares do
        if longTermFrom <= asOfMonth then
            setLongTermFraction slot (longTermFraction slot state + fraction) state
        else
            setPendingFraction slot longTermFrom (pendingFraction slot longTermFrom state + fraction) state

let private placeHoldings (ctx: Context) (state: LifeState) =
    let household = accounts ctx.household
    for slot in ctx.runTables.slots do
        match slot.source with
        | StartLine(accountName, securityName) ->
            household
            |> List.find (fun a -> a.accountName = accountName)
            |> _.lines
            |> List.tryFind (fun l -> l.line.securityName = securityName)
            |> Option.iter (fun l -> placeStartLine ctx state slot.index l.line)
        | ClassPosition ->
            let entry = ctx.runTables.accounts[slot.account]
            let value =
                household
                |> List.filter (fun a -> entry.memberAccounts |> List.contains a.accountName)
                |> List.collect _.lines
                |> List.filter (fun l -> l.assetClass = slot.assetClass)
                |> List.sumBy (fun l -> today l.line.marketValue)
            setSlotValue slot.index value state
        | NewMoney -> ()

/// The HSA's employee and employer parts for a month under the limit-less-employer contribution.
let hsaForMonth
    (ctx: Context)
    (rulesYear: RulesYear)
    (holder: PersonRole option)
    (employerAnnualToday: float<usdToday>)
    (inflation: float<usd/usdToday>)
    : Result<Deferrals.HsaMonth, MonteCarloError> =
    let birthdate = ctx.household |> person (holder |> Option.defaultValue Primary) |> _.birthdate
    let coverage = (configuration ctx.household).healthcare.hsaCoverage
    Deferrals.hsaLimitFor ctx.limitRows ctx.rules coverage birthdate rulesYear
    |> Result.map (fun limit -> Deferrals.hsaForMonth limit (employerAnnualToday * inflation))

// The as-of year before the as-of month, as if paid at the configured salary and bonus: only the accumulators move.
let private accumulateBeforeAsOf (ctx: Context) (asOfRules: RulesYear) (state: LifeState) : Result<unit, MonteCarloError> =
    let c = configuration ctx.household
    let e = c.employment
    let asOfMonth = firstMonth ctx.household
    let year = Month.year asOfMonth
    let primaryBirthdate = (primary ctx.household).birthdate
    let priorYearWages =
        Schedules.baseSalaryForYear e.baseSalary (year - 1)
        + (e.bonus |> Option.map (fun b -> Schedules.bonusForYear e.baseSalary b (year - 1)) |> Option.defaultValue 0.0<usd>)
    resetAccumulators year state
    setPriorYearWages priorYearWages state
    let hsaAccounts =
        ctx.contributions
        |> List.choose (fun a ->
            match a.configuration.hsaContribution with
            | Some(LimitLessEmployer employer) -> Some(a.holder, employer)
            | None -> None)
    let hsaMonthly =
        ctx.contributions
        |> List.filter (fun a -> ctx.runTables.accounts[a.account].kind = Hsa)
        |> List.choose _.configuration.monthlyContribution
        |> List.sumBy (fun m -> today m.amountToday)
    let rec months (m: int) (allowanceLeft: float<usd>) =
        if m >= Month.monthOfYear asOfMonth then
            Ok()
        else
            let month = Month.create year m
            let salary = Schedules.baseSalaryForMonth e.baseSalary month
            let bonus =
                match e.bonus with
                | Some b when b.paidMonth = m -> Schedules.bonusForYear e.baseSalary b year
                | _ -> 0.0<usd>
            result {
                let! limits = Deferrals.limitsFor ctx.limitRows ctx.rules primaryBirthdate asOfRules
                let d = Deferrals.forMonth ctx.election limits priorYearWages (employeeContributions state) salary bonus
                addBaseSalaryPaid salary state
                addBonusPaid bonus state
                addPretaxDeferrals (d.salaryPretax + d.bonusPretax) state
                addRothDeferrals (d.salaryRoth + d.bonusRoth) state
                setEmployeeContributions d.contributedThisYear state
                let! hsa =
                    hsaAccounts
                    |> List.map (fun (holder, employer) -> hsaForMonth ctx asOfRules holder employer 1.0<usd/usdToday>)
                    |> Deferrals.sequence
                addHsaEmployeeContributions (hsaMonthly + (hsa |> List.sumBy _.employee)) state
                let proceeds = Proceeds.netAfterAllowance e.takeHomeRate allowanceLeft bonus (d.bonusPretax + d.bonusRoth)
                addNetProceeds proceeds.net state
                addAllowanceKept proceeds.keptBack state
                return! months (m + 1) proceeds.allowanceLeft
            }
    months 1 (Proceeds.allowanceForYear e.spendingAllowanceToday 1.0<usd/usdToday>)

/// The Life's state at the start of the as-of month: the Start State's holdings, household cash and Roth bases, the
/// outstanding grants, and the as-of year's working-life accumulators. asOfRules is the as-of year's rules values.
let create (ctx: Context) (asOfRules: RulesYear) : Result<LifeState, MonteCarloError> =
    let state = LifeState.create ctx.layout
    let c = configuration ctx.household
    setLotsMergedThrough (firstMonth ctx.household) state
    placeHoldings ctx state
    setHouseholdCash (today (householdCashAtStart ctx.household)) state
    for entry in ctx.runTables.accounts do
        if entry.kind = RothIra || entry.kind = RothEmployerPlan then
            accounts ctx.household
            |> List.filter (fun a -> entry.memberAccounts |> List.contains a.accountName)
            |> List.sumBy (fun a -> today a.contributionBasis)
            |> fun basis -> setContributionBasis entry.index basis state
    setHsaUnreimbursed c.carriedFromWorkingLife.hsaUnreimbursedExpenses state
    ctx.grants
    |> Array.iteri (fun i g ->
        if g.grantMonth.IsNone then
            setGrantValue i g.grantValue state
            setGrantReferenceIndex i 1.0 state)
    accumulateBeforeAsOf ctx asOfRules state |> Result.map (fun () -> state)

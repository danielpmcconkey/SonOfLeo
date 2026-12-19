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
      contributions: AccountContributions list
      // The rules data's rule-of-55 age, read once for the Run.
      ruleOf55Age: int
      // Fixed for the Run: each account's facts for availability (ProjectionLife.accountFacts), the month each
      // account's owner reaches 59½, the year the primary Person turns the rule-of-55 age, the tax-deferred and HSA
      // accounts in index order, and the rules data's Roth conversion years as read (an error is the funding's).
      // taxDeferredByKindAndOwner holds the tax-deferred accounts by (employer plans first, the older owner first,
      // index) and rothByKindAndOwner the Roth accounts by (Roth IRAs first, the older owner first, index), each by
      // its facts' kind: the orders' keys before the balance.
      accountFacts: Availability.AccountFacts[]
      fiftyNineAndAHalf: Month.Month[]
      ruleOf55Year: int
      taxDeferredAccounts: int list
      hsaAccounts: int list
      rothConversionYears: Result<float, MonteCarloError>
      taxDeferredByKindAndOwner: int[]
      rothByKindAndOwner: int[]
      // The months the primary Person reaches 59½ and 65 (Ages.firstMonthAtAge): the age bands' bounds.
      primaryFiftyNineAndAHalf: Month.Month
      primarySixtyFive: Month.Month }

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

/// An account's facts for availability. Under a policy that rolls the Roth employer plan into the Roth IRA at the
/// Retirement Date, that plan is judged as the Roth IRA it becomes.
let private factsOf (household: HouseholdConfig) (entry: AccountEntry) : Availability.AccountFacts =
    let ownerBirthdate =
        match entry.owner with
        | OwnedBy role -> (person role household).birthdate
        | Household -> (primary household).birthdate
    let rolled = (configuration household).policy.rollRothEmployerPlanAtRetirement
    { kind = if entry.kind = RothEmployerPlan && rolled then RothIra else entry.kind
      ownerBirthdate = ownerBirthdate
      isPrimarysLastEmployerPlan = entry.isPrimarysLastEmployerPlan
      permitsPartialWithdrawalsAfterSeparation = entry.permitsPartialWithdrawalsAfterSeparation }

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
        let! ruleOf55Age = rules |> RulesProjection.lastSetValue TaxForYear.TaxRowIds.ruleOf55Age
        do! SocialSecurity.dataCoverage rules "primary" (primary household).birthdate
        do! SocialSecurity.dataCoverage rules "spouse" (spouse household).birthdate
        let planAccount = entryOf tables plan.account |> Option.defaultValue -1
        let facts = tables.accounts |> Array.map (factsOf household)
        let ruleOf55Age = int (System.Math.Round ruleOf55Age)
        let accountsOf (kind: AccountKind -> bool) =
            tables.accounts |> Array.filter (fun a -> kind a.kind) |> Array.map _.index |> List.ofArray
        // The accounts whose facts' kind ranks (Some rank), by (rank, the older owner first, index).
        let byKindAndOwner (rank: AccountKind -> int option) =
            facts
            |> Array.indexed
            |> Array.choose (fun (i, f) -> rank f.kind |> Option.map (fun k -> struct (k, f.ownerBirthdate, i)))
            |> Array.sortWith (fun (struct (kindA, ownerA, a)) (struct (kindB, ownerB, b)) ->
                if kindA <> kindB then compare kindA kindB
                else
                    let byOwner = (ownerA: NodaTime.LocalDate).CompareTo ownerB
                    if byOwner <> 0 then byOwner else compare a b)
            |> Array.map (fun (struct (_, _, i)) -> i)
        return
            { household = household
              rules = rules
              settings = settings
              runTables = tables
              layout = layout
              grants = grants
              limitRows = limitRows
              wageBaseRow = wageBaseRow
              ruleOf55Age = ruleOf55Age
              accountFacts = facts
              fiftyNineAndAHalf = facts |> Array.map (fun f -> Ages.firstMonthAtAge f.ownerBirthdate 59 6)
              ruleOf55Year = Ages.yearTurning (primary household).birthdate ruleOf55Age
              taxDeferredAccounts = accountsOf AccountKind.isTaxDeferred
              hsaAccounts = accountsOf (fun k -> k = Hsa)
              rothConversionYears = RulesProjection.lastSetValue TaxForYear.TaxRowIds.rothConversionYears rules
              taxDeferredByKindAndOwner =
                byKindAndOwner (fun k ->
                    if not (AccountKind.isTaxDeferred k) then None
                    elif k = EmployerPlan then Some 0
                    else Some 1)
              primaryFiftyNineAndAHalf = Ages.firstMonthAtAge (primary household).birthdate 59 6
              primarySixtyFive = Ages.firstMonthAtAge (primary household).birthdate 65 0
              rothByKindAndOwner =
                byKindAndOwner (fun k ->
                    match k with
                    | RothIra -> Some 0
                    | RothEmployerPlan -> Some 1
                    | _ -> None)
              election = Deferrals.election plan
              planAccount = planAccount
              rothPlanAccount = plan.rothAccount |> Option.bind (entryOf tables)
              targetMix = mixes
              positionSlots =
                tables.accounts
                |> Array.map (fun e -> AssetClass.all |> List.map (Layout.newMoneySlot tables e.index) |> Array.ofList)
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

/// Consumer prices at the start of a month before the as-of month, relative to the as-of month's start: the as-of
/// inflation rate, discounted back month by month.
let pricesBeforeAsOf (ctx: Context) (monthsBack: int) : float<usd/usdToday> =
    let monthly = DeterministicMath.twelfthRoot (1.0 + (configuration ctx.household).economy.inflationAtAsOf)
    1.0 / DeterministicMath.intPow monthly monthsBack * 1.0<usd/usdToday>

/// The HSA's employee and employer parts for a month under the limit-less-employer contribution. The employer's
/// annual amount is indexed once for the year (yearIndex), so every month of a year pays the same parts.
let hsaForMonth
    (ctx: Context)
    (rulesYear: RulesYear)
    (holder: PersonRole option)
    (employerAnnualToday: float<usdToday>)
    (yearIndex: float<usd/usdToday>)
    : Result<Deferrals.HsaMonth, MonteCarloError> =
    let birthdate = ctx.household |> person (holder |> Option.defaultValue Primary) |> _.birthdate
    let coverage = (configuration ctx.household).healthcare.hsaCoverage
    Deferrals.hsaLimitFor ctx.limitRows ctx.rules coverage birthdate rulesYear
    |> Result.map (fun limit -> Deferrals.hsaForMonth limit (employerAnnualToday * yearIndex))

/// Whether an account's contributions are the primary Person's own HSA contributions, which reduce their wages.
let isPrimarysHsa (ctx: Context) (a: AccountContributions) : bool =
    ctx.runTables.accounts[a.account].kind = Hsa && a.holder = Some Primary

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
    let primarysHsas = ctx.contributions |> List.filter (isPrimarysHsa ctx)
    let hsaAccounts =
        primarysHsas
        |> List.choose (fun a ->
            match a.configuration.hsaContribution with
            | Some(LimitLessEmployer employer) -> Some(a.holder, employer)
            | None -> None)
    let hsaMonthly =
        primarysHsas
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
                    |> sequenceResults
                addHsaEmployeeContributions (hsaMonthly + (hsa |> List.sumBy _.employee)) state
                let proceeds = Proceeds.netAfterAllowance e.takeHomeRate allowanceLeft bonus (d.bonusPretax + d.bonusRoth)
                addNetProceeds proceeds.net state
                addAllowanceKept proceeds.keptBack state
                return! months (m + 1) proceeds.allowanceLeft
            }
    months 1 (Proceeds.allowanceForYear e.spendingAllowanceToday (pricesBeforeAsOf ctx (Month.monthOfYear asOfMonth - 1)))

/// The Life's state at the start of the as-of month: the Start State's holdings, household cash and Roth bases, the
/// outstanding grants, the annual employer contribution earned in the year before the as-of year when its paid month
/// is not yet past, and the as-of year's working-life accumulators. asOfRules is the as-of year's rules values.
let create (ctx: Context) (asOfRules: RulesYear) : Result<LifeState, MonteCarloError> =
    let state = LifeState.create ctx.layout
    let c = configuration ctx.household
    let asOfMonth = firstMonth ctx.household
    let priorYear = Month.year asOfMonth - 1
    match c.employment.employerPlan.annualEmployerContribution with
    | Some a when AnnualEmployerContribution.paidMonth a priorYear >= asOfMonth ->
        let amount =
            AnnualEmployerContribution.forYear
                a
                (primary ctx.household).birthdate
                c.employment.serviceStart
                (Schedules.baseSalaryForYear c.employment.baseSalary priorYear)
                priorYear
        setEmployerContributionOwed amount (AnnualEmployerContribution.paidMonth a priorYear) state
    | _ -> ()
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
    // The Start State's balances stand in for the as-of year's prior December 31 balances.
    recordDecember31Balances state
    ctx.grants
    |> Array.iteri (fun i g ->
        if g.grantMonth.IsNone then
            setGrantValue i g.grantValue state
            setGrantReferenceIndex i 1.0 state)
    accumulateBeforeAsOf ctx asOfRules state |> Result.map (fun () -> state)

module Business.FinancialServices.MonteCarlo.Buckets

open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.RunTables
open Business.FinancialServices.MonteCarlo.LifeState
open Business.FinancialServices.MonteCarlo.InitialState
open Business.FinancialServices.MonteCarlo.Funding
open Business.FinancialServices.MonteCarlo.TaxSettlement
open Business.FinancialServices.MonteCarlo.RetirementMonth

// ---------------------------------------------------------------------------------------------------------------------
// The year's need and the targets
// ---------------------------------------------------------------------------------------------------------------------

/// The year's Net Need, twelve months from `fromMonth`, at the Life's levels in `levelMonth` with no further
/// inflation: the Floor Lines charged in each month (price-indexed lines at levelMonth's prices), each Person's
/// healthcare at full premium with no premium tax credit (marketplace or Medicare as each month's coverage has it,
/// rated by the Person's age in that month, at levelMonth's medical growth and rules year) and out-of-pocket; less the
/// rent and Social Security scheduled in those months and, in its sensitivity, the spouse's income, each at
/// levelMonth's level. Lump Sums are not part of it. Never negative.
let netNeed (r: Retirement) (levelMonth: Month.Month) (fromMonth: Month.Month) (t: TaxState) : Result<float<usd>, MonteCarloError> =
    let ctx = r.settings.ctx
    let tables = r.settings.tables
    let runTables = ctx.runTables
    let retirementDate = r.settings.retirementDate
    let h = (configuration ctx.household).healthcare
    let prices = WorkingLife.inflationThrough tables levelMonth
    let growth = medicalGrowthAt ctx tables levelMonth
    let levelYear = Month.year levelMonth
    let lastLevelMonth = Month.create levelYear 12
    let persons = [ primary ctx.household; spouse ctx.household ]
    let curve = (RulesData.tables ctx.rules).ageCurve
    let medicareIncome = medicareIncomeOf ctx retirementDate t
    // A benefit at the level month's level: as scheduled in the level month's year; in a later month, the level the
    // Person's benefit has at the level year's end when it is being paid by then, otherwise its first amount.
    let socialSecurityAt (person: SocialSecurity.Entitlement) (worker: SocialSecurity.Entitlement) (month: Month.Month) =
        let scheduled (m: Month.Month) = SocialSecurity.scheduledBenefit ctx.rules r.settings.valueOf person worker m
        result {
            let! now = scheduled month
            if now <= 0.0<usd> || Month.year month = levelYear then
                return now
            else
                let! atYearEnd = scheduled lastLevelMonth
                return if atYearEnd > 0.0<usd> then atYearEnd else now
        }
    let paid (scheduled: float<usd>) =
        match r.socialSecurityPaid with
        | Payable -> SocialSecurity.payableBenefit ctx.rules levelYear scheduled
        | Scheduled -> scheduled
    let personHealth (p: StartState.Person) (month: Month.Month) : Result<float<usd>, MonteCarloError> =
        result {
            let! marketplace =
                if Marketplace.isCovered retirementDate month p.birthdate then
                    Marketplace.premiumForMonth curve h.benchmarkPremiumAge21Today growth (Ages.ageInMonths p.birthdate month / 12)
                else
                    Ok 0.0<usd>
            let! medicare =
                if Medicare.isCovered p.birthdate month then
                    Medicare.premiumsForMonth
                        ctx.rules
                        r.settings.valueOf
                        h.supplementalPerPersonMonthlyToday
                        growth
                        medicareIncome
                        levelMonth
                    |> Result.map Medicare.total
                else
                    Ok 0.0<usd>
            return marketplace + medicare + OutOfPocket.forMonth h.outOfPocketPerPersonYearToday growth
        }
    let rec months (k: int) (total: float<usd>) =
        let month = fromMonth |> Month.addMonths k
        if k = 12 || month > runTables.lastMonth then
            Ok(max 0.0<usd> total)
        elif month < retirementDate then
            months (k + 1) total
        else
            let i = monthIndex runTables month
            let f = floorFor runTables retirementDate month
            let floor = (f.priceIndexedToday + f.priceIndexedRentalToday) * prices + f.fixedNominal + f.fixedNominalRental
            let rent = rentFor runTables retirementDate month
            let spouseIncome =
                if r.spouseIncomeCounted then
                    runTables.spouseIncomeToday[i] * prices + runTables.spouseIncomeNominal[i]
                else
                    0.0<usd>
            result {
                let! health = persons |> List.map (fun p -> personHealth p month) |> sequenceResults
                let! primarySs = socialSecurityAt r.primaryEntitlement r.spouseEntitlement month
                let! spouseSs = socialSecurityAt r.spouseEntitlement r.primaryEntitlement month
                let net = floor + List.sum health - rent - paid primarySs - paid spouseSs - spouseIncome
                return! months (k + 1) (total + net)
            }
    months 0 0.0<usd>

/// The buckets' targets: cash, the configured years of the year's need; bonds, the configured years of the same;
/// stocks, the rest. yearNeed is the Net Need times (1 + the tax rate on withdrawal the Funded Ratio uses).
type Targets =
    { netNeed: float<usd>
      yearNeed: float<usd>
      cash: float<usd>
      bonds: float<usd> }

let targetsOf (c: Configuration) (netNeed: float<usd>) : Targets =
    let yearNeed = netNeed * (1.0 + c.test.withdrawalTaxRate)
    { netNeed = netNeed
      yearNeed = yearNeed
      cash = yearNeed * c.policy.cashBucketYears
      bonds = yearNeed * c.policy.bondBucketYears }

/// The targets at the arrangement (the twelve months from its month) or at a refill (the twelve months from the next
/// January), at the Life's levels in `levelMonth`.
let targets (r: Retirement) (levelMonth: Month.Month) (fromMonth: Month.Month) (t: TaxState) : Result<Targets, MonteCarloError> =
    netNeed r levelMonth fromMonth t |> Result.map (targetsOf (configuration r.settings.ctx.household))

/// The targets at the arrangement in the Retirement Date's month.
let arrangementTargets (r: Retirement) (t: TaxState) : Result<Targets, MonteCarloError> =
    targets r r.settings.retirementDate r.settings.retirementDate t

/// The targets at a refill in December: the twelve months from the next January.
let refillTargets (r: Retirement) (december: Month.Month) (t: TaxState) : Result<Targets, MonteCarloError> =
    targets r december (december |> Month.addMonths 1) t

// ---------------------------------------------------------------------------------------------------------------------
// Holdings
// ---------------------------------------------------------------------------------------------------------------------

let private classIn (s: LifeState) (account: int) (c: AssetClass) : float<usd> =
    let mutable total = 0.0<usd>
    for slot in s.layout.accountSlots[account] do
        if s.layout.slotClass[slot] = c then
            total <- total + slotValue slot s
    total

/// The household's bucket in a class: its holdings of the class in the Portfolio less the HSA, household cash counted
/// in the cash bucket.
let bucketHolding (s: LifeState) (c: AssetClass) : float<usd> =
    let mutable total = if c = Cash then householdCash s else 0.0<usd>
    for slot in 0 .. s.layout.slotCount - 1 do
        if s.layout.slotClass[slot] = c && s.layout.accountKind[s.layout.slotAccount[slot]] <> Hsa then
            total <- total + slotValue slot s
    total

/// What an arrangement or refill did: the exchanges inside accounts (untaxed), the brokerage's stock sale and what it
/// bought, and what the accounts could not hold (waiting for a later refill).
type Placement =
    { targets: Targets
      exchanges: Exchange list
      sale: BrokerageSale.Sale option
      boughtCash: float<usd>
      boughtBonds: float<usd>
      cashShort: float<usd>
      bondsShort: float<usd>
      shortTermGain: float<usd>
      longTermGain: float<usd> }

// Moves an account's holdings to the given class values by exchanges, recorded from the classes that fall to those
// that rise.
let private exchangeTo (ctx: Context) (s: LifeState) (account: int) (want: (AssetClass * float<usd>) list) (record: ResizeArray<Exchange>) =
    let deltas = want |> List.map (fun (c, v) -> c, v - classIn s account c)
    let falls = deltas |> List.filter (fun (_, d) -> d < 0.0<usd>) |> List.map (fun (c, d) -> c, -d) |> Array.ofList
    for c, d in deltas do
        if d < 0.0<usd> || d > 0.0<usd> then
            let slot = positionSlot ctx account c
            setSlotValue slot (slotValue slot s + d) s
    let mutable fi = 0
    for intoClass, d in deltas do
        let mutable rise = d
        while rise > 0.0<usd> && fi < falls.Length do
            let fromClass, available = falls[fi]
            let part = min rise available
            if part > 0.0<usd> then
                record.Add
                    { account = account
                      fromClass = fromClass
                      intoClass = intoClass
                      amount = part }
            rise <- rise - part
            falls[fi] <- fromClass, available - part
            if available - part <= 0.0<usd> then fi <- fi + 1

// The most the brokerage's stocks can raise, least gain first (the order a sale takes), with realised gains within
// the room; everything when there is no cap. A holding at a loss adds to the room.
let private saleWithinRoom (s: LifeState) (room: float<usd> option) (wanted: float<usd>) : float<usd> =
    match room with
    | None -> wanted
    | Some room ->
        let _, holdings = BrokerageSale.holdingsOf s
        let ordered =
            holdings
            |> Array.indexed
            |> Array.filter (fun (_, h) -> h.assetClass = Stocks && h.value > 0.0<usd>)
            |> Array.sortBy (fun (i, h) -> BrokerageSale.unrealisedGainFraction h, i)
        let mutable raised = 0.0<usd>
        let mutable gains = 0.0<usd>
        let mutable stop = false
        for _, h in ordered do
            if not stop && raised < wanted then
                let g = BrokerageSale.unrealisedGainFraction h
                let take = min h.value (wanted - raised)
                if g <= 0.0 || gains + take * g <= room then
                    raised <- raised + take
                    gains <- gains + take * g
                else
                    raised <- raised + max 0.0<usd> ((room - gains) / g)
                    stop <- true
        min wanted raised

// Buys what the accounts could not hold in the brokerage, from its stocks within the room, cash before bonds.
let private buyInBrokerage
    (ctx: Context)
    (month: Month.Month)
    (room: float<usd> option)
    (cashWanted: float<usd>)
    (bondsWanted: float<usd>)
    (s: LifeState)
    : BrokerageSale.Sale option * float<usd> * float<usd> =
    match s.layout.brokerage with
    | Some b when cashWanted + bondsWanted > 0.0<usd> ->
        let amount = saleWithinRoom s room (cashWanted + bondsWanted)
        if amount <= 0.0<usd> then
            None, 0.0<usd>, 0.0<usd>
        else
            let sale = BrokerageSale.sellFromState month (Some Stocks) amount s
            let cash = min cashWanted sale.proceeds
            let bonds = min bondsWanted (sale.proceeds - cash)
            for c, part in [ Cash, cash; Bonds, bonds ] do
                if part > 0.0<usd> then
                    let slot = positionSlot ctx b c
                    setSlotValue slot (slotValue slot s + part) s
                    setSlotBasis slot (slotBasis slot s + part) s
                    addShares slot (month |> Month.addMonths 12) part s
            Some sale, cash, bonds
    | _ -> None, 0.0<usd>, 0.0<usd>

let private isRoth (kind: AccountKind) = kind = RothIra || kind = RothEmployerPlan

let private placement
    (targets: Targets)
    (exchanges: ResizeArray<Exchange>)
    (sale: BrokerageSale.Sale option, cash: float<usd>, bonds: float<usd>)
    (cashLeft: float<usd>)
    (bondsLeft: float<usd>)
    : Placement =
    { targets = targets
      exchanges = List.ofSeq exchanges
      sale = sale
      boughtCash = cash
      boughtBonds = bonds
      cashShort = max 0.0<usd> (cashLeft - cash)
      bondsShort = max 0.0<usd> (bondsLeft - bonds)
      shortTermGain = sale |> Option.map _.shortTermGain |> Option.defaultValue 0.0<usd>
      longTermGain = sale |> Option.map _.longTermGain |> Option.defaultValue 0.0<usd> }

/// The arrangement at the Retirement Date. Household cash and the brokerage's own cash and bonds are kept and count
/// first; every Roth account's cash and bonds are exchanged into stocks; the rest of each target is placed by exchange
/// in the rule-of-55 employer plan, then the other tax-deferred accounts in priority order, every other part of them
/// exchanged into stocks; what they cannot hold is bought in the brokerage with its stocks, least gain first, its
/// realised gains within `room` (the ACA cap less the year-to-date income; None when no cap applies). The HSA is not
/// touched.
let arrange (ctx: Context) (retirementDate: Month.Month) (targets: Targets) (room: float<usd> option) (s: LifeState) : Placement =
    let exchanges = ResizeArray<Exchange>()
    for a in 0 .. ctx.runTables.accounts.Length - 1 do
        if isRoth ctx.runTables.accounts[a].kind then
            exchangeTo ctx s a [ Cash, 0.0<usd>; Bonds, 0.0<usd>; Stocks, accountBalance a s ] exchanges
    let brokerageCash, brokerageBonds =
        match s.layout.brokerage with
        | Some b -> classIn s b Cash, classIn s b Bonds
        | None -> 0.0<usd>, 0.0<usd>
    let mutable cashLeft = max 0.0<usd> (targets.cash - householdCash s - brokerageCash)
    let mutable bondsLeft = max 0.0<usd> (targets.bonds - brokerageBonds)
    for a in TaxDeferredOrder.exchangeOrder ctx retirementDate s do
        let balance = accountBalance a s
        let cash = min cashLeft (max 0.0<usd> balance)
        let bonds = min bondsLeft (max 0.0<usd> (balance - cash))
        exchangeTo ctx s a [ Cash, cash; Bonds, bonds; Stocks, balance - cash - bonds ] exchanges
        cashLeft <- cashLeft - cash
        bondsLeft <- bondsLeft - bonds
    let bought = buyInBrokerage ctx retirementDate room cashLeft bondsLeft s
    placement targets exchanges bought cashLeft bondsLeft

/// December's refill when the stock index is at its Equity Peak: the cash and bond buckets are raised to their targets
/// from stocks (never lowered), by exchange inside the tax-deferred accounts in the arrangement's order as far as their
/// stocks allow, then in the brokerage with its stocks within `room`.
let refill (ctx: Context) (retirementDate: Month.Month) (month: Month.Month) (targets: Targets) (room: float<usd> option) (s: LifeState) : Placement =
    let exchanges = ResizeArray<Exchange>()
    let mutable cashLeft = max 0.0<usd> (targets.cash - bucketHolding s Cash)
    let mutable bondsLeft = max 0.0<usd> (targets.bonds - bucketHolding s Bonds)
    for a in TaxDeferredOrder.exchangeOrder ctx retirementDate s do
        if cashLeft > 0.0<usd> || bondsLeft > 0.0<usd> then
            let stocks = max 0.0<usd> (classIn s a Stocks)
            let cash = min cashLeft stocks
            let bonds = min bondsLeft (stocks - cash)
            if cash + bonds > 0.0<usd> then
                exchangeTo
                    ctx
                    s
                    a
                    [ Cash, classIn s a Cash + cash
                      Bonds, classIn s a Bonds + bonds
                      Stocks, classIn s a Stocks - cash - bonds ]
                    exchanges
            cashLeft <- cashLeft - cash
            bondsLeft <- bondsLeft - bonds
    let bought = buyInBrokerage ctx month room cashLeft bondsLeft s
    placement targets exchanges bought cashLeft bondsLeft

/// Adds a placement's brokerage gains to the year: taxed in the year, and ACA income.
let recordPlacement (p: Placement) (t: TaxState) : TaxState =
    if p.sale.IsNone then
        t
    else
        { t with
            income =
                { t.income with
                    shortTermGains = t.income.shortTermGains + p.shortTermGain
                    longTermGains = t.income.longTermGains + p.longTermGain } }

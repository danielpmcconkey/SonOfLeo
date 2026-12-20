module Business.FinancialServices.MonteCarlo.Funding

open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.LifeState
open Business.FinancialServices.MonteCarlo.InitialState
open Business.FinancialServices.MonteCarlo.PlanValues
open Business.FinancialServices.MonteCarlo.RothWithdrawal

/// The bands go by the primary Person's age on the month's first day.
type AgeBand =
    | BeforeFiftyNineAndAHalf
    | FiftyNineAndAHalfToSixtyFive
    | FromSixtyFive

let ageBand (primaryBirthdate: LocalDate) (month: Month.Month) : AgeBand =
    if Ages.hasReached primaryBirthdate 65 0 month then FromSixtyFive
    elif Ages.hasReached primaryBirthdate 59 6 month then FiftyNineAndAHalfToSixtyFive
    else BeforeFiftyNineAndAHalf

/// One Person's health premiums in the month, all among the month's outflows.
type PersonPremiums =
    { medicarePartsBAndD: float<usd>
      supplementalCoverage: float<usd>
      marketplace: float<usd> }

/// One month's funding. outflows are the month's required outflows; outOfPocket and each Person's premiums are among
/// them. Of the premiums only Medicare Part B and Part D (with surcharges) are qualified medical costs.
/// rothConversions holds each account's conversions by account index; an account past the array's end has none.
type MonthInputs =
    { month: Month.Month
      retirementDate: Month.Month
      outflows: float<usd>
      outOfPocket: float<usd>
      premiums: PersonPremiums list
      plan: PlanValues
      rothConversions: Conversion list[] }

type Exchange =
    { account: int
      fromClass: AssetClass
      intoClass: AssetClass
      amount: float<usd> }

type RothWithdrawn = { account: int; split: RothSplit }

/// What the month's funding did; the state holds the result. withdrawnByAccount counts every withdrawal from each
/// account, planned or not. stocksSold and stocksBought count equity across the Portfolio, exchanges included.
/// forcedStocksSold is the equity the bucket rule spent to fund outflows: stocks it chose because the cash and bond
/// buckets could not fund them, as sold or as mirrored. The HSA's payments, stocks an account paid for another class
/// the bucket rule spent, and the planned withdrawal's excess (sold, withheld, reinvested) are not in it.
/// reinvested is what the excess bought in the brokerage; withheld is the tax withheld from the excess into household
/// cash.
/// There is no early-distribution base: the order never takes a withdrawal that carries additional tax, so the year's
/// tax inputs take it as zero.
type FundedMonth =
    { band: AgeBand
      hsaWithdrawals: (int * Hsa.Withdrawal) list
      householdCashUsed: float<usd>
      plannedWithdrawalTaken: float<usd>
      reinvested: float<usd>
      withheld: float<usd>
      withdrawnByAccount: float<usd>[]
      taxDeferredDistributions: float<usd>
      rothWithdrawals: RothWithdrawn list
      rothEarningsWithdrawn: float<usd>
      rothAdditionalTaxBase: float<usd>
      brokerageSales: BrokerageSale.Sale list
      brokerageProceeds: float<usd>
      shortTermGain: float<usd>
      longTermGain: float<usd>
      exchanges: Exchange list
      stocksSold: float<usd>
      stocksBought: float<usd>
      forcedStocksSold: float<usd>
      orderExhausted: bool
      unfunded: float<usd>
      bankrupt: bool
      rothConversionsAfter: Conversion list[] }

// Below this an unfunded remainder is floating-point noise, not a shortfall.
let private unfundedTolerance = 0.001<usd>

type private Source =
    | TaxDeferred of accounts: int list * capped: bool
    | BrokerageAccount
    | RothContributionBasis
    // The designated Roth account the rule of 55 reaches (REQ-MC-9.3, 9.11): its earnings carry no additional tax.
    | RothEmployerPlanUnderRuleOf55
    | RothWithoutAdditionalTax

let private accountClassHolding (s: LifeState) (account: int) (c: AssetClass) : float<usd> =
    let mutable total = 0.0<usd>
    for slot in s.layout.accountSlots[account] do
        if s.layout.slotClass[slot] = c then
            total <- total + slotValue slot s
    total

let private householdClassHolding (s: LifeState) (c: AssetClass) : float<usd> =
    let mutable total = 0.0<usd>
    for slot in 0 .. s.layout.slotCount - 1 do
        if s.layout.slotClass[slot] = c && s.layout.accountKind[s.layout.slotAccount[slot]] <> Hsa then
            total <- total + slotValue slot s
    total

let private ownerIsFiftyNineAndAHalf (ctx: Context) (account: int) (month: Month.Month) : bool =
    month >= ctx.fiftyNineAndAHalf[account]

/// Funds the month's required outflows after the month's income has reached household cash: the HSA pays its
/// holder's qualified costs from 65; then household cash; then the planned tax-deferred withdrawal, what the outflows
/// do not use reinvested in the brokerage's stocks; then the age band's order within its cap; then, when that is
/// exhausted, the band's order with caps lifted, the other permitted tax-deferred accounts and Roth. Nothing carrying
/// additional tax is ever drawn. What is still unmet makes the Life bankrupt.
let fundMonth (ctx: Context) (tables: FutureTables) (inputs: MonthInputs) (s: LifeState) : Result<FundedMonth, MonteCarloError> =
    let month = inputs.month
    let retirementDate = inputs.retirementDate
    let accountCount = ctx.runTables.accounts.Length
    let atPeak = tables.atPeak[Month.monthsFrom tables.firstMonth month]
    // ageBand, its bounds read once for the Run.
    let band =
        if month >= ctx.primarySixtyFive then FromSixtyFive
        elif month >= ctx.primaryFiftyNineAndAHalf then FiftyNineAndAHalfToSixtyFive
        else BeforeFiftyNineAndAHalf
    let withdrawn = Array.create accountCount 0.0<usd>
    let conversions =
        Array.init accountCount (fun a -> if a < inputs.rothConversions.Length then inputs.rothConversions[a] else [])
    let mutable need = max 0.0<usd> inputs.outflows
    let mutable stocksSold = 0.0<usd>
    let mutable stocksBought = 0.0<usd>
    let mutable forcedStocksSold = 0.0<usd>
    // False while the planned withdrawal's excess is drawn: a self-funded move, not funding outflows.
    let mutable fundingOutflows = true
    let mutable taxDeferred = 0.0<usd>
    let sales = ResizeArray<BrokerageSale.Sale>()
    let exchanges = ResizeArray<Exchange>()
    let rothWithdrawals = ResizeArray<RothWithdrawn>()
    let exchangeOrder = lazy (TaxDeferredOrder.exchangeOrder ctx retirementDate s)

    let sellClass (account: int) (c: AssetClass) (amount: float<usd>) : float<usd> =
        if Some account = s.layout.brokerage then
            let sale = BrokerageSale.sellFromState month (Some c) amount s
            sales.Add sale
            sale.proceeds
        else
            let slot = positionSlot ctx account c
            let taken = min amount (slotValue slot s)
            setSlotValue slot (slotValue slot s - taken) s
            taken

    let exchange (account: int) (fromClass: AssetClass) (intoClass: AssetClass) (amount: float<usd>) =
        let fromSlot = positionSlot ctx account fromClass
        let intoSlot = positionSlot ctx account intoClass
        setSlotValue fromSlot (slotValue fromSlot s - amount) s
        setSlotValue intoSlot (slotValue intoSlot s + amount) s
        if fromClass = Stocks then stocksSold <- stocksSold + amount
        if intoClass = Stocks then stocksBought <- stocksBought + amount
        exchanges.Add
            { account = account
              fromClass = fromClass
              intoClass = intoClass
              amount = amount }

    // Which account is the order's; which class it reduces is the spend's, mirrored where they differ.
    let withdrawSpending (account: int) (spend: (AssetClass * float<usd>) list) : float<usd> =
        let reductions = AssetClassReduction.fromAccount atPeak spend (accountClassHolding s account)
        let mutable total = 0.0<usd>
        for r in reductions do
            let sold = sellClass account r.sold r.amount
            total <- total + sold
            if r.sold = Stocks then stocksSold <- stocksSold + sold
            if fundingOutflows && r.sold = Stocks && r.spent = Stocks then
                forcedStocksSold <- forcedStocksSold + sold
            if r.sold <> r.spent then
                let holders =
                    exchangeOrder.Force()
                    |> List.map (fun a -> a, accountClassHolding s a r.spent)
                for target, part in AssetClassReduction.exchanges holders sold do
                    exchange target r.spent r.sold part
                    if fundingOutflows && r.spent = Stocks then
                        forcedStocksSold <- forcedStocksSold + part
        withdrawn[account] <- withdrawn[account] + total
        total

    // What funds outflows reduces the bucket rule's class.
    let withdraw (account: int) (amount: float<usd>) : float<usd> =
        withdrawSpending account (AssetClassReduction.bucketSpend atPeak (householdClassHolding s) amount)

    let drawTaxDeferred (accounts: int list) (limit: float<usd> option) : float<usd> =
        let mutable drawn = 0.0<usd>
        for account in accounts do
            let room =
                match limit with
                | Some l -> l - drawn
                | None -> need
            let amount = min (min need room) (LifeState.accountBalance account s)
            if amount > 0.0<usd> then
                let got = withdraw account amount
                need <- need - got
                drawn <- drawn + got
                taxDeferred <- taxDeferred + got
        drawn

    let mutable capRoom = inputs.plan.capRoom
    // Brokerage gains realised this month are income against the cap room as much as a tax-deferred draw is.
    let mutable gainsCharged = 0.0<usd>
    let chargeRealisedGains () =
        let gains = sales |> Seq.sumBy (fun x -> x.shortTermGain + x.longTermGain)
        if gains > gainsCharged then
            let fresh = gains - gainsCharged
            capRoom <- capRoom |> Option.map (fun r -> max 0.0<usd> (r - fresh))
            gainsCharged <- gains

    // Roth IRAs before Roth employer plans; within a kind the older owner's first, then the larger balance.
    let rothAccounts () =
        TaxDeferredOrder.byBalanceWithinKindAndOwner ctx ctx.rothByKindAndOwner (fun _ -> true) s

    let primaryBirthdate = (primary ctx.household).birthdate
    let underRuleOf55 (facts: Availability.AccountFacts) =
        Availability.ruleOf55 ctx.ruleOf55Age primaryBirthdate retirementDate facts
    let drawRoth (conversionYears: int) (basisOnly: bool) (ruleOf55Only: bool) =
        for account in rothAccounts () do
            let facts = ProjectionLife.accountFacts ctx account
            let ruleOf55 = facts.kind = RothEmployerPlan && underRuleOf55 facts
            if need > 0.0<usd> && (not ruleOf55Only || ruleOf55) then
                let fiftyNineAndAHalf = ownerIsFiftyNineAndAHalf ctx account month
                let balance = accountBalance account s
                let basis = contributionBasis account s
                let year = Month.year month
                let permitted =
                    match facts.kind, basisOnly with
                    | RothIra, true -> RothWithdrawal.basisOnly basis balance
                    | RothIra, false ->
                        withoutAdditionalTax conversionYears fiftyNineAndAHalf year basis conversions[account] balance
                    | _, true -> 0.0<usd>
                    | _, false -> employerPlanWithoutAdditionalTax fiftyNineAndAHalf ruleOf55 basis balance
                let amount = min need permitted
                if amount > 0.0<usd> then
                    // Splitting the sale between classes can return a hair more than asked; never count it as
                    // earnings.
                    let got = min amount (withdraw account amount)
                    let parts =
                        if facts.kind = RothIra then
                            split conversionYears fiftyNineAndAHalf year basis conversions[account] balance got
                        else
                            splitEmployerPlan fiftyNineAndAHalf ruleOf55 basis balance got
                    setContributionBasis account parts.basisAfter s
                    conversions[account] <- parts.conversionsAfter
                    rothWithdrawals.Add { account = account; split = parts }
                    need <- need - got

    let drawBrokerage () =
        match s.layout.brokerage with
        | Some b when need > 0.0<usd> ->
            let amount = min need (accountBalance b s)
            if amount > 0.0<usd> then
                need <- need - withdraw b amount
        | _ -> ()

    let drawSource (conversionYears: int) (source: Source) : float<usd> =
        let before = need
        match source with
        | TaxDeferred(accounts, capped) ->
            if capped then
                chargeRealisedGains ()
                let drawn = drawTaxDeferred accounts capRoom
                capRoom <- capRoom |> Option.map (fun r -> max 0.0<usd> (r - drawn))
            else
                drawTaxDeferred accounts None |> ignore
        | BrokerageAccount -> drawBrokerage ()
        | RothContributionBasis -> drawRoth conversionYears true false
        | RothEmployerPlanUnderRuleOf55 -> drawRoth conversionYears false true
        | RothWithoutAdditionalTax -> drawRoth conversionYears false false
        before - need

    let payFromHsa () : Result<(int * Hsa.Withdrawal) list, MonteCarloError> =
        let hsas = ctx.hsaAccounts
        let rec go (rest: int list) (outOfPocket: float<usd>) (medicare: float<usd>) (paid: (int * Hsa.Withdrawal) list) =
            match rest with
            | [] ->
                if not hsas.IsEmpty then
                    setHsaUnreimbursed (Hsa.addPaidFromOtherMoney outOfPocket (hsaUnreimbursed s)) s
                Ok(List.rev paid)
            | account :: tail ->
                let holder = (ProjectionLife.accountFacts ctx account).ownerBirthdate
                let balance = accountBalance account s
                match
                    HsaPolicy.baselinePayment ctx.rules holder month outOfPocket medicare (hsaUnreimbursed s) balance
                with
                | Error e -> Error e
                | Ok w ->
                    let paidSoFar =
                        if w.paysOutOfPocket + w.paysMedicare > 0.0<usd> then
                            let amount = w.paysOutOfPocket + w.paysMedicare
                            for slot in s.layout.accountSlots[account] do
                                let v = slotValue slot s
                                let part = if balance > 0.0<usd> then amount * float (v / balance) else 0.0<usd>
                                if s.layout.slotClass[slot] = Stocks then stocksSold <- stocksSold + part
                                setSlotValue slot (v - part) s
                            withdrawn[account] <- withdrawn[account] + amount
                            need <- max 0.0<usd> (need - amount)
                            (account, w) :: paid
                        else
                            paid
                    go tail w.outOfPocketUnpaid (medicare - w.paysMedicare) paidSoFar
        let medicare = inputs.premiums |> List.sumBy (fun p -> max 0.0<usd> p.medicarePartsBAndD)
        go hsas (max 0.0<usd> inputs.outOfPocket) medicare []

    let reinvest (amount: float<usd>) =
        if amount > 0.0<usd> then
            match s.layout.brokerage with
            | Some b ->
                let slot = positionSlot ctx b Stocks
                setSlotValue slot (slotValue slot s + amount) s
                setSlotBasis slot (slotBasis slot s + amount) s
                addShares slot (month |> Month.addMonths 12) amount s
                stocksBought <- stocksBought + amount
            | None -> setHouseholdCash (householdCash s + amount) s

    match ctx.rothConversionYears with
    | Error e -> Error e
    | Ok years ->
        let conversionYears = int years
        match payFromHsa () with
        | Error e -> Error e
        | Ok hsaWithdrawals ->
            let cash = householdCash s
            let cashUsed = min (max 0.0<usd> cash) need
            setHouseholdCash (cash - cashUsed) s
            need <- need - cashUsed

            // The part of the planned withdrawal that funds outflows reduces the bucket rule's class; the excess is
            // taken as stocks (mirrored where the account holds too few) and reinvested as brokerage stocks, so it
            // leaves the household's mix unchanged.
            let available = TaxDeferredOrder.available ctx retirementDate month s
            let mutable planned = 0.0<usd>
            let mutable plannedUsed = 0.0<usd>
            let mutable plannedLeft = max 0.0<usd> inputs.plan.plannedWithdrawal
            for account in available do
                let amount = min plannedLeft (accountBalance account s)
                if amount > 0.0<usd> then
                    let forOutflows = min amount (need - plannedUsed)
                    let used = if forOutflows > 0.0<usd> then min forOutflows (withdraw account forOutflows) else 0.0<usd>
                    let rest = amount - used
                    fundingOutflows <- false
                    let extra = if rest > 0.0<usd> then withdrawSpending account [ Stocks, rest ] else 0.0<usd>
                    fundingOutflows <- true
                    plannedUsed <- plannedUsed + used
                    plannedLeft <- plannedLeft - used - extra
                    planned <- planned + used + extra
            taxDeferred <- taxDeferred + planned
            need <- need - plannedUsed
            let excess = planned - plannedUsed
            let withheld = if excess > 0.0<usd> then excess * min 1.0 (max 0.0 inputs.plan.withholdingShare) else 0.0<usd>
            setHouseholdCash (householdCash s + withheld) s
            reinvest (excess - withheld)

            let ruleOf55 = TaxDeferredOrder.ruleOf55Plan ctx retirementDate
            let ruleOf55Available = available |> List.filter (fun a -> Some a = ruleOf55)
            let withinCaps, exhausted =
                match band with
                | BeforeFiftyNineAndAHalf ->
                    [ BrokerageAccount; TaxDeferred(ruleOf55Available, true); RothContributionBasis; RothEmployerPlanUnderRuleOf55 ],
                    [ BrokerageAccount
                      TaxDeferred(ruleOf55Available, false)
                      RothContributionBasis
                      RothEmployerPlanUnderRuleOf55
                      TaxDeferred(available, false)
                      RothWithoutAdditionalTax ]
                | FiftyNineAndAHalfToSixtyFive
                | FromSixtyFive ->
                    [ TaxDeferred(available, true); BrokerageAccount; RothWithoutAdditionalTax ],
                    [ TaxDeferred(available, false); BrokerageAccount; RothWithoutAdditionalTax ]
            for source in withinCaps do
                if need > 0.0<usd> then drawSource conversionYears source |> ignore
            let mutable exhaustedDrawn = 0.0<usd>
            // A remainder within the tolerance is rounding, not a shortfall: it exhausts nothing.
            for source in exhausted do
                if need > unfundedTolerance then
                    exhaustedDrawn <- exhaustedDrawn + drawSource conversionYears source
            let sales = List.ofSeq sales
            let roth = List.ofSeq rothWithdrawals
            let unfunded = max 0.0<usd> need
            Ok
                { band = band
                  hsaWithdrawals = hsaWithdrawals
                  householdCashUsed = cashUsed
                  plannedWithdrawalTaken = planned
                  reinvested = excess - withheld
                  withheld = withheld
                  withdrawnByAccount = withdrawn
                  taxDeferredDistributions = taxDeferred
                  rothWithdrawals = roth
                  rothEarningsWithdrawn = roth |> List.sumBy _.split.ordinaryIncome
                  rothAdditionalTaxBase = roth |> List.sumBy _.split.additionalTaxBase
                  brokerageSales = sales
                  brokerageProceeds = sales |> List.sumBy _.proceeds
                  shortTermGain = sales |> List.sumBy _.shortTermGain
                  longTermGain = sales |> List.sumBy _.longTermGain
                  exchanges = List.ofSeq exchanges
                  stocksSold = stocksSold
                  stocksBought = stocksBought
                  forcedStocksSold = forcedStocksSold
                  orderExhausted = exhaustedDrawn > 0.0<usd>
                  unfunded = unfunded
                  bankrupt = unfunded > unfundedTolerance
                  rothConversionsAfter = conversions }

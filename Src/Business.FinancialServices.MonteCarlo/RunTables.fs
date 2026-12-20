module Business.FinancialServices.MonteCarlo.RunTables

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.StartState
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.Schedules

// Every taxable account together is one brokerage entry; each other account is its own.
type AccountEntry =
    { index: int
      kind: AccountKind
      owner: AccountOwner
      memberAccounts: string list
      isPrimarysLastEmployerPlan: bool
      permitsPartialWithdrawalsAfterSeparation: bool
      rothIraGroup: PersonRole option }

type SlotSource =
    | StartLine of accountName: string * securityName: string
    | NewMoney
    | ClassPosition

type HoldingSlot =
    { index: int
      account: int
      assetClass: AssetClass
      source: SlotSource }

// Month arrays are indexed from firstMonth to lastMonth. The Floor is kept as its date-bounded lines' monthly totals
// plus the lines that start or end at the Retirement Date, which differ by candidate.
type RunTables =
    { firstMonth: Month.Month
      lastMonth: Month.Month
      accounts: AccountEntry[]
      slots: HoldingSlot[]
      primaryAgeInMonths: int[]
      spouseAgeInMonths: int[]
      datedFloor: FloorMonth[]
      retirementRelativeFloor: FloorLine list
      loans: LoanSchedule list
      loanPayment: float<usd>[]
      loanPaymentRental: float<usd>[]
      loanInterest: float<usd>[]
      loanInterestRental: float<usd>[]
      loanPrincipal: float<usd>[]
      lumpSumsPortfolioToday: float<usdToday>[]
      lumpSumsEarningsToday: float<usdToday>[]
      // The rent schedule's amount in every month, before the Retirement Date too; a Life reads rent through rentFor.
      rentScheduled: float<usd>[]
      baseSalary: float<usd>[]
      bonus: float<usd>[]
      annualGrantMonth: bool[]
      spouseIncomeToday: float<usdToday>[]
      spouseIncomeNominal: float<usd>[] }

let monthCount (t: RunTables) = Month.monthsFrom t.firstMonth t.lastMonth + 1

let monthIndex (t: RunTables) (month: Month.Month) = Month.monthsFrom t.firstMonth month

let private accountEntries (h: HouseholdConfig) : AccountEntry list =
    let c = configuration h
    let plan = c.employment.employerPlan
    let brokerage =
        match brokerageAccounts h with
        | [] -> []
        | members ->
            let owner =
                match members |> List.map _.owner |> List.distinct with
                | [ single ] -> single
                | _ -> Household
            [ { index = 0
                kind = Brokerage
                owner = owner
                memberAccounts = members |> List.map _.accountName
                isPrimarysLastEmployerPlan = false
                permitsPartialWithdrawalsAfterSeparation = false
                rothIraGroup = None } ]
    let others =
        accounts h
        |> List.filter (fun a -> a.kind <> Brokerage)
        |> List.mapi (fun i a ->
            // The primary Person's last employer plan: its pre-tax account and its designated Roth account.
            let isLastPlan = a.accountName = plan.account || plan.rothAccount = Some a.accountName
            { index = brokerage.Length + i
              kind = a.kind
              owner = a.owner
              memberAccounts = [ a.accountName ]
              isPrimarysLastEmployerPlan = isLastPlan
              permitsPartialWithdrawalsAfterSeparation = isLastPlan && plan.permitsPartialWithdrawalsAfterSeparation
              rothIraGroup =
                match a.kind, a.owner with
                | RothIra, OwnedBy role -> Some role
                | _ -> None })
    brokerage @ others

let private holdingSlots (h: HouseholdConfig) (entries: AccountEntry list) : HoldingSlot list =
    let perEntry (entry: AccountEntry) : (int * AssetClass * SlotSource) list =
        if entry.kind = Brokerage then
            let startLines =
                brokerageAccounts h
                |> List.collect (fun a ->
                    a.lines |> List.map (fun l -> entry.index, l.assetClass, StartLine(a.accountName, l.line.securityName)))
            startLines @ (AssetClass.all |> List.map (fun c -> entry.index, c, NewMoney))
        else
            AssetClass.all |> List.map (fun c -> entry.index, c, ClassPosition)
    entries
    |> List.collect perEntry
    |> List.mapi (fun i (account, assetClass, source) ->
        { index = i
          account = account
          assetClass = assetClass
          source = source })

let build (h: HouseholdConfig) : RunTables =
    let c = configuration h
    let first = firstMonth h
    let last = lastMonth h
    let months = [| 0 .. Month.monthsFrom first last |] |> Array.map (fun i -> first |> Month.addMonths i)
    let dated, relative =
        c.floor
        |> List.partition (fun l ->
            match l.startsAt, l.endsAt with
            | StartsInMonth _, (NoEnd | EndsInMonth _) -> true
            | _ -> false)
    let loans = c.loans |> List.map loanSchedule
    // The dated lines summed as if retired from the first month; a Life charges them only from its Retirement Date.
    let datedFloor = months |> Array.map (floorInMonth dated [] first)
    let loanSum (pick: Loan.LoanPayment -> float<usd>) (keep: LoanSchedule -> bool) (month: Month.Month) =
        loans
        |> List.filter keep
        |> List.sumBy (fun s -> s |> loanPaymentInMonth month |> Option.map pick |> Option.defaultValue 0.0<usd>)
    let entries = accountEntries h
    let spouseIncome (indexation: Indexation) (month: Month.Month) =
        match c.spouseIncome with
        | Some income when income.indexation = indexation && spouseIncomeIsPaid income month -> income.monthlyToday
        | _ -> 0.0<usdToday>
    let grantMonths =
        c.employment.grants
        |> Option.bind _.annual
        |> Option.map (fun g -> annualGrantDates g first last |> List.map Month.ofDate)
        |> Option.defaultValue []
    { firstMonth = first
      lastMonth = last
      accounts = entries |> Array.ofList
      slots = holdingSlots h entries |> Array.ofList
      primaryAgeInMonths = months |> Array.map (Ages.ageInMonths (primary h).birthdate)
      spouseAgeInMonths = months |> Array.map (Ages.ageInMonths (spouse h).birthdate)
      datedFloor = datedFloor
      retirementRelativeFloor = relative
      loans = loans
      loanPayment = months |> Array.map (loanSum _.payment (fun _ -> true))
      loanPaymentRental = months |> Array.map (loanSum _.payment (fun s -> s.loan.financesRental.IsSome))
      loanInterest = months |> Array.map (loanSum _.interest (fun _ -> true))
      loanInterestRental = months |> Array.map (loanSum _.interest (fun s -> s.loan.financesRental.IsSome))
      loanPrincipal = months |> Array.map (loanSum _.principal (fun _ -> true))
      lumpSumsPortfolioToday =
        months
        |> Array.map (fun m -> lumpSumsInMonth c.lumpSums m |> List.filter (fun l -> l.funding = Portfolio) |> List.sumBy _.amountToday)
      lumpSumsEarningsToday =
        months
        |> Array.map (fun m -> lumpSumsInMonth c.lumpSums m |> List.filter (fun l -> l.funding = Earnings) |> List.sumBy _.amountToday)
      rentScheduled =
        months
        |> Array.map (fun m -> c.rental |> Option.map (fun r -> rentInMonth r.rent m) |> Option.defaultValue 0.0<usd>)
      baseSalary = months |> Array.map (baseSalaryForMonth c.employment.baseSalary)
      bonus =
        months
        |> Array.map (fun m ->
            match c.employment.bonus with
            | Some b when Month.monthOfYear m = b.paidMonth -> bonusForYear c.employment.baseSalary b (Month.year m)
            | _ -> 0.0<usd>)
      annualGrantMonth = months |> Array.map (fun m -> grantMonths |> List.contains m)
      spouseIncomeToday = months |> Array.map (spouseIncome ConsumerPrices)
      spouseIncomeNominal = months |> Array.map (fun m -> spouseIncome FixedNominal m * 1.0<usd/usdToday>) }

// The Floor a Life with this Retirement Date charges in a month; nothing before the Retirement Date.
let floorFor (t: RunTables) (retirementDate: Month.Month) (month: Month.Month) : FloorMonth =
    if month < retirementDate then
        { month = month
          priceIndexedToday = 0.0<usdToday>
          priceIndexedRentalToday = 0.0<usdToday>
          fixedNominal = 0.0<usd>
          fixedNominalRental = 0.0<usd> }
    else
        let i = monthIndex t month
        let dated = t.datedFloor[i]
        let relative = floorInMonth t.retirementRelativeFloor [] retirementDate month
        let loanRental = t.loanPaymentRental[i]
        { month = month
          priceIndexedToday = dated.priceIndexedToday + relative.priceIndexedToday
          priceIndexedRentalToday = dated.priceIndexedRentalToday + relative.priceIndexedRentalToday
          fixedNominal = dated.fixedNominal + relative.fixedNominal + (t.loanPayment[i] - loanRental)
          fixedNominalRental = dated.fixedNominalRental + relative.fixedNominalRental + loanRental }

// The rent a Life with this Retirement Date receives in a month; nothing before the Retirement Date, when rent is
// working life's.
let rentFor (t: RunTables) (retirementDate: Month.Month) (month: Month.Month) : float<usd> =
    if month < retirementDate then 0.0<usd> else t.rentScheduled[monthIndex t month]

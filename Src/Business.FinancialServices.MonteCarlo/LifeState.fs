module Business.FinancialServices.MonteCarlo.LifeState

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.RunTables

// A brokerage slot's shares: the long-term fraction, then a ring of fractions keyed by the month from which they are
// long-term (that month modulo the ring's length). Shares bought in a month are long-term twelve months later; a
// Start State line without lots is long-term thirteen months after the as-of month at most, hence thirteen entries.
let lotRingLength = 13
let private lotsPerSlot = lotRingLength + 1

// Every field's offset in the backing array, fixed per Run. Months are stored as their absolute index.
type Layout =
    { slotCount: int
      accountCount: int
      grantCount: int
      earningsFirstYear: int
      earningsYears: int
      slotAccount: int[]
      slotClass: AssetClass[]
      accountSlots: int[][]
      accountKind: AccountKind[]
      brokerage: int option
      slotValue: int
      slotBasis: int
      slotLots: int[]
      lotsMergedThrough: int
      householdCash: int
      contributionBasis: int
      priorDecember31: int
      hsaUnreimbursed: int
      grantValue: int
      grantReferenceIndex: int
      accumulatorYear: int
      baseSalaryPaid: int
      bonusPaid: int
      vestingPaid: int
      pretaxDeferrals: int
      rothDeferrals: int
      employeeContributions: int
      hsaEmployeeContributions: int
      netProceeds: int
      allowanceKept: int
      priorYearWages: int
      employerContributionOwed: int
      employerContributionPaidMonth: int
      earnings: int
      size: int }

module Layout =
    let create (tables: RunTables) (grantCount: int) (earningsFirstYear: int) (earningsLastYear: int) : Layout =
        let slots = tables.slots
        let accountCount = tables.accounts.Length
        let earningsYears = max 0 (earningsLastYear - earningsFirstYear + 1)
        let brokerage = tables.accounts |> Array.tryFind (fun a -> a.kind = Brokerage) |> Option.map _.index
        let mutable next = 0
        let take (n: int) =
            let at = next
            next <- next + n
            at
        let slotValue = take slots.Length
        let slotBasis = take slots.Length
        let slotLots =
            slots
            |> Array.map (fun s -> if Some s.account = brokerage then take lotsPerSlot else -1)
        let lotsMergedThrough = take 1
        let householdCash = take 1
        let contributionBasis = take accountCount
        let priorDecember31 = take accountCount
        let hsaUnreimbursed = take 1
        let grantValue = take grantCount
        let grantReferenceIndex = take grantCount
        let accumulatorYear = take 1
        let baseSalaryPaid = take 1
        let bonusPaid = take 1
        let vestingPaid = take 1
        let pretaxDeferrals = take 1
        let rothDeferrals = take 1
        let employeeContributions = take 1
        let hsaEmployeeContributions = take 1
        let netProceeds = take 1
        let allowanceKept = take 1
        let priorYearWages = take 1
        let employerContributionOwed = take 1
        let employerContributionPaidMonth = take 1
        let earnings = take earningsYears
        { slotCount = slots.Length
          accountCount = accountCount
          grantCount = grantCount
          earningsFirstYear = earningsFirstYear
          earningsYears = earningsYears
          slotAccount = slots |> Array.map _.account
          slotClass = slots |> Array.map _.assetClass
          accountSlots =
            Array.init accountCount (fun a -> slots |> Array.filter (fun s -> s.account = a) |> Array.map _.index)
          accountKind = tables.accounts |> Array.map _.kind
          brokerage = brokerage
          slotValue = slotValue
          slotBasis = slotBasis
          slotLots = slotLots
          lotsMergedThrough = lotsMergedThrough
          householdCash = householdCash
          contributionBasis = contributionBasis
          priorDecember31 = priorDecember31
          hsaUnreimbursed = hsaUnreimbursed
          grantValue = grantValue
          grantReferenceIndex = grantReferenceIndex
          accumulatorYear = accumulatorYear
          baseSalaryPaid = baseSalaryPaid
          bonusPaid = bonusPaid
          vestingPaid = vestingPaid
          pretaxDeferrals = pretaxDeferrals
          rothDeferrals = rothDeferrals
          employeeContributions = employeeContributions
          hsaEmployeeContributions = hsaEmployeeContributions
          netProceeds = netProceeds
          allowanceKept = allowanceKept
          priorYearWages = priorYearWages
          employerContributionOwed = employerContributionOwed
          employerContributionPaidMonth = employerContributionPaidMonth
          earnings = earnings
          size = next }

    /// The slot of the account's position in an asset class: in the brokerage its new-money holding.
    let newMoneySlot (tables: RunTables) (account: int) (assetClass: AssetClass) : int =
        tables.slots
        |> Array.find (fun s ->
            s.account = account
            && s.assetClass = assetClass
            && (match s.source with
                | NewMoney
                | ClassPosition -> true
                | StartLine _ -> false))
        |> _.index

/// Every field of a Life in one array; nothing lives outside it, so a whole-array copy resets every field.
type LifeState = { layout: Layout; values: float[] }

let create (layout: Layout) : LifeState =
    { layout = layout
      values = Array.zeroCreate layout.size }

let snapshot (s: LifeState) : float[] = Array.copy s.values

let ofSnapshot (layout: Layout) (snapshot: float[]) : LifeState =
    { layout = layout
      values = Array.copy snapshot }

let resetFrom (snapshot: float[]) (s: LifeState) : unit = Array.blit snapshot 0 s.values 0 s.values.Length

let inline private usd (x: float) : float<usd> = x * 1.0<usd>

let slotValue (slot: int) (s: LifeState) : float<usd> = usd s.values[s.layout.slotValue + slot]
let setSlotValue (slot: int) (v: float<usd>) (s: LifeState) = s.values[s.layout.slotValue + slot] <- float v
let slotBasis (slot: int) (s: LifeState) : float<usd> = usd s.values[s.layout.slotBasis + slot]
let setSlotBasis (slot: int) (v: float<usd>) (s: LifeState) = s.values[s.layout.slotBasis + slot] <- float v

let hasLots (slot: int) (s: LifeState) : bool = s.layout.slotLots[slot] >= 0

let longTermFraction (slot: int) (s: LifeState) : float = s.values[s.layout.slotLots[slot]]

let setLongTermFraction (slot: int) (f: float) (s: LifeState) = s.values[s.layout.slotLots[slot]] <- f

let private ringOffset (slot: int) (longTermFrom: Month.Month) (s: LifeState) =
    s.layout.slotLots[slot] + 1 + ((Month.index longTermFrom % lotRingLength) + lotRingLength) % lotRingLength

/// The fraction of the slot's shares that turn long-term in the month.
let pendingFraction (slot: int) (longTermFrom: Month.Month) (s: LifeState) : float =
    s.values[ringOffset slot longTermFrom s]

let setPendingFraction (slot: int) (longTermFrom: Month.Month) (f: float) (s: LifeState) =
    s.values[ringOffset slot longTermFrom s] <- f

let lotsMergedThrough (s: LifeState) : Month.Month = Month.Month(int s.values[s.layout.lotsMergedThrough])

let setLotsMergedThrough (m: Month.Month) (s: LifeState) = s.values[s.layout.lotsMergedThrough] <- float (Month.index m)

/// Moves every brokerage share that is long-term by the month into the long-term fraction. Called at each month's
/// start, so the ring only ever holds shares turning long-term in the next thirteen months.
let mergeLotsThrough (month: Month.Month) (s: LifeState) : unit =
    let from = lotsMergedThrough s |> Month.addMonths 1
    let months = min lotRingLength (max 0 (Month.monthsFrom from month + 1))
    let first = if Month.monthsFrom from month + 1 > lotRingLength then month |> Month.addMonths (1 - lotRingLength) else from
    for slot in 0 .. s.layout.slotCount - 1 do
        if hasLots slot s then
            for k in 0 .. months - 1 do
                let m = first |> Month.addMonths k
                let f = pendingFraction slot m s
                if f <> 0.0 then
                    setLongTermFraction slot (longTermFraction slot s + f) s
                    setPendingFraction slot m 0.0 s
    if Month.index month > Month.index (lotsMergedThrough s) then
        setLotsMergedThrough month s

/// Adds shares worth `amount` to a slot whose value already includes them, as shares long-term from the month given.
let addShares (slot: int) (longTermFrom: Month.Month) (amount: float<usd>) (s: LifeState) : unit =
    if hasLots slot s && amount > 0.0<usd> then
        let total = slotValue slot s
        if total > 0.0<usd> then
            let keep = float ((total - amount) / total)
            let added = float (amount / total)
            let lots = s.layout.slotLots[slot]
            for k in 0 .. lotsPerSlot - 1 do
                s.values[lots + k] <- s.values[lots + k] * keep
            setPendingFraction slot longTermFrom (pendingFraction slot longTermFrom s + added) s

let householdCash (s: LifeState) : float<usd> = usd s.values[s.layout.householdCash]
let setHouseholdCash (v: float<usd>) (s: LifeState) = s.values[s.layout.householdCash] <- float v

let contributionBasis (account: int) (s: LifeState) : float<usd> = usd s.values[s.layout.contributionBasis + account]

let setContributionBasis (account: int) (v: float<usd>) (s: LifeState) =
    s.values[s.layout.contributionBasis + account] <- float v

let hsaUnreimbursed (s: LifeState) : float<usd> = usd s.values[s.layout.hsaUnreimbursed]
let setHsaUnreimbursed (v: float<usd>) (s: LifeState) = s.values[s.layout.hsaUnreimbursed] <- float v

/// A grant's value at its reference (grant date or as-of date); zero when not yet made, vested or forfeited.
let grantValue (grant: int) (s: LifeState) : float<usd> = usd s.values[s.layout.grantValue + grant]
let setGrantValue (grant: int) (v: float<usd>) (s: LifeState) = s.values[s.layout.grantValue + grant] <- float v

/// The stock total-return index at the start of the grant's reference month.
let grantReferenceIndex (grant: int) (s: LifeState) : float = s.values[s.layout.grantReferenceIndex + grant]

let setGrantReferenceIndex (grant: int) (v: float) (s: LifeState) =
    s.values[s.layout.grantReferenceIndex + grant] <- v

let private field (offset: Layout -> int) (s: LifeState) : float<usd> = usd s.values[offset s.layout]
let private setField (offset: Layout -> int) (v: float<usd>) (s: LifeState) = s.values[offset s.layout] <- float v
let private addField (offset: Layout -> int) (v: float<usd>) (s: LifeState) = s.values[offset s.layout] <- s.values[offset s.layout] + float v

// The working-life accumulators of the calendar year so far.
let accumulatorYear (s: LifeState) : int = int s.values[s.layout.accumulatorYear]
let setAccumulatorYear (year: int) (s: LifeState) = s.values[s.layout.accumulatorYear] <- float year
let baseSalaryPaid = field _.baseSalaryPaid
let addBaseSalaryPaid = addField _.baseSalaryPaid
let bonusPaid = field _.bonusPaid
let addBonusPaid = addField _.bonusPaid
let vestingPaid = field _.vestingPaid
let addVestingPaid = addField _.vestingPaid
// Employee pre-tax deferrals, bonus deferral included.
let pretaxDeferrals = field _.pretaxDeferrals
let addPretaxDeferrals = addField _.pretaxDeferrals
let rothDeferrals = field _.rothDeferrals
let addRothDeferrals = addField _.rothDeferrals
// Employee contributions counted against the year's deferral limit.
let employeeContributions = field _.employeeContributions
let setEmployeeContributions = setField _.employeeContributions
// Employee contributions to the primary Person's own HSA.
let hsaEmployeeContributions = field _.hsaEmployeeContributions
let addHsaEmployeeContributions = addField _.hsaEmployeeContributions
let netProceeds = field _.netProceeds
let addNetProceeds = addField _.netProceeds
let allowanceKept = field _.allowanceKept
let addAllowanceKept = addField _.allowanceKept
let priorYearWages = field _.priorYearWages
let setPriorYearWages = setField _.priorYearWages

/// The annual employer contribution earned last year and not yet paid, and the month it is paid in.
let employerContributionOwed = field _.employerContributionOwed

let employerContributionPaidMonth (s: LifeState) : Month.Month =
    Month.Month(int s.values[s.layout.employerContributionPaidMonth])

let setEmployerContributionOwed (amount: float<usd>) (paidMonth: Month.Month) (s: LifeState) =
    s.values[s.layout.employerContributionOwed] <- float amount
    s.values[s.layout.employerContributionPaidMonth] <- float (Month.index paidMonth)

/// The year's wages as the Retirement Date's year counts them for tax: base salary less the primary Person's employee
/// pre-tax plan contributions and contributions to their own HSA, plus the bonus and vesting proceeds, gross.
let wagesSoFar (s: LifeState) : float<usd> =
    baseSalaryPaid s - pretaxDeferrals s - hsaEmployeeContributions s + bonusPaid s + vestingPaid s

/// The year's wages as the Social Security earnings record counts them (REQ-MC-3.19): wagesSoFar with the employee
/// pre-tax plan deferrals (salary and bonus) added back, since they are covered wages; contributions to the Person's own
/// HSA stay out.
let socialSecurityWagesSoFar (s: LifeState) : float<usd> = wagesSoFar s + pretaxDeferrals s

/// The year's gross wages, the next year's prior-year wages for the Roth catch-up test: the base salary, bonus and
/// vesting proceeds paid, nothing deducted.
let grossWagesSoFar (s: LifeState) : float<usd> = baseSalaryPaid s + bonusPaid s + vestingPaid s

let resetAccumulators (year: int) (s: LifeState) : unit =
    setAccumulatorYear year s
    for offset in
        [ s.layout.baseSalaryPaid
          s.layout.bonusPaid
          s.layout.vestingPaid
          s.layout.pretaxDeferrals
          s.layout.rothDeferrals
          s.layout.employeeContributions
          s.layout.hsaEmployeeContributions
          s.layout.netProceeds
          s.layout.allowanceKept ] do
        s.values[offset] <- 0.0

/// The primary Person's Social Security earnings recorded for a year from the as-of year; NaN outside the layout's
/// years.
let earnings (year: int) (s: LifeState) : float<usd> =
    let i = year - s.layout.earningsFirstYear
    if i < 0 || i >= s.layout.earningsYears then usd nan else usd s.values[s.layout.earnings + i]

let setEarnings (year: int) (amount: float<usd>) (s: LifeState) =
    let i = year - s.layout.earningsFirstYear
    if i >= 0 && i < s.layout.earningsYears then
        s.values[s.layout.earnings + i] <- float amount

let accountBalance (account: int) (s: LifeState) : float<usd> =
    let mutable total = 0.0<usd>
    for slot in s.layout.accountSlots[account] do
        total <- total + slotValue slot s
    total

/// Each account's balance at the last December 31 the Life closed (the Start State's before the first), the base of
/// the next year's required minimum distributions. Rescaling for a Retirement Life multiplies it by the account's
/// factor with the account's holdings.
let priorDecember31Balance (account: int) (s: LifeState) : float<usd> = usd s.values[s.layout.priorDecember31 + account]

let setPriorDecember31Balance (account: int) (v: float<usd>) (s: LifeState) =
    s.values[s.layout.priorDecember31 + account] <- float v

/// Records every account's balance now as its prior December 31 balance.
let recordDecember31Balances (s: LifeState) : unit =
    for a in 0 .. s.layout.accountCount - 1 do
        setPriorDecember31Balance a (accountBalance a s) s

/// The Portfolio less the HSA.
let countableWealth (s: LifeState) : float<usd> =
    let mutable total = householdCash s
    for slot in 0 .. s.layout.slotCount - 1 do
        if s.layout.accountKind[s.layout.slotAccount[slot]] <> Hsa then
            total <- total + slotValue slot s
    total

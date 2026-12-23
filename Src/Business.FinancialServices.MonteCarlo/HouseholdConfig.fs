module Business.FinancialServices.MonteCarlo.HouseholdConfig

open System
open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.StartState
open Business.FinancialServices.MonteCarlo.AssetClassMapping

type AccountKind =
    | Brokerage
    | EmployerPlan
    | Ira
    | RothIra
    | RothEmployerPlan
    | Hsa

module AccountKind =
    let all = [ Brokerage; EmployerPlan; Ira; RothIra; RothEmployerPlan; Hsa ]

    let toString (kind: AccountKind) =
        match kind with
        | Brokerage -> "Brokerage"
        | EmployerPlan -> "EmployerPlan"
        | Ira -> "Ira"
        | RothIra -> "RothIra"
        | RothEmployerPlan -> "RothEmployerPlan"
        | Hsa -> "Hsa"

    let fromString (raw: string) : AccountKind option = all |> List.tryFind (fun k -> toString k = raw)

    let fitsTaxTreatment (treatment: TaxTreatment) (kind: AccountKind) : bool =
        match treatment, kind with
        | TaxTreatment.Taxable, Brokerage -> true
        | TaxTreatment.TaxDeferred, (EmployerPlan | Ira) -> true
        | TaxTreatment.Roth, (RothIra | RothEmployerPlan) -> true
        | TaxTreatment.Hsa, Hsa -> true
        | _ -> false

    let isTaxDeferred (kind: AccountKind) = kind = EmployerPlan || kind = Ira

let private taxTreatmentText (treatment: TaxTreatment) =
    match treatment with
    | TaxTreatment.Taxable -> "Taxable"
    | TaxTreatment.TaxDeferred -> "TaxDeferred"
    | TaxTreatment.Roth -> "Roth"
    | TaxTreatment.Hsa -> "Hsa"

type Indexation =
    | ConsumerPrices
    | FixedNominal

type TargetMix = { stocks: float; bonds: float; cash: float }

type MonthlyContribution = { amountToday: float<usdToday>; indexation: Indexation }

type LumpContribution = { month: Month.Month; amount: float<usd> }

// The rules data's annual limit for the coverage and holder's age, less the employer's annual amount.
type HsaContribution = LimitLessEmployer of employerAnnualToday: float<usdToday>

type AccountConfig =
    { account: string
      kind: AccountKind option
      targetMix: TargetMix
      monthlyContribution: MonthlyContribution option
      lumpContributions: LumpContribution list
      hsaContribution: HsaContribution option }

type LedgerClassification =
    { householdCash: string list
      excludedCash: string list
      settledLiabilities: string list
      excludedLiabilities: string list }

type BaseSalary = { annual: float<usd>; effective: LocalDate; annualRaise: float }

type MatchTier = { deferralAtLeast: float; employerPercent: float }

type AgePlusServiceBand = { agePlusServiceAtLeast: float; percent: float }

type AnnualEmployerContribution =
    { payCap: float<usd>
      paidMonth: int
      bands: AgePlusServiceBand list }

type EmployerPlan =
    { account: string
      rothAccount: string option
      permitsPartialWithdrawalsAfterSeparation: bool
      pretaxDeferralPercent: float
      rothDeferralPercent: float
      bonusDeferralPercent: float
      matchSchedule: MatchTier list
      annualEmployerContribution: AnnualEmployerContribution option }

type Bonus = { percentOfPriorYearBase: float; paidMonth: int }

type OutstandingGrant =
    { grantDate: LocalDate
      valueOnAsOf: float<usd>
      vestingDate: LocalDate }

type AnnualGrant =
    { valueNominal: float<usd>
      monthOfYear: int
      dayOfMonth: int
      vestYears: int }

type Grants = { outstanding: OutstandingGrant list; annual: AnnualGrant option }

type Employment =
    { baseSalary: BaseSalary
      serviceStart: LocalDate
      takeHomeRate: float
      spendingAllowanceToday: float<usdToday>
      employerPlan: EmployerPlan
      bonus: Bonus option
      grants: Grants option }

type SpouseIncome =
    { monthlyToday: float<usdToday>
      indexation: Indexation
      endMonth: Month.Month }

type FloorStart =
    | StartsInMonth of Month.Month
    | StartsAtRetirementDate

type FloorEnd =
    | NoEnd
    | EndsAtRetirementDate
    | EndsInMonth of Month.Month

type FloorLine =
    { name: string
      monthlyToday: float<usdToday>
      indexation: Indexation
      startsAt: FloorStart
      endsAt: FloorEnd
      rentalExpenseOf: string option }

type LumpSumFunding =
    | Earnings
    | Portfolio

type LumpSum =
    { name: string
      amountToday: float<usdToday>
      month: Month.Month
      funding: LumpSumFunding }

type LoanConfig =
    { name: string
      balance: float<usd>
      annualRate: float
      monthlyPayment: float<usd>
      nextPaymentMonth: Month.Month
      financesRental: string option
      ledgerLiability: string option }

type RentStep = { from: Month.Month; monthly: float<usd> }

type DepreciationAsset =
    { name: string
      basis: float<usd>
      placedInService: Month.Month }

type Rental =
    { property: string
      rent: RentStep list
      depreciationAssets: DepreciationAsset list }

type FutureEarnings =
    | WageBase
    | AmountToday of annualToday: float<usdToday>

type ClaimingAge = { years: int; months: int }

type SocialSecurityPerson =
    { earningsRecord: Map<int, float<usd>>
      claimingAge: ClaimingAge }

type SocialSecurity =
    { primary: SocialSecurityPerson
      primaryFutureEarnings: FutureEarnings
      spouse: SocialSecurityPerson }

type CarriedFromWorkingLife =
    { suspendedRentalLosses: float<usd>
      capitalLossCarryforward: float<usd>
      hsaUnreimbursedExpenses: float<usd> }

type HsaCoverage =
    | SelfOnly
    | Family

type Healthcare =
    { benchmarkPremiumAge21Today: float<usdToday>
      hsaCoverage: HsaCoverage
      outOfPocketPerPersonYearToday: float<usdToday>
      supplementalPerPersonMonthlyToday: float<usdToday>
      acaTaxHouseholdByYear: Map<int, int> }

/// How the annual plan is made: on the year's totals (Estimate, the default), or by rehearsing the
/// remaining months through the month rules (Projection).
type PlanMethod =
    | Estimate
    | Projection

let planMethodName (m: PlanMethod) : string =
    match m with
    | Estimate -> "estimate"
    | Projection -> "projection"

type Policy =
    { name: string
      planMethod: PlanMethod
      cashBucketYears: float
      bondBucketYears: float
      acaCapMargin: float<usd>
      bracketFillTopRate: float
      // The conversion parameter: for each year it names, the amount to convert to Roth that year, in that year's
      // dollars; a year it does not name converts nothing.
      rothConversions: Map<int, float<usd>>
      rollRothEmployerPlanAtRetirement: bool }

type Replays = { startMonths: Month.Month list; minimumWindowYears: int }

type ParameterUncertaintySd = { stocks: float; bonds: float }

/// One band of the Requirement's grid: its step, and the amount up to which it applies (None for the last band, which
/// runs to the ceiling).
type GridBand =
    { step: float<usdToday>
      upTo: float<usdToday> option }

type TestParameters =
    { maxFailureRate: float
      minStressFreeShare: float
      correlations: float list
      decidingAssumptionSet: string
      assumptionSets: string list
      searchStart: Month.Month option
      searchEnd: Month.Month
      // The months of the year (1 to 12) whose first days are candidates.
      candidateMonths: int list
      gridBands: GridBand list
      gridCeiling: float<usdToday>
      // The Available search's ceiling; None is the ceiling.
      availableCeiling: float<usdToday> option
      // How many grid amounts directly above the least passing one the search tests to confirm it.
      confirmationCount: int
      lives: int
      replays: Replays
      realDiscountRate: float
      withdrawalTaxRate: float
      drawdownDepth: float
      fundedRatioMinimum: float
      fatTails: bool
      degreesOfFreedom: float
      parameterUncertaintySd: ParameterUncertaintySd }

// The medical trend and real-wage differential stay None when not configured: their defaults are the rules data's.
type Economy =
    { inflationAtAsOf: float
      chainedCpiGap: float
      medicalTrendOverCpi: float option
      realWageDifferential: float option }

type Configuration =
    { primaryPerson: string
      spousePerson: string
      horizonAge: int
      state: string
      accounts: AccountConfig list
      assetClassMapping: AssetClassMapping
      ledger: LedgerClassification
      employment: Employment
      spouseIncome: SpouseIncome option
      floor: FloorLine list
      lumpSums: LumpSum list
      loans: LoanConfig list
      loanBalanceTolerance: float<usdToday>
      rental: Rental option
      socialSecurity: SocialSecurity
      carriedFromWorkingLife: CarriedFromWorkingLife
      healthcare: Healthcare
      policy: Policy
      test: TestParameters
      economy: Economy }

let defaultBonusDeferralPercent = 0.0
let defaultVestYears = 3
let defaultDegreesOfFreedom = 5.0

/// The grid's default bands: $25,000 steps up to $1,000,000, then $50,000 steps to the ceiling.
let defaultGridBands: GridBand list =
    [ { step = 25000.0<usdToday>; upTo = Some 1000000.0<usdToday> }
      { step = 50000.0<usdToday>; upTo = None } ]

/// The Available search's ceiling: the configured one, or the ceiling.
let availableCeilingOf (t: TestParameters) : float<usdToday> = t.availableCeiling |> Option.defaultValue t.gridCeiling

let defaultConfirmationCount = 2

let defaultChainedCpiGap = 0.002
/// The bracket the bracket fill reaches when none is configured: the 12% bracket.
let defaultBracketFillTopRate = 0.12
let defaultTaxHouseholdSize = 2

let noneCarried =
    { suspendedRentalLosses = 0.0<usd>
      capitalLossCarryforward = 0.0<usd>
      hsaUnreimbursedExpenses = 0.0<usd> }

type PersonRole =
    | Primary
    | Spouse

// A brokerage account may be held jointly; every other account has one owner.
type AccountOwner =
    | OwnedBy of PersonRole
    | Household

type ClassifiedLine = { line: Line; assetClass: AssetClass }

type HouseholdAccount =
    { accountName: string
      kind: AccountKind
      owner: AccountOwner
      taxTreatment: TaxTreatment
      contributionBasis: float<usdToday>
      lines: ClassifiedLine list
      configuration: AccountConfig }

type HouseholdConfig =
    private
        { configuration: Configuration
          startState: StartState
          primary: Person
          spouse: Person
          accounts: HouseholdAccount list
          excludedAccounts: string list
          searchStart: Month.Month
          lastMonth: Month.Month }

let configuration (h: HouseholdConfig) = h.configuration
let startState (h: HouseholdConfig) = h.startState
let primary (h: HouseholdConfig) = h.primary
let spouse (h: HouseholdConfig) = h.spouse
let accounts (h: HouseholdConfig) = h.accounts
// Investment Accounts none of whose owners is the primary Person or the spouse: not the household's money, so not in
// the Portfolio. The Run's report names them.
let excludedAccounts (h: HouseholdConfig) = h.excludedAccounts
let searchStart (h: HouseholdConfig) = h.searchStart
let searchEnd (h: HouseholdConfig) = h.configuration.test.searchEnd
let firstMonth (h: HouseholdConfig) = h.startState |> StartState.asOf |> Month.ofDate
let lastMonth (h: HouseholdConfig) = h.lastMonth

let person (role: PersonRole) (h: HouseholdConfig) : Person =
    match role with
    | Primary -> h.primary
    | Spouse -> h.spouse

let brokerageAccounts (h: HouseholdConfig) : HouseholdAccount list =
    h.accounts |> List.filter (fun a -> a.kind = Brokerage)

let private ledgerTotal (codes: string list) (balances: LedgerBalance list) : float<usdToday> =
    balances |> List.filter (fun b -> codes |> List.contains b.code) |> List.sumBy _.balance

let householdCash (h: HouseholdConfig) : float<usdToday> =
    h.startState |> StartState.cashAccounts |> ledgerTotal h.configuration.ledger.householdCash

let settledLiabilities (h: HouseholdConfig) : float<usdToday> =
    h.startState |> StartState.liabilities |> ledgerTotal h.configuration.ledger.settledLiabilities

// Household cash at the start: the household cash accounts' balances less the liabilities settled from them.
let householdCashAtStart (h: HouseholdConfig) : float<usdToday> = householdCash h - settledLiabilities h

let taxHouseholdSize (year: int) (h: HouseholdConfig) : int =
    h.configuration.healthcare.acaTaxHouseholdByYear |> Map.tryFind year |> Option.defaultValue defaultTaxHouseholdSize

// ---- validation ----

let private outOfRange (item: string) (value: string) (expected: string) = HouseholdValueOutOfRange(item, value, expected)

let private text (value: float) = value.ToString("R", Globalization.CultureInfo.InvariantCulture)

let private problemUnless (ok: bool) (problem: unit -> MonteCarloError) : MonteCarloError list =
    if ok then [] else [ problem () ]

let private fraction (item: string) (value: float) =
    problemUnless (value >= 0.0 && value <= 1.0) (fun () -> outOfRange item (text value) "between 0 and 1")

let private nonNegative (item: string) (value: float) =
    problemUnless (value >= 0.0) (fun () -> outOfRange item (text value) "zero or more")

let private positive (item: string) (value: float) =
    problemUnless (value > 0.0) (fun () -> outOfRange item (text value) "more than zero")

// The grid's bands: not empty; every step above zero; the ends increasing from above zero, given on every band but
// the last and not on the last; the ceiling at least the first band's step, the Available ceiling at least that and at
// most the ceiling; the confirmation count zero or more.
let private gridBandProblems (t: TestParameters) : MonteCarloError list =
    let bands = t.gridBands |> List.toArray
    let last = bands.Length - 1
    let bandProblems (i: int) (band: GridBand) =
        let item = $"test.gridBands[{i}]"
        let previousEnd = if i = 0 then Some 0.0<usdToday> else bands.[i - 1].upTo
        [ positive $"{item}.step" (float band.step)
          (match band.upTo with
           | None when i < last -> [ outOfRange $"{item}.upTo" "none" "an end, which every band but the last gives" ]
           | Some upTo when i = last -> [ outOfRange $"{item}.upTo" (text (float upTo)) "none: the last band runs to the ceiling" ]
           | Some upTo ->
               match previousEnd with
               | Some before when upTo <= before ->
                   let expected = if i = 0 then "more than zero" else $"more than the end before it, {text (float before)}"
                   [ outOfRange $"{item}.upTo" (text (float upTo)) expected ]
               | _ -> []
           | None -> []) ]
        |> List.concat
    let countProblems =
        problemUnless (t.confirmationCount >= 0) (fun () ->
            outOfRange "test.confirmationCount" (string t.confirmationCount) "a whole number of zero or more")
    match bands with
    | [||] -> outOfRange "test.gridBands" "empty" "at least one band" :: countProblems
    | _ ->
        let firstStep = bands.[0].step
        [ yield! countProblems
          yield! bands |> Array.mapi bandProblems |> List.concat
          if firstStep > 0.0<usdToday> then
              yield!
                  problemUnless (t.gridCeiling >= firstStep) (fun () ->
                      outOfRange "test.gridCeiling" (text (float t.gridCeiling)) "at least the first grid band's step")
              match t.availableCeiling with
              | Some available ->
                  yield!
                      problemUnless (available >= firstStep && available <= t.gridCeiling) (fun () ->
                          outOfRange
                              "test.availableCeiling"
                              (text (float available))
                              "at least the first grid band's step and at most the grid ceiling")
              | None -> () ]

let private monthOfYear (item: string) (value: int) =
    problemUnless (value >= 1 && value <= 12) (fun () -> outOfRange item (string value) "a month from 1 to 12")

let private repeatedNames (names: string list) = names |> List.countBy id |> List.filter (fun (_, n) -> n > 1) |> List.map fst

let private personProblems (startState: StartState) (c: Configuration) : MonteCarloError list =
    [ problemUnless (startState |> tryPerson c.primaryPerson |> Option.isSome) (fun () ->
          HouseholdPersonNotInStartState("primary", c.primaryPerson))
      problemUnless (startState |> tryPerson c.spousePerson |> Option.isSome) (fun () ->
          HouseholdPersonNotInStartState("spouse", c.spousePerson))
      problemUnless (c.primaryPerson <> c.spousePerson) (fun () -> HouseholdPersonsAreTheSame c.primaryPerson) ]
    |> List.concat

let private roleOf (c: Configuration) (name: string) : PersonRole option =
    if name = c.primaryPerson then Some Primary
    elif name = c.spousePerson then Some Spouse
    else None

// An account is the household's when at least one of its owners is the primary Person or the spouse.
let private isHouseholds (c: Configuration) (account: InvestmentAccount) : bool =
    account.owners |> List.exists (fun owner -> (roleOf c owner).IsSome)

let private ownerOf (c: Configuration) (account: InvestmentAccount) (kind: AccountKind) : Result<AccountOwner, MonteCarloError> =
    let roles = account.owners |> List.map (roleOf c)
    match kind, roles with
    | Brokerage, [ Some role ] -> Ok(OwnedBy role)
    | Brokerage, _ -> Ok Household
    | _, [ Some role ] -> Ok(OwnedBy role)
    | _ ->
        let owners = String.Join(", ", account.owners)
        Error(HouseholdAccountOwnerNotPrimaryOrSpouse(account.accountName, owners))

let private targetMixProblems (config: AccountConfig) : MonteCarloError list =
    let mix = config.targetMix
    let parts = [ mix.stocks; mix.bonds; mix.cash ]
    let sum = parts |> List.sum
    problemUnless (parts |> List.forall (fun p -> p >= 0.0) && abs (sum - 1.0) <= 1e-9) (fun () ->
        HouseholdTargetMixInvalid config.account)

let private accountConfigProblems (config: AccountConfig) : MonteCarloError list =
    let item = $"accounts[{config.account}]"
    [ targetMixProblems config
      config.monthlyContribution
      |> Option.map (fun m -> nonNegative $"{item}.monthlyContribution.amountToday" (float m.amountToday))
      |> Option.defaultValue []
      config.lumpContributions |> List.collect (fun l -> nonNegative $"{item}.lumpContributions.amount" (float l.amount))
      match config.hsaContribution, config.kind with
      | Some _, Some kind when kind <> Hsa -> [ HouseholdHsaContributionOnNonHsaAccount config.account ]
      | Some(LimitLessEmployer employer), _ -> nonNegative $"{item}.hsaContribution.employerAnnualToday" (float employer)
      | None, _ -> [] ]
    |> List.concat

let private classifyAccount
    (c: Configuration)
    (account: InvestmentAccount)
    : Result<HouseholdAccount, MonteCarloError list> =
    let configured = c.accounts |> List.tryFind (fun a -> a.account = account.accountName)
    match configured |> Option.bind _.kind with
    | None -> Error [ HouseholdAccountKindMissing account.accountName ]
    | Some kind when not (kind |> AccountKind.fitsTaxTreatment account.taxTreatment) ->
        let kindText = AccountKind.toString kind
        let treatmentText = taxTreatmentText account.taxTreatment
        Error [ HouseholdAccountKindAtOddsWithTaxTreatment(account.accountName, kindText, treatmentText) ]
    | Some kind ->
        let config = configured.Value
        let owner = ownerOf c account kind
        let lines =
            account.lines
            |> List.map (fun line ->
                match line |> classify c.assetClassMapping with
                | Some Cash when account.taxTreatment = TaxTreatment.Taxable && line.reportedCostBasis.IsNone ->
                    // REQ-MC-2.6: a taxable cash line with no reported basis takes its market value as its basis.
                    Ok { line = { line with reportedCostBasis = Some line.marketValue }; assetClass = Cash }
                | Some assetClass -> Ok { line = line; assetClass = assetClass }
                | None -> Error(HouseholdLineUnmapped(account.accountName, line.securityName)))
        let basisProblems =
            if account.taxTreatment = TaxTreatment.Taxable then
                account.lines
                |> List.filter (fun line ->
                    line.reportedCostBasis.IsNone && (line |> classify c.assetClassMapping) <> Some Cash)
                |> List.map (fun line -> HouseholdTaxableLineWithoutCostBasis(account.accountName, line.securityName))
            else
                []
        let problems =
            [ (match owner with
               | Error e -> [ e ]
               | Ok _ -> [])
              lines |> List.choose (function Error e -> Some e | Ok _ -> None)
              basisProblems ]
            |> List.concat
        match owner, problems with
        | Ok owner, [] ->
            Ok
                { accountName = account.accountName
                  kind = kind
                  owner = owner
                  taxTreatment = account.taxTreatment
                  contributionBasis = contributionBasisOrZero account
                  lines = lines |> List.choose (function Ok l -> Some l | Error _ -> None)
                  configuration = config }
        | _ -> Error problems

let private accountNameProblems (startState: StartState) (c: Configuration) : MonteCarloError list =
    let known = startState |> investmentAccounts |> List.map _.accountName
    [ c.accounts |> List.map _.account |> repeatedNames |> List.map HouseholdAccountConfiguredTwice
      c.accounts
      |> List.filter (fun a -> not (known |> List.contains a.account))
      |> List.map (fun a -> HouseholdAccountNotInStartState a.account)
      c.accounts |> List.collect accountConfigProblems ]
    |> List.concat

let private brokerageMixProblems (accounts: HouseholdAccount list) : MonteCarloError list =
    match accounts |> List.filter (fun a -> a.kind = Brokerage) with
    | [] -> []
    | first :: rest ->
        rest
        |> List.filter (fun a -> a.configuration.targetMix <> first.configuration.targetMix)
        |> List.map (fun a -> HouseholdBrokerageTargetMixesDiffer a.accountName)

let private ledgerProblems (startState: StartState) (c: Configuration) : MonteCarloError list =
    let cashCodes = startState |> cashAccounts |> List.map _.code
    let liabilityCodes = startState |> liabilities |> List.map _.code
    let loanLiabilities = c.loans |> List.choose _.ledgerLiability
    let namesOnly (item: string) (allowed: string list) (codes: string list) =
        codes
        |> List.filter (fun code -> not (allowed |> List.contains code))
        |> List.map (fun code -> HouseholdLedgerCodeNotInStartState(item, code))
    let classifiedOnce (unclassified: LedgerBalance -> MonteCarloError) (balances: LedgerBalance list) (classified: string list) =
        [ classified |> repeatedNames |> List.map HouseholdLedgerAccountClassifiedTwice
          balances |> List.filter (fun b -> not (classified |> List.contains b.code)) |> List.map unclassified ]
        |> List.concat
    [ c.ledger.householdCash |> namesOnly "ledger.householdCash" cashCodes
      c.ledger.excludedCash |> namesOnly "ledger.excludedCash" cashCodes
      c.ledger.settledLiabilities |> namesOnly "ledger.settledLiabilities" liabilityCodes
      c.ledger.excludedLiabilities |> namesOnly "ledger.excludedLiabilities" liabilityCodes
      loanLiabilities |> namesOnly "loans.ledgerLiability" liabilityCodes
      classifiedOnce
          (fun b -> HouseholdCashAccountUnclassified(b.code, b.name))
          (startState |> cashAccounts)
          (c.ledger.householdCash @ c.ledger.excludedCash)
      classifiedOnce
          (fun b -> HouseholdLiabilityUnclassified(b.code, b.name))
          (startState |> liabilities)
          (c.ledger.settledLiabilities @ c.ledger.excludedLiabilities @ loanLiabilities) ]
    |> List.concat

let private loanProblems (startState: StartState) (c: Configuration) (loan: LoanConfig) : MonteCarloError list =
    let item = $"loans[{loan.name}]"
    let asOfMonth = startState |> StartState.asOf |> Month.ofDate
    let toleranceProblem =
        match loan.ledgerLiability with
        | None -> []
        | Some code ->
            match startState |> liabilities |> List.tryFind (fun b -> b.code = code) with
            | None -> []
            | Some ledger ->
                let loanBalance = float loan.balance
                let ledgerBalance = float ledger.balance
                problemUnless (abs (loanBalance - ledgerBalance) <= float c.loanBalanceTolerance) (fun () ->
                    HouseholdLoanBalanceOutsideTolerance(loan.name, loanBalance, ledgerBalance))
    let termsValid = loan.balance > 0.0<usd> && loan.annualRate >= 0.0 && loan.monthlyPayment > 0.0<usd>
    [ positive $"{item}.balance" (float loan.balance)
      nonNegative $"{item}.annualRate" loan.annualRate
      positive $"{item}.monthlyPayment" (float loan.monthlyPayment)
      problemUnless (loan.nextPaymentMonth >= asOfMonth) (fun () ->
          outOfRange $"{item}.nextPaymentMonth" (Month.toString loan.nextPaymentMonth) "the as-of month or later")
      problemUnless
          (not termsValid
           || (Loan.amortisation loan.balance loan.annualRate loan.monthlyPayment loan.nextPaymentMonth).IsSome)
          (fun () -> HouseholdLoanNeverPaidOff loan.name)
      toleranceProblem ]
    |> List.concat

let private rentalNameProblems (startState: StartState) (c: Configuration) : MonteCarloError list =
    let isOwnedRental (name: string) =
        startState
        |> properties
        |> List.exists (fun p -> p.propertyName = name && p.propertyUse = PropertyUse.Rental && p.ownedOnAsOf)
    let configuredRental = c.rental |> Option.map _.property
    let namesTheRental (item: string) (name: string) =
        problemUnless (configuredRental = Some name) (fun () -> HouseholdRentalPropertyInvalid(item, name))
    [ configuredRental
      |> Option.map (fun name -> problemUnless (isOwnedRental name) (fun () -> HouseholdRentalPropertyInvalid("rental.property", name)))
      |> Option.defaultValue []
      c.floor
      |> List.collect (fun line ->
          line.rentalExpenseOf
          |> Option.map (namesTheRental $"floor[{line.name}].rentalExpenseOf")
          |> Option.defaultValue [])
      c.loans
      |> List.collect (fun loan ->
          loan.financesRental
          |> Option.map (namesTheRental $"loans[{loan.name}].financesRental")
          |> Option.defaultValue []) ]
    |> List.concat

let private employmentProblems (startState: StartState) (c: Configuration) : MonteCarloError list =
    let e = c.employment
    let plan = e.employerPlan
    let asOf = startState |> StartState.asOf
    let primaryOwned (kind: AccountKind) (item: string) (name: string) =
        let account = startState |> investmentAccounts |> List.tryFind (fun a -> a.accountName = name)
        let configured = c.accounts |> List.tryFind (fun a -> a.account = name) |> Option.bind _.kind
        let ownedByPrimary = account |> Option.exists (fun a -> a.owners = [ c.primaryPerson ])
        problemUnless (configured = Some kind && ownedByPrimary) (fun () ->
            HouseholdNamedAccountInvalid(item, name, AccountKind.toString kind))
    [ primaryOwned EmployerPlan "employment.employerPlan.account" plan.account
      plan.rothAccount
      |> Option.map (primaryOwned RothEmployerPlan "employment.employerPlan.rothAccount")
      |> Option.defaultValue []
      positive "employment.baseSalary.annual" (float e.baseSalary.annual)
      problemUnless (e.baseSalary.annualRaise > -1.0) (fun () ->
          outOfRange "employment.baseSalary.annualRaise" (text e.baseSalary.annualRaise) "more than −1")
      fraction "employment.takeHomeRate" e.takeHomeRate
      nonNegative "employment.spendingAllowanceToday" (float e.spendingAllowanceToday)
      fraction "employment.employerPlan.pretaxDeferralPercent" plan.pretaxDeferralPercent
      fraction "employment.employerPlan.rothDeferralPercent" plan.rothDeferralPercent
      fraction "employment.employerPlan.bonusDeferralPercent" plan.bonusDeferralPercent
      problemUnless (plan.rothDeferralPercent = 0.0 || plan.rothAccount.IsSome) (fun () ->
          HouseholdItemMissing "employment.employerPlan.rothAccount")
      plan.matchSchedule
      |> List.collect (fun m ->
          fraction "employment.employerPlan.match.deferralAtLeast" m.deferralAtLeast
          @ fraction "employment.employerPlan.match.employerPercent" m.employerPercent)
      plan.annualEmployerContribution
      |> Option.map (fun a ->
          nonNegative "employment.employerPlan.annualEmployerContribution.payCap" (float a.payCap)
          @ monthOfYear "employment.employerPlan.annualEmployerContribution.paidMonth" a.paidMonth
          @ (a.bands |> List.collect (fun b -> fraction "employment.employerPlan.annualEmployerContribution.bands.percent" b.percent)))
      |> Option.defaultValue []
      e.bonus
      |> Option.map (fun b -> nonNegative "employment.bonus.percentOfPriorYearBase" b.percentOfPriorYearBase @ monthOfYear "employment.bonus.paidMonth" b.paidMonth)
      |> Option.defaultValue []
      e.grants
      |> Option.map (fun g ->
          (g.outstanding
           |> List.collect (fun o ->
               nonNegative "employment.grants.outstanding.valueOnAsOf" (float o.valueOnAsOf)
               @ problemUnless (o.vestingDate > asOf) (fun () ->
                   outOfRange "employment.grants.outstanding.vestingDate" (o.vestingDate.ToString("uuuu-MM-dd", null)) "after the as-of date")))
          @ (g.annual
             |> Option.map (fun a ->
                 nonNegative "employment.grants.annual.valueNominal" (float a.valueNominal)
                 @ problemUnless (a.vestYears >= 1) (fun () -> outOfRange "employment.grants.annual.vestYears" (string a.vestYears) "1 or more"))
             |> Option.defaultValue []))
      |> Option.defaultValue [] ]
    |> List.concat

let private floorAndLumpSumProblems (c: Configuration) : MonteCarloError list =
    [ c.floor
      |> List.collect (fun line ->
          nonNegative $"floor[{line.name}].monthlyToday" (float line.monthlyToday)
          @ (match line.startsAt, line.endsAt with
             | StartsInMonth s, EndsInMonth e when e < s -> [ HouseholdFloorLineEndsBeforeStart line.name ]
             | _ -> []))
      c.lumpSums |> List.collect (fun l -> nonNegative $"lumpSums[{l.name}].amountToday" (float l.amountToday))
      c.rental
      |> Option.map (fun r ->
          (r.rent |> List.collect (fun s -> nonNegative "rental.rent.monthly" (float s.monthly)))
          @ (r.rent |> List.map _.from |> List.countBy id |> List.filter (fun (_, n) -> n > 1)
             |> List.map (fun (m, _) -> outOfRange "rental.rent.from" (Month.toString m) "a month given once"))
          @ (r.depreciationAssets |> List.collect (fun d -> nonNegative $"rental.depreciationAssets[{d.name}].basis" (float d.basis))))
      |> Option.defaultValue []
      c.spouseIncome
      |> Option.map (fun s -> nonNegative "spouseIncome.monthlyToday" (float s.monthlyToday))
      |> Option.defaultValue [] ]
    |> List.concat

let private socialSecurityProblems (startState: StartState) (c: Configuration) : MonteCarloError list =
    let asOfYear = (startState |> StartState.asOf).Year
    let claiming (item: string) (age: ClaimingAge) =
        let months = 12 * age.years + age.months
        problemUnless (age.months >= 0 && age.months < 12 && months >= 62 * 12 && months <= 70 * 12) (fun () ->
            outOfRange item $"{age.years} years {age.months} months" "from 62 years to 70 years")
    [ c.socialSecurity.primary.earningsRecord
      |> Map.toList
      |> List.filter (fun (year, _) -> year >= asOfYear)
      |> List.map (fun (year, _) -> HouseholdItemUnrecognised $"socialSecurity.primary.earningsRecord.{year}")
      c.socialSecurity.primary.earningsRecord
      |> Map.toList
      |> List.collect (fun (year, v) -> nonNegative $"socialSecurity.primary.earningsRecord.{year}" (float v))
      c.socialSecurity.spouse.earningsRecord
      |> Map.toList
      |> List.collect (fun (year, v) -> nonNegative $"socialSecurity.spouse.earningsRecord.{year}" (float v))
      (match c.socialSecurity.primaryFutureEarnings with
       | AmountToday amount -> nonNegative "socialSecurity.primary.futureEarnings.annualToday" (float amount)
       | WageBase -> [])
      claiming "socialSecurity.primary.claimingAge" c.socialSecurity.primary.claimingAge
      claiming "socialSecurity.spouse.claimingAge" c.socialSecurity.spouse.claimingAge ]
    |> List.concat

let private parameterProblems (startState: StartState) (c: Configuration) (searchStart: Month.Month option) (lastMonth: Month.Month option) =
    let t = c.test
    let asOf = startState |> StartState.asOf
    let p = c.policy
    let carried = c.carriedFromWorkingLife
    let h = c.healthcare
    [ fraction "test.maxFailureRate" t.maxFailureRate
      fraction "test.minStressFreeShare" t.minStressFreeShare
      problemUnless
          (t.correlations.Length = 2
           && t.correlations |> List.exists (fun x -> x < 0.0)
           && t.correlations |> List.exists (fun x -> x > 0.0)
           && t.correlations |> List.forall (fun x -> x >= -1.0 && x <= 1.0))
          (fun () -> HouseholdCorrelationsInvalid(t.correlations |> List.map text |> fun xs -> String.Join(", ", xs)))
      problemUnless (not t.assumptionSets.IsEmpty) (fun () -> outOfRange "test.assumptionSets" "empty" "at least one Assumption Set")
      t.assumptionSets |> repeatedNames |> List.map (fun n -> outOfRange "test.assumptionSets" n "each set named once")
      problemUnless (t.assumptionSets |> List.contains t.decidingAssumptionSet) (fun () ->
          HouseholdDecidingSetNotTested t.decidingAssumptionSet)
      (match searchStart with
       | Some start ->
           let startDate = LocalDate(Month.year start, Month.monthOfYear start, 1)
           problemUnless (start <= t.searchEnd) (fun () ->
               HouseholdSearchRangeInvalid(Month.toString start, Month.toString t.searchEnd))
           @ problemUnless (startDate >= asOf) (fun () ->
               outOfRange "test.searchStart" (Month.toString start) "a month beginning on or after the as-of date")
       | None -> [])
      (match lastMonth with
       | Some last ->
           problemUnless (t.searchEnd <= last) (fun () ->
               outOfRange "test.searchEnd" (Month.toString t.searchEnd) "a month before the Horizon")
       | None -> [])
      problemUnless (not t.candidateMonths.IsEmpty) (fun () -> outOfRange "test.candidateMonths" "empty" "at least one month 1 to 12")
      t.candidateMonths
      |> List.filter (fun m -> m < 1 || m > 12)
      |> List.map (fun m -> outOfRange "test.candidateMonths" (string m) "a month 1 to 12")
      t.candidateMonths
      |> List.countBy id
      |> List.filter (fun (_, n) -> n > 1)
      |> List.map (fun (m, _) -> outOfRange "test.candidateMonths" (string m) "each month named once")
      (match searchStart with
       | Some start when start <= t.searchEnd && not t.candidateMonths.IsEmpty ->
           let count = Month.monthsFrom start t.searchEnd + 1
           let anyConfigured =
               Seq.init count (fun i -> start |> Month.addMonths i)
               |> Seq.exists (fun m -> t.candidateMonths |> List.contains (Month.monthOfYear m))
           problemUnless anyConfigured (fun () ->
               outOfRange "test.candidateMonths" (String.Join(", ", t.candidateMonths)) "a month the search range holds")
       | _ -> [])
      gridBandProblems t
      problemUnless (t.lives > 0) (fun () -> outOfRange "test.lives" (string t.lives) "more than zero")
      problemUnless (t.replays.minimumWindowYears > 0) (fun () ->
          outOfRange "test.replays.minimumWindowYears" (string t.replays.minimumWindowYears) "more than zero")
      problemUnless (t.realDiscountRate > -1.0) (fun () -> outOfRange "test.realDiscountRate" (text t.realDiscountRate) "more than −1")
      fraction "test.withdrawalTaxRate" t.withdrawalTaxRate
      fraction "test.drawdownDepth" t.drawdownDepth
      nonNegative "test.fundedRatioMinimum" t.fundedRatioMinimum
      problemUnless (t.degreesOfFreedom > 2.0) (fun () -> HouseholdDegreesOfFreedomNotAboveTwo t.degreesOfFreedom)
      nonNegative "test.parameterUncertaintySd.stocks" t.parameterUncertaintySd.stocks
      nonNegative "test.parameterUncertaintySd.bonds" t.parameterUncertaintySd.bonds
      nonNegative "policy.cashBucketYears" p.cashBucketYears
      nonNegative "policy.bondBucketYears" p.bondBucketYears
      nonNegative "policy.acaCapMargin" (float p.acaCapMargin)
      fraction "policy.bracketFillTopRate" p.bracketFillTopRate
      p.rothConversions
      |> Map.toList
      |> List.collect (fun (year, amount) -> nonNegative $"policy.rothConversions.{year}" (float amount))
      nonNegative "carriedFromWorkingLife.suspendedRentalLosses" (float carried.suspendedRentalLosses)
      nonNegative "carriedFromWorkingLife.capitalLossCarryforward" (float carried.capitalLossCarryforward)
      nonNegative "carriedFromWorkingLife.hsaUnreimbursedExpenses" (float carried.hsaUnreimbursedExpenses)
      nonNegative "healthcare.benchmarkPremiumAge21Today" (float h.benchmarkPremiumAge21Today)
      nonNegative "healthcare.outOfPocketPerPersonYearToday" (float h.outOfPocketPerPersonYearToday)
      nonNegative "healthcare.supplementalPerPersonMonthlyToday" (float h.supplementalPerPersonMonthlyToday)
      h.acaTaxHouseholdByYear
      |> Map.toList
      |> List.collect (fun (year, size) ->
          problemUnless (size >= 1) (fun () -> outOfRange $"healthcare.acaTaxHouseholdByYear.{year}" (string size) "1 or more"))
      nonNegative "loanBalanceTolerance" (float c.loanBalanceTolerance)
      problemUnless (c.economy.inflationAtAsOf > -1.0) (fun () ->
          outOfRange "economy.inflationAtAsOf" (text c.economy.inflationAtAsOf) "more than −1") ]
    |> List.concat

/// Checks the configuration against itself and the Start State, and returns every problem found, each named.
let create (startState: StartState) (c: Configuration) : Result<HouseholdConfig, MonteCarloError list> =
    let primary = startState |> tryPerson c.primaryPerson
    let spouse = startState |> tryPerson c.spousePerson
    let lastMonth = primary |> Option.map (fun p -> Ages.horizonLastMonth p.birthdate c.horizonAge)
    let searchStart =
        match c.test.searchStart with
        | Some start -> Some start
        | None -> primary |> Option.map (fun p -> Ages.firstMonthAtAge p.birthdate 55 0)
    let households, excluded = startState |> investmentAccounts |> List.partition (isHouseholds c)
    let classified = households |> List.map (classifyAccount c)
    let accounts = classified |> List.choose (function Ok a -> Some a | Error _ -> None)
    let asOfMonth = startState |> StartState.asOf |> Month.ofDate
    let problems =
        [ personProblems startState c
          problemUnless (c.horizonAge > 0 && lastMonth |> Option.forall (fun last -> last >= asOfMonth)) (fun () ->
              outOfRange "horizonAge" (string c.horizonAge) "an age the primary Person reaches after the as-of date")
          accountNameProblems startState c
          classified |> List.collect (function Error es -> es | Ok _ -> [])
          brokerageMixProblems accounts
          ledgerProblems startState c
          c.loans |> List.collect (loanProblems startState c)
          rentalNameProblems startState c
          employmentProblems startState c
          floorAndLumpSumProblems c
          socialSecurityProblems startState c
          parameterProblems startState c searchStart lastMonth ]
        |> List.concat
    match problems, primary, spouse, searchStart, lastMonth with
    | [], Some primary, Some spouse, Some searchStart, Some lastMonth ->
        Ok
            { configuration = c
              startState = startState
              primary = primary
              spouse = spouse
              accounts = accounts
              excludedAccounts = excluded |> List.map _.accountName
              searchStart = searchStart
              lastMonth = lastMonth }
    | _ -> Error problems

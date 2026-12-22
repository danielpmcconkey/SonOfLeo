module Ui.InterfaceBridge.InterfaceContracts.MonteCarloHouseholdContracts

open NodaTime
open Ui.InterfaceBridge.InterfaceContracts.PersonContracts
open Ui.InterfaceBridge.InterfaceContracts.AccountContracts
open Ui.InterfaceBridge.InterfaceContracts.PositionsContracts

// The household configuration file. An option field is an optional item; every other field is required. Months are
// "YYYY-MM", dates "YYYY-MM-DD"; an amount whose name ends in Today is in the as-of date's dollars.

type PersonsInput = { primary: string; spouse: string }

type TargetMixInput = { stocks: float; bonds: float; cash: float }

type MonthlyContributionInput = { amountToday: float; indexation: string }

type LumpContributionInput = { month: string; amount: float }

type HsaContributionInput = { mode: string; employerAnnualToday: float }

// kind is optional here so that an account without one is named by its account, not by its place in the list.
type HouseholdAccountInput =
    { account: string
      kind: string option
      targetMix: TargetMixInput
      monthlyContribution: MonthlyContributionInput option
      lumpContributions: LumpContributionInput list option
      hsaContribution: HsaContributionInput option }

type AssetClassMappingInput =
    { byBenchmark: Map<string, string>
      byInvestmentType: Map<string, string> }

type LedgerInput =
    { householdCash: string list
      excludedCash: string list
      settledLiabilities: string list
      excludedLiabilities: string list }

type BaseSalaryInput = { annual: float; effective: string; annualRaise: float }

type MatchTierInput = { deferralAtLeast: float; employerPercent: float }

type AgePlusServiceBandInput = { agePlusServiceAtLeast: float; percent: float }

type AnnualEmployerContributionInput =
    { payCap: float
      paidMonth: int
      bands: AgePlusServiceBandInput list }

type EmployerPlanInput =
    { account: string
      rothAccount: string option
      permitsPartialWithdrawalsAfterSeparation: bool
      pretaxDeferralPercent: float
      rothDeferralPercent: float
      bonusDeferralPercent: float option
      ``match``: MatchTierInput list
      annualEmployerContribution: AnnualEmployerContributionInput option }

type BonusInput = { percentOfPriorYearBase: float; paidMonth: int }

type OutstandingGrantInput =
    { grantDate: string
      valueOnAsOf: float
      vestingDate: string }

type AnnualGrantInput =
    { valueNominal: float
      monthDay: string
      vestYears: int option }

type GrantsInput =
    { outstanding: OutstandingGrantInput list
      annual: AnnualGrantInput option }

type EmploymentInput =
    { baseSalary: BaseSalaryInput
      serviceStart: string
      takeHomeRate: float
      spendingAllowanceToday: float
      employerPlan: EmployerPlanInput
      bonus: BonusInput option
      grants: GrantsInput option }

type SpouseIncomeInput =
    { monthlyToday: float
      indexation: string
      ``end``: string }

type FloorLineInput =
    { name: string
      monthlyToday: float
      indexation: string
      start: string
      ``end``: string
      rentalExpenseOf: string option }

type LumpSumInput =
    { name: string
      amountToday: float
      month: string
      funding: string }

type LoanInput =
    { name: string
      balance: float
      annualRate: float
      monthlyPayment: float
      nextPaymentMonth: string
      financesRental: string option
      ledgerLiability: string option }

type RentStepInput = { from: string; monthly: float }

type DepreciationAssetInput =
    { name: string
      basis: float
      placedInService: string }

type RentalInput =
    { property: string
      rent: RentStepInput list
      depreciationAssets: DepreciationAssetInput list }

// level is "WageBase", or "AmountToday" with annualToday.
type FutureEarningsInput = { level: string; annualToday: float option }

type ClaimingAgeInput = { years: int; months: int }

type PrimarySocialSecurityInput =
    { earningsRecord: Map<string, float>
      futureEarnings: FutureEarningsInput option
      claimingAge: ClaimingAgeInput }

type SpouseSocialSecurityInput =
    { earningsRecord: Map<string, float>
      claimingAge: ClaimingAgeInput }

type SocialSecurityInput =
    { primary: PrimarySocialSecurityInput
      spouse: SpouseSocialSecurityInput }

type CarriedFromWorkingLifeInput =
    { suspendedRentalLosses: float option
      capitalLossCarryforward: float option
      hsaUnreimbursedExpenses: float option }

type HealthcareInput =
    { benchmarkPremiumAge21Today: float
      hsaCoverage: string
      outOfPocketPerPersonYearToday: float
      supplementalPerPersonMonthlyToday: float
      acaTaxHouseholdByYear: Map<string, int> option }

type PolicyInput =
    { name: string
      annualPlanMethod: string option
      cashBucketYears: float
      bondBucketYears: float
      acaCapMargin: float
      bracketFillTopRate: float option
      rothConversions: Map<string, float>
      rollRothEmployerPlanAtRetirement: bool }

type ReplaysInput = { startMonths: string list; minimumWindowYears: int }

type ParameterUncertaintySdInput = { stocks: float; bonds: float }

type GridBandInput = { step: float; upTo: float option }

type TestInput =
    { maxFailureRate: float
      minStressFreeShare: float
      correlations: float list
      decidingAssumptionSet: string
      assumptionSets: string list
      searchStart: string option
      searchEnd: string
      candidateMonths: int list option
      gridBands: GridBandInput list option
      gridCeiling: float
      availableCeiling: float option
      // A float, so that a count that is not whole is refused by name.
      confirmationCount: float option
      lives: int
      replays: ReplaysInput
      realDiscountRate: float
      withdrawalTaxRate: float
      drawdownDepth: float
      fundedRatioMinimum: float
      fatTails: bool
      degreesOfFreedom: float option
      parameterUncertaintySd: ParameterUncertaintySdInput }

type EconomyInput =
    { inflationAtAsOf: float
      chainedCpiGap: float option
      medicalTrendOverCpi: float option
      realWageDifferential: float option }

type HouseholdConfigInput =
    { formatVersion: int
      persons: PersonsInput
      horizonAge: int
      state: string
      accounts: HouseholdAccountInput list
      assetClassMapping: AssetClassMappingInput
      ledger: LedgerInput
      employment: EmploymentInput
      spouseIncome: SpouseIncomeInput option
      floor: FloorLineInput list
      lumpSums: LumpSumInput list
      loans: LoanInput list
      loanBalanceTolerance: float
      rental: RentalInput option
      socialSecurity: SocialSecurityInput
      carriedFromWorkingLife: CarriedFromWorkingLifeInput option
      healthcare: HealthcareInput
      policy: PolicyInput
      test: TestInput
      economy: EconomyInput }

// ---- the Start State as the existing read routes return it ----

// Each route's JSON as returned, stored whole with the Run.
type StartStateRouteJson =
    { asOf: LocalDate
      personList: string
      holdingFetchAsOf: string
      investmentAccountList: string
      accountFetchAll: string
      accountFetchBalances: string
      propertyList: string }

type StartStateRouteReads =
    { asOf: LocalDate
      persons: PersonReturn list
      holdingsAsOf: HoldingsAsOfAccountReturn list
      investmentAccounts: InvestmentAccountReturn list
      ledgerAccounts: AccountReturn list
      ledgerBalances: AccountBalanceReturn list
      properties: PropertyReturn list }

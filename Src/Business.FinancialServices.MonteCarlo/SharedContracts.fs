module Business.FinancialServices.MonteCarlo.SharedContracts

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.ModelVersion

type FutureSetId =
    | Training
    | Validation
    | Test

// Monthly returns and inflation from firstMonth; index i is firstMonth + i. Yields are monthly.
type Future =
    { firstMonth: Month.Month
      months: int
      stockTotal: float[]
      bondTotal: float[]
      cash: float[]
      inflation: float[]
      stockYield: float
      bondYield: float }

// Every projected rules value for one year, at each row's index in RulesData.rows.
type RulesYear = { year: int; values: float[] }

// Built once per Future. Month arrays are indexed from the Future's first month; year arrays from firstYear.
type FutureTables =
    { firstMonth: Month.Month
      cumulativeInflation: float[]
      stockIndex: float[]
      equityPeak: float[]
      atPeak: bool[]
      firstYear: int
      cpiAtJanuary: float[]
      wageIndexAtJanuary: float[]
      colaByYear: float[]
      rulesYears: RulesYear[] }

[<Struct>]
type SnapshotHandle = SnapshotHandle of int

// One Projection Life's figures at the first of each candidate month, from firstCandidate.
type ProjectionRecord =
    { firstCandidate: Month.Month
      availableFunds: float<usd>[]
      countableWealth: float<usd>[]
      cumulativeInflation: float[]
      snapshot: SnapshotHandle }

type PolicyReference = { policy: PolicyId; parameters: (string * float) list }

type ForcedEquitySale = { month: Month.Month; amount: float<usd> }

type Bankruptcy = { month: Month.Month; yearsShort: float }

type YearEndRecord =
    { year: int
      portfolio: float<usd>
      countableWealth: float<usd>
      cumulativeInflation: float
      taxes: float<usd>
      healthcare: float<usd>
      premiumTaxCredit: float<usd> }

/// A replay's window and its Funded Ratio at the end of the lived window: at the window's last month, or, for a replay
/// bankrupt within the window, at the bankrupt month, the last it lived (such a replay fails on its bankruptcy
/// whatever the ratio). +∞ means fully funded (a present value of zero or less); map it to the results' FullyFunded
/// before storing.
type ReplayWindowEnd = { windowEnd: Month.Month; fundedRatioAtEndOfLivedWindow: float }

type RetirementOutcome =
    { policy: PolicyReference
      bankruptcy: Bankruptcy option
      forcedEquitySales: ForcedEquitySale list
      // +∞ means fully funded in every month (a present value of zero or less); map it to the results' FullyFunded
      // before storing.
      lowestFundedRatio: float
      lowestFundedRatioMonth: Month.Month
      stressFree: bool
      yearEnds: YearEndRecord list
      replayWindow: ReplayWindowEnd option
      // The annual plans the Life made and, of them, those left unsettled (not converged within the iteration limit):
      // the Run counts them; they are not stored.
      plans: int
      unsettledPlans: int }

type SearchKind =
    | AvailableSearch
    | TotalSearch

type ScopeVariant =
    | Baseline
    | ScheduledSocialSecurity
    | SpouseIncome
    | ParameterUncertainty

type Scope =
    { searchKind: SearchKind
      rulesVersion: string
      assumptionSet: string
      stockBondCorrelation: float
      variant: ScopeVariant }

type FutureSource =
    | FromFutureSet of FutureSetId
    | Replay of startMonth: Month.Month

type TestedPair =
    | Unrescaled
    | Pair of available: float<usdToday> * locked: float<usdToday>

type ProjectionRequest = { scope: Scope; futureSet: FutureSetId; n: int }

type LifeRequest =
    { scope: Scope
      source: FutureSource
      n: int
      candidate: Month.Month
      pair: TestedPair
      stopAtWindowEnd: bool }

type ILifeRunner =
    abstract runProjection: ProjectionRequest -> Result<ProjectionRecord, MonteCarloError>
    abstract runRetirement: LifeRequest -> Result<RetirementOutcome, MonteCarloError>

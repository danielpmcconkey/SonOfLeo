module Ui.InterfaceBridge.InterfaceContracts.MonteCarloDataContracts

// The simulator's embedded data files as written. Fields the simulator does not read (each row's `md` locator,
// notes, labels' check data) are left out and skipped on reading.

type RoundingInput = { mode: string; ``to``: float }

type ProjectionInput =
    { rule: string
      rounding: RoundingInput option
      after: float option
      trend: string option
      baseAmount: float option
      awiRow: string option
      awiBaseYear: int option
      singleRow: string option
      premiumRow: string option
      numerator: float option
      denominator: float option }

type RulesRowInput =
    { id: string
      unit: string
      values: Map<string, float>
      projection: ProjectionInput
      source: string
      ``checked``: bool
      checkedNote: string option }

type BracketEdgeInput = { rate: float; mfjRow: string; singleRow: string }

type RmdAgeBandInput =
    { label: string
      bornOnOrAfter: string option
      bornOnOrBefore: string option
      age: float
      proposed: bool }

type UniformLifetimeInput = { divisors: Map<string, float>; openFrom: int; openDivisor: float }

type FullRetirementAgeBandInput =
    { label: string
      bornFromYear: int option
      bornToYear: int option
      ageMonths: int }

type FullRetirementAgeInput =
    { bands: FullRetirementAgeBandInput list
      bornOnJanuaryFirstTakesPreviousYear: bool }

type AgeCurveInput = { ratios: Map<string, float>; openFrom: int; openRatio: float }

type PayablePointInput = { fromYear: int; toYear: int; fraction: float }

type PayableFractionInput = { points: PayablePointInput list; interpolation: string; after: string }

type ApplicableYearInput = { initial: float; final: float }

type ApplicableBandInput =
    { label: string
      fromPercentOfPoverty: float option
      toPercentOfPoverty: float
      byYear: Map<string, ApplicableYearInput> }

type ApplicablePercentageInput =
    { bands: ApplicableBandInput list
      noCreditAbovePercentOfPoverty: float
      projection: string
      interpolation: string
      interpolationChecked: bool
      checkedNote: string option }

type IrmaaTierInput =
    { singleThresholdRow: string
      mfjThresholdRow: string
      partBSurchargeRow: string
      partDSurchargeRow: string
      atThresholdInTier: bool }

type IrmaaInput = { tiers: IrmaaTierInput list; lookbackYears: int }

type AcaInput = { povertyGuidelineLagYears: int; excessAdvanceCreditRepaymentCapped: bool }

type SocialSecurityRulesInput =
    { indexedEarningsRounding: RoundingInput
      aimeRounding: RoundingInput
      piaRounding: RoundingInput
      monthlyBenefitRounding: RoundingInput
      spousalDelayedCredits: bool
      wepGpoApply: bool }

type StateRulesInput =
    { rateRow: string
      standardDeductionMfjRow: string
      standardDeductionSingleRow: string
      startingPoint: string
      socialSecurityDeductedInFull: bool
      medicaidExpansion: bool
      revenueTriggeredCutsModelled: bool }

type RulesTablesInput =
    { ordinaryBrackets: BracketEdgeInput list
      capitalGainsBrackets: BracketEdgeInput list
      rmdAge: RmdAgeBandInput list
      uniformLifetime: UniformLifetimeInput
      fullRetirementAge: FullRetirementAgeInput
      ageCurve: AgeCurveInput
      payableFraction: PayableFractionInput
      applicablePercentage: ApplicablePercentageInput
      irmaa: IrmaaInput
      aca: AcaInput
      socialSecurity: SocialSecurityRulesInput
      states: Map<string, StateRulesInput> }

type RulesDataInput =
    { version: string option
      rows: RulesRowInput list
      tables: RulesTablesInput }

type AssumptionValueInput =
    { value: float
      convention: string option
      filledFrom: string option
      note: string option }

type AssetAssumptionsInput =
    { ``return``: AssumptionValueInput
      volatility: AssumptionValueInput
      incomeYield: AssumptionValueInput }

type CashAssumptionsInput = { ``return``: AssumptionValueInput }

type InflationAssumptionsInput =
    { rate: AssumptionValueInput
      volatility: AssumptionValueInput
      persistence: AssumptionValueInput }

type CorrelationsInput =
    { stockBond: AssumptionValueInput
      stockInflation: AssumptionValueInput
      bondInflation: AssumptionValueInput }

type PeriodInput = { from: string; ``to``: string }

type AssumptionSetInput =
    { name: string
      source: string
      asOf: string option
      period: PeriodInput option
      stocks: AssetAssumptionsInput
      bonds: AssetAssumptionsInput
      cash: CashAssumptionsInput
      inflation: InflationAssumptionsInput
      realCashSpread: AssumptionValueInput
      correlations: CorrelationsInput }

type AssumptionSetsInput = { version: string option; sets: AssumptionSetInput list }

type MarketHistoryVersionInput = { version: string option; csvSha256: string }

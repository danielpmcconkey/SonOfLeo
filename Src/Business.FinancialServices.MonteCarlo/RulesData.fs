module Business.FinancialServices.MonteCarlo.RulesData

open NodaTime
open Business.FinancialServices.MonteCarlo.MonteCarloError

// Nearest rounds a half step up.
type RoundingMode =
    | Down
    | Nearest

type Rounding = { mode: RoundingMode; step: float }

type TrendName = | MedicalTrend

type ProjectionRule =
    | Cpi
    | Chained
    | Wage
    | Frozen
    | Scheduled of after: float option
    | Trend of TrendName
    | ColaSeptToSept
    | BendPointsFromAwi of baseAmount: float * awiRow: string * awiBaseYear: int
    | WageBaseFromAwi of baseAmount: float * awiRow: string * awiBaseYear: int
    | IrmaaMfjFromSingle of singleRow: string
    | IrmaaSurchargeMultiple of premiumRow: string * numerator: float * denominator: float

type RowUnit =
    | Dollars
    | Percent
    | Years
    | Months
    | Count
    | Ratio

module RowUnit =
    let fromString (rowId: string) (s: string) : Result<RowUnit, MonteCarloError> =
        match s with
        | "Dollars" -> Ok Dollars
        | "Percent" -> Ok Percent
        | "Years" -> Ok Years
        | "Months" -> Ok Months
        | "Count" -> Ok Count
        | "Ratio" -> Ok Ratio
        | other -> Error(RulesRowUnitUnknown(rowId, other))

// A Percent row holds a fraction: 3.8% is 0.038.
type RulesRow =
    private
        { id: string
          unit: RowUnit
          firstYear: int
          values: float[]
          rule: ProjectionRule
          rounding: Rounding option
          source: string
          isChecked: bool
          checkedNote: string option }

module RulesRow =
    let id (r: RulesRow) = r.id
    let unit (r: RulesRow) = r.unit
    let firstYear (r: RulesRow) = r.firstYear
    let lastYear (r: RulesRow) = r.firstYear + r.values.Length - 1
    let rule (r: RulesRow) = r.rule
    let rounding (r: RulesRow) = r.rounding
    let source (r: RulesRow) = r.source
    let isChecked (r: RulesRow) = r.isChecked
    let checkedNote (r: RulesRow) = r.checkedNote

    /// The value law set for the year; None outside the row's years.
    let setValue (year: int) (r: RulesRow) : float option =
        let i = year - r.firstYear
        if i >= 0 && i < r.values.Length then Some r.values[i] else None

    let create
        (rowId: string)
        (unit: RowUnit)
        (values: (int * float) list)
        (rule: ProjectionRule)
        (rounding: Rounding option)
        (source: string)
        (isChecked: bool)
        (checkedNote: string option)
        : Result<RulesRow, MonteCarloError> =
        let sorted = values |> List.sortBy fst
        let selfReference =
            match rule with
            | BendPointsFromAwi(_, awiRow, _)
            | WageBaseFromAwi(_, awiRow, _) -> awiRow = rowId
            | IrmaaMfjFromSingle singleRow -> singleRow = rowId
            | IrmaaSurchargeMultiple(premiumRow, _, _) -> premiumRow = rowId
            | Cpi | Chained | Wage | Frozen | Scheduled _ | Trend _ | ColaSeptToSept -> false
        match sorted, rounding with
        | [], _ -> Error(RulesRowHasNoValues rowId)
        | _, Some r when not (r.step > 0.0) -> Error(RulesRoundingStepNotPositive(rowId, r.step))
        | _ when selfReference -> Error(RulesRowReferencesItself rowId)
        | (first, _) :: _, _ ->
            let last = sorted |> List.last |> fst
            if sorted |> List.mapi (fun i (y, _) -> y = first + i) |> List.forall (fun contiguous -> contiguous) then
                Ok
                    { id = rowId
                      unit = unit
                      firstYear = first
                      values = sorted |> List.map snd |> Array.ofList
                      rule = rule
                      rounding = rounding
                      source = source
                      isChecked = isChecked
                      checkedNote = checkedNote }
            else
                Error(RulesRowYearsNotContiguous(rowId, first, last))

type BracketEdge = { rate: float; mfjRow: string; singleRow: string }

type RmdAgeBand =
    { bornOnOrAfter: LocalDate option
      bornOnOrBefore: LocalDate option
      ageYears: float
      proposed: bool }

type UniformLifetime = { divisors: Map<int, float>; openFrom: int; openDivisor: float }

type FullRetirementAgeBand = { bornFromYear: int option; bornToYear: int option; ageMonths: int }

type FullRetirementAge = { bands: FullRetirementAgeBand list; bornOnJanuaryFirstTakesPreviousYear: bool }

type AgeCurve = { ratios: Map<int, float>; openFrom: int; openRatio: float }

// Each year from fromYear to toYear holds the fraction; years between points interpolate linearly; after the last point the fraction is held.
type PayablePoint = { fromYear: int; toYear: int; fraction: float }

// Income bounds are ratios to the poverty line (1.33 is 133%). The percentage rises linearly from initial to final across the band.
type ApplicableBand =
    { fromRatioToPoverty: float option
      toRatioToPoverty: float
      initial: float
      final: float }

// The table for a year after the last one carried is the last one carried.
type ApplicablePercentage =
    { byYear: Map<int, ApplicableBand list>
      noCreditAboveRatioToPoverty: float
      interpolationChecked: bool
      checkedNote: string option }

type IrmaaTier =
    { singleThresholdRow: string
      mfjThresholdRow: string
      partBSurchargeRow: string
      partDSurchargeRow: string
      atThresholdInTier: bool }

type Irmaa = { tiers: IrmaaTier list; lookbackYears: int }

type Aca = { povertyGuidelineLagYears: int; excessAdvanceCreditRepaymentCapped: bool }

type SocialSecurityRules =
    { indexedEarningsRounding: Rounding
      aimeRounding: Rounding
      piaRounding: Rounding
      monthlyBenefitRounding: Rounding
      spousalDelayedCredits: bool
      wepGpoApply: bool }

type StateStartingPoint = | FederalAgi

type StateRules =
    { rateRow: string
      standardDeductionMfjRow: string
      standardDeductionSingleRow: string
      startingPoint: StateStartingPoint
      socialSecurityDeductedInFull: bool
      medicaidExpansion: bool
      revenueTriggeredCutsModelled: bool }

type RulesTables =
    { ordinaryBrackets: BracketEdge list
      capitalGainsBrackets: BracketEdge list
      rmdAge: RmdAgeBand list
      uniformLifetime: UniformLifetime
      fullRetirementAge: FullRetirementAge
      ageCurve: AgeCurve
      payableFraction: PayablePoint list
      applicablePercentage: ApplicablePercentage
      irmaa: Irmaa
      aca: Aca
      socialSecurity: SocialSecurityRules
      states: Map<string, StateRules> }

// The version is absent when the file carries none; refusing such a file is the Run's check.
type RulesData =
    private
        { version: string option
          rows: RulesRow[]
          indexById: Map<string, int>
          tables: RulesTables }

/// The rows the simulator reads by name. A rules file without any of them is refused.
module RowIds =
    let realWageDifferential = "economic.realWageDifferential"
    let medicalTrendDefault = "medicare.medicalTrendDefault"
    let readByName = [ realWageDifferential; medicalTrendDefault ]

let version (rules: RulesData) = rules.version
let rows (rules: RulesData) = rules.rows
let tables (rules: RulesData) = rules.tables

/// The row's position in `rows`, which is also its position in a `RulesYear`'s values.
let indexOf (rowId: string) (rules: RulesData) : Result<int, MonteCarloError> =
    match rules.indexById |> Map.tryFind rowId with
    | Some i -> Ok i
    | None -> Error(RulesRowNotFound rowId)

let row (rowId: string) (rules: RulesData) : Result<RulesRow, MonteCarloError> =
    rules |> indexOf rowId |> Result.map (fun i -> rules.rows[i])

let create (version: string option) (rows: RulesRow list) (tables: RulesTables) : Result<RulesData, MonteCarloError> =
    let ids = rows |> List.map RulesRow.id
    let repeated = ids |> List.countBy (fun rowId -> rowId) |> List.tryFind (fun (_, n) -> n > 1)
    let known = Set.ofList ids
    let referenced =
        [ for r in rows do
              match RulesRow.rule r with
              | BendPointsFromAwi(_, awiRow, _)
              | WageBaseFromAwi(_, awiRow, _) -> yield awiRow
              | IrmaaMfjFromSingle singleRow -> yield singleRow
              | IrmaaSurchargeMultiple(premiumRow, _, _) -> yield premiumRow
              | Cpi | Chained | Wage | Frozen | Scheduled _ | Trend _ | ColaSeptToSept -> ()
          for b in tables.ordinaryBrackets @ tables.capitalGainsBrackets do
              yield b.mfjRow
              yield b.singleRow
          for t in tables.irmaa.tiers do
              yield t.singleThresholdRow
              yield t.mfjThresholdRow
              yield t.partBSurchargeRow
              yield t.partDSurchargeRow
          for KeyValue(_, s) in tables.states do
              yield s.rateRow
              yield s.standardDeductionMfjRow
              yield s.standardDeductionSingleRow
          yield! RowIds.readByName ]
    match repeated, referenced |> List.tryFind (fun r -> not (known.Contains r)) with
    | Some(rowId, _), _ -> Error(RulesRowIdRepeated rowId)
    | None, Some missing -> Error(RulesRowNotFound missing)
    | None, None ->
        let rowArray = Array.ofList rows
        Ok
            { version = version
              rows = rowArray
              indexById = rowArray |> Array.mapi (fun i r -> RulesRow.id r, i) |> Map.ofArray
              tables = tables }

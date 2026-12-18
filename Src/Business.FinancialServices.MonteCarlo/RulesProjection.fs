module Business.FinancialServices.MonteCarlo.RulesProjection

open System
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.RulesData
open Business.FinancialServices.MonteCarlo.SharedContracts

let defaultChainedGap = 0.002
let realWageDifferentialRow = RowIds.realWageDifferential
let medicalTrendDefaultRow = RowIds.medicalTrendDefault

// Annual rates: the chained-CPI gap, the real-wage differential and the medical trend over consumer prices.
type ProjectionSettings = { chainedGap: float; realWageDifferential: float; medicalTrend: float }

// The row's latest set value: a rate the rules data revises is read at its newest year.
let private lastSetValue (rowId: string) (rules: RulesData) : Result<float, MonteCarloError> =
    rules
    |> RulesData.row rowId
    |> Result.map (fun r -> r |> RulesRow.setValue (RulesRow.lastYear r) |> Option.defaultValue 0.0)

/// The configured values where the configuration states them; otherwise the 0.2-point gap and the rules data's
/// differential and Part B trend.
let settings
    (rules: RulesData)
    (configuredGap: float option)
    (configuredDifferential: float option)
    (configuredMedicalTrend: float option)
    : Result<ProjectionSettings, MonteCarloError> =
    let orRow (configured: float option) (rowId: string) =
        match configured with
        | Some v -> Ok v
        | None -> rules |> lastSetValue rowId
    match orRow configuredDifferential realWageDifferentialRow, orRow configuredMedicalTrend medicalTrendDefaultRow with
    | Error e, _
    | _, Error e -> Error e
    | Ok differential, Ok trend ->
        Ok
            { chainedGap = configuredGap |> Option.defaultValue defaultChainedGap
              realWageDifferential = differential
              medicalTrend = trend }

let private intPow (x: float) (n: int) : float =
    let mutable result = 1.0
    let mutable b = x
    let mutable e = n
    while e > 0 do
        if e &&& 1 = 1 then
            result <- result * b
        b <- b * b
        e <- e >>> 1
    result

// Newton's method on x¹² = a, in IEEE arithmetic only, so it gives the same bits on every machine.
let private twelfthRoot (a: float) : float =
    let mutable x = 1.0 + (a - 1.0) / 12.0
    let mutable i = 0
    let mutable moving = true
    while moving && i < 100 do
        let x11 = intPow x 11
        let next = x - (x11 * x - a) / (12.0 * x11)
        moving <- next <> x
        x <- next
        i <- i + 1
    x

/// Rounds once by the row's rule. Nearest takes a half step up, as every tie the rules data states does. Both modes
/// treat a quotient within 10⁻⁹ (relative) of a whole step as that step, so float noise in an exact product does not
/// lose a step.
let roundBy (rounding: Rounding) (x: float) : float =
    let inverse = if rounding.step < 1.0 then Some(Math.Round(1.0 / rounding.step)) else None
    let q =
        match inverse with
        | Some k -> x * k
        | None -> x / rounding.step
    let eps = 1e-9 * max 1.0 (abs q)
    let n =
        match rounding.mode with
        | Down -> floor (q + eps)
        | Nearest -> floor (q + 0.5 + eps)
    match inverse with
    | Some k -> n / k
    | None -> n * rounding.step

// The Life's consumer-price index: months before firstMonth grow at the configured as-of rate; from firstMonth,
// by the Life's monthly inflation. cumulative[i] is the index at the start of firstMonth + i.
type IndexPath =
    private
        { firstMonth: Month.Month
          annualAsOfFactor: float
          monthlyAsOfFactor: float
          cumulative: float[] }

module IndexPath =
    let create (firstMonth: Month.Month) (asOfInflation: float) (monthlyInflation: float[]) : IndexPath =
        let cumulative = Array.zeroCreate (monthlyInflation.Length + 1)
        cumulative[0] <- 1.0
        for i in 0 .. monthlyInflation.Length - 1 do
            cumulative[i + 1] <- cumulative[i] * (1.0 + monthlyInflation[i])
        { firstMonth = firstMonth
          annualAsOfFactor = 1.0 + asOfInflation
          monthlyAsOfFactor = twelfthRoot (1.0 + asOfInflation)
          cumulative = cumulative }

    let firstMonth (p: IndexPath) = p.firstMonth

    /// The month after the path's last.
    let endMonth (p: IndexPath) = p.firstMonth |> Month.addMonths (p.cumulative.Length - 1)

    /// The index's growth from the start of `from` to the start of `until`; Error names the month the path lacks.
    let growth (from: Month.Month) (until: Month.Month) (p: IndexPath) : Result<float, Month.Month> =
        let beforeAsOf = max 0 (Month.monthsFrom from (if Month.index until < Month.index p.firstMonth then until else p.firstMonth))
        let pre = intPow p.annualAsOfFactor (beforeAsOf / 12) * intPow p.monthlyAsOfFactor (beforeAsOf % 12)
        if Month.index until <= Month.index p.firstMonth then
            Ok pre
        else
            let a = max 0 (Month.monthsFrom p.firstMonth from)
            let b = Month.monthsFrom p.firstMonth until
            if b >= p.cumulative.Length then
                Error(p.firstMonth |> Month.addMonths (p.cumulative.Length - 1))
            else
                Ok(pre * (p.cumulative[b] / p.cumulative[a]))

let private growthFor (row: RulesRow) (year: int) (from: Month.Month) (until: Month.Month) (path: IndexPath) =
    path
    |> IndexPath.growth from until
    |> Result.mapError (fun lacking ->
        let last = path |> IndexPath.endMonth |> Month.addMonths -1
        InflationPathTooShort(RulesRow.id row, year, Month.toString lacking, Month.toString last))

/// The row's value for the year: a value law set is used as it stands; a later year's is the
/// last set value times the rule's index growth over the years ending January 1 of the year, rounded once; a row
/// that states its own method follows it. Bend points before the first set year come from the formula on the
/// published wage index, as law derives them.
let rec valueFor
    (settings: ProjectionSettings)
    (rules: RulesData)
    (path: IndexPath)
    (year: int)
    (row: RulesRow)
    : Result<float, MonteCarloError> =
    let beforeFirst = year < RulesRow.firstYear row
    let derivedFromAwi =
        match RulesRow.rule row with
        | BendPointsFromAwi _ -> true
        | _ -> false
    match row |> RulesRow.setValue year with
    | Some v -> Ok v
    | None when beforeFirst && not derivedFromAwi -> Error(RulesRowYearBeforeFirstValue(RulesRow.id row, year, RulesRow.firstYear row))
    | None ->
        let lastYear = RulesRow.lastYear row
        let last = row |> RulesRow.setValue lastYear |> Option.defaultValue 0.0
        let t = year - lastYear
        let rounded x =
            match RulesRow.rounding row with
            | Some r -> roundBy r x
            | None -> x
        let indexed (adjust: float -> float) =
            path
            |> growthFor row year (Month.january lastYear) (Month.january year)
            |> Result.map (fun f -> rounded (last * adjust f))
        let other (rowId: string) (y: int) =
            rules |> RulesData.row rowId |> Result.bind (valueFor settings rules path y)
        match RulesRow.rule row with
        | Frozen -> Ok last
        | Scheduled after -> Ok(after |> Option.defaultValue last)
        | Cpi -> indexed (fun f -> f)
        | Chained -> indexed (fun f -> f / intPow (1.0 + settings.chainedGap) t)
        | Wage -> indexed (fun f -> f * intPow (1.0 + settings.realWageDifferential) t)
        | Trend MedicalTrend -> indexed (fun f -> f * intPow (1.0 + settings.medicalTrend) t)
        | ColaSeptToSept ->
            path
            |> growthFor row year (Month.create (year - 1) 10) (Month.create year 10)
            |> Result.map (fun f ->
                let cola = rounded (f - 1.0)
                if cola <= 0.0 then 0.0 else cola)
        | BendPointsFromAwi(baseAmount, awiRow, awiBaseYear) ->
            match other awiRow (year - 2), other awiRow awiBaseYear with
            | Error e, _
            | _, Error e -> Error e
            | Ok awi, Ok awiBase -> Ok(rounded (baseAmount * awi / awiBase))
        | WageBaseFromAwi(baseAmount, awiRow, awiBaseYear) ->
            // Carried forward once from the last set year: each year's base is the larger of the prior base and
            // the formula's, so the base never falls.
            match other awiRow awiBaseYear with
            | Error e -> Error e
            | Ok awiBase ->
                let rec forward (prior: float) (y: int) =
                    if y > year then
                        Ok prior
                    else
                        match other awiRow (y - 2) with
                        | Error e -> Error e
                        | Ok awi -> forward (max prior (rounded (baseAmount * awi / awiBase))) (y + 1)
                forward last (lastYear + 1)
        | IrmaaMfjFromSingle singleRow -> other singleRow year |> Result.map (fun single -> rounded (2.0 * single))
        | IrmaaSurchargeMultiple(premiumRow, numerator, denominator) ->
            other premiumRow year |> Result.map (fun premium -> rounded (numerator / denominator * premium))

let valueOf (settings: ProjectionSettings) (rules: RulesData) (path: IndexPath) (year: int) (rowId: string) =
    rules |> RulesData.row rowId |> Result.bind (valueFor settings rules path year)

/// Whether the row applies in the year: law sets a row's values from the year it first applies, so a row with no
/// value before its first set year (one not derived from the wage index) is not yet in force.
let inForce (year: int) (row: RulesRow) : bool =
    match RulesRow.rule row with
    | BendPointsFromAwi _ -> true
    | _ -> year >= RulesRow.firstYear row

/// Every row's value for the year, in RulesData.rows order. A row not yet in force in the year has no value: its
/// entry is NaN, and asking for it by `valueOf` still fails.
let projectYear (settings: ProjectionSettings) (rules: RulesData) (path: IndexPath) (year: int) : Result<RulesYear, MonteCarloError> =
    let rows = RulesData.rows rules
    let values = Array.zeroCreate rows.Length
    let rec fill i =
        if i = rows.Length then
            Ok { year = year; values = values }
        elif not (inForce year rows[i]) then
            values[i] <- nan
            fill (i + 1)
        else
            match valueFor settings rules path year rows[i] with
            | Ok v ->
                values[i] <- v
                fill (i + 1)
            | Error e -> Error e
    fill 0

/// The Trustees' payable fraction for the year: each listed year's figure, linear between listed years, the last
/// figure held after it and the first before it.
let payableFraction (rules: RulesData) (year: int) : float =
    let points = (RulesData.tables rules).payableFraction |> List.sortBy (fun (p: PayablePoint) -> p.fromYear)
    match points |> List.tryFind (fun (p: PayablePoint) -> year >= p.fromYear && year <= p.toYear) with
    | Some p -> p.fraction
    | None ->
        match points |> List.tryFindBack (fun (p: PayablePoint) -> p.toYear < year), points |> List.tryFind (fun (p: PayablePoint) -> p.fromYear > year) with
        | Some a, Some b -> a.fraction + (b.fraction - a.fraction) * float (year - a.toYear) / float (b.fromYear - a.toYear)
        | Some a, None -> a.fraction
        | None, Some b -> b.fraction
        | None, None -> 1.0

/// The applicable-percentage bands for the year: the latest table carried for it or an earlier year.
let applicablePercentageBands (rules: RulesData) (year: int) : Result<ApplicableBand list, MonteCarloError> =
    (RulesData.tables rules).applicablePercentage.byYear
    |> Map.toList
    |> List.filter (fun (y, _) -> y <= year)
    |> List.tryLast
    |> function
        | Some(_, bands) -> Ok bands
        | None -> Error(RulesTableYearMissing("applicablePercentage", year))

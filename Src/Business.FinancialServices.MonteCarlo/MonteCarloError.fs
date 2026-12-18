module Business.FinancialServices.MonteCarlo.MonteCarloError

open App.Utility.IAppError

/// The asset whose expected return a Future draws.
type AssetClass =
    | Stock
    | Bond

let private assetName (asset: AssetClass) : string =
    match asset with
    | Stock -> "stock"
    | Bond -> "bond"

type MonteCarloError =
    | AsOfInflationNotAboveMinusOne of float
    | AssumptionSetConventionMissing of string * string
    | AssumptionSetConventionUnknown of string * string * string
    | AssumptionSetNameRepeated of string
    | AssumptionSetParameterMissing of string * string
    | AssumptionSetPersistenceOutOfRange of string * float
    | AssumptionSetRateNotAboveMinusOne of string * string * float
    | AssumptionSetCorrelationOutOfRange of string * string * float
    | AssumptionSetCorrelationsNotPositiveSemidefinite of string * float
    | AssumptionSetVolatilityNegative of string * string * float
    | EmbeddedResourceMissing of string
    | FatTailDegreesOfFreedomNotAboveTwo of float
    | FutureNumberNegative of int
    | FutureReturnConversionNotConverged of string * AssetClass * float
    | FutureReturnOutOfRange of string * AssetClass * float
    | InflationPathTooShort of string * int * string * string
    | MarketHistoryHashMismatch of string * string
    | MarketHistoryHeaderUnexpected of string
    | MarketHistoryIsEmpty
    | MarketHistoryMonthOutOfSequence of int * string * string
    | MarketHistoryRowMalformed of int * string
    | ReplayStartMonthOutsideHistory of string * string * string
    | RulesProjectionParameterMissing of string * string * string
    | RulesProjectionRuleUnknown of string * string
    | RulesRoundingModeUnknown of string * string
    | RulesRoundingStepNotPositive of string * float
    | RulesRowHasNoValues of string
    | RulesRowIdRepeated of string
    | RulesRowNotFound of string
    | RulesRowReferencesItself of string
    | RulesRowUnitUnknown of string * string
    | RulesRowYearBeforeFirstValue of string * int * int
    | RulesRowYearNotNumeric of string * string
    | RulesRowYearsNotContiguous of string * int * int
    | RulesTableBandInvalid of string * string
    | RulesTableYearMissing of string * int
    | SpliceReplayStartsOutsideFuture of string * string * string

    interface IAppError with
        member this.DomainName = nameof MonteCarloError
        member this.CaseName = getUnionCaseName this
        member this.ToMessage() =
            match this with
            | AsOfInflationNotAboveMinusOne value -> $"The inflation rate at the as-of date, {value}, is −100 percent or less, which has no monthly rate."
            | AssumptionSetConventionMissing(set, item) -> $"Assumption Set {set}: {item} needs a convention, Geometric or Arithmetic."
            | AssumptionSetConventionUnknown(set, item, convention) -> $"Assumption Set {set}: {item} has convention \"{convention}\"; it must be Geometric or Arithmetic."
            | AssumptionSetNameRepeated name -> $"Assumption Set {name} appears more than once."
            | AssumptionSetParameterMissing(set, item) -> $"Assumption Set {set} does not give its {item}."
            | AssumptionSetPersistenceOutOfRange(set, value) -> $"Assumption Set {set}: inflation persistence {value} is outside (−1, 1)."
            | AssumptionSetRateNotAboveMinusOne(set, item, value) -> $"Assumption Set {set}: the {item} {value} is −100 percent or less, which has no monthly rate."
            | AssumptionSetCorrelationOutOfRange(set, pair, value) -> $"Assumption Set {set}: the {pair} correlation {value} is outside [−1, 1]."
            | AssumptionSetCorrelationsNotPositiveSemidefinite(set, stockBond) -> $"Assumption Set {set}: with the stock–bond correlation overridden to {stockBond}, its correlations are not positive semidefinite."
            | AssumptionSetVolatilityNegative(set, item, value) -> $"Assumption Set {set}: {item} volatility {value} is negative."
            | EmbeddedResourceMissing name -> $"The simulator's embedded resource {name} is missing from its assembly."
            | FatTailDegreesOfFreedomNotAboveTwo degrees -> $"The fat-tail degrees of freedom {degrees} must exceed 2."
            | FutureNumberNegative n -> $"Future {n} cannot be generated: its number is negative."
            | FutureReturnConversionNotConverged(set, asset, expected) -> $"Assumption Set {set}: the {assetName asset} expected return {expected} did not convert to a log mean and variance within 1,000 iterations."
            | FutureReturnOutOfRange(set, asset, expected) -> $"Assumption Set {set}: the {assetName asset} expected return {expected} is −100 percent or less, which has no log return."
            | InflationPathTooShort(row, year, needed, last) -> $"Rules row {row} for {year} needs the Life's inflation through {needed}, but its path ends at {last}."
            | MarketHistoryHashMismatch(expected, actual) -> $"The market history CSV's SHA-256 is {actual}, but its version file records {expected}."
            | MarketHistoryHeaderUnexpected header -> $"The market history CSV's header is \"{header}\"; expected \"month,stock,bond,cash,inflation\"."
            | MarketHistoryIsEmpty -> "The market history CSV has no months."
            | MarketHistoryMonthOutOfSequence(line, expected, actual) -> $"Market history line {line}: month {actual} where {expected} was expected."
            | MarketHistoryRowMalformed(line, text) -> $"Market history line {line} cannot be read: \"{text}\"."
            | ReplayStartMonthOutsideHistory(start, first, last) -> $"The replay start month {start} is outside the market history, which runs from {first} to {last}."
            | RulesProjectionParameterMissing(row, rule, parameter) -> $"Rules row {row}: projection {rule} needs {parameter}."
            | RulesProjectionRuleUnknown(row, rule) -> $"Rules row {row}: unknown projection rule \"{rule}\"."
            | RulesRoundingModeUnknown(row, mode) -> $"Rules row {row}: unknown rounding mode \"{mode}\"."
            | RulesRoundingStepNotPositive(row, step) -> $"Rules row {row}: rounding step {step} is not positive."
            | RulesRowHasNoValues row -> $"Rules row {row} has no values."
            | RulesRowIdRepeated row -> $"Rules row {row} appears more than once."
            | RulesRowNotFound row -> $"The rules data has no row {row}."
            | RulesRowReferencesItself row -> $"Rules row {row} is projected from itself."
            | RulesRowUnitUnknown(row, unit) -> $"Rules row {row}: unknown unit \"{unit}\"."
            | RulesRowYearBeforeFirstValue(row, year, first) -> $"Rules row {row} has no value for {year}; its first year is {first}."
            | RulesRowYearNotNumeric(row, year) -> $"Rules row {row}: \"{year}\" is not a year."
            | RulesRowYearsNotContiguous(row, first, last) -> $"Rules row {row}: its years from {first} to {last} are not contiguous."
            | RulesTableBandInvalid(table, detail) -> $"Rules table {table}: {detail}."
            | RulesTableYearMissing(table, year) -> $"Rules table {table} has no entry for {year} or any year before it."
            | SpliceReplayStartsOutsideFuture(start, first, last) -> $"A replay starting {start} cannot be spliced onto a Future that runs from {first} to {last}."

let toAppError (e: MonteCarloError) : IAppError = e :> IAppError

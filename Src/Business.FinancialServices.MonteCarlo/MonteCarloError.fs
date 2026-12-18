module Business.FinancialServices.MonteCarlo.MonteCarloError

open App.Utility.IAppError

type MonteCarloError =
    | AcaTaxHouseholdSizeNotPositive of int * int
    | AssumptionSetConventionMissing of string * string
    | AssumptionSetConventionUnknown of string * string * string
    | AssumptionSetNameRepeated of string
    | AssumptionSetPersistenceOutOfRange of string * float
    | AssumptionSetCorrelationOutOfRange of string * string * float
    | AssumptionSetVolatilityNegative of string * string * float
    | EarningsRecordYearNotBeforeAsOfYear of int * int
    | EmbeddedResourceMissing of string
    | InflationPathTooShort of string * int * string * string
    | MarketHistoryHashMismatch of string * string
    | MarketHistoryHeaderUnexpected of string
    | MarketHistoryIsEmpty
    | MarketHistoryMonthOutOfSequence of int * string * string
    | MarketHistoryRowMalformed of int * string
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
    | SocialSecurityClaimingAgeBelowEligibility of int * int * int

    interface IAppError with
        member this.DomainName = nameof MonteCarloError
        member this.CaseName = getUnionCaseName this
        member this.ToMessage() =
            match this with
            | AcaTaxHouseholdSizeNotPositive(year, size) -> $"The ACA tax household for {year} has {size} people; it needs at least one."
            | AssumptionSetConventionMissing(set, item) -> $"Assumption Set {set}: {item} needs a convention, Geometric or Arithmetic."
            | AssumptionSetConventionUnknown(set, item, convention) -> $"Assumption Set {set}: {item} has convention \"{convention}\"; it must be Geometric or Arithmetic."
            | AssumptionSetNameRepeated name -> $"Assumption Set {name} appears more than once."
            | AssumptionSetPersistenceOutOfRange(set, value) -> $"Assumption Set {set}: inflation persistence {value} is outside (−1, 1)."
            | AssumptionSetCorrelationOutOfRange(set, pair, value) -> $"Assumption Set {set}: the {pair} correlation {value} is outside [−1, 1]."
            | AssumptionSetVolatilityNegative(set, item, value) -> $"Assumption Set {set}: {item} volatility {value} is negative."
            | EarningsRecordYearNotBeforeAsOfYear(year, asOfYear) -> $"The household configuration's item socialSecurity.primary.earningsRecord.{year} is not recognised: the primary Person's earnings record ends with {asOfYear - 1}, the year before the as-of year."
            | EmbeddedResourceMissing name -> $"The simulator's embedded resource {name} is missing from its assembly."
            | InflationPathTooShort(row, year, needed, last) -> $"Rules row {row} for {year} needs the Life's inflation through {needed}, but its path ends at {last}."
            | MarketHistoryHashMismatch(expected, actual) -> $"The market history CSV's SHA-256 is {actual}, but its version file records {expected}."
            | MarketHistoryHeaderUnexpected header -> $"The market history CSV's header is \"{header}\"; expected \"month,stock,bond,cash,inflation\"."
            | MarketHistoryIsEmpty -> "The market history CSV has no months."
            | MarketHistoryMonthOutOfSequence(line, expected, actual) -> $"Market history line {line}: month {actual} where {expected} was expected."
            | MarketHistoryRowMalformed(line, text) -> $"Market history line {line} cannot be read: \"{text}\"."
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
            | SocialSecurityClaimingAgeBelowEligibility(years, months, eligibilityAge) -> $"A Social Security claiming age of {years} years {months} months is below the eligibility age of {eligibilityAge}."

let toAppError (e: MonteCarloError) : IAppError = e :> IAppError

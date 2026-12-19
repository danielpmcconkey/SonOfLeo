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
    | AcaTaxHouseholdSizeNotPositive of int * int
    | AsOfInflationNotAboveMinusOne of float
    | AssumptionSetConventionMissing of string * string
    | AssumptionSetConventionUnknown of string * string * string
    | AssumptionSetNameRepeated of string
    | AssumptionSetNotInFile of string
    | AssumptionSetParameterMissing of string * string
    | AssumptionSetPersistenceOutOfRange of string * float
    | AssumptionSetRateNotAboveMinusOne of string * string * float
    | AssumptionSetCorrelationOutOfRange of string * string * float
    | AssumptionSetCorrelationsNotPositiveSemidefinite of string * float
    | AssumptionSetVolatilityNegative of string * string * float
    | CodeVersionMismatch of string * string
    | CodeVersionUnknown of string
    | EarningsRecordYearNotBeforeAsOfYear of int * int
    | EmbeddedResourceMissing of string
    | FatTailDegreesOfFreedomNotAboveTwo of float
    | FutureNumberNegative of int
    | FutureReturnConversionNotConverged of string * AssetClass * float
    | FutureReturnOutOfRange of string * AssetClass * float
    | FutureSetLivesBelowMinimum of int
    | HouseholdAccountConfiguredTwice of string
    | HouseholdAccountKindAtOddsWithTaxTreatment of string * string * string
    | HouseholdAccountKindMissing of string
    | HouseholdAccountNotInStartState of string
    | HouseholdAccountOwnerNotPrimaryOrSpouse of string * string
    | HouseholdBrokerageTargetMixesDiffer of string
    | HouseholdCashAccountUnclassified of string * string
    | HouseholdConfigurationInvalid of MonteCarloError list
    | HouseholdCorrelationsInvalid of string
    | HouseholdDecidingSetNotTested of string
    | HouseholdDegreesOfFreedomNotAboveTwo of float
    | HouseholdFloorLineEndsBeforeStart of string
    | HouseholdFormatVersionUnsupported of int
    | HouseholdHsaContributionOnNonHsaAccount of string
    | HouseholdItemInvalid of string * string * string
    | HouseholdItemMissing of string
    | HouseholdItemRepeated of string
    | HouseholdItemUnrecognised of string
    | HouseholdLedgerAccountClassifiedTwice of string
    | HouseholdLedgerCodeNotInStartState of string * string
    | HouseholdLiabilityUnclassified of string * string
    | HouseholdLineUnmapped of string * string
    | HouseholdLoanBalanceOutsideTolerance of string * float * float
    | HouseholdLoanNeverPaidOff of string
    | HouseholdNamedAccountInvalid of string * string * string
    | HouseholdPersonNotInStartState of string * string
    | HouseholdPersonsAreTheSame of string
    | HouseholdRentalPropertyInvalid of string * string
    | HouseholdSearchRangeInvalid of string * string
    | HouseholdTargetMixInvalid of string
    | HouseholdTaxableLineWithoutCostBasis of string * string
    | HouseholdValueOutOfRange of string * string * string
    | InflationPathTooShort of string * int * string * string
    | LifeFailedUnexpectedly of string * string
    | LifeRunnerAssumptionSetUnknown of string
    | LifeRunnerRulesVersionUnknown of string
    | MarketHistoryHashMismatch of string * string
    | MarketHistoryHeaderUnexpected of string
    | MarketHistoryIsEmpty
    | MarketHistoryMonthOutOfSequence of int * string * string
    | MarketHistoryRowMalformed of int * string
    | MarketHistoryVersionMissing
    | PlanIterateNotANumber of string
    | ProjectionRecordMissingCandidate of string * string
    | ProjectionStoreBudgetNotPositive of int64
    | RescaleLockedAmountWithoutLockedAccount of string * float
    | ReplayWindowNotRecorded of string * string
    | ReportDirectoryInsideRepository of string * string
    | ReplayStartMonthOutsideHistory of string * string * string
    | RulesDataVersionMissing of string
    | RulesDataVersionRepeated of string
    | RunFailedUnexpectedly of string * string
    | RunInputsFingerprintMismatch of string * string * string
    | RunNotMarkedFailed of string * string * string
    | RunNotFingerprinted of string
    | RunNotResumable of string * string
    | RunStoppedAfterUnits of string * int
    | RunUnitNotStored of string * string
    | RunUnitsNotOrderable of string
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
    | SocialSecurityYearBeforeRulesData of string * string * int * int
    | SpliceReplayStartsOutsideFuture of string * string * string
    | StartStateBalanceMissing of string
    | StartStateInvalid of MonteCarloError list
    | StartStateNameRepeated of string * string
    | StartStateRouteMissing of string * string
    | StartStateRouteValueInvalid of string * string * string
    | TaxStateNotCarried of string * string
    | WorkingLifeFutureTooShort of string * string * string
    | WorkingLifeRulesValueUnsettled of string * int

    interface IAppError with
        member this.DomainName = nameof MonteCarloError
        member this.CaseName = getUnionCaseName this
        member this.ToMessage() =
            match this with
            | AcaTaxHouseholdSizeNotPositive(year, size) -> $"The ACA tax household for {year} has {size} people; it needs at least one."
            | AsOfInflationNotAboveMinusOne value -> $"The inflation rate at the as-of date, {value}, is −100 percent or less, which has no monthly rate."
            | AssumptionSetConventionMissing(set, item) -> $"Assumption Set {set}: {item} needs a convention, Geometric or Arithmetic."
            | AssumptionSetConventionUnknown(set, item, convention) -> $"Assumption Set {set}: {item} has convention \"{convention}\"; it must be Geometric or Arithmetic."
            | AssumptionSetNameRepeated name -> $"Assumption Set {name} appears more than once."
            | AssumptionSetNotInFile set -> $"The Run uses Assumption Set {set}, which the Assumption Sets file does not hold."
            | AssumptionSetParameterMissing(set, item) -> $"Assumption Set {set} does not give its {item}."
            | AssumptionSetPersistenceOutOfRange(set, value) -> $"Assumption Set {set}: inflation persistence {value} is outside (−1, 1)."
            | AssumptionSetRateNotAboveMinusOne(set, item, value) -> $"Assumption Set {set}: the {item} {value} is −100 percent or less, which has no monthly rate."
            | AssumptionSetCorrelationOutOfRange(set, pair, value) -> $"Assumption Set {set}: the {pair} correlation {value} is outside [−1, 1]."
            | AssumptionSetCorrelationsNotPositiveSemidefinite(set, stockBond) -> $"Assumption Set {set}: with the stock–bond correlation overridden to {stockBond}, its correlations are not positive semidefinite."
            | AssumptionSetVolatilityNegative(set, item, value) -> $"Assumption Set {set}: {item} volatility {value} is negative."
            | CodeVersionMismatch(stored, running) -> $"The Run was made by code version {stored}; this is {running}. Check out the commit of {stored} to re-run it."
            | CodeVersionUnknown version -> $"The code version \"{version}\" names no commit, so a Run made with it could never be reproduced by version; build from a git checkout."
            | EarningsRecordYearNotBeforeAsOfYear(year, asOfYear) -> $"The household configuration's item socialSecurity.primary.earningsRecord.{year} is not recognised: the primary Person's earnings record ends with {asOfYear - 1}, the year before the as-of year."
            | EmbeddedResourceMissing name -> $"The simulator's embedded resource {name} is missing from its assembly."
            | FatTailDegreesOfFreedomNotAboveTwo degrees -> $"The fat-tail degrees of freedom {degrees} must exceed 2."
            | FutureNumberNegative n -> $"Future {n} cannot be generated: its number is negative."
            | FutureReturnConversionNotConverged(set, asset, expected) -> $"Assumption Set {set}: the {assetName asset} expected return {expected} did not convert to a log mean and variance within 1,000 iterations."
            | FutureReturnOutOfRange(set, asset, expected) -> $"Assumption Set {set}: the {assetName asset} expected return {expected} is −100 percent or less, which has no log return."
            | FutureSetLivesBelowMinimum lives -> $"Each Future set needs at least 1,000 Lives; the configuration gives {lives}."
            | HouseholdAccountConfiguredTwice account -> $"The household configuration lists Investment Account {account} more than once."
            | HouseholdAccountKindAtOddsWithTaxTreatment(account, kind, treatment) -> $"Investment Account {account} is configured as kind {kind}, which does not fit its tax treatment {treatment}."
            | HouseholdAccountKindMissing account -> $"Investment Account {account} has no kind in the household configuration."
            | HouseholdAccountNotInStartState account -> $"The household configuration names Investment Account {account}, which is not an active Investment Account in the Start State."
            | HouseholdAccountOwnerNotPrimaryOrSpouse(account, owners) -> $"Investment Account {account} is owned by \"{owners}\"; it must have one owner, the primary Person or the spouse."
            | HouseholdBrokerageTargetMixesDiffer account -> $"Brokerage account {account} has a target mix different from the other taxable accounts'; the brokerage has one mix."
            | HouseholdCashAccountUnclassified(code, name) -> $"Ledger cash account {code} ({name}) is neither household cash nor excluded in the household configuration."
            | HouseholdConfigurationInvalid problems ->
                let lines = problems |> List.map (fun p -> "  " + (p :> IAppError).ToMessage())
                let joined = System.String.Join("\n", lines)
                $"The household configuration cannot be used:\n{joined}"
            | HouseholdCorrelationsInvalid values -> $"test.correlations is [{values}]; it must hold two stock–bond correlations in [−1, 1], one negative and one positive."
            | HouseholdDecidingSetNotTested set -> $"The deciding Assumption Set {set} is not among test.assumptionSets."
            | HouseholdDegreesOfFreedomNotAboveTwo value -> $"test.degreesOfFreedom is {value}; the fat-tail degrees of freedom must exceed 2."
            | HouseholdFloorLineEndsBeforeStart line -> $"Floor Line {line} ends before it starts."
            | HouseholdFormatVersionUnsupported version -> $"The household configuration's formatVersion is {version}; this simulator reads format 1."
            | HouseholdHsaContributionOnNonHsaAccount account -> $"Investment Account {account} gives an HSA contribution but is not of kind Hsa."
            | HouseholdItemInvalid(item, value, expected) -> $"Household configuration item {item} is \"{value}\"; it must be {expected}."
            | HouseholdItemMissing item -> $"The household configuration is missing the required item {item}."
            | HouseholdItemRepeated item -> $"The household configuration gives the item {item} more than once."
            | HouseholdItemUnrecognised item -> $"The household configuration carries the item {item}, which the simulator does not recognise."
            | HouseholdLedgerAccountClassifiedTwice code -> $"Ledger account {code} is classified more than once in the household configuration."
            | HouseholdLedgerCodeNotInStartState(item, code) -> $"Household configuration item {item} names ledger account {code}, which is not an active ledger account of that type in the Start State."
            | HouseholdLiabilityUnclassified(code, name) -> $"Ledger liability {code} ({name}) is neither settled, named by a Loan, nor excluded in the household configuration."
            | HouseholdLineUnmapped(account, security) -> $"Investment Account {account}: the line for {security} maps to no asset class."
            | HouseholdLoanBalanceOutsideTolerance(loan, loanBalance, ledgerBalance) -> $"Loan {loan} has balance {loanBalance}, but its ledger liability's Start State balance is {ledgerBalance}, outside the configured tolerance."
            | HouseholdLoanNeverPaidOff loan -> $"Loan {loan}'s payment never pays it off."
            | HouseholdNamedAccountInvalid(item, account, kind) -> $"Household configuration item {item} names {account}, which must be an account of kind {kind} owned by the primary Person."
            | HouseholdPersonNotInStartState(role, name) -> $"The household configuration's {role} Person {name} is not a Person in the Start State."
            | HouseholdPersonsAreTheSame name -> $"The household configuration names {name} as both the primary Person and the spouse."
            | HouseholdRentalPropertyInvalid(item, name) -> $"Household configuration item {item} names {name}, which is not the configured rental Property owned with use Rental on the as-of date."
            | HouseholdSearchRangeInvalid(start, finish) -> $"The search range from {start} to {finish} is empty."
            | HouseholdTargetMixInvalid account -> $"Investment Account {account}'s target mix must be shares of zero or more that add to 1."
            | HouseholdTaxableLineWithoutCostBasis(account, security) -> $"Investment Account {account}: the taxable line for {security} has no reported cost basis."
            | HouseholdValueOutOfRange(item, value, expected) -> $"Household configuration item {item} is {value}; it must be {expected}."
            | InflationPathTooShort(row, year, needed, last) -> $"Rules row {row} for {year} needs the Life's inflation through {needed}, but its path ends at {last}."
            | LifeFailedUnexpectedly(life, message) -> $"The {life} failed unexpectedly: {message}"
            | LifeRunnerAssumptionSetUnknown set -> $"A Life names Assumption Set {set}, which the Run does not hold."
            | LifeRunnerRulesVersionUnknown version -> $"A Life names rules data version {version}, which the Run does not hold."
            | MarketHistoryHashMismatch(expected, actual) -> $"The market history CSV's SHA-256 is {actual}, but its version file records {expected}."
            | MarketHistoryHeaderUnexpected header -> $"The market history CSV's header is \"{header}\"; expected \"month,stock,bond,cash,inflation\"."
            | MarketHistoryIsEmpty -> "The market history CSV has no months."
            | MarketHistoryMonthOutOfSequence(line, expected, actual) -> $"Market history line {line}: month {actual} where {expected} was expected."
            | MarketHistoryRowMalformed(line, text) -> $"Market history line {line} cannot be read: \"{text}\"."
            | MarketHistoryVersionMissing -> "The market history's version file gives no version."
            | PlanIterateNotANumber item -> $"An unsettled plan's iterate has a {item} that is not a number; the plan cannot choose among its iterations."
            | ProjectionRecordMissingCandidate(life, candidate) -> $"The {life} recorded nothing for the candidate {candidate}."
            | ProjectionStoreBudgetNotPositive bytes -> $"The configured memory for kept Projection Lives is {bytes} bytes; it must be more than zero."
            | RescaleLockedAmountWithoutLockedAccount(retirementDate, amount) ->
                $"A Retirement Life at {retirementDate} was given a locked amount of {amount}, but the household has no account locked then to hold it."
            | ReplayWindowNotRecorded(candidate, start) -> $"The replay from {start} at the candidate {candidate} recorded no Funded Ratio at the end of its window."
            | ReportDirectoryInsideRepository(directory, repository) -> $"The report directory {directory} is inside the repository working tree {repository}; a report holds the household's figures, so write it elsewhere."
            | ReplayStartMonthOutsideHistory(start, first, last) -> $"The replay start month {start} is outside the market history, which runs from {first} to {last}."
            | RulesDataVersionMissing source -> $"The rules data {source} carries no version; a Run stores the version of the rules it used."
            | RulesDataVersionRepeated version -> $"Two rules sets of the Run carry the version {version}; each rules set needs its own version."
            | RunFailedUnexpectedly(runId, message) -> $"Run {runId} failed unexpectedly after its header was written: {message}"
            | RunInputsFingerprintMismatch(runId, recorded, now) ->
                $"Run {runId} cannot be resumed: its stored inputs no longer match the fingerprint its header recorded ({recorded}; now {now})."
            | RunNotFingerprinted runId ->
                $"Run {runId} cannot be resumed: it was stored before Runs recorded a fingerprint of their inputs, so a change to them could not be detected."
            | RunUnitsNotOrderable unitName -> $"No unit left to run can start: {unitName} and every other waits on a unit not run."
            | RunNotResumable(runId, status) -> $"Run {runId} cannot be resumed: it is {status}. Only a Run still running can be resumed."
            | RunStoppedAfterUnits(runId, units) -> $"Run {runId} was stopped after {units} stored units; resume it by its id."
            | RunUnitNotStored(unitName, message) -> $"The unit {unitName} could not be stored: {message}"
            | RunNotMarkedFailed(runId, failure, marking) ->
                $"Run {runId} failed: {failure}\nIt could not be marked Failed, so its header still says Running: {marking}"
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
            | SocialSecurityYearBeforeRulesData(person, row, year, first) -> $"The {person} Person's Social Security reads rules row {row} from {year}, before its first year {first}; the rules data cannot compute that benefit."
            | SpliceReplayStartsOutsideFuture(start, first, last) -> $"A replay starting {start} cannot be spliced onto a Future that runs from {first} to {last}."
            | StartStateBalanceMissing code -> $"The Account FetchBalances read returned no balance for ledger account {code}."
            | StartStateInvalid problems ->
                let lines = problems |> List.map (fun p -> "  " + (p :> IAppError).ToMessage())
                let joined = System.String.Join("\n", lines)
                $"The Start State cannot be used:\n{joined}"
            | StartStateNameRepeated(kind, name) -> $"The Start State has more than one {kind} named {name}."
            | StartStateRouteMissing(domain, verb) -> $"The read route {domain} {verb} does not exist."
            | StartStateRouteValueInvalid(route, item, value) -> $"The {route} read returned {item} \"{value}\", which the simulator cannot read."
            | TaxStateNotCarried(state, carried) -> $"The household configuration names state {state}, which the rules data does not carry; it carries {carried}."
            | WorkingLifeFutureTooShort(from, through, covered) -> $"A Projection Life needs a Future from {from} through {through}; this one covers {covered}."
            | WorkingLifeRulesValueUnsettled(row, year) -> $"Rules row {row} has no value for {year} on this Future, which working life needs."

let toAppError (e: MonteCarloError) : IAppError = e :> IAppError

/// The first error, or every value in order. (App.Utility.Result's list helper is for IAppError only.)
let sequenceResults (results: Result<'a, MonteCarloError> list) : Result<'a list, MonteCarloError> =
    List.foldBack
        (fun r acc ->
            match r, acc with
            | Ok x, Ok xs -> Ok(x :: xs)
            | Error e, _ -> Error e
            | _, Error e -> Error e)
        results
        (Ok [])

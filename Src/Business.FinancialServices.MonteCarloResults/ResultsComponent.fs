module Business.FinancialServices.MonteCarloResults.ResultsComponent

open System
open NodaTime
open App.Utility.IAppError
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarloResults.MonteCarloResultsError

type RunCompletion =
    | RunCompleted
    | RunFailed of failureMessage: string

type RunStatus =
    | Running
    | Ended of RunCompletion * completedAt: Instant

type ScopeKind =
    | Main
    | ScheduledSocialSecurity
    | SpouseIncome
    | AlternateRules
    | ParameterUncertainty

type DecidedBy =
    | ByReplay
    | ByCounts
    | ByFull

type LifePurpose =
    | TotalRequirementChart
    | ApproximationCheck

/// A Funded Ratio as stored: a Life whose Available funds cover every future outflow has no finite ratio.
type StoredFundedRatio =
    | FullyFunded
    | Ratio of float

/// Identifies one Requirement: a scope's kind, rules set and Assumption Set, a candidate and a search.
type RequirementKey =
    { runId: Guid
      kind: ScopeKind
      rulesVersion: string
      assumptionSet: string
      candidate: Month.Month
      search: SearchKind }

let monthToDate (month: Month.Month) : LocalDate = LocalDate(Month.year month, Month.monthOfYear month, 1)

let dateToMonth (date: LocalDate) : Month.Month = Month.ofDate date

let monthOptionToDate (month: Month.Month option) : LocalDate option = month |> Option.map monthToDate

let scopeKindToString (kind: ScopeKind) : string =
    match kind with
    | Main -> "Main"
    | ScheduledSocialSecurity -> "ScheduledSocialSecurity"
    | SpouseIncome -> "SpouseIncome"
    | AlternateRules -> "AlternateRules"
    | ParameterUncertainty -> "ParameterUncertainty"

let scopeKindFromString (s: string) : Result<ScopeKind, IAppError> =
    match s with
    | "Main" -> Ok Main
    | "ScheduledSocialSecurity" -> Ok ScheduledSocialSecurity
    | "SpouseIncome" -> Ok SpouseIncome
    | "AlternateRules" -> Ok AlternateRules
    | "ParameterUncertainty" -> Ok ParameterUncertainty
    | other -> Error(ResultsScopeKindUnknown other)

let searchToString (search: SearchKind) : string =
    match search with
    | AvailableSearch -> "Available"
    | TotalSearch -> "Total"

let searchFromString (s: string) : Result<SearchKind, IAppError> =
    match s with
    | "Available" -> Ok AvailableSearch
    | "Total" -> Ok TotalSearch
    | other -> Error(ResultsSearchUnknown other)

let futureSetToString (futureSet: FutureSetId) : string =
    match futureSet with
    | Training -> "Training"
    | Validation -> "Validation"
    | Test -> "Test"

let futureSetFromString (s: string) : Result<FutureSetId, IAppError> =
    match s with
    | "Training" -> Ok Training
    | "Validation" -> Ok Validation
    | "Test" -> Ok Test
    | other -> Error(ResultsFutureSetUnknown other)

let decidedByToString (decidedBy: DecidedBy) : string =
    match decidedBy with
    | ByReplay -> "Replay"
    | ByCounts -> "Counts"
    | ByFull -> "Full"

let decidedByFromString (s: string) : Result<DecidedBy, IAppError> =
    match s with
    | "Replay" -> Ok ByReplay
    | "Counts" -> Ok ByCounts
    | "Full" -> Ok ByFull
    | other -> Error(ResultsDecidedByUnknown other)

let lifePurposeToString (purpose: LifePurpose) : string =
    match purpose with
    | TotalRequirementChart -> "TotalRequirementChart"
    | ApproximationCheck -> "ApproximationCheck"

let lifePurposeFromString (s: string) : Result<LifePurpose, IAppError> =
    match s with
    | "TotalRequirementChart" -> Ok TotalRequirementChart
    | "ApproximationCheck" -> Ok ApproximationCheck
    | other -> Error(ResultsLifePurposeUnknown other)

let fundedRatioToColumn (fundedRatio: StoredFundedRatio) : float option =
    match fundedRatio with
    | FullyFunded -> None
    | Ratio value -> Some value

let fundedRatioFromColumns (table: string) (ratio: float option) (fullyFunded: bool) : Result<StoredFundedRatio, IAppError> =
    match ratio, fullyFunded with
    | None, true -> Ok FullyFunded
    | Some value, false -> Ok(Ratio value)
    | _ -> Error(ResultsStoredRowInconsistent(table, "a Funded Ratio is stored with fully funded, or neither is"))

let bankruptcyFromColumns
    (table: string)
    (bankruptMonth: LocalDate option)
    (yearsShort: float option)
    : Result<Bankruptcy option, IAppError> =
    match bankruptMonth, yearsShort with
    | None, None -> Ok None
    | Some date, Some years -> Ok(Some { month = dateToMonth date; yearsShort = years })
    | _ -> Error(ResultsStoredRowInconsistent(table, "a bankruptcy month is stored without Years Short, or the reverse"))

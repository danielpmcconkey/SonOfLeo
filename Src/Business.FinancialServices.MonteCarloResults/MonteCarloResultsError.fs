module Business.FinancialServices.MonteCarloResults.MonteCarloResultsError

open System
open App.Utility.IAppError

type MonteCarloResultsError =
    | ResultsDecidedByUnknown of string
    | ResultsForcedEquitySalesUnreadable of Guid * string
    | ResultsFutureSetUnknown of string
    | ResultsLifePurposeUnknown of string
    | ResultsRunHeaderUnreadable of Guid * string * string
    | ResultsRunIdDoesntExist of Guid
    | ResultsRunNotRunning of Guid
    | ResultsRunStatusUnknown of string
    | ResultsScopeKindUnknown of string
    | ResultsSearchUnknown of string
    | ResultsStoredRowInconsistent of string * string

    interface IAppError with
        member this.DomainName = nameof MonteCarloResultsError
        member this.CaseName = getUnionCaseName this
        member this.ToMessage() =
            match this with
            | ResultsDecidedByUnknown s -> $"Invalid grid point decision of \"{s}\"."
            | ResultsForcedEquitySalesUnreadable(lifeId, detail) ->
                $"The Forced Equity Sales stored for Retirement Life {lifeId} could not be read. {detail}"
            | ResultsFutureSetUnknown s -> $"Invalid Future set of \"{s}\"."
            | ResultsLifePurposeUnknown s -> $"Invalid Retirement Life purpose of \"{s}\"."
            | ResultsRunHeaderUnreadable(runId, column, detail) ->
                $"Run {runId}'s stored {column} could not be read. {detail}"
            | ResultsRunIdDoesntExist runId -> $"No Run {runId} is stored."
            | ResultsRunNotRunning runId -> $"Run {runId} cannot be marked complete: no such Run is running."
            | ResultsRunStatusUnknown s -> $"Invalid Run status of \"{s}\"."
            | ResultsScopeKindUnknown s -> $"Invalid scope kind of \"{s}\"."
            | ResultsSearchUnknown s -> $"Invalid search of \"{s}\"."
            | ResultsStoredRowInconsistent(table, detail) -> $"A stored {table} row is inconsistent: {detail}"

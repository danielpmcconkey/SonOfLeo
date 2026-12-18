module Ui.InterfaceBridge.Routes.MonteCarloStartStateRead

open NodaTime
open App.Utility.IAppError
open App.Utility.Result
open App.Utility.Json
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.StartState
open Ui.InterfaceBridge.InterfaceContracts.AccountContracts
open Ui.InterfaceBridge.InterfaceContracts.PositionsContracts
open Ui.InterfaceBridge.InterfaceContracts.MonteCarloHouseholdContracts
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloStartStateConverters
open Ui.InterfaceBridge.CommandRoute
open Ui.InterfaceBridge.Routes.PersonRoutes
open Ui.InterfaceBridge.Routes.AccountRoutes
open Ui.InterfaceBridge.Routes.PositionsRoutes

let private readRoutes: CommandRoute list =
    personDomainCommandRoutes @ accountDomainCommandRoutes @ positionsDomainCommandRoutes

let private callRoute (domain: string) (verb: string) (payload: string) : Result<string, IAppError> =
    match readRoutes |> List.tryFind (fun r -> r.domain = domain && r.verb = verb) with
    | Some route -> route.handler payload []
    | None -> Error(toAppError (StartStateRouteMissing(domain, verb)))

/// The Start State's route returns as of the date, each kept verbatim. Every call is an existing read-only route.
let readRouteJson (asOf: LocalDate) : Result<StartStateRouteJson, IAppError> =
    result {
        let! personList = callRoute "Person" "List" ""
        let! holdingsPayload = Json.toJson<HoldingFetchAsOfInput> { asOf = asOf }
        let! holdingFetchAsOf = callRoute "Holding" "FetchAsOf" holdingsPayload
        let! investmentAccountList = callRoute "InvestmentAccount" "List" ""
        let! fetchAllPayload = Json.toJson<AccountFetchAllInput> { activeOnly = false }
        let! accountFetchAll = callRoute "Account" "FetchAll" fetchAllPayload
        let! ledgerAccounts = accountFetchAll |> Json.fromJson<AccountReturn list>
        let! accountFetchBalances =
            match ledgerCodesToBalance asOf ledgerAccounts with
            | [] -> Ok "[]"
            | codes ->
                Json.toJson<AccountBalanceFetchByAccountListInput> { codes = codes; asOf = Some asOf }
                |> Result.bind (callRoute "Account" "FetchBalances")
        let! propertyList = callRoute "Property" "List" ""
        return
            { asOf = asOf
              personList = personList
              holdingFetchAsOf = holdingFetchAsOf
              investmentAccountList = investmentAccountList
              accountFetchAll = accountFetchAll
              accountFetchBalances = accountFetchBalances
              propertyList = propertyList }
    }

let readStartState (asOf: LocalDate) : Result<StartStateRouteJson * StartState, IAppError> =
    result {
        let! json = readRouteJson asOf
        let! startState = json |> ``convert [StartStateRouteJson] to [StartState]``
        return json, startState
    }

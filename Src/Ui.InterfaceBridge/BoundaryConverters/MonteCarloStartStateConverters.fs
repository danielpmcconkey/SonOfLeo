module Ui.InterfaceBridge.BoundaryConverters.MonteCarloStartStateConverters

open NodaTime
open App.Utility.IAppError
open App.Utility.Result
open App.Utility.Json
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.StartState
open Ui.InterfaceBridge.InterfaceContracts.PersonContracts
open Ui.InterfaceBridge.InterfaceContracts.AccountContracts
open Ui.InterfaceBridge.InterfaceContracts.PositionsContracts
open Ui.InterfaceBridge.InterfaceContracts.MonteCarloHouseholdContracts

let private fail (e: MonteCarloError) : Result<'T, IAppError> = Error(toAppError e)

let private today (amount: decimal) : float<usdToday> = float amount * 1.0<usdToday>

// Active against the as-of date, as SonOfLeo defines an active account: begun on or before it, not ended before it.
let private ledgerActiveOn (asOf: LocalDate) (account: AccountReturn) =
    account.activeBegin <= asOf && (account.activeEnd |> Option.forall (fun e -> e >= asOf))

let private isCash (account: AccountReturn) = account.accountTypeSt = "Asset" && account.subType = Some "Cash"

let private isLiability (account: AccountReturn) = account.accountTypeSt = "Liability"

/// The codes whose balances the Start State needs: every cash account and liability active on the as-of date.
let ledgerCodesToBalance (asOf: LocalDate) (accounts: AccountReturn list) : string list =
    accounts |> List.filter (fun a -> ledgerActiveOn asOf a && (isCash a || isLiability a)) |> List.map _.code

let private ``convert [string] to [TaxTreatment]`` (route: string) (raw: string) : Result<TaxTreatment, IAppError> =
    match raw with
    | "Taxable" -> Ok TaxTreatment.Taxable
    | "TaxDeferred" -> Ok TaxTreatment.TaxDeferred
    | "Roth" -> Ok TaxTreatment.Roth
    | "Hsa" -> Ok TaxTreatment.Hsa
    | other -> fail (StartStateRouteValueInvalid(route, "taxTreatment", other))

let private ``convert [HoldingsAsOfLineReturn] to [Line]`` (line: HoldingsAsOfLineReturn) : Line =
    let dimension (name: string) =
        line.dimensionValues |> List.tryFind (fun d -> d.dimension = name) |> Option.map _.valueName
    { securityName = line.securityName
      benchmark = dimension "Benchmark"
      investmentType = dimension "InvestmentType"
      quantity = float line.quantity
      marketValue = today line.marketValue
      reportedCostBasis = line.reportedCostBasis |> Option.map today
      lots =
        line.lots
        |> List.map (fun lot ->
            { acquiredDate = lot.acquiredDate
              quantity = float lot.quantity
              reportedCostBasis = lot.reportedCostBasis |> Option.map today }) }

let private ``convert [HoldingsAsOfAccountReturn] to [InvestmentAccount]`` (account: HoldingsAsOfAccountReturn) =
    account.taxTreatment
    |> ``convert [string] to [TaxTreatment]`` "Holding FetchAsOf"
    |> Result.map (fun treatment ->
        { accountName = account.accountName
          taxTreatment = treatment
          owners = account.owners
          snapshotDate = Some account.snapshotDate
          contributionBasis = account.contributionBasis |> Option.map today
          lines = account.lines |> List.map ``convert [HoldingsAsOfLineReturn] to [Line]`` })

// An active account the as-of read omits has no snapshot on or before the date: it counts at zero.
let private ``convert [InvestmentAccountReturn] to [InvestmentAccount without snapshot]`` (account: InvestmentAccountReturn) =
    account.taxTreatment
    |> ``convert [string] to [TaxTreatment]`` "InvestmentAccount List"
    |> Result.map (fun treatment ->
        { accountName = account.accountName
          taxTreatment = treatment
          owners = account.owners
          snapshotDate = None
          contributionBasis = None
          lines = [] })

let private ``convert [PropertyReturn] to [Property]`` (asOf: LocalDate) (property: PropertyReturn) : Result<Property, IAppError> =
    let owned = property.acquisitionDate <= asOf && (property.disposalDate |> Option.forall (fun d -> d > asOf))
    match property.propertyUse with
    | "PrimaryResidence" -> Ok PrimaryResidence
    | "Rental" -> Ok Rental
    | other -> fail (StartStateRouteValueInvalid("Property List", "propertyUse", other))
    |> Result.map (fun propertyUse ->
        { propertyName = property.propertyName
          propertyUse = propertyUse
          ownedOnAsOf = owned })

let ``convert [StartStateRouteReads] to [StartState]`` (reads: StartStateRouteReads) : Result<StartState, IAppError> =
    result {
        let asOf = reads.asOf
        let persons: Person list =
            reads.persons |> List.map (fun p -> { name = p.personName; birthdate = p.birthdate })
        let! withSnapshot =
            reads.holdingsAsOf
            |> List.map ``convert [HoldingsAsOfAccountReturn] to [InvestmentAccount]``
            |> convertListOfResultsToResultsList
        let withSnapshotNames = withSnapshot |> List.map _.accountName
        let! withoutSnapshot =
            reads.investmentAccounts
            |> List.filter (fun a ->
                a.activeBegin <= asOf
                && (a.activeEnd |> Option.forall (fun e -> e >= asOf))
                && not (withSnapshotNames |> List.contains a.accountName))
            |> List.map ``convert [InvestmentAccountReturn] to [InvestmentAccount without snapshot]``
            |> convertListOfResultsToResultsList
        let active = reads.ledgerAccounts |> List.filter (ledgerActiveOn asOf)
        let balanceOf (account: AccountReturn) : Result<LedgerBalance, IAppError> =
            match reads.ledgerBalances |> List.tryFind (fun b -> b.accountCode = account.code) with
            | Some b ->
                Ok
                    { code = account.code
                      name = account.name
                      balance = today b.netBalance }
            | None -> fail (StartStateBalanceMissing account.code)
        let! cash = active |> List.filter isCash |> List.map balanceOf |> convertListOfResultsToResultsList
        let! liabilities = active |> List.filter isLiability |> List.map balanceOf |> convertListOfResultsToResultsList
        let! properties =
            reads.properties |> List.map (``convert [PropertyReturn] to [Property]`` asOf) |> convertListOfResultsToResultsList
        return!
            StartState.create asOf persons (withSnapshot @ withoutSnapshot) cash liabilities properties
            |> Result.mapError (StartStateInvalid >> toAppError)
    }

let ``convert [StartStateRouteJson] to [StartStateRouteReads]`` (json: StartStateRouteJson) : Result<StartStateRouteReads, IAppError> =
    result {
        let! persons = json.personList |> Json.fromJson<PersonReturn list>
        let! holdings = json.holdingFetchAsOf |> Json.fromJson<HoldingsAsOfAccountReturn list>
        let! investmentAccounts = json.investmentAccountList |> Json.fromJson<InvestmentAccountReturn list>
        let! ledgerAccounts = json.accountFetchAll |> Json.fromJson<AccountReturn list>
        let! balances = json.accountFetchBalances |> Json.fromJson<AccountBalanceReturn list>
        let! properties = json.propertyList |> Json.fromJson<PropertyReturn list>
        return
            { asOf = json.asOf
              persons = persons
              holdingsAsOf = holdings
              investmentAccounts = investmentAccounts
              ledgerAccounts = ledgerAccounts
              ledgerBalances = balances
              properties = properties }
    }

let ``convert [StartStateRouteJson] to [StartState]`` (json: StartStateRouteJson) : Result<StartState, IAppError> =
    json
    |> ``convert [StartStateRouteJson] to [StartStateRouteReads]``
    |> Result.bind ``convert [StartStateRouteReads] to [StartState]``

module Tests.Helpers.MonteCarloExemplar

open System.IO
open NodaTime
open App.Utility.IAppError
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.StartState
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloHouseholdConverters

// The invented household of household.exemplar.json and a Start State that matches it. Every name, date and figure is
// made up.

let resourceName = "Tests.Helpers.MonteCarlo.household.exemplar.json"

type private Marker = class end

let json () : string =
    use stream = typeof<Marker>.Assembly.GetManifestResourceStream resourceName
    use reader = new StreamReader(stream)
    reader.ReadToEnd()

let asOf = LocalDate(2026, 12, 15)

let primaryName = "Avery Example"
let spouseName = "Jordan Example"

let persons: Person list =
    [ { name = primaryName; birthdate = LocalDate(1975, 6, 14) }
      { name = spouseName; birthdate = LocalDate(1978, 9, 3) }
      { name = "Riley Example"; birthdate = LocalDate(2009, 2, 20) } ]

let private line
    (security: string)
    (benchmark: string option)
    (investmentType: string option)
    (quantity: float)
    (value: float)
    (cost: float option)
    (lots: Lot list)
    : Line =
    { securityName = security
      benchmark = benchmark
      investmentType = investmentType
      quantity = quantity
      marketValue = value * 1.0<usdToday>
      reportedCostBasis = cost |> Option.map (fun c -> c * 1.0<usdToday>)
      lots = lots }

let private lot (acquired: LocalDate) (quantity: float) (cost: float) : Lot =
    { acquiredDate = acquired
      quantity = quantity
      reportedCostBasis = Some(cost * 1.0<usdToday>) }

let private account
    (name: string)
    (treatment: TaxTreatment)
    (owners: string list)
    (basis: float option)
    (lines: Line list)
    : InvestmentAccount =
    { accountName = name
      taxTreatment = treatment
      owners = owners
      snapshotDate = Some(LocalDate(2026, 11, 30))
      contributionBasis = basis |> Option.map (fun b -> b * 1.0<usdToday>)
      lines = lines }

let private totalMarket = Some "Example US Total Market"
let private aggregateBond = Some "Example US Aggregate Bond"

let investmentAccounts: InvestmentAccount list =
    [ account "Example Joint Brokerage" TaxTreatment.Taxable [ primaryName; spouseName ] None [
          line "Example Total Market Index Fund" totalMarket (Some "Equity Fund") 2000.0 250000.0 (Some 150000.0) [
              lot (LocalDate(2015, 4, 10)) 1200.0 70000.0
              lot (LocalDate(2021, 9, 2)) 800.0 80000.0
          ]
          line "Example Money Market Fund" None (Some "Money Market") 20000.0 20000.0 (Some 20000.0) []
      ]
      account "Example Individual Brokerage" TaxTreatment.Taxable [ primaryName ] None [
          line "Example Aggregate Bond Fund" aggregateBond (Some "Bond Fund") 6000.0 60000.0 (Some 62000.0) []
          line "Example International Index Fund" None (Some "International Equity Fund") 1600.0 40000.0 (Some 30000.0) [
              lot (LocalDate(2019, 1, 15)) 1600.0 30000.0
          ]
      ]
      account "Example 401k" TaxTreatment.TaxDeferred [ primaryName ] None [
          line "Example Total Market Index Fund" totalMarket (Some "Equity Fund") 3200.0 400000.0 None []
          line "Example Aggregate Bond Fund" aggregateBond (Some "Bond Fund") 10000.0 100000.0 None []
      ]
      account "Example Roth 401k" TaxTreatment.Roth [ primaryName ] (Some 38000.0) [
          line "Example Total Market Index Fund" totalMarket (Some "Equity Fund") 400.0 50000.0 None []
      ]
      account "Example Rollover IRA" TaxTreatment.TaxDeferred [ primaryName ] None [
          line "Example Total Market Index Fund" totalMarket (Some "Equity Fund") 840.0 105000.0 None []
          line "Example Aggregate Bond Fund" aggregateBond (Some "Bond Fund") 4500.0 45000.0 None []
      ]
      account "Example Spouse IRA" TaxTreatment.TaxDeferred [ spouseName ] None [
          line "Example Total Market Index Fund" totalMarket (Some "Equity Fund") 384.0 48000.0 None []
          line "Example Aggregate Bond Fund" aggregateBond (Some "Bond Fund") 3200.0 32000.0 None []
      ]
      account "Example Roth IRA" TaxTreatment.Roth [ primaryName ] (Some 45000.0) [
          line "Example Total Market Index Fund" totalMarket (Some "Equity Fund") 720.0 90000.0 None []
      ]
      account "Example Spouse Roth IRA" TaxTreatment.Roth [ spouseName ] None [
          line "Example International Index Fund" None (Some "International Equity Fund") 1200.0 30000.0 None []
      ]
      account "Example HSA" TaxTreatment.Hsa [ primaryName ] None [
          line "Example Total Market Index Fund" totalMarket (Some "Equity Fund") 100.0 12500.0 None []
          line "Example Stable Value Fund" None (Some "Stable Value") 12500.0 12500.0 None []
      ] ]

let private balance (code: string) (name: string) (amount: float) : LedgerBalance =
    { code = code
      name = name
      balance = amount * 1.0<usdToday> }

let cashAccounts: LedgerBalance list =
    [ balance "X-1010" "Example Checking" 18000.0
      balance "X-1020" "Example Savings" 42000.0
      balance "X-1030" "Example Rental Operating" 6500.0 ]

// The home mortgage's ledger balance is within the exemplar's $50 tolerance of its Loan's.
let liabilities: LedgerBalance list =
    [ balance "X-2010" "Example Credit Card" 2300.0
      balance "X-2100" "Example Home Mortgage" 210030.0
      balance "X-2900" "Example Payroll Clearing" 150.0 ]

let properties: Property list =
    [ { propertyName = "Example House"
        propertyUse = PrimaryResidence
        ownedOnAsOf = true }
      { propertyName = "Example Rental Duplex"
        propertyUse = Rental
        ownedOnAsOf = true } ]

let private startStateProblem (problems: MonteCarloError list) : IAppError = toAppError (StartStateInvalid problems)

let startState () : Result<StartState, IAppError> =
    StartState.create asOf persons investmentAccounts cashAccounts liabilities properties
    |> Result.mapError startStateProblem

let configuration () : Result<Configuration, IAppError> = json () |> readHouseholdConfiguration

let householdConfig () : Result<HouseholdConfig, IAppError> =
    startState () |> Result.bind (fun s -> json () |> readHouseholdConfig s)

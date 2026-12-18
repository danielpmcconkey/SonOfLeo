module Business.FinancialServices.MonteCarlo.StartState

open NodaTime
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units

type TaxTreatment =
    | Taxable
    | TaxDeferred
    | Roth
    | Hsa

type PropertyUse =
    | PrimaryResidence
    | Rental

type Person = { name: string; birthdate: LocalDate }

type Lot =
    { acquiredDate: LocalDate
      quantity: float
      reportedCostBasis: float<usdToday> option }

type Line =
    { securityName: string
      benchmark: string option
      investmentType: string option
      quantity: float
      marketValue: float<usdToday>
      reportedCostBasis: float<usdToday> option
      lots: Lot list }

// snapshotDate is None for an active account with no snapshot on or before the as-of date; it has no lines.
type InvestmentAccount =
    { accountName: string
      taxTreatment: TaxTreatment
      owners: string list
      snapshotDate: LocalDate option
      contributionBasis: float<usdToday> option
      lines: Line list }

// Held for a cash account, owed for a liability.
type LedgerBalance = { code: string; name: string; balance: float<usdToday> }

type Property = { propertyName: string; propertyUse: PropertyUse; ownedOnAsOf: bool }

type StartState =
    private
        { asOf: LocalDate
          persons: Person list
          investmentAccounts: InvestmentAccount list
          cashAccounts: LedgerBalance list
          liabilities: LedgerBalance list
          properties: Property list }

let asOf (s: StartState) = s.asOf
let persons (s: StartState) = s.persons
let investmentAccounts (s: StartState) = s.investmentAccounts
let cashAccounts (s: StartState) = s.cashAccounts
let liabilities (s: StartState) = s.liabilities
let properties (s: StartState) = s.properties

let private repeated (kind: string) (names: string list) : MonteCarloError list =
    names
    |> List.countBy id
    |> List.filter (fun (_, count) -> count > 1)
    |> List.map (fun (name, _) -> StartStateNameRepeated(kind, name))

let create
    (asOf: LocalDate)
    (persons: Person list)
    (investmentAccounts: InvestmentAccount list)
    (cashAccounts: LedgerBalance list)
    (liabilities: LedgerBalance list)
    (properties: Property list)
    : Result<StartState, MonteCarloError list> =
    let problems =
        [ persons |> List.map _.name |> repeated "Person"
          investmentAccounts |> List.map _.accountName |> repeated "Investment Account"
          (cashAccounts @ liabilities) |> List.map _.code |> repeated "ledger account"
          properties |> List.map _.propertyName |> repeated "Property" ]
        |> List.concat
    if problems.IsEmpty then
        Ok
            { asOf = asOf
              persons = persons
              investmentAccounts = investmentAccounts
              cashAccounts = cashAccounts
              liabilities = liabilities
              properties = properties }
    else
        Error problems

let accountsWithoutSnapshot (s: StartState) : string list =
    s.investmentAccounts |> List.filter (fun a -> a.snapshotDate.IsNone) |> List.map _.accountName

let rothAccountsWithoutContributionBasis (s: StartState) : string list =
    s.investmentAccounts
    |> List.filter (fun a -> a.taxTreatment = Roth && a.contributionBasis.IsNone)
    |> List.map _.accountName

let tryPerson (name: string) (s: StartState) : Person option = s.persons |> List.tryFind (fun p -> p.name = name)

let accountValue (account: InvestmentAccount) : float<usdToday> = account.lines |> List.sumBy _.marketValue

// A Roth account's contribution basis, zero when the Start State has none.
let contributionBasisOrZero (account: InvestmentAccount) : float<usdToday> =
    account.contributionBasis |> Option.defaultValue 0.0<usdToday>

// A line's lots for its holding period, each with the date from which its shares are long-term (on that date they
// are long-term). A lot turns long-term exactly twelve months after its acquisition date. A line reported without
// lots is one lot acquired on the as-of date, so its shares turn long-term exactly twelve months after the as-of date.
type HoldingLot =
    { acquiredDate: LocalDate
      longTermFrom: LocalDate
      quantity: float
      reportedCostBasis: float<usdToday> option }

let private holdingLot (lot: Lot) : HoldingLot =
    { acquiredDate = lot.acquiredDate
      longTermFrom = lot.acquiredDate.PlusMonths 12
      quantity = lot.quantity
      reportedCostBasis = lot.reportedCostBasis }

let lotsForHoldingPeriod (asOf: LocalDate) (line: Line) : HoldingLot list =
    match line.lots with
    | [] ->
        [ holdingLot
              { acquiredDate = asOf
                quantity = line.quantity
                reportedCostBasis = line.reportedCostBasis } ]
    | lots -> lots |> List.map holdingLot

// Whether a lot's shares are long-term on a date.
let isLongTermOn (date: LocalDate) (lot: HoldingLot) : bool = date >= lot.longTermFrom

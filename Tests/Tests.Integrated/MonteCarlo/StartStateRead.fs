module Tests.Integrated.MonteCarlo.StartStateRead

open NodaTime
open App.Utility.Result
open Business.General
open Business.FinancialServices
open Business.FinancialServices.Ledger
open Business.FinancialServices.Ledger.AccountComponent
open Business.FinancialServices.Ledger.JournalEntryComponent
open Business.CrossDomainOrchestration
open Business.CrossDomainOrchestration.JournalEntryOrchestration
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.StartState
open Ui.InterfaceBridge.Routes.MonteCarloStartStateRead
open Tests.Helpers
open Tests.Helpers.Railroad
open Xunit

module PF = PositionsFixture
module MC = Business.FinancialServices.MonteCarlo.StartState

// The Start State read from SonOfLeo through its existing read routes (REQ-MC-2.1), against the shared
// fixture (form 2, read only). The as-of date is five days after the d3 snapshots: the 15th of month -2,
// between the d3 and d4 snapshots, after Old Brokerage's end (the last day of month -4). Every expected
// value comes from the fixture as staged (PositionsFixture.fs and fixture.Data), never from a read
// the Start State read itself makes.

[<Collection("SharedTestData")>]
type StartStateReadTests(fixture: TestDataFixture) =
    let positions = fixture.Data.positions
    let asOf = positions.d3.PlusDays(5)

    let read () = readStartState asOf |> Result.map snd

    let accountNamed (name: string) (s: StartState) = s |> MC.investmentAccounts |> List.find (fun a -> a.accountName = name)

    // Every ledger cash account and liability active on the as-of date, with its balance from the unvoided
    // fixture lines dated on or before it: debit-normal for cash, credit-normal for a liability.
    let expectedLedger (onOrBefore: LocalDate -> bool) : (string * string * float<usdToday>) list * (string * string * float<usdToday>) list =
        let unvoidedLines =
            fixture.Data.journalEntries
            |> List.filter (fun je -> je |> JournalEntryOrchestration.header |> JournalEntryHeader.voidedAt |> Option.isNone)
            |> List.filter (fun je ->
                je |> JournalEntryOrchestration.header |> JournalEntryHeader.entryDate |> EntryDate.entryDate |> onOrBefore)
            |> List.collect JournalEntryOrchestration.jeLines
        let activeOnAsOf (a: Account.Account) =
            let period = a |> Account.activityPeriod
            ActivityPeriod.activeBegin period <= asOf
            && (ActivityPeriod.activeEnd period |> Option.forall (fun e -> e >= asOf))
        let balanceOf (a: Account.Account) (debitNormal: bool) =
            let sumOf lineType =
                unvoidedLines
                |> List.filter (fun l ->
                    l |> JournalEntryLine.accountId = (a |> Account.accountId) && l |> JournalEntryLine.lineType = lineType)
                |> List.sumBy (fun l -> l |> JournalEntryLine.amount |> Money.amount)
            let debits, credits = sumOf JournalEntryLineType.Debit, sumOf JournalEntryLineType.Credit
            float (if debitNormal then debits - credits else credits - debits) * 1.0<usdToday>
        let row (a: Account.Account) debitNormal =
            a |> Account.code |> AccountCode.value, a |> Account.accountName |> AccountName.value, balanceOf a debitNormal
        let active = fixture.Data.accounts |> List.filter activeOnAsOf
        active
        |> List.filter (fun a -> a |> Account.accountType = Asset && a |> Account.accountSubType = Some Cash)
        |> List.map (fun a -> row a true)
        |> List.sort,
        active
        |> List.filter (fun a -> a |> Account.accountType = Liability)
        |> List.map (fun a -> row a false)
        |> List.sort

    let ledgerRows (balances: LedgerBalance list) =
        balances |> List.map (fun b -> b.code, b.name, b.balance) |> List.sort

    [<Fact>]
    member _.``REQ-MC-2.1 the Start State holds every Person with their name and birthdate`` () =
        result {
            let! s = read ()
            Assert.Equal<(string * LocalDate) list>(
                [ PF.alex, PF.alexBirthdate; PF.jordan, PF.jordanBirthdate; PF.sam, PF.samBirthdate ],
                s |> MC.persons |> List.map (fun p -> p.name, p.birthdate) |> List.sort)
            return ()
        }
        |> railroadWrapper

    [<Fact>]
    member _.``REQ-MC-2.1 the Start State holds every Investment Account active on the as-of date and no account inactive on it`` () =
        // Old Brokerage's activity ended on the last day of month -4, before the as-of date; every other account is
        // active from a year ago with no end.
        result {
            let! s = read ()
            Assert.Equal<string list>(
                [ PF.alexBrokerage; PF.alexRoth; PF.jointBrokerage; PF.jordanCustodial; PF.sam401k; PF.samHsa ],
                s |> MC.investmentAccounts |> List.map _.accountName |> List.sort)
            return ()
        }
        |> railroadWrapper

    [<Fact>]
    member _.``REQ-MC-2.1 each account's lines are those of its latest snapshot on or before the as-of date, not an earlier snapshot and not one dated after the as-of date`` () =
        // Alex Brokerage: d3 (EXTMX 12 = 1,260.00, EXINX 20 = 550.00), not d2 (1,100.00, 520.00) or d4 (EXTMX only).
        // Joint Brokerage: d2, not d4 (5,750.00). Sam 401k: d3, not d1. Sam HSA: d3, with no lines, not d1's 300.00.
        // Alex Roth IRA: d1, its only snapshot.
        result {
            let! s = read ()
            let shape (name: string) =
                let a = s |> accountNamed name
                name, a.snapshotDate, a.lines |> List.map (fun l -> l.securityName, l.quantity, l.marketValue) |> List.sort
            Assert.Equal<(string * LocalDate option * (string * float * float<usdToday>) list) list>(
                [ PF.alexBrokerage, Some positions.d3, [ PF.international, 20.0, 550.0<usdToday>; PF.totalMarket, 12.0, 1260.0<usdToday> ]
                  PF.alexRoth, Some positions.d1, [ PF.bondFund, 100.0, 1000.0<usdToday>; PF.totalMarket, 5.0, 500.0<usdToday> ]
                  PF.jointBrokerage, Some positions.d2, [ PF.totalMarket, 50.0, 5500.0<usdToday> ]
                  PF.sam401k, Some positions.d3, [ PF.bondFund, 210.123456, 2075.29<usdToday>; PF.totalMarket, 20.5, 2152.5<usdToday> ]
                  PF.samHsa, Some positions.d3, [] ],
                [ PF.alexBrokerage; PF.alexRoth; PF.jointBrokerage; PF.sam401k; PF.samHsa ] |> List.map shape)
            return ()
        }
        |> railroadWrapper

    [<Fact>]
    member _.``REQ-MC-2.1 each account carries its tax treatment, its owners and its snapshot's contribution basis`` () =
        // Only Alex Roth IRA's snapshot (d1) records a contribution basis, 1,200.00.
        result {
            let! s = read ()
            Assert.Equal<(string * TaxTreatment * string list * float<usdToday> option) list>(
                [ PF.alexBrokerage, Taxable, [ PF.alex ], None
                  PF.alexRoth, Roth, [ PF.alex ], Some 1200.0<usdToday>
                  PF.jointBrokerage, Taxable, [ PF.alex; PF.sam ], None
                  PF.jordanCustodial, Taxable, [ PF.jordan ], None
                  PF.sam401k, TaxDeferred, [ PF.sam ], None
                  PF.samHsa, Hsa, [ PF.sam ], None ],
                s
                |> MC.investmentAccounts
                |> List.map (fun a -> a.accountName, a.taxTreatment, a.owners |> List.sort, a.contributionBasis)
                |> List.sortBy (fun (name, _, _, _) -> name))
            return ()
        }
        |> railroadWrapper

    [<Fact>]
    member _.``REQ-MC-2.1 each line carries its Security, its Security's Benchmark, its investment type, its market value and its reported cost basis`` () =
        // EXTMX: Benchmark "Example Total Market Index", Equity Fund. EXINX: no Benchmark, Equity Fund. Example Bond Fund:
        // no Benchmark, Bond Fund. Alex Brokerage's d3 costs: 1,110.00 and 480.00; Alex Roth IRA's lines have none.
        result {
            let! s = read ()
            let lines (name: string) =
                (s |> accountNamed name).lines
                |> List.map (fun l -> l.securityName, l.benchmark, l.investmentType, l.marketValue, l.reportedCostBasis)
                |> List.sort
            Assert.Equal<(string * string option * string option * float<usdToday> * float<usdToday> option) list>(
                [ PF.international, None, Some "Equity Fund", 550.0<usdToday>, Some 480.0<usdToday>
                  PF.totalMarket, Some "Example Total Market Index", Some "Equity Fund", 1260.0<usdToday>, Some 1110.0<usdToday>
                  PF.bondFund, None, Some "Bond Fund", 1000.0<usdToday>, None
                  PF.totalMarket, Some "Example Total Market Index", Some "Equity Fund", 500.0<usdToday>, None ],
                lines PF.alexBrokerage @ lines PF.alexRoth)
            return ()
        }
        |> railroadWrapper

    [<Fact>]
    member _.``REQ-MC-2.1 a line whose snapshot carries lots carries each lot, and a line whose snapshot has none carries no lots`` () =
        // Joint Brokerage's d2 line: lots A (a year ago + 60 days, 19.999998, 2,000.00) and B and C (a year ago + 30
        // days, 15.000001, 1,500.00 each). Alex Brokerage's d3 lines have none.
        let lastYear = positions.accountsActiveBegin
        result {
            let! s = read ()
            let lotsOf (name: string) =
                (s |> accountNamed name).lines
                |> List.map (fun l ->
                    l.securityName, l.lots |> List.map (fun lot -> lot.acquiredDate, lot.quantity, lot.reportedCostBasis) |> List.sort)
                |> List.sort
            Assert.Equal<(string * (LocalDate * float * float<usdToday> option) list) list>(
                [ PF.totalMarket,
                  [ lastYear.PlusDays(30), 15.000001, Some 1500.0<usdToday>
                    lastYear.PlusDays(30), 15.000001, Some 1500.0<usdToday>
                    lastYear.PlusDays(60), 19.999998, Some 2000.0<usdToday> ] ],
                lotsOf PF.jointBrokerage)
            Assert.Equal<(string * (LocalDate * float * float<usdToday> option) list) list>(
                [ PF.international, []; PF.totalMarket, [] ],
                lotsOf PF.alexBrokerage)
            return ()
        }
        |> railroadWrapper

    [<Fact>]
    member _.``REQ-MC-2.1 an active Investment Account with no snapshot on or before the as-of date is counted at zero`` () =
        // Jordan Custodial is active and has never had a snapshot.
        result {
            let! s = read ()
            let custodial = s |> accountNamed PF.jordanCustodial
            Assert.Equal((None, 0.0<usdToday>), (custodial.snapshotDate, accountValue custodial))
            return ()
        }
        |> railroadWrapper

    [<Fact>]
    member _.``REQ-MC-2.1 each ledger cash account and each ledger liability carries its balance as of the as-of date, excluding entries dated after it`` () =
        let expectedCash, expectedLiabilities = expectedLedger (fun d -> d <= asOf)
        let everCash, everLiabilities = expectedLedger (fun _ -> true)
        // The scenario: some cash account or liability has an entry dated after the as-of date.
        Assert.NotEqual<(string * string * float<usdToday>) list>(expectedCash @ expectedLiabilities, everCash @ everLiabilities)
        result {
            let! s = read ()
            Assert.Equal<(string * string * float<usdToday>) list>(expectedCash, s |> MC.cashAccounts |> ledgerRows)
            Assert.Equal<(string * string * float<usdToday>) list>(expectedLiabilities, s |> MC.liabilities |> ledgerRows)
            return ()
        }
        |> railroadWrapper

    [<Fact>]
    member _.``REQ-MC-2.1 the Start State holds every Property with its use`` () =
        result {
            let! s = read ()
            Assert.Equal<(string * PropertyUse) list>(
                [ PF.residence, PrimaryResidence; PF.rental, Rental; PF.formerResidence, PrimaryResidence ],
                s |> MC.properties |> List.map (fun p -> p.propertyName, p.propertyUse) |> List.sort)
            return ()
        }
        |> railroadWrapper

    [<Fact>]
    member _.``REQ-MC-2.1 no Balance Account's balance appears in the Start State`` () =
        // The fixture's Balance Accounts: two Cash (Fixture Savings, Fixture Checking) and three Debt. Each closes at
        // 0.00 on the first of month -5. The Start State's cash and liabilities are the ledger's accounts and nothing
        // else, and no Investment Account is a Balance Account.
        let balanceAccounts = [ PF.savings; PF.checking; PF.card; PF.loan; PF.rentalMortgageBalanceAccount ]
        let expectedCash, expectedLiabilities = expectedLedger (fun d -> d <= asOf)
        result {
            let! s = read ()
            let codes (rows: (string * string * float<usdToday>) list) = rows |> List.map (fun (code, _, _) -> code)
            Assert.Equal<string list>(
                codes expectedCash @ codes expectedLiabilities,
                codes (s |> MC.cashAccounts |> ledgerRows) @ codes (s |> MC.liabilities |> ledgerRows))
            Assert.Equal<string list>(
                [],
                s |> MC.investmentAccounts |> List.map _.accountName |> List.filter (fun n -> balanceAccounts |> List.contains n))
            return ()
        }
        |> railroadWrapper

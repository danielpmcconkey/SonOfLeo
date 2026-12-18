module Tests.Isolated.MonteCarlo.StartState

open Xunit
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.StartState
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.RunTables
open Tests.Helpers.Railroad
open Tests.Helpers.MonteCarloExemplar
open Tests.Isolated.MonteCarlo.HouseholdConfiguration

// The Start State as the household configuration reads it (REQ-MC-2.4 to 2.8, 3.17): the exemplar's
// invented Start State (Tests.Helpers/MonteCarlo/MonteCarloExemplar.fs) with the exemplar
// configuration, and invented variants of either. Expected values are read off the exemplar by hand.

let private classNamed (name: string) : AssetClass =
    match name with
    | "Stocks" -> Stocks
    | "Bonds" -> Bonds
    | "Cash" -> Cash
    | other -> failwith $"no class {other}"

let private kindNamed (name: string) : AccountKind =
    match name with
    | "Brokerage" -> Brokerage
    | "EmployerPlan" -> EmployerPlan
    | "Ira" -> Ira
    | "RothIra" -> RothIra
    | "RothEmployerPlan" -> RothEmployerPlan
    | "Hsa" -> Hsa
    | other -> failwith $"no kind {other}"

let private classOfLine (account: string) (security: string) (h: HouseholdConfig) : AssetClass =
    (theAccount account h).lines |> List.find (fun l -> l.line.securityName = security) |> _.assetClass

// =============================================================================
// REQ-MC-2.4 — each line's asset class
// =============================================================================

[<Theory>]
[<InlineData("Stocks")>]
[<InlineData("Bonds")>]
[<InlineData("Cash")>]
let ``REQ-MC-2.4 for each of stocks, bonds and cash, a line whose Security's Benchmark the mapping assigns to that class is held in that class`` (assetClass: string) =
    // The Roth IRA's one line has the Benchmark "Example US Total Market"; its investment type is mapped to nothing.
    let json =
        edited [ put "assetClassMapping.byBenchmark" $"{{ \"Example US Total Market\": \"{assetClass}\", \"Example US Aggregate Bond\": \"Bonds\" }}" ]
    result {
        let! h = read json
        Assert.Equal(classNamed assetClass, h |> classOfLine "Example Roth IRA" "Example Total Market Index Fund")
        return ()
    }
    |> railroadWrapper

[<Theory>]
[<InlineData("Stocks")>]
[<InlineData("Bonds")>]
[<InlineData("Cash")>]
let ``REQ-MC-2.4 for each of stocks, bonds and cash, a line whose Security has no Benchmark is held in the class the mapping assigns to its investment type`` (assetClass: string) =
    // The joint brokerage's money market line has no Benchmark and the investment type "Money Market".
    let json = edited [ put "assetClassMapping.byInvestmentType.Money Market" $"\"{assetClass}\"" ]
    result {
        let! h = read json
        Assert.Equal(classNamed assetClass, h |> classOfLine "Example Joint Brokerage" "Example Money Market Fund")
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.4 a line whose Security has a Benchmark is classed by its Benchmark, not by its investment type, when the mapping assigns the two different classes`` () =
    // The total market fund's Benchmark is mapped to stocks; its investment type "Equity Fund" is now mapped to bonds.
    let json = edited [ put "assetClassMapping.byInvestmentType.Equity Fund" "\"Bonds\"" ]
    result {
        let! h = read json
        Assert.Equal(Stocks, h |> classOfLine "Example Roth IRA" "Example Total Market Index Fund")
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.4 a line whose Security has no Benchmark and whose investment type the mapping does not assign fails the Run before any Life is simulated with an error naming the account and the Security`` () =
    let problems = edited [ remove "assetClassMapping.byInvestmentType.Money Market" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdLineUnmapped("Example Joint Brokerage", "Example Money Market Fund") ], problems)

[<Fact>]
let ``REQ-MC-2.4 a line whose Security's Benchmark the mapping does not assign fails the Run before any Life is simulated with an error naming the account and the Security even when its investment type is mapped`` () =
    // Every aggregate bond line has the Benchmark "Example US Aggregate Bond" and the investment type "Bond Fund".
    let json =
        edited [ remove "assetClassMapping.byBenchmark.Example US Aggregate Bond"; put "assetClassMapping.byInvestmentType.Bond Fund" "\"Bonds\"" ]
    let problems = json |> read |> problemsOf
    let bond = "Example Aggregate Bond Fund"
    Assert.Equal<MonteCarloError list>(
        [ HouseholdLineUnmapped("Example 401k", bond)
          HouseholdLineUnmapped("Example Individual Brokerage", bond)
          HouseholdLineUnmapped("Example Rollover IRA", bond)
          HouseholdLineUnmapped("Example Spouse IRA", bond) ],
        problems |> List.sort)

// =============================================================================
// REQ-MC-2.5 — household cash and ledger liabilities
// =============================================================================

[<Fact>]
let ``REQ-MC-2.5 a ledger cash account the configuration names as household cash contributes its Start State balance to household cash`` () =
    // Start State balances: X-1010 18,000, X-1020 42,000, X-1030 6,500.
    result {
        let! both = read exemplarJson
        let! savingsOnly = edited [ put "ledger.householdCash" "[ \"X-1020\" ]"; put "ledger.excludedCash" "[ \"X-1010\", \"X-1030\" ]" ] |> read
        Assert.Equal((60000.0<usdToday>, 42000.0<usdToday>), (householdCash both, householdCash savingsOnly))
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.5 a ledger cash account the configuration explicitly excludes contributes nothing to household cash or the Portfolio`` () =
    // X-1030 (6,500) is excluded in the exemplar. Named as household cash instead, it would count.
    result {
        let! excluded = read exemplarJson
        let! included = edited [ put "ledger.householdCash" "[ \"X-1010\", \"X-1020\", \"X-1030\" ]"; put "ledger.excludedCash" "[]" ] |> read
        Assert.Equal((60000.0<usdToday>, 66500.0<usdToday>), (householdCash excluded, householdCash included))
        // The Portfolio's other parts are the investment accounts; none of them is the excluded cash account.
        Assert.Equal<string list>(
            [ "Example Joint Brokerage"; "Example Individual Brokerage"; "Example 401k"; "Example Roth 401k"; "Example Rollover IRA"
              "Example Spouse IRA"; "Example Roth IRA"; "Example Spouse Roth IRA"; "Example HSA" ],
            accounts excluded |> List.map _.accountName)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.5 a ledger liability the configuration names as settled at the start reduces household cash at the start by the liability's Start State balance`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.5 a ledger liability the configuration explicitly excludes neither reduces household cash nor appears as a Loan`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.5 a ledger liability named by a Loan is not settled from household cash at the start`` () =
    // X-2100 (210,030) is named by the home mortgage Loan; X-2010 (2,300) is settled; X-2900 (150) excluded.
    result {
        let! h = read exemplarJson
        Assert.Equal(
            (Some "X-2100", 2300.0<usdToday>),
            ((cfg h).loans |> List.find (fun l -> l.name = "Home mortgage") |> _.ledgerLiability, settledLiabilities h))
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.5 a ledger cash account the configuration does not classify fails the Run before any Life is simulated with an error naming the account`` () =
    let problems = edited [ put "ledger.excludedCash" "[]" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdCashAccountUnclassified("X-1030", "Example Rental Operating") ], problems)

[<Fact>]
let ``REQ-MC-2.5 a ledger liability that is neither settled, named by a Loan nor excluded fails the Run before any Life is simulated with an error naming the liability`` () =
    let problems = edited [ put "ledger.excludedLiabilities" "[]" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdLiabilityUnclassified("X-2900", "Example Payroll Clearing") ], problems)

// =============================================================================
// REQ-MC-2.6 — taxable cost basis and holding period
// =============================================================================

let private withLine (account: string) (security: string) (change: Line -> Line) (accounts: InvestmentAccount list) =
    accounts
    |> List.map (fun a ->
        if a.accountName <> account then a
        else { a with lines = a.lines |> List.map (fun l -> if l.securityName = security then change l else l) })

[<Fact>]
let ``REQ-MC-2.6 a taxable line's cost basis is its reported cost basis, not its market value`` () =
    // Joint brokerage total market: value 250,000, reported cost 150,000. Individual brokerage aggregate bond: 60,000, 62,000.
    result {
        let! h = read exemplarJson
        let basisOf account security =
            (theAccount account h).lines |> List.find (fun l -> l.line.securityName = security) |> _.line.reportedCostBasis
        Assert.Equal<float<usdToday> option list>(
            [ Some 150000.0<usdToday>; Some 62000.0<usdToday> ],
            [ basisOf "Example Joint Brokerage" "Example Total Market Index Fund"
              basisOf "Example Individual Brokerage" "Example Aggregate Bond Fund" ])
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.6 a taxable line with no reported cost basis fails the Run before any Life is simulated with an error naming the account and the Security`` () =
    let startState =
        investmentAccounts
        |> withLine "Example Individual Brokerage" "Example International Index Fund" (fun l -> { l with reportedCostBasis = None })
        |> startStateWithAccounts
    let problems = exemplarJson |> readOn startState |> problemsOf
    Assert.Equal<MonteCarloError list>(
        [ HouseholdTaxableLineWithoutCostBasis("Example Individual Brokerage", "Example International Index Fund") ],
        problems)

[<Theory>]
[<InlineData("TaxDeferred")>]
[<InlineData("Roth")>]
[<InlineData("Hsa")>]
let ``REQ-MC-2.6 for each non-taxable tax treatment, a line with no reported cost basis does not fail the Run`` (treatment: string) =
    let treatmentOf =
        match treatment with
        | "TaxDeferred" -> TaxTreatment.TaxDeferred
        | "Roth" -> TaxTreatment.Roth
        | _ -> TaxTreatment.Hsa
    let expectedAccounts =
        match treatment with
        | "TaxDeferred" -> [ "Example 401k"; "Example Rollover IRA"; "Example Spouse IRA" ]
        | "Roth" -> [ "Example Roth 401k"; "Example Roth IRA"; "Example Spouse Roth IRA" ]
        | _ -> [ "Example HSA" ]
    // Every line of every account of the treatment loses its reported cost basis.
    let startState =
        investmentAccounts
        |> List.map (fun a ->
            if a.taxTreatment = treatmentOf then
                { a with lines = a.lines |> List.map (fun l -> { l with reportedCostBasis = None }) }
            else a)
        |> startStateWithAccounts
    result {
        let! h = exemplarJson |> readOn startState
        Assert.Equal<(string * float<usdToday> option list) list>(
            expectedAccounts |> List.map (fun a -> a, (investmentAccounts |> List.find (fun x -> x.accountName = a)).lines |> List.map (fun _ -> None)),
            expectedAccounts |> List.map (fun a -> a, (theAccount a h).lines |> List.map _.line.reportedCostBasis))
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.6 a taxable line with reported lots takes each lot's acquisition date as its holding period, so a lot acquired more than a year before the as-of date is long-term at the start`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.6 a taxable line with reported lots has a lot acquired within the year before the as-of date short-term until one year after its acquisition date`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-2.6 a taxable line without lots is short-term on the day before twelve months after the as-of date and long-term from twelve months after the as-of date`` () =
    Assert.Fail "placeholder: not yet written"

// =============================================================================
// REQ-MC-2.7 — Roth contribution basis
// =============================================================================

[<Theory>]
[<InlineData("Example Roth IRA", 45000.0)>]
[<InlineData("Example Roth 401k", 38000.0)>]
let ``REQ-MC-2.7 for each of a Roth IRA and a Roth employer plan, the account's contribution basis is its Start State contribution basis`` (account: string, basis: float) =
    result {
        let! h = read exemplarJson
        Assert.Equal(basis * 1.0<usdToday>, (theAccount account h).contributionBasis)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.7 a Roth account whose Start State has no contribution basis has a contribution basis of zero`` () =
    result {
        let! h = read exemplarJson
        let inStartState = investmentAccounts |> List.find (fun a -> a.accountName = "Example Spouse Roth IRA")
        Assert.Equal((None, 0.0<usdToday>), (inStartState.contributionBasis, (theAccount "Example Spouse Roth IRA" h).contributionBasis))
        return ()
    }
    |> railroadWrapper

// =============================================================================
// REQ-MC-2.8 — account kinds and the brokerage
// =============================================================================

[<Theory>]
[<InlineData("Brokerage", "Example Joint Brokerage")>]
[<InlineData("EmployerPlan", "Example 401k")>]
[<InlineData("Ira", "Example Rollover IRA")>]
[<InlineData("RothIra", "Example Roth IRA")>]
[<InlineData("RothEmployerPlan", "Example Roth 401k")>]
[<InlineData("Hsa", "Example HSA")>]
let ``REQ-MC-2.8 for each kind, an account of that kind whose tax treatment agrees with it is accepted with that kind`` (kind: string, account: string) =
    result {
        let! h = read exemplarJson
        Assert.Equal(kindNamed kind, (theAccount account h).kind)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.8 two taxable accounts both of kind brokerage are one brokerage holding every line of both`` () =
    result {
        let! h = read exemplarJson
        let tables = RunTables.build h
        let brokerage = tables.accounts |> Array.filter (fun a -> a.kind = Brokerage) |> List.ofArray
        let startLines =
            tables.slots
            |> Array.filter (fun s -> brokerage |> List.exists (fun b -> b.index = s.account))
            |> Array.choose (fun s ->
                match s.source with
                | StartLine(account, security) -> Some(account, security)
                | _ -> None)
            |> List.ofArray
            |> List.sort
        Assert.Equal<string list list>([ [ "Example Joint Brokerage"; "Example Individual Brokerage" ] ], brokerage |> List.map _.memberAccounts)
        Assert.Equal<(string * string) list>(
            [ "Example Individual Brokerage", "Example Aggregate Bond Fund"
              "Example Individual Brokerage", "Example International Index Fund"
              "Example Joint Brokerage", "Example Money Market Fund"
              "Example Joint Brokerage", "Example Total Market Index Fund" ],
            startLines)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.8 the brokerage is one account for the policy, the buckets and tax: neither of two taxable accounts is carried as an account apart from the brokerage`` () =
    result {
        let! h = read exemplarJson
        let tables = RunTables.build h
        let carrying =
            tables.accounts
            |> Array.filter (fun a ->
                a.memberAccounts |> List.exists (fun m -> m = "Example Joint Brokerage" || m = "Example Individual Brokerage"))
            |> Array.map (fun a -> a.kind, a.memberAccounts)
            |> List.ofArray
        Assert.Equal<(AccountKind * string list) list>(
            [ Brokerage, [ "Example Joint Brokerage"; "Example Individual Brokerage" ] ],
            carrying)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.8 an Investment Account the configuration gives no kind fails the Run before any Life is simulated with an error naming the account`` () =
    let problems = edited [ remove "accounts[4].kind" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdAccountKindMissing "Example Rollover IRA" ], problems)

[<Theory>]
[<InlineData("EmployerPlan")>]
[<InlineData("Ira")>]
[<InlineData("RothIra")>]
[<InlineData("RothEmployerPlan")>]
[<InlineData("Hsa")>]
let ``REQ-MC-2.8 a taxable account configured with any kind but brokerage fails the Run before any Life is simulated with an error naming the account`` (kind: string) =
    let problems = edited [ put "accounts[1].kind" $"\"{kind}\"" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>(
        [ HouseholdAccountKindAtOddsWithTaxTreatment("Example Individual Brokerage", kind, "Taxable") ],
        problems)

[<Theory>]
[<InlineData(4, "Example Rollover IRA", "Brokerage", "TaxDeferred")>]
[<InlineData(4, "Example Rollover IRA", "RothIra", "TaxDeferred")>]
[<InlineData(4, "Example Rollover IRA", "RothEmployerPlan", "TaxDeferred")>]
[<InlineData(4, "Example Rollover IRA", "Hsa", "TaxDeferred")>]
[<InlineData(6, "Example Roth IRA", "Brokerage", "Roth")>]
[<InlineData(6, "Example Roth IRA", "EmployerPlan", "Roth")>]
[<InlineData(6, "Example Roth IRA", "Ira", "Roth")>]
[<InlineData(6, "Example Roth IRA", "Hsa", "Roth")>]
[<InlineData(8, "Example HSA", "Brokerage", "Hsa")>]
[<InlineData(8, "Example HSA", "EmployerPlan", "Hsa")>]
[<InlineData(8, "Example HSA", "Ira", "Hsa")>]
[<InlineData(8, "Example HSA", "RothIra", "Hsa")>]
[<InlineData(8, "Example HSA", "RothEmployerPlan", "Hsa")>]
let ``REQ-MC-2.8 for each non-taxable tax treatment, an account configured with a kind at odds with it fails the Run before any Life is simulated with an error naming the account`` (index: int, account: string, kind: string, treatment: string) =
    // The HSA's contribution item belongs to an HSA only; it is dropped so the kind is the one thing wrong.
    let dropHsaContribution = if account = "Example HSA" then [ remove $"accounts[{index}].hsaContribution" ] else []
    let problems = edited ([ put $"accounts[{index}].kind" $"\"{kind}\"" ] @ dropHsaContribution) |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdAccountKindAtOddsWithTaxTreatment(account, kind, treatment) ], problems)

// =============================================================================
// REQ-MC-3.17 — a Loan against its ledger liability
// =============================================================================

// The home mortgage Loan's balance is 210,000 and names X-2100; the tolerance is 50.
let private withMortgageLedgerBalance (balance: float) : StartState =
    let changed = liabilities |> List.map (fun l -> if l.code = "X-2100" then { l with balance = balance * 1.0<usdToday> } else l)
    StartState.create asOf persons investmentAccounts cashAccounts changed properties |> mustStartState

[<Theory>]
[<InlineData(210050.01)>]
[<InlineData(209949.99)>]
let ``REQ-MC-3.17 a Loan whose balance differs from its ledger liability's Start State balance by more than the configured tolerance fails the Run with an error naming the loan, the Loan's balance and the liability's balance`` (ledgerBalance: float) =
    let problems = exemplarJson |> readOn (withMortgageLedgerBalance ledgerBalance) |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdLoanBalanceOutsideTolerance("Home mortgage", 210000.0, ledgerBalance) ], problems)

[<Theory>]
[<InlineData(210050.0)>]
[<InlineData(209950.0)>]
let ``REQ-MC-3.17 a Loan whose balance differs from its ledger liability's Start State balance by exactly the configured tolerance is accepted`` (ledgerBalance: float) =
    result {
        let! h = exemplarJson |> readOn (withMortgageLedgerBalance ledgerBalance)
        Assert.Equal(210000.0<usd>, (cfg h).loans |> List.find (fun l -> l.name = "Home mortgage") |> _.balance)
        return ()
    }
    |> railroadWrapper

[<Theory>]
[<InlineData(1.0)>]
[<InlineData(150000.0)>]
let ``REQ-MC-3.17 a Loan that names no ledger liability is accepted whatever its balance`` (balance: float) =
    // The rental mortgage names no ledger liability; the ledger's liabilities are unchanged.
    result {
        let! h = edited [ put "loans[1].balance" (string balance) ] |> read
        let rental = (cfg h).loans |> List.find (fun l -> l.name = "Rental mortgage")
        Assert.Equal((None, balance * 1.0<usd>), (rental.ledgerLiability, rental.balance))
        return ()
    }
    |> railroadWrapper

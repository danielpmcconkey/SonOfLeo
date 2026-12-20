module Tests.Isolated.MonteCarlo.StartState

open Xunit
open App.Utility.IAppError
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
    // Household cash: X-1010 18,000 + X-1020 42,000 = 60,000. X-2010 (2,300) is settled: 60,000 - 2,300 = 57,700.
    // Excluded instead of settled, X-2010 leaves household cash at the start at 60,000.
    result {
        let! settled = read exemplarJson
        let! notSettled =
            edited [ put "ledger.settledLiabilities" "[]"; put "ledger.excludedLiabilities" "[ \"X-2900\", \"X-2010\" ]" ] |> read
        Assert.Equal((57700.0<usdToday>, 60000.0<usdToday>), (householdCashAtStart settled, householdCashAtStart notSettled))
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.5 a ledger liability the configuration explicitly excludes neither reduces household cash nor appears as a Loan`` () =
    // X-2900 (150) is excluded: household cash at the start is 60,000 - 2,300 (X-2010 settled) = 57,700. Settled
    // instead, it would be 57,550. The Loans are the home mortgage (X-2100) and the rental mortgage (no ledger liability).
    result {
        let! excluded = read exemplarJson
        let! settled =
            edited [ put "ledger.settledLiabilities" "[ \"X-2010\", \"X-2900\" ]"; put "ledger.excludedLiabilities" "[]" ] |> read
        let loans = (RunTables.build excluded).loans |> List.map (fun s -> s.loan.name, s.loan.ledgerLiability)
        Assert.Equal((57700.0<usdToday>, 57550.0<usdToday>), (householdCashAtStart excluded, householdCashAtStart settled))
        Assert.Equal<(string * string option) list>([ "Home mortgage", Some "X-2100"; "Rental mortgage", None ], loans)
        return ()
    }
    |> railroadWrapper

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
    // In an invented variant the total market fund's reported cost is 135,000 and the bond fund's 41,000, values unchanged.
    let variant =
        investmentAccounts
        |> withLine "Example Joint Brokerage" "Example Total Market Index Fund" (fun l -> { l with reportedCostBasis = Some 135000.0<usdToday> })
        |> withLine "Example Individual Brokerage" "Example Aggregate Bond Fund" (fun l -> { l with reportedCostBasis = Some 41000.0<usdToday> })
        |> startStateWithAccounts
    let basisOf account security h =
        (theAccount account h).lines |> List.find (fun l -> l.line.securityName = security) |> _.line.reportedCostBasis
    let bases h =
        [ basisOf "Example Joint Brokerage" "Example Total Market Index Fund" h
          basisOf "Example Individual Brokerage" "Example Aggregate Bond Fund" h ]
    result {
        let! h = read exemplarJson
        let! changed = exemplarJson |> readOn variant
        Assert.Equal<float<usdToday> option list list>(
            [ [ Some 150000.0<usdToday>; Some 62000.0<usdToday> ]; [ Some 135000.0<usdToday>; Some 41000.0<usdToday> ] ],
            [ bases h; bases changed ])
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

[<Fact>]
let ``REQ-MC-2.6 a taxable cash line with no reported cost basis does not fail the Run and takes its market value as its basis`` () =
    let startState =
        investmentAccounts
        |> withLine "Example Joint Brokerage" "Example Money Market Fund" (fun l -> { l with reportedCostBasis = None })
        |> startStateWithAccounts
    result {
        let! h = exemplarJson |> readOn startState
        let basis =
            (theAccount "Example Joint Brokerage" h).lines
            |> List.find (fun l -> l.line.securityName = "Example Money Market Fund")
            |> _.line.reportedCostBasis
        Assert.Equal<float<usdToday> option>(Some 20000.0<usdToday>, basis)
        return ()
    }
    |> railroadWrapper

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

// Each lot of a line of the configured household, with whether it is long-term on each of the given dates.
let private longTermOn (dates: NodaTime.LocalDate list) (account: string) (security: string) (h: HouseholdConfig) =
    (theAccount account h).lines
    |> List.find (fun l -> l.line.securityName = security)
    |> _.line
    |> lotsForHoldingPeriod asOf
    |> List.map (fun lot -> lot.acquiredDate, lot.quantity, dates |> List.map (fun d -> isLongTermOn d lot))

[<Fact>]
let ``REQ-MC-2.6 a taxable line with reported lots takes each lot's acquisition date as its holding period, so a lot acquired more than a year before the as-of date is long-term at the start`` () =
    // The joint brokerage's total market fund: lots of 1,200 acquired 2015-04-10 and 800 acquired 2021-09-02; as of 2026-12-15.
    result {
        let! h = read exemplarJson
        Assert.Equal<(NodaTime.LocalDate * float * bool list) list>(
            [ NodaTime.LocalDate(2015, 4, 10), 1200.0, [ true ]; NodaTime.LocalDate(2021, 9, 2), 800.0, [ true ] ],
            h |> longTermOn [ asOf ] "Example Joint Brokerage" "Example Total Market Index Fund")
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.6 a taxable line with reported lots has a lot acquired within the year before the as-of date short-term until one year after its acquisition date`` () =
    // The joint brokerage's total market fund with its 800-share lot acquired 2026-06-01 instead, within the year before
    // the as-of date (2026-12-15): short-term at the start and on 2027-05-31, long-term from 2027-06-01. The 2015 lot
    // is long-term throughout.
    let recent = NodaTime.LocalDate(2026, 6, 1)
    let startState =
        investmentAccounts
        |> withLine "Example Joint Brokerage" "Example Total Market Index Fund" (fun l ->
            { l with lots = l.lots |> List.map (fun lot -> if lot.quantity = 800.0 then { lot with acquiredDate = recent } else lot) })
        |> startStateWithAccounts
    let dates = [ asOf; NodaTime.LocalDate(2027, 5, 31); NodaTime.LocalDate(2027, 6, 1) ]
    result {
        let! h = exemplarJson |> readOn startState
        Assert.Equal<(NodaTime.LocalDate * float * bool list) list>(
            [ NodaTime.LocalDate(2015, 4, 10), 1200.0, [ true; true; true ]; recent, 800.0, [ false; false; true ] ],
            h |> longTermOn dates "Example Joint Brokerage" "Example Total Market Index Fund")
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.6 a taxable line without lots is short-term on the day before twelve months after the as-of date and long-term from twelve months after the as-of date`` () =
    // The individual brokerage's aggregate bond fund (6,000 shares) has no lots; as of 2026-12-15, its shares are one
    // holding, short-term at the start and on 2027-12-14, long-term on 2027-12-15.
    let dates = [ asOf; NodaTime.LocalDate(2027, 12, 14); NodaTime.LocalDate(2027, 12, 15) ]
    result {
        let! h = read exemplarJson
        Assert.Equal<(NodaTime.LocalDate * float * bool list) list>(
            [ asOf, 6000.0, [ false; false; true ] ],
            h |> longTermOn dates "Example Individual Brokerage" "Example Aggregate Bond Fund")
        return ()
    }
    |> railroadWrapper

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

[<Fact>]
let ``REQ-MC-2.8 an Investment Account none of whose owners is the primary Person or the spouse is left out of the Portfolio and needs no kind`` () =
    // An invented taxable account owned only by Riley Example (neither the primary Person nor the spouse), worth 9,000,
    // with no kind configured. A second, owned by the primary Person and Riley Example together, has no kind either.
    let line: Line =
        { securityName = "Example Total Market Index Fund"
          benchmark = Some "Example US Total Market"
          investmentType = Some "Equity Fund"
          quantity = 72.0
          marketValue = 9000.0<usdToday>
          reportedCostBasis = Some 7000.0<usdToday>
          lots = [] }
    let custodial owners name : InvestmentAccount =
        { accountName = name
          taxTreatment = TaxTreatment.Taxable
          owners = owners
          snapshotDate = Some(NodaTime.LocalDate(2026, 11, 30))
          contributionBasis = None
          lines = [ line ] }
    let thirdParty = startStateWithAccounts (investmentAccounts @ [ custodial [ "Riley Example" ] "Example Custodial Account" ])
    let shared =
        startStateWithAccounts (investmentAccounts @ [ custodial [ primaryName; "Riley Example" ] "Example Shared Account" ])
    result {
        let! h = exemplarJson |> readOn thirdParty
        let brokerage =
            (RunTables.build h).accounts |> Array.filter (fun a -> a.kind = Brokerage) |> Array.map _.memberAccounts |> List.ofArray
        Assert.Equal<string list>([ "Example Custodial Account" ], excludedAccounts h)
        Assert.False(accounts h |> List.exists (fun a -> a.accountName = "Example Custodial Account"))
        Assert.Equal<string list list>([ [ "Example Joint Brokerage"; "Example Individual Brokerage" ] ], brokerage)
        // Owned in part by the primary Person, the account is the household's and needs its kind.
        Assert.Equal<MonteCarloError list>(
            [ HouseholdAccountKindMissing "Example Shared Account" ],
            exemplarJson |> readOn shared |> problemsOf)
        return ()
    }
    |> railroadWrapper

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

// =============================================================================
// The Start State from the route reads (REQ-MC-2.1, 2.4, 2.6, 2.8), on invented route records
// =============================================================================

module private RouteReads =
    type Person = Ui.InterfaceBridge.InterfaceContracts.PersonContracts.PersonReturn
    type Ledger = Ui.InterfaceBridge.InterfaceContracts.AccountContracts.AccountReturn
    type Balance = Ui.InterfaceBridge.InterfaceContracts.AccountContracts.AccountBalanceReturn
    type HoldingAccount = Ui.InterfaceBridge.InterfaceContracts.PositionsContracts.HoldingsAsOfAccountReturn
    type HoldingLine = Ui.InterfaceBridge.InterfaceContracts.PositionsContracts.HoldingsAsOfLineReturn
    type ListedAccount = Ui.InterfaceBridge.InterfaceContracts.PositionsContracts.InvestmentAccountReturn
    type PropertyRead = Ui.InterfaceBridge.InterfaceContracts.PositionsContracts.PropertyReturn
    type Reads = Ui.InterfaceBridge.InterfaceContracts.MonteCarloHouseholdContracts.StartStateRouteReads
    type Dimension = Ui.InterfaceBridge.InterfaceContracts.PositionsContracts.DimensionValueReturn
    type SnapshotLot = Ui.InterfaceBridge.InterfaceContracts.PositionsContracts.AccountSnapshotLotReturn

    let stamp = NodaTime.Instant.FromUtc(2026, 1, 1, 0, 0)
    let date (y: int) (m: int) (d: int) = NodaTime.LocalDate(y, m, d)
    let asOf = date 2026 12 15

    let person: Person = { personName = "Avery Example"; birthdate = date 1975 6 14; createdAt = stamp; modifiedAt = stamp }

    let ledger (code: string) (name: string) (accountType: string) (subType: string option) (activeEnd: NodaTime.LocalDate option) : Ledger =
        { code = code
          name = name
          accountTypeSt = accountType
          activeBegin = date 2020 1 1
          activeEnd = activeEnd
          subType = subType
          parentCode = None
          parentName = None
          reference = None
          createdAt = stamp
          modifiedAt = stamp }

    let balance (code: string) (amount: decimal) : Balance =
        { accountCode = code; accountName = code; totalCredits = 0m; totalDebits = 0m; netBalance = amount }

    let holdingLine (dimensions: (string * string) list) : HoldingLine =
        { securityName = "Example Fund"
          ticker = None
          dimensionValues = dimensions |> List.map (fun (d, v) -> ({ dimension = d; valueName = v }: Dimension))
          basisMethod = None
          quantity = 400m
          price = 25m
          marketValue = 10000m
          reportedCostBasis = Some 8000m
          lots =
            [ ({ acquiredDate = date 2018 3 1; quantity = 300m; reportedCostBasis = Some 5000m }: SnapshotLot)
              ({ acquiredDate = date 2026 2 1; quantity = 100m; reportedCostBasis = Some 3000m }: SnapshotLot) ] }

    let holdingAccount (name: string) (treatment: string) (lines: HoldingLine list) : HoldingAccount =
        { accountName = name
          institution = "Example Institution"
          accountGroup = "Example Group"
          taxTreatment = treatment
          owners = [ "Avery Example" ]
          ledgerAccount = None
          snapshotDate = date 2026 11 30
          provenance = "Recorded"
          contributionBasis = None
          lines = lines }

    let listed (name: string) (treatment: string) (activeEnd: NodaTime.LocalDate option) : ListedAccount =
        { accountName = name
          institution = "Example Institution"
          accountGroup = "Example Group"
          taxTreatment = treatment
          owners = [ "Avery Example" ]
          activeBegin = date 2020 1 1
          activeEnd = activeEnd
          ledgerAccount = None
          createdAt = stamp
          modifiedAt = stamp }

    let property (use': string) (acquired: NodaTime.LocalDate) (disposed: NodaTime.LocalDate option) : PropertyRead =
        { propertyName = "Example House"
          propertyUse = use'
          owners = [ "Avery Example" ]
          acquisitionDate = acquired
          disposalDate = disposed
          purchaseBasis = 300000m
          assetAccounts = []
          mortgageAccounts = []
          mortgageBalanceAccounts = []
          createdAt = stamp
          modifiedAt = stamp }

    let reads: Reads =
        { asOf = asOf
          persons = [ person ]
          holdingsAsOf = [ holdingAccount "Example Brokerage" "Taxable" [ holdingLine [ "Benchmark", "Example US Total Market"; "InvestmentType", "Equity Fund" ] ] ]
          investmentAccounts = [ listed "Example Brokerage" "Taxable" None ]
          ledgerAccounts =
            [ ledger "X-1010" "Example Checking" "Asset" (Some "Cash") None
              ledger "X-1500" "Example Equipment" "Asset" None None
              ledger "X-2010" "Example Credit Card" "Liability" None None
              ledger "X-1090" "Example Closed Savings" "Asset" (Some "Cash") (Some(date 2026 12 14)) ]
          ledgerBalances = [ balance "X-1010" 18000m; balance "X-1500" 900m; balance "X-2010" 2300m; balance "X-1090" 0m ]
          properties = [ property "PrimaryResidence" (date 2015 5 1) None ] }

    let convert (r: Reads) = Ui.InterfaceBridge.BoundaryConverters.MonteCarloStartStateConverters.``convert [StartStateRouteReads] to [StartState]`` r

    let failure (r: Result<StartState, IAppError>) : MonteCarloError =
        match r with
        | Error(AsError(e: MonteCarloError)) -> e
        | Error e -> failwith $"Wrong error. {e.DomainName}.{e.CaseName}: {e.ToMessage()}"
        | Ok _ -> failwith "Expected failure; got success"

[<Fact>]
let ``REQ-MC-2.1 the Start State holds the balance of each ledger cash account and liability active on the as-of date, and no other ledger account`` () =
    // Active: X-1010 cash 18,000 and X-2010 liability 2,300. X-1500 is an asset but not cash; X-1090 ended the day before.
    result {
        let! s = RouteReads.convert RouteReads.reads
        Assert.Equal<(string * float<usdToday>) list list>(
            [ [ "X-1010", 18000.0<usdToday> ]; [ "X-2010", 2300.0<usdToday> ] ],
            [ StartState.cashAccounts s |> List.map (fun b -> b.code, b.balance); StartState.liabilities s |> List.map (fun b -> b.code, b.balance) ])
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.1 a ledger cash account or liability active on the as-of date whose balance the balance read omits fails the Run with an error naming the account`` () =
    let reads = { RouteReads.reads with ledgerBalances = RouteReads.reads.ledgerBalances |> List.filter (fun b -> b.accountCode <> "X-2010") }
    Assert.Equal(StartStateBalanceMissing "X-2010", RouteReads.convert reads |> RouteReads.failure)

[<Theory>]
[<InlineData("2026-12-15", "", true)>]
[<InlineData("2026-12-16", "", false)>]
[<InlineData("2015-05-01", "2026-12-16", true)>]
[<InlineData("2015-05-01", "2026-12-15", false)>]
let ``REQ-MC-2.1 a Property is owned on the as-of date when acquired on or before it and not disposed of on or before it`` (acquired: string, disposed: string, owned: bool) =
    let parse (raw: string) = NodaTime.Text.LocalDatePattern.Iso.Parse(raw).Value
    let disposal = if disposed = "" then None else Some(parse disposed)
    let reads = { RouteReads.reads with properties = [ RouteReads.property "Rental" (parse acquired) disposal ] }
    result {
        let! s = RouteReads.convert reads
        Assert.Equal<(string * PropertyUse * bool) list>(
            [ "Example House", Rental, owned ],
            StartState.properties s |> List.map (fun p -> p.propertyName, p.propertyUse, p.ownedOnAsOf))
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.1 a Property whose use the read gives as neither a primary residence nor a rental fails the Run with an error naming the read and the value`` () =
    let reads = { RouteReads.reads with properties = [ RouteReads.property "Vacation" (RouteReads.date 2015 5 1) None ] }
    Assert.Equal(StartStateRouteValueInvalid("Property List", "propertyUse", "Vacation"), RouteReads.convert reads |> RouteReads.failure)

[<Fact>]
let ``REQ-MC-2.1 an Investment Account active on the as-of date that the as-of read omits is in the Start State with no snapshot and no lines, and one ended before the as-of date is not`` () =
    let reads =
        { RouteReads.reads with
            investmentAccounts =
                RouteReads.reads.investmentAccounts
                @ [ RouteReads.listed "Example New IRA" "TaxDeferred" None
                    RouteReads.listed "Example Closed IRA" "TaxDeferred" (Some(RouteReads.date 2026 12 14)) ] }
    result {
        let! s = RouteReads.convert reads
        Assert.Equal<(string * bool * int) list>(
            [ "Example Brokerage", true, 1; "Example New IRA", false, 0 ],
            StartState.investmentAccounts s |> List.map (fun a -> a.accountName, a.snapshotDate.IsSome, a.lines.Length))
        return ()
    }
    |> railroadWrapper

[<Theory>]
[<InlineData("Holding FetchAsOf")>]
[<InlineData("InvestmentAccount List")>]
let ``REQ-MC-2.8 for each read giving an Investment Account's tax treatment, a tax treatment the simulator does not know fails the Run with an error naming the read and the value`` (read: string) =
    let reads =
        if read = "Holding FetchAsOf" then
            { RouteReads.reads with holdingsAsOf = [ RouteReads.holdingAccount "Example Brokerage" "Annuity" [] ] }
        else
            { RouteReads.reads with investmentAccounts = RouteReads.reads.investmentAccounts @ [ RouteReads.listed "Example New Account" "Annuity" None ] }
    Assert.Equal(StartStateRouteValueInvalid(read, "taxTreatment", "Annuity"), RouteReads.convert reads |> RouteReads.failure)

[<Fact>]
let ``REQ-MC-2.4 a line's Benchmark and investment type are its Security's Benchmark and investment type, and absent when the Security has none`` () =
    let lines =
        [ RouteReads.holdingLine [ "Benchmark", "Example US Total Market"; "InvestmentType", "Equity Fund"; "Sector", "Broad" ]
          { RouteReads.holdingLine [ "Sector", "Broad" ] with securityName = "Example Plain Fund" } ]
    let reads = { RouteReads.reads with holdingsAsOf = [ RouteReads.holdingAccount "Example Brokerage" "Taxable" lines ] }
    result {
        let! s = RouteReads.convert reads
        Assert.Equal<(string * string option * string option) list>(
            [ "Example Fund", Some "Example US Total Market", Some "Equity Fund"; "Example Plain Fund", None, None ],
            (StartState.investmentAccounts s).Head.lines |> List.map (fun l -> l.securityName, l.benchmark, l.investmentType))
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-2.6 a line's reported cost basis and reported lots are the snapshot's`` () =
    // The invented line: 400 shares worth 10,000, reported cost 8,000; lots of 300 (2018-03-01, cost 5,000) and 100
    // (2026-02-01, cost 3,000).
    result {
        let! s = RouteReads.convert RouteReads.reads
        let line = (StartState.investmentAccounts s).Head.lines.Head
        Assert.Equal(Some 8000.0<usdToday>, line.reportedCostBasis)
        Assert.Equal<(NodaTime.LocalDate * float * float<usdToday> option) list>(
            [ RouteReads.date 2018 3 1, 300.0, Some 5000.0<usdToday>; RouteReads.date 2026 2 1, 100.0, Some 3000.0<usdToday> ],
            line.lots |> List.map (fun l -> l.acquiredDate, l.quantity, l.reportedCostBasis))
        return ()
    }
    |> railroadWrapper

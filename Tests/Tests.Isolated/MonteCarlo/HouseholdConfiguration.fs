module Tests.Isolated.MonteCarlo.HouseholdConfiguration

open System.Text.Json.Nodes
open System.Text.RegularExpressions
open NodaTime
open Xunit
open App.Utility.IAppError
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.StartState
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloHouseholdConverters
open Ui.InterfaceBridge.BoundaryConverters.MonteCarloDataConverters
open Tests.Helpers.Railroad
open Tests.Helpers.MonteCarloExemplar

module Projection = Business.FinancialServices.MonteCarlo.RulesProjection
module Stubs = Tests.Isolated.MonteCarlo.FiTestStubs

// The household configuration read and checked (REQ-MC-3.1, 3.2, 3.21, 3.22), on the exemplar
// configuration (Tests.Helpers/MonteCarlo/household.exemplar.json) and invented variants of it.
// Every expected value is read off the exemplar file or the variant by hand; none is obtained from the
// code under test. The helpers below are shared with StartState.fs and Schedules.fs.

// =============================================================================
// Shared helpers: editing the exemplar's JSON, building Start States, reading the result
// =============================================================================

let private segment = Regex(@"^([^\[]+)((?:\[\d+\])*)$")

// "a.b[2].c" as its steps: a name, then any list indexes.
let private steps (path: string) : (string * int list) list =
    path.Split('.')
    |> List.ofArray
    |> List.map (fun s ->
        let m = segment.Match s
        let indexes =
            Regex.Matches(m.Groups[2].Value, @"\d+") |> Seq.map (fun i -> int i.Value) |> List.ofSeq
        m.Groups[1].Value, indexes)

let private walkTo (root: JsonNode) (path: (string * int list) list) : JsonNode =
    path
    |> List.fold
        (fun (node: JsonNode) (name, indexes) ->
            indexes |> List.fold (fun (n: JsonNode) i -> n.AsArray()[i]) (node.AsObject()[name]))
        root

// The object holding the path's last item, and that item's name.
let private parentOf (root: JsonNode) (path: string) : JsonObject * string =
    let all = steps path
    let last, lastIndexes = all |> List.last
    if not lastIndexes.IsEmpty then failwith $"{path} ends in a list index"
    (walkTo root (all |> List.take (all.Length - 1))).AsObject(), last

let exemplarJson = json ()

/// The exemplar's JSON with the edits applied, in order.
let edited (edits: (JsonNode -> unit) list) : string =
    let root = JsonNode.Parse exemplarJson
    edits |> List.iter (fun edit -> edit root)
    root.ToJsonString()

let remove (path: string) (root: JsonNode) : unit =
    let parent, name = parentOf root path
    if not (parent.Remove name) then failwith $"{path} is not in the configuration"

let put (path: string) (rawJson: string) (root: JsonNode) : unit =
    let parent, name = parentOf root path
    parent[name] <- JsonNode.Parse rawJson

let nodeAt (path: string) (root: JsonNode) : JsonNode = walkTo root (steps path)

let mustStartState (r: Result<StartState, MonteCarloError list>) : StartState =
    r |> Result.defaultWith (fun ps -> failwith ((toAppError (StartStateInvalid ps)).ToMessage()))

let exemplarStartState () : StartState =
    StartState.create asOf persons investmentAccounts cashAccounts liabilities properties |> mustStartState

/// The exemplar's Start State with its Investment Accounts replaced.
let startStateWithAccounts (accounts: InvestmentAccount list) : StartState =
    StartState.create asOf persons accounts cashAccounts liabilities properties |> mustStartState

let readOn (startState: StartState) (json: string) : Result<HouseholdConfig, IAppError> = json |> readHouseholdConfig startState

let read (json: string) : Result<HouseholdConfig, IAppError> = json |> readOn (exemplarStartState ())

/// The problems a configuration that must fail was rejected with; any other outcome fails the test.
let problemsOf (r: Result<HouseholdConfig, IAppError>) : MonteCarloError list =
    match r with
    | Error(AsError(HouseholdConfigurationInvalid problems)) -> problems
    | Error e -> failwith $"Wrong error. {e.DomainName}.{e.CaseName}: {e.ToMessage()}"
    | Ok _ -> failwith "Expected failure; got success"

let cfg (h: HouseholdConfig) : Configuration = HouseholdConfig.configuration h

let theAccount (name: string) (h: HouseholdConfig) : HouseholdAccount =
    accounts h |> List.find (fun a -> a.accountName = name)

let private rules =
    lazy
        (match embeddedRulesData () with
         | Ok r -> r
         | Error e -> failwith (e.ToMessage()))

// The projection settings the configuration's economy gives with the rules data.
let private settingsOf (c: Configuration) : Result<Projection.ProjectionSettings, IAppError> =
    Projection.settings rules.Value (Some c.economy.chainedCpiGap) c.economy.realWageDifferential c.economy.medicalTrendOverCpi
    |> Result.mapError toAppError

// =============================================================================
// REQ-MC-3.1 — the exemplar is read whole
// =============================================================================

let private m (year: int) (month: int) = Month.create year month

// The exemplar configuration, transcribed by hand from household.exemplar.json.
let private exemplarConfiguration: Configuration =
    let mix stocks bonds cash : TargetMix = { stocks = stocks; bonds = bonds; cash = cash }
    let account name kind targetMix : AccountConfig =
        { account = name
          kind = Some kind
          targetMix = targetMix
          monthlyContribution = None
          lumpContributions = []
          hsaContribution = None }
    let floorLine name amount indexation startsAt endsAt rental : FloorLine =
        { name = name
          monthlyToday = amount * 1.0<usdToday>
          indexation = indexation
          startsAt = startsAt
          endsAt = endsAt
          rentalExpenseOf = rental }
    let duplex = Some "Example Rental Duplex"
    let record (pairs: (int * float) list) = pairs |> List.map (fun (y, v) -> y, v * 1.0<usd>) |> Map.ofList
    { primaryPerson = "Avery Example"
      spousePerson = "Jordan Example"
      horizonAge = 95
      state = "NC"
      accounts =
        [ { account "Example Joint Brokerage" Brokerage (mix 0.9 0.1 0.0) with
              monthlyContribution = Some { amountToday = 500.0<usdToday>; indexation = ConsumerPrices }
              lumpContributions = [ { month = m 2027 4; amount = 10000.0<usd> } ] }
          account "Example Individual Brokerage" Brokerage (mix 0.9 0.1 0.0)
          account "Example 401k" EmployerPlan (mix 0.8 0.2 0.0)
          account "Example Roth 401k" RothEmployerPlan (mix 1.0 0.0 0.0)
          account "Example Rollover IRA" Ira (mix 0.7 0.3 0.0)
          { account "Example Spouse IRA" Ira (mix 0.6 0.4 0.0) with
              monthlyContribution = Some { amountToday = 250.0<usdToday>; indexation = FixedNominal } }
          { account "Example Roth IRA" RothIra (mix 1.0 0.0 0.0) with
              lumpContributions = [ { month = m 2027 1; amount = 7000.0<usd> }; { month = m 2028 1; amount = 7000.0<usd> } ] }
          account "Example Spouse Roth IRA" RothIra (mix 1.0 0.0 0.0)
          { account "Example HSA" Hsa (mix 0.5 0.0 0.5) with
              hsaContribution = Some(LimitLessEmployer 1000.0<usdToday>) } ]
      assetClassMapping =
        { byBenchmark = Map [ "Example US Total Market", Stocks; "Example US Aggregate Bond", Bonds ]
          byInvestmentType = Map [ "Money Market", Cash; "International Equity Fund", Stocks; "Stable Value", Cash ] }
      ledger =
        { householdCash = [ "X-1010"; "X-1020" ]
          excludedCash = [ "X-1030" ]
          settledLiabilities = [ "X-2010" ]
          excludedLiabilities = [ "X-2900" ] }
      employment =
        { baseSalary = { annual = 180000.0<usd>; effective = LocalDate(2026, 3, 1); annualRaise = 0.03 }
          serviceStart = LocalDate(2012, 8, 1)
          takeHomeRate = 0.62
          spendingAllowanceToday = 15000.0<usdToday>
          employerPlan =
            { account = "Example 401k"
              rothAccount = Some "Example Roth 401k"
              permitsPartialWithdrawalsAfterSeparation = true
              pretaxDeferralPercent = 0.08
              rothDeferralPercent = 0.04
              bonusDeferralPercent = 0.1
              matchSchedule =
                [ { deferralAtLeast = 0.02; employerPercent = 0.02 }
                  { deferralAtLeast = 0.04; employerPercent = 0.035 }
                  { deferralAtLeast = 0.06; employerPercent = 0.05 } ]
              annualEmployerContribution =
                Some
                    { payCap = 250000.0<usd>
                      paidMonth = 3
                      bands =
                        [ { agePlusServiceAtLeast = 0.0; percent = 0.03 }
                          { agePlusServiceAtLeast = 60.0; percent = 0.04 }
                          { agePlusServiceAtLeast = 70.0; percent = 0.05 } ] } }
          bonus = Some { percentOfPriorYearBase = 0.15; paidMonth = 3 }
          grants =
            Some
                { outstanding =
                    [ { grantDate = LocalDate(2024, 3, 15); valueOnAsOf = 30000.0<usd>; vestingDate = LocalDate(2027, 3, 15) }
                      { grantDate = LocalDate(2025, 3, 15); valueOnAsOf = 35000.0<usd>; vestingDate = LocalDate(2028, 3, 15) } ]
                  annual = Some { valueNominal = 40000.0<usd>; monthOfYear = 3; dayOfMonth = 15; vestYears = 3 } } }
      spouseIncome = Some { monthlyToday = 3000.0<usdToday>; indexation = ConsumerPrices; endMonth = m 2040 8 }
      floor =
        [ floorLine "Groceries and household" 1500.0 ConsumerPrices StartsAtRetirementDate NoEnd None
          floorLine "Utilities" 450.0 ConsumerPrices StartsAtRetirementDate NoEnd None
          floorLine "Home insurance and property tax" 700.0 ConsumerPrices StartsAtRetirementDate NoEnd None
          floorLine "Phone contract" 90.0 FixedNominal StartsAtRetirementDate (EndsInMonth(m 2033 12)) None
          floorLine "Travel" 600.0 ConsumerPrices (StartsInMonth(m 2031 1)) (EndsInMonth(m 2050 12)) None
          floorLine "Retirement transition costs" 500.0 ConsumerPrices StartsAtRetirementDate EndsAtRetirementDate None
          floorLine "Rental property tax and insurance" 300.0 ConsumerPrices StartsAtRetirementDate NoEnd duplex
          floorLine "Rental management fee" 180.0 FixedNominal StartsAtRetirementDate NoEnd duplex ]
      lumpSums =
        [ { name = "Roof replacement"; amountToday = 20000.0<usdToday>; month = m 2029 5; funding = Portfolio }
          { name = "Replacement car"; amountToday = 35000.0<usdToday>; month = m 2034 4; funding = Portfolio }
          { name = "Family wedding gift"; amountToday = 15000.0<usdToday>; month = m 2039 6; funding = Earnings } ]
      loans =
        [ { name = "Home mortgage"
            balance = 210000.0<usd>
            annualRate = 0.0325
            monthlyPayment = 1450.0<usd>
            nextPaymentMonth = m 2027 1
            financesRental = None
            ledgerLiability = Some "X-2100" }
          { name = "Rental mortgage"
            balance = 95000.0<usd>
            annualRate = 0.045
            monthlyPayment = 900.0<usd>
            nextPaymentMonth = m 2027 1
            financesRental = duplex
            ledgerLiability = None } ]
      loanBalanceTolerance = 50.0<usdToday>
      rental =
        Some
            { property = "Example Rental Duplex"
              rent = [ { from = m 2026 1; monthly = 2100.0<usd> }; { from = m 2029 1; monthly = 2250.0<usd> } ]
              depreciationAssets =
                [ { name = "Original duplex building"; basis = 120000.0<usd>; placedInService = m 1999 4 }
                  { name = "Duplex renovation"; basis = 40000.0<usd>; placedInService = m 2015 6 } ] }
      socialSecurity =
        { primary =
            { earningsRecord =
                record
                    [ 1997, 18000.0; 1998, 24000.0; 1999, 31000.0; 2000, 38000.0; 2001, 45000.0; 2002, 52000.0
                      2003, 58000.0; 2004, 64000.0; 2005, 71000.0; 2006, 79000.0; 2007, 86000.0; 2008, 93000.0
                      2009, 98000.0; 2010, 104000.0; 2011, 105000.0; 2012, 108000.0; 2013, 111000.0; 2014, 114000.0
                      2015, 116000.0; 2016, 117000.0; 2017, 120000.0; 2018, 124000.0; 2019, 128000.0; 2020, 132000.0
                      2021, 136000.0; 2022, 140000.0; 2023, 150000.0; 2024, 158000.0; 2025, 165000.0 ]
              claimingAge = { years = 70; months = 0 } }
          primaryFutureEarnings = WageBase
          spouse =
            { earningsRecord =
                record
                    [ 2001, 21000.0; 2002, 26000.0; 2003, 30000.0; 2004, 33000.0; 2005, 36000.0
                      2006, 39000.0; 2007, 41000.0; 2008, 43000.0; 2009, 44000.0; 2010, 46000.0 ]
              claimingAge = { years = 67; months = 0 } } }
      carriedFromWorkingLife =
        { suspendedRentalLosses = 8000.0<usd>
          capitalLossCarryforward = 0.0<usd>
          hsaUnreimbursedExpenses = 4500.0<usd> }
      healthcare =
        { benchmarkPremiumAge21Today = 420.0<usdToday>
          hsaCoverage = Family
          outOfPocketPerPersonYearToday = 2500.0<usdToday>
          supplementalPerPersonMonthlyToday = 220.0<usdToday>
          acaTaxHouseholdByYear = Map.empty }
      policy =
        { name = "baseline"
          planMethod = Projection
          cashBucketYears = 1.0
          bondBucketYears = 4.0
          acaCapMargin = 1000.0<usd>
          bracketFillTopRate = 0.12
          rothConversions = Map.empty
          rollRothEmployerPlanAtRetirement = true }
      test =
        { maxFailureRate = 0.1
          minStressFreeShare = 0.75
          correlations = [ -0.3; 0.3 ]
          decidingAssumptionSet = "Vanguard"
          assumptionSets = [ "Vanguard"; "J.P. Morgan"; "BlackRock"; "Historical" ]
          searchStart = None
          searchEnd = m 2037 6
          candidateMonths = [ 1..12 ]
          gridBands =
            [ { step = 25000.0<usdToday>; upTo = Some 1000000.0<usdToday> }
              { step = 50000.0<usdToday>; upTo = None } ]
          gridCeiling = 5000000.0<usdToday>
          availableCeiling = None
          confirmationCount = HouseholdConfig.defaultConfirmationCount
          lives = 1000
          replays = { startMonths = [ m 1966 1; m 1973 1; m 2000 1 ]; minimumWindowYears = 30 }
          realDiscountRate = 0.02
          withdrawalTaxRate = 0.15
          drawdownDepth = 0.2
          fundedRatioMinimum = 1.0
          fatTails = false
          degreesOfFreedom = 5.0
          parameterUncertaintySd = { stocks = 0.015; bonds = 0.005 } }
      economy =
        { inflationAtAsOf = 0.027
          chainedCpiGap = 0.002
          medicalTrendOverCpi = None
          realWageDifferential = None } }

[<Fact>]
let ``REQ-MC-3.1 the exemplar household configuration is accepted, and every item the Run uses is the exemplar's value for it`` () =
    result {
        let! h = read exemplarJson
        Assert.Equal(exemplarConfiguration, cfg h)
        return ()
    }
    |> railroadWrapper

// =============================================================================
// REQ-MC-3.1 — a missing or unrecognised item fails the Run, naming it
// =============================================================================

// Items the spec gives a default or makes optional (REQ-MC-3.6 bonus deferral, 3.9 vesting years,
// 3.12 spouse income, 3.15 rental tag, 3.16 financed rental, 3.17 named liability, 3.19 future
// earnings, 3.21 carried amounts, 3.22 defaulted parameters, 9.2 the annual plan's method, 12.1 search
// start), and items a
// household may simply not have (contributions, a bonus, grants, an annual employer contribution,
// a rental). Every other item of the exemplar is required. "[*]" stands for any list index.
let private optionalItems =
    Set.ofList
        [ "accounts[*].monthlyContribution"
          "accounts[*].lumpContributions"
          "accounts[*].hsaContribution"
          "employment.employerPlan.bonusDeferralPercent"
          "employment.employerPlan.annualEmployerContribution"
          "employment.bonus"
          "employment.grants"
          "employment.grants.annual"
          "employment.grants.annual.vestYears"
          "spouseIncome"
          "floor[*].rentalExpenseOf"
          "loans[*].financesRental"
          "loans[*].ledgerLiability"
          "rental"
          "socialSecurity.primary.futureEarnings"
          "carriedFromWorkingLife"
          "carriedFromWorkingLife.suspendedRentalLosses"
          "carriedFromWorkingLife.capitalLossCarryforward"
          "carriedFromWorkingLife.hsaUnreimbursedExpenses"
          "test.degreesOfFreedom"
          // REQ-MC-12.4 / 3.22: the grid's bands, the Available ceiling and the confirmation count have defaults; a band's end is given by every
          // band but the last and omitted by the last (its faults are named tests of their own).
          "test.gridBands"
          "test.gridBands[*].upTo"
          "test.availableCeiling"
          "test.confirmationCount"
          "economy.chainedCpiGap"
          "policy.bracketFillTopRate"
          "policy.annualPlanMethod"
          "economy.medicalTrendOverCpi"
          "economy.realWageDifferential" ]

// Items whose members are keyed by data (a Benchmark, a year), not items of the format.
let private keyedItems =
    Set.ofList
        [ "assetClassMapping.byBenchmark"
          "assetClassMapping.byInvestmentType"
          "socialSecurity.primary.earningsRecord"
          "socialSecurity.spouse.earningsRecord" ]

let rec private itemPaths (prefix: string) (node: JsonNode) : string list =
    match node with
    | :? JsonObject as o ->
        [ for pair in o do
              let path = if prefix = "" then pair.Key else $"{prefix}.{pair.Key}"
              yield path
              if not (keyedItems.Contains path) then
                  yield! itemPaths path pair.Value ]
    | :? JsonArray as a -> [ for i in 0 .. a.Count - 1 do yield! itemPaths $"{prefix}[{i}]" a[i] ]
    | _ -> []

let private anyIndex (path: string) = Regex.Replace(path, @"\[\d+\]", "[*]")

[<Fact>]
let ``REQ-MC-3.1 for each required item of the household configuration, a configuration missing it fails the Run before any Life is simulated with an error naming that item`` () =
    let required =
        itemPaths "" (JsonNode.Parse exemplarJson)
        |> List.filter (fun p -> not (optionalItems.Contains(anyIndex p)))
    // An account's kind is required too; its error names the account (REQ-MC-2.8).
    let expected (path: string) : MonteCarloError =
        if anyIndex path = "accounts[*].kind" then
            let accountName = (nodeAt (path.Replace(".kind", ".account")) (JsonNode.Parse exemplarJson)).GetValue<string>()
            HouseholdAccountKindMissing accountName
        else
            HouseholdItemMissing path
    let wrong =
        required
        |> List.choose (fun path ->
            let problems = edited [ remove path ] |> read |> problemsOf
            let ok =
                if anyIndex path = "accounts[*].kind" then problems |> List.contains (expected path)
                else problems = [ expected path ]
            if ok then None else Some $"{path}: %A{problems}")
    Assert.True(required.Length > 200, $"only {required.Length} required items found")
    Assert.Equal<string list>([], wrong)

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-3.13 a Floor Line missing its monthly amount fails the Run before any Life is simulated with an error naming that Floor Line's amount`` () =
    let problems = edited [ remove "floor[4].monthlyToday" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdItemMissing "floor[4].monthlyToday" ], problems)

[<Fact>]
let ``REQ-MC-3.1 a configuration carrying an unrecognised top-level item fails the Run before any Life is simulated with an error naming that item`` () =
    let problems = edited [ put "retirementBudgetNotes" "\"keep it lean\"" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdItemUnrecognised "retirementBudgetNotes" ], problems)

[<Fact>]
let ``REQ-MC-3.1 a configuration carrying an unrecognised item nested inside a Floor Line fails the Run before any Life is simulated with an error naming that item`` () =
    let problems = edited [ put "floor[1].seasonal" "true" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdItemUnrecognised "floor[1].seasonal" ], problems)

[<Theory>]
[<InlineData("\"horizonAge\": 95,", "\"horizonAge\": 95, \"horizonAge\": 90,", "horizonAge")>]
[<InlineData("\"takeHomeRate\": 0.62,", "\"takeHomeRate\": 0.62, \"takeHomeRate\": 0.6,", "employment.takeHomeRate")>]
[<InlineData("\"1997\": 18000,", "\"1997\": 18000, \"1997\": 19000,", "socialSecurity.primary.earningsRecord.1997")>]
let ``REQ-MC-3.1 a configuration giving an item twice fails the Run before any Life is simulated with an error naming that item`` (given: string, twice: string, item: string) =
    // The exemplar's text with one item written twice, at the top level, nested, and as a year of the earnings record.
    if not (exemplarJson.Contains given) then failwith $"{given} is not in the exemplar"
    let problems = exemplarJson.Replace(given, twice) |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdItemRepeated item ], problems)

[<Theory>]
[<InlineData("horizonAge", "95.5")>]
[<InlineData("test.lives", "1000.5")>]
[<InlineData("employment.bonus.paidMonth", "3.5")>]
let ``REQ-MC-3.1 for each of three whole-number items, a configuration giving it a fractional number fails the Run before any Life is simulated with an error naming that item`` (item: string, value: string) =
    let problems = edited [ put item value ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdItemInvalid(item, value, "a whole number") ], problems)

// =============================================================================
// REQ-MC-3.2 — the primary Person and the spouse
// =============================================================================

[<Fact>]
let ``REQ-MC-3.2 the primary Person and the spouse are the Start State Persons whose names the configuration gives`` () =
    // The Start State lists the Persons in reverse, so neither is found by position.
    let reversed = StartState.create asOf (List.rev persons) investmentAccounts cashAccounts liabilities properties |> mustStartState
    result {
        let! h = exemplarJson |> readOn reversed
        Assert.Equal<Person list>(
            [ { name = "Avery Example"; birthdate = LocalDate(1975, 6, 14) }
              { name = "Jordan Example"; birthdate = LocalDate(1978, 9, 3) } ],
            [ primary h; spouse h ])
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.2 a primary Person name that matches no Person in the Start State fails the Run before any Life is simulated with an error naming that name`` () =
    let problems = edited [ put "persons.primary" "\"Casey Nobody\"" ] |> read |> problemsOf
    // The accounts owned by the exemplar's primary Person fail too; the Person's own error must be among them.
    Assert.Contains(HouseholdPersonNotInStartState("primary", "Casey Nobody"), problems)

[<Fact>]
let ``REQ-MC-3.2 a spouse name that matches no Person in the Start State fails the Run before any Life is simulated with an error naming that name`` () =
    let problems = edited [ put "persons.spouse" "\"Morgan Nobody\"" ] |> read |> problemsOf
    Assert.Contains(HouseholdPersonNotInStartState("spouse", "Morgan Nobody"), problems)

[<Fact>]
let ``REQ-MC-3.2 the primary Person's and the spouse's birthdates in the Run are their Start State birthdates`` () =
    // Invented birthdates unlike the exemplar's, given only in the Start State.
    let moved =
        persons
        |> List.map (fun p ->
            match p.name with
            | "Avery Example" -> { p with birthdate = LocalDate(1973, 2, 1) }
            | "Jordan Example" -> { p with birthdate = LocalDate(1980, 11, 30) }
            | _ -> p)
    let startState = StartState.create asOf moved investmentAccounts cashAccounts liabilities properties |> mustStartState
    result {
        let! h = exemplarJson |> readOn startState
        // Born 1973-02-01, horizon 95: the Horizon birthday is 2068-02-01, so the last month beginning before it is 2068-01.
        Assert.Equal(
            (LocalDate(1973, 2, 1), LocalDate(1980, 11, 30), m 2068 1),
            ((primary h).birthdate, (spouse h).birthdate, lastMonth h))
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-3.2 a configuration giving a birthdate for the primary Person fails the Run before any Life is simulated as an unrecognised item naming the birthdate`` () =
    let problems = edited [ put "persons.primaryBirthdate" "\"1975-06-14\"" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdItemUnrecognised "persons.primaryBirthdate" ], problems)

// =============================================================================
// REQ-MC-3.21 — carried from working life
// =============================================================================

[<Fact>]
let ``REQ-MC-3.21 with none of the three given, the rental's suspended losses, the capital loss carryforward and the HSA's unreimbursed qualified expenses at the Retirement Date are each zero`` () =
    let zeros = { suspendedRentalLosses = 0.0<usd>; capitalLossCarryforward = 0.0<usd>; hsaUnreimbursedExpenses = 0.0<usd> }
    result {
        let! absent = edited [ remove "carriedFromWorkingLife" ] |> read
        let! empty = edited [ put "carriedFromWorkingLife" "{}" ] |> read
        Assert.Equal((zeros, zeros), ((cfg absent).carriedFromWorkingLife, (cfg empty).carriedFromWorkingLife))
        return ()
    }
    |> railroadWrapper

[<Theory>]
[<InlineData("suspendedRentalLosses")>]
[<InlineData("capitalLossCarryforward")>]
[<InlineData("hsaUnreimbursedExpenses")>]
let ``REQ-MC-3.21 for each of the rental's suspended losses, the capital loss carryforward and the HSA's unreimbursed qualified expenses, the amount the configuration gives is that item's amount at the Retirement Date and the other two stay zero`` (item: string) =
    let given = 6543.21<usd>
    let only name = if name = item then given else 0.0<usd>
    let expected =
        { suspendedRentalLosses = only "suspendedRentalLosses"
          capitalLossCarryforward = only "capitalLossCarryforward"
          hsaUnreimbursedExpenses = only "hsaUnreimbursedExpenses" }
    result {
        let! h = edited [ put "carriedFromWorkingLife" $"{{ \"{item}\": 6543.21 }}" ] |> read
        Assert.Equal(expected, (cfg h).carriedFromWorkingLife)
        return ()
    }
    |> railroadWrapper

// =============================================================================
// REQ-MC-3.22 — policy and test parameters
// =============================================================================

// Each item without a default: its path, the exemplar's value, a changed value as JSON, and that value as the Run holds it.
let private undefaulted: (string * (Configuration -> obj) * obj * string * obj) list =
    [ "test.maxFailureRate", (fun c -> box c.test.maxFailureRate), box 0.1, "0.05", box 0.05
      "test.minStressFreeShare", (fun c -> box c.test.minStressFreeShare), box 0.75, "0.8", box 0.8
      "test.correlations", (fun c -> box c.test.correlations), box [ -0.3; 0.3 ], "[ -0.25, 0.4 ]", box [ -0.25; 0.4 ]
      "test.decidingAssumptionSet", (fun c -> box c.test.decidingAssumptionSet), box "Vanguard", "\"BlackRock\"", box "BlackRock"
      "policy.name", (fun c -> box c.policy.name), box "baseline", "\"baseline-b\"", box "baseline-b"
      "policy.rothConversions", (fun c -> box c.policy.rothConversions), box Map.empty<int, float<usd>>, "{ \"2030\": 50000 }", box (Map.ofList [ 2030, 50000.0<usd> ])
      "policy.rollRothEmployerPlanAtRetirement", (fun c -> box c.policy.rollRothEmployerPlanAtRetirement), box true, "false", box false
      "test.searchEnd", (fun c -> box c.test.searchEnd), box (m 2037 6), "\"2036-01\"", box (m 2036 1)
      "test.gridCeiling", (fun c -> box c.test.gridCeiling), box 5000000.0<usdToday>, "4000000", box 4000000.0<usdToday>
      "test.replays.startMonths", (fun c -> box c.test.replays.startMonths), box [ m 1966 1; m 1973 1; m 2000 1 ], "[ \"1929-09\" ]", box [ m 1929 9 ]
      "test.replays.minimumWindowYears", (fun c -> box c.test.replays.minimumWindowYears), box 30, "25", box 25
      "test.realDiscountRate", (fun c -> box c.test.realDiscountRate), box 0.02, "0.03", box 0.03
      "test.withdrawalTaxRate", (fun c -> box c.test.withdrawalTaxRate), box 0.15, "0.2", box 0.2
      "employment.takeHomeRate", (fun c -> box c.employment.takeHomeRate), box 0.62, "0.6", box 0.6
      "test.parameterUncertaintySd.stocks", (fun c -> box c.test.parameterUncertaintySd.stocks), box 0.015, "0.02", box 0.02
      "test.parameterUncertaintySd.bonds", (fun c -> box c.test.parameterUncertaintySd.bonds), box 0.005, "0.01", box 0.01
      "test.drawdownDepth", (fun c -> box c.test.drawdownDepth), box 0.2, "0.25", box 0.25
      "test.fundedRatioMinimum", (fun c -> box c.test.fundedRatioMinimum), box 1.0, "1.1", box 1.1
      "policy.cashBucketYears", (fun c -> box c.policy.cashBucketYears), box 1.0, "2", box 2.0
      "policy.bondBucketYears", (fun c -> box c.policy.bondBucketYears), box 4.0, "5", box 5.0
      "policy.acaCapMargin", (fun c -> box c.policy.acaCapMargin), box 1000.0<usd>, "1500", box 1500.0<usd>
      "healthcare.hsaCoverage", (fun c -> box c.healthcare.hsaCoverage), box Family, "\"SelfOnly\"", box SelfOnly
      "employment.serviceStart", (fun c -> box c.employment.serviceStart), box (LocalDate(2012, 8, 1)), "\"2014-02-17\"", box (LocalDate(2014, 2, 17))
      "healthcare.benchmarkPremiumAge21Today", (fun c -> box c.healthcare.benchmarkPremiumAge21Today), box 420.0<usdToday>, "455.5", box 455.5<usdToday> ]

[<Fact>]
let ``REQ-MC-3.22 for each item without a default (the FI test's thresholds, the two stock-bond correlations, the deciding Assumption Set, the policy's parameters, the search range, the grid's ceiling, the replay start months and minimum window, the Funded Ratio's real discount rate and tax rate on withdrawal, the take-home rate, the parameter-uncertainty standard deviations, the drawdown depth, the Funded Ratio minimum K, the cash and bond buckets' years, the ACA cap's margin, the HSA coverage tier, the primary Person's service start date and the age-21 benchmark marketplace premium), the value the Run uses is the configured value, and changing it in the configuration changes the value used`` () =
    result {
        let! exemplar = read exemplarJson
        let! changed =
            undefaulted
            |> List.map (fun (path, pick, _, raw, _) -> edited [ put path raw ] |> read |> Result.map (fun h -> path, pick (cfg h)))
            |> convertListOfResultsToResultsList
        // The search range's start has a default (REQ-MC-12.1); a given start is used.
        let! givenStart = edited [ put "test.searchStart" "\"2031-01\"" ] |> read
        Assert.Equal<(string * obj) list>(
            undefaulted |> List.map (fun (path, _, value, _, _) -> path, value),
            undefaulted |> List.map (fun (path, pick, _, _, _) -> path, pick (cfg exemplar)))
        Assert.Equal<(string * obj) list>(undefaulted |> List.map (fun (path, _, _, _, value) -> path, value), changed)
        Assert.Equal((m 2031 1, m 2031 1), ((cfg givenStart).test.searchStart.Value, searchStart givenStart))
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-3.22 for each item without a default (the FI test's thresholds, the two stock-bond correlations, the deciding Assumption Set, the policy's parameters, the search range, the grid's ceiling, the replay start months and minimum window, the Funded Ratio's real discount rate and tax rate on withdrawal, the take-home rate, the parameter-uncertainty standard deviations, the drawdown depth, the Funded Ratio minimum K, the cash and bond buckets' years, the ACA cap's margin, the HSA coverage tier, the primary Person's service start date and the age-21 benchmark marketplace premium), a configuration omitting it fails the Run before any Life is simulated with an error naming that item`` () =
    let paths = undefaulted |> List.map (fun (path, _, _, _, _) -> path)
    Assert.Equal<(string * MonteCarloError list) list>(
        paths |> List.map (fun path -> path, [ HouseholdItemMissing path ]),
        paths |> List.map (fun path -> path, edited [ remove path ] |> read |> problemsOf))

[<Fact>]
let ``REQ-MC-3.22 the configured number of Lives is the number of Lives in each Future set`` () =
    // test.lives set to 1,200 and read into the FI test's inputs, narrowed to one candidate, one Assumption Set and a
    // four-point grid so stand-in Lives (slice 11) run quickly. Each Future set's Projection Lives are n = 1 to 1,200.
    result {
        let! h = edited [ put "test.lives" "1200" ] |> read
        let! fromConfig = FiTest.inputsFrom h "current" [] Stubs.ruleOf55Age (Stubs.inventedHistory 1200) |> Result.mapError toAppError
        let inputs =
            { Stubs.oneCandidate with
                household = h
                lives = fromConfig.lives }
        let stub = Stubs.StubRunner(Stubs.defaultProjection inputs.candidates, Stubs.passesFrom 0.0)
        let! _ = FiTest.run inputs stub 2 FiTest.LongestFirst |> Result.mapError toAppError
        let numbers =
            stub.Projections
            |> List.groupBy (fun r -> r.scope, r.futureSet)
            |> List.map (fun (_, rs) -> rs |> List.map (fun r -> r.n) |> List.sort)
            |> List.distinct
        Assert.Equal<int list list>([ [ 1..1200 ] ], numbers)
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.22 with no medical trend given, the medical trend over consumer prices is the rules data's Part B trend`` () =
    result {
        let! h = edited [ remove "economy.medicalTrendOverCpi" ] |> read
        let! settings = settingsOf (cfg h)
        // MonteCarloRules.md §10.1: Part B's trend, 4.5 points over CPI.
        Assert.Equal(0.045, settings.medicalTrend, 12)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.22 a given medical trend is the value used, replacing the rules data's Part B trend`` () =
    result {
        let! h = edited [ put "economy.medicalTrendOverCpi" "0.031" ] |> read
        let! settings = settingsOf (cfg h)
        Assert.Equal(0.031, settings.medicalTrend, 12)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.22 with no chained-CPI gap given, the gap is 0.2 percentage points a year`` () =
    result {
        let! h = edited [ remove "economy.chainedCpiGap" ] |> read
        let! settings = settingsOf (cfg h)
        Assert.Equal(0.002, settings.chainedGap, 12)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.22 a given chained-CPI gap is the value used, replacing the 0.2 percentage-point default`` () =
    result {
        let! h = edited [ put "economy.chainedCpiGap" "0.0035" ] |> read
        let! settings = settingsOf (cfg h)
        Assert.Equal(0.0035, settings.chainedGap, 12)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.22 REQ-MC-9.5 with no bracket for the bracket fill given, the bracket fill reaches the 12% bracket`` () =
    result {
        let! h = edited [ remove "policy.bracketFillTopRate" ] |> read
        Assert.Equal(0.12, (cfg h).policy.bracketFillTopRate, 12)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.22 REQ-MC-9.5 a given bracket for the bracket fill is the value used, replacing the 12% default`` () =
    result {
        let! h = edited [ put "policy.bracketFillTopRate" "0.22" ] |> read
        Assert.Equal(0.22, (cfg h).policy.bracketFillTopRate, 12)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-3.22 a configuration giving no inflation rate at the as-of date fails the Run before any Life is simulated with an error naming that item`` () =
    let problems = edited [ remove "economy.inflationAtAsOf" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdItemMissing "economy.inflationAtAsOf" ], problems)

[<Fact>]
let ``REQ-MC-3.22 the given inflation rate at the as-of date is the value used, and changing it in the configuration changes the value used`` () =
    result {
        let! exemplar = read exemplarJson
        let! changed = edited [ put "economy.inflationAtAsOf" "0.041" ] |> read
        Assert.Equal((0.027, 0.041), ((cfg exemplar).economy.inflationAtAsOf, (cfg changed).economy.inflationAtAsOf))
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.22 with no fat-tail degrees of freedom given, the degrees of freedom are 5`` () =
    result {
        let! h = edited [ remove "test.degreesOfFreedom" ] |> read
        Assert.Equal(5.0, (cfg h).test.degreesOfFreedom)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.22 a fat-tail degrees of freedom of exactly 2 fails the Run before any Life is simulated with an error naming the degrees of freedom`` () =
    let problems = edited [ put "test.degreesOfFreedom" "2" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdDegreesOfFreedomNotAboveTwo 2.0 ], problems)

[<Fact>]
let ``REQ-MC-3.22 a fat-tail degrees of freedom below 2 fails the Run before any Life is simulated with an error naming the degrees of freedom`` () =
    let problems = edited [ put "test.degreesOfFreedom" "1.5" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdDegreesOfFreedomNotAboveTwo 1.5 ], problems)

[<Fact>]
let ``REQ-MC-3.22 a fat-tail degrees of freedom just above 2 (such as 2.5) is accepted and is the value used`` () =
    result {
        let! h = edited [ put "test.degreesOfFreedom" "2.5" ] |> read
        Assert.Equal(2.5, (cfg h).test.degreesOfFreedom)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.22 with no real-wage differential given, the real-wage differential is the rules data's`` () =
    result {
        let! h = edited [ remove "economy.realWageDifferential" ] |> read
        let! settings = settingsOf (cfg h)
        // MonteCarloRules.md: the real-wage differential, 1.14% a year.
        Assert.Equal(0.0114, settings.realWageDifferential, 12)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.22 a given real-wage differential is the value used, replacing the rules data's`` () =
    result {
        let! h = edited [ put "economy.realWageDifferential" "0.009" ] |> read
        let! settings = settingsOf (cfg h)
        Assert.Equal(0.009, settings.realWageDifferential, 12)
        return ()
    }
    |> railroadWrapper

// =============================================================================
// REQ-MC-3.22, 9.2, 12.1 — the annual plan's method and the candidate months (follow-up build)
// =============================================================================

// The annual plan's method: `estimate` (the default) or `projection` (REQ-MC-9.2 *Method*), read from
// policy.annualPlanMethod. The exemplar names `projection`.

[<Fact>]
let ``REQ-MC-3.22 REQ-MC-9.2 with no annual plan method given, the annual plan's method is estimate`` () =
    result {
        let! h = edited [ remove "policy.annualPlanMethod" ] |> read
        Assert.Equal(Estimate, (cfg h).policy.planMethod)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.22 REQ-MC-9.2 an annual plan method given as projection is the value used, replacing the estimate default`` () =
    result {
        let! h = edited [ put "policy.annualPlanMethod" "\"projection\"" ] |> read
        Assert.Equal(Projection, (cfg h).policy.planMethod)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.22 REQ-MC-9.2 an annual plan method given as estimate is accepted and is the value used`` () =
    result {
        let! h = edited [ put "policy.annualPlanMethod" "\"estimate\"" ] |> read
        Assert.Equal(Estimate, (cfg h).policy.planMethod)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-9.2 an annual plan method other than estimate or projection fails the Run before any Life is simulated with an error naming the annual plan method item`` () =
    let problems = edited [ put "policy.annualPlanMethod" "\"simulation\"" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdItemInvalid("policy.annualPlanMethod", "simulation", "estimate or projection") ], problems)

// The candidate months (REQ-MC-12.1), read from test.candidateMonths; the exemplar gives none. Its search range
// (2030-07 to 2037-06) holds every month of the year, so no list below fails for want of a month in the range.

[<Fact>]
let ``REQ-MC-3.22 REQ-MC-12.1 with no candidate months given, the candidate months are all twelve, January to December`` () =
    result {
        let! h = read exemplarJson
        Assert.Equal<int list>([ 1; 2; 3; 4; 5; 6; 7; 8; 9; 10; 11; 12 ], (cfg h).test.candidateMonths)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.22 REQ-MC-12.1 given candidate months are the values used, replacing the all-twelve default`` () =
    result {
        let! h = edited [ put "test.candidateMonths" "[ 2, 5, 8 ]" ] |> read
        Assert.Equal<int list>([ 2; 5; 8 ], (cfg h).test.candidateMonths)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-12.1 an empty list of candidate months fails the Run before any Life is simulated with an error naming the candidate months`` () =
    let problems = edited [ put "test.candidateMonths" "[]" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdValueOutOfRange("test.candidateMonths", "empty", "at least one month 1 to 12") ], problems)

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-12.1 a candidate month of 0 fails the Run before any Life is simulated with an error naming the candidate months and the month 0`` () =
    // Beside a valid month (5), so the list still names a month the search range holds.
    let problems = edited [ put "test.candidateMonths" "[ 5, 0 ]" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdValueOutOfRange("test.candidateMonths", "0", "a month 1 to 12") ], problems)

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-12.1 a candidate month of 13 fails the Run before any Life is simulated with an error naming the candidate months and the month 13`` () =
    let problems = edited [ put "test.candidateMonths" "[ 13, 5 ]" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdValueOutOfRange("test.candidateMonths", "13", "a month 1 to 12") ], problems)

[<Fact>]
let ``REQ-MC-12.1 candidate months 1 and 12, the ends of the range, are accepted and each is a value used`` () =
    result {
        let! h = edited [ put "test.candidateMonths" "[ 1, 12 ]" ] |> read
        Assert.Equal<int list>([ 1; 12 ], (cfg h).test.candidateMonths)
        return ()
    }
    |> railroadWrapper

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-12.1 a month given twice in the candidate months fails the Run before any Life is simulated with an error naming the candidate months and the repeated month`` () =
    let problems = edited [ put "test.candidateMonths" "[ 5, 8, 5 ]" ] |> read |> problemsOf
    Assert.Equal<MonteCarloError list>([ HouseholdValueOutOfRange("test.candidateMonths", "5", "each month named once") ], problems)

// ----- the grid's bands and the Available ceiling (REQ-MC-12.4, 3.22) -----

type private Check = Stubs.Check

/// The item each problem names.
let private itemsNamed (problems: MonteCarloError list) : string list =
    problems
    |> List.map (fun p ->
        match p with
        | HouseholdValueOutOfRange(item, _, _) -> item
        | HouseholdItemMissing item -> item
        | other -> $"%A{other}")

/// The items named by the problems a configuration with these grid bands (as JSON) is rejected with.
let private bandFaults (bands: string) : string list =
    edited [ put "test.gridBands" bands ] |> read |> problemsOf |> itemsNamed

let private band (step: float) (upTo: float option) : GridBand =
    { step = step * 1.0<usdToday>; upTo = upTo |> Option.map (fun u -> u * 1.0<usdToday>) }

/// The FI test's inputs from a configuration (the grid's bands and both ceilings as the Run uses them).
let private fiInputsOf (h: HouseholdConfig) =
    FiTest.inputsFrom h "current" [] Stubs.ruleOf55Age (Stubs.inventedHistory 1200) |> Result.defaultWith (fun e -> failwith $"{e}")

[<Fact>]
let ``REQ-MC-3.22 REQ-MC-12.4 with no grid bands given, the grid steps by $25,000 from zero to $1,000,000 and by $50,000 from $1,000,000 to the ceiling`` () =
    let check = Check()
    // The exemplar without test.gridBands; its ceiling is 5,000,000. Expected, by hand: 0, 25,000, …, 1,000,000 (41
    // amounts), then 1,050,000, …, 4,950,000 (79 amounts), then the ceiling 5,000,000.
    let h = edited [ remove "test.gridBands" ] |> read |> Result.defaultWith (fun e -> failwith (e.ToMessage()))
    let inputs = fiInputsOf h
    let expected =
        [ for k in 0..40 -> 25000.0 * float k ] @ [ for k in 1..79 -> 1000000.0 + 50000.0 * float k ] @ [ 5000000.0 ]
    check.Equal("the bands read", [ band 25000.0 (Some 1000000.0); band 50000.0 None ], (cfg h).test.gridBands)
    check.Equal("the grid's amounts", expected, Grid.amounts inputs.gridBands inputs.gridCeiling |> Array.map float |> Array.toList)

[<Fact>]
let ``REQ-MC-3.22 REQ-MC-12.4 given grid bands are the values used, replacing the default bands`` () =
    let check = Check()
    // Bands of 10,000 to 200,000, then 100,000; the ceiling 500,000: 0, 10,000, …, 200,000, 300,000, 400,000, 500,000.
    let h =
        edited [ put "test.gridBands" """[ { "step": 10000, "upTo": 200000 }, { "step": 100000, "upTo": null } ]"""; put "test.gridCeiling" "500000" ]
        |> read
        |> Result.defaultWith (fun e -> failwith (e.ToMessage()))
    let inputs = fiInputsOf h
    check.Equal("the bands read", [ band 10000.0 (Some 200000.0); band 100000.0 None ], (cfg h).test.gridBands)
    check.Equal("the bands the Run uses", [ band 10000.0 (Some 200000.0); band 100000.0 None ], inputs.gridBands)
    check.Equal(
        "the grid's amounts",
        [ for k in 0..20 -> 10000.0 * float k ] @ [ 300000.0; 400000.0; 500000.0 ],
        Grid.amounts inputs.gridBands inputs.gridCeiling |> Array.map float |> Array.toList)

[<Fact>]
let ``REQ-MC-3.22 REQ-MC-12.4 with no Available ceiling given, the Available search's ceiling is the configured ceiling`` () =
    let check = Check()
    // Omitted (and given as null, as the exemplar does) at the exemplar's ceiling of 5,000,000 and at a ceiling of
    // 4,000,000; given as 2,000,000, it is used.
    let inputsOf (edits: (System.Text.Json.Nodes.JsonNode -> unit) list) =
        edited edits |> read |> Result.defaultWith (fun e -> failwith (e.ToMessage())) |> fiInputsOf
    check.Near(5000000.0, float (inputsOf [ remove "test.availableCeiling" ]).availableCeiling)
    check.Near(5000000.0, float (inputsOf []).availableCeiling)
    check.Near(4000000.0, float (inputsOf [ remove "test.availableCeiling"; put "test.gridCeiling" "4000000" ]).availableCeiling)
    check.Near(2000000.0, float (inputsOf [ put "test.availableCeiling" "2000000" ]).availableCeiling)

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-12.4 an empty list of grid bands fails the Run before any Life is simulated with an error naming the grid's bands`` () =
    let check = Check()
    check.Equal("the items named", [ "test.gridBands" ], bandFaults "[]")

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-12.4 a grid band whose end is not above the end before it, or above zero for the first band, fails the Run before any Life is simulated with an error naming that band`` () =
    let check = Check()
    // The first band ending at zero; the second ending at the first's end; the second ending below it.
    check.Equal("first at zero", [ "test.gridBands[0].upTo" ], bandFaults """[ { "step": 25000, "upTo": 0 }, { "step": 50000, "upTo": null } ]""")
    check.Equal(
        "second at the first's end",
        [ "test.gridBands[1].upTo" ],
        bandFaults """[ { "step": 25000, "upTo": 1000000 }, { "step": 50000, "upTo": 1000000 }, { "step": 100000, "upTo": null } ]""")
    check.Equal(
        "second below the first's end",
        [ "test.gridBands[1].upTo" ],
        bandFaults """[ { "step": 25000, "upTo": 1000000 }, { "step": 50000, "upTo": 900000 }, { "step": 100000, "upTo": null } ]""")

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-12.4 a last grid band that gives an end fails the Run before any Life is simulated with an error naming the last band`` () =
    let check = Check()
    check.Equal(
        "the items named",
        [ "test.gridBands[1].upTo" ],
        bandFaults """[ { "step": 25000, "upTo": 1000000 }, { "step": 50000, "upTo": 2000000 } ]""")
    check.Equal("the items named, one band", [ "test.gridBands[0].upTo" ], bandFaults """[ { "step": 25000, "upTo": 1000000 } ]""")

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-12.4 a grid band before the last that gives no end fails the Run before any Life is simulated with an error naming that band`` () =
    let check = Check()
    check.Equal(
        "the items named",
        [ "test.gridBands[0].upTo" ],
        bandFaults """[ { "step": 25000, "upTo": null }, { "step": 50000, "upTo": null } ]""")
    check.Equal(
        "the items named, the second of three",
        [ "test.gridBands[1].upTo" ],
        bandFaults """[ { "step": 25000, "upTo": 1000000 }, { "step": 50000 }, { "step": 100000, "upTo": null } ]""")

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-12.4 a grid band whose step is zero or less fails the Run before any Life is simulated with an error naming that band's step`` () =
    let check = Check()
    check.Equal("step zero", [ "test.gridBands[0].step" ], bandFaults """[ { "step": 0, "upTo": 1000000 }, { "step": 50000, "upTo": null } ]""")
    check.Equal("step below zero", [ "test.gridBands[1].step" ], bandFaults """[ { "step": 25000, "upTo": 1000000 }, { "step": -50000, "upTo": null } ]""")

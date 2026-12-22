module Ui.InterfaceBridge.BoundaryConverters.MonteCarloHouseholdConverters

open System
open System.Collections.Generic
open System.Globalization
open System.Text.Json
open System.Text.Json.Nodes
open Microsoft.FSharp.Reflection
open NodaTime
open NodaTime.Text
open App.Utility.IAppError
open App.Utility.UtilityError
open App.Utility.Json
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.StartState
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Ui.InterfaceBridge.InterfaceContracts.MonteCarloHouseholdContracts

let private invalid (problems: MonteCarloError list) : IAppError = toAppError (HouseholdConfigurationInvalid problems)

// ---- strict reading: every item known, every required item present ----

let private isGeneric (definition: Type) (t: Type) = t.IsGenericType && t.GetGenericTypeDefinition() = definition

let private itemPath (path: string) (name: string) = if path = "" then name else $"{path}.{name}"

// Whether a scalar item's value is of its type, and how the expected value is described.
let private expectedKind (t: Type) : ((JsonElement -> bool) * string) option =
    let ofKind (kinds: JsonValueKind list) (element: JsonElement) = kinds |> List.contains element.ValueKind
    if t = typeof<string> then Some(ofKind [ JsonValueKind.String ], "text")
    elif t = typeof<float> then Some(ofKind [ JsonValueKind.Number ], "a number")
    elif t = typeof<int> then
        Some((fun e -> e.ValueKind = JsonValueKind.Number && fst (e.TryGetInt32())), "a whole number")
    elif t = typeof<bool> then Some(ofKind [ JsonValueKind.True; JsonValueKind.False ], "true or false")
    else None

// Each item given more than once in one object, named by its path.
let private repeatedItems (path: string) (element: JsonElement) : MonteCarloError list =
    element.EnumerateObject()
    |> Seq.map _.Name
    |> Seq.countBy id
    |> Seq.filter (fun (_, count) -> count > 1)
    |> Seq.map (fun (name, _) -> HouseholdItemRepeated(itemPath path name))
    |> List.ofSeq

let rec private walk (path: string) (t: Type) (element: JsonElement) : MonteCarloError list =
    let wrong (expected: string) = [ HouseholdItemInvalid(path, element.GetRawText(), expected) ]
    if FSharpType.IsRecord t then
        if element.ValueKind <> JsonValueKind.Object then
            wrong "an object"
        else
            let fields = FSharpType.GetRecordFields t
            let known = fields |> Array.map _.Name |> Set.ofArray
            let unknown =
                element.EnumerateObject()
                |> Seq.filter (fun p -> not (known.Contains p.Name))
                |> Seq.map (fun p -> HouseholdItemUnrecognised(itemPath path p.Name))
                |> List.ofSeq
            let perField =
                fields
                |> List.ofArray
                |> List.collect (fun field ->
                    let fieldPath = itemPath path field.Name
                    let isOptional = field.PropertyType |> isGeneric typedefof<option<_>>
                    match element.TryGetProperty field.Name with
                    | true, value when value.ValueKind <> JsonValueKind.Null ->
                        let inner = if isOptional then field.PropertyType.GetGenericArguments()[0] else field.PropertyType
                        walk fieldPath inner value
                    | _ when isOptional -> []
                    | _ -> [ HouseholdItemMissing fieldPath ])
            repeatedItems path element @ unknown @ perField
    elif t |> isGeneric typedefof<list<_>> then
        if element.ValueKind <> JsonValueKind.Array then
            wrong "a list"
        else
            let itemType = t.GetGenericArguments()[0]
            element.EnumerateArray() |> Seq.mapi (fun i e -> walk $"{path}[{i}]" itemType e) |> List.concat
    elif t |> isGeneric typedefof<Map<_, _>> then
        if element.ValueKind <> JsonValueKind.Object then
            wrong "an object"
        else
            let valueType = t.GetGenericArguments()[1]
            repeatedItems path element
            @ (element.EnumerateObject() |> Seq.map (fun p -> walk (itemPath path p.Name) valueType p.Value) |> List.concat)
    else
        match expectedKind t with
        | Some(fits, _) when fits element -> []
        | Some(_, expected) -> wrong expected
        | None -> []

let private strictProblems (json: string) : Result<MonteCarloError list, IAppError> =
    try
        use document = JsonDocument.Parse json
        Ok(walk "" typeof<HouseholdConfigInput> document.RootElement)
    with :? JsonException as e ->
        Error(JsonDeserializationFailed(typeof<HouseholdConfigInput>.ToString(), e.Message, e.StackTrace))

// The shared deserialiser reads an absent option field as missing, so each absent optional item is written as null.
let rec private withAbsentOptionsAsNull (t: Type) (node: JsonNode) : unit =
    match node with
    | null -> ()
    | :? JsonObject as o when FSharpType.IsRecord t ->
        for field in FSharpType.GetRecordFields t do
            let isOptional = field.PropertyType |> isGeneric typedefof<option<_>>
            if o.ContainsKey field.Name then
                let inner = if isOptional then field.PropertyType.GetGenericArguments()[0] else field.PropertyType
                withAbsentOptionsAsNull inner o[field.Name]
            elif isOptional then
                o[field.Name] <- null
    | :? JsonArray as a when t |> isGeneric typedefof<list<_>> ->
        let itemType = t.GetGenericArguments()[0]
        for item in a do
            withAbsentOptionsAsNull itemType item
    | :? JsonObject as o when t |> isGeneric typedefof<Map<_, _>> ->
        let valueType = t.GetGenericArguments()[1]
        for pair in o do
            withAbsentOptionsAsNull valueType pair.Value
    | _ -> ()

let private normalised (json: string) : string =
    let node = JsonNode.Parse json
    withAbsentOptionsAsNull typeof<HouseholdConfigInput> node
    node.ToJsonString()

// ---- values: each parse failure is recorded and named; a placeholder stands in until the end ----

type private Problems() =
    let found = List<MonteCarloError>()
    member _.All = List.ofSeq found
    member _.Add(problem: MonteCarloError) = found.Add problem

    member this.Parse(item: string, raw: string, parse: string -> 'T option, placeholder: 'T, expected: string) : 'T =
        match parse raw with
        | Some value -> value
        | None ->
            this.Add(HouseholdItemInvalid(item, raw, expected))
            placeholder

let private parseMonth (raw: string) : Month.Month option =
    if raw.Length = 7 && raw[4] = '-' then
        match Int32.TryParse(raw.Substring(0, 4), NumberStyles.None, CultureInfo.InvariantCulture),
              Int32.TryParse(raw.Substring 5, NumberStyles.None, CultureInfo.InvariantCulture) with
        | (true, y), (true, m) when m >= 1 && m <= 12 -> Some(Month.create y m)
        | _ -> None
    else
        None

let private parseDate (raw: string) : LocalDate option =
    let result = LocalDatePattern.Iso.Parse raw
    if result.Success then Some result.Value else None

// "MM-DD" of a day every year has.
let private parseMonthDay (raw: string) : (int * int) option =
    if raw.Length = 5 && raw[2] = '-' then
        match Int32.TryParse(raw.Substring(0, 2), NumberStyles.None, CultureInfo.InvariantCulture),
              Int32.TryParse(raw.Substring 3, NumberStyles.None, CultureInfo.InvariantCulture) with
        | (true, m), (true, d) when m >= 1 && m <= 12 && d >= 1 && d <= CalendarSystem.Iso.GetDaysInMonth(2001, m) -> Some(m, d)
        | _ -> None
    else
        None

let private parseYear (raw: string) : int option =
    match Int32.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture) with
    | true, y when raw.Length = 4 -> Some y
    | _ -> None

let private parseIndexation (raw: string) =
    match raw with
    | "ConsumerPrices" -> Some ConsumerPrices
    | "FixedNominal" -> Some FixedNominal
    | _ -> None

let private placeholderMonth = Month.create 1 1
let private placeholderDate = LocalDate(1, 1, 1)

let private ``convert [HouseholdAccountInput] to [AccountConfig]`` (problems: Problems) (i: int) (input: HouseholdAccountInput) : AccountConfig =
    let item = $"accounts[{i}]"
    { account = input.account
      kind = input.kind |> Option.map (fun k -> problems.Parse($"{item}.kind", k, AccountKind.fromString, Brokerage, "one of Brokerage, EmployerPlan, Ira, RothIra, RothEmployerPlan, Hsa"))
      targetMix =
        { stocks = input.targetMix.stocks
          bonds = input.targetMix.bonds
          cash = input.targetMix.cash }
      monthlyContribution =
        input.monthlyContribution
        |> Option.map (fun m ->
            { amountToday = m.amountToday * 1.0<usdToday>
              indexation = problems.Parse($"{item}.monthlyContribution.indexation", m.indexation, parseIndexation, ConsumerPrices, "ConsumerPrices or FixedNominal") })
      lumpContributions =
        input.lumpContributions
        |> Option.defaultValue []
        |> List.mapi (fun j l ->
            { month = problems.Parse($"{item}.lumpContributions[{j}].month", l.month, parseMonth, placeholderMonth, "a month YYYY-MM")
              amount = l.amount * 1.0<usd> })
      hsaContribution =
        input.hsaContribution
        |> Option.map (fun h ->
            problems.Parse($"{item}.hsaContribution.mode", h.mode, (fun m -> if m = "LimitLessEmployer" then Some() else None), (), "LimitLessEmployer")
            LimitLessEmployer(h.employerAnnualToday * 1.0<usdToday>)) }

let private ``convert [AssetClassMappingInput] to [AssetClassMapping]`` (problems: Problems) (input: AssetClassMappingInput) : AssetClassMapping =
    let byKey (item: string) (map: Map<string, string>) =
        map |> Map.map (fun key value -> problems.Parse($"{item}.{key}", value, AssetClass.fromString, Stocks, "Stocks, Bonds or Cash"))
    { byBenchmark = input.byBenchmark |> byKey "assetClassMapping.byBenchmark"
      byInvestmentType = input.byInvestmentType |> byKey "assetClassMapping.byInvestmentType" }

let private ``convert [EmploymentInput] to [Employment]`` (problems: Problems) (input: EmploymentInput) : Employment =
    let date (item: string) (raw: string) = problems.Parse(item, raw, parseDate, placeholderDate, "a date YYYY-MM-DD")
    let plan = input.employerPlan
    { baseSalary =
        { annual = input.baseSalary.annual * 1.0<usd>
          effective = date "employment.baseSalary.effective" input.baseSalary.effective
          annualRaise = input.baseSalary.annualRaise }
      serviceStart = date "employment.serviceStart" input.serviceStart
      takeHomeRate = input.takeHomeRate
      spendingAllowanceToday = input.spendingAllowanceToday * 1.0<usdToday>
      employerPlan =
        { account = plan.account
          rothAccount = plan.rothAccount
          permitsPartialWithdrawalsAfterSeparation = plan.permitsPartialWithdrawalsAfterSeparation
          pretaxDeferralPercent = plan.pretaxDeferralPercent
          rothDeferralPercent = plan.rothDeferralPercent
          bonusDeferralPercent = plan.bonusDeferralPercent |> Option.defaultValue defaultBonusDeferralPercent
          matchSchedule =
            plan.``match``
            |> List.map (fun m ->
                { deferralAtLeast = m.deferralAtLeast
                  employerPercent = m.employerPercent })
          annualEmployerContribution =
            plan.annualEmployerContribution
            |> Option.map (fun a ->
                { payCap = a.payCap * 1.0<usd>
                  paidMonth = a.paidMonth
                  bands =
                    a.bands
                    |> List.map (fun b ->
                        { agePlusServiceAtLeast = b.agePlusServiceAtLeast
                          percent = b.percent }) }) }
      bonus =
        input.bonus
        |> Option.map (fun b ->
            { percentOfPriorYearBase = b.percentOfPriorYearBase
              paidMonth = b.paidMonth })
      grants =
        input.grants
        |> Option.map (fun g ->
            { outstanding =
                g.outstanding
                |> List.mapi (fun i o ->
                    { grantDate = date $"employment.grants.outstanding[{i}].grantDate" o.grantDate
                      valueOnAsOf = o.valueOnAsOf * 1.0<usd>
                      vestingDate = date $"employment.grants.outstanding[{i}].vestingDate" o.vestingDate })
              annual =
                g.annual
                |> Option.map (fun a ->
                    let monthOfYear, dayOfMonth =
                        problems.Parse("employment.grants.annual.monthDay", a.monthDay, parseMonthDay, (1, 1), "a day MM-DD that every year has")
                    { valueNominal = a.valueNominal * 1.0<usd>
                      monthOfYear = monthOfYear
                      dayOfMonth = dayOfMonth
                      vestYears = a.vestYears |> Option.defaultValue defaultVestYears }) }) }

let private ``convert [FloorLineInput] to [FloorLine]`` (problems: Problems) (i: int) (input: FloorLineInput) : FloorLine =
    let item = $"floor[{i}]"
    { name = input.name
      monthlyToday = input.monthlyToday * 1.0<usdToday>
      indexation = problems.Parse($"{item}.indexation", input.indexation, parseIndexation, ConsumerPrices, "ConsumerPrices or FixedNominal")
      startsAt =
        problems.Parse(
            $"{item}.start",
            input.start,
            (fun raw -> if raw = "RetirementDate" then Some StartsAtRetirementDate else parseMonth raw |> Option.map StartsInMonth),
            StartsAtRetirementDate,
            "RetirementDate or a month YYYY-MM"
        )
      endsAt =
        problems.Parse(
            $"{item}.end",
            input.``end``,
            (fun raw ->
                match raw with
                | "None" -> Some NoEnd
                | "RetirementDate" -> Some EndsAtRetirementDate
                | _ -> parseMonth raw |> Option.map EndsInMonth),
            NoEnd,
            "None, RetirementDate or a month YYYY-MM"
        )
      rentalExpenseOf = input.rentalExpenseOf }

let private ``convert [SocialSecurityInput] to [SocialSecurity]`` (problems: Problems) (input: SocialSecurityInput) : SocialSecurity =
    let record (item: string) (raw: Map<string, float>) =
        raw
        |> Map.toList
        |> List.map (fun (year, amount) -> problems.Parse($"{item}.{year}", year, parseYear, 0, "a year YYYY"), amount * 1.0<usd>)
        |> Map.ofList
    let claiming (c: ClaimingAgeInput) : ClaimingAge = { years = c.years; months = c.months }
    let futureEarnings =
        match input.primary.futureEarnings with
        | None -> WageBase
        | Some f ->
            match f.level, f.annualToday with
            | "WageBase", None -> WageBase
            | "AmountToday", Some amount -> AmountToday(amount * 1.0<usdToday>)
            | _ ->
                problems.Add(HouseholdItemInvalid("socialSecurity.primary.futureEarnings", f.level, "WageBase, or AmountToday with annualToday"))
                WageBase
    { primary =
        { earningsRecord = input.primary.earningsRecord |> record "socialSecurity.primary.earningsRecord"
          claimingAge = claiming input.primary.claimingAge }
      primaryFutureEarnings = futureEarnings
      spouse =
        { earningsRecord = input.spouse.earningsRecord |> record "socialSecurity.spouse.earningsRecord"
          claimingAge = claiming input.spouse.claimingAge } }

let private confirmationCountOf (problems: Problems) (raw: float option) : int =
    match raw with
    | None -> HouseholdConfig.defaultConfirmationCount
    | Some count when count >= 0.0 && count <= float Int32.MaxValue && Math.Floor count = count -> int count
    | Some count ->
        problems.Add(HouseholdItemInvalid("test.confirmationCount", string count, "a whole number of zero or more"))
        HouseholdConfig.defaultConfirmationCount

let private ``convert [TestInput] to [TestParameters]`` (problems: Problems) (input: TestInput) : TestParameters =
    let month (item: string) (raw: string) = problems.Parse(item, raw, parseMonth, placeholderMonth, "a month YYYY-MM")
    { maxFailureRate = input.maxFailureRate
      minStressFreeShare = input.minStressFreeShare
      correlations = input.correlations
      decidingAssumptionSet = input.decidingAssumptionSet
      assumptionSets = input.assumptionSets
      searchStart = input.searchStart |> Option.map (month "test.searchStart")
      searchEnd = month "test.searchEnd" input.searchEnd
      candidateMonths = input.candidateMonths |> Option.defaultValue [ 1..12 ]
      gridBands =
        match input.gridBands with
        | None -> HouseholdConfig.defaultGridBands
        | Some bands ->
            bands
            |> List.map (fun b ->
                ({ step = b.step * 1.0<usdToday>
                   upTo = b.upTo |> Option.map (fun u -> u * 1.0<usdToday>) }: HouseholdConfig.GridBand))
      gridCeiling = input.gridCeiling * 1.0<usdToday>
      availableCeiling = input.availableCeiling |> Option.map (fun a -> a * 1.0<usdToday>)
      confirmationCount = input.confirmationCount |> confirmationCountOf problems
      lives = input.lives
      replays =
        { startMonths = input.replays.startMonths |> List.mapi (fun i m -> month $"test.replays.startMonths[{i}]" m)
          minimumWindowYears = input.replays.minimumWindowYears }
      realDiscountRate = input.realDiscountRate
      withdrawalTaxRate = input.withdrawalTaxRate
      drawdownDepth = input.drawdownDepth
      fundedRatioMinimum = input.fundedRatioMinimum
      fatTails = input.fatTails
      degreesOfFreedom = input.degreesOfFreedom |> Option.defaultValue defaultDegreesOfFreedom
      parameterUncertaintySd =
        { stocks = input.parameterUncertaintySd.stocks
          bonds = input.parameterUncertaintySd.bonds } }

let ``convert [HouseholdConfigInput] to [Configuration]`` (input: HouseholdConfigInput) : Result<Configuration, MonteCarloError list> =
    let problems = Problems()
    let month (item: string) (raw: string) = problems.Parse(item, raw, parseMonth, placeholderMonth, "a month YYYY-MM")
    if input.formatVersion <> 1 then
        problems.Add(HouseholdFormatVersionUnsupported input.formatVersion)
    let carried = input.carriedFromWorkingLife
    let carriedItem (pick: CarriedFromWorkingLifeInput -> float option) =
        carried |> Option.bind pick |> Option.defaultValue 0.0 |> (*) 1.0<usd>
    let configuration: Configuration =
        { primaryPerson = input.persons.primary
          spousePerson = input.persons.spouse
          horizonAge = input.horizonAge
          state = input.state
          accounts = input.accounts |> List.mapi (``convert [HouseholdAccountInput] to [AccountConfig]`` problems)
          assetClassMapping = input.assetClassMapping |> ``convert [AssetClassMappingInput] to [AssetClassMapping]`` problems
          ledger =
            { householdCash = input.ledger.householdCash
              excludedCash = input.ledger.excludedCash
              settledLiabilities = input.ledger.settledLiabilities
              excludedLiabilities = input.ledger.excludedLiabilities }
          employment = input.employment |> ``convert [EmploymentInput] to [Employment]`` problems
          spouseIncome =
            input.spouseIncome
            |> Option.map (fun s ->
                { monthlyToday = s.monthlyToday * 1.0<usdToday>
                  indexation = problems.Parse("spouseIncome.indexation", s.indexation, parseIndexation, ConsumerPrices, "ConsumerPrices or FixedNominal")
                  endMonth = month "spouseIncome.end" s.``end`` })
          floor = input.floor |> List.mapi (``convert [FloorLineInput] to [FloorLine]`` problems)
          lumpSums =
            input.lumpSums
            |> List.mapi (fun i l ->
                { name = l.name
                  amountToday = l.amountToday * 1.0<usdToday>
                  month = month $"lumpSums[{i}].month" l.month
                  funding =
                    problems.Parse(
                        $"lumpSums[{i}].funding",
                        l.funding,
                        (function
                        | "Earnings" -> Some Earnings
                        | "Portfolio" -> Some Portfolio
                        | _ -> None),
                        Portfolio,
                        "Earnings or Portfolio"
                    ) })
          loans =
            input.loans
            |> List.mapi (fun i l ->
                { name = l.name
                  balance = l.balance * 1.0<usd>
                  annualRate = l.annualRate
                  monthlyPayment = l.monthlyPayment * 1.0<usd>
                  nextPaymentMonth = month $"loans[{i}].nextPaymentMonth" l.nextPaymentMonth
                  financesRental = l.financesRental
                  ledgerLiability = l.ledgerLiability })
          loanBalanceTolerance = input.loanBalanceTolerance * 1.0<usdToday>
          rental =
            input.rental
            |> Option.map (fun r ->
                { property = r.property
                  rent =
                    r.rent
                    |> List.mapi (fun i s ->
                        { from = month $"rental.rent[{i}].from" s.from
                          monthly = s.monthly * 1.0<usd> })
                  depreciationAssets =
                    r.depreciationAssets
                    |> List.mapi (fun i d ->
                        { name = d.name
                          basis = d.basis * 1.0<usd>
                          placedInService = month $"rental.depreciationAssets[{i}].placedInService" d.placedInService }) })
          socialSecurity = input.socialSecurity |> ``convert [SocialSecurityInput] to [SocialSecurity]`` problems
          carriedFromWorkingLife =
            { suspendedRentalLosses = carriedItem _.suspendedRentalLosses
              capitalLossCarryforward = carriedItem _.capitalLossCarryforward
              hsaUnreimbursedExpenses = carriedItem _.hsaUnreimbursedExpenses }
          healthcare =
            { benchmarkPremiumAge21Today = input.healthcare.benchmarkPremiumAge21Today * 1.0<usdToday>
              hsaCoverage =
                problems.Parse(
                    "healthcare.hsaCoverage",
                    input.healthcare.hsaCoverage,
                    (function
                    | "SelfOnly" -> Some SelfOnly
                    | "Family" -> Some Family
                    | _ -> None),
                    Family,
                    "SelfOnly or Family"
                )
              outOfPocketPerPersonYearToday = input.healthcare.outOfPocketPerPersonYearToday * 1.0<usdToday>
              supplementalPerPersonMonthlyToday = input.healthcare.supplementalPerPersonMonthlyToday * 1.0<usdToday>
              acaTaxHouseholdByYear =
                input.healthcare.acaTaxHouseholdByYear
                |> Option.defaultValue Map.empty
                |> Map.toList
                |> List.map (fun (year, size) ->
                    problems.Parse($"healthcare.acaTaxHouseholdByYear.{year}", year, parseYear, 0, "a year YYYY"), size)
                |> Map.ofList }
          policy =
            { name = input.policy.name
              planMethod =
                match input.policy.annualPlanMethod with
                | None
                | Some "estimate" -> Estimate
                | Some "projection" -> Projection
                | Some other ->
                    problems.Add(HouseholdItemInvalid("policy.annualPlanMethod", other, "estimate or projection"))
                    Estimate
              cashBucketYears = input.policy.cashBucketYears
              bondBucketYears = input.policy.bondBucketYears
              acaCapMargin = input.policy.acaCapMargin * 1.0<usd>
              bracketFillTopRate = input.policy.bracketFillTopRate |> Option.defaultValue defaultBracketFillTopRate
              rothConversions =
                input.policy.rothConversions
                |> Map.toList
                |> List.map (fun (year, amount) ->
                    problems.Parse($"policy.rothConversions.{year}", year, parseYear, 0, "a year YYYY"), amount * 1.0<usd>)
                |> Map.ofList
              rollRothEmployerPlanAtRetirement = input.policy.rollRothEmployerPlanAtRetirement }
          test = input.test |> ``convert [TestInput] to [TestParameters]`` problems
          economy =
            { inflationAtAsOf = input.economy.inflationAtAsOf
              chainedCpiGap = input.economy.chainedCpiGap |> Option.defaultValue defaultChainedCpiGap
              medicalTrendOverCpi = input.economy.medicalTrendOverCpi
              realWageDifferential = input.economy.realWageDifferential } }
    match problems.All with
    | [] -> Ok configuration
    | found -> Error found

/// The configuration file read strictly: an unrecognised or missing item, or a value that cannot be read, fails it,
/// with every such item named.
let readHouseholdConfiguration (json: string) : Result<Configuration, IAppError> =
    match strictProblems json with
    | Error e -> Error e
    | Ok(_ :: _ as problems) -> Error(invalid problems)
    | Ok [] ->
        json
        |> normalised
        |> Json.fromJson<HouseholdConfigInput>
        |> Result.bind (``convert [HouseholdConfigInput] to [Configuration]`` >> Result.mapError invalid)

/// The configuration read strictly and checked against itself and the Start State.
let readHouseholdConfig (startState: StartState) (json: string) : Result<HouseholdConfig, IAppError> =
    json
    |> readHouseholdConfiguration
    |> Result.bind (HouseholdConfig.create startState >> Result.mapError invalid)

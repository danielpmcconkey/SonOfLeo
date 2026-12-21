module Tests.Isolated.MonteCarlo.PathAndPosition

open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.FiTest
open Business.FinancialServices.MonteCarlo.Requirement
open Tests.Isolated.MonteCarlo.FiTestStubs

// Meeting a Requirement (REQ-MC-12.5), the household's path (REQ-MC-12.8) and the position check (REQ-MC-12.9), on
// invented positions, invented Projection Life records and the exemplar household's Start State. Expected values are
// worked by hand in the comments.

let private usd (amount: float) : float<usdToday> = amount * 1.0<usdToday>

let private requirement (available: float) (total: float) : CandidateRequirement =
    { availableRequirement = Reachable(usd available)
      totalRequirement = Reachable(usd total) }

let private unreachable: CandidateRequirement =
    { availableRequirement = Unreachable
      totalRequirement = Unreachable }

let private position (available: float) (countable: float) : TodayPosition =
    { availableToday = usd available
      countableToday = usd countable }

// =============================================================================
// REQ-MC-12.5 — meeting a Requirement
// =============================================================================

[<Fact>]
let ``REQ-MC-12.5 a position whose available funds equal the Available Requirement and whose countable wealth equals the Total Requirement meets it`` () =
    Assert.True(meets (requirement 500000.0 1200000.0) (position 500000.0 1200000.0))

[<Fact>]
let ``REQ-MC-12.5 a position one cent short of the Available Requirement does not meet it, its countable wealth above the Total Requirement`` () =
    Assert.False(meets (requirement 500000.0 1200000.0) (position 499999.99 1300000.0))

[<Fact>]
let ``REQ-MC-12.5 a position one cent short of the Total Requirement does not meet it, its available funds above the Available Requirement`` () =
    Assert.False(meets (requirement 500000.0 1200000.0) (position 600000.0 1199999.99))

[<Fact>]
let ``REQ-MC-12.5 no position meets an unreachable candidate`` () =
    Assert.Equal<bool list>(
        [ false; false; false ],
        [ position 0.0 0.0; position 1e12 1e12; position 5e6 5e6 ] |> List.map (meets unreachable))

// =============================================================================
// REQ-MC-12.8 — the household's path
// =============================================================================

let private three = [| m 2030 7; m 2030 8; m 2030 9 |]

// A Projection Life's nominal funds at the three candidates, with its cumulative inflation (the same at each).
let private life (available: float list) (countable: float list) (inflation: float) : ProjectionRecord =
    { firstCandidate = three.[0]
      availableFunds = available |> List.map (fun a -> a * 1.0<usd>) |> List.toArray
      countableWealth = countable |> List.map (fun c -> c * 1.0<usd>) |> List.toArray
      cumulativeInflation = Array.create 3 inflation
      snapshot = SnapshotHandle 0 }

// Every candidate's Requirement: 100 available, 400 total.
let private everyRequirement = Array.create 3 (requirement 100.0 400.0)

let private crossings (records: ProjectionRecord list) =
    HouseholdPath.crossings three everyRequirement (records |> List.toArray) |> Array.toList

[<Fact>]
let ``REQ-MC-12.8 a Life crosses at the first candidate whose Requirement its available funds and countable wealth meet`` () =
    // Available 50, 150, 150 with 500 countable: first met at the second candidate (index 1).
    Assert.Equal<int option list>([ Some 1 ], crossings [ life [ 50.0; 150.0; 150.0 ] [ 500.0; 500.0; 500.0 ] 1.0 ])

[<Fact>]
let ``REQ-MC-12.8 a Life meeting the Requirement at one candidate and missing it at the next still crosses at the first`` () =
    // Available 150, 50, 150: met at the first candidate, missed at the second.
    let records = [| life [ 150.0; 50.0; 150.0 ] [ 500.0; 500.0; 500.0 ] 1.0 |]
    let path = HouseholdPath.compute three everyRequirement records
    Assert.Equal<int option list>([ Some 0 ], path.crossings |> Array.toList)
    Assert.Equal<float list>([ 1.0; 1.0; 1.0 ], path.sharesCrossed |> Array.toList)

[<Fact>]
let ``REQ-MC-12.8 a Life's funds are deflated by its own cumulative inflation, so of two Lives with the same nominal funds only the one with less inflation crosses`` () =
    // Both hold 200 available and 800 countable, nominal. Inflation 1: 200 and 800 today, meeting 100 and 400.
    // Inflation 3: 66.67 and 266.67 today, meeting neither.
    let nominal inflation = life [ 200.0; 200.0; 200.0 ] [ 800.0; 800.0; 800.0 ] inflation
    Assert.Equal<int option list>([ Some 0; None ], crossings [ nominal 1.0; nominal 3.0 ])

[<Fact>]
let ``REQ-MC-12.8 a Life meeting no candidate's Requirement does not cross`` () =
    // 500 available every month but 300 countable, short of 400.
    Assert.Equal<int option list>([ None ], crossings [ life [ 500.0; 500.0; 500.0 ] [ 300.0; 300.0; 300.0 ] 1.0 ])

[<Fact>]
let ``REQ-MC-12.8 the share crossed by a candidate counts every Life that crossed at or before it, over all N Lives`` () =
    // Four Lives crossing at the first, the second, never, and the third candidate: 1/4, 2/4, 3/4.
    let records =
        [| life [ 100.0; 100.0; 100.0 ] [ 400.0; 400.0; 400.0 ] 1.0
           life [ 0.0; 100.0; 100.0 ] [ 400.0; 400.0; 400.0 ] 1.0
           life [ 0.0; 0.0; 0.0 ] [ 400.0; 400.0; 400.0 ] 1.0
           life [ 0.0; 0.0; 100.0 ] [ 400.0; 400.0; 400.0 ] 1.0 |]
    let path = HouseholdPath.compute three everyRequirement records
    Assert.Equal<float list>([ 0.25; 0.5; 0.75 ], path.sharesCrossed |> Array.toList)

[<Fact>]
let ``REQ-MC-12.8 the path's crossing shares change when only the deciding set's test-set Lives under the first correlation value change, and not when any other set's Lives change`` () =
    // Two sets, A deciding. Lives pass from a tested amount of 200, so the curve at 2030-07 is 200 available and 200
    // total whatever the Projected Split. Every Projection Life holds 100 available of 400: none crosses. One Life set at
    // a time is changed so that Lives n ≤ 300 hold 250 available of 400, which meets the curve.
    let inputs = { oneCandidate with assumptionSets = [ "A"; "B" ] }
    let cs = inputs.candidates
    let sharesWhenChanged (changed: ProjectionRequest -> bool) =
        let projection (r: ProjectionRequest) =
            if changed r && r.n <= 300 then flatRecord cs 250.0 400.0 1.0 else flatRecord cs 100.0 400.0 1.0
        let result, _ = runWith inputs projection (passesFrom 200.0)
        result.householdPath.sharesCrossed |> Array.toList
    let first = inputs.firstCorrelation
    Assert.Equal<float list>([ 0.3 ], sharesWhenChanged (fun r -> r.scope.assumptionSet = "A" && r.futureSet = Test && r.scope.stockBondCorrelation = first))
    Assert.Equal<float list>([ 0.0 ], sharesWhenChanged (fun r -> r.scope.assumptionSet = "B" && r.futureSet = Test && r.scope.stockBondCorrelation = first))
    Assert.Equal<float list>([ 0.0 ], sharesWhenChanged (fun r -> r.scope.assumptionSet = "A" && r.futureSet = Test && r.scope.stockBondCorrelation <> first))
    Assert.Equal<float list>([ 0.0 ], sharesWhenChanged (fun r -> r.scope.assumptionSet = "A" && r.futureSet = Validation))

// =============================================================================
// REQ-MC-12.9 — the position check, on the exemplar household
// =============================================================================

// The exemplar's Start State (Tests.Helpers/MonteCarlo/MonteCarloExemplar.fs), by hand:
//   household cash: checking 18,000 + savings 42,000 − credit card 2,300 = 57,700
//   brokerages 270,000 + 100,000 (always available); 401k 500,000 (the primary Person's last plan, which permits
//   partial withdrawals: available from the year the primary turns 55, 2030); Roth 401k 50,000 (basis 38,000, rolled
//   into the Roth IRA at retirement); Rollover IRA 150,000; Roth IRA 90,000 (basis 45,000); spouse's IRA 80,000;
//   spouse's Roth IRA 30,000 (no basis given: zero); HSA 25,000 (not countable).
//   Countable wealth: 57,700 + 370,000 + 500,000 + 50,000 + 150,000 + 90,000 + 80,000 + 30,000 = 1,327,700.
//   Primary born 1975-06-14 is 59½ on 2034-12-14, so from 2035-01; spouse born 1978-09-03 is 59½ on 2038-03-03, so
//   from 2038-04 (a Person's age in a month is their age on its first day).
//   Available, 2030-07 to 2034-12: 57,700 + 370,000 + 500,000 + 38,000 + 45,000 = 1,010,700.
//   From 2035-01: the primary's Roth 401k (50,000), Rollover IRA (150,000) and Roth IRA (90,000) whole: 1,217,700.
//   From 2038-04: the spouse's IRA and Roth IRA too: 1,327,700.
let private checkAt (candidates: Month.Month list) (requirements: CandidateRequirement list) =
    PositionCheck.compute 55 household.Value (candidates |> List.toArray) (requirements |> List.toArray)

let private positions (check: PositionCheck.PositionCheck) =
    check.byCandidate |> List.map (fun c -> float c.position.availableToday, float c.position.countableToday)

[<Fact>]
let ``REQ-MC-12.9 the position check names the earliest candidate whose Requirement the Start State's available funds and countable wealth meet`` () =
    // 2030-07 asks one dollar more available than the Start State has; 2030-08 and 2030-09 ask exactly what it has.
    let check =
        checkAt [ m 2030 7; m 2030 8; m 2030 9 ] [ requirement 1010701.0 0.0; requirement 1010700.0 1327700.0; requirement 0.0 0.0 ]
    Assert.Equal(Some(m 2030 8), check.earliestMet)

[<Fact>]
let ``REQ-MC-12.9 when the Start State meets no candidate's Requirement the position check names no candidate`` () =
    // Total Requirements one dollar above countable wealth, and one candidate unreachable.
    let check = checkAt [ m 2030 7; m 2030 8 ] [ requirement 0.0 1327701.0; unreachable ]
    Assert.Equal(None, check.earliestMet)

[<Fact>]
let ``REQ-MC-12.9 the Start State's holdings are compared at every candidate unchanged, with no growth or saving`` () =
    let candidates = [ m 2030 7; m 2032 1; m 2034 12 ]
    let check = checkAt candidates (candidates |> List.map (fun _ -> unreachable))
    Assert.Equal<(float * float) list>(List.replicate 3 (1010700.0, 1327700.0), positions check)

[<Fact>]
let ``REQ-MC-12.9 an account whose owner reaches 59 and a half between two candidates counts as available funds at the later candidate only`` () =
    let check = checkAt [ m 2034 12; m 2035 1 ] [ unreachable; unreachable ]
    Assert.Equal<(float * float) list>([ 1010700.0, 1327700.0; 1217700.0, 1327700.0 ], positions check)

[<Fact>]
let ``REQ-MC-12.9 each account is judged available by its own owner's age at the candidate, the spouse's by the spouse's`` () =
    // At 2035-01 the primary Person's accounts are available and the spouse's are not; they become so at 2038-04.
    let check = checkAt [ m 2035 1; m 2038 3; m 2038 4 ] [ unreachable; unreachable; unreachable ]
    Assert.Equal<(float * float) list>([ 1217700.0, 1327700.0; 1217700.0, 1327700.0; 1327700.0, 1327700.0 ], positions check)


[<Fact>]
let ``REQ-MC-12.9 at a candidate before the year the primary Person turns 55 the primary's last employer plan counts as locked, and from the first candidate in that year as available`` () =
    // The primary Person turns 55 in 2030. At 2029-12 the 401k's 500,000 is locked: 1,010,700 − 500,000 = 510,700
    // available; at 2030-01 it is available: 1,010,700.
    let check = checkAt [ m 2029 12; m 2030 1 ] [ unreachable; unreachable ]
    Assert.Equal<(float * float) list>([ 510700.0, 1327700.0; 1010700.0, 1327700.0 ], positions check)

[<Fact>]
let ``REQ-MC-12.9 with the policy not rolling the Roth employer plan into the Roth IRA, the Roth employer plan counts as locked before its owner is 59 and a half when the rule of 55 does not apply to it, its contribution basis included`` () =
    // Without the rollover, and with the rule of 55 off (REQ-MC-9.11 reaches the designated Roth account, ruling Q11),
    // the Roth 401k's basis of 38,000 is not available at 2030-07,
    // nor is the pre-tax 401k's 500,000 with the rule off: 1,010,700 − 38,000 − 500,000 = 472,700.
    // From 2035-01 (the primary 59½) the Roth 401k is available whole, as with the rollover: 1,217,700.
    let notRolling =
        HouseholdConfiguration.edited
            [ HouseholdConfiguration.put "policy.rollRothEmployerPlanAtRetirement" "false"
              HouseholdConfiguration.put "employment.employerPlan.permitsPartialWithdrawalsAfterSeparation" "false" ]
        |> HouseholdConfiguration.readOn (HouseholdConfiguration.exemplarStartState ())
        |> Result.defaultWith (fun e -> failwith (e.ToMessage()))
    let check = PositionCheck.compute 55 notRolling [| m 2030 7; m 2035 1 |] [| unreachable; unreachable |]
    Assert.Equal<(float * float) list>([ 472700.0, 1327700.0; 1217700.0, 1327700.0 ], positions check)

// =============================================================================
// REQ-MC-12.8, 12.9 — configured candidates in date order (follow-up build)
// =============================================================================

// The exemplar searched from 2031-03 to 2032-10 with the candidate months given (FiTest.inputsFrom), run through
// FiTest.run with stand-in Lives that pass from 200 at every candidate (so every candidate's curve is 200 available
// and 200 total). Projection Lives are recorded at every month from the first candidate (Search.monthlyRecord), the
// figures at each month chosen by the test.
let private configured (months: string) =
    let json =
        HouseholdConfiguration.edited
            [ HouseholdConfiguration.put "test.searchStart" "\"2031-03\""
              HouseholdConfiguration.put "test.searchEnd" "\"2032-10\""
              HouseholdConfiguration.put "test.candidateMonths" months ]
    let h =
        json
        |> HouseholdConfiguration.readOn (HouseholdConfiguration.exemplarStartState ())
        |> Result.defaultWith (fun e -> failwith (e.ToMessage()))
    let fromConfig = FiTest.inputsFrom h "current" [] ruleOf55Age (inventedHistory 1200) |> Result.defaultWith (fun e -> failwith $"{e}")
    fromConfig.candidates

let private runOnCandidates (candidates: Month.Month list) (availableOf: int -> Month.Month -> float) (threshold: Month.Month -> float) =
    let record (r: ProjectionRequest) = Search.monthlyRecord candidates (availableOf r.n) (fun _ -> 400.0)
    runWith (inputs candidates) record (fun request -> passesFrom (threshold request.candidate) request) |> fst

[<Fact>]
let ``REQ-MC-12.8 REQ-MC-12.1 with candidate months configured, the path gives a crossing share for each configured candidate and for no other month`` () =
    // Candidate months 2, 5 and 8: 2031-05, 2031-08, 2032-02, 2032-05, 2032-08. Life n holds 250 available (meeting
    // 200) at the j-th candidate (j from 0) when n ≤ 200 (j + 1), and 100 otherwise; at every month between the
    // candidates every Life holds 250. Shares crossed by hand: 0.2, 0.4, 0.6, 0.8, 1.0.
    let check = Tests.Isolated.MonteCarlo.WorkingLife.Check()
    let candidates = configured "[ 2, 5, 8 ]"
    let availableOf (n: int) (month: Month.Month) =
        match candidates |> List.tryFindIndex ((=) month) with
        | Some j -> if n <= 200 * (j + 1) then 250.0 else 100.0
        | None -> 250.0
    let result = runOnCandidates candidates availableOf (fun _ -> 200.0)
    let shares = Array.zip result.candidateMonths result.householdPath.sharesCrossed |> Array.toList
    let expected = [ m 2031 5, 0.2; m 2031 8, 0.4; m 2032 2, 0.6; m 2032 5, 0.8; m 2032 8, 1.0 ]
    check.True($"a share for each configured candidate and no other month; got %A{shares}", (shares = expected))

[<Fact>]
let ``REQ-MC-12.8 REQ-MC-12.1 with candidate months configured out of date order, a Life crosses at the earliest configured candidate by date whose Requirement it meets`` () =
    // Candidate months given as 8, 2, 5 and searched 2031-03 to 2032-10. Every Life meets the Requirement at 2031-05
    // and 2032-08 and at no other candidate: by date the first it meets is 2031-05. (Taken in the configured order,
    // August's candidates before February's and May's, the first met would be 2032-08.)
    let check = Tests.Isolated.MonteCarlo.WorkingLife.Check()
    let candidates = configured "[ 8, 2, 5 ]"
    let availableOf (_: int) (month: Month.Month) = if month = m 2031 5 || month = m 2032 8 then 250.0 else 100.0
    let result = runOnCandidates candidates availableOf (fun _ -> 200.0)
    let crossedAt =
        result.householdPath.crossings
        |> Array.map (Option.map (fun k -> result.candidateMonths.[k]))
        |> Array.distinct
        |> Array.toList
    check.True($"every Life crosses at 2031-05; got %A{crossedAt}", (crossedAt = [ Some(m 2031 5) ]))

[<Fact>]
let ``REQ-MC-12.9 REQ-MC-12.1 with candidate months configured, the position check names the earliest configured candidate by date whose Requirement the Start State meets, never a month outside them`` () =
    // Candidate months given as 8, 2, 5. The Lives at 2031-05, 2031-08 and 2032-02 never pass (unreachable); those at
    // 2032-05 and 2032-08 pass from 100, which the Start State (1,010,700 available, 1,327,700 countable from 2030-07 to
    // 2034-12) meets. The check covers the five configured candidates in date order and names 2032-05 (in the
    // configured order, August's candidates first, it would name 2032-08).
    let check = Tests.Isolated.MonteCarlo.WorkingLife.Check()
    let candidates = configured "[ 8, 2, 5 ]"
    let unreachableAt = [ m 2031 5; m 2031 8; m 2032 2 ]
    let result = runOnCandidates candidates (fun _ _ -> 100.0) (fun c -> if List.contains c unreachableAt then infinity else 100.0)
    let covered = result.positionCheck.byCandidate |> List.map _.candidate
    check.True($"the check covers the configured candidates only; got %A{covered}", (covered = [ m 2031 5; m 2031 8; m 2032 2; m 2032 5; m 2032 8 ]))
    check.True($"it names 2032-05; got %A{result.positionCheck.earliestMet}", (result.positionCheck.earliestMet = Some(m 2032 5)))

[<Fact>]
let ``REQ-MC-12.5 no position meets a candidate whose Available Requirement alone is unreachable, however large its available funds and countable wealth`` () =
    let check = Check()
    // The Available Requirement unreachable, the Total Requirement 1,000: no position meets it, from nothing to a
    // trillion of each; with the Available Requirement reachable at 1,000 the same large position meets it.
    let availableAlone = { availableRequirement = Unreachable; totalRequirement = Reachable(usd 1000.0) }
    for p in [ position 0.0 0.0; position 1000.0 1000.0; position 5e6 5e6; position 1e12 1e12 ] do
        check.True($"%A{p} does not meet it", not (meets availableAlone p))
    check.True("with both reachable the large position meets it", meets (requirement 1000.0 1000.0) (position 1e12 1e12))

[<Fact>]
let ``REQ-MC-12.3 locked funds under half a cent are zero, so only the Available search runs`` () =
    // Countable wealth exceeds available funds by 5e-10, rounding left once nothing is locked: the Split's locked
    // funds are zero and the Total search is not run. A cent of difference is locked money and is kept.
    let dust = ProjectedSplit.compute three.[0] [| life [ 1000.0; 1000.0; 1000.0 ] [ 1000.0 + 5e-10; 1000.0; 1000.0 ] 1.0 |]
    Assert.Equal(0.0<usdToday>, dust.locked)
    Assert.Equal<SearchKind list>([ AvailableSearch ], ProjectedSplit.searches dust)
    let cent = ProjectedSplit.compute three.[0] [| life [ 1000.0; 1000.0; 1000.0 ] [ 1000.01; 1000.0; 1000.0 ] 1.0 |]
    Assert.True(cent.locked > 0.0<usdToday>, $"a cent is kept; got {cent.locked}")

module Tests.Isolated.MonteCarlo.Agreement

open System
open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.FiTest
open Business.FinancialServices.MonteCarlo.Requirement
open Tests.Isolated.MonteCarlo.FiTestStubs
open Tests.Isolated.MonteCarlo.MoneySearch
open Tests.Isolated.MonteCarlo.HouseholdConfiguration

module Units = Business.FinancialServices.MonteCarlo.UnitOrder
module WrongWay = Business.FinancialServices.MonteCarlo.Sanity
module ResultsComponent = Business.FinancialServices.MonteCarloResults.ResultsComponent

// The two correlation values' searches agreeing on each Requirement, and the agreement as a unit of the Run.
// Named from the spec alone (names/f7-names.md).
//
// Each stand-in Life passes or fails by its search, correlation value and tested amount. The grids are even steps from
// zero, so an amount is spoken of by its grid position: on steps of 10, position 13 is 130. "Low" is the correlation value
// whose own search finds the smaller amount, "high" the other; every scenario runs with the first value low and again with
// the second. What each of a candidate's units simulated is read apart (FiTestStubs.unitsWith), on one thread, where no
// Life is discarded. Every expected order is worked by hand from the spec's rule, in the comment above it. Every
// assertion goes through Check, so MC_PERTURB=n perturbs the n-th (names/f7-seen-to-fail.md).

type private Value =
    | Low
    | High

/// The value each correlation is, with the first or the second value low.
let private valueOf (lowIsFirst: bool) (correlation: float) : Value =
    if (correlation = oneCandidate.firstCorrelation) = lowIsFirst then Low else High

/// The first value's of a pair (low's, high's), then the second's.
let private byCorrelation (lowIsFirst: bool) (low: 'T, high: 'T) : 'T list = if lowIsFirst then [ low; high ] else [ high; low ]

type private Scenario =
    { size: int
      count: int
      // Whether each value passes at a grid position.
      lowPasses: int -> bool
      highPasses: int -> bool }

/// The positions, in order, each value's own search and then the agreement test, and the Requirement's position.
type private Expected =
    { ownLow: int list
      ownHigh: int list
      agreement: (Value * int) list
      requirement: int }

let private deciding: Units.RunSet = { groupIndex = 0; variantIndex = 0 }

/// The Lives one of the deciding set's units asked for at the candidate, in order.
let private askedIn (units: (UnitResult * LifeRequest list) list) (key: Units.UnitKey) : LifeRequest list =
    units |> List.find (fun (unit, _) -> unit.unitKey = key) |> snd

let private position (step: float) (request: LifeRequest) : int = int (Math.Round(testedAmount request / step))

let private step = 10.0

let private inputsOf (s: Scenario) : FiTestInputs = { onGrid step s.size s.count with lives = 1000 }

/// Both searches' outcomes by the scenario.
let private outcomeOf (s: Scenario) (lowIsFirst: bool) : LifeRequest -> RetirementOutcome =
    passesWhere (fun _ correlation amount ->
        (if valueOf lowIsFirst correlation = Low then s.lowPasses else s.highPasses) (int (Math.Round(amount / step))))

/// Runs the scenario with each value low in turn and checks, in both searches: what each value's own search tested; what
/// the agreement tested, in order, and stored; the Requirement, with the amounts holding results; and that no Life of
/// the two searches or their agreement ran twice.
let private checkScenario (check: Check) (s: Scenario) (e: Expected) : unit =
    let amounts (positions: int list) = positions |> List.map (fun i -> step * float i)
    for lowIsFirst in [ true; false ] do
        let inputs = inputsOf s
        let outcome = outcomeOf s lowIsFirst
        let units = unitsWith inputs (defaultProjection inputs.candidates) outcome
        let result, _ = runSmall inputs outcome
        let agreementKey = Units.AgreementUnit(deciding, 0)
        for kind in bothSearches do
            let label = $"{kind}, first value low {lowIsFirst}"
            let ofKind (key: Units.UnitKey) = askedIn units key |> List.filter (fun r -> r.scope.searchKind = kind)
            let own = [ for c in 0..1 -> ofKind (Units.CandidateUnit(deciding, c, 0)) ]
            let agreement = ofKind agreementKey
            check.Equal(
                $"the positions each value's own search tested, {label}",
                byCorrelation lowIsFirst (e.ownLow, e.ownHigh),
                own |> List.map (List.map (position step) >> List.distinct))
            check.Equal(
                $"the positions the agreement tested, {label}",
                e.agreement,
                agreement |> List.map (fun r -> valueOf lowIsFirst r.scope.stockBondCorrelation, position step r) |> List.distinct)
            let addedOf (value: Value) = e.agreement |> List.filter (fun (v, _) -> v = value) |> List.map snd |> List.sort |> amounts
            let stored =
                units
                |> List.pick (fun (unit, _) ->
                    match unit.output with
                    | AgreementDone o when unit.unitKey = agreementKey ->
                        o.addedScans
                        |> List.map (fun scans -> scans |> List.find (fun (k, _) -> k = kind) |> snd |> Array.map (fun p -> float p.amount) |> Array.toList)
                        |> Some
                    | _ -> None)
            check.Equal($"the amounts the agreement stored, {label}", byCorrelation lowIsFirst (addedOf Low, addedOf High), stored)
            let search = searchOf kind result
            let held (own: int list) (value: Value) = amounts own @ addedOf value |> List.sort
            check.Equal(
                $"the Requirement and the amounts with results, {label}",
                (reachable (step * float e.requirement), byCorrelation lowIsFirst (held e.ownLow Low, held e.ownHigh High)),
                (search.requirement, pointAmounts search))
            let lived = List.concat own @ agreement |> List.countBy (fun r -> r.scope.stockBondCorrelation, position step r, r.n)
            check.Equal($"Lives run more than once, {label}", [], lived |> List.filter (fun (_, times) -> times > 1))

// The scenario most tests start from: eighteen amounts (the ceiling is position 17), two confirmations. Low passes from 4:
// 17; the lower middle of 0 to 16, 8, passes; 3 fails; of 4 to 7, 5 passes; 4 passes; 5 (known) and 6 confirm 4. High
// passes from 10: 17; 8 fails; of 9 to 16, 12 passes; of 9 to 11, 10 passes; 9 fails; 11 and 12 (known) confirm 10. Low's
// own search never tested 10. `lowFails` are the positions from 10 up at which low fails all the same.
let private lowOwn = [ 17; 8; 3; 5; 4; 6 ]
let private highOwn = [ 17; 8; 12; 10; 9; 11 ]

let private apart (lowFails: int list) : Scenario =
    { size = 18
      count = 2
      lowPasses = fun i -> i >= 4 && not (List.contains i lowFails)
      highPasses = fun i -> i >= 10 }

// =============================================================================
// REQ-MC-12.4 - agreement, on a stubbed pass or fail by amount and correlation value

[<Fact>]
let ``REQ-MC-12.4 where the correlation value that found the smaller amount passes at the larger, which its own search did not test, the Requirement is the larger, that value tests exactly one amount more than its own search did, the larger, and the other value tests none more`` () =
    // Low passes at 10: that one amount, and nothing under high.
    checkScenario (Check()) (apart []) { ownLow = lowOwn; ownHigh = highOwn; agreement = [ Low, 10 ]; requirement = 10 }

[<Fact>]
let ``REQ-MC-12.4 where the correlation value that found the smaller amount fails at the larger, the next amount it tests is the lower middle, by grid position, of the grid amounts between that failure and the ceiling`` () =
    let check = Check()
    // Low fails at 10 alone. Between 10 and the ceiling, 17, lie 11 to 16: six amounts, whose lower middle is 13. It passes;
    // of 11 and 12 the lower, 11, passes. Its confirmations: 12, and 13 (known). High knows 11.
    checkScenario check (apart [ 10 ]) { ownLow = lowOwn; ownHigh = highOwn; agreement = [ Low, 10; Low, 13; Low, 11; Low, 12 ]; requirement = 11 }
    // By position, not by dollars: steps of 10 to 40, 100 to 440, then 1,000 to 3,440, twelve amounts, no confirmation.
    // Low passes from 10 (position 1) but at 40; high from 40 (position 4). Low fails at 40; between it and the ceiling,
    // position 11, lie positions 5 to 10, whose lower middle is 7: 340. (Halving the dollars would test 1,440.)
    let band (size: float) (upTo: float option) : HouseholdConfig.GridBand =
        { step = size * 1.0<usdToday>; upTo = upTo |> Option.map (fun u -> u * 1.0<usdToday>) }
    let inputs =
        { onGrid 10.0 9 0 with
            lives = 1000
            gridBands = [ band 10.0 (Some 40.0); band 100.0 (Some 440.0); band 1000.0 None ]
            gridCeiling = 3440.0<usdToday>
            availableCeiling = 3440.0<usdToday> }
    for lowIsFirst in [ true; false ] do
        let outcome =
            passesWhere (fun _ correlation amount ->
                if valueOf lowIsFirst correlation = Low then amount >= 10.0 && amount <> 40.0 else amount >= 40.0)
        let units = unitsWith inputs (defaultProjection inputs.candidates) outcome
        let asked = askedIn units (Units.AgreementUnit(deciding, 0))
        for kind in bothSearches do
            let firstTwo = asked |> List.filter (fun r -> r.scope.searchKind = kind) |> List.map testedAmount |> List.distinct |> List.truncate 2
            check.Equal($"the failure and the next amount, {kind}, first value low {lowIsFirst}", [ 40.0; 340.0 ], firstTwo)

[<Fact>]
let ``REQ-MC-12.4 where the correlation value that found the smaller amount fails at the larger, the Requirement is the least amount above that failure that its resumed search finds and both values have passed at`` () =
    let check = Check()
    // Low fails at 10, 11 and 12: 13 passes, 11 and 12 fail, so 13, which 14 and 15 confirm. High then passes at 13.
    let s = apart [ 10; 11; 12 ]
    checkScenario
        check
        s
        { ownLow = lowOwn
          ownHigh = highOwn
          agreement = [ Low, 10; Low, 13; Low, 11; Low, 12; Low, 14; Low, 15; High, 13 ]
          requirement = 13 }
    // Read from the Run's own points: both values passed at 130, and every amount low tested from 100 to 120 failed.
    let result, _ = runSmall (inputsOf s) (outcomeOf s true)
    for kind in bothSearches do
        let verdicts =
            (searchOf kind result).searchesByCorrelation
            |> List.map (fun c -> c.points |> Array.filter (fun p -> p.amount >= 100.0<usdToday> && p.amount <= 130.0<usdToday>) |> Array.map (fun p -> float p.amount, p.passed) |> Array.toList)
        check.Equal(
            $"the verdicts from 100 to 130, {kind}",
            [ [ 100.0, false; 110.0, false; 120.0, false; 130.0, true ]; [ 100.0, true; 110.0, true; 120.0, true; 130.0, true ] ],
            verdicts)

[<Fact>]
let ``REQ-MC-12.4 where a search resumed in agreement gives an amount above the other correlation value's that the other had not tested, the other value tests that new amount, and where it passes there the Requirement is that amount`` () =
    // Low fails at 10 to 13. Above 10: 13 fails; of 14 to 16, 15 passes; 14 passes. 15 (known) and 16 confirm 14. High never
    // tested 14, and passes there: the one amount it adds.
    checkScenario
        (Check())
        (apart [ 10; 11; 12; 13 ])
        { ownLow = lowOwn
          ownHigh = highOwn
          agreement = [ Low, 10; Low, 13; Low, 15; Low, 14; Low, 16; High, 14 ]
          requirement = 14 }

[<Fact>]
let ``REQ-MC-12.4 where each correlation value in turn fails at the amount the other's search gave, over at least three resumptions, each failure resumes that value's own search above it, and the Requirement is the first amount both have passed at`` () =
    // Twenty amounts (the ceiling is 19), one confirmation. Low passes at 0, 1, 4, 9, 15, 16 and 18; high at 10, 11, 14, 17
    // and 18; no amount below 18 passes under both.
    // Low's own search: 19, 9, 4, 1, 0; so 0, confirmed by 1 (known). High's: 19; 9 fails; 14, 11 and 10 pass; so 10,
    // confirmed by 11 (known).
    // 1. Low fails at 10. Above it: 14 fails, 16 and 15 pass; so 15, confirmed by 16 (known).
    // 2. High fails at 15. Above it: 17 passes, 16 fails; so 17, confirmed by 18.
    // 3. Low fails at 17. Above it: 18 passes; so 18, with nothing between it and the ceiling to confirm it on.
    // High already passed at 18.
    let passesAt (positions: int list) (i: int) = i = 19 || List.contains i positions
    checkScenario
        (Check())
        { size = 20
          count = 1
          lowPasses = passesAt [ 0; 1; 4; 9; 15; 16; 18 ]
          highPasses = passesAt [ 10; 11; 14; 17; 18 ] }
        { ownLow = [ 19; 9; 4; 1; 0 ]
          ownHigh = [ 19; 9; 14; 11; 10 ]
          agreement = [ Low, 10; Low, 14; Low, 16; Low, 15; High, 15; High, 17; High, 16; High, 18; Low, 17; Low, 18 ]
          requirement = 18 }

[<Fact>]
let ``REQ-MC-12.4 the least passing amount a search resumed in agreement finds is confirmed at the configured count of grid amounts directly above it, fewer where the ceiling comes first, before the other correlation value tests it, and a failing confirmation resumes the search above it first`` () =
    let check = Check()
    // Low fails at 10, 11 and 12. Above 10: 13 passes, 11 and 12 fail; so 13. Both confirmations, 14 and 15, are tested, and
    // pass, before high tests 13.
    checkScenario
        check
        (apart [ 10; 11; 12 ])
        { ownLow = lowOwn
          ownHigh = highOwn
          agreement = [ Low, 10; Low, 13; Low, 11; Low, 12; Low, 14; Low, 15; High, 13 ]
          requirement = 13 }
    // Low fails at 14 too. Of 13's confirmations, 14 fails and 15 passes. Above 14: 15 (known); so 15, whose confirmations
    // stop at 16, the ceiling being next. Only then does high test, and at 15, never 13.
    checkScenario
        check
        (apart [ 10; 11; 12; 14 ])
        { ownLow = lowOwn
          ownHigh = highOwn
          agreement = [ Low, 10; Low, 13; Low, 11; Low, 12; Low, 14; Low, 15; Low, 16; High, 15 ]
          requirement = 15 }

[<Fact>]
let ``REQ-MC-12.4 a search resumed in agreement that comes again to an amount it already tested, as a middle or as a confirmation, keeps that result, simulates no Life there again, and counts it among the confirmations`` () =
    // Low passes from 4 but at 7; high from 7. Low's own search as ever (it never tests 7). High's: 17; 8 passes; 3, 5 and 6
    // fail; 7 passes; confirmed by 8 (known) and 9.
    // Low fails at 7. Above it: 12 passes; of 8 to 11, 9 passes; then 8, the one amount left between, which
    // its own halving passed: known. Its confirmations: 9, tested in this resumed search, known; and 10. Nothing is tested in
    // 9's place.
    checkScenario
        (Check())
        { apart [ 7 ] with highPasses = fun i -> i >= 7 }
        { ownLow = lowOwn
          ownHigh = [ 17; 8; 3; 5; 6; 7; 9 ]
          agreement = [ Low, 7; Low, 12; Low, 9; Low, 10 ]
          requirement = 8 }

[<Fact>]
let ``REQ-MC-12.4 whichever grid amounts pass and fail under each correlation value, a reachable Requirement was tested and passed under both, every tested failure under either lies below it, and the grid amount directly below it, if any, was tested and failed under at least one`` () =
    let check = Check()
    // Five amounts, the ceiling passing under both values: every pattern of passing and failing below it under the first
    // value with every pattern under the second, with confirmation counts 0 to 2. The Total search takes the two patterns
    // the other way round. What a value would do at an amount is the pattern's; what it tested is the Run's.
    let top = 4
    let mutable raised = 0
    let problems =
        [ for first in 0 .. (1 <<< top) - 1 do
              for second in 0 .. (1 <<< top) - 1 do
                  for count in 0..2 do
                      let passes (kind: SearchKind) (correlation: float) (i: int) =
                          let own = (correlation = oneCandidate.firstCorrelation) = (kind = AvailableSearch)
                          i = top || ((if own then first else second) >>> i) &&& 1 = 1
                      let result, _ =
                          runSmall (onGrid step (top + 1) count) (passesWhere (fun kind correlation amount -> passes kind correlation (int amount / 10)))
                      for kind in bothSearches do
                          let s = searchOf kind result
                          match s.requirement with
                          | Unreachable -> first, second, count, kind, -1
                          | Reachable amount ->
                              let required = int amount / 10
                              // Under each value: the tested positions that pass, and those that fail.
                              let tested =
                                  s.searchesByCorrelation
                                  |> List.map (fun c ->
                                      c.points |> Array.map (fun p -> int p.amount / 10) |> Array.toList |> List.partition (passes kind c.searchCorrelation))
                              let passedUnderBoth = tested |> List.forall (fun (passed, _) -> List.contains required passed)
                              let failuresBelow = tested |> List.forall (fun (_, failed) -> failed |> List.forall (fun i -> i < required))
                              let directlyBelowFailed = required = 0 || tested |> List.exists (fun (_, failed) -> List.contains (required - 1) failed)
                              if tested |> List.map (fst >> List.min) |> List.distinct |> List.length = 2 then raised <- raised + 1
                              if not (passedUnderBoth && failuresBelow && directlyBelowFailed) then
                                  first, second, count, kind, required ]
    check.Equal("patterns with a wrong Requirement", [], problems)
    // The two values do disagree: among these 1,536 searches, many whose least tested passing amounts differ.
    check.True($"only {raised} searches disagreed", raised > 500)

[<Fact>]
let ``REQ-MC-12.4 where both correlation values' searches found the same amount, it is the Requirement and neither value tests any amount more`` () =
    let check = Check()
    let same (passes: int -> bool) = { size = 18; count = 2; lowPasses = passes; highPasses = passes }
    // Both from 4: as low's own search above.
    checkScenario check (same (fun i -> i >= 4)) { ownLow = lowOwn; ownHigh = lowOwn; agreement = []; requirement = 4 }
    // The same amount though the values differ at one neither came to: low would pass at 4. Both: 17; 8 passes, 3 and 5
    // fail; 6 passes, confirmed by 7 and 8 (known).
    checkScenario
        check
        { apart [ 5 ] with highPasses = fun i -> i >= 6 }
        { ownLow = [ 17; 8; 3; 5; 6; 7 ]
          ownHigh = [ 17; 8; 3; 5; 6; 7 ]
          agreement = []
          requirement = 6 }

[<Fact>]
let ``REQ-MC-12.4 where the correlation value that found the smaller amount already passed the larger in its own search's halving or confirmations, the Requirement is the larger and no Life is simulated again at it`` () =
    let check = Check()
    // High passes from 8, which low's own halving passed: 17, 8, 3, 5 (fails), 6, 7 (fails); 9 and 10 confirm 8.
    checkScenario
        check
        { apart [] with highPasses = fun i -> i >= 8 }
        { ownLow = lowOwn; ownHigh = [ 17; 8; 3; 5; 6; 7; 9; 10 ]; agreement = []; requirement = 8 }
    // High passes from 6, which confirmed low's 4: 17, 8, 3, 5 (fails), 6; 7 and 8 (known) confirm 6.
    checkScenario
        check
        { apart [] with highPasses = fun i -> i >= 6 }
        { ownLow = lowOwn; ownHigh = [ 17; 8; 3; 5; 6; 7 ]; agreement = []; requirement = 6 }

[<Fact>]
let ``REQ-MC-12.4 a Requirement whose search is unreachable under one correlation value, the first or the second, is unreachable, and neither value tests any amount more`` () =
    let check = Check()
    // The unreachable value fails at every amount, so its search tests the ceiling alone; the other finds 4.
    for unreachableValue in bothValues do
        let inputs = { onGrid step 18 2 with lives = 1000 }
        let outcome = passesWhere (fun _ correlation amount -> correlation <> unreachableValue && amount >= 40.0)
        let units = unitsWith inputs (defaultProjection inputs.candidates) outcome
        let result, _ = runSmall inputs outcome
        check.Equal($"Lives of the agreement, {unreachableValue} unreachable", [], askedIn units (Units.AgreementUnit(deciding, 0)))
        for kind in bothSearches do
            let s = searchOf kind result
            let expected = bothValues |> List.map (fun c -> if c = unreachableValue then [ 170.0 ] else [ 30.0; 40.0; 50.0; 60.0; 80.0; 170.0 ])
            check.Equal($"{kind}, {unreachableValue} unreachable", (Unreachable, None, expected), (s.requirement, s.measurement |> Option.map _.measuredAmount, pointAmounts s))

[<Fact>]
let ``REQ-MC-12.4 where a search resumed in agreement passes at no amount below the ceiling, the Requirement is the ceiling, reachable, and the ceiling is not simulated again under either correlation value`` () =
    let check = Check()
    // Low passes below 10 and at the ceiling alone. It fails at 10, and above it at 13, 15 and 16, until nothing lies
    // between its greatest failure and the ceiling, which has passed under both values.
    let s = apart [ 10 .. 16 ]
    checkScenario check s { ownLow = lowOwn; ownHigh = highOwn; agreement = [ Low, 10; Low, 13; Low, 15; Low, 16 ]; requirement = 17 }
    // The ceiling's validation Lives in the whole of the two searches and the agreement: one passing test under each value,
    // decided after 900 Lives.
    let inputs = inputsOf s
    let units = unitsWith inputs (defaultProjection inputs.candidates) (outcomeOf s true)
    let atCeiling =
        [ Units.CandidateUnit(deciding, 0, 0); Units.CandidateUnit(deciding, 1, 0); Units.AgreementUnit(deciding, 0) ]
        |> List.map (fun key -> askedIn units key |> List.filter (fun r -> r.scope.searchKind = AvailableSearch && position step r = 17) |> List.length)
    check.Equal("the Lives at the ceiling, by unit", [ 900; 900; 0 ], atCeiling)

[<Fact>]
let ``REQ-MC-12.4 where the Projected Split's locked funds are zero and agreement raises the one search's Requirement above the Available ceiling, the Available Requirement is unreachable at the Available ceiling and the Total Requirement is the raised amount`` () =
    let check = Check()
    // Seventeen amounts to 160, the Available ceiling 80, two confirmations. Low passes from 4 but at 8 and 9; high from 8.
    // Low's own search: 16; 7 passes, 3 fails, 5 and 4 pass, 6 confirms 4. High's: 16; 7 fails; 11, 9 and 8 pass; 10
    // confirms 8 (with 9, known). Each value's own amount, 40 and 80, is within the Available ceiling. Low fails at 80. Above
    // it: 12 passes, 10 passes, 9 fails; so 100, confirmed by 11 and 12 (known). High passed at 100.
    let inputs = { onGrid step 17 2 with lives = 1000; availableCeiling = 80.0<usdToday> }
    for lowIsFirst in [ true; false ] do
        let outcome =
            passesWhere (fun _ correlation amount ->
                if valueOf lowIsFirst correlation = Low then amount >= 40.0 && amount <> 80.0 && amount <> 90.0 else amount >= 80.0)
        let units = unitsWith inputs (noLockedFunds inputs) outcome
        let own = bothValues |> List.map (ownAmounts units AvailableSearch)
        check.Equal(
            $"each value's own amounts, first value low {lowIsFirst}",
            byCorrelation lowIsFirst ([ 30.0; 40.0; 50.0; 60.0; 70.0; 160.0 ], [ 70.0; 80.0; 90.0; 100.0; 110.0; 160.0 ]),
            own)
        let agreement = askedIn units (Units.AgreementUnit(deciding, 0)) |> List.map (fun r -> r.scope.searchKind, valueOf lowIsFirst r.scope.stockBondCorrelation, testedAmount r)
        check.Equal(
            $"the agreement's amounts, first value low {lowIsFirst}",
            [ 80.0; 120.0; 100.0; 90.0; 110.0 ] |> List.map (fun amount -> AvailableSearch, Low, amount),
            List.distinct agreement)
        let result, _ = runSplit (noLockedFunds inputs) inputs outcome
        let c = mainGroup "A" result |> baselineAt 0
        let expected = { availableRequirement = Unreachable; totalRequirement = reachable 100.0 }
        check.Equal($"the Requirements, first value low {lowIsFirst}", (expected, expected), (c.candidateRequirement, result.curve[0]))
        check.Equal(
            $"the amounts measured, first value low {lowIsFirst}",
            (None, Some 100.0),
            (c.availableSearch.measurement |> Option.map (fun x -> float x.measuredAmount), c.totalSearch.measurement |> Option.map (fun x -> float x.measuredAmount)))

[<Fact>]
let ``REQ-MC-12.4 where a candidate's Available and Total Requirements are searched apart, agreement that raises one leaves the other's Requirement and tested amounts identical to those it has where no agreement is needed`` () =
    let check = Check()
    // The other search is `apart []`, whose agreement tests 10 under low and keeps it. The one search is that too (nothing
    // to resume), or low fails there at 10, 11 and 12, which raises it to 13. The other's whole outcome is compared: its
    // Requirement, its points under each value with every Life, and its measurement.
    for lowIsFirst in [ true; false ] do
        for raisedKind in bothSearches do
            let other = bothSearches |> List.find ((<>) raisedKind)
            let runWithFailures (lowFails: int list) =
                let outcome (r: LifeRequest) = outcomeOf (apart (if r.scope.searchKind = raisedKind then lowFails else [])) lowIsFirst r
                runSmall (inputsOf (apart [])) outcome |> fst
            let calm, raised = runWithFailures [], runWithFailures [ 10; 11; 12 ]
            check.Equal(
                $"the {raisedKind} Requirement without and with the failures, first value low {lowIsFirst}",
                (reachable 100.0, reachable 130.0),
                ((searchOf raisedKind calm).requirement, (searchOf raisedKind raised).requirement))
            check.Equal(
                $"the {other} Requirement and amounts beside the raised search, first value low {lowIsFirst}",
                (reachable 100.0, byCorrelation lowIsFirst ([ 30.0; 40.0; 50.0; 60.0; 80.0; 100.0; 170.0 ], [ 80.0; 90.0; 100.0; 110.0; 120.0; 170.0 ])),
                ((searchOf other raised).requirement, pointAmounts (searchOf other raised)))
            check.True($"the {other} outcome differs beside the raised search, first value low {lowIsFirst}", searchOf other calm = searchOf other raised)

[<Fact>]
let ``REQ-MC-12.4 where exactly one of a candidate's Available and Total Requirements is unreachable under one correlation value, whichever it is, that one is unreachable and the other is still raised by agreement to an amount both values have passed at`` () =
    let check = Check()
    // The unreachable search fails at every amount under one value; under the other, and in the other search, the outcomes are
    // `apart [ 10 ]`'s, whose agreement raises 10 to 11.
    for unreachableKind in bothSearches do
        for unreachableValue in bothValues do
            for lowIsFirst in [ true; false ] do
                let outcome (r: LifeRequest) =
                    if not (isReplay r) && r.pair <> Unrescaled && r.scope.searchKind = unreachableKind && r.scope.stockBondCorrelation = unreachableValue then
                        bankrupt
                    else
                        outcomeOf (apart [ 10 ]) lowIsFirst r
                let result, _ = runSmall { inputsOf (apart []) with lives = 4 } outcome
                let other = bothSearches |> List.find ((<>) unreachableKind)
                let raised = searchOf other result
                let at110 = raised.searchesByCorrelation |> List.map (fun c -> c.points |> Array.tryFind (fun p -> p.amount = 110.0<usdToday>) |> Option.map _.passed)
                check.Equal(
                    $"{unreachableKind} unreachable under {unreachableValue}, first value low {lowIsFirst}",
                    (Unreachable, reachable 110.0, [ Some true; Some true ]),
                    ((searchOf unreachableKind result).requirement, raised.requirement, at110))

[<Fact>]
let ``REQ-MC-12.4 with a confirmation count of zero, the correlation value that found the smaller amount still tests the larger, and where it fails there its search resumes and the Requirement is the amount that search finds, with no amount above it tested as a confirmation`` () =
    let check = Check()
    // Low's own search with nothing confirmed: 17, 8, 3, 5, 4. High's: 17, 8, 12, 10, 9.
    let own, others = [ 17; 8; 3; 5; 4 ], [ 17; 8; 12; 10; 9 ]
    checkScenario check { apart [] with count = 0 } { ownLow = own; ownHigh = others; agreement = [ Low, 10 ]; requirement = 10 }
    // Low fails at 10, 11 and 14. Above 10: 13 passes, 11 fails, 12 passes; so 12. Neither 13 (known) nor
    // 14, which would fail and which a count of two would have tested, is asked for again or at all. High knows 12.
    checkScenario
        check
        { apart [ 10; 11; 14 ] with count = 0 }
        { ownLow = own; ownHigh = others; agreement = [ Low, 10; Low, 13; Low, 11; Low, 12 ]; requirement = 12 }

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-14.1 an amount at which one correlation value fails in agreement, having passed a lower one, is reported once as failing above a passing amount, under that value and that search, and not under the value that passed it`` () =
    let check = Check()
    // On steps of $50,000, low fails at $500,000 (position 10) in the Available search alone, having passed at $200,000;
    // the Requirement is then $550,000. The Total search agrees on $500,000.
    let scale = 50000.0
    for lowIsFirst in [ true; false ] do
        let outcome (r: LifeRequest) =
            let s = apart (if r.scope.searchKind = AvailableSearch then [ 10 ] else [])
            passesWhere (fun _ correlation amount -> (if valueOf lowIsFirst correlation = Low then s.lowPasses else s.highPasses) (int (Math.Round(amount / scale)))) r
        let result, _ = runSmall { onGrid scale 18 2 with lives = 1000 } outcome
        let failingIn (kind: SearchKind) = (searchOf kind result).searchesByCorrelation |> List.map (fun c -> c.result.failingAbovePassing |> List.map float)
        check.Equal(
            $"the failing amounts above a passing one, first value low {lowIsFirst}",
            (byCorrelation lowIsFirst ([ 500000.0 ], []), [ []; [] ]),
            (failingIn AvailableSearch, failingIn TotalSearch))
        // The same points as the report reads them, from the store's rows.
        let points =
            [ for kind in bothSearches do
                  for searched in (searchOf kind result).searchesByCorrelation do
                      let scope = Report.scopeIdOf ResultsComponent.ScopeKind.Main Report.rules Report.deciding searched.searchCorrelation
                      for p in searched.points do
                          { Report.outcomePointOf scope Report.c1 kind (float p.amount) p.livesSimulated (LifeBits.get p.bankruptLives.Value) (LifeBits.get p.stressFreeLives.Value) with
                              passed = p.passed } ]
        let lines =
            reportedWith points id
            |> Report.candidateBullets "Vanguard (deciding)" "Jul 2030"
            |> List.filter (fun b -> b.StartsWith "In the ")
        let correlation = if lowIsFirst then "−0.3" else "+0.3"
        check.Int(1, lines.Length)
        check.True(
            $"the report's line, first value low {lowIsFirst}: {lines.Head}",
            lines.Head.StartsWith "In the Available" && lines.Head.Contains $"correlation {correlation}" && dollarsIn lines.Head = [ "$500,000" ])

[<Fact>]
let ``REQ-MC-12.14 an amount only the agreement tested is paired with every other amount the same search tested under the same correlation value, and each such pair that moves the wrong way by more than two standard errors of the difference is named, and no pair across values or searches`` () =
    let check = Check()
    // The Available search is `apart []`, so the agreement tests 100 under low and nothing else; 1,000 Lives. Under low, 100
    // passes with its first 90 Lives bankrupt and 60 with its first 88; every other passing amount has none. An amount with b
    // bankrupt Lives, all early, is decided after 900 + b.
    //   100 with 40, 50 and 80 (0 bankrupt, 900 Lives): d = 90 / 900 = 0.1, twice its error 0.02: named.
    //   100 with 60: d = 2 / 988 = 0.0020, twice its error 0.0029: within noise, not named.
    //   100 with 30 (all bankrupt) and 170 (none): the right way.
    //   60 with 40 and 50: 0.098, named, a pair of low's own search.
    // Under high, no Life is bankrupt from 100 up; against low's 100 its amounts would be wrong-way pairs, as would the
    // Total search's, all of whose passing amounts have none.
    for lowIsFirst in [ true; false ] do
        let outcome (r: LifeRequest) =
            let early (count: int) = if r.n <= count then bankrupt else fine
            if isReplay r || r.pair = Unrescaled then fine
            elif r.scope.searchKind = AvailableSearch && valueOf lowIsFirst r.scope.stockBondCorrelation = Low && testedAmount r = 100.0 then early 90
            elif r.scope.searchKind = AvailableSearch && valueOf lowIsFirst r.scope.stockBondCorrelation = Low && testedAmount r = 60.0 then early 88
            else outcomeOf (apart []) lowIsFirst r
        let inputs = inputsOf (apart [])
        let units = unitsWith inputs (defaultProjection inputs.candidates) outcome
        let agreementOnly =
            askedIn units (Units.AgreementUnit(deciding, 0)) |> List.filter (fun r -> r.scope.searchKind = AvailableSearch) |> List.map testedAmount |> List.distinct
        check.Equal($"the Available amounts the agreement tested, first value low {lowIsFirst}", [ 100.0 ], agreementOnly)
        let named =
            runSmall inputs outcome
            |> fst
            |> WrongWay.wrongWayStepsOf
            |> List.filter (fun w -> w.scope.variant = Baseline)
            |> List.map (fun w -> w.scope.searchKind, valueOf lowIsFirst w.scope.stockBondCorrelation, w.step.share, float w.step.lowerAmount, float w.step.higherAmount)
            |> List.sort
        let expected =
            [ for share in [ WrongWay.BankruptcyShare; WrongWay.StressFreeShare ] do
                  for lower, higher in [ 40.0, 60.0; 50.0, 60.0; 40.0, 100.0; 50.0, 100.0; 80.0, 100.0 ] ->
                      AvailableSearch, Low, share, lower, higher ]
        check.Equal($"the pairs named, first value low {lowIsFirst}", List.sort expected, named)

// =============================================================================
// REQ-MC-12.4 - agreement across the whole test

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-12.11 REQ-MC-12.12 under every Assumption Set and every sensitivity, where the correlation value whose search found the smaller amount fails at the larger, the Requirement is the amount above that failure at which both values have passed`` () =
    let check = Check()
    // Assumption Sets A (deciding) and B, scheduled Social Security, the spouse's income, an alternate rules set and
    // parameter uncertainty. In each, high finds 10 and low 4, and low fails at 10 and at the next `extra` positions, a
    // different number in neighbouring sets, so the Requirement is 11, 12 or 13:
    //   extra 0: 10 fails; 13, 11 and 12 pass. 1: 10 and 11 fail; 13 and 12 pass. 2: 10 to 12 fail; 13 passes, under high too.
    let inputs =
        { onGrid step 18 2 with
            assumptionSets = [ "A"; "B" ]
            alternateRulesVersions = [ "alt" ]
            spouseIncomeConfigured = true }
    let extra (set: string) (rules: string) (variant: ScopeVariant) =
        match set, rules, variant with
        | "B", _, _ -> 1
        | _, "alt", _ -> 2
        | _, _, ScheduledSocialSecurity -> 1
        | _, _, SpouseIncome -> 2
        | _, _, ParameterUncertainty -> 1
        | _ -> 0
    for lowIsFirst in [ true; false ] do
        let outcome (r: LifeRequest) =
            let more = extra r.scope.assumptionSet r.scope.rulesVersion r.scope.variant
            outcomeOf (apart [ 10 .. 10 + more ]) lowIsFirst r
        let result, _ = runSmall inputs outcome
        // Each search of each set and sensitivity: its Requirement, and the amounts low failed at above one it passed.
        let found =
            [ for g in result.groups do
                  for v in g.variantResults do
                      for kind in bothSearches do
                          let c = v.candidateResults[0]
                          let s = if kind = AvailableSearch then c.availableSearch else c.totalSearch
                          let low = s.searchesByCorrelation |> List.find (fun x -> valueOf lowIsFirst x.searchCorrelation = Low)
                          (g.group.assumptionSet, g.group.rulesVersion, v.searchedVariant, kind), (s.requirement, low.result.failingAbovePassing |> List.map float) ]
            |> List.sortBy fst
        let expected =
            [ for set, rules, variant in
                  [ "A", "current", Baseline
                    "A", "current", ScheduledSocialSecurity
                    "A", "current", SpouseIncome
                    "A", "alt", Baseline
                    "B", "current", Baseline
                    "A", "current", ParameterUncertainty ] do
                  for kind in bothSearches do
                      let more = extra set rules variant
                      (set, rules, variant, kind), (reachable (step * float (11 + more)), [ for i in 10 .. 10 + more -> step * float i ]) ]
            |> List.sortBy fst
        check.Equal($"every search, first value low {lowIsFirst}", expected, found)

[<Fact>]
let ``REQ-MC-12.6 REQ-MC-12.7 REQ-MC-12.8 REQ-MC-12.9 where agreement raises a Requirement, the measured shares, the replays at it, the household's path and the position check are all those of the raised amount, not of the larger of the two searches' amounts`` () =
    let check = Check()
    // Steps of $100,000. Low fails at $1,000,000 and the Requirements are $1,100,000; `calm`, where it passes there, keeps
    // them at $1,000,000, the larger of the two searches' amounts, and shows that each figure below tells the two apart.
    // At $1,100,000 the first 20 validation Lives under low are bankrupt, 30 under high, and 40 and 50 test Lives; at
    // $1,000,000, 60 and 70 of each. (Every count is under 100, so each amount passes.)
    // One replay, tagged with the amount it was run at.
    // Of the 1,000 test Projection Lives under the first value, 400 hold $1,050,000 available and the rest $1,150,000, all
    // with $4,000,000 countable: at $1,000,000 every Life crosses, at $1,100,000 0.6 of them.
    // The Start State holds $1,010,700 available and $1,327,700 countable at 2030-07 (PathAndPosition.fs), so it meets
    // $1,000,000 and not $1,100,000 available.
    let scale = 100000.0
    let inputs = { onGrid scale 18 2 with lives = 1000; replayStartMonths = [ m 1966 1 ] }
    let projection (r: ProjectionRequest) =
        if r.futureSet = Test then
            flatRecord inputs.candidates (if r.n <= 400 then 1050000.0 else 1150000.0) 4000000.0 1.0
        else
            defaultProjection inputs.candidates r
    let measuredWhen (lowIsFirst: bool) (lowFails: int list) =
        let outcome (r: LifeRequest) =
            let value = valueOf lowIsFirst r.scope.stockBondCorrelation
            let s = apart lowFails
            let position = position scale r
            if r.pair = Unrescaled then fine
            elif isReplay r then tagged [ "amount", Math.Round(testedAmount r) ] fine
            elif not ((if value = Low then s.lowPasses else s.highPasses) position) then bankrupt
            else
                let early =
                    match position, value, isFrom Validation r with
                    | 11, Low, true -> 20
                    | 11, High, true -> 30
                    | 11, Low, false -> 40
                    | 11, High, false -> 50
                    | 10, Low, _ -> 60
                    | 10, High, _ -> 70
                    | _ -> 0
                if r.n <= early then bankrupt else fine
        runSplit projection inputs outcome |> fst
    let figures (lowIsFirst: bool) (result: FiTestResult) =
        [ for kind in bothSearches do
              let x = (searchOf kind result).measurement.Value
              float x.measuredAmount,
              x.byCorrelation |> List.map (fun c -> valueOf lowIsFirst c.measuredCorrelation, c.validation.bankrupt.count, c.test.bankrupt.count),
              x.replaysAtRequirement |> List.map (fun r -> r.startMonth, r.outcome.policy.parameters) ]
    let expectedFigures (lowIsFirst: bool) (amount: float) (low: int * int) (high: int * int) =
        let counts value (validation, test) = value, validation, test
        List.replicate 2 (amount, byCorrelation lowIsFirst (counts Low low, counts High high), [ m 1966 1, [ "amount", amount ] ])
    for lowIsFirst in [ true; false ] do
        let calm, raised = measuredWhen lowIsFirst [], measuredWhen lowIsFirst [ 10 ]
        check.Equal($"the measurements at 1,000,000, first value low {lowIsFirst}", expectedFigures lowIsFirst 1000000.0 (60, 60) (70, 70), figures lowIsFirst calm)
        check.Equal($"the measurements at 1,100,000, first value low {lowIsFirst}", expectedFigures lowIsFirst 1100000.0 (20, 40) (30, 50), figures lowIsFirst raised)
        check.Equal($"the shares crossed, first value low {lowIsFirst}", ([ 1.0 ], [ 0.6 ]), (List.ofArray calm.householdPath.sharesCrossed, List.ofArray raised.householdPath.sharesCrossed))
        check.Equal($"the position check, first value low {lowIsFirst}", (Some candidate, None), (calm.positionCheck.earliestMet, raised.positionCheck.earliestMet))

[<Fact>]
let ``REQ-MC-12.4 REQ-MC-12.6 on the invented exemplar, every reachable Requirement passes REQ-MC-12.2 under both correlation values when all N validation Lives and the replays at it are judged apart from the search, and at least one is an amount that one value's own search never tested`` () =
    let check = Check()
    // The exemplar cut down to three months of retirement (as in Determinism.fs): one candidate (2027-03), the Horizon at
    // 52, one replay, one confirmation, 100 Lives a Future set, and a grid of $20 steps where the two searches' boundaries
    // lie, so the two values' own amounts differ. Up to 10 Lives may be bankrupt and at least 75 must be Stress-free.
    let bands =
        """[ {"step":11000,"upTo":22000}, {"step":20,"upTo":24000}, {"step":17000,"upTo":58000}, {"step":20,"upTo":60000}, {"step":40000,"upTo":null} ]"""
    let prepared =
        exemplarPrepared
            [ put "horizonAge" "52"
              put "test.searchStart" "\"2027-03\""
              put "test.searchEnd" "\"2027-03\""
              put "test.gridBands" bands
              put "test.gridCeiling" "100000"
              put "test.confirmationCount" "1"
              put "test.replays" """{"startMonths":["1995-01"],"minimumWindowYears":1}""" ]
    let inputs = { prepared.fiTestInputs with lives = 100; spouseIncomeConfigured = false }
    let orFailMc (r: Result<'T, MonteCarloError>) = r |> Result.defaultWith (fun e -> failwith $"{e}")
    // The Run's validation Lives, in the order asked.
    let asked = Collections.Concurrent.ConcurrentQueue<LifeRequest>()
    let searcher = LifeRunner.create prepared.runnerInputs :> ILifeRunner
    let recording =
        { new ILifeRunner with
            member _.runProjection request = searcher.runProjection request
            member _.runRetirement request =
                if isFrom Validation request then asked.Enqueue request
                searcher.runRetirement request }
    let result = FiTest.runAtStatedLives inputs recording 4 LongestFirst |> orFailMc
    let inOrder = asked.ToArray()
    // The Requirements judged on a runner of the test's own.
    let judge = LifeRunner.create prepared.runnerInputs :> ILifeRunner
    let judged =
        [ for g in result.groups do
              for v in g.variantResults do
                  let c = v.candidateResults[0]
                  for s in [ c.availableSearch; c.totalSearch ] do
                      match s.requirement with
                      | Unreachable -> ()
                      | Reachable amount ->
                          let scopeUnder (correlation: float) : Scope =
                              { searchKind = s.search
                                rulesVersion = g.group.rulesVersion
                                assumptionSet = g.group.assumptionSet
                                stockBondCorrelation = correlation
                                variant = v.searchedVariant }
                          let live (correlation: float) (source: FutureSource) (n: int) =
                              judge.runRetirement
                                  { scope = scopeUnder correlation
                                    source = source
                                    n = n
                                    candidate = c.candidate
                                    pair = ProjectedSplit.pair s.search c.split amount
                                    stopAtWindowEnd = (match source with Replay _ -> true | FromFutureSet _ -> false) }
                              |> orFailMc
                          let passes =
                              [ for correlation in [ inputs.firstCorrelation; inputs.secondCorrelation ] do
                                    let lives = [ for n in 1..100 -> live correlation (FromFutureSet Validation) n ]
                                    let bankrupt = lives |> List.filter _.bankruptcy.IsSome |> List.length
                                    let stressFree = lives |> List.filter _.stressFree |> List.length
                                    let replaysPass =
                                        g.qualifyingReplayStarts[0]
                                        |> List.forall (fun start ->
                                            let o = live correlation (Replay start) c.split.medianLife
                                            o.bankruptcy.IsNone && o.replayWindow.Value.fundedRatioAtEndOfLivedWindow >= 1.0)
                                    bankrupt <= 10 && stressFree >= 75 && replaysPass ]
                          // The first value's own search is over before the second value's first Life; at an amount it did not
                          // come to, its first Life is after that one: the agreement's.
                          let firstAt (holds: LifeRequest -> bool) = inOrder |> Array.findIndex holds
                          let secondStarts = firstAt (fun r -> { r.scope with searchKind = s.search } = scopeUnder inputs.secondCorrelation)
                          let firstReaches = firstAt (fun r -> r.scope = scopeUnder inputs.firstCorrelation && r.pair = ProjectedSplit.pair s.search c.split amount)
                          passes, g.qualifyingReplayStarts[0].Length, firstReaches > secondStarts ]
    // The main search, scheduled Social Security and parameter uncertainty, two searches each, all reachable, one replay.
    check.Equal("under each value, whether each Requirement passes, and its replays", List.replicate 6 ([ true; true ], 1), judged |> List.map (fun (passes, replays, _) -> passes, replays))
    check.True("the first value's own search tested every Requirement", judged |> List.exists (fun (_, _, agreementOnly) -> agreementOnly))

// =============================================================================
// REQ-MC-13.6, REQ-MC-13.8 - the agreement among the units

[<Fact>]
let ``REQ-MC-13.6 REQ-MC-13.8 a candidate's agreement unit runs immediately after the later of its two correlation values' candidate units, and its measurement units run immediately after the agreement`` () =
    let check = Check()
    // Every set and sensitivity, seven candidates (so they run coarse to fine), the first the present position's.
    let inputs =
        { inputs [ for k in 0..6 -> m 2027 1 |> Month.addMonths k ] with
            assumptionSets = [ "B"; "A" ]
            alternateRulesVersions = [ "alt" ]
            spouseIncomeConfigured = true }
    let order = FiTest.unitsOf inputs |> List.toArray
    // Six sets of seven candidates.
    let sets = order |> Array.choose (function Units.CandidateUnit(set, _, _) -> Some set | _ -> None) |> Array.distinct
    check.Int(6, sets.Length)
    let expected = [ for set in sets do for k in 0..6 -> set, k, [ Units.AgreementUnit(set, k); Units.MeasurementUnit(set, 0, k); Units.MeasurementUnit(set, 1, k) ] ]
    let after =
        [ for set in sets do
              for k in 0..6 ->
                  let later = [ 0; 1 ] |> List.map (fun c -> Array.IndexOf(order, Units.CandidateUnit(set, c, k))) |> List.max
                  set, k, order |> Array.skip (later + 1) |> Array.truncate 3 |> Array.toList ]
    check.Equal("the three units after each candidate's later one", expected, after)
    // And as a Run stores them.
    let small = { onGrid step 5 0 with lives = 1000; candidates = [ m 2030 7; m 2030 8 ] }
    let ran = unitsWith small (defaultProjection small.candidates) (passesFrom 20.0) |> List.map (fun (unit, _) -> unit.unitKey)
    let ofCandidate = ran |> List.filter (function Units.CandidateUnit(set, _, 1) | Units.AgreementUnit(set, 1) | Units.MeasurementUnit(set, _, 1) -> set = deciding | _ -> false)
    check.Equal(
        "one candidate's units as they ran",
        [ Units.CandidateUnit(deciding, 0, 1); Units.CandidateUnit(deciding, 1, 1); Units.AgreementUnit(deciding, 1); Units.MeasurementUnit(deciding, 0, 1); Units.MeasurementUnit(deciding, 1, 1) ],
        ofCandidate)
    let at key = List.findIndex ((=) key) ran
    check.Equal(
        "nothing between them",
        [ 1; 2; 3 ],
        [ Units.AgreementUnit(deciding, 1); Units.MeasurementUnit(deciding, 0, 1); Units.MeasurementUnit(deciding, 1, 1) ]
        |> List.map (fun key -> at key - at (Units.CandidateUnit(deciding, 1, 1))))

[<Fact>]
let ``REQ-MC-13.6 every candidate has exactly one agreement unit under each Assumption Set and each sensitivity, whether its two correlation values found the same amounts, different ones, or none`` () =
    let check = Check()
    // Four candidates: the two values find the same amount; different ones; one of them none; neither any.
    let months = [ m 2030 7; m 2030 8; m 2030 9; m 2030 10 ]
    let inputs =
        { onGrid step 18 2 with
            lives = 1000
            candidates = months
            assumptionSets = [ "A"; "B" ]
            alternateRulesVersions = [ "alt" ]
            spouseIncomeConfigured = true }
    let least (candidate: Month.Month) (correlation: float) =
        let first = correlation = oneCandidate.firstCorrelation
        match List.findIndex ((=) candidate) months with
        | 0 -> 40.0
        | 1 -> if first then 40.0 else 100.0
        | 2 -> if first then 40.0 else infinity
        | _ -> infinity
    let outcome (r: LifeRequest) = passesFrom (least r.candidate r.scope.stockBondCorrelation) r
    let agreements =
        unitsWith inputs (defaultProjection months) outcome
        |> List.choose (fun (unit, asked) ->
            match unit.unitKey with
            | Units.AgreementUnit(set, k) ->
                let group = (FiTest.groupsOfRun inputs)[set.groupIndex]
                Some((group.assumptionSet, group.rulesVersion, group.searchedVariants[set.variantIndex], k), asked.Length)
            | _ -> None)
        |> List.sort
    // The one the values disagree on tests 100 once in each search, passing after 900 Lives; the others run no Life.
    let expected =
        [ for set, rules, variant in
              [ "A", "current", Baseline
                "A", "current", ScheduledSocialSecurity
                "A", "current", SpouseIncome
                "A", "alt", Baseline
                "B", "current", Baseline
                "A", "current", ParameterUncertainty ] do
              for k in 0..3 -> (set, rules, variant, k), (if k = 1 then 1800 else 0) ]
        |> List.sort
    check.Equal("the agreement units, each with its Lives", expected, agreements)

[<Fact>]
let ``the run-time estimate includes, for every candidate and searched variant, exactly the Lives the sampled candidate's agreement ran, added to those of its searches and measurement, and adds none where that agreement tested nothing`` () =
    let check = Check()
    // Two candidates, one Assumption Set: 3 searched variants (with scheduled Social Security and parameter uncertainty), so
    // 6 candidate searches, and 2 groups of Projection Lives of 2 x 2 x 1,000. No present position. A passing amount runs 900
    // Lives, a failing one 101. Both searches do the same, so each count is doubled.
    let inputs = { inputsOf (apart []) with candidates = [ m 2030 7; m 2030 8 ] }
    let sampled (outcome: LifeRequest -> RetirementOutcome) =
        let stub = StubRunner(defaultProjection inputs.candidates, outcome)
        let sample = FiTest.estimateSample inputs stub 1 (fun work -> work (); 1.0) |> Result.defaultWith (fun e -> failwith $"{e}")
        sample, (Estimate.project inputs sample).projectedLives
    for lowIsFirst in [ true; false ] do
        // Low's own search: 17, 8, 5, 4 and 6 pass and 3 fails: 4,601. High's: 17, 12, 10 and 11 pass, 8 and 9 fail: 3,802.
        // Together, twice, 16,806. The agreement: 10 fails, 13, 11 and 12 pass: 2,801, twice, 5,602. The measurement: 2
        // searches x 2 values x 2 sets x 1,000 = 8,000. The Run: 2 x 4,000 + 6 x (16,806 + 5,602 + 8,000) = 190,448.
        let apartSample, apartRun = sampled (outcomeOf (apart [ 10 ]) lowIsFirst)
        check.Equal($"the sample, first value low {lowIsFirst}", (16806L, 5602L, 8000L), (apartSample.sampleSearchLives, apartSample.sampleAgreementLives, apartSample.sampleMeasurementLives))
        check.Near(190448.0, apartRun)
        // Both values as low: the searches 4 x 4,601 = 18,404 and the agreement none: 2 x 4,000 + 6 x (18,404 + 8,000) =
        // 166,424.
        let sameSample, sameRun = sampled (outcomeOf { apart [] with highPasses = fun i -> i >= 4 } lowIsFirst)
        check.Equal($"the sample where they agree, first value low {lowIsFirst}", (18404L, 0L, 8000L), (sameSample.sampleSearchLives, sameSample.sampleAgreementLives, sameSample.sampleMeasurementLives))
        check.Near(166424.0, sameRun)

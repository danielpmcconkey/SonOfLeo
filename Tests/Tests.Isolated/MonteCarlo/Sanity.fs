module Tests.Isolated.MonteCarlo.Sanity

// More money never makes a candidate worse, and a household with ample money passes, on
// the invented exemplar as the Run's own route prepares it (MonteCarloRoutes.prepareOn), its Lives simulated by the real
// Life runner (LifeRunner.create). The FI test's orchestration is not used: it would also run every sensitivity, the
// measurement and the report's Lives. Instead each claim reads the Retirement Lives of the configurations it names
// directly from the runner, and judges them by the spec's own pass rule (via PassRule and Replay).
//
// Sizes, chosen for runtime (a Life costs ~15-20 ms on one core; Lives run in parallel):
// - More money never worse, on the exemplar: candidate 2033-01 (the Forced Equity Sale trace's), the deciding set, the first
//   correlation value, the Validation Future set, the Total search's pairs at $1 M to $8 M by $1 M, 200 Lives each.
// - Ample money passes: three candidates (the first, 2030-07; 2033-01; and 2037-01, near the search end) under every
//   Assumption Set and both correlation values, 100 Validation Lives each and every qualifying replay; the amount is
//   the least multiple of $250,000 at which every one of those Lives' first-year Net Need, grossed up by the withdrawal
//   tax rate, is at most 3% of its countable wealth.
//
// Wrong-way steps are judged here by the spec's formula: a share's standard error is √(p(1 − p)/n), and
// a step is wrong-way beyond noise when the share moves the wrong way by more than two standard errors of the
// difference, √(se₁² + se₂²).

open System
open System.Threading.Tasks
open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Ui.InterfaceBridge.InterfaceContracts.MonteCarloHouseholdContracts
open Ui.InterfaceBridge.Routes
open Tests.Isolated.MonteCarlo.HouseholdConfiguration

module Stubs = Tests.Isolated.MonteCarlo.FiTestStubs

module LS = Business.FinancialServices.MonteCarlo.LifeState

let private orFail (r: Result<'T, App.Utility.IAppError.IAppError>) : 'T = r |> Result.defaultWith (fun e -> failwith (e.ToMessage()))

let private orFailMc (r: Result<'T, MonteCarloError>) : 'T = r |> Result.defaultWith (fun e -> failwith $"{e}")

let private m (year: int) (month: int) = Month.create year month

// ---------------------------------------------------------------------------------------------
// The exemplar, prepared by the Run's route
// ---------------------------------------------------------------------------------------------

let private noRouteReplies: StartStateRouteJson =
    { asOf = Tests.Helpers.MonteCarloExemplar.asOf
      personList = "[]"
      holdingFetchAsOf = "[]"
      investmentAccountList = "[]"
      accountFetchAll = "[]"
      accountFetchBalances = "[]"
      propertyList = "[]" }

let private prepared =
    lazy
        (let embedded = MonteCarloRoutes.embeddedTexts () |> orFail
         let sources: MonteCarloRoutes.RunSources =
             { startState = noRouteReplies
               householdJson = exemplarJson
               rulesJson = embedded.embeddedRulesJson
               alternateRules = []
               assumptionSetsJson = embedded.embeddedAssumptionSetsJson
               marketHistoryVersionJson = embedded.embeddedMarketHistoryVersionJson
               marketHistoryCsv = embedded.embeddedMarketHistoryCsv }
         MonteCarloRoutes.prepareOn (exemplarStartState ()) sources |> orFail)

let private runner = lazy (LifeRunner.create prepared.Value.runnerInputs :> ILifeRunner)

let private scopeOf (set: string) (correlation: float) : Scope =
    { searchKind = TotalSearch
      rulesVersion = prepared.Value.rulesVersion
      assumptionSet = set
      stockBondCorrelation = correlation
      variant = Baseline }

let private inParallel (work: 'a[]) (f: 'a -> 'b) : 'b[] =
    let results = Array.zeroCreate work.Length
    Parallel.For(0, work.Length, fun i -> results[i] <- f work[i]) |> ignore
    results

/// Validation Projection Lives 1 … n under a set and correlation value, through the runner (which keeps them for the
/// Retirement Lives that start from them).
let private projections (set: string) (correlation: float) (n: int) : ProjectionRecord[] =
    inParallel [| 1..n |] (fun i ->
        runner.Value.runProjection { scope = scopeOf set correlation; futureSet = Validation; n = i } |> orFailMc)

let private retirement (set: string) (correlation: float) (candidate: Month.Month) (pair: TestedPair) (source: FutureSource) (i: int) =
    runner.Value.runRetirement
        { scope = scopeOf set correlation
          source = source
          n = i
          candidate = candidate
          pair = pair
          stopAtWindowEnd = false }
    |> orFailMc

/// The Total search's tested pair at an amount: the Projected Split's proportion, the Split from the
/// first correlation value's Projection Lives.
let private totalPair (split: ProjectedSplit.ProjectedSplit) (amount: float) =
    ProjectedSplit.pair TotalSearch split (amount * 1.0<usdToday>)

// ---------------------------------------------------------------------------------------------
// A Retirement Life lived here, as the runner composes it, for its month-by-month trace and its state
// ---------------------------------------------------------------------------------------------

type private OwnLife =
    { lifeInputs: Life.RetirementInputs
      snapshot: float[]
      cumulativeInflationAtCandidate: float }

let private ownLife (set: string) (correlation: float) (candidate: Month.Month) (n: int) : OwnLife =
    let p = prepared.Value
    let scope = scopeOf set correlation
    let ctx = LifeRunner.contextFor p.runnerInputs scope |> orFailMc
    let aset = LifeRunner.assumptionSetFor p.runnerInputs scope |> orFailMc
    let future, tables = LifeRunner.futureFor ctx aset scope Validation n |> orFailMc
    let output = ProjectionLife.run ctx future tables n |> orFailMc
    let k = Month.monthsFrom output.record.firstCandidate candidate
    let c = configuration ctx.household
    let path = DeterministicPath.forAssumptionSet aset c.economy.inflationAtAsOf |> orFailMc
    { lifeInputs =
        { ctx = ctx
          future = future
          tables = tables
          path = path
          fundedRatioRates =
            FundedRatio.rates aset.inflationRate.value c.test.realDiscountRate ctx.settings.medicalTrend ctx.settings.realWageDifferential
          retirementDate = candidate
          socialSecurityPaid = RetirementMonth.Payable
          spouseIncomeCounted = false
          replayWindowEnd = None
          stopAtWindowEnd = false
          historyEnds = None
          life = $"{set}, correlation {correlation}, Validation Future {n}, candidate {Month.toString candidate}" }
      snapshot = output.snapshots[k]
      cumulativeInflationAtCandidate = output.record.cumulativeInflation[k] }

/// The Life's first-year Net Need grossed up by the withdrawal tax rate (the arrangement's year's need),
/// in today's dollars by the Life's own cumulative inflation at the candidate.
let private yearNeedToday (life: OwnLife) : float =
    let first = { life.lifeInputs with historyEnds = Some life.lifeInputs.retirementDate }
    let t = Life.traceRetirement first life.snapshot (Pair(1000000.0<usdToday>, 0.0<usdToday>)) |> orFailMc
    float t.months.Head.arrangement.Value.targets.yearNeed / life.cumulativeInflationAtCandidate

/// The household's cash and bond buckets at the end of a month: household cash and every cash and bond holding outside
/// the HSA (the buckets are the Portfolio less the HSA).
let private cashAndBondsAtEndOf (life: OwnLife) (pair: TestedPair) (month: Month.Month) : float =
    let i = { life.lifeInputs with historyEnds = Some month }
    let s = LS.create i.ctx.layout
    Life.runRetirementOn s i life.snapshot pair |> orFailMc |> ignore
    let mutable total = float (LS.householdCash s)
    for slot in 0 .. s.layout.slotCount - 1 do
        if s.layout.slotClass[slot] <> Stocks && s.layout.accountKind[s.layout.slotAccount[slot]] <> Hsa then
            total <- total + float (LS.slotValue slot s)
    // A December's required minimum distribution top-up reaches household cash after the month's outflows are funded:
    // it is not cash the bucket rule could have spent.
    if Month.monthOfYear month = 12 then
        let t = Life.traceRetirement i life.snapshot pair |> orFailMc
        let december = List.last t.months
        total - (december.outcome.december |> Option.map (fun d -> float d.rmdTopUp.total) |> Option.defaultValue 0.0)
    else
        total

// ---------------------------------------------------------------------------------------------
// Shares and their standard errors
// ---------------------------------------------------------------------------------------------

type private Shares =
    { amount: float
      lives: int
      bankrupt: float
      stressFree: float }

let private sharesOf (amount: float) (outcomes: RetirementOutcome[]) : Shares =
    let n = outcomes.Length
    { amount = amount
      lives = n
      bankrupt = float (outcomes |> Array.filter (fun o -> o.bankruptcy.IsSome) |> Array.length) / float n
      stressFree = float (outcomes |> Array.filter (fun o -> o.stressFree) |> Array.length) / float n }

let private standardError (p: float) (n: int) = Math.Sqrt(p * (1.0 - p) / float n)

let private differenceError (pa: float) (na: int) (pb: float) (nb: int) =
    Math.Sqrt(standardError pa na ** 2.0 + standardError pb nb ** 2.0)

/// Each adjacent pair of amounts on which a share moves the wrong way by more than two standard errors of the
/// difference, described with both shares and their standard errors.
let private wrongWaySteps (points: Shares list) : string list =
    points
    |> List.pairwise
    |> List.collect (fun (lo, hi) ->
        let describe (name: string) (a: float) (b: float) =
            $"{name} {a:F3} (se {standardError a lo.lives:F3}) at ${lo.amount:N0} to {b:F3} (se {standardError b hi.lives:F3}) at ${hi.amount:N0}"
        [ if hi.bankrupt - lo.bankrupt > 2.0 * differenceError lo.bankrupt lo.lives hi.bankrupt hi.lives then
              describe "bankruptcy share rises" lo.bankrupt hi.bankrupt
          if lo.stressFree - hi.stressFree > 2.0 * differenceError lo.stressFree lo.lives hi.stressFree hi.lives then
              describe "Stress-free share falls" lo.stressFree hi.stressFree ])

// ---------------------------------------------------------------------------------------------
// More money never makes a candidate worse
// ---------------------------------------------------------------------------------------------

// The check itself (Sanity.wrongWaySteps over one search's grid points; Sanity.wrongWayStepsOf over a Run's results),
// on invented points. Each expected share and standard error is worked by hand beside the test. Every assertion goes
// through WorkingLife.Check, so MC_PERTURB=n perturbs the n-th (f3-seen-to-fail.md).

module WrongWay = Business.FinancialServices.MonteCarlo.Sanity

type private Check = Tests.Isolated.MonteCarlo.WorkingLife.Check

/// A grid point at an amount: the Lives it ran and, of them, the bankrupt and the Stress-free.
let private pointAt (amount: float) (lives: int) (bankrupt: int) (stressFree: int) : FiTest.PointResult =
    { amount = amount * 1.0<usdToday>
      passed = false
      failedOnReplay = false
      livesSimulated = lives
      bankruptCount = bankrupt
      stressFreeCount = stressFree
      bankruptLives = None
      stressFreeLives = None }

/// A step as expected: which share, the two amounts, each share and its standard error.
type private Expected =
    { share: WrongWay.WrongWayShare
      lower: float
      higher: float
      lowerShare: float
      lowerError: float
      higherShare: float
      higherError: float }

let private checkStep (check: Check) (expected: Expected) (actual: WrongWay.WrongWayStep) =
    check.True($"the step names the {expected.share}, not the {actual.share}", (actual.share = expected.share))
    check.Near(expected.lower, float actual.lowerAmount)
    check.Near(expected.higher, float actual.higherAmount)
    check.Within(1e-12, expected.lowerShare, actual.lowerShare)
    check.Within(1e-12, expected.lowerError, actual.lowerStandardError)
    check.Within(1e-12, expected.higherShare, actual.higherShare)
    check.Within(1e-12, expected.higherError, actual.higherStandardError)

let private describeSteps (steps: WrongWay.WrongWayStep list) =
    steps |> List.map (fun s -> $"{s.share} {float s.lowerAmount}→{float s.higherAmount}: {s.lowerShare}→{s.higherShare}") |> String.concat "; "

[<Fact>]
let ``REQ-MC-12.14 on adjacent grid amounts, a bankruptcy share that rises by more than two standard errors of the difference is named as a wrong-way step with both amounts, both shares and their standard errors`` () =
    let check = Check()
    // 100 Lives at each amount; Stress-free 80 at each (no move). Bankrupt 10 at 100 and 200, then 21 at 300:
    // se(0.10) = √(0.1 × 0.9 / 100) = 0.03; se(0.21) = √(0.21 × 0.79 / 100) = 0.0407308; the difference's
    // √(0.03² + 0.0407308²) = 0.0505866, twice it 0.1011733 < 0.11, the rise. 100 → 200 does not move.
    let steps = WrongWay.wrongWaySteps [| pointAt 100.0 100 10 80; pointAt 200.0 100 10 80; pointAt 300.0 100 21 80 |]
    check.Int(1, steps.Length)
    checkStep
        check
        { share = WrongWay.BankruptcyShare
          lower = 200.0
          higher = 300.0
          lowerShare = 0.10
          lowerError = 0.03
          higherShare = 0.21
          higherError = sqrt (0.21 * 0.79 / 100.0) }
        steps.Head

[<Fact>]
let ``REQ-MC-12.14 on adjacent grid amounts, a Stress-free share that falls by more than two standard errors of the difference is named as a wrong-way step with both amounts, both shares and their standard errors`` () =
    let check = Check()
    // 100 Lives at each amount; bankrupt 5 at each (no move). Stress-free 90 at 100 and 200, then 79 at 300:
    // se(0.90) = 0.03; se(0.79) = √(0.79 × 0.21 / 100) = 0.0407308; twice the difference's 0.1011733 < 0.11, the fall.
    let steps = WrongWay.wrongWaySteps [| pointAt 100.0 100 5 90; pointAt 200.0 100 5 90; pointAt 300.0 100 5 79 |]
    check.Int(1, steps.Length)
    checkStep
        check
        { share = WrongWay.StressFreeShare
          lower = 200.0
          higher = 300.0
          lowerShare = 0.90
          lowerError = 0.03
          higherShare = 0.79
          higherError = sqrt (0.79 * 0.21 / 100.0) }
        steps.Head

[<Fact>]
let ``REQ-MC-12.14 a bankruptcy share that rises by two standard errors of the difference or less is not named`` () =
    let check = Check()
    // 100 Lives at each amount; Stress-free 50 at each. Exactly two: bankrupt 10 → 20, se 0.03 and 0.04, the difference's
    // 0.05, the rise 0.1 = 2 × 0.05 (exact in floating point). Less: 10 → 19, se(0.19) = 0.0392301, twice the
    // difference's 0.0987725 > 0.09, the rise.
    let exactly = WrongWay.wrongWaySteps [| pointAt 100.0 100 10 50; pointAt 200.0 100 20 50 |]
    check.Int(0, exactly.Length)
    let less = WrongWay.wrongWaySteps [| pointAt 100.0 100 10 50; pointAt 200.0 100 19 50 |]
    check.Int(0, less.Length)
    // One Life more (10 → 21) is named: the two above sit on the line, not far from it.
    let more = WrongWay.wrongWaySteps [| pointAt 100.0 100 10 50; pointAt 200.0 100 21 50 |]
    check.True($"10 → 21 bankrupt of 100 is not named ({describeSteps more})", (more.Length = 1))

[<Fact>]
let ``REQ-MC-12.14 a Stress-free share that falls by two standard errors of the difference or less is not named`` () =
    let check = Check()
    // 100 Lives at each amount; bankrupt 5 at each. Exactly two: Stress-free 20 → 10, se 0.04 and 0.03, the difference's
    // 0.05, the fall 0.2 − 0.1 = 0.1 = 2 × 0.05 (exact in floating point). Less: 20 → 11, se(0.11) = 0.0312890, twice
    // the difference's 0.1015677 > 0.09, the fall.
    let exactly = WrongWay.wrongWaySteps [| pointAt 100.0 100 5 20; pointAt 200.0 100 5 10 |]
    check.Int(0, exactly.Length)
    let less = WrongWay.wrongWaySteps [| pointAt 100.0 100 5 20; pointAt 200.0 100 5 11 |]
    check.Int(0, less.Length)
    // 20 → 9 is named: se(0.09) = 0.0286182, twice the difference's 0.0983667 < 0.11.
    let more = WrongWay.wrongWaySteps [| pointAt 100.0 100 5 20; pointAt 200.0 100 5 9 |]
    check.True($"20 → 9 Stress-free of 100 is not named ({describeSteps more})", (more.Length = 1))

[<Fact>]
let ``REQ-MC-12.14 a bankruptcy share falling and a Stress-free share rising, by any amount, are not named`` () =
    let check = Check()
    // 100 Lives at each amount: bankrupt 100 → 40 → 0 and Stress-free 0 → 60 → 100, each step far beyond two standard
    // errors, every one the right way.
    let steps = WrongWay.wrongWaySteps [| pointAt 100.0 100 100 0; pointAt 200.0 100 40 60; pointAt 300.0 100 0 100 |]
    check.True($"a right-way step is named: {describeSteps steps}", steps.IsEmpty)
    // The same moves the wrong way are named, both shares at both steps: the moves are large enough to be seen.
    let reversed = WrongWay.wrongWaySteps [| pointAt 100.0 100 0 100; pointAt 200.0 100 40 60; pointAt 300.0 100 100 0 |]
    check.Int(4, reversed.Length)

[<Fact>]
let ``REQ-MC-12.14 a share's standard error is the square root of p(1 − p)/n over the n Lives it was measured on, and the difference's is the square root of the sum of the two squared standard errors`` () =
    let check = Check()
    // 400 Lives at each amount; Stress-free 300 at each. Bankrupt 200 → 232: se(0.5) = √(0.25 / 400) = 0.025;
    // se(0.58) = √(0.58 × 0.42 / 400) = 0.0246779; the difference's √(0.025² + 0.0246779²) = 0.0351283, twice it
    // 0.0702567 < 0.08, so named (by the sum of the errors, 2 × 0.0496779 = 0.0993559, it would not be).
    let named = WrongWay.wrongWaySteps [| pointAt 100.0 400 200 300; pointAt 200.0 400 232 300 |]
    check.Int(1, named.Length)
    checkStep
        check
        { share = WrongWay.BankruptcyShare
          lower = 100.0
          higher = 200.0
          lowerShare = 0.5
          lowerError = 0.025
          higherShare = 0.58
          higherError = sqrt (0.58 * 0.42 / 400.0) }
        named.Head
    // Bankrupt 200 → 226: se(0.565) = 0.0247878, twice the difference's 0.0704113 > 0.065, so not named (by twice the
    // larger error alone, 0.05, it would be).
    let notNamed = WrongWay.wrongWaySteps [| pointAt 100.0 400 200 300; pointAt 200.0 400 226 300 |]
    check.Int(0, notNamed.Length)
    // The two formulas as the check exposes them.
    check.Within(1e-15, 0.025, WrongWay.standardError 0.5 400)
    check.Within(1e-15, 0.05, WrongWay.differenceError 0.03 0.04)

[<Fact>]
let ``REQ-MC-12.14 REQ-MC-12.6 an amount decided early is judged on the Lives it ran: its share and standard error use that count, not the Future set's N`` () =
    let check = Check()
    // N = 1,000. The lower amount was decided after 100 Lives, 10 of them bankrupt: its share is 0.1 and its standard
    // error √(0.1 × 0.9 / 100) = 0.03 (over N it would be 0.01, or 0.0094868 with the share right).
    // Against 150 of 1,000 bankrupt (se √(0.15 × 0.85 / 1000) = 0.0112916): the difference's √(0.03² + 0.0112916²) =
    // 0.0320546, twice it 0.0641093 > 0.05, the rise: not named. Over N it would be named either way (0.14 against
    // 0.0234435, or 0.05 against 0.0294958).
    let withinNoise = WrongWay.wrongWaySteps [| pointAt 100.0 100 10 80; pointAt 200.0 1000 150 800 |]
    check.True($"named as if the early amount ran N Lives: {describeSteps withinNoise}", withinNoise.IsEmpty)
    // Against 200 of 1,000 (se 0.0126491): twice the difference's 0.0651153 < 0.1, so named, with the early amount's
    // share and standard error over its 100 Lives.
    let named = WrongWay.wrongWaySteps [| pointAt 100.0 100 10 80; pointAt 200.0 1000 200 800 |]
    check.Int(1, named.Length)
    checkStep
        check
        { share = WrongWay.BankruptcyShare
          lower = 100.0
          higher = 200.0
          lowerShare = 0.1
          lowerError = 0.03
          higherShare = 0.2
          higherError = sqrt (0.2 * 0.8 / 1000.0) }
        named.Head

[<Fact>]
let ``REQ-MC-12.14 grid amounts are compared only within one candidate, Assumption Set, correlation value and Future set, and each named step carries its candidate, set, correlation value and Future set`` () =
    let check = Check()
    // FiTest.run with stand-in Lives (FiTestStubs): candidates July and August 2030, Assumption Sets A (deciding) and B,
    // correlations −0.3 and 0.3, grid 0 to 300 by 100, N = 1,000. Every validation Life of August 2030, and of set A
    // under 0.3 at July 2030, is bankrupt at every amount; every other Life is fine, except set B's Total search under
    // 0.3 at July 2030, bankrupt from 300. So within each series every share is flat but in that one, whose bankruptcy
    // share rises from 0 at 200 (passed at Life 900) to 1 at 300 (failed at Life 101), its Stress-free share falling
    // from 1 to 0, every standard error 0. Compared across candidates, sets or correlation values (fine beside
    // bankrupt at one amount, or at adjacent amounts), steps would appear that are not there.
    let july = Stubs.m 2030 7
    let august = Stubs.m 2030 8
    let inputs = { Stubs.inputs [ july; august ] with assumptionSets = [ "A"; "B" ] }
    let outcome (request: LifeRequest) =
        if Stubs.isReplay request || not (Stubs.isFrom Validation request) then
            Stubs.fine
        elif request.candidate = august then
            Stubs.bankrupt
        elif request.scope.assumptionSet = "A" && request.scope.stockBondCorrelation = 0.3 then
            Stubs.bankrupt
        elif request.scope.assumptionSet = "B"
             && request.scope.variant = Baseline
             && request.scope.stockBondCorrelation = 0.3
             && request.scope.searchKind = TotalSearch
             && Stubs.testedAmount request >= 300.0 then
            Stubs.bankrupt
        else
            Stubs.fine
    let result, _ = Stubs.run inputs outcome
    let steps = WrongWay.wrongWayStepsOf result
    let describe (w: WrongWay.WrongWayAt) =
        $"{Month.toString w.candidate} {w.scope.assumptionSet} {w.scope.stockBondCorrelation} {w.scope.searchKind} {w.scope.variant} {w.futureSet}: {describeSteps [ w.step ]}"
    check.Int(2, steps.Length)
    for w in steps do
        check.True($"a step outside the one series: {describe w}", (w.candidate = july))
        check.True($"a step outside set B: {describe w}", (w.scope.assumptionSet = "B"))
        check.Near(0.3, w.scope.stockBondCorrelation)
        check.True($"a step outside the Total search's Baseline: {describe w}", (w.scope.searchKind = TotalSearch && w.scope.variant = Baseline))
        check.True($"a step not on the Validation set: {describe w}", (w.futureSet = Validation))
    let byShare (share: WrongWay.WrongWayShare) =
        steps |> List.tryFind (fun w -> w.step.share = share) |> Option.map _.step |> Option.defaultWith (fun () -> failwith $"no {share} step")
    checkStep
        check
        { share = WrongWay.BankruptcyShare
          lower = 200.0
          higher = 300.0
          lowerShare = 0.0
          lowerError = 0.0
          higherShare = 1.0
          higherError = 0.0 }
        (byShare WrongWay.BankruptcyShare)
    checkStep
        check
        { share = WrongWay.StressFreeShare
          lower = 200.0
          higher = 300.0
          lowerShare = 1.0
          lowerError = 0.0
          higherShare = 0.0
          higherError = 0.0 }
        (byShare WrongWay.StressFreeShare)

let private monotoneCandidate = m 2033 1
let private monotoneLives = 200
let private monotoneAmounts = [ 1000000.0..1000000.0..8000000.0 ]

[<Fact>]
let ``REQ-MC-12.14 on the invented exemplar, on a fixed candidate, Assumption Set, correlation value and Future set, no adjacent pair of grid amounts moves the bankruptcy share up or the Stress-free share down by more than two standard errors of the difference`` () =
    let p = prepared.Value
    let set = p.fiTestInputs.decidingAssumptionSet
    let correlation = p.fiTestInputs.firstCorrelation
    let records = projections set correlation monotoneLives
    let split = ProjectedSplit.compute monotoneCandidate records
    let points =
        monotoneAmounts
        |> List.map (fun amount ->
            let outcomes =
                inParallel [| 1..monotoneLives |] (retirement set correlation monotoneCandidate (totalPair split amount) (FromFutureSet Validation))
            sharesOf amount outcomes)
    let steps = wrongWaySteps points
    let shares =
        points
        |> List.map (fun s -> $"${s.amount:N0}: bankrupt {s.bankrupt:F3}, Stress-free {s.stressFree:F3}")
        |> String.concat "; "
    let named = String.concat " | " steps
    Assert.True(steps.IsEmpty, $"wrong-way steps on {set}, {correlation}, {Month.toString monotoneCandidate}: {named}. Shares: {shares}")

// ---------------------------------------------------------------------------------------------
// A household with ample money passes
// ---------------------------------------------------------------------------------------------

let private ampleCandidates = [ m 2030 7; m 2033 1; m 2037 1 ]
let private ampleLives = 100

type private Verdict =
    { set: string
      correlation: float
      candidate: Month.Month
      bankrupt: int
      stressFree: int
      thresholds: PassRule.Thresholds
      replaysFailed: Month.Month list
      outcomes: RetirementOutcome[] }

type private AmpleRun =
    { amount: float
      largestNeedShare: float
      splits: Map<string * Month.Month, ProjectedSplit.ProjectedSplit>
      verdicts: Verdict list }

let private ample =
    lazy
        (let p = prepared.Value
         let inputs = p.fiTestInputs
         let c = configuration p.household
         let correlations = [ inputs.firstCorrelation; inputs.secondCorrelation ]
         let sets = inputs.assumptionSets
         for set in sets do
             for correlation in correlations do
                 projections set correlation ampleLives |> ignore
         let splits =
             [ for set in sets do
                   let records = projections set inputs.firstCorrelation ampleLives
                   for candidate in ampleCandidates do
                       (set, candidate), ProjectedSplit.compute candidate records ]
             |> Map.ofList
         // The least multiple of $250,000 at which every Life's first-year need is at most 3% of its countable wealth (a
         // rescaled Life's countable wealth is the amount in its own dollars).
         let needs =
             [| for set in sets do
                    for correlation in correlations do
                        for candidate in ampleCandidates do
                            for n in 1..ampleLives do
                                set, correlation, candidate, n |]
             |> fun work -> inParallel work (fun (set, correlation, candidate, n) -> yearNeedToday (ownLife set correlation candidate n))
         let largestNeed = Array.max needs
         let amount = Math.Ceiling(largestNeed / 0.03 / 250000.0) * 250000.0
         let thresholds = PassRule.thresholds c.test.maxFailureRate c.test.minStressFreeShare ampleLives
         let history = p.marketHistory
         let verdicts =
             [ for set in sets do
                   for correlation in correlations do
                       for candidate in ampleCandidates do
                           let split = splits[(set, candidate)]
                           let pair = totalPair split amount
                           let outcomes = inParallel [| 1..ampleLives |] (retirement set correlation candidate pair (FromFutureSet Validation))
                           // The replays run under the first correlation value, from the median Life.
                           let windowEnd = Replay.windowEnd c.test.replays.minimumWindowYears inputs.horizonLastMonth candidate
                           let replaysFailed =
                               c.test.replays.startMonths
                               |> List.filter (Replay.qualifies history c.test.replays.minimumWindowYears inputs.horizonLastMonth candidate)
                               |> List.filter (fun start ->
                                   let o =
                                       runner.Value.runRetirement
                                           { scope = scopeOf set inputs.firstCorrelation
                                             source = Replay start
                                             n = split.medianLife
                                             candidate = candidate
                                             pair = pair
                                             stopAtWindowEnd = true }
                                       |> orFailMc
                                   not (Replay.passes c.test.fundedRatioMinimum windowEnd o))
                           { set = set
                             correlation = correlation
                             candidate = candidate
                             bankrupt = outcomes |> Array.filter (fun o -> o.bankruptcy.IsSome) |> Array.length
                             stressFree = outcomes |> Array.filter (fun o -> o.stressFree) |> Array.length
                             thresholds = thresholds
                             replaysFailed = replaysFailed
                             outcomes = outcomes } ]
         { amount = amount
           largestNeedShare = largestNeed / amount
           splits = splits
           verdicts = verdicts })

let private describeVerdict (v: Verdict) =
    let replays = v.replaysFailed |> List.map Month.toString |> String.concat ", "
    $"{v.set}, {v.correlation}, {Month.toString v.candidate}: bankrupt {v.bankrupt}/{v.thresholds.lives} (at most {v.thresholds.maxBankrupt}), Stress-free {v.stressFree} (at least {v.thresholds.minStressFree}), replays failed [{replays}]"

[<Fact>]
let ``REQ-MC-12.15 on the invented exemplar at a tested pair whose countable wealth is at least its first-year Net Need, grossed up by the withdrawal tax rate, divided by 3%, every candidate passes under every Assumption Set and both correlation values`` () =
    let a = ample.Value
    let p = prepared.Value
    Assert.True(a.largestNeedShare <= 0.03, $"the amount ${a.amount:N0} holds the largest first-year need at {a.largestNeedShare:P2}")
    Assert.Equal(p.fiTestInputs.assumptionSets.Length * 2 * ampleCandidates.Length, a.verdicts.Length)
    let failing =
        a.verdicts
        |> List.filter (fun v -> not (PassRule.passesCounts v.thresholds v.bankrupt v.stressFree) || not v.replaysFailed.IsEmpty)
    let described = failing |> List.map describeVerdict |> String.concat " | "
    Assert.True(failing.IsEmpty, $"at ${a.amount:N0} total, {failing.Length} of {a.verdicts.Length} fail: {described}")

[<Fact>]
let ``REQ-MC-12.15 on the invented exemplar at a tested pair whose countable wealth is at least its first-year Net Need, grossed up by the withdrawal tax rate, divided by 3%, every Forced Equity Sale of every Retirement Life falls in a month whose household cash, cash and bonds outside the HSA are exhausted`` () =
    let a = ample.Value
    let sales = a.verdicts |> List.sumBy (fun v -> v.outcomes |> Array.sumBy (fun o -> o.forcedEquitySales.Length))
    // Each sale's month is lived again to its end, Life by Life in order, and its cash and bond buckets read; the search
    // stops at the fifth sale not from exhausted buckets.
    let violations = ResizeArray<string>()
    for v in a.verdicts do
        let pair = totalPair a.splits[(v.set, v.candidate)] a.amount
        v.outcomes
        |> Array.iteri (fun i o ->
            if violations.Count < 5 && not o.forcedEquitySales.IsEmpty then
                let life = ownLife v.set v.correlation v.candidate (i + 1)
                let own = Life.runRetirement life.lifeInputs life.snapshot pair |> orFailMc
                Assert.Equal<ForcedEquitySale list>(o.forcedEquitySales, own.forcedEquitySales)
                for sale in o.forcedEquitySales do
                    if violations.Count < 5 then
                        let left = cashAndBondsAtEndOf life pair sale.month
                        if left > 1.0 then
                            violations.Add
                                $"{v.set}, {v.correlation}, {Month.toString v.candidate}, Life {i + 1}: a sale of {float sale.amount:F2} in {Month.toString sale.month} with {left:F2} still in the cash and bond buckets")
    let named = String.concat " | " violations
    Assert.True(violations.Count = 0, $"{sales} Forced Equity Sales at ${a.amount:N0}; not from exhausted buckets: {named}")

[<Fact>]
let ``REQ-MC-12.14 two grid amounts that are not neighbours are named when a share moves the wrong way between them by more than two standard errors of the difference, though every neighbouring pair moves within it`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.14 a pair's difference is the mean, over the Lives both amounts ran, of each Life's outcome at the higher amount less its outcome at the lower, and its standard error is the square root of the mean of their squares less the squared mean, over their count`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.14 a wrong-way move within two independent standard errors of the difference but beyond two paired standard errors is named`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.14 REQ-MC-12.6 a pair one of whose amounts was decided early is judged over Lives 1 to the smaller of the two Life counts, no Life beyond it counted`` () =
    Assert.Fail "placeholder: not yet written"

[<Fact>]
let ``REQ-MC-12.14 a pair in which either amount ran no Life is not judged and never named`` () =
    Assert.Fail "placeholder: not yet written"

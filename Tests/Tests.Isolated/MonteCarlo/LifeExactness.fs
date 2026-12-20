module Tests.Isolated.MonteCarlo.LifeExactness

open System
open System.Collections
open Microsoft.FSharp.Reflection
open Xunit
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.FutureGenerators
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Ui.InterfaceBridge.BoundaryConverters
open Tests.Isolated.MonteCarlo.WorkingLife

module Exemplar = Tests.Helpers.MonteCarloExemplar
module LS = Business.FinancialServices.MonteCarlo.LifeState
module Ctx = Business.FinancialServices.MonteCarlo.InitialState
module RM = Business.FinancialServices.MonteCarlo.RetirementMonth
module TS = Business.FinancialServices.MonteCarlo.TaxSettlement
module MS = Business.FinancialServices.MonteCarlo.MonthSequence
module AP = Business.FinancialServices.MonteCarlo.AnnualPlan

// The bits of a few exemplar Retirement Lives, guarded against any change to the simulation's arithmetic or its order
// (speed-pass.md in Architecture/MonteCarlo). Each Life is the exemplar household on a lognormal Future of the first
// Assumption Set (Validation stream), lived through WorkingLife.step to its Retirement Date, then to the Horizon (or
// bankruptcy) the way a Retirement Life is: the Retirement Date's month as growth, the Roth employer plan's rollover,
// the bucket arrangement, the year's plan and the rest of the month; each January as growth, the plan and the rest;
// every other month as MonthSequence.month. A plan that does not converge is unsettled, and the Life goes on with it.
//
// Each Life's result is hashed over the bits of every value it produces: every plan, every month's outcome and tax
// state, and the final state (a brokerage Sale's `holdings` echo of the state is left out; the state itself is
// hashed). The expected hash was recorded from the code before the speed pass (montecarlo-build @966bb2a), and
// re-recorded for the credit-cliff ruling (2026-12-19): Life 6's 2037 plan flip-flops (its expected credit positive on
// pass 3, zero on 4, positive on 5, zero on 6), so the credit is held at zero from pass 6, where before the iteration
// went on to a positive credit (speed-pass.md §6); and re-recorded for REQ-MC-9.14 (2026-12-20, third build): the tax
// on a planned withdrawal's excess and the RMD top-up is now withheld into household cash, so less is reinvested and
// the plan carries its withholding share (speed-pass.md §9); and re-recorded for the fourth build's rulings
// (2026-12-20): the plan carries its 59½–65 months and part, the turning-65 year split by months (Q4), the spousal
// benefit, earnings record, Funded Ratio healthcare and the rule of 55's Roth account changed by Q6, Q7, Q8 and Q11
// (speed-pass.md §10). A change that alters any bit of any result changes it; a change to
// what a Life produces on purpose must re-record it, saying why, in speed-pass.md.

// An order-sensitive hash of the bits of every value reachable from the ones added: records, unions, tuples,
// sequences, floats as their bit patterns.
type private BitsHash() =
    let mutable h = 1469598103934665603UL
    member private _.Mix(x: uint64) = h <- (h ^^^ x) * 1099511628211UL
    member this.Add(o: obj) =
        match o with
        | null -> this.Mix 0xABCDUL
        | :? float as f -> this.Mix(uint64 (BitConverter.DoubleToInt64Bits f))
        | :? int as i -> this.Mix(uint64 (int64 i))
        | :? int64 as i -> this.Mix(uint64 i)
        | :? bool as b -> this.Mix(if b then 3UL else 5UL)
        | :? string as s ->
            this.Mix(uint64 s.Length)
            for c in s do
                this.Mix(uint64 c)
        | _ ->
            let t = o.GetType()
            if t.IsGenericType && t.GetGenericTypeDefinition() = typedefof<Collections.Generic.KeyValuePair<_, _>> then
                this.Add(t.GetProperty("Key").GetValue o)
                this.Add(t.GetProperty("Value").GetValue o)
            elif FSharpType.IsRecord(t, true) then
                for p in FSharpType.GetRecordFields(t, true) do
                    if not (p.Name = "holdings" && t.Name = "Sale") then
                        this.Add(p.GetValue o)
            elif FSharpType.IsUnion(t, true) then
                let case, fields = FSharpValue.GetUnionFields(o, t, true)
                this.Mix(uint64 case.Tag)
                for f in fields do
                    this.Add f
            elif FSharpType.IsTuple t then
                for f in FSharpValue.GetTupleFields o do
                    this.Add f
            elif FSharpType.IsFunction t then
                this.Mix 0xF00UL
            else
                match o with
                | :? IEnumerable as e ->
                    let mutable n = 0
                    for x in e do
                        this.Add x
                        n <- n + 1
                    this.Mix(uint64 n)
                | _ -> this.Add(t.FullName + ":" + o.ToString())
    member _.Value = h

let private message (e: MonteCarloError) = (toAppError e).ToMessage()

type private Run =
    { ctx: Ctx.Context
      generator: LognormalGenerator
      path: DeterministicPath.DeterministicPath
      firstMonth: Month.Month
      months: int
      inflationAtAsOf: float }

let private run =
    lazy
        (let h = Exemplar.householdConfig () |> orFailApp
         let c = configuration h
         let ctx = Ctx.prepare h rules.Value settings.Value |> orFail
         let set = MonteCarloDataConverters.embeddedAssumptionSets () |> orFailApp |> AssumptionSet.sets |> List.head
         let first = firstMonth h
         let generator =
             LognormalGenerator.create
                 set
                 { firstMonth = first
                   asOfInflation = c.economy.inflationAtAsOf
                   stockBondCorrelation = -0.3
                   fatTailDegreesOfFreedom = None
                   parameterUncertainty = None }
             |> orFail
         { ctx = ctx
           generator = generator
           path = DeterministicPath.forAssumptionSet set c.economy.inflationAtAsOf |> orFail
           firstMonth = first
           months = Month.monthsFrom first ctx.runTables.lastMonth + 1
           inflationAtAsOf = c.economy.inflationAtAsOf })

// One Life on Future `index`, retiring at `retirementDate`: the hash of everything it produced.
let private liveOne (index: int) (retirementDate: Month.Month) : uint64 =
    let x = run.Value
    let ctx = x.ctx
    let hash = BitsHash()
    let add (o: obj) = hash.Add o
    let future = LognormalGenerator.generate Validation index x.months x.generator |> orFail
    let tables = FutureTables.build settings.Value rules.Value x.inflationAtAsOf future |> orFail
    let s = Ctx.create ctx tables.rulesYears[0] |> orFail
    let mutable m = x.firstMonth
    while m < retirementDate do
        WorkingLife.step ctx future tables m s |> orFail |> ignore
        m <- m |> Month.addMonths 1
    let lived =
        result {
            let! r = RM.prepare ctx future tables retirementDate RM.Payable false s
            let scratch = AP.scratchFor r s
            let plan month t = AP.make scratch r x.path month t s |> Result.map (fun solved -> add (box solved.plan); solved.plan)
            let t = TS.start ctx retirementDate s
            let _, grown = RM.growStep r retirementDate t s
            add (box (Rollover.rollRothEmployerPlan ctx s))
            let! targets = Buckets.arrangementTargets r grown
            let! room = AcaCap.roomBeforePlan r grown
            let placed = Buckets.arrange ctx retirementDate targets room s
            add (box placed)
            let grown = Buckets.recordPlacement placed grown
            let! first = plan retirementDate grown
            let! outcome, after = MS.afterGrowth true r retirementDate (AP.monthPlan first retirementDate) grown s
            add (box outcome)
            add (box after)
            let rec go (month: Month.Month) (current: AP.Plan) (t: TS.TaxState) (bankrupt: bool) =
                if bankrupt || month > ctx.runTables.lastMonth then
                    Ok month
                else
                    let lived =
                        if Month.monthOfYear month = 1 then
                            let _, grown = RM.growStep r month t s
                            plan month grown
                            |> Result.bind (fun p ->
                                MS.afterGrowth true r month (AP.monthPlan p month) grown s
                                |> Result.map (fun (o, t) -> p, o, t))
                        else
                            MS.month r month (AP.monthPlan current month) t s |> Result.map (fun (o, t) -> current, o, t)
                    match lived with
                    | Error e -> Error e
                    | Ok(p, o, t) ->
                        add (box o)
                        add (box t)
                        go (month |> Month.addMonths 1) p t o.funded.funded.bankrupt
            return! go (retirementDate |> Month.addMonths 1) first after outcome.funded.funded.bankrupt
        }
    match lived with
    | Ok ended -> add (box (Month.index ended))
    | Error e -> add (box (message e))
    add (box s.values)
    hash.Value

// Three Lives, each lived to the Horizon with every plan converged: Futures 4, 1 and 6, retiring in January 2031, July
// 2033 and June 2036 (every age band, the marketplace years and Medicare).
let private lives = [ 4, Month.create 2031 1; 1, Month.create 2033 7; 6, Month.create 2036 6 ]

let private combined (hashes: uint64 list) : uint64 =
    hashes |> List.fold (fun h x -> (h ^^^ x) * 1099511628211UL) 1469598103934665603UL

[<Fact>]
let ``REQ-MC-6.4 three exemplar Retirement Lives give the same bits lived one at a time and in parallel in reverse order, and the bits recorded before the speed pass`` () =
    let inOrder = lives |> List.map (fun (index, retirementDate) -> liveOne index retirementDate)
    let inParallel =
        lives
        |> List.rev
        |> Array.ofList
        |> Array.Parallel.map (fun (index, retirementDate) -> liveOne index retirementDate)
        |> Array.rev
        |> List.ofArray
    Assert.Equal<uint64 list>(inOrder, inParallel)
    Assert.Equal(0xB60598FDC49022ECUL, combined inOrder)

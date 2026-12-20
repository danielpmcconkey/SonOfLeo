module Tests.Isolated.MonteCarlo.AnnualPlan

open System
open Xunit
open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.AssumptionSet
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Tests.Isolated.MonteCarlo.WorkingLife

module Exemplar = Tests.Helpers.MonteCarloExemplar
module LS = Business.FinancialServices.MonteCarlo.LifeState
module Ctx = Business.FinancialServices.MonteCarlo.InitialState
module RM = Business.FinancialServices.MonteCarlo.RetirementMonth
module TS = Business.FinancialServices.MonteCarlo.TaxSettlement
module TY = Business.FinancialServices.MonteCarlo.TaxYear
module PV = Business.FinancialServices.MonteCarlo.PlanValues
module AP = Business.FinancialServices.MonteCarlo.AnnualPlan
module DP = Business.FinancialServices.MonteCarlo.DeterministicPath
module MS = Business.FinancialServices.MonteCarlo.MonthSequence
module F = Tests.Isolated.MonteCarlo.Funding
module RMT = Tests.Isolated.MonteCarlo.RetirementMonth

// The annual plan (slice 9): AnnualPlan.make on an invented state at a plan's start, on the exemplar household of
// RetirementMonth.fs's harness (the `plain` quiet configuration: no Floor, healthcare cost, rental or spouse income
// unless the test gives it; every holding emptied and the test's own money put in, cost basis equal to value). The
// Life's Future is zero in every series unless the test says otherwise (so the stock index stays at its Equity Peak),
// and the plan's path is `flat` (every expected value zero) unless the test is about the path. A plan's start state is
// taken as the state after that month's growth (and, in the Retirement Date's month, after the rollover and the
// arrangement). Expected figures are by hand beside each test, from the spec and MonteCarloRules.md, never from the
// code under test.
//
// Persons (REQ-MC-6.5, ages on a month's first day):
// - born 15 January 1970: 56 in January 2027, 57 from February; under 59½ all 2027.
// - born 10 March 1965: 61 to March 2027, 62 from April; between 59½ and 65 all 2027.
// - born 10 January 1961: 66 all 2027; on Medicare; claims Social Security at the exemplar's 70, in 2031.
// - born 10 June 1962: 64 to June 2027, 65 from July (59½–65 to June, from 65 after).
// - born 15 January 1968: 59½ on 15 July 2027, so between 59½ and 65 from August 2027.
// - the exemplar spouse, born 3 September 1978: 48 to September 2027, 49 from October; on the marketplace.
// - spouse born 20 December 1961: 65 all 2027 (attains it 19 December 2026), on Medicare; set to claim at 70 (2031).
// - The 1961 Persons have no earnings record and claim at 70, so no benefit falls in 2027 or the 2028 months a
//   December refill looks at; the RMD names are lived in 2038 by Persons born 15 January 1963 (75 in January 2038;
//   claims at the exemplar's 70, 2033) and 10 June 1963 (claims at 67, 2030). These choices were made when the rules
//   data's cost-of-living adjustments began in 2025 (s9-step9-concerns.md C-1); the data now holds them from 2000,
//   and the choices are kept, since none weakens what a test asserts.
// - spouse born 15 January 1963: 62 in 2025; claiming at 62 her benefit is paid from 2025.
// - spouse born 10 April 1964: 62 from April 2026; claiming at 62 the benefit starts May 2026 (§8.5).
//
// 2027 rules (MonteCarloRules.md): federal joint brackets 10% to 25,600 of taxable income, 12% to 104,050, 22% to
// 218,250, 24% to 416,650; standard deduction 33,200, plus 1,700 and the senior deduction 6,000 for each spouse 65 or
// older by year end, each 6,000 less 6% of MAGI over 150,000 (Taxes.fs); North Carolina 3.49% of AGI over 25,500,
// Social Security deducted. ACA: 2027 coverage uses the 2026 poverty guideline (two persons 21,640, three 27,320); no
// credit above 400%, so the credit cutoff is 86,560 and the cap, less the exemplar's 1,000 margin, 85,560; applicable
// percentages §9.2. The age curve §9.5 (48 1.635, 49 1.706, 56 2.333, 57 2.437, 61 2.810, 62 2.873, 64+ 3.000); a
// healthcare amount in today's dollars grows by 1.045^(k/12) k months after the as-of month (December 2026) when
// prices are flat. Exemplar policy: 1 year of cash, 4 of bonds, 15% tax rate on withdrawal, bracket fill to 12%.

// ---------------------------------------------------------------------------------------------
// Harness (also used by PlanFunding.fs and Buckets.fs)
// ---------------------------------------------------------------------------------------------

/// Assertions numbered in the order a test makes them. With MC_PERTURB=n in the environment the n-th assertion of every
/// test has its expected value perturbed, so each assertion is seen to fail (s9-seen-to-fail.md). Unset, it does
/// nothing.
type Check() =
    let perturbAt =
        match Environment.GetEnvironmentVariable "MC_PERTURB" with
        | null
        | "" -> 0
        | s -> int s
    let mutable n = 0
    let next () =
        n <- n + 1
        n = perturbAt
    member _.Near(expected: float, actual: float) =
        let e = if next () then expected + 1.0 else expected
        Assert.Equal(e, actual, 6)
    member _.Within(tolerance: float, expected: float, actual: float) =
        let e = if next () then expected + 10.0 * tolerance + 1.0 else expected
        Assert.InRange(actual, e - tolerance, e + tolerance)
    member _.Int(expected: int, actual: int) =
        let e = if next () then expected + 1 else expected
        Assert.Equal(e, actual)
    member _.True(message: string, condition: bool) =
        let c = if next () then not condition else condition
        Assert.True(c, message)

let usd (x: float) = x * 1.0<usd>

let flat: DP.DeterministicPath =
    { stock = 0.0
      bond = 0.0
      inflation = 0.0
      cash = 0.0
      stockYield = 0.0
      bondYield = 0.0 }

let under59 = F.bornJan1970
let middle = F.bornMar1965
let over65 = LocalDate(1961, 1, 10)
let turns65InJuly = LocalDate(1962, 6, 10)
let reaches59HalfInJuly = LocalDate(1968, 1, 15)
let spouseOver65 = LocalDate(1961, 12, 20)
let spouseClaiming62 = LocalDate(1964, 4, 10)
let spouseEligible2025 = LocalDate(1963, 1, 15)
let rmdPrimary = LocalDate(1963, 1, 15)
let rmdSpouse = LocalDate(1963, 6, 10)

let ira = F.acctRolloverIra
let plan401k = F.acct401k
let brokerage = F.acctBrokerage
let spouseIra = F.acctSpouseIra
let rothIra = F.acctRothIra
let hsaAccount = F.acctHsa

let noSpouseBenefit (c: Configuration) =
    { c with socialSecurity = { c.socialSecurity with spouse = { c.socialSecurity.spouse with earningsRecord = Map.empty } } }

/// The primary Person has no earnings record and so no benefit.
let noPrimaryBenefit (c: Configuration) =
    { c with socialSecurity = { c.socialSecurity with primary = { c.socialSecurity.primary with earningsRecord = Map.empty } } }

let claimAt70 (c: Configuration) =
    { c with
        socialSecurity =
            { c.socialSecurity with
                primary = { c.socialSecurity.primary with claimingAge = { years = 70; months = 0 } }
                spouse = { c.socialSecurity.spouse with claimingAge = { years = 70; months = 0 } } } }

let spouseClaimsAt62 (c: Configuration) =
    { c with
        socialSecurity =
            { c.socialSecurity with spouse = { c.socialSecurity.spouse with claimingAge = { years = 62; months = 0 } } } }

/// The spouse's configured earnings, each year's multiplied by the factor (a larger benefit for a factor above 1).
let spouseEarningsTimes (factor: float) (c: Configuration) =
    { c with
        socialSecurity =
            { c.socialSecurity with
                spouse =
                    { c.socialSecurity.spouse with earningsRecord = c.socialSecurity.spouse.earningsRecord |> Map.map (fun _ v -> v * factor) } } }

let bracketRate (rate: float) (c: Configuration) = { c with policy = { c.policy with bracketFillTopRate = rate } }

let benchmark (premium: float) (c: Configuration) = RMT.withHealthcare premium 0.0 c

let withRent (monthly: float) (c: Configuration) =
    { c with
        rental =
            Some
                { property = "Example Rental Duplex"
                  rent = [ { from = m 2026 1; monthly = usd monthly } ]
                  depreciationAssets = [] } }

let conversions (byYear: (int * float) list) (c: Configuration) =
    { c with policy = { c.policy with rothConversions = byYear |> List.map (fun (y, a) -> y, usd a) |> Map.ofList } }

/// The primary Person and spouse of the case.
let persons (primary: LocalDate) (spouse: LocalDate) = F.setup primary |> F.withSpouse spouse

/// Both 65 or older all 2027 and no one on the marketplace; the spouse has no benefit.
let retirees () = persons over65 spouseOver65 |> RMT.configure (noPrimaryBenefit >> noSpouseBenefit >> claimAt70)

/// Both 75 and 74 in 2038 and on Medicare, both paid their own benefits; RMDs due on the primary Person's accounts.
let retirees2038 () = persons rmdPrimary rmdSpouse

type Case =
    { fx: F.Fx
      future: Future
      r: RM.Retirement
      t: TS.TaxState }

/// Builds the household on the Future, lives the working months given (wages for the Retirement Date's year), puts
/// the test's money in (prior December 31 balances recorded with it) and starts the tax year at the Retirement Date.
let caseWorked (setup: F.Setup) (future: Future) (worked: Month.Month list) (retirementDate: Month.Month) (money: F.Fx -> unit) : Case =
    let fx = RMT.buildOn setup future
    RMT.work fx future worked |> ignore
    LS.setHouseholdCash 0.0<usd> fx.s
    money fx
    LS.recordDecember31Balances fx.s
    let r = RMT.retire fx future retirementDate false
    { fx = fx
      future = future
      r = r
      t = RMT.taxStart fx retirementDate }

let caseOn (setup: F.Setup) (future: Future) (retirementDate: Month.Month) (money: F.Fx -> unit) : Case =
    caseWorked setup future [] retirementDate money

let caseAt (setup: F.Setup) (retirementDate: Month.Month) (money: F.Fx -> unit) : Case =
    caseOn setup (RMT.zeroFuture ()) retirementDate money

let planAt (c: Case) (path: DP.DeterministicPath) (start: Month.Month) (t: TS.TaxState) : AP.Plan =
    AP.make (AP.scratchFor c.r c.fx.s) c.r path start t c.fx.s |> orFail |> _.plan

/// The plan at the Retirement Date on the flat path.
let planOf (c: Case) : AP.Plan = planAt c flat c.r.settings.retirementDate c.t

/// An invented tax state at a January after the Retirement Date: nothing yet earned in the year.
let januaryState (c: Case) (year: int) (personsAge65: int) : TS.TaxState =
    { c.t with
        year = year
        income = { TY.noIncome with personsAge65ByYearEnd = personsAge65 }
        retirementYearWages = None }

let withIncome (f: TY.TaxYearIncome -> TY.TaxYearIncome) (t: TS.TaxState) = { t with income = f t.income }

let w (p: AP.Plan) = float p.plannedWithdrawal

/// Lives the plan's months from its start (taken as already grown) to December, settling December, on the Life's
/// own Future. Returns each month's outcome and the next year's tax state.
let liveYear (c: Case) (p: AP.Plan) (t: TS.TaxState) : MS.MonthOutcome list * TS.TaxState =
    let first = p.start
    let months = [ 0 .. 12 - Month.monthOfYear first ] |> List.map (fun k -> first |> Month.addMonths k)
    months
    |> List.fold
        (fun (outcomes, t) month ->
            let outcome, next =
                if month = first then
                    MS.afterGrowth true c.r month (AP.monthPlan p month) t c.fx.s |> orFail
                else
                    MS.month c.r month (AP.monthPlan p month) t c.fx.s |> orFail
            outcomes @ [ outcome ], next)
        ([], t)

/// Social Security paid in each month given, by the Life's own schedule, read on a separate copy of the household.
let benefitsPaid (setup: F.Setup) (retirementDate: Month.Month) (months: Month.Month list) : float =
    let c = caseAt setup retirementDate ignore
    months
    |> List.sumBy (fun month ->
        let income = RM.income c.r month c.fx.s |> orFail
        float (income.primarySocialSecurity.paid + income.spouseSocialSecurity.paid))

// ----- Hand computations (MonteCarloRules.md, 2027) -----

/// Federal tax on 2027 joint taxable income, ordinary rates.
let federal2027 (taxable: float) =
    let edges = [| 0.0, 0.10; 25600.0, 0.12; 104050.0, 0.22; 218250.0, 0.24; 416650.0, 0.32; 529100.0, 0.35; 793650.0, 0.37 |]
    edges
    |> Array.mapi (fun i (start, rate) ->
        let top = if i + 1 < edges.Length then fst edges[i + 1] else Double.PositiveInfinity
        rate * max 0.0 (min taxable top - start))
    |> Array.sum

/// 2027 deductions for a joint return with `over65` spouses 65 or older, at the AGI given.
let deductions2027 (over65: int) (agi: float) =
    33200.0 + 1700.0 * float over65 + float over65 * max 0.0 (6000.0 - 0.06 * max 0.0 (agi - 150000.0))

/// Federal and North Carolina tax on 2027 ordinary income only (no Social Security, no preferential income).
let ordinaryTax2027 (over65: int) (agi: float) =
    federal2027 (max 0.0 (agi - deductions2027 over65 agi)) + 0.0349 * max 0.0 (agi - 25500.0)

/// The 2027 applicable percentage (§9.2) at an income-to-poverty ratio, as a fraction.
let applicable2027 (ratio: float) =
    let bands = [ 0.0, 1.33, 2.15, 2.15; 1.33, 1.5, 3.23, 4.30; 1.5, 2.0, 4.30, 6.78; 2.0, 2.5, 6.78, 8.66; 2.5, 3.0, 8.66, 10.22; 3.0, 4.0, 10.22, 10.22 ]
    let f, t, i, fi = bands |> List.find (fun (f, t, _, _) -> ratio >= f && ratio < t)
    (i + (fi - i) * (ratio - f) / (t - f)) / 100.0

let povertyTwo = 21640.0
let cap2027 = 85560.0

/// A healthcare amount in today's dollars k months after the as-of month, prices flat.
let growth (k: int) = Math.Pow(1.045, float k / 12.0)

/// The 2027 marketplace benchmark premiums of the months given (1 to 12), for the exemplar spouse and a primary Person
/// born 10 March 1965, on a configured age-21 premium.
let premiums1965 (age21: float) (months: int list) =
    months
    |> List.map (fun month ->
        let primary = if month <= 3 then 2.810 else 2.873
        let spouse = if month <= 9 then 1.635 else 1.706
        age21 * (primary + spouse) * growth month)

/// The same for a primary Person born 15 January 1970.
let premiums1970 (age21: float) (months: int list) =
    months
    |> List.map (fun month ->
        let primary = if month <= 1 then 2.333 else 2.437
        let spouse = if month <= 9 then 1.635 else 1.706
        age21 * (primary + spouse) * growth month)

/// The year's credit on monthly benchmark premiums at an ACA income and poverty line.
let credit (premiums: float list) (income: float) (poverty: float) =
    let contribution = applicable2027 (income / poverty) * income / 12.0
    premiums |> List.sumBy (fun p -> max 0.0 (p - contribution))

/// x such that x = f x, by iteration.
let fixedPoint (f: float -> float) (start: float) =
    let mutable x = start
    for _ in 1..500 do
        x <- f x
    x

/// The brokerage and household cash month by month on a path with no outflows, from the months after the plan's
/// first (k = 1 to 11): each class's income yield paid to household cash, household cash earning the cash return on
/// what it held before. Returns (qualified dividends, interest) over those months.
let projectedYields (path: DP.DeterministicPath) (stocks: float) (bonds: float) (cash: float) =
    let mutable s = stocks
    let mutable b = bonds
    let mutable c = cash
    let mutable dividends = 0.0
    let mutable interest = 0.0
    for _ in 1..11 do
        let d = s * path.stockYield
        let bi = b * path.bondYield
        let ci = c * path.cash
        s <- s * (1.0 + path.stock) - d
        b <- b * (1.0 + path.bond) - bi
        c <- c + ci + d + bi
        dividends <- dividends + d
        interest <- interest + bi + ci
    dividends, interest

// ----- Assumption Sets -----

let private exemplarSets =
    lazy
        (match Ui.InterfaceBridge.BoundaryConverters.MonteCarloDataConverters.embeddedAssumptionSets () with
         | Ok s -> s
         | Error e -> failwith (e.ToMessage()))

let private value (v: float) (convention: ReturnConvention option) : AssumptionValue =
    { value = v
      convention = convention
      filledFrom = None
      note = None }

/// An invented Assumption Set: stocks 6% geometric (volatility 16%, yield 2.4%), bonds 4% geometric (5%, 3.6%),
/// inflation 2.5%, real cash spread 1%.
let inventedSet () : AssumptionSet =
    let v = exemplarSets.Value |> AssumptionSet.tryFind "Vanguard" |> Option.get
    { v with
        name = "Invented"
        stocks =
            { expectedReturn = value 0.06 (Some Geometric)
              volatility = value 0.16 None
              incomeYield = value 0.024 None }
        bonds =
            { expectedReturn = value 0.04 (Some Geometric)
              volatility = value 0.05 None
              incomeYield = value 0.036 None }
        inflationRate = value 0.025 None
        realCashSpread = value 0.01 None }

let pathOf (set: AssumptionSet) = DP.forAssumptionSet set 0.027 |> orFail

// =============================================================================
// REQ-MC-9.2 — when a plan is made and what it covers
// =============================================================================

[<Fact>]
let ``REQ-MC-9.2 a plan is made in each January after the Retirement Date and in the Retirement Date's month, and in no other month`` () =
    let check = Check()
    // A Retirement Life (Rescale.fs's harness, not rescaled) retiring June 2027, the Roth IRA's 100,000 its money and a
    // fixed Floor of 1,000, lived to January 2029: plans are made in June 2027, January 2028 and January 2029 and in
    // none of the other 17 months, and each month's plan step comes after its growth.
    let c =
        Rescale.lifeCase
            (Rescale.lifeHousehold () |> RMT.configure (RMT.withFloor [ RMT.fixedLine "Example groceries" 1000.0 ]))
            (RMT.zeroFuture ())
            (m 2027 6)
            (fun fx ->
                F.put fx F.acctRothIra Stocks 100000.0
                F.putBasis fx F.acctRothIra 100000.0)
    let t = Rescale.traceWith (Rescale.inputsOf c (Some(m 2029 1))) c Unrescaled
    check.Int(20, t.months.Length)
    let planned = t.months |> List.filter (fun r -> r.plan.IsSome) |> List.map _.month
    check.True("plans in June 2027, January 2028 and January 2029 only", (planned = [ m 2027 6; m 2028 1; m 2029 1 ]))
    let withPlanStep = t.months |> List.filter (fun r -> r.steps |> List.contains Life.PlanStep) |> List.map _.month
    check.True("the plan step only in those months", (withPlanStep = [ m 2027 6; m 2028 1; m 2029 1 ]))
    for r in t.months do
        if r.plan.IsSome then
            check.True("growth before the plan", (List.findIndex ((=) Life.GrowthStep) r.steps < List.findIndex ((=) Life.PlanStep) r.steps))

// A primary Person between 59½ and 65 (born 10 March 1965), the exemplar spouse on the marketplace at no premium; a
// fixed Floor Line of 1,000 a month; 100,000 in the IRA. The band draws tax-deferred accounts first, so the planned
// withdrawal is the year's need: 1,000 for each projected month; no tax (well under the standard deductions).
let private floorThousand = RMT.configure (RMT.withFloor [ RMT.fixedLine "Example living" 1000.0 ])

[<Fact>]
let ``REQ-MC-9.2 the Retirement Date's month's plan covers the months from that month to December, that month included`` () =
    // Retirement Date May 2027: May to December, 8 months, 8,000 (7,000 without May, 12,000 with January to April).
    let check = Check()
    let c = caseAt (persons middle F.exemplarSpouseBorn |> floorThousand) (m 2027 5) (fun fx -> F.put fx ira Stocks 100000.0)
    let p = planOf c
    check.Int(8, p.months)
    check.Within(1.0, 8000.0, w p)

[<Fact>]
let ``REQ-MC-9.2 a January plan after the Retirement Date covers all twelve months of its year`` () =
    // The same household retired May 2027; its plan for January 2028: 12 months, 12,000.
    let check = Check()
    let c = caseAt (persons middle F.exemplarSpouseBorn |> floorThousand) (m 2027 5) (fun fx -> F.put fx ira Stocks 100000.0)
    let p = planAt c flat (m 2028 1) (januaryState c 2028 0)
    check.Int(12, p.months)
    check.Within(1.0, 12000.0, w p)

[<Fact>]
let ``REQ-MC-9.2 January's plan projects from the balances after January's growth, not from December's closing balances`` () =
    // Retired January 2027; 100,000 of brokerage stocks; the Life's Future and the path both pay a stock yield of 0.1%
    // a month and no price return. The Life grows January 2028 (its dividend 100 to household cash, the holding
    // 99,900), then plans. The projection grows February to December from 99,900: dividends
    // 99,900 × 0.001 × (1 + 0.999 + … + 0.999^10) = 99,900 × (1 − 0.999^11); with January's 100 the year's
    // qualified dividends are 100 + 99,900 × (1 − 0.999^11) = 1,193.4505. (Growing January again from the grown
    // balances, or from December's 100,000, would add about 100.)
    let check = Check()
    let future = { RMT.zeroFuture () with stockYield = 0.001 }
    let c = caseOn (persons under59 F.exemplarSpouseBorn) future (m 2027 1) (fun fx -> F.put fx brokerage Stocks 100000.0)
    let _, grown = RM.growStep c.r (m 2028 1) (januaryState c 2028 0) c.fx.s
    let p = planAt c { flat with stockYield = 0.001 } (m 2028 1) grown
    check.Near(100.0 + 99900.0 * (1.0 - Math.Pow(0.999, 11.0)), float p.projectedIncome.qualifiedDividends)

[<Fact>]
let ``REQ-MC-9.2 the plan's expected required outflows are the projected months' outflows plus each Lump Sum due in them at its scheduled amount`` () =
    // Retired January 2027; the Floor 1,000 a month and a Lump Sum of 5,000 (today's dollars, prices flat) from the
    // Portfolio in September 2027: 12,000 + 5,000 = 17,000 (no tax under the standard deductions). The plan's own
    // figure, and, between 59½ and 65, the planned withdrawal that funds them (those outflows less household cash).
    let check = Check()
    let setup =
        persons middle F.exemplarSpouseBorn
        |> floorThousand
        |> RMT.configure (RMT.withLumpSums [ RMT.lumpSum 5000.0 (m 2027 9) Portfolio ])
    let c = caseAt setup (m 2027 1) (fun fx -> F.put fx ira Stocks 100000.0)
    let p = planOf c
    check.Within(1.0, 17000.0, float p.expectedRequiredOutflows)
    check.Within(1.0, 17000.0, w p)

// =============================================================================
// REQ-MC-9.2 — the projection's path
// =============================================================================

[<Fact>]
let ``REQ-MC-9.2 the projection grows stocks and bonds each month by (1 + G)^(1/12) − 1 with G the Assumption Set's geometric expected return`` () =
    // The invented set: stocks G = 6%, bonds G = 4%. The path's monthly returns 1.06^(1/12) − 1 and 1.04^(1/12) − 1.
    // Projected from 100,000 of brokerage stocks at the set's 0.2% monthly yield: each month's dividend is the holding
    // times 0.002, the holding then growing by 1.06^(1/12) − 1 less the yield (projectedYields, by hand).
    let check = Check()
    let path = pathOf (inventedSet ())
    check.Near(Math.Pow(1.06, 1.0 / 12.0) - 1.0, path.stock)
    check.Near(Math.Pow(1.04, 1.0 / 12.0) - 1.0, path.bond)
    let c = caseAt (persons under59 F.exemplarSpouseBorn) (m 2027 1) (fun fx -> F.put fx brokerage Stocks 100000.0)
    let p = planAt c path (m 2027 1) c.t
    let dividends, _ = projectedYields { path with stock = Math.Pow(1.06, 1.0 / 12.0) - 1.0 } 100000.0 0.0 0.0
    check.Near(dividends, float p.projectedIncome.qualifiedDividends)

[<Fact>]
let ``REQ-MC-9.2 for an Assumption Set that gives an arithmetic expected return the projection grows by the geometric return converted from it`` () =
    // Stocks arithmetic A = 7%, volatility 16%: s² = ln(1 + 0.16² / 1.07²), the annual log mean ln(1.07) − s²/2
    // (REQ-MC-5.3), so G = 1.07 × e^(−s²/2) − 1 and the month's return e^((ln 1.07 − s²/2)/12) − 1 = (1 + G)^(1/12) − 1.
    let check = Check()
    let set = inventedSet ()
    let arithmetic = { set with stocks = { set.stocks with expectedReturn = value 0.07 (Some Arithmetic) } }
    let path = pathOf arithmetic
    let s2 = Math.Log(1.0 + 0.16 * 0.16 / (1.07 * 1.07))
    let monthly = Math.Exp((Math.Log 1.07 - s2 / 2.0) / 12.0) - 1.0
    check.Near(monthly, path.stock)
    let c = caseAt (persons under59 F.exemplarSpouseBorn) (m 2027 1) (fun fx -> F.put fx brokerage Stocks 100000.0)
    let p = planAt c path (m 2027 1) c.t
    let dividends, _ = projectedYields { path with stock = monthly } 100000.0 0.0 0.0
    check.Near(dividends, float p.projectedIncome.qualifiedDividends)

[<Fact>]
let ``REQ-MC-9.2 the projection's inflation and cash return are the Assumption Set's expected values as converted to monthly rates`` () =
    // Inflation 2.5% → i = 1.025^(1/12) − 1; cash = i + (1.01^(1/12) − 1) (REQ-MC-5.1, 5.3). Household cash 100,000
    // and a price-indexed Floor Line of 1,000 today. January (the plan's first month, already grown) charges 1,000;
    // month k after it charges 1,000 × (1 + i)^k and household cash first earns the cash return on what it held.
    let check = Check()
    let path = pathOf (inventedSet ())
    let i = Math.Pow(1.025, 1.0 / 12.0) - 1.0
    let cashRate = i + Math.Pow(1.01, 1.0 / 12.0) - 1.0
    check.Near(i, path.inflation)
    check.Near(cashRate, path.cash)
    let setup = persons under59 F.exemplarSpouseBorn |> RMT.configure (RMT.withFloor [ RMT.pricedLine "Example living" 1000.0 ])
    let c = caseAt setup (m 2027 1) (fun fx -> F.putCash fx 100000.0)
    let p = planAt c path (m 2027 1) c.t
    let mutable held = 100000.0 - 1000.0
    let mutable interest = 0.0
    for k in 1..11 do
        interest <- interest + held * cashRate
        held <- held * (1.0 + cashRate) - 1000.0 * Math.Pow(1.0 + i, float k)
    check.Near(interest, float p.projectedIncome.interest)

[<Fact>]
let ``REQ-MC-9.2 the projection's interest and dividends are at the Assumption Set's income yields`` () =
    // Yields 2.4% and 3.6% a year → 0.2% and 0.3% a month (REQ-MC-5.3). Brokerage stocks 100,000 and bonds 50,000:
    // dividends and interest by hand (projectedYields) at the set's returns, yields and cash return.
    let check = Check()
    let path = pathOf (inventedSet ())
    check.Near(0.002, path.stockYield)
    check.Near(0.003, path.bondYield)
    let c =
        caseAt (persons under59 F.exemplarSpouseBorn) (m 2027 1) (fun fx ->
            F.put fx brokerage Stocks 100000.0
            F.put fx brokerage Bonds 50000.0)
    let p = planAt c path (m 2027 1) c.t
    let byHand =
        { path with
            stock = Math.Pow(1.06, 1.0 / 12.0) - 1.0
            bond = Math.Pow(1.04, 1.0 / 12.0) - 1.0
            cash = Math.Pow(1.025, 1.0 / 12.0) - 1.0 + Math.Pow(1.01, 1.0 / 12.0) - 1.0
            stockYield = 0.002
            bondYield = 0.003 }
    let dividends, interest = projectedYields byHand 100000.0 50000.0 0.0
    check.Near(dividends, float p.projectedIncome.qualifiedDividends)
    check.Near(interest, float p.projectedIncome.interest)

/// A Future whose every month returns the figures given (a replay's history, or draws at other parameters).
let private futureReturning (stock: float) (bond: float) (cash: float) (inflation: float) (stockYield: float) : Future =
    let f = RMT.zeroFuture ()
    { f with
        stockTotal = Array.create f.months stock
        bondTotal = Array.create f.months bond
        cash = Array.create f.months cash
        inflation = Array.create f.months inflation
        stockYield = stockYield
        bondYield = stockYield }

[<Fact>]
let ``REQ-MC-9.2 in a historical replay the plan projects at the Assumption Set's expected returns, not the replayed returns`` () =
    // A replay whose history gives stocks +3% and bonds −1% every month. Brokerage stocks 100,000 at plan start: the
    // projected dividends are those of the set's 1.06^(1/12) − 1 (projectedYields), not of +3% a month.
    let check = Check()
    let path = pathOf (inventedSet ())
    let c = caseOn (persons under59 F.exemplarSpouseBorn) (futureReturning 0.03 -0.01 0.0 0.0 0.0) (m 2027 1) (fun fx -> F.put fx brokerage Stocks 100000.0)
    let p = planAt c path (m 2027 1) c.t
    let dividends, _ = projectedYields { path with stock = Math.Pow(1.06, 1.0 / 12.0) - 1.0; stockYield = 0.002 } 100000.0 0.0 0.0
    check.Near(dividends, float p.projectedIncome.qualifiedDividends)

[<Fact>]
let ``REQ-MC-9.2 in a historical replay the plan projects inflation, cash return and income yields at the Assumption Set's expected values, not the replayed ones`` () =
    // The replay's months: inflation 1%, cash 2%, yields 0.5% a month. Household cash 100,000 and brokerage stocks
    // 100,000 at plan start, no Floor: the projected dividends and interest are those of the set's path (cash
    // 1.025^(1/12) − 1 + 1.01^(1/12) − 1, stock yield 0.2%), not the replay's.
    let check = Check()
    let path = pathOf (inventedSet ())
    let c =
        caseOn (persons under59 F.exemplarSpouseBorn) (futureReturning 0.0 0.0 0.02 0.01 0.005) (m 2027 1) (fun fx ->
            F.putCash fx 100000.0
            F.put fx brokerage Stocks 100000.0)
    let p = planAt c path (m 2027 1) c.t
    let byHand =
        { path with
            stock = Math.Pow(1.06, 1.0 / 12.0) - 1.0
            cash = Math.Pow(1.025, 1.0 / 12.0) - 1.0 + Math.Pow(1.01, 1.0 / 12.0) - 1.0
            stockYield = 0.002 }
    let dividends, interest = projectedYields byHand 100000.0 0.0 100000.0
    check.Near(dividends, float p.projectedIncome.qualifiedDividends)
    check.Near(interest, float p.projectedIncome.interest)

[<Fact>]
let ``REQ-MC-9.2 under parameter uncertainty the plan projects at the set's expected returns, not the Future's drawn ones`` () =
    // A Future drawn at an uncertain stock return of 9% a year (1.09^(1/12) − 1 every month): the plan still projects
    // the set's 6% (projectedYields from 100,000 of brokerage stocks).
    let check = Check()
    let path = pathOf (inventedSet ())
    let drawn = Math.Pow(1.09, 1.0 / 12.0) - 1.0
    let c = caseOn (persons under59 F.exemplarSpouseBorn) (futureReturning drawn 0.0 0.0 0.0 0.0) (m 2027 1) (fun fx -> F.put fx brokerage Stocks 100000.0)
    let p = planAt c path (m 2027 1) c.t
    let dividends, _ = projectedYields { path with stock = Math.Pow(1.06, 1.0 / 12.0) - 1.0; stockYield = 0.002 } 100000.0 0.0 0.0
    check.Near(dividends, float p.projectedIncome.qualifiedDividends)

[<Fact>]
let ``REQ-MC-9.2 two Futures with the same balances at the plan's start but different past and drawn returns make the same plan`` () =
    // Between 59½ and 65; Floor 2,000 a month; IRA 200,000 and brokerage stocks 50,000 at plan start, on the invented
    // set's path. Future A is zero; Future B's December 2026 and January 2027 return stocks −10%, bonds +2%, cash 1%,
    // and its later months stocks +5%, bonds −3% (prices flat in both). The plans' values are equal.
    let check = Check()
    let setup = persons middle F.exemplarSpouseBorn |> RMT.configure (RMT.withFloor [ RMT.fixedLine "Example living" 2000.0 ])
    let money (fx: F.Fx) =
        F.put fx ira Stocks 200000.0
        F.put fx brokerage Stocks 50000.0
    let path = pathOf (inventedSet ())
    let a = caseAt setup (m 2027 1) money
    let futureB = RMT.zeroFuture ()
    for i in 0 .. futureB.months - 1 do
        futureB.stockTotal[i] <- if i <= 1 then -0.10 else 0.05
        futureB.bondTotal[i] <- if i <= 1 then 0.02 else -0.03
        futureB.cash[i] <- if i <= 1 then 0.01 else 0.0
    let b = caseOn setup futureB (m 2027 1) money
    let pa = planAt a path (m 2027 1) a.t
    let pb = planAt b path (m 2027 1) b.t
    check.Near(float pa.plannedWithdrawal, float pb.plannedWithdrawal)
    check.Near(float pa.taxEstimate, float pb.taxEstimate)
    check.Near(float pa.expectedCredit, float pb.expectedCredit)
    check.Near(float pa.projectedIncome.qualifiedDividends, float pb.projectedIncome.qualifiedDividends)

[<Fact>]
let ``REQ-MC-9.2 Social Security, rent and Floor Lines enter the projection at their scheduled amounts for the year's remaining months`` () =
    // Between 59½ and 65; the spouse (born 10 April 1964) claims at 62 and is paid all 2027; rent 1,000 a month; Floor
    // 2,500 a month. Projected rent 12,000; projected benefits the twelve months' scheduled benefits B (read from the
    // Life's own schedule); the planned withdrawal the Floor less rent and benefits, 30,000 − 12,000 − B (no tax:
    // provisional income under 32,000 and AGI under both standard deductions).
    let check = Check()
    let setup =
        persons middle spouseClaiming62
        |> RMT.configure (spouseClaimsAt62 >> withRent 1000.0 >> RMT.withFloor [ RMT.fixedLine "Example living" 2500.0 ])
    let c = caseAt setup (m 2027 1) (fun fx -> F.put fx ira Stocks 300000.0)
    let benefits = benefitsPaid setup (m 2027 1) (monthsOf 2027)
    check.True("the spouse is paid a benefit in 2027", benefits > 0.0)
    let p = planOf c
    check.Near(12000.0, float p.projectedIncome.rent)
    check.Near(benefits, float p.projectedIncome.socialSecurityBenefits)
    check.Within(1.0, 30000.0 - 12000.0 - benefits, w p)

[<Fact>]
let ``REQ-MC-9.2 a projected month whose outflow no source can fund leaves it unfunded, the projection continues to December, and the Life is not made bankrupt`` () =
    // Under 59½; Floor 5,000 a month; household cash 10,000 and nothing else, so March onward cannot be funded. The
    // spouse (claiming at 62) is paid every month: the projection reaches December with the twelve months' benefits
    // in its income. The plan is made (no error) and the Life's own household cash is still 10,000.
    let check = Check()
    let setup =
        persons under59 spouseClaiming62
        |> RMT.configure (spouseClaimsAt62 >> RMT.withFloor [ RMT.fixedLine "Example living" 5000.0 ])
    let c = caseAt setup (m 2027 1) (fun fx -> F.putCash fx 10000.0)
    let benefits = benefitsPaid setup (m 2027 1) (monthsOf 2027)
    let p = planOf c
    check.Int(12, p.projectedMonths)
    check.Near(benefits, float p.projectedIncome.socialSecurityBenefits)
    check.Near(10000.0, RMT.cash c.fx)

/// 2038 rules on the zero Future (no inflation): chained values are the 2027 values × 0.998^11 (the 0.2-point chained
/// gap) rounded down to $50 (MonteCarloRules.md conventions, REQ-MC-4.3): standard deduction 32,450, 1,650 for each
/// spouse 65 or older, no senior deduction (zero from 2029); 10% to 25,000, 12% to 101,750, 22% to 213,450, 24% to
/// 407,550; North Carolina 2.99% (2033 on) over 25,500.
let federal2038 (taxable: float) =
    let edges = [| 0.0, 0.10; 25000.0, 0.12; 101750.0, 0.22; 213450.0, 0.24; 407550.0, 0.32 |]
    edges
    |> Array.mapi (fun i (start, rate) ->
        let top = if i + 1 < edges.Length then fst edges[i + 1] else Double.PositiveInfinity
        rate * max 0.0 (min taxable top - start))
    |> Array.sum

[<Fact>]
let ``REQ-MC-9.2 the plan's projected income and tax estimate include each RMD due in the year's remaining months at its required amount`` () =
    // January 2038: the primary Person (born 15 January 1963) reaches 75, the RMD age for 1963; his IRA's prior
    // December 31 balance 2,460,000: RMD 2,460,000 / 24.6 = 100,000. The bracket fill configured to the 10% bracket's
    // top (at most 25,000 + 35,750 = 60,750) is less, so the plan takes the RMD. Both are paid Social Security in 2038
    // (B, from the Life's schedule). Tax on the RMD: provisional income 100,000 + B/2, taxable benefit
    // min(0.85B, 0.85 × (provisional − 44,000) + min(B/2, 6,000)); federal on 100,000 + that − 35,750 (32,450 +
    // 2 × 1,650); NC 2.99% × (100,000 − 25,500) = 2,227.55 (Social Security deducted).
    let check = Check()
    let setup = retirees2038 () |> RMT.configure (bracketRate 0.10)
    let c = caseAt setup (m 2027 1) (fun fx -> F.put fx ira Stocks 2460000.0)
    let p = planAt c flat (m 2038 1) (januaryState c 2038 2)
    let b = benefitsPaid setup (m 2027 1) (monthsOf 2038)
    check.True("both are paid a benefit in 2038", b > 0.0)
    let provisional = 100000.0 + b / 2.0
    let taxable = min (0.85 * b) (0.85 * max 0.0 (provisional - 44000.0) + min (b / 2.0) 6000.0)
    let expectedTax = federal2038 (100000.0 + taxable - 35750.0) + 0.0299 * (100000.0 - 25500.0)
    check.Within(1.0, 100000.0, float p.requiredMinimumDistributions)
    check.Within(1.0, 100000.0, float p.projectedIncome.taxDeferredDistributions)
    check.Within(1.0, expectedTax, float p.taxEstimate)

[<Fact>]
let ``REQ-MC-9.2 the plan's projected income and tax estimate include the year's scheduled Roth conversion at its full amount`` () =
    // Under 59½; the conversion parameter names 2027 at 50,000; IRA 100,000. Tax on 50,000 ordinary: taxable 16,800
    // → 1,680; NC 3.49% × 24,500 = 855.05; 2,535.05.
    let check = Check()
    let setup = persons under59 F.exemplarSpouseBorn |> RMT.configure (conversions [ 2027, 50000.0 ])
    let c = caseAt setup (m 2027 1) (fun fx -> F.put fx ira Stocks 100000.0)
    let p = planOf c
    check.Near(50000.0, float p.rothConversion)
    check.Near(50000.0, float p.projectedIncome.rothConversions)
    check.Within(1.0, 2535.05, float p.taxEstimate)

// =============================================================================
// REQ-MC-9.2 — age bands
// =============================================================================

[<Fact>]
let ``REQ-MC-9.2 with the primary Person under 59½ and the spouse over 65, the plan takes no planned tax-deferred withdrawal`` () =
    // Primary 57, spouse 69 (no benefit) with her IRA 500,000; Floor 2,000 a month; brokerage 100,000.
    let check = Check()
    let setup = persons under59 spouseOver65 |> RMT.configure (noSpouseBenefit >> claimAt70 >> RMT.withFloor [ RMT.fixedLine "Example living" 2000.0 ])
    let c =
        caseAt setup (m 2027 1) (fun fx ->
            F.put fx spouseIra Stocks 500000.0
            F.put fx brokerage Stocks 100000.0)
    check.Near(0.0, w (planOf c))

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-6.5 in the year the primary Person reaches 59½, the planned withdrawal is taken in equal monthly parts over the months from 59½ and none in the months before`` () =
    // Born 15 January 1968: 59½ on 15 July 2027, so the band draws tax-deferred accounts first from August. Floor
    // 1,000 a month: the need of August to December, 5,000, in parts of 1,000 from August; 0 in January to July.
    let check = Check()
    let setup = persons reaches59HalfInJuly F.exemplarSpouseBorn |> floorThousand
    let c =
        caseAt setup (m 2027 1) (fun fx ->
            F.put fx ira Stocks 100000.0
            F.put fx brokerage Stocks 100000.0)
    let p = planOf c
    check.Within(1.0, 5000.0, w p)
    for month in 1..12 do
        let part = float (AP.valuesFor p (m 2027 month) c.t).plannedWithdrawal
        check.Within(0.2, (if month >= 8 then 1000.0 else 0.0), part)

/// Retired June 2027; the primary Person born 10 June 1962 (June between 59½ and 65, July to December from 65; on
/// Medicare from June, so no one is on the marketplace in the year's months from the Retirement Date); the spouse 69
/// with no benefit.
let private turning65 (floor: float) (lump: float) =
    persons turns65InJuly spouseOver65
    |> RMT.configure (
        noPrimaryBenefit
        >> noSpouseBenefit
        >> claimAt70
        >> RMT.withFloor [ RMT.fixedLine "Example living" floor ]
        >> RMT.withLumpSums [ RMT.lumpSum lump (m 2027 6) Portfolio ]
    )

/// The year's 59½–65 and from-65 parts of a plan's planned withdrawal.
let parts (p: AP.Plan) = float (AP.middlePartOf p), w p - float (AP.middlePartOf p)

/// Retired January 2027; the primary Person born 10 June 1962 (59½–65 January to June, from 65 July to December; on
/// the marketplace to May, on Medicare from June); the exemplar spouse on the marketplace all year, so the year is a
/// marketplace year and the ACA room is 85,560. No benchmark premium is configured; the Floor is the test's.
let private turning65OnMarketplace (floor: float) =
    persons turns65InJuly F.exemplarSpouseBorn
    |> RMT.configure (noPrimaryBenefit >> RMT.withFloor [ RMT.fixedLine "Example living" floor ])

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.7 in the year the primary Person reaches 65 on the marketplace, a 59½-to-65 share of the need above the ACA room gives a 59½-to-65 part of exactly the room and a from-65 part of zero`` () =
    // Floor 20,000 a month: the year's need is over 240,000, so the 59½-to-65 share (6 of 12 months) is over 120,000,
    // above the room 85,560. The 59½-to-65 part is the room; nothing is left for the from-65 part.
    let check = Check()
    let c = caseAt (turning65OnMarketplace 20000.0) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    let p = planOf c
    let middle, fromSixtyFive = parts p
    check.True($"the 59½-to-65 share of the need ({float p.expectedRequiredOutflows / 2.0}) is above the room", float p.expectedRequiredOutflows / 2.0 > cap2027)
    check.Within(1.0, cap2027, middle)
    check.Within(1.0, 0.0, fromSixtyFive)

// =============================================================================
// REQ-MC-9.2 — solving
// =============================================================================

// Between 59½ and 65 below the cap: the primary Person born 10 March 1965 and the exemplar spouse on the marketplace,
// the age-21 benchmark premium 420; Floor 3,000 a month; IRA 300,000 and brokerage 300,000. The year's premiums P
// (premiums1965) all exceed the monthly contribution, so the credit is ΣP − a(W)·W and the net premiums a(W)·W.
// The planned withdrawal funds the year: W = 36,000 + a(W)·W + tax(W), with ACA income W (no other income); solved
// by hand.
let private belowCap (age21: float) (floor: float) =
    persons middle F.exemplarSpouseBorn
    |> RMT.configure (benchmark age21 >> RMT.withFloor [ RMT.fixedLine "Example living" floor ])

let private belowCapMoney (fx: F.Fx) =
    F.put fx ira Stocks 300000.0
    F.put fx brokerage Stocks 300000.0

let private solvedBelowCap (floor: float) =
    fixedPoint (fun x -> 12.0 * floor + applicable2027 (x / povertyTwo) * x + ordinaryTax2027 0 x) 40000.0

[<Fact>]
let ``REQ-MC-9.2 the solved plan's tax estimate is within $1 of the tax on its planned income, the planned withdrawal included`` () =
    // At the cap (Floor 10,000): W = 85,560; tax on 85,560: taxable 52,360 → 2,560 + 12% × 26,760 = 5,771.20; NC
    // 3.49% × 60,060 = 2,096.094; 7,867.294.
    let check = Check()
    let c = caseAt (belowCap 0.0 10000.0) (m 2027 1) belowCapMoney
    let p = planOf c
    check.Within(1.0, cap2027, w p)
    check.Within(1.0, 7867.294, float p.taxEstimate)

[<Fact>]
let ``REQ-MC-9.2 the solved plan's expected credit is within $1 of the credit on its planned ACA income, the planned withdrawal included`` () =
    // The plan's ACA income X is its projected year's: the planned withdrawal and any month's unplanned draw (the
    // premiums grow month by month while the parts are equal, so later months draw a little beyond their part). The
    // expected credit is the credit at X by hand: ΣP − a(X)·X.
    let check = Check()
    let c = caseAt (belowCap 420.0 3000.0) (m 2027 1) belowCapMoney
    let p = planOf c
    let x = float p.projectedTax.acaIncome
    check.True("the planned withdrawal is in the ACA income", x >= w p && w p > 30000.0)
    check.Within(1.0, credit (premiums1965 420.0 [ 1..12 ]) x povertyTwo, float p.expectedCredit)

[<Fact>]
let ``REQ-MC-9.2 between 59½ and 65 the solved planned withdrawal funds the projected outflows, the tax estimate and the credit-reduced premium included, within $1`` () =
    // W = the Floor 36,000 + the premiums ΣP less the plan's expected credit + the plan's tax estimate, and the tax
    // estimate is the tax by hand on the projected year's ordinary income (about 39,500 against the hand solution
    // 39,436.38 with W alone as income: the months' unplanned draws add to it).
    let check = Check()
    let c = caseAt (belowCap 420.0 3000.0) (m 2027 1) belowCapMoney
    let p = planOf c
    let premiums = premiums1965 420.0 [ 1..12 ] |> List.sum
    check.Within(1.0, ordinaryTax2027 0 (float p.projectedIncome.taxDeferredDistributions), float p.taxEstimate)
    check.Within(1.0, 36000.0 + premiums - float p.expectedCredit + float p.taxEstimate, w p)
    check.Within(100.0, solvedBelowCap 3000.0, w p)

[<Fact>]
let ``REQ-MC-9.2 the first iteration starts from a zero planned withdrawal, a zero tax estimate and a zero expected credit`` () =
    // A plan whose solution is no withdrawal, no tax and no credit (under 59½, nothing to fund, no income) converges on
    // its first iteration only if the iteration starts there: one pass, every value 0.
    let check = Check()
    let c = caseAt (persons under59 F.exemplarSpouseBorn) (m 2027 1) ignore
    let p = planOf c
    check.Int(1, p.iterations)
    check.Near(0.0, w p)
    check.Near(0.0, float p.taxEstimate)
    check.Near(0.0, float p.expectedCredit)

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.7 in a year whose outflows put its ACA income just under the credit cutoff with the credit and over it without, the plan converges on the smaller credit`` () =
    // The ACA-cliff case (build plan, slice 9; design I-9). Between 59½ and 65, both on the marketplace, benchmark
    // 420, Floor 5,750 a month, only the IRA (the brokerage and Roth empty, so outflows the cap cannot hold back are drawn
    // from it beyond the cap). Two years are self-consistent: with the credit, ACA income I = 69,000 + ΣP − credit(I) +
    // tax(I), solved by hand at about 85,629, above the cap and under the cutoff 86,560; without it, I = 69,000 + ΣP +
    // tax(I), about 102,800, over the cutoff. From no credit the plan reaches the smaller credit: none, its projected
    // ACA income the second.
    let check = Check()
    let premiums = premiums1965 420.0 [ 1..12 ]
    let withCredit = fixedPoint (fun x -> 69000.0 + List.sum premiums - credit premiums x povertyTwo + ordinaryTax2027 0 x) 70000.0
    let withoutCredit = fixedPoint (fun x -> 69000.0 + List.sum premiums + ordinaryTax2027 0 x) 90000.0
    let c = caseAt (belowCap 420.0 5750.0) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    let p = planOf c
    check.True("with the credit the year sits between the cap and the cutoff", withCredit > cap2027 && withCredit < 86560.0)
    check.Near(0.0, float p.expectedCredit)
    check.Within(2.0, withoutCredit, float p.projectedTax.acaIncome)

// The stopping rule through AnnualPlan.solve with an injected step (slice 9 ruling 1): the step is a script of
// (planned withdrawal, tax estimate, expected credit) by pass, counting its calls. The start is a real plan's record
// with every solved value zero.
let private scriptedStart () : AP.Plan =
    let c = caseAt (persons under59 F.exemplarSpouseBorn) (m 2027 1) ignore
    { planOf c with
        plannedWithdrawal = usd 0.0
        taxEstimate = usd 0.0
        expectedCredit = usd 0.0
        iterations = 0 }

let private scripted (values: int -> float * float * float) =
    let mutable calls = 0
    let step (plan: AP.Plan) =
        calls <- calls + 1
        let w, t, x = values calls
        Ok { plan with plannedWithdrawal = usd w; taxEstimate = usd t; expectedCredit = usd x }
    step, (fun () -> calls)

[<Fact>]
let ``REQ-MC-9.2 the iteration stops at the first pass in which none of tax estimate, planned withdrawal and expected credit changes by $1 or more`` () =
    // Pass 1: (1,000, 100, 50). Pass 2: the withdrawal moves 0.50 and the credit 0.90, but the tax estimate exactly
    // $1.00: not converged. Pass 3: each moves less than $1 (0.99, 0.50, 0.99): the plan is pass 3's, and no fourth pass
    // is made.
    let check = Check()
    let passes = [| 1000.0, 100.0, 50.0; 1000.5, 101.0, 50.9; 1001.49, 101.5, 51.89; 2000.0, 200.0, 100.0 |]
    let step, calls = scripted (fun k -> passes[k - 1])
    let p = AP.solve step (scriptedStart ()) |> orFail |> _.plan
    check.Int(3, p.iterations)
    check.Int(3, calls ())
    check.Near(1001.49, w p)
    check.Near(101.5, float p.taxEstimate)
    check.Near(51.89, float p.expectedCredit)

[<Fact>]
let ``REQ-MC-9.2 a plan not converged after 100 iterations does not fail the Run: it is unsettled, and no 101st iteration is made`` () =
    // The withdrawal rises by $2 every pass: after the 100th pass the solve gives an unsettled plan, and makes no 101st
    // pass.
    let check = Check()
    let step, calls = scripted (fun k -> 2.0 * float k, 0.0, 0.0)
    let solved = AP.solve step (scriptedStart ()) |> orFail
    check.True("the plan is unsettled", not solved.settled)
    check.Int(100, calls ())

[<Fact>]
let ``REQ-MC-9.2 an unsettled plan is, among its last 20 iterations, the one with the smallest expected credit`` () =
    // Pass k solves (2k, 100, 1,000 + 10 × |k − 90|): the withdrawal moves $2 a pass, so no pass converges. Among passes
    // 81 to 100 the smallest credit is pass 90's, 1,000: the plan is pass 90's (180, 100, 1,000).
    let check = Check()
    let step, _ = scripted (fun k -> 2.0 * float k, 100.0, 1000.0 + 10.0 * float (abs (k - 90)))
    let solved = AP.solve step (scriptedStart ()) |> orFail
    check.True("the plan is unsettled", not solved.settled)
    check.Int(90, solved.plan.iterations)
    check.Near(180.0, w solved.plan)
    check.Near(1000.0, float solved.plan.expectedCredit)

[<Fact>]
let ``REQ-MC-9.2 among an unsettled plan's last 20 iterations with the smallest expected credit, it takes the largest tax estimate, then the largest planned withdrawal`` () =
    // Every pass solves the credit 500 and the withdrawal 2k (no pass converges). The tax estimate is 800 + k, except
    // passes 85 and 95, 1,000. Passes 81 to 100 tie on the credit; the largest tax estimate, 1,000, is passes 85's and
    // 95's; of those the larger withdrawal is pass 95's, 190. Pass 100 has the largest withdrawal (200) but a smaller tax
    // estimate (900), and is not taken.
    let check = Check()
    let tax (k: int) = if k = 85 || k = 95 then 1000.0 else 800.0 + float k
    let step, _ = scripted (fun k -> 2.0 * float k, tax k, 500.0)
    let solved = AP.solve step (scriptedStart ()) |> orFail
    check.True("the plan is unsettled", not solved.settled)
    check.Int(95, solved.plan.iterations)
    check.Near(190.0, w solved.plan)
    check.Near(1000.0, float solved.plan.taxEstimate)
    check.Near(500.0, float solved.plan.expectedCredit)

[<Fact>]
let ``REQ-MC-9.2 an iteration before an unsettled plan's last 20 is not taken, even with a smaller expected credit`` () =
    // Pass k solves (2k, 100, 1,000 + k), except pass 80, whose credit is 10. Pass 80 is not among the last 20 (81 to
    // 100): the plan is pass 81's, the smallest credit among those, 1,081.
    let check = Check()
    let step, _ = scripted (fun k -> 2.0 * float k, 100.0, (if k = 80 then 10.0 else 1000.0 + float k))
    let solved = AP.solve step (scriptedStart ()) |> orFail
    check.True("the plan is unsettled", not solved.settled)
    check.Int(81, solved.plan.iterations)
    check.Near(1081.0, float solved.plan.expectedCredit)

[<Fact>]
let ``REQ-MC-9.2 an unsettled plan with an iteration whose tax estimate is not a number fails, naming the tax estimate, instead of choosing that iteration`` () =
    // Pass k solves (2k, 100, 1,000 + k), except pass 95, whose tax estimate is NaN. A NaN would sort before every
    // number and be chosen; the solve refuses it instead.
    let step, _ = scripted (fun k -> 2.0 * float k, (if k = 95 then nan else 100.0), 1000.0 + float k)
    match AP.solve step (scriptedStart ()) with
    | Error(PlanIterateNotANumber item) -> Assert.Equal("tax estimate", item)
    | other -> failwith $"expected PlanIterateNotANumber, got {other}"

[<Fact>]
let ``REQ-MC-9.2 a plan that converges on its 100th iteration is settled`` () =
    // The withdrawal rises by $2 a pass to the 99th and pass 100 repeats pass 99's values: converged on the 100th pass.
    let check = Check()
    let step, _ = scripted (fun k -> 2.0 * float (min k 99), 0.0, 0.0)
    let solved = AP.solve step (scriptedStart ()) |> orFail
    check.True("the plan is settled", solved.settled)
    check.Int(100, solved.plan.iterations)

[<Fact>]
let ``REQ-MC-9.2 a plan that converges on its 100th iteration does not fail the Run`` () =
    // The withdrawal rises by $2 a pass to the 99th and pass 100 repeats pass 99's values: converged on the 100th pass.
    let check = Check()
    let step, calls = scripted (fun k -> 2.0 * float (min k 99), 0.0, 0.0)
    let p = AP.solve step (scriptedStart ()) |> orFail |> _.plan
    check.Int(100, p.iterations)
    check.Int(100, calls ())
    check.Near(198.0, w p)

// A script that also records the expected credit each pass was given (the plan the step projects under).
let private scriptedSeeing (values: int -> float * float * float) =
    let given = ResizeArray<float>()
    let step (plan: AP.Plan) =
        given.Add(float plan.expectedCredit)
        let w, t, x = values given.Count
        Ok { plan with plannedWithdrawal = usd w; taxEstimate = usd t; expectedCredit = usd x }
    step, given

[<Fact>]
let ``REQ-MC-9.2 when the expected credit comes out zero after being positive for the second time, it stays zero and the plan converges with no expected credit`` () =
    // The step behaves as a year at the credit's lower limit: projected under no credit it solves (withdrawal, tax,
    // credit) = (0, 100, 5,000); under a credit, (0, 0, 0). Pass 1 (given 0): (0, 100, 5,000). Pass 2 (given 5,000):
    // (0, 0, 0), the first drop to zero, not held. Pass 3 (given 0): (0, 100, 5,000). Pass 4 (given 5,000): (0, 0, 0),
    // the second drop: the credit is held at zero from here. Pass 5 (given 0): the step solves 5,000, held: (0, 100, 0),
    // the tax moved 100. Pass 6 (given 0): (0, 100, 0), nothing moved: converged on pass 6 with no expected credit and
    // the tax of the year without it. Unheld, the passes would alternate and never converge.
    let check = Check()
    let given = ResizeArray<float>()
    let step (plan: AP.Plan) =
        given.Add(float plan.expectedCredit)
        let credited = plan.expectedCredit > usd 0.0
        Ok
            { plan with
                plannedWithdrawal = usd 0.0
                taxEstimate = usd (if credited then 0.0 else 100.0)
                expectedCredit = usd (if credited then 0.0 else 5000.0) }
    let p = AP.solve step (scriptedStart ()) |> orFail |> _.plan
    check.Int(6, p.iterations)
    check.Near(0.0, float p.expectedCredit)
    check.Near(100.0, float p.taxEstimate)
    check.True("passes 3 and 4 are given the credit again, passes 5 and 6 none", List.ofSeq given = [ 0.0; 5000.0; 0.0; 5000.0; 0.0; 0.0 ])

[<Fact>]
let ``REQ-MC-9.2 an expected credit that is zero in one iteration and positive again in the rest is not held at zero`` () =
    // (withdrawal, tax, credit) by pass: (0, 100, 5,000), (0, 100, 0), (0, 100, 4,000), (0, 100, 4,000.50). Pass 2's
    // zero after a positive credit is the only drop; passes 3 and 4 are positive again. Pass 4 moves nothing by $1: the
    // plan is pass 4's with its credit 4,000.50, each pass given the credit the one before solved.
    let check = Check()
    let passes = [| 0.0, 100.0, 5000.0; 0.0, 100.0, 0.0; 0.0, 100.0, 4000.0; 0.0, 100.0, 4000.5; 0.0, 100.0, 0.0 |]
    let step, given = scriptedSeeing (fun k -> passes[k - 1])
    let p = AP.solve step (scriptedStart ()) |> orFail |> _.plan
    check.Int(4, p.iterations)
    check.Near(4000.5, float p.expectedCredit)
    check.True("each pass is given the credit the one before solved", List.ofSeq given = [ 0.0; 5000.0; 0.0; 4000.0 ])

[<Fact>]
let ``REQ-MC-9.2 a plan whose credit is positive in every iteration is not held at zero`` () =
    // The credit falls from 5,000 to 0.50 (positive, under $1, not zero) and then 0.90: (0, 100, 5,000), (0, 100,
    // 0.50), (0, 100, 0.90). Pass 3 moves nothing by $1: the plan is pass 3's with its credit 0.90, each pass given the
    // credit the one before solved.
    let check = Check()
    let passes = [| 0.0, 100.0, 5000.0; 0.0, 100.0, 0.5; 0.0, 100.0, 0.9; 0.0, 100.0, 0.0 |]
    let step, given = scriptedSeeing (fun k -> passes[k - 1])
    let p = AP.solve step (scriptedStart ()) |> orFail |> _.plan
    check.Int(3, p.iterations)
    check.Near(0.9, float p.expectedCredit)
    check.True("each pass is given the credit the one before solved", List.ofSeq given = [ 0.0; 5000.0; 0.5 ])

// Before 59½ at the credit's lower limit: the primary Person born 15 January 1970 and the exemplar spouse on the
// marketplace, benchmark 420 (premiums1970); Floor 1,000 a month; the year funded from a brokerage of 200,000 in stocks
// with no cost basis, so every dollar sold is a long-term gain and ACA income is the year's sales. The planned
// withdrawal is 0 (before 59½). Without the credit the sales are I = 12,000 + ΣP + tax(I): ΣP about 21,000, so I about
// 33,200, over the lower limit 138% × 21,640 = 29,863.20 (North Carolina expanded Medicaid), and the credit there is
// about 20,000. With that credit the sales fall to about 13,000, at or below the limit: no credit. No fixed point; held
// at zero once it falls to zero, the plan is the year without the credit: I solved by hand, its tax North Carolina's
// 3.49% over 25,500 (federal: taxable income under 1,000, all long-term gain at 0%).
let private atLowerLimit () =
    persons under59 F.exemplarSpouseBorn
    |> RMT.configure (benchmark 420.0 >> RMT.withFloor [ RMT.fixedLine "Example living" 1000.0 ])

let private gainOnlyBrokerage (fx: F.Fx) =
    F.put fx ira Stocks 300000.0
    F.put fx brokerage Stocks 200000.0
    LS.setSlotBasis (Ctx.positionSlot fx.ctx (F.idx fx brokerage) Stocks) (usd 0.0) fx.s

[<Fact>]
let ``REQ-MC-9.2 a year whose income crosses the lower credit limit back and forth converges instead of failing the Run`` () =
    let check = Check()
    let premiums = premiums1970 420.0 [ 1..12 ]
    let withoutCredit = fixedPoint (fun x -> 12000.0 + List.sum premiums + 0.0349 * max 0.0 (x - 25500.0)) 30000.0
    let creditThere = credit premiums withoutCredit povertyTwo
    let withCredit = 12000.0 + List.sum premiums - creditThere
    check.True("without the credit the year is over the lower limit, with it at or under", withoutCredit > 1.38 * povertyTwo && withCredit <= 1.38 * povertyTwo)
    let c = caseAt (atLowerLimit ()) (m 2027 1) gainOnlyBrokerage
    match AP.make (AP.scratchFor c.r c.fx.s) c.r flat (m 2027 1) c.t c.fx.s with
    | Error e -> Assert.Fail $"The plan failed: {(e :> App.Utility.IAppError.IAppError).ToMessage()}"
    | Ok { plan = p; settled = settled } ->
        check.True("the plan settled", settled)
        check.Near(0.0, float p.expectedCredit)
        check.Within(1.0, withoutCredit, float p.projectedTax.acaIncome)
        check.Within(1.0, 0.0349 * (withoutCredit - 25500.0), float p.taxEstimate)

[<Fact>]
let ``REQ-MC-9.2 a plan whose withdrawal and tax estimate swing about their fixed point without settling is relaxed after 64 passes and converges on it`` () =
    // The step solves the withdrawal 300 less the withdrawal it was given and the tax 200 less the tax it was given, no
    // credit: its fixed point is (150, 100), but from none the passes alternate (300, 200), (0, 0), ... Each pass starts
    // from the step's own values (no pace) through pass 64, given (0, 0), (300, 200), ..., (300, 200). Pass 64 is not
    // converged, so pass 65 starts halfway between pass 64's start (300, 200) and its step (0, 0): (150, 100), and its
    // step solves (150, 100). Converged on pass 65 at the fixed point of the undamped step.
    let check = Check()
    let given = ResizeArray<float * float>()
    let step (plan: AP.Plan) =
        given.Add((float plan.plannedWithdrawal, float plan.taxEstimate))
        Ok
            { plan with
                plannedWithdrawal = usd 300.0 - plan.plannedWithdrawal
                taxEstimate = usd 200.0 - plan.taxEstimate
                expectedCredit = usd 0.0 }
    let p = AP.solvePaced AP.unpaced AP.relaxedFrom AP.fullyRelaxedFrom step (scriptedStart ()) |> orFail |> _.plan
    check.Int(65, p.iterations)
    check.Near(150.0, w p)
    check.Near(100.0, float p.taxEstimate)
    check.True(
        "passes 1 to 64 are given the step's own values, pass 65 the halfway ones",
        List.ofSeq given = [ for k in 1..64 -> if k % 2 = 1 then 0.0, 0.0 else 300.0, 200.0 ] @ [ 150.0, 100.0 ]
    )

[<Fact>]
let ``REQ-MC-9.2 a plan whose swing is carried by the income it still plans is relaxed in every value it carries after 80 passes and converges on its fixed point`` () =
    // The step reads only the income still planned, a (every month's the same), as the projection's rooms do: it solves
    // the withdrawal 300 − a and the income still planned 300 − a, no tax and no credit. The fixed point is (150, 150);
    // from none the passes alternate, a = 0, 300, ... Relaxing the withdrawal alone (passes 65 to 80) leaves a's swing,
    // so through pass 80 each pass is given a = 0 on odd passes and 300 on even ones. Pass 81 starts halfway in every
    // carried value, a = 150; its step solves (150, 150), and the passes after go to the withdrawal's fixed point by the
    // secant factor of the last two passes (pass 82 starts at 120, pass 83 at 150). Converged on pass 83 at (150, 150).
    let check = Check()
    let start = scriptedStart ()
    let start = { start with acaStillPlanned = Array.zeroCreate start.acaStillPlanned.Length }
    let given = ResizeArray<float>()
    let step (plan: AP.Plan) =
        let a = plan.acaStillPlanned[0]
        given.Add(float a)
        Ok
            { plan with
                plannedWithdrawal = usd 300.0 - a
                taxEstimate = usd 0.0
                expectedCredit = usd 0.0
                acaStillPlanned = Array.create plan.acaStillPlanned.Length (usd 300.0 - a) }
    let solved = AP.solvePaced AP.unpaced AP.relaxedFrom AP.fullyRelaxedFrom step start |> orFail
    check.True("the plan is settled", solved.settled)
    check.Int(83, solved.plan.iterations)
    check.Near(150.0, w solved.plan)
    check.True("every month's income still planned is 150", solved.plan.acaStillPlanned |> Array.forall (fun a -> abs (float a - 150.0) < 1e-6))
    check.True(
        "passes 1 to 80 are given the step's own income still planned, passes 81 to 83 the relaxed 150",
        List.ofSeq given = [ for k in 1..80 -> if k % 2 = 1 then 0.0 else 300.0 ] @ [ 150.0; 150.0; 150.0 ]
    )

[<Fact>]
let ``REQ-MC-9.2 after 80 passes a plan that drifts slowly toward its fixed point is carried to it by the secant factor of its last two passes`` () =
    // The step solves the withdrawal 0.95 × the one given + 50 (fixed point 1,000), no tax and no credit: from none each
    // pass closes 5% of the gap, and after pass 64 the halfway relaxation 2.5%. Pass 80 (its start about 973.7) still
    // moves, so pass 81 starts halfway to its step (about 974.3); from pass 82 the factor is the secant's, 1 / (1 − 0.95) = 20, which
    // puts the start at the fixed point. Converged on pass 82 at 1,000 (without the late relaxation the iteration
    // converges on pass 91, at 981.06).
    let check = Check()
    let given = ResizeArray<float>()
    let step (plan: AP.Plan) =
        given.Add(w plan)
        Ok
            { plan with
                plannedWithdrawal = 0.95 * plan.plannedWithdrawal + usd 50.0
                taxEstimate = usd 0.0
                expectedCredit = usd 0.0 }
    let solved = AP.solvePaced AP.unpaced AP.relaxedFrom AP.fullyRelaxedFrom step (scriptedStart ()) |> orFail
    check.True("the plan is settled", solved.settled)
    check.Int(82, solved.plan.iterations)
    check.Within(1e-6, 1000.0, w solved.plan)
    check.Within(1e-6, 1000.0, given[81])

// =============================================================================
// REQ-MC-9.5, 9.6 — from 65
// =============================================================================

[<Fact>]
let ``REQ-MC-9.5 from 65 the planned withdrawal brings the year's projected ordinary taxable income to the top of the configured bracket, even where it exceeds the outflows`` () =
    // Both 65 or older, retired January 2027; the bracket fill configured to the 10% bracket: 25,600 + 48,600 = 74,200,
    // far above the year's outflows (Floor 12,000, Medicare premiums and the tax 4,259.63).
    let check = Check()
    let c = caseAt (retirees () |> floorThousand |> RMT.configure (bracketRate 0.10)) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    let p = planOf c
    check.Within(1.0, 74200.0, w p)
    check.Within(1.0, 25600.0, float p.projectedTax.result.ordinaryTaxableIncome)

[<Fact>]
let ``REQ-MC-9.5 with no bracket configured, the bracket fill reaches the top of that year's 12% bracket`` () =
    // The exemplar configuration read without policy.bracketFillTopRate: the default, the 12% bracket. Both 65 or older:
    // X = 170,650 / 1.12 = 152,366.07 (as in the turning-65 name).
    let check = Check()
    let root = Text.Json.Nodes.JsonNode.Parse(Exemplar.json ())
    root["policy"].AsObject().Remove("bracketFillTopRate") |> ignore
    match Ui.InterfaceBridge.BoundaryConverters.MonteCarloHouseholdConverters.readHouseholdConfiguration (root.ToJsonString()) with
    | Error e -> Assert.Fail $"A configuration with no bracket configured is refused: {e.ToMessage()}"
    | Ok read ->
        let c = caseAt (retirees () |> floorThousand |> RMT.configure (bracketRate read.policy.bracketFillTopRate)) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
        check.Within(1.0, 170650.0 / 1.12, w (planOf c))

[<Fact>]
let ``REQ-MC-9.5 a configured 22% bracket plans a larger withdrawal than the default, filling to that bracket's top`` () =
    // Ordinary taxable income 218,250: at X > 250,000 the senior deductions are gone, so X = 218,250 + 36,600 = 254,850
    // (more than the default's 152,366.07).
    let check = Check()
    let c = caseAt (retirees () |> floorThousand |> RMT.configure (bracketRate 0.22)) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    check.Within(1.0, 254850.0, w (planOf c))

[<Fact>]
let ``REQ-MC-9.5 taxable Social Security counts toward the bracket fill, so a larger taxable benefit plans a smaller withdrawal by the same amount`` () =
    // January 2029, both 65 or older and on Medicare (no marketplace, so no ACA cap). The primary Person has no
    // benefit; the spouse, born 15 January 1963 and claiming at 62, is paid her own benefit all 2029 (B a year from
    // the Life's schedule), on her configured record and on that record doubled. Far above the adjusted base, 85% of
    // each benefit is taxable, so W + 0.85B is the same fill X both times: W1 − W2 = 0.85 (B2 − B1).
    let check = Check()
    let setupOf factor =
        persons over65 spouseEligible2025 |> floorThousand |> RMT.configure (noPrimaryBenefit >> spouseClaimsAt62 >> spouseEarningsTimes factor)
    let planned factor =
        let c = caseAt (setupOf factor) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
        w (planAt c flat (m 2029 1) (januaryState c 2029 2)), benefitsPaid (setupOf factor) (m 2027 1) (monthsOf 2029)
    let w1, b1 = planned 1.0
    let w2, b2 = planned 2.0
    check.True("the doubled record pays the larger benefit", b2 > b1 && b1 > 0.0)
    check.True("the plan fills above the benefit", w1 > 50000.0)
    check.Within(1.0, w1 - 0.85 * (b2 - b1), w2)

[<Fact>]
let ``REQ-MC-9.5 qualified dividends and long-term gains do not count toward the bracket fill: adding them leaves the planned withdrawal unchanged`` () =
    // Both 65 or older, the fill to the 10% bracket (74,200; AGI stays under 150,000, so no senior deduction is phased
    // out). Adding 500,000 of brokerage stocks yielding 0.2% a month and 10,000 of long-term gains already realised in
    // the year leaves the planned withdrawal 74,200.
    let check = Check()
    let setup = retirees () |> floorThousand |> RMT.configure (bracketRate 0.10)
    let plain = caseAt setup (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    let more =
        caseAt setup (m 2027 1) (fun fx ->
            F.put fx ira Stocks 1000000.0
            F.put fx brokerage Stocks 500000.0)
    let withGains = more.t |> withIncome (fun i -> { i with longTermGains = usd 10000.0 })
    let p = planAt more { flat with stockYield = 0.002 } (m 2027 1) withGains
    check.Within(1.0, 74200.0, w (planOf plain))
    check.True("the projection has qualified dividends", float p.projectedIncome.qualifiedDividends > 10000.0)
    check.Within(1.0, 74200.0, w p)

/// Both 65 or older with ordinary income of 200,000 already in the year (interest), well over the 12% bracket's top
/// without any tax-deferred withdrawal.
let private overTheTop (money: F.Fx -> unit) =
    let c = caseAt (retirees () |> floorThousand) (m 2027 1) money
    c, c.t |> withIncome (fun i -> { i with interest = usd 200000.0 })

[<Fact>]
let ``REQ-MC-9.6 from 65, when ordinary taxable income without any tax-deferred withdrawal already exceeds the bracket top, the plan takes the RMDs and nothing beyond`` () =
    // January 2038 (the primary Person 75), 200,000 of interest already in the year; his IRA's prior December 31
    // balance 246,000: RMD 10,000.
    let check = Check()
    let c = caseAt (retirees2038 () |> floorThousand) (m 2027 1) (fun fx -> F.put fx ira Stocks 246000.0)
    let t = januaryState c 2038 2 |> withIncome (fun i -> { i with interest = usd 200000.0 })
    check.Within(1.0, 10000.0, w (planAt c flat (m 2038 1) t))

[<Fact>]
let ``REQ-MC-9.6 from 65, when ordinary taxable income without any tax-deferred withdrawal exceeds the bracket top and no RMD is due, the plan takes no tax-deferred withdrawal`` () =
    let check = Check()
    let c, t = overTheTop (fun fx -> F.put fx ira Stocks 500000.0)
    check.Near(0.0, w (planAt c flat (m 2027 1) t))

[<Fact>]
let ``REQ-MC-9.6 in a year that planned no tax-deferred withdrawal, a month no other source can fund is still funded from tax-deferred accounts`` () =
    // The plan takes nothing (no RMD due); household cash, brokerage and Roth are empty; January's outflows (Floor
    // 1,000, Medicare premiums, the instalment) are all drawn from the IRA, nothing unfunded.
    let check = Check()
    let c, t = overTheTop (fun fx -> F.put fx ira Stocks 500000.0)
    let p = planAt c flat (m 2027 1) t
    check.Near(0.0, w p)
    let outcome, _ = MS.afterGrowth true c.r (m 2027 1) (AP.monthPlan p (m 2027 1)) t c.fx.s |> orFail
    check.Near(float outcome.funded.outflows.total, float outcome.funded.funded.taxDeferredDistributions)
    check.Near(0.0, float outcome.funded.funded.unfunded)

// =============================================================================
// REQ-MC-9.7 — the ACA cap
// =============================================================================

[<Fact>]
let ``REQ-MC-9.7 between 59½ and 65 in a marketplace year, the planned withdrawal stops where ACA income reaches the credit cutoff less the configured margin, though the outflows need more`` () =
    // Floor 10,000 a month (a need over 120,000): W = 85,560.
    let check = Check()
    let c = caseAt (belowCap 0.0 10000.0) (m 2027 1) belowCapMoney
    check.Within(1.0, cap2027, w (planOf c))

[<Fact>]
let ``REQ-MC-9.7 ACA income planned exactly at the credit cutoff less the margin keeps the year's credit`` () =
    // At the cap with the benchmark 420: the year lived as planned (the Life's Future is the plan's flat path) ends
    // with ACA income 85,560 and a settled credit of ΣP − 10.22% × 85,560 (85,560 / 21,640 = 3.95: the 300–400% band).
    let check = Check()
    let c = caseAt (belowCap 420.0 10000.0) (m 2027 1) belowCapMoney
    let p = planOf c
    check.Within(1.0, cap2027, w p)
    let outcomes, _ = liveYear c p c.t
    let settled = (List.last outcomes).settlement.Value
    check.Within(1.0, cap2027, float settled.actual.acaIncome)
    check.Within(1.0, credit (premiums1965 420.0 [ 1..12 ]) cap2027 povertyTwo, float settled.actual.credit)

[<Fact>]
let ``REQ-MC-9.7 non-taxable Social Security counts in the ACA income the cap limits, so at the cap a larger benefit plans a smaller withdrawal by the whole benefit, not only its taxable part`` () =
    // At the cap (Floor 10,000); the spouse (born 10 April 1964) claims at 62, paid all 2027, on her record and on it
    // doubled. ACA income is W plus every benefit dollar, taxable or not: W = 85,560 − B.
    let check = Check()
    let setupOf factor =
        persons middle spouseClaiming62
        |> RMT.configure (spouseClaimsAt62 >> spouseEarningsTimes factor >> RMT.withFloor [ RMT.fixedLine "Example living" 10000.0 ])
    let planned factor =
        let c = caseAt (setupOf factor) (m 2027 1) belowCapMoney
        w (planOf c), benefitsPaid (setupOf factor) (m 2027 1) (monthsOf 2027)
    let w1, b1 = planned 1.0
    let w2, b2 = planned 2.0
    check.True("the doubled record pays the larger benefit", b2 > b1 && b1 > 0.0)
    check.Within(1.0, cap2027 - b1, w1)
    check.Within(1.0, cap2027 - b2, w2)

[<Fact>]
let ``REQ-MC-9.7 in a year only the spouse is on the marketplace, the planned withdrawal stops where ACA income reaches the credit cutoff less the configured margin`` () =
    // Primary 66 on Medicare, the exemplar spouse on the marketplace; 10,000 of interest already in the year. The
    // bracket fill (104,050 + 40,900 − 10,000 = 134,950) is cut where ACA income reaches 85,560: W = 75,560.
    let check = Check()
    let c = caseAt (persons over65 F.exemplarSpouseBorn |> RMT.configure noPrimaryBenefit |> floorThousand) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    let t = c.t |> withIncome (fun i -> { i with interest = usd 10000.0 })
    check.Within(1.0, cap2027 - 10000.0, w (planAt c flat (m 2027 1) t))

[<Fact>]
let ``REQ-MC-9.7 in a year neither Person is on the marketplace, the planned withdrawal passes the credit cutoff less the configured margin to fund the band's need in full`` () =
    // Both 65 or older: from 65 the band's planned withdrawal is the bracket fill, 152,366.07, past 85,560.
    let check = Check()
    let c = caseAt (retirees () |> floorThousand) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    check.Within(1.0, 170650.0 / 1.12, w (planOf c))

[<Fact>]
let ``REQ-MC-9.7 from 65 in a year the younger spouse is still on the marketplace, the bracket fill is cut to the ACA room`` () =
    // Primary 66, the exemplar spouse on the marketplace: the fill 144,950 cut to 85,560.
    let check = Check()
    let c = caseAt (persons over65 F.exemplarSpouseBorn |> RMT.configure noPrimaryBenefit |> floorThousand) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    check.Within(1.0, cap2027, w (planOf c))

[<Fact>]
let ``REQ-MC-9.7 REQ-MC-7.10 in the Retirement Date's year, wages below the cutoff count toward the ACA income the cap limits`` () =
    // Worked December 2026 to June 2027 at 120,000 a year (wages 60,000), retired July; Floor 10,000 a month: W = 85,560 −
    // 60,000 = 25,560.
    let check = Check()
    let c =
        caseWorked (belowCap 0.0 10000.0) (RMT.zeroFuture ()) (RMT.monthsBetween (m 2026 12) (m 2027 6)) (m 2027 7) belowCapMoney
    check.Near(60000.0, float c.t.income.wages)
    check.Within(1.0, cap2027 - 60000.0, w (planOf c))

[<Fact>]
let ``REQ-MC-9.7 REQ-MC-7.10 in the Retirement Date's year whose wages alone exceed the credit cutoff there is no cap, and the planned withdrawal is the band's need in full`` () =
    // Worked December 2026 to September (2027 wages 90,000 > 86,560), retired October; Floor 20,000 a month. W funds October to
    // December's 60,000 and the instalments of the year's tax less the tax on the wages alone:
    // W = 60,000 + T(90,000 + W) − T(90,000), solved by hand.
    let check = Check()
    let c =
        caseWorked (belowCap 0.0 20000.0) (RMT.zeroFuture ()) (RMT.monthsBetween (m 2026 12) (m 2027 9)) (m 2027 10) belowCapMoney
    let expected = fixedPoint (fun x -> 60000.0 + ordinaryTax2027 0 (90000.0 + x) - ordinaryTax2027 0 90000.0) 60000.0
    check.Near(90000.0, float c.t.income.wages)
    check.Within(1.0, expected, w (planOf c))

[<Fact>]
let ``REQ-MC-9.7 REQ-MC-10.3 between 59½ and 65 in a marketplace year, the arrangement's realised gains reduce the planned tax-deferred withdrawal by the same amount`` () =
    // Floor 10,000 a month: targets cash 138,000 and bonds 552,000 (120,000 × 1.15, 1 and 4 years). The IRA (650,000)
    // holds 650,000 of them; the brokerage sells all its stocks (40,000, basis 20,000) for the other 40,000, realising
    // 20,000 of long-term gain within the room 85,560. The first plan: W = 85,560 − 20,000 = 65,560.
    let check = Check()
    let c =
        caseAt (belowCap 0.0 10000.0) (m 2027 1) (fun fx ->
            F.put fx ira Stocks 650000.0
            F.put fx brokerage Stocks 40000.0
            RMT.setBasis fx brokerage Stocks 20000.0)
    let targets = Buckets.arrangementTargets c.r c.t |> orFail
    let room = AcaCap.roomBeforePlan c.r c.t |> orFail
    let placed = Buckets.arrange c.fx.ctx (m 2027 1) targets room c.fx.s
    let t = Buckets.recordPlacement placed c.t
    check.Near(20000.0, float t.income.longTermGains)
    check.Within(1.0, cap2027 - 20000.0, w (planAt c flat (m 2027 1) t))

// =============================================================================
// REQ-MC-8.6 — healthcare does not steer the plan
// =============================================================================

[<Fact>]
let ``REQ-MC-8.6 from 65 the bracket fill is taken in full even where it lifts the year's Medicare income into a higher surcharge tier`` () =
    // Both 65 or older, the fill to the 24% bracket: 416,650 + 36,600 = 453,250, the year's Medicare income (AGI) far
    // over the first surcharge threshold 224,000.
    let check = Check()
    let c = caseAt (retirees () |> floorThousand |> RMT.configure (bracketRate 0.24)) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    let p = planOf c
    check.Within(1.0, 453250.0, w p)
    check.Within(1.0, 453250.0, float p.projectedTax.medicareIncome)

[<Fact>]
let ``REQ-MC-8.6 between 59½ and 65, below the ACA cap, tax-deferred accounts fund outflows before the brokerage even where brokerage funding would leave a larger credit`` () =
    // Below the cap (Floor 3,000, benchmark 420): January is funded from the planned part, the IRA drawn W/12, nothing
    // sold in the brokerage.
    let check = Check()
    let c = caseAt (belowCap 420.0 3000.0) (m 2027 1) belowCapMoney
    let p = planOf c
    let outcome, _ = MS.afterGrowth true c.r (m 2027 1) (AP.monthPlan p (m 2027 1)) c.t c.fx.s |> orFail
    check.Within(0.01, w p / 12.0, float outcome.funded.funded.taxDeferredDistributions)
    check.Near(0.0, float outcome.funded.funded.brokerageProceeds)

[<Fact>]
let ``REQ-MC-8.6 a higher configured benchmark premium changes the planned withdrawal only by the larger outflow it must fund, not the cap it is held to`` () =
    // At the cap (Floor 10,000): W = 85,560 at a benchmark of 420 and of 840. Below the Medicaid line (Floor 1,000,
    // benchmarks 100 and 200, ACA income under 138% of 21,640 = 29,863.20, so no credit and the full premium): W is
    // 12,000 plus the year's premiums at each benchmark (no tax: under both standard deductions).
    let check = Check()
    for age21 in [ 420.0; 840.0 ] do
        let c = caseAt (belowCap age21 10000.0) (m 2027 1) belowCapMoney
        check.Within(1.0, cap2027, w (planOf c))
    for age21 in [ 100.0; 200.0 ] do
        let c = caseAt (belowCap age21 1000.0) (m 2027 1) belowCapMoney
        let expected = 12000.0 + List.sum (premiums1965 age21 [ 1..12 ])
        check.True("under the Medicaid line", expected < 1.38 * povertyTwo)
        check.Within(1.0, expected, w (planOf c))

[<Fact>]
let ``REQ-MC-8.6 the year's premium tax credit and Medicare surcharge are computed from the income the policy actually produced, the bracket fill and any cap overrun included`` () =
    // (1) Both 65 or older, the fill to the 22% bracket (254,850) lived through 2027: the settled year's Medicare
    // income, from which the surcharge two years on is set, is the 254,850 the policy produced.
    // (2) Primary 66 with the exemplar spouse on the marketplace (benchmark 420), Floor 10,000 a month and only the
    // IRA: the plan stops at 85,560, but the months are funded beyond it from the IRA, so the year's ACA income passes
    // the cutoff 86,560 and its settled credit is 0.
    let check = Check()
    let c = caseAt (retirees () |> floorThousand |> RMT.configure (bracketRate 0.22)) (m 2027 1) (fun fx -> F.put fx ira Stocks 2000000.0)
    let outcomes, _ = liveYear c (planOf c) c.t
    check.Within(1.0, 254850.0, float (List.last outcomes).settlement.Value.actual.medicareIncome)
    let setup =
        persons over65 F.exemplarSpouseBorn |> RMT.configure noPrimaryBenefit
        |> RMT.configure (benchmark 420.0 >> RMT.withFloor [ RMT.fixedLine "Example living" 10000.0 ])
    let c2 = caseAt setup (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    let p2 = planOf c2
    check.Within(1.0, cap2027, w p2)
    let outcomes2, _ = liveYear c2 p2 c2.t
    let settled = (List.last outcomes2).settlement.Value
    check.True("ACA income passes the cutoff", float settled.actual.acaIncome > 86560.0)
    check.Near(0.0, float settled.actual.credit)

// =============================================================================
// Carried from slice 5 (Healthcare.fs): the credit's tax household and its sharing over the plan's months
// =============================================================================

// Under 59½ (no planned withdrawal), the exemplar spouse; benchmark 420; 60,000 of interest already in the year (its
// ACA income); the brokerage funds the outflows at no gain. 2027's months' premiums (premiums1970).
let private creditCase (households: (int * int) list) (retirementDate: Month.Month) =
    let setup =
        persons under59 F.exemplarSpouseBorn
        |> RMT.configure (benchmark 420.0 >> fun c -> { c with healthcare = { c.healthcare with acaTaxHouseholdByYear = Map.ofList households } })
    let c = caseAt setup retirementDate (fun fx -> F.put fx brokerage Stocks 300000.0)
    c, c.t |> withIncome (fun i -> { i with interest = usd 60000.0 })

[<Fact>]
let ``REQ-MC-8.2 with no configured tax household the credit uses the two-person poverty line`` () =
    // (From slice 5.) 60,000 / 21,640 = 2.7726: 8.66% + 1.56% × 0.2726 / 0.5 = 9.5105%.
    let check = Check()
    let c, t = creditCase [] (m 2027 1)
    let p = planAt c flat (m 2027 1) t
    check.Within(1.0, credit (premiums1970 420.0 [ 1..12 ]) 60000.0 povertyTwo, float p.expectedCredit)

[<Fact>]
let ``REQ-MC-8.2 a tax household of three configured for a year uses the three-person poverty line in that year only`` () =
    // (From slice 5.) Three configured for 2027: 60,000 / 27,320 = 2.1962, 6.78% + 1.88% × 0.1962 / 0.5 = 7.5178%.
    // Three configured for 2028 only: 2027 keeps the two-person line.
    let check = Check()
    let c, t = creditCase [ 2027, 3 ] (m 2027 1)
    check.Within(1.0, credit (premiums1970 420.0 [ 1..12 ]) 60000.0 27320.0, float (planAt c flat (m 2027 1) t).expectedCredit)
    let c2, t2 = creditCase [ 2028, 3 ] (m 2027 1)
    check.Within(1.0, credit (premiums1970 420.0 [ 1..12 ]) 60000.0 povertyTwo, float (planAt c2 flat (m 2027 1) t2).expectedCredit)

[<Fact>]
let ``REQ-MC-8.3 in the Retirement Date's year the estimated credit is shared equally over the months from the Retirement Date's month to December`` () =
    // (From slice 5.) Retired May 2027: the credit of May to December's premiums at 60,000, shared over 8 months.
    let check = Check()
    let c, t = creditCase [] (m 2027 5)
    let p = planAt c flat (m 2027 5) t
    let expected = credit (premiums1970 420.0 [ 5..12 ]) 60000.0 povertyTwo
    check.Within(1.0, expected, float p.expectedCredit)
    for month in 5..12 do
        check.Within(0.2, expected / 8.0, float (AP.valuesFor p (m 2027 month) t).creditShare)

// =============================================================================
// Carried from slice 8 (TaxSettlement.fs): the estimate
// =============================================================================

[<Fact>]
let ``REQ-MC-7.9 the January estimate is the tax on the year's planned income, so a year that unfolds exactly as planned has a December true-up of zero`` () =
    // (From slice 8.) Between 59½ and 65, Floor 3,000, no premium; the Life's Future is the plan's flat path, so the
    // year unfolds as planned: the December true-up (tax less instalments, credit less advances) is 0 within $1.
    let check = Check()
    let c = caseAt (belowCap 0.0 3000.0) (m 2027 1) belowCapMoney
    let p = planOf c
    check.True("the year owes tax", float p.taxEstimate > 100.0)
    let outcomes, _ = liveYear c p c.t
    check.Within(1.0, 0.0, float (List.last outcomes).settlement.Value.trueUp)

[<Fact>]
let ``REQ-MC-7.9 the amount carried into January is among that year's planned required outflows`` () =
    // (From slice 8.) January 2028's plan, Floor 1,000 a month between 59½ and 65: 12,000 with nothing carried,
    // 17,000 with 5,000 carried into January (no tax either way).
    let check = Check()
    let c = caseAt (persons middle F.exemplarSpouseBorn |> floorThousand) (m 2027 5) (fun fx -> F.put fx ira Stocks 100000.0)
    let t = januaryState c 2028 0
    check.Within(1.0, 12000.0, w (planAt c flat (m 2028 1) t))
    check.Within(1.0, 17000.0, w (planAt c flat (m 2028 1) { t with carriedToJanuary = usd 5000.0 }))

[<Fact>]
let ``REQ-MC-7.10 the estimate paid in instalments in the Retirement Date's year is the year's estimated whole tax less the tax on its wages alone`` () =
    // (From slice 8.) Under 59½; worked December 2026 to June 2027 at 120,000 a year (wages 60,000), retired July; a Roth
    // conversion of 30,000 in 2027. Whole tax on 90,000: 2,560 + 12% × 31,200 = 6,304 + NC 2,251.05 = 8,555.05; on the
    // wages alone: 2,560 + 12% × 1,200 = 2,704 + NC 1,204.05 = 3,908.05. Estimate 4,647, paid 774.50 a month July to
    // December.
    let check = Check()
    let setup = persons under59 F.exemplarSpouseBorn |> RMT.configure (conversions [ 2027, 30000.0 ])
    let c = caseWorked setup (RMT.zeroFuture ()) (RMT.monthsBetween (m 2026 12) (m 2027 6)) (m 2027 7) (fun fx -> F.put fx ira Stocks 100000.0)
    let p = planOf c
    check.Within(1.0, 4647.0, float p.taxEstimate)
    check.Within(0.2, 774.5, float (AP.valuesFor p (m 2027 7) c.t).taxInstalment)

// =============================================================================
// The rules data's reach (s9-step9-concerns.md C-1)
// =============================================================================

// The rules data's cost-of-living adjustments run from December 2000 (MonteCarloRules.md §8.4), so a Person first
// eligible (62) in 1999 or earlier cannot be paid the benefit the law computes. The Run's context is prepared once,
// before any Life.

[<Fact>]
let ``REQ-MC-3.1 REQ-MC-7.2 a Person whose Social Security eligibility year comes before the rules data's first cost-of-living adjustment fails the Run before any Life is simulated, naming the Person, the series and the year`` () =
    // The spouse born 10 March 1937: 62 in 1999, before the first adjustment, 2000.
    let check = Check()
    let h = F.householdOf (F.setup under59 |> F.withSpouse (LocalDate(1937, 3, 10)))
    match Business.FinancialServices.MonteCarlo.InitialState.prepare h rules.Value settings.Value with
    | Ok _ -> Assert.Fail "A spouse first eligible in 1999 was accepted"
    | Error e ->
        let message = (e :> App.Utility.IAppError.IAppError).ToMessage()
        check.True("the error names the spouse, the COLA series and 1999", (e = SocialSecurityYearBeforeRulesData("spouse", "socialSecurity.cola", 1999, 2000)))
        check.True("the message names the series and the year", message.Contains "socialSecurity.cola" && message.Contains "1999")

[<Fact>]
let ``REQ-MC-7.2 a Person first eligible in the rules data's first cost-of-living year is accepted and paid a benefit with every adjustment from that year`` () =
    // The spouse born 10 March 1938: 62 in 2000, the first year the data holds. The household is accepted, and her
    // primary insurance amount in January 2027 carries every enacted adjustment from December 2000 to December 2026:
    // the product of (1 + COLA) over 2000–2026, each step rounded down to $0.10 (§8.1), worked from PIA 1,000.
    let check = Check()
    let h = F.householdOf (F.setup under59 |> F.withSpouse (LocalDate(1938, 3, 10)))
    let ctx = Business.FinancialServices.MonteCarlo.InitialState.prepare h rules.Value settings.Value |> orFail
    let colas =
        [ 0.035; 0.026; 0.014; 0.021; 0.027; 0.041; 0.033; 0.023; 0.058; 0.0; 0.0; 0.036; 0.017; 0.015; 0.017; 0.0
          0.003; 0.020; 0.028; 0.016; 0.013; 0.059; 0.087; 0.032; 0.025; 0.028; 0.036 ]
    let byHand = colas |> List.fold (fun pia cola -> Math.Floor(Math.Round(pia * (1.0 + cola) * 10.0, 6)) / 10.0) 1000.0
    let valueOf (year: int) (row: string) =
        RulesData.row row ctx.rules
        |> Result.bind (fun r ->
            match RulesData.RulesRow.setValue year r with
            | Some v -> Ok v
            | None -> Error(RulesRowYearBeforeFirstValue(row, year, 0)))
    let pia = SocialSecurity.piaInMonth ctx.rules valueOf 2000 (usd 1000.0) (m 2027 1) |> orFail
    check.Near(byHand, float pia)

// REQ-MC-9.14 withholding (third build, second test pass): named before Src was read (names/f3-names.md).

/// The household planning by the projection.
let private projecting (setup: F.Setup) = setup |> RMT.configure (fun c -> { c with policy = { c.policy with planMethod = Projection } })

let private floor20000 = RMT.configure (RMT.withFloor [ RMT.fixedLine "Example living" 20000.0 ])

[<Fact>]
let ``REQ-MC-9.14 under the projection, the withholding share is the year's projected tax less the projected tax of the same year without the plan's expected excess and RMD top-up, divided by that expected excess and top-up`` () =
    // Both 65 or older, no benefit; rent 3,000 a month (36,000 a year of ordinary income, no rental expense or
    // depreciation); the bracket fill to the 10% bracket: W + 36,000 − 48,600 (deductions 33,200 + 2 × 1,700 + 2 ×
    // 6,000) = 25,600, so W = 38,200. Household cash 200,000 and a Floor of 1,000 a month: household cash meets every
    // month's outflows, so every month's planned part is all excess (withheld cash only adds to household cash) and the
    // expected excess E is W; no RMD. The year's tax is tax(74,200) = 2,560 + 3.49% × (74,200 − 25,500) = 4,259.63;
    // without the excess, tax(36,000) = 3.49% × (36,000 − 25,500) = 366.45. The share is (4,259.63 − 366.45) / 38,200
    // = 0.10192 — not the year's tax over W (0.1115) nor over all income (0.0574).
    let check = Check()
    let c =
        caseAt (retirees () |> projecting |> RMT.configure (withRent 3000.0 >> bracketRate 0.10 >> RMT.withFloor [ RMT.fixedLine "Example living" 1000.0 ])) (m 2027 1) (fun fx ->
            F.put fx ira Stocks 1000000.0
            F.putCash fx 200000.0)
    let withdrawal = 74200.0 - 36000.0
    let tax = ordinaryTax2027 2 74200.0
    let expected = (tax - ordinaryTax2027 2 36000.0) / withdrawal
    let p = planOf c
    check.Within(1.0, withdrawal, w p)
    check.Within(1.0, tax, float p.taxEstimate)
    check.Within(0.0005, expected, p.withholdingShare)

[<Fact>]
let ``REQ-MC-9.14 under the projection, a plan expecting no planned withdrawal beyond the outflows and no RMD top-up has a withholding share of zero`` () =
    // Both 65 or older, Floor 20,000 a month, IRA 2,000,000: every month's outflows exceed its planned part, so the
    // planned withdrawal (positive, taxed) is all used by the outflows; no RMD. The share is 0.
    let check = Check()
    let c = caseAt (retirees () |> projecting |> floor20000) (m 2027 1) (fun fx -> F.put fx ira Stocks 2000000.0)
    let p = planOf c
    check.True($"a taxed planned withdrawal ({w p}, tax {p.taxEstimate})", w p > 0.0 && float p.taxEstimate > 0.0)
    check.Near(0.0, p.withholdingShare)

[<Fact>]
let ``REQ-MC-9.14 a marginal tax greater than the expected excess and top-up gives a withholding share of exactly 1`` () =
    // Tax 1,500 with the excess and top-up, 0 without, on 1,000 expected: 1.5 is held at 1. Just inside, 999 gives
    // 0.999.
    let check = Check()
    check.Near(1.0, AP.withholdingShareOf (usd 1500.0) (usd 0.0) (usd 1000.0))
    check.Near(0.999, AP.withholdingShareOf (usd 999.0) (usd 0.0) (usd 1000.0))

[<Fact>]
let ``REQ-MC-9.14 a marginal tax below zero gives a withholding share of exactly 0`` () =
    // Tax 400 with the excess and top-up, 500 without, on 1,000 expected: −0.1 is held at 0. Just inside, 1 gives
    // 0.001.
    let check = Check()
    check.Near(0.0, AP.withholdingShareOf (usd 400.0) (usd 500.0) (usd 1000.0))
    check.Near(0.001, AP.withholdingShareOf (usd 501.0) (usd 500.0) (usd 1000.0))

/// Both Persons' Medicare premiums in the months given, from each month's outflows with nothing planned.
let private medicareIn (c: Case) (months: Month.Month list) =
    months |> List.sumBy (fun month -> float (RMT.outflowsIn c.r month PV.nothingPlanned c.t).medicarePremiums)

[<Fact>]
let ``REQ-MC-9.2 under the projection, in the year the primary Person reaches 65, the 59½-to-65 part of the planned withdrawal is the year's need times the months before 65 over the plan's months, within the ACA room`` () =
    // (a) Retired June 2027 (turning65: June 59½–65, July to December from 65, no one on the marketplace); a Lump Sum
    // of 200,000 in June, the Floor 1,000 a month, both Persons' Medicare premiums M, and the tax estimate T paid in
    // seven instalments; no household cash, no HSA. The need is 207,000 + ΣM + T, and the 59½-to-65 part is 1/7 of it
    // (one month of seven), not June's own outflows (over 200,000).
    let check = Check()
    let c = caseAt (turning65 1000.0 200000.0) (m 2027 6) (fun fx -> F.put fx ira Stocks 1000000.0)
    let p = planOf c
    let need = 207000.0 + medicareIn c (RMT.monthsBetween (m 2027 6) (m 2027 12)) + float p.taxEstimate
    check.Within(2.0, need / 7.0, float (AP.middlePartOf p))
    // (b) Retired January 2027 on the marketplace (room 85,560), the Floor 1,000: the need is 12,000 + the primary
    // Person's Medicare premiums from June + T, and the 59½-to-65 part is 6/12 of it, below the room, so not held.
    let c = caseAt (turning65OnMarketplace 1000.0) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    let p = planOf c
    let need = 12000.0 + medicareIn c (monthsOf 2027) + float p.taxEstimate
    check.True("the share is below the room", need / 2.0 < cap2027)
    check.Within(2.0, need * 6.0 / 12.0, float (AP.middlePartOf p))

[<Fact>]
let ``REQ-MC-9.2 under the projection, the year's need split between the bands is the projected months' required outflows less what household cash and the HSA paid of them`` () =
    // turning65 retired June 2027 (1 of 7 months 59½–65), with household cash 30,000 and an HSA of 100,000 at the plan's
    // start. The year lived as planned (the Life's Future is the plan's flat path) gives each month's required outflows,
    // and what the HSA paid. In the projection household cash pays its 30,000 and no more: nothing is withheld into it
    // there, the withholding share being set only once the plan is solved (REQ-MC-9.14), though the year lived pays
    // more from it. The 59½-to-65 part is 1/7 of Σoutflows − 30,000 − ΣHSA.
    let check = Check()
    let c =
        caseAt (turning65 1000.0 200000.0) (m 2027 6) (fun fx ->
            F.put fx ira Stocks 1000000.0
            F.put fx hsaAccount Cash 100000.0
            F.putCash fx 30000.0)
    let p = planOf c
    let outcomes, _ = liveYear c p c.t
    let outflows = outcomes |> List.sumBy (fun o -> float o.funded.outflows.total)
    let cash = outcomes |> List.sumBy (fun o -> float o.funded.funded.householdCashUsed)
    let hsa = outcomes |> List.sumBy (fun o -> o.funded.funded.hsaWithdrawals |> List.sumBy (fun (_, h) -> float (h.paysOutOfPocket + h.paysMedicare)))
    check.True($"household cash paid its 30,000 ({cash})", cash >= 30000.0 - 0.01)
    check.True($"the HSA paid ({hsa})", hsa > 0.0)
    check.Within(2.0, (outflows - 30000.0 - hsa) / 7.0, float (AP.middlePartOf p))

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.5 under the projection, in the year the primary Person reaches 65, the from-65 part is what fills the bracket beyond the 59½-to-65 part, and zero when that part alone reaches the bracket's top`` () =
    // turning65 retired June 2027, both Persons 65 or older by year end. (a) No Lump Sum: the 59½-to-65 part (a
    // seventh of a small need) leaves the bracket unfilled; the bracket fill is 104,050 of ordinary taxable income at
    // AGI X with deductions 33,200 + 3,400 + 2 × (6,000 − 6% × (X − 150,000)): X = 170,650 / 1.12 = 152,366.07, so the
    // from-65 part is 152,366.07 less the 59½-to-65 part.
    let check = Check()
    let c = caseAt (turning65 1000.0 0.0) (m 2027 6) (fun fx -> F.put fx ira Stocks 1000000.0)
    let middle, fromSixtyFive = parts (planOf c)
    check.True($"a 59½-to-65 part ({middle})", middle > 0.0)
    check.Within(1.0, 170650.0 / 1.12 - middle, fromSixtyFive)
    // (b) A Lump Sum of 1,500,000 in June: a seventh of the need is over 214,000, past AGI 152,366.07 alone; the
    // from-65 part is zero and the planned withdrawal is the 59½-to-65 part.
    let c = caseAt (turning65 1000.0 1500000.0) (m 2027 6) (fun fx -> F.put fx ira Stocks 3000000.0)
    let middle, fromSixtyFive = parts (planOf c)
    check.True($"the 59½-to-65 part ({middle}) reaches the bracket's top", middle > 170650.0 / 1.12)
    check.Within(1.0, 0.0, fromSixtyFive)

[<Fact>]
let ``REQ-MC-9.2 in the year the primary Person reaches 65, the 59½-to-65 part is taken in equal monthly parts over the months before 65 only, and the from-65 part in equal monthly parts over the months from 65 only`` () =
    // Retired January 2027 on the marketplace (turning65OnMarketplace, Floor 1,000): January to June are 59½–65, July
    // to December from 65. Each of January to June takes a sixth of the 59½-to-65 part, each of July to December a
    // sixth of the from-65 part; the two differ, so no month takes the other band's part.
    let check = Check()
    let c = caseAt (turning65OnMarketplace 1000.0) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    let p = planOf c
    let middle, fromSixtyFive = parts p
    check.True($"the parts differ ({middle}, {fromSixtyFive})", abs (middle - fromSixtyFive) > 1000.0)
    for month in 1..12 do
        let part = float (AP.valuesFor p (m 2027 month) c.t).plannedWithdrawal
        check.Within(0.01, (if month <= 6 then middle / 6.0 else fromSixtyFive / 6.0), part)

[<Fact>]
let ``REQ-MC-9.2 REQ-MC-9.7 in the year the primary Person reaches 65 with the spouse on the marketplace, the from-65 part is held to the ACA room the 59½-to-65 part leaves`` () =
    // Retired January 2027 (turning65OnMarketplace, Floor 1,000); one spouse 65 by year end, so the bracket fill is
    // 104,050 + 40,900 = 144,950, beyond the room 85,560. The 59½-to-65 part (half of a small need) is below the room;
    // the from-65 part is the room it leaves, 85,560 less that part, not the fill beyond it.
    let check = Check()
    let c = caseAt (turning65OnMarketplace 1000.0) (m 2027 1) (fun fx -> F.put fx ira Stocks 1000000.0)
    let middle, fromSixtyFive = parts (planOf c)
    check.True($"a 59½-to-65 part below the room ({middle})", middle > 0.0 && middle < cap2027)
    check.Within(1.0, cap2027 - middle, fromSixtyFive)

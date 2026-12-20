module Tests.Isolated.MonteCarlo.Funding

open Xunit
open NodaTime
open App.Utility.IAppError
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Tests.Isolated.MonteCarlo.WorkingLife

module Exemplar = Tests.Helpers.MonteCarloExemplar
module LS = Business.FinancialServices.MonteCarlo.LifeState
module Ctx = Business.FinancialServices.MonteCarlo.InitialState
module Start = Business.FinancialServices.MonteCarlo.StartState

// The funding order: what a month's outflows still lack after household cash, drawn by the primary
// Person's age band (REQ-MC-9.3 to 9.8), among tax-deferred accounts by REQ-MC-9.13, each Person's
// age by their own birthdate (REQ-MC-6.5).
//
// Each test funds one month (or a few in a row) with Funding.fundMonth on the exemplar household
// (WorkingLife.fs's `quiet` configuration), the Persons' birthdates chosen for the case, and an
// invented state: every holding, household cash, contribution basis and the HSA's unreimbursed total
// are emptied, and the test puts in only the money it is about. Nothing is planned (no planned
// withdrawal, no cap) unless the test says so. The Future is flat (the stock index stays at its
// Equity Peak) unless the test is about the asset class reduced. Expected balances are the invented
// amounts less the outflows, by hand.
//
// Ages (REQ-MC-6.5: a Person's age in a month is their age on its first day):
// - born 15 January 1970: 55 in 2025; 59½ on 15 July 2029, so 59½ on a month's first day from
//   August 2029; 57 throughout 2027.
// - born 10 March 1965: 59½ on 10 September 2024; 62 in 2027.
// - born 10 March 1966: 59½ on 10 September 2025; 61 in 2027.
// - born 5 May 1964: 59½ on 5 November 2023; older than 10 March 1966.
// - the exemplar spouse, born 3 September 1978: 48 in 2027.

// ---------------------------------------------------------------------------------------------
// Harness (also used by RothHsa.fs and AssetClassReduction.fs)
// ---------------------------------------------------------------------------------------------

let acctBrokerage = "Example Joint Brokerage"
let acct401k = "Example 401k"
let acctRoth401k = "Example Roth 401k"
let acctRolloverIra = "Example Rollover IRA"
let acctSpouseIra = "Example Spouse IRA"
let acctRothIra = "Example Roth IRA"
let acctSpouseRothIra = "Example Spouse Roth IRA"
let acctHsa = "Example HSA"
let acctSpouse401k = "Example Spouse 401k"
let acctSecondIra = "Example Second IRA"

let bornJan1970 = LocalDate(1970, 1, 15)
let bornMar1965 = LocalDate(1965, 3, 10)
let bornMar1966 = LocalDate(1966, 3, 10)
let bornMay1964 = LocalDate(1964, 5, 5)
let exemplarSpouseBorn = LocalDate(1978, 9, 3)

/// An invented extra Investment Account and its configuration: 5,000 of one stock fund in the Start State.
let extraAccount (name: string) (treatment: Start.TaxTreatment) (owner: string) (kind: AccountKind) =
    let account: Start.InvestmentAccount =
        { accountName = name
          taxTreatment = treatment
          owners = [ owner ]
          snapshotDate = Some(LocalDate(2026, 11, 30))
          contributionBasis = None
          lines =
            [ { securityName = "Example Total Market Index Fund"
                benchmark = Some "Example US Total Market"
                investmentType = Some "Equity Fund"
                quantity = 40.0
                marketValue = 5000.0<usdToday>
                reportedCostBasis = None
                lots = [] } ] }
    let config: AccountConfig =
        { account = name
          kind = Some kind
          targetMix = { stocks = 1.0; bonds = 0.0; cash = 0.0 }
          monthlyContribution = None
          lumpContributions = []
          hsaContribution = None }
    account, config

let spouse401k () = extraAccount acctSpouse401k Start.TaxTreatment.TaxDeferred Exemplar.spouseName EmployerPlan
let secondIra () = extraAccount acctSecondIra Start.TaxTreatment.TaxDeferred Exemplar.primaryName Ira

type Setup =
    { primaryBorn: LocalDate
      spouseBorn: LocalDate
      hsaOwner: string
      extra: (Start.InvestmentAccount * AccountConfig) list
      configure: Configuration -> Configuration
      stockReturn: int -> float }

let setup (primaryBorn: LocalDate) : Setup =
    { primaryBorn = primaryBorn
      spouseBorn = exemplarSpouseBorn
      hsaOwner = Exemplar.primaryName
      extra = []
      configure = id
      stockReturn = fun _ -> 0.0 }

let withSpouse (born: LocalDate) (x: Setup) = { x with spouseBorn = born }

let noRuleOf55 (x: Setup) =
    { x with configure = x.configure >> withPlan (fun p -> { p with permitsPartialWithdrawalsAfterSeparation = false }) }

let withoutRollover (x: Setup) =
    { x with configure = x.configure >> (fun c -> { c with policy = { c.policy with rollRothEmployerPlanAtRetirement = false } }) }

/// The stock index falls 10% in the Future's first month (December 2026) and is flat after: every later month is
/// 10% below its Equity Peak.
let belowPeak (x: Setup) =
    { x with stockReturn = fun i -> if i = 0 then -0.10 else 0.0 }

type Fx =
    { ctx: Ctx.Context
      tables: FutureTables
      s: LS.LifeState }

let futureMonths = 120

/// The validated household of the setup, before the Run's context is prepared.
let householdOf (x: Setup) : HouseholdConfig =
    let persons =
        Exemplar.persons
        |> List.map (fun p ->
            if p.name = Exemplar.primaryName then { p with birthdate = x.primaryBorn }
            elif p.name = Exemplar.spouseName then { p with birthdate = x.spouseBorn }
            else p)
    let investment =
        (Exemplar.investmentAccounts
         |> List.map (fun a -> if a.accountName = acctHsa then { a with owners = [ x.hsaOwner ] } else a))
        @ (x.extra |> List.map fst)
    let start =
        Start.create Exemplar.asOf persons investment Exemplar.cashAccounts Exemplar.liabilities Exemplar.properties
        |> Result.defaultWith (fun ps -> failwith ((toAppError (StartStateInvalid ps)).ToMessage()))
    let c0 = quiet ()
    let c = x.configure { c0 with accounts = c0.accounts @ (x.extra |> List.map snd) }
    let h =
        HouseholdConfig.create start c
        |> Result.defaultWith (fun ps -> failwith ((toAppError (HouseholdConfigurationInvalid ps)).ToMessage()))
    h

let build (x: Setup) : Fx =
    let h = householdOf x
    let ctx = Ctx.prepare h rules.Value settings.Value |> orFail
    let zeros = Array.create futureMonths 0.0
    let future: Future =
        { firstMonth = m 2026 12
          months = futureMonths
          stockTotal = Array.init futureMonths x.stockReturn
          bondTotal = zeros
          cash = zeros
          inflation = zeros
          stockYield = 0.0
          bondYield = 0.0 }
    let tables = tablesFor h future
    let s = Ctx.create ctx tables.rulesYears[0] |> orFail
    for slot in 0 .. s.layout.slotCount - 1 do
        LS.setSlotValue slot 0.0<usd> s
        LS.setSlotBasis slot 0.0<usd> s
    LS.setHouseholdCash 0.0<usd> s
    for a in 0 .. ctx.runTables.accounts.Length - 1 do
        LS.setContributionBasis a 0.0<usd> s
    LS.setHsaUnreimbursed 0.0<usd> s
    { ctx = ctx; tables = tables; s = s }

let idx (fx: Fx) (name: string) : int =
    fx.ctx.runTables.accounts |> Array.find (fun a -> a.memberAccounts |> List.contains name) |> _.index

/// Puts an amount of one asset class into an account (cost basis equal to value, so a brokerage sale realises no
/// gain; its shares long-term).
let put (fx: Fx) (name: string) (c: AssetClass) (amount: float) =
    let slot = Ctx.positionSlot fx.ctx (idx fx name) c
    LS.setSlotValue slot (amount * 1.0<usd>) fx.s
    LS.setSlotBasis slot (amount * 1.0<usd>) fx.s
    if LS.hasLots slot fx.s then LS.setLongTermFraction slot 1.0 fx.s

let putBasis (fx: Fx) (name: string) (amount: float) = LS.setContributionBasis (idx fx name) (amount * 1.0<usd>) fx.s

let putCash (fx: Fx) (amount: float) = LS.setHouseholdCash (amount * 1.0<usd>) fx.s

let bal (fx: Fx) (name: string) : float = float (LS.accountBalance (idx fx name) fx.s)

let basisOf (fx: Fx) (name: string) : float = float (LS.contributionBasis (idx fx name) fx.s)

let classIn (fx: Fx) (name: string) (c: AssetClass) : float =
    fx.s.layout.accountSlots[idx fx name]
    |> Array.filter (fun slot -> fx.s.layout.slotClass[slot] = c)
    |> Array.sumBy (fun slot -> float (LS.slotValue slot fx.s))

/// The household's holdings of a class: every account but the HSA.
let householdClass (fx: Fx) (c: AssetClass) : float =
    [ 0 .. fx.s.layout.slotCount - 1 ]
    |> List.filter (fun slot ->
        fx.s.layout.slotClass[slot] = c && fx.s.layout.accountKind[fx.s.layout.slotAccount[slot]] <> Hsa)
    |> List.sumBy (fun slot -> float (LS.slotValue slot fx.s))

type Month' =
    { month: Month.Month
      retirement: Month.Month
      outflows: float
      outOfPocket: float
      premiums: Funding.PersonPremiums list
      planned: float
      capRoom: float option }

let monthOf (month: Month.Month) (outflows: float) : Month' =
    { month = month
      retirement = m 2027 1
      outflows = outflows
      outOfPocket = 0.0
      premiums = []
      planned = 0.0
      capRoom = None }

let fund (fx: Fx) (x: Month') : Funding.FundedMonth =
    let inputs: Funding.MonthInputs =
        { month = x.month
          retirementDate = x.retirement
          outflows = x.outflows * 1.0<usd>
          outOfPocket = x.outOfPocket * 1.0<usd>
          premiums = x.premiums
          plan =
            { PlanValues.nothingPlanned with
                plannedWithdrawal = x.planned * 1.0<usd>
                capRoom = x.capRoom |> Option.map (fun r -> r * 1.0<usd>) }
          rothConversions = [||] }
    Funding.fundMonth fx.ctx fx.tables inputs fx.s |> orFail

let isFalse (message: string) (condition: bool) = Assert.False(condition, message)

// =============================================================================
// REQ-MC-9.3 — before the primary Person is 59½
// =============================================================================

[<Fact>]
let ``REQ-MC-9.3 before the primary Person is 59½, what a month lacks after household cash is drawn from the brokerage while it holds enough, and no other account is drawn`` () =
    // Primary 57 in June 2027 (rule of 55 available: 55 in 2025, retired January 2027). Household
    // cash 1,000; brokerage 100,000; 401k, Rollover IRA and Roth IRA (basis 50,000) 100,000 each;
    // outflows 5,000. Cash pays 1,000, the brokerage 4,000: 96,000; every other account unchanged.
    let fx = build (setup bornJan1970)
    putCash fx 1000.0
    put fx acctBrokerage Stocks 100000.0
    put fx acct401k Stocks 100000.0
    put fx acctRolloverIra Stocks 100000.0
    put fx acctRothIra Stocks 100000.0
    putBasis fx acctRothIra 50000.0
    let r = fund fx (monthOf (m 2027 6) 5000.0)
    near 0.0 (float (LS.householdCash fx.s))
    near 96000.0 (bal fx acctBrokerage)
    near 100000.0 (bal fx acct401k)
    near 100000.0 (bal fx acctRolloverIra)
    near 100000.0 (bal fx acctRothIra)
    isFalse "bankrupt" r.bankrupt

[<Fact>]
let ``REQ-MC-9.3 before 59½, when the brokerage empties mid-month, the rest of the month's shortfall comes from the primary Person's employer plan under the rule of 55`` () =
    // Brokerage 3,000, 401k 100,000 (rule of 55: 55 in 2025, separated 2027), Rollover IRA 100,000,
    // Roth IRA 100,000 with basis 50,000; outflows 5,000: brokerage 0, 401k 98,000, the rest unchanged.
    let fx = build (setup bornJan1970)
    put fx acctBrokerage Stocks 3000.0
    put fx acct401k Stocks 100000.0
    put fx acctRolloverIra Stocks 100000.0
    put fx acctRothIra Stocks 100000.0
    putBasis fx acctRothIra 50000.0
    fund fx (monthOf (m 2027 6) 5000.0) |> ignore
    near 0.0 (bal fx acctBrokerage)
    near 98000.0 (bal fx acct401k)
    near 100000.0 (bal fx acctRolloverIra)
    near 100000.0 (bal fx acctRothIra)

[<Fact>]
let ``REQ-MC-9.3 before 59½, the employer plan is drawn under the rule of 55 when the primary Person separated in the calendar year they turn 55, before their 55th birthday`` () =
    // Born 20 August 1972: turns 55 on 20 August 2027. Retired 1 March 2027, before the birthday but in
    // the year. April 2027, brokerage empty, 401k 100,000, outflows 4,000: the 401k pays, 96,000.
    let fx = build (setup (LocalDate(1972, 8, 20)))
    put fx acct401k Stocks 100000.0
    let r = fund fx { monthOf (m 2027 4) 4000.0 with retirement = m 2027 3 }
    near 96000.0 (bal fx acct401k)
    isFalse "bankrupt" r.bankrupt

[<Fact>]
let ``REQ-MC-9.3 before 59½, the employer plan is not drawn when the primary Person separated in the calendar year before the one they turned 55, and Roth contribution basis follows the brokerage`` () =
    // Born 20 August 1973: turns 55 in 2028. Retired 1 June 2027. July 2027: brokerage 1,000, 401k
    // 100,000, Roth IRA 30,000 with basis 10,000; outflows 4,000. Brokerage 0, 401k untouched, Roth IRA
    // pays 3,000 from basis: 27,000, basis 7,000.
    let fx = build (setup (LocalDate(1973, 8, 20)))
    put fx acctBrokerage Stocks 1000.0
    put fx acct401k Stocks 100000.0
    put fx acctRothIra Stocks 30000.0
    putBasis fx acctRothIra 10000.0
    fund fx { monthOf (m 2027 7) 4000.0 with retirement = m 2027 6 } |> ignore
    near 0.0 (bal fx acctBrokerage)
    near 100000.0 (bal fx acct401k)
    near 27000.0 (bal fx acctRothIra)
    near 7000.0 (basisOf fx acctRothIra)

[<Fact>]
let ``REQ-MC-9.3 before 59½, the employer plan is not drawn when it does not permit partial withdrawals after separation, and Roth contribution basis follows the brokerage`` () =
    // As the rule-of-55 case (55 in 2025, separated 2027) but the plan permits no partial withdrawals.
    // Brokerage 1,000, 401k 100,000, Roth IRA 30,000 with basis 10,000; outflows 4,000: brokerage 0,
    // 401k untouched, Roth IRA 27,000, basis 7,000.
    let fx = build (setup bornJan1970 |> noRuleOf55)
    put fx acctBrokerage Stocks 1000.0
    put fx acct401k Stocks 100000.0
    put fx acctRothIra Stocks 30000.0
    putBasis fx acctRothIra 10000.0
    fund fx (monthOf (m 2027 6) 4000.0) |> ignore
    near 0.0 (bal fx acctBrokerage)
    near 100000.0 (bal fx acct401k)
    near 27000.0 (bal fx acctRothIra)
    near 7000.0 (basisOf fx acctRothIra)

[<Fact>]
let ``REQ-MC-9.3 before 59½, with the brokerage and the rule-of-55 employer plan both empty, Roth IRA contribution basis funds the rest and no Roth earnings are drawn`` () =
    // Brokerage 1,000, 401k 2,000, Roth IRA 30,000 with basis 10,000; outflows 5,000. Brokerage 0, 401k
    // 0, Roth IRA pays 2,000, all basis: 28,000, basis 8,000, no earnings withdrawn.
    let fx = build (setup bornJan1970)
    put fx acctBrokerage Stocks 1000.0
    put fx acct401k Stocks 2000.0
    put fx acctRothIra Stocks 30000.0
    putBasis fx acctRothIra 10000.0
    let r = fund fx (monthOf (m 2027 6) 5000.0)
    near 0.0 (bal fx acctBrokerage)
    near 0.0 (bal fx acct401k)
    near 28000.0 (bal fx acctRothIra)
    near 8000.0 (basisOf fx acctRothIra)
    near 0.0 (float r.rothEarningsWithdrawn)

[<Fact>]
let ``REQ-MC-9.3 REQ-MC-6.5 the month in which the primary Person reaches 59½ on its 15th is funded by the before-59½ order, brokerage first`` () =
    // Born 15 January 1970: 59½ on 15 July 2029, so 59 on 1 July. July 2029: brokerage 100,000, 401k
    // and Rollover IRA 100,000 each; outflows 5,000 come from the brokerage (95,000), not the 401k.
    let fx = build (setup bornJan1970)
    put fx acctBrokerage Stocks 100000.0
    put fx acct401k Stocks 100000.0
    put fx acctRolloverIra Stocks 100000.0
    fund fx (monthOf (m 2029 7) 5000.0) |> ignore
    near 95000.0 (bal fx acctBrokerage)
    near 100000.0 (bal fx acct401k)
    near 100000.0 (bal fx acctRolloverIra)

// =============================================================================
// REQ-MC-9.4 — from 59½ until 65
// =============================================================================

[<Fact>]
let ``REQ-MC-9.4 REQ-MC-6.5 from the first month on whose first day the primary Person is 59½, tax-deferred accounts are drawn before the brokerage`` () =
    // August 2029, the first month whose first day finds one born 15 January 1970 59½. Same accounts,
    // no cap: the 401k (employer plan first, REQ-MC-9.13) pays the 5,000; the brokerage is untouched.
    let fx = build (setup bornJan1970)
    put fx acctBrokerage Stocks 100000.0
    put fx acct401k Stocks 100000.0
    put fx acctRolloverIra Stocks 100000.0
    fund fx (monthOf (m 2029 8) 5000.0) |> ignore
    near 100000.0 (bal fx acctBrokerage)
    near 95000.0 (bal fx acct401k)

[<Fact>]
let ``REQ-MC-9.4 REQ-MC-6.5 the month in which the primary Person reaches 59½ on its 1st is funded by the 59½ to 65 order, tax-deferred accounts first`` () =
    // Born 1 February 1970: 59½ on 1 August 2029. August 2029: the 401k pays the 5,000; the brokerage
    // is untouched.
    let fx = build (setup (LocalDate(1970, 2, 1)))
    put fx acctBrokerage Stocks 100000.0
    put fx acct401k Stocks 100000.0
    put fx acctRolloverIra Stocks 100000.0
    fund fx (monthOf (m 2029 8) 5000.0) |> ignore
    near 100000.0 (bal fx acctBrokerage)
    near 95000.0 (bal fx acct401k)

[<Fact>]
let ``REQ-MC-9.4 from 59½ until 65, once tax-deferred withdrawals reach the ACA cap, the rest of the month's shortfall comes from the brokerage, not from tax-deferred accounts`` () =
    // Primary 61 (born 10 March 1966), June 2027. Room under the ACA cap 2,000; outflows 5,000: 401k
    // 2,000 (98,000), brokerage 3,000 (97,000), Rollover IRA untouched.
    let fx = build (setup bornMar1966)
    put fx acctBrokerage Stocks 100000.0
    put fx acct401k Stocks 100000.0
    put fx acctRolloverIra Stocks 100000.0
    fund fx { monthOf (m 2027 6) 5000.0 with capRoom = Some 2000.0 } |> ignore
    near 98000.0 (bal fx acct401k)
    near 97000.0 (bal fx acctBrokerage)
    near 100000.0 (bal fx acctRolloverIra)

[<Fact>]
let ``REQ-MC-9.4 from 59½ until 65, with tax-deferred withdrawals at the ACA cap and the brokerage empty, Roth funds the rest`` () =
    // Room 2,000; brokerage 1,000; Roth IRA 50,000 (basis 10,000); outflows 5,000: 401k 98,000,
    // brokerage 0, Roth IRA 48,000; Rollover IRA untouched.
    let fx = build (setup bornMar1966)
    put fx acctBrokerage Stocks 1000.0
    put fx acct401k Stocks 100000.0
    put fx acctRolloverIra Stocks 100000.0
    put fx acctRothIra Stocks 50000.0
    putBasis fx acctRothIra 10000.0
    let r = fund fx { monthOf (m 2027 6) 5000.0 with capRoom = Some 2000.0 }
    near 98000.0 (bal fx acct401k)
    near 0.0 (bal fx acctBrokerage)
    near 48000.0 (bal fx acctRothIra)
    near 100000.0 (bal fx acctRolloverIra)
    isFalse "bankrupt" r.bankrupt

[<Fact>]
let ``REQ-MC-9.4 REQ-MC-6.5 the last month funded by the 59½ to 65 order is the last on whose first day the primary Person is still 64`` () =
    // Born 15 January 1970: 65 on 15 January 2035, so 64 on 1 January 2035 and 65 on 1 February. The
    // 59½ to 65 order and the from-65 order draw the same sources in the same order; they differ in
    // which cap the plan gives (REQ-MC-9.4's ACA cap, REQ-MC-9.5's bracket fill), so the band the
    // month is funded under is the observable.
    let fx = build (setup bornJan1970)
    put fx acct401k Stocks 100000.0
    let january = fund fx (monthOf (m 2035 1) 1000.0)
    let february = fund fx (monthOf (m 2035 2) 1000.0)
    isTrue "January 2035 funded by the 59½ to 65 order" (january.band = Funding.FiftyNineAndAHalfToSixtyFive)
    isTrue "February 2035 funded by the from-65 order" (february.band = Funding.FromSixtyFive)

// =============================================================================
// REQ-MC-9.8 — when the order is exhausted
// =============================================================================

[<Fact>]
let ``REQ-MC-9.8 from 59½ until 65, with tax-deferred withdrawals at the ACA cap and the brokerage and Roth empty, tax-deferred accounts are drawn beyond the cap to meet the month's outflows`` () =
    // Primary 61; room 2,000; brokerage and Roth empty; 401k 100,000; outflows 5,000: the 401k pays
    // all 5,000 (95,000), 3,000 beyond the cap; not bankrupt.
    let fx = build (setup bornMar1966)
    put fx acct401k Stocks 100000.0
    let r = fund fx { monthOf (m 2027 6) 5000.0 with capRoom = Some 2000.0 }
    near 95000.0 (bal fx acct401k)
    isFalse "bankrupt" r.bankrupt

[<Fact>]
let ``REQ-MC-9.8 REQ-MC-9.5 when every permitted source is empty or stopped at the bracket fill, tax-deferred accounts are drawn beyond the bracket fill to meet the month's outflows`` () =
    // Primary 67 (born 15 January 1960), June 2027: the from-65 band, whose cap is the bracket fill.
    // Room under it 2,000; brokerage and Roth empty; 401k 100,000; outflows 5,000: the 401k pays all
    // 5,000 (95,000); not bankrupt.
    let fx = build (setup (LocalDate(1960, 1, 15)))
    put fx acct401k Stocks 100000.0
    let r = fund fx { monthOf (m 2027 6) 5000.0 with capRoom = Some 2000.0 }
    near 95000.0 (bal fx acct401k)
    isFalse "bankrupt" r.bankrupt

[<Fact>]
let ``REQ-MC-9.8 before 59½, with the brokerage and Roth basis empty and the rule-of-55 employer plan at the ACA cap, that plan is drawn beyond the cap before the spouse's IRA, its owner past 59½`` () =
    // Primary 57 with the rule of 55; spouse 62 (born 10 March 1965). Room 2,000; 401k 100,000, spouse
    // IRA 100,000; outflows 5,000: the 401k pays all 5,000 (95,000); the spouse's IRA is untouched.
    let fx = build (setup bornJan1970 |> withSpouse bornMar1965)
    put fx acct401k Stocks 100000.0
    put fx acctSpouseIra Stocks 100000.0
    fund fx { monthOf (m 2027 6) 5000.0 with capRoom = Some 2000.0 } |> ignore
    near 95000.0 (bal fx acct401k)
    near 100000.0 (bal fx acctSpouseIra)

[<Fact>]
let ``REQ-MC-9.8 before 59½, once the order is exhausted, the spouse's IRA, its owner past 59½, is drawn before the spouse's Roth IRA earnings`` () =
    // Primary 57, spouse 62. Brokerage, 401k and Roth basis empty; spouse IRA 3,000; spouse Roth IRA
    // 50,000, all earnings; outflows 5,000: spouse IRA 0, spouse Roth IRA pays 2,000 (48,000).
    let fx = build (setup bornJan1970 |> withSpouse bornMar1965)
    put fx acctSpouseIra Stocks 3000.0
    put fx acctSpouseRothIra Stocks 50000.0
    let r = fund fx (monthOf (m 2027 6) 5000.0)
    near 0.0 (bal fx acctSpouseIra)
    near 48000.0 (bal fx acctSpouseRothIra)
    isFalse "bankrupt" r.bankrupt

[<Fact>]
let ``REQ-MC-9.8 REQ-MC-9.13 when the order is exhausted, the other permitted tax-deferred accounts are drawn employer plans first, then by older owner, then by larger balance`` () =
    // Primary 61 (10 March 1966), spouse older, 63 (5 May 1964); with the spouse's own 401k and a
    // second IRA for the primary. Room 0 (at the ACA cap), brokerage and Roth empty. Primary 401k
    // 1,000; spouse 401k 1,000; spouse IRA 3,000; the primary's Rollover IRA 2,000 and Second IRA
    // 5,000. Outflows 6,500.
    // Expected order: spouse 401k (older owner's employer plan) 1,000; primary 401k 1,000; spouse IRA
    // (older owner's IRA, though smaller than the Second IRA) 3,000; then the primary's IRAs, larger
    // first: Second IRA 1,500 of its 5,000. Rollover IRA untouched.
    let fx =
        build { setup bornMar1966 with spouseBorn = bornMay1964; extra = [ spouse401k (); secondIra () ] }
    put fx acct401k Stocks 1000.0
    put fx acctSpouse401k Stocks 1000.0
    put fx acctSpouseIra Stocks 3000.0
    put fx acctRolloverIra Stocks 2000.0
    put fx acctSecondIra Stocks 5000.0
    let r = fund fx { monthOf (m 2027 6) 6500.0 with capRoom = Some 0.0 }
    near 0.0 (bal fx acctSpouse401k)
    near 0.0 (bal fx acct401k)
    near 0.0 (bal fx acctSpouseIra)
    near 3500.0 (bal fx acctSecondIra)
    near 2000.0 (bal fx acctRolloverIra)
    isFalse "bankrupt" r.bankrupt

[<Fact>]
let ``REQ-MC-9.8 before 59½, the primary Person's IRA is never drawn, and the Life is bankrupt in the first month the other sources cannot meet its outflows`` () =
    // Primary 57, no rule of 55 (the plan permits no partial withdrawals); brokerage 6,000; Rollover IRA
    // 100,000; outflows 5,000 a month. June: brokerage 1,000, not bankrupt. July: brokerage 0, 4,000
    // unmet, bankrupt. The IRA is untouched throughout.
    let fx = build (setup bornJan1970 |> noRuleOf55)
    put fx acctBrokerage Stocks 6000.0
    put fx acctRolloverIra Stocks 100000.0
    let june = fund fx (monthOf (m 2027 6) 5000.0)
    near 1000.0 (bal fx acctBrokerage)
    isFalse "bankrupt in June" june.bankrupt
    let july = fund fx (monthOf (m 2027 7) 5000.0)
    isTrue "bankrupt in July" july.bankrupt
    near 4000.0 (float july.unfunded)
    near 100000.0 (bal fx acctRolloverIra)

[<Fact>]
let ``REQ-MC-9.8 before 59½, an employer plan the rule of 55 does not cover is never drawn, and the Life is bankrupt in the first month the other sources cannot meet its outflows`` () =
    // Primary 57; the plan permits no partial withdrawals. Brokerage 6,000; 401k 100,000; outflows 5,000
    // a month. June not bankrupt (brokerage 1,000); July bankrupt with 4,000 unmet; the 401k untouched.
    let fx = build (setup bornJan1970 |> noRuleOf55)
    put fx acctBrokerage Stocks 6000.0
    put fx acct401k Stocks 100000.0
    let june = fund fx (monthOf (m 2027 6) 5000.0)
    near 1000.0 (bal fx acctBrokerage)
    isFalse "bankrupt in June" june.bankrupt
    let july = fund fx (monthOf (m 2027 7) 5000.0)
    isTrue "bankrupt in July" july.bankrupt
    near 4000.0 (float july.unfunded)
    near 100000.0 (bal fx acct401k)

[<Fact>]
let ``REQ-MC-9.8 a Life whose only remaining money is in the HSA is bankrupt in the first month its outflows other than qualified medical costs cannot be met`` () =
    // Primary (the HSA's holder) 67. Only the HSA holds money: 50,000. June: outflows 3,000, all
    // out-of-pocket medical costs; the HSA pays them, not bankrupt. July: outflows 3,500 of which 3,000
    // out-of-pocket; the HSA pays the 3,000 and nothing else, 500 unmet, bankrupt. HSA 44,000.
    let fx = build (setup (LocalDate(1960, 1, 15)))
    put fx acctHsa Stocks 50000.0
    let june = fund fx { monthOf (m 2027 6) 3000.0 with outOfPocket = 3000.0 }
    isFalse "bankrupt in June" june.bankrupt
    let july = fund fx { monthOf (m 2027 7) 3500.0 with outOfPocket = 3000.0 }
    isTrue "bankrupt in July" july.bankrupt
    near 500.0 (float july.unfunded)
    near 44000.0 (bal fx acctHsa)

[<Fact>]
let ``REQ-MC-9.8 a Life whose permitted withdrawals fall one cent short of a month's outflows is bankrupt in that month`` () =
    // Primary 57, no rule of 55; the brokerage holds 4,999.99 and nothing else is permitted. Outflows
    // 5,000.00: 0.01 unmet, bankrupt.
    let fx = build (setup bornJan1970 |> noRuleOf55)
    put fx acctBrokerage Stocks 4999.99
    put fx acctRolloverIra Stocks 100000.0
    let r = fund fx (monthOf (m 2027 6) 5000.0)
    isTrue "bankrupt" r.bankrupt
    near 0.01 (float r.unfunded)

[<Fact>]
let ``REQ-MC-9.8 a Life whose permitted withdrawals exactly meet a month's outflows is not bankrupt in that month`` () =
    // The brokerage holds exactly 5,000.00; outflows 5,000.00: met, brokerage 0, not bankrupt.
    let fx = build (setup bornJan1970 |> noRuleOf55)
    put fx acctBrokerage Stocks 5000.0
    put fx acctRolloverIra Stocks 100000.0
    let r = fund fx (monthOf (m 2027 6) 5000.0)
    isFalse "bankrupt" r.bankrupt
    near 0.0 (bal fx acctBrokerage)

// =============================================================================
// REQ-MC-9.13 — order among tax-deferred accounts
// =============================================================================

[<Fact>]
let ``REQ-MC-9.7 REQ-MC-9.3 before 59½, gains the brokerage realised earlier in the month count against the ACA cap room, so the rule-of-55 employer plan is drawn only up to the room they leave`` () =
    // Primary 57, rule of 55; ACA cap room 2,000. Brokerage stocks 1,000 with cost basis 200 (long-term);
    // 401k 100,000; Roth IRA 10,000, all basis. Outflows 5,000: the brokerage sells its 1,000, realising
    // 800 of gain, which leaves 1,200 of room; the 401k pays 1,200 (98,800), not 2,000; Roth basis pays
    // the other 2,800 (7,200). The order is not exhausted.
    let fx = build (setup bornJan1970)
    put fx acctBrokerage Stocks 1000.0
    LS.setSlotBasis (Ctx.positionSlot fx.ctx (idx fx acctBrokerage) Stocks) 200.0<usd> fx.s
    put fx acct401k Stocks 100000.0
    put fx acctRothIra Stocks 10000.0
    putBasis fx acctRothIra 10000.0
    let r = fund fx { monthOf (m 2027 6) 5000.0 with capRoom = Some 2000.0 }
    near 800.0 (float (r.shortTermGain + r.longTermGain))
    near 1200.0 (float r.withdrawnByAccount[idx fx acct401k])
    near 98800.0 (bal fx acct401k)
    near 7200.0 (bal fx acctRothIra)
    isFalse "order exhausted" r.orderExhausted

[<Fact>]
let ``REQ-MC-9.8 a month whose outflows a permitted account meets in full, its sale split between cash and bonds below the Equity Peak, does not exhaust the order even when the split leaves a rounding remainder`` () =
    // Primary 61, below the Peak, no cap. The Rollover IRA holds cash 1,125.74 and bonds 10,000; nothing
    // else. Outflows 3,722.28: the IRA pays them, 1,125.74 of cash and 2,596.54 of bonds (in floating
    // point the two parts sum to a hair under 3,722.28). The order is not exhausted and the Life is not
    // bankrupt.
    let fx = build (setup bornMar1966 |> belowPeak)
    put fx acctRolloverIra Cash 1125.74
    put fx acctRolloverIra Bonds 10000.0
    let r = fund fx (monthOf (m 2027 6) 3722.28)
    near (11125.74 - 3722.28) (bal fx acctRolloverIra)
    isFalse "order exhausted" r.orderExhausted
    isFalse "bankrupt" r.bankrupt

[<Fact>]
let ``REQ-MC-9.13 an employer plan is drawn before an IRA of the same owner holding a larger balance`` () =
    // Primary 61, no cap. 401k 10,000; Rollover IRA 50,000; outflows 4,000: 401k 6,000, IRA untouched.
    let fx = build (setup bornMar1966)
    put fx acct401k Stocks 10000.0
    put fx acctRolloverIra Stocks 50000.0
    fund fx (monthOf (m 2027 6) 4000.0) |> ignore
    near 6000.0 (bal fx acct401k)
    near 50000.0 (bal fx acctRolloverIra)

[<Fact>]
let ``REQ-MC-9.13 the younger owner's employer plan is drawn before the older owner's IRA`` () =
    // Primary 61 (younger), spouse 63 (older). Primary 401k 10,000; spouse IRA 50,000; outflows 4,000:
    // 401k 6,000; spouse IRA untouched.
    let fx = build (setup bornMar1966 |> withSpouse bornMay1964)
    put fx acct401k Stocks 10000.0
    put fx acctSpouseIra Stocks 50000.0
    fund fx (monthOf (m 2027 6) 4000.0) |> ignore
    near 6000.0 (bal fx acct401k)
    near 50000.0 (bal fx acctSpouseIra)

[<Fact>]
let ``REQ-MC-9.13 between two available employer plans, the older owner's is drawn before the younger owner's even when the younger owner's holds the larger balance`` () =
    // Spouse (63, older) has her own 401k, 10,000; primary (61) 401k 50,000; outflows 4,000: spouse
    // 401k 6,000; primary 401k untouched.
    let fx = build { setup bornMar1966 with spouseBorn = bornMay1964; extra = [ spouse401k () ] }
    put fx acctSpouse401k Stocks 10000.0
    put fx acct401k Stocks 50000.0
    fund fx (monthOf (m 2027 6) 4000.0) |> ignore
    near 6000.0 (bal fx acctSpouse401k)
    near 50000.0 (bal fx acct401k)

[<Fact>]
let ``REQ-MC-9.13 between two available IRAs, the older owner's is drawn before the younger owner's even when the younger owner's holds the larger balance`` () =
    // Spouse (63, older) IRA 10,000; primary (61) Rollover IRA 50,000; no employer plan money;
    // outflows 4,000: spouse IRA 6,000; Rollover IRA untouched.
    let fx = build (setup bornMar1966 |> withSpouse bornMay1964)
    put fx acctSpouseIra Stocks 10000.0
    put fx acctRolloverIra Stocks 50000.0
    fund fx (monthOf (m 2027 6) 4000.0) |> ignore
    near 6000.0 (bal fx acctSpouseIra)
    near 50000.0 (bal fx acctRolloverIra)

[<Fact>]
let ``REQ-MC-9.13 between one owner's two IRAs, the one with the larger balance at the withdrawal is drawn first`` () =
    // The primary's two IRAs: in the Start State the Rollover IRA (150,000) is far larger than the
    // Second IRA (5,000), but at the withdrawal the Rollover IRA holds 10,000 and the Second IRA
    // 20,000. Outflows 4,000: Second IRA 16,000; Rollover IRA untouched.
    let fx = build { setup bornMar1966 with extra = [ secondIra () ] }
    put fx acctRolloverIra Stocks 10000.0
    put fx acctSecondIra Stocks 20000.0
    fund fx (monthOf (m 2027 6) 4000.0) |> ignore
    near 16000.0 (bal fx acctSecondIra)
    near 10000.0 (bal fx acctRolloverIra)

[<Fact>]
let ``REQ-MC-9.13 REQ-MC-6.5 from the primary Person's 59½, the younger spouse's IRA is not drawn while the spouse is under 59½`` () =
    // Primary 61; spouse 48 (the exemplar's, born 3 September 1978). Only the spouse's IRA (50,000) and
    // the brokerage (3,000) hold money; outflows 5,000: brokerage 0, the spouse's IRA untouched, 2,000
    // unmet.
    let fx = build (setup bornMar1966)
    put fx acctBrokerage Stocks 3000.0
    put fx acctSpouseIra Stocks 50000.0
    let r = fund fx (monthOf (m 2027 6) 5000.0)
    near 0.0 (bal fx acctBrokerage)
    near 50000.0 (bal fx acctSpouseIra)
    near 2000.0 (float r.unfunded)

[<Fact>]
let ``REQ-MC-9.13 REQ-MC-6.5 the spouse's IRA is first drawn in the first month on whose first day the spouse is 59½, judged by the spouse's birthdate`` () =
    // Primary 61 (59½ since September 2025); spouse born 15 January 1968: 59½ on 15 July 2027, so on
    // the first day of August 2027 first. Brokerage 100,000; spouse IRA 50,000; outflows 5,000 a month.
    // July: the brokerage pays (95,000), the spouse's IRA untouched. August: the spouse's IRA pays
    // (45,000), the brokerage untouched.
    let fx = build (setup bornMar1966 |> withSpouse (LocalDate(1968, 1, 15)))
    put fx acctBrokerage Stocks 100000.0
    put fx acctSpouseIra Stocks 50000.0
    fund fx (monthOf (m 2027 7) 5000.0) |> ignore
    near 95000.0 (bal fx acctBrokerage)
    near 50000.0 (bal fx acctSpouseIra)
    fund fx (monthOf (m 2027 8) 5000.0) |> ignore
    near 95000.0 (bal fx acctBrokerage)
    near 45000.0 (bal fx acctSpouseIra)

[<Fact>]
let ``REQ-MC-6.5 REQ-MC-9.13 before the primary Person is 59½, the primary Person's IRA is not drawn though the older spouse is past 59½`` () =
    // Primary 57, no rule of 55; spouse 62. Brokerage 3,000; primary's Rollover IRA 50,000; outflows
    // 5,000: brokerage 0; the IRA untouched; 2,000 unmet.
    let fx = build (setup bornJan1970 |> withSpouse bornMar1965 |> noRuleOf55)
    put fx acctBrokerage Stocks 3000.0
    put fx acctRolloverIra Stocks 50000.0
    let r = fund fx (monthOf (m 2027 6) 5000.0)
    near 0.0 (bal fx acctBrokerage)
    near 50000.0 (bal fx acctRolloverIra)
    near 2000.0 (float r.unfunded)

[<Fact>]
let ``REQ-MC-9.3 REQ-MC-9.11 without the rollover, before 59½, under the rule of 55 the primary Person's designated Roth employer plan is drawn only after the brokerage, the rule-of-55 employer plan and Roth IRA contribution basis are empty, and then funds the rest`` () =
    // Primary 57 (born 15 January 1970; 55 in 2025, retired January 2027, partial withdrawals permitted: the
    // rule of 55 reaches the 401k and the designated Roth 401k); the policy does not roll. Brokerage 1,000;
    // 401k 2,000; Roth IRA 10,000 with basis 3,000; Roth 401k 60,000 with basis 15,000; Rollover IRA 50,000.
    // June, outflows 5,000: brokerage 0, 401k 0, Roth IRA basis 2,000 (8,000 left); the Roth 401k untouched.
    // July, outflows 5,000: the Roth IRA's last 1,000 of basis (7,000 left), then the Roth 401k 4,000
    // (56,000); the Rollover IRA untouched; nothing unmet.
    let check = Check()
    let fx = build (setup bornJan1970 |> withoutRollover)
    put fx acctBrokerage Stocks 1000.0
    put fx acct401k Stocks 2000.0
    put fx acctRothIra Stocks 10000.0
    putBasis fx acctRothIra 3000.0
    put fx acctRoth401k Stocks 60000.0
    putBasis fx acctRoth401k 15000.0
    put fx acctRolloverIra Stocks 50000.0
    let june = fund fx (monthOf (m 2027 6) 5000.0)
    check.Near(0.0, bal fx acctBrokerage)
    check.Near(0.0, bal fx acct401k)
    check.Near(8000.0, bal fx acctRothIra)
    check.Near(60000.0, bal fx acctRoth401k)
    check.Near(0.0, float june.unfunded)
    let july = fund fx (monthOf (m 2027 7) 5000.0)
    check.Near(7000.0, bal fx acctRothIra)
    check.Near(56000.0, bal fx acctRoth401k)
    check.Near(50000.0, bal fx acctRolloverIra)
    check.Near(0.0, float july.unfunded)

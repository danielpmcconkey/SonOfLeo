module Tests.Isolated.MonteCarlo.ProjectionLife

open Xunit
open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.StartState
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.RunTables
open Tests.Isolated.MonteCarlo.WorkingLife

module LS = Business.FinancialServices.MonteCarlo.LifeState
module Ctx = Business.FinancialServices.MonteCarlo.InitialState
module Exemplar = Tests.Helpers.MonteCarloExemplar

// The Projection Life: one Future lived from the as-of date with the primary Person working in every
// month of the search range, recording its state at the first of each candidate month. Run with
// ProjectionLife.run on the quiet exemplar (WorkingLife.fs) and a hand-built Future; the recorded state
// at a candidate is read back from its snapshot. Expected figures by hand.

type private Projected =
    { ctx: Ctx.Context
      output: ProjectionLife.ProjectionOutput }

let private project (rates: Rates) (searchStart: Month.Month) (searchEnd: Month.Month) (c: Configuration) : Projected =
    let h =
        household
            young
            { c with
                test =
                    { c.test with
                        searchStart = Some searchStart
                        searchEnd = searchEnd } }
    let ctx = Ctx.prepare h rules.Value settings.Value |> orFail
    let future = futureOf rates (Month.monthsFrom (firstMonth h) searchEnd + 1)
    let tables = tablesFor h future
    { ctx = ctx
      output = ProjectionLife.run ctx future tables 0 |> orFail }

let private recordedAt (p: Projected) (month: Month.Month) : LS.LifeState =
    LS.ofSnapshot p.ctx.layout p.output.snapshots[Month.monthsFrom p.output.record.firstCandidate month]

let private indexOf (p: Projected) (name: string) =
    p.ctx.runTables.accounts |> Array.find (fun a -> a.memberAccounts |> List.contains name) |> _.index

let private balanceAt (p: Projected) (name: string) (s: LS.LifeState) = float (LS.accountBalance (indexOf p name) s)

let private classIn (p: Projected) (name: string) (c: AssetClass) (s: LS.LifeState) =
    p.ctx.runTables.slots
    |> Array.filter (fun x -> x.account = indexOf p name && x.assetClass = c)
    |> Array.sumBy (fun x -> float (LS.slotValue x.index s))

let private tenPercent () = quiet () |> withPlan (fun p -> { p with pretaxDeferralPercent = 0.1 })

// =============================================================================
// Its months
// =============================================================================

[<Fact>]
let ``REQ-MC-6.1 the as-of month is simulated whole: its full month's salary deferrals and return are applied whatever the as-of day`` () =
    // As of 15 Dec 2026. Stocks +1% in December; 10% of 10,000 deferred, bought 80/20 after growth.
    // The 401k recorded at 1 Jan 2027: 400,000 × 1.01 + 100,000 + 1,000 = 505,000.
    let p = project { flat with stocks = 0.01 } (m 2027 1) (m 2027 6) (tenPercent ())
    near 505000.0 (balanceAt p plan (recordedAt p (m 2027 1)))

// =============================================================================
// Its records
// =============================================================================

[<Fact>]
let ``REQ-MC-6.1 a state is recorded at the first of each candidate month and at no other month`` () =
    // Candidates March to August 2027: six records, the first at March. The 401k (500,000 at the
    // start, 1,000 deferred each month, flat Future) at the first of candidate k holds the months
    // from December 2026 to the month before it: 500,000 + 1,000 × (3 + k).
    let p = project flat (m 2027 3) (m 2027 8) (tenPercent ())
    isTrue "first candidate" (p.output.record.firstCandidate = m 2027 3)
    sameInt 6 p.output.snapshots.Length
    sameInt 6 p.output.record.availableFunds.Length
    for k in 0..5 do
        near (500000.0 + 1000.0 * float (3 + k)) (balanceAt p plan (recordedAt p (m 2027 (3 + k))))

[<Fact>]
let ``REQ-MC-6.1 a candidate month's recorded holdings exclude that month's own return and contributions`` () =
    // Stocks +1% a month, bonds flat; 1,000 a month into the 401k, 800 stocks and 200 bonds after
    // growth. Stocks at 1 Mar 2027: December 400,000 × 1.01 + 800 = 404,800; January × 1.01 + 800 =
    // 409,648; February × 1.01 + 800 = 414,544.48 — not March's × 1.01 + 800. Bonds 100,600.
    let p = project { flat with stocks = 0.01 } (m 2027 1) (m 2027 6) (tenPercent ())
    let s = recordedAt p (m 2027 3)
    near 414544.48 (classIn p plan Stocks s)
    near 100600.0 (classIn p plan Bonds s)

[<Fact>]
let ``REQ-MC-6.1 a candidate month's recorded state holds every holding of every account that exists at the first of that month, and no other`` () =
    // Quiet, flat: nothing moves in December, so on 1 Jan 2027 every account holds exactly its Start
    // State lines, and all the holdings together are the 1,295,000 the lines total.
    let p = project flat (m 2027 1) (m 2027 6) (quiet ())
    let s = recordedAt p (m 2027 1)
    for entry in p.ctx.runTables.accounts do
        let lines =
            Exemplar.investmentAccounts
            |> List.filter (fun a -> entry.memberAccounts |> List.contains a.accountName)
            |> List.collect _.lines
            |> List.sumBy (fun l -> float l.marketValue)
        near lines (float (LS.accountBalance entry.index s))
    for slot in p.ctx.runTables.slots do
        match slot.source with
        | StartLine(account, security) ->
            let line =
                Exemplar.investmentAccounts
                |> List.find (fun a -> a.accountName = account)
                |> _.lines
                |> List.find (fun l -> l.securityName = security)
            near (float line.marketValue) (float (LS.slotValue slot.index s))
        | _ -> ()
    near 1295000.0 (p.ctx.runTables.slots |> Array.sumBy (fun x -> float (LS.slotValue x.index s)))

[<Fact>]
let ``REQ-MC-6.1 a brokerage holding's recorded cost basis is its Start State basis plus every purchase made in months before the candidate month`` () =
    // Start State brokerage basis 150,000 + 20,000 + 62,000 + 30,000 = 262,000. 500 a month bought
    // 90/10 in December to March: 2,000 more by 1 Apr 2027, 264,000; the new stock holding's basis
    // 4 × 450 = 1,800 and the Total Market line's still 150,000.
    let c =
        quiet ()
        |> withAccount brokerage (fun a ->
            { a with monthlyContribution = Some { amountToday = 500.0<usdToday>; indexation = FixedNominal } })
    let p = project flat (m 2027 1) (m 2027 6) c
    let s = recordedAt p (m 2027 4)
    let slots = p.ctx.layout.accountSlots[indexOf p brokerage]
    near 264000.0 (slots |> Array.sumBy (fun i -> float (LS.slotBasis i s)))
    let basisOf (source: SlotSource) (c: AssetClass) =
        p.ctx.runTables.slots
        |> Array.find (fun x -> x.account = indexOf p brokerage && x.source = source && x.assetClass = c)
        |> fun x -> float (LS.slotBasis x.index s)
    near 1800.0 (basisOf NewMoney Stocks)
    near 150000.0 (basisOf (StartLine("Example Joint Brokerage", "Example Total Market Index Fund")) Stocks)

[<Fact>]
let ``REQ-MC-6.1 the recorded household cash is the Start State cash plus every cash flow in months before the candidate month, and excludes that month's own flows`` () =
    // Household cash 18,000 + 42,000 − the settled 2,300 card = 57,700, earning 0.2% a month: at
    // 1 Mar 2027, after December, January and February, 57,700 × 1.002³ = 58,046.8928616.
    let p = project { flat with cash = 0.002 } (m 2027 1) (m 2027 6) (quiet ())
    near 58046.8928616 (float (LS.householdCash (recordedAt p (m 2027 3))))

[<Fact>]
let ``REQ-MC-6.1 a Roth IRA's recorded contribution basis is its Start State basis plus the contributions to it in months before the candidate month`` () =
    // Start State basis 45,000; 7,000 contributed in January 2027: 45,000 at 1 Jan, 52,000 at 1 Feb.
    let c =
        quiet ()
        |> withAccount "Example Roth IRA" (fun a -> { a with lumpContributions = [ { month = m 2027 1; amount = 7000.0<usd> } ] })
    let p = project flat (m 2027 1) (m 2027 6) c
    let roth = indexOf p "Example Roth IRA"
    near 45000.0 (float (LS.contributionBasis roth (recordedAt p (m 2027 1))))
    near 52000.0 (float (LS.contributionBasis roth (recordedAt p (m 2027 2))))

[<Fact>]
let ``REQ-MC-6.1 the recorded outstanding grants are exactly those granted before and vesting after the first of the candidate month`` () =
    // The exemplar's grants: 30,000 vesting 15 Mar 2027, 35,000 vesting 15 Mar 2028, and 40,000
    // granted each 15 March. At 1 Mar 2027: the 30,000 and 35,000. At 1 Apr 2027: the 35,000 and
    // March 2027's 40,000 (the 30,000 has vested).
    let c = quiet () |> withEmployment (fun e -> { e with grants = exemplarConfig.Value.employment.grants })
    let p = project flat (m 2027 1) (m 2027 6) c
    let held (month: Month.Month) =
        let s = recordedAt p month
        [ 0 .. p.ctx.grants.Length - 1 ]
        |> List.map (fun g -> float (LS.grantValue g s))
        |> List.filter (fun v -> v > 0.0)
        |> List.sort
    let march, april = held (m 2027 3), held (m 2027 4)
    sameInt 2 march.Length
    near 30000.0 march[0]
    near 35000.0 march[1]
    sameInt 2 april.Length
    near 35000.0 april[0]
    near 40000.0 april[1]

[<Fact>]
let ``REQ-MC-6.1 the recorded earnings record holds a figure for each completed year from the as-of year, and the candidate month's year's wages paid before its first day`` () =
    // Future earnings at the wage base: 2026's 184,500 and 2027's 192,300 (MonteCarloRules.md §8.3),
    // recorded by 1 Apr 2028, and no figure yet for 2028, which is not completed; 2028's wages
    // before 1 April: 3 × 10,000 less the 10% pre-tax deferral, 27,000 (REQ-MC-7.10's wages). The
    // years before the as-of year are the configuration's and are not part of the recorded state.
    let p = project flat (m 2027 1) (m 2028 6) (tenPercent ())
    let s = recordedAt p (m 2028 4)
    near 184500.0 (float (LS.earnings 2026 s))
    near 192300.0 (float (LS.earnings 2027 s))
    near 0.0 (float (LS.earnings 2028 s))
    near 27000.0 (float (LS.wagesSoFar s))

[<Fact>]
let ``REQ-MC-6.2 a candidate's record holds its available funds, a Roth account counted at its contribution basis while only that is available, its countable wealth, and the Life's cumulative inflation to it`` () =
    // Quiet, inflation 0.5% a month and no other movement; a young primary Person (born 1990) and the
    // spouse (born 1978) both under 59½. At 1 Mar 2027: available funds are household cash 57,700, the
    // brokerage 370,000, and the contribution bases of the Roth IRA (45,000 of its 90,000) and of the
    // Roth 401k (38,000 of 50,000, judged as the Roth IRA it is rolled into): 510,700; the 401k, IRAs
    // and spouse's Roth IRA (no basis) add nothing. Countable wealth is every holding but the HSA's
    // 25,000, plus cash: 1,295,000 − 25,000 + 57,700 = 1,327,700. Cumulative inflation from December
    // 2026 to March 2027: 1.005³ = 1.015075125.
    let p = project { flat with inflation = 0.005 } (m 2027 1) (m 2027 6) (quiet ())
    let k = Month.monthsFrom p.output.record.firstCandidate (m 2027 3)
    near 510700.0 (float p.output.record.availableFunds[k])
    near 1327700.0 (float p.output.record.countableWealth[k])
    near 1.015075125 p.output.record.cumulativeInflation[k]

[<Fact>]
let ``REQ-MC-6.1 a Projection Life given a Future that ends before the search range's last month fails with WorkingLifeFutureTooShort`` () =
    // Search range January to June 2027 from the as-of month December 2026: six months of Future are
    // needed (December to May); five are given.
    let h =
        household
            young
            { quiet () with
                test =
                    { (quiet ()).test with
                        searchStart = Some(m 2027 1)
                        searchEnd = m 2027 6 } }
    let ctx = Ctx.prepare h rules.Value settings.Value |> orFail
    let tables = tablesFor h (futureOf flat 6)
    match ProjectionLife.run ctx (futureOf flat 5) tables 0 with
    | Error(MonteCarloError.WorkingLifeFutureTooShort(from, through, _)) ->
        isTrue $"from {from}" (from = Month.toString (m 2026 12))
        isTrue $"through {through}" (through = Month.toString (m 2027 5))
    | Error e -> failwith $"another error: {(MonteCarloError.toAppError e).ToMessage()}"
    | Ok _ -> failwith "the Projection Life ran"

// =============================================================================
// What working life does not model
// =============================================================================

[<Fact>]
let ``REQ-MC-3.4 configured Floor Lines and earnings-funded Lump Sums take nothing from the Portfolio in a working month`` () =
    // The exemplar's Floor plus a 1,000-a-month line from January 2027, and a 15,000 earnings-funded
    // Lump Sum in March 2027; quiet and flat. The Portfolio (1,295,000 of holdings and 57,700 of cash)
    // is the same at every candidate from January to June 2027.
    let c =
        { quiet () with
            floor =
                exemplarConfig.Value.floor
                @ [ { name = "Invented line"
                      monthlyToday = 1000.0<usdToday>
                      indexation = ConsumerPrices
                      startsAt = StartsInMonth(m 2027 1)
                      endsAt = NoEnd
                      rentalExpenseOf = None } ]
            lumpSums =
                [ { name = "Invented gift"
                    amountToday = 15000.0<usdToday>
                    month = m 2027 3
                    funding = Earnings } ] }
    let p = project flat (m 2027 1) (m 2027 6) c
    for k in 1..6 do
        let s = recordedAt p (m 2027 k)
        let total = float (LS.householdCash s) + (p.ctx.runTables.slots |> Array.sumBy (fun x -> float (LS.slotValue x.index s)))
        near 1352700.0 total

[<Fact>]
let ``REQ-MC-3.4 no tax is charged to the Portfolio in a working month: each account changes by its return and contributions alone`` () =
    // Stocks +1%, bonds +0.5%, cash +0.2% a month. 10% pre-tax deferral (1,000: 800 stocks, 200 bonds
    // into the 401k) and a March bonus of 18,000 at take-home 0.5 (9,000: 8,100 stocks, 900 bonds into
    // the brokerage). In every month each class of each account ends at its start × (1 + return) plus
    // what was bought, and household cash at its start × 1.002.
    let c = tenPercent () |> fun c -> { c with employment = { c.employment with bonus = Some { percentOfPriorYearBase = 0.15; paidMonth = 3 } } }
    let rates =
        { flat with
            stocks = 0.01
            bonds = 0.005
            cash = 0.002 }
    let l = liveOn rates (household young c) (m 2027 6)
    let rate (c: AssetClass) =
        match c with
        | Stocks -> 0.01
        | Bonds -> 0.005
        | Cash -> 0.002
    let bought (name: string) (month: Month.Month) (c: AssetClass) =
        match name, c with
        | "Example 401k", Stocks -> 800.0
        | "Example 401k", Bonds -> 200.0
        | "Example Joint Brokerage", Stocks when month = m 2027 3 -> 8100.0
        | "Example Joint Brokerage", Bonds when month = m 2027 3 -> 900.0
        | _ -> 0.0
    let names =
        [ plan; rothPlan; brokerage; "Example Rollover IRA"; "Example Spouse IRA"; "Example Roth IRA"; "Example Spouse Roth IRA"; hsa ]
    for (w, _) in l.steps do
        let before, after = stateBefore l w.month, stateAfter l w.month
        for name in names do
            for c in AssetClass.all do
                near (classValue l name c before * (1.0 + rate c) + bought name w.month c) (classValue l name c after)
        near (float (LS.householdCash before) * 1.002) (float (LS.householdCash after))

[<Fact>]
let ``REQ-MC-8.1 no healthcare premium, out-of-pocket cost or HSA withdrawal is charged in any month before the Retirement Date`` () =
    // The exemplar's healthcare (premiums, out-of-pocket, supplemental all configured) and HSA paying
    // the family limit 9,000 less 1,000 employer: the HSA gains exactly 750 in every month of 2027 and
    // household cash never moves (flat Future, quiet otherwise).
    let c = quiet () |> withAccount hsa (fun a -> { a with hsaContribution = Some(LimitLessEmployer 1000.0<usdToday>) })
    let l = live (household young c) (m 2027 12)
    for month in monthsOf 2027 do
        near 750.0 (added l hsa month)
        near 57700.0 (float (LS.householdCash (stateAfter l month)))

// =============================================================================
// REQ-MC-6.1, 11.1, 12.1 — records at configured candidates only (follow-up build)
// =============================================================================

[<Fact>]
let ``REQ-MC-6.1 REQ-MC-11.1 REQ-MC-12.1 with candidate months configured, a Projection Life records its state, available funds, countable wealth and cumulative inflation at the first of each configured candidate month`` () =
    // Searched January to August 2027 with candidate months March and June: the candidates are 2027-03 and 2027-06.
    // The 401k (500,000, 1,000 deferred each month, flat Future) holds 500,000 + 1,000 × 3 at March's first and
    // 500,000 + 1,000 × 6 at June's. (Step 9 ruling, build lead: whether the record also holds other months is how it is
    // stored, not what REQ-MC-11.1 asks; the claim is the record at each configured candidate.)
    let check = Check()
    let c = { tenPercent () with test = { (tenPercent ()).test with candidateMonths = [ 3; 6 ] } }
    let p = project flat (m 2027 1) (m 2027 8) c
    let at (month: Month.Month) = Month.monthsFrom p.output.record.firstCandidate month
    for month, expected in [ m 2027 3, 503000.0; m 2027 6, 506000.0 ] do
        let k = at month
        check.True($"{Month.toString month} is recorded", (k >= 0 && k < p.output.snapshots.Length && k < p.output.record.availableFunds.Length && k < p.output.record.countableWealth.Length && k < p.output.record.cumulativeInflation.Length))
        check.Near(expected, balanceAt p plan (LS.ofSnapshot p.ctx.layout p.output.snapshots[k]))

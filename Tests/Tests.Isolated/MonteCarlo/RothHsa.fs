module Tests.Isolated.MonteCarlo.RothHsa

open Xunit
open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.RothWithdrawal
open Tests.Isolated.MonteCarlo.WorkingLife
open Tests.Isolated.MonteCarlo.Funding

module LS = Business.FinancialServices.MonteCarlo.LifeState
module Exemplar = Tests.Helpers.MonteCarloExemplar

// Roth access (REQ-MC-9.11) and the HSA (REQ-MC-9.12).
//
// How a Roth withdrawal is made up is read through RothWithdrawal.split (a Roth IRA, the rules
// data's ordering: contribution basis, then conversions oldest first, then earnings) and
// RothWithdrawal.splitEmployerPlan (a Roth employer plan without the rollover: basis and earnings in
// proportion to the balance, 26 USC 72(e)(8)). The rules data's five-year conversion period is 5
// (MonteCarloRules.md §3, 408A(d)(3)(F)). Which Roth money a month may draw, the rollover and the HSA
// are read through Funding.fundMonth and Rollover on the harness of Funding.fs. Figures by hand.

let private conversionYears = 5

let private usd (x: float) = x * 1.0<usd>

let private rothOf (r: Funding.FundedMonth) (fx: Fx) (name: string) : RothSplit =
    r.rothWithdrawals |> List.find (fun w -> w.account = idx fx name) |> _.split

// =============================================================================
// REQ-MC-9.11 — Roth IRA withdrawals
// =============================================================================

[<Fact>]
let ``REQ-MC-9.11 a Roth IRA withdrawal takes contribution basis before any earnings`` () =
    // Basis 10,000 of a 30,000 balance; 4,000 withdrawn: all 4,000 basis, nothing from earnings, 6,000
    // basis left.
    let s = split conversionYears false 2027 (usd 10000.0) [] (usd 30000.0) (usd 4000.0)
    near 4000.0 (float s.fromBasis)
    near 0.0 (float s.fromEarnings)
    near 6000.0 (float s.basisAfter)

[<Fact>]
let ``REQ-MC-9.11 a Roth IRA withdrawal within contribution basis before 59½ adds nothing to ordinary income and carries no additional tax`` () =
    // Owner under 59½; basis 10,000 of 30,000; 4,000 withdrawn: ordinary income 0, additional tax base 0.
    let s = split conversionYears false 2027 (usd 10000.0) [] (usd 30000.0) (usd 4000.0)
    near 0.0 (float s.ordinaryIncome)
    near 0.0 (float s.additionalTaxBase)

[<Fact>]
let ``REQ-MC-9.11 a Roth IRA withdrawal within contribution basis from 59½ adds nothing to ordinary income and carries no additional tax`` () =
    // Owner past 59½; the same withdrawal: ordinary income 0, additional tax base 0.
    let s = split conversionYears true 2027 (usd 10000.0) [] (usd 30000.0) (usd 4000.0)
    near 0.0 (float s.ordinaryIncome)
    near 0.0 (float s.additionalTaxBase)

[<Fact>]
let ``REQ-MC-9.11 a Roth IRA withdrawal larger than the remaining contribution basis is basis up to it and earnings for the rest, and a later withdrawal is all earnings`` () =
    // Basis 10,000 of 30,000; 12,000 withdrawn: 10,000 basis, 2,000 earnings, basis left 0. Then 3,000
    // more from the 18,000 left: all earnings.
    let first = split conversionYears true 2027 (usd 10000.0) [] (usd 30000.0) (usd 12000.0)
    near 10000.0 (float first.fromBasis)
    near 2000.0 (float first.fromEarnings)
    let later = split conversionYears true 2027 first.basisAfter [] (usd 18000.0) (usd 3000.0)
    near 0.0 (float later.fromBasis)
    near 3000.0 (float later.fromEarnings)

[<Fact>]
let ``REQ-MC-9.11 with the conversion parameter on, a Roth IRA withdrawal beyond contribution basis takes the older conversion before the later one, and both before earnings`` () =
    // Conversions exist only under the parameter on (REQ-MC-9.10): one of 2,000 in 2025 and an older
    // one of 3,000 in 2022, given later-first. Basis 1,000; balance 20,000. 5,000 withdrawn: basis
    // 1,000, then the 2022 conversion's 3,000, then 1,000 of 2025's; no earnings; 1,000 of 2025's
    // left. 3,000 more: 2025's last 1,000, then 2,000 earnings.
    let conversions = [ { year = 2025; remaining = usd 2000.0 }; { year = 2022; remaining = usd 3000.0 } ]
    let first = split conversionYears true 2030 (usd 1000.0) conversions (usd 20000.0) (usd 5000.0)
    near 1000.0 (float first.fromBasis)
    near 4000.0 (float first.fromConversions)
    near 0.0 (float first.fromEarnings)
    Assert.Equal<(int * float) list>([ 2025, 1000.0 ], first.conversionsAfter |> List.map (fun c -> c.year, float c.remaining))
    let later = split conversionYears true 2030 first.basisAfter first.conversionsAfter (usd 15000.0) (usd 3000.0)
    near 1000.0 (float later.fromConversions)
    near 2000.0 (float later.fromEarnings)

[<Fact>]
let ``REQ-MC-9.11 Roth IRA earnings withdrawn from 59½ are ordinary income and carry no additional tax`` () =
    // Owner past 59½, no basis; 3,000 withdrawn, all earnings: ordinary income 3,000; additional tax 0.
    let s = split conversionYears true 2027 (usd 0.0) [] (usd 30000.0) (usd 3000.0)
    near 3000.0 (float s.ordinaryIncome)
    near 0.0 (float s.additionalTaxBase)

[<Fact>]
let ``REQ-MC-9.11 REQ-MC-9.8 before its owner is 59½, Roth IRA earnings are never withdrawn, the Life going bankrupt instead`` () =
    // Primary 57, no rule of 55; only the Roth IRA holds money: 50,000 with basis 2,000. Outflows
    // 5,000: the basis 2,000 is drawn (48,000), no earnings; 3,000 unmet, bankrupt.
    let fx = build (setup bornJan1970 |> noRuleOf55)
    put fx acctRothIra Stocks 50000.0
    putBasis fx acctRothIra 2000.0
    let r = fund fx (monthOf (m 2027 6) 5000.0)
    near 48000.0 (bal fx acctRothIra)
    near 0.0 (float r.rothEarningsWithdrawn)
    isTrue "bankrupt" r.bankrupt
    near 3000.0 (float r.unfunded)

[<Fact>]
let ``REQ-MC-9.11 REQ-MC-6.5 the spouse's Roth IRA earnings, the spouse past 59½, are drawn while the primary Person is under 59½, as ordinary income with no additional tax`` () =
    // Primary 57, spouse 62. Only the spouse's Roth IRA holds money: 50,000, no basis. Outflows 5,000:
    // drawn from it (45,000), 5,000 earnings, ordinary income 5,000, additional tax base 0.
    let fx = build (setup bornJan1970 |> withSpouse bornMar1965 |> noRuleOf55)
    put fx acctSpouseRothIra Stocks 50000.0
    let r = fund fx (monthOf (m 2027 6) 5000.0)
    near 45000.0 (bal fx acctSpouseRothIra)
    let w = rothOf r fx acctSpouseRothIra
    near 5000.0 (float w.ordinaryIncome)
    near 0.0 (float w.additionalTaxBase)
    isFalse "bankrupt" r.bankrupt

[<Fact>]
let ``REQ-MC-9.11 REQ-MC-9.8 before its owner is 59½, a Roth IRA withdrawal of its whole contribution basis split between cash and bonds below the Equity Peak draws no earnings, not even a rounding remainder`` () =
    // Primary 57, no rule of 55, below the Peak. Only the Roth IRA holds money: cash 1,364.68 and bonds
    // 10,000, contribution basis 3,854.32. Outflows 5,000: the basis is drawn, 1,364.68 of cash and
    // 2,489.64 of bonds (in floating point the parts sum to a hair over 3,854.32). Earnings withdrawn and
    // the additional tax base are exactly 0; 1,145.68 unmet, bankrupt.
    let fx = build (setup bornJan1970 |> belowPeak |> noRuleOf55)
    put fx acctRothIra Cash 1364.68
    put fx acctRothIra Bonds 10000.0
    putBasis fx acctRothIra 3854.32
    let r = fund fx (monthOf (m 2027 6) 5000.0)
    Assert.Equal(0.0, float r.rothEarningsWithdrawn)
    Assert.Equal(0.0, float r.rothAdditionalTaxBase)
    near 1145.68 (float r.unfunded)
    isTrue "bankrupt" r.bankrupt

// =============================================================================
// REQ-MC-9.11 — the order among Roth accounts
// =============================================================================

let private secondRothIra () =
    extraAccount "Example Second Roth IRA" StartState.TaxTreatment.Roth Exemplar.primaryName HouseholdConfig.RothIra

[<Fact>]
let ``REQ-MC-9.11 among Roth accounts, a Roth IRA is drawn before a Roth employer plan holding a larger balance`` () =
    // Primary 61; the policy does not roll. Roth IRA 10,000; Roth 401k 60,000; nothing else. Outflows
    // 4,000: the Roth IRA pays (6,000); the Roth 401k untouched.
    let fx = build (setup bornMar1966 |> withoutRollover)
    put fx acctRothIra Stocks 10000.0
    put fx acctRoth401k Stocks 60000.0
    fund fx (monthOf (m 2027 6) 4000.0) |> ignore
    near 6000.0 (bal fx acctRothIra)
    near 60000.0 (bal fx acctRoth401k)

[<Fact>]
let ``REQ-MC-9.11 between two Roth IRAs, the older owner's is drawn before the younger owner's even when the younger owner's holds the larger balance`` () =
    // Primary 61, spouse 62, both past 59½. The primary's Roth IRA 50,000; the spouse's 10,000. Outflows
    // 4,000: the spouse's pays (6,000); the primary's untouched.
    let fx = build (setup bornMar1966 |> withSpouse bornMar1965)
    put fx acctRothIra Stocks 50000.0
    put fx acctSpouseRothIra Stocks 10000.0
    fund fx (monthOf (m 2027 6) 4000.0) |> ignore
    near 6000.0 (bal fx acctSpouseRothIra)
    near 50000.0 (bal fx acctRothIra)

[<Fact>]
let ``REQ-MC-9.11 between one owner's two Roth IRAs, the one with the larger balance at the withdrawal is drawn first`` () =
    // Primary 61, with a second Roth IRA. Roth IRA 10,000; the second 30,000. Outflows 4,000: the second
    // pays (26,000); the first untouched.
    let fx = build { setup bornMar1966 with extra = [ secondRothIra () ] }
    put fx acctRothIra Stocks 10000.0
    put fx "Example Second Roth IRA" Stocks 30000.0
    fund fx (monthOf (m 2027 6) 4000.0) |> ignore
    near 26000.0 (bal fx "Example Second Roth IRA")
    near 10000.0 (bal fx acctRothIra)

// =============================================================================
// REQ-MC-9.11 — the Roth employer plan
// =============================================================================

[<Fact>]
let ``REQ-MC-9.11 at the Retirement Date the baseline policy moves the whole Roth employer plan into its owner's Roth IRA, leaving the plan empty`` () =
    // The baseline rolls (exemplar policy). Roth 401k 60,000 (stocks); the primary's Roth IRA 90,000.
    // After: Roth 401k 0; Roth IRA 150,000; the spouse's Roth IRA (20,000) untouched.
    let fx = build (setup bornJan1970)
    put fx acctRoth401k Stocks 60000.0
    put fx acctRothIra Stocks 90000.0
    put fx acctSpouseRothIra Stocks 20000.0
    Rollover.rollRothEmployerPlan fx.ctx fx.s |> ignore
    near 0.0 (bal fx acctRoth401k)
    near 150000.0 (bal fx acctRothIra)
    near 20000.0 (bal fx acctSpouseRothIra)

[<Fact>]
let ``REQ-MC-9.11 the rolled Roth employer plan's basis is added to the Roth IRA's contribution basis, and its earnings are not`` () =
    // Roth 401k 60,000 with basis 38,000 (22,000 earnings); Roth IRA basis 45,000. After the rollover
    // the Roth IRA's basis is 45,000 + 38,000 = 83,000 (not 105,000); the plan's basis 0.
    let fx = build (setup bornJan1970)
    put fx acctRoth401k Stocks 60000.0
    putBasis fx acctRoth401k 38000.0
    put fx acctRothIra Stocks 90000.0
    putBasis fx acctRothIra 45000.0
    Rollover.rollRothEmployerPlan fx.ctx fx.s |> ignore
    near 83000.0 (basisOf fx acctRothIra)
    near 0.0 (basisOf fx acctRoth401k)

[<Fact>]
let ``REQ-MC-9.11 rolled Roth employer plan basis is withdrawn from the Roth IRA before 59½ free of tax and additional tax`` () =
    // Primary 57, no rule of 55. Roth 401k 20,000 with basis 15,000; the Roth IRA empty. Rolled: the Roth
    // IRA holds 20,000 with basis 15,000. Outflows 10,000: drawn from the rolled basis (10,000), Roth IRA
    // 10,000; ordinary income 0; additional tax base 0; not bankrupt.
    let fx = build (setup bornJan1970 |> noRuleOf55)
    put fx acctRoth401k Stocks 20000.0
    putBasis fx acctRoth401k 15000.0
    Rollover.rollRothEmployerPlan fx.ctx fx.s |> ignore
    let r = fund fx (monthOf (m 2027 6) 10000.0)
    near 10000.0 (bal fx acctRothIra)
    let w = rothOf r fx acctRothIra
    near 10000.0 (float w.fromBasis)
    near 0.0 (float w.ordinaryIncome)
    near 0.0 (float w.additionalTaxBase)
    isFalse "bankrupt" r.bankrupt

[<Fact>]
let ``REQ-MC-9.11 without the rollover, a Roth employer plan withdrawal before 59½ is basis and earnings in the proportion of the plan's basis to its balance, the earnings part ordinary income`` () =
    // Basis 15,000 of a 60,000 balance (one quarter); 8,000 withdrawn before 59½: 2,000 basis, 6,000
    // earnings, ordinary income 6,000.
    let s = splitEmployerPlan false false (usd 15000.0) (usd 60000.0) (usd 8000.0)
    near 2000.0 (float s.fromBasis)
    near 6000.0 (float s.fromEarnings)
    near 6000.0 (float s.ordinaryIncome)

[<Fact>]
let ``REQ-MC-9.11 without the rollover, from 59½, the earnings part of a Roth employer plan withdrawal is ordinary income with no additional tax`` () =
    // Primary 61; the policy does not roll. Only the Roth 401k holds money: 60,000 with basis 15,000.
    // Outflows 8,000: the plan pays (52,000); a quarter basis, 2,000; earnings 6,000, ordinary income
    // 6,000; additional tax base 0.
    let fx = build (setup bornMar1966 |> withoutRollover)
    put fx acctRoth401k Stocks 60000.0
    putBasis fx acctRoth401k 15000.0
    let r = fund fx (monthOf (m 2027 6) 8000.0)
    near 52000.0 (bal fx acctRoth401k)
    let w = rothOf r fx acctRoth401k
    near 6000.0 (float w.fromEarnings)
    near 6000.0 (float w.ordinaryIncome)
    near 0.0 (float w.additionalTaxBase)

[<Fact>]
let ``REQ-MC-9.11 REQ-MC-9.8 without the rollover, before 59½, the Roth employer plan is never drawn when the rule of 55 does not apply to it`` () =
    // Primary 57; the policy does not roll; the plan permits no partial withdrawals after separation, so
    // the rule of 55 applies to neither the 401k nor its designated Roth account (Q11, F4-9: where it
    // applies it now reaches the Roth account too). Brokerage 1,000; Roth 401k 60,000 with basis
    // 15,000; outflows 5,000: brokerage 0; the Roth 401k untouched; 4,000 unmet, bankrupt.
    let fx = build (setup bornJan1970 |> withoutRollover |> noRuleOf55)
    put fx acctBrokerage Stocks 1000.0
    put fx acctRoth401k Stocks 60000.0
    putBasis fx acctRoth401k 15000.0
    let r = fund fx (monthOf (m 2027 6) 5000.0)
    near 0.0 (bal fx acctBrokerage)
    near 60000.0 (bal fx acctRoth401k)
    isTrue "bankrupt" r.bankrupt
    near 4000.0 (float r.unfunded)

// =============================================================================
// REQ-MC-9.12 — the HSA
// =============================================================================

// The HSA's holder is the primary Person unless the test says otherwise. Holder born 10 March 1963 is
// 64 in June 2027; born 1 June 1962 turns 65 on 1 June 2027; born 15 June 1962 turns 65 on 15 June
// 2027 (64 on 1 June, 65 on 1 July). Primary 61 or older is past 59½: with no tax-deferred money,
// what the HSA does not pay comes from the brokerage.

let private hsaSetup (primaryBorn: LocalDate) =
    let fx = build (setup primaryBorn)
    put fx acctHsa Stocks 20000.0
    put fx acctBrokerage Stocks 10000.0
    fx

[<Fact>]
let ``REQ-MC-9.12 the HSA pays nothing before its holder's 65th birthday, the household's qualified medical costs being met from other sources`` () =
    // Holder 64. Outflows 3,000, all out-of-pocket: the HSA untouched (20,000), the brokerage pays
    // (7,000).
    let fx = hsaSetup (LocalDate(1963, 3, 10))
    fund fx { monthOf (m 2027 6) 3000.0 with outOfPocket = 3000.0 } |> ignore
    near 20000.0 (bal fx acctHsa)
    near 7000.0 (bal fx acctBrokerage)

[<Fact>]
let ``REQ-MC-9.12 REQ-MC-6.5 an HSA whose holder turns 65 on the 1st of a month pays that month's qualified medical costs`` () =
    // Holder turns 65 on 1 June 2027. June: 3,000 out-of-pocket; the HSA pays (17,000); the brokerage
    // untouched.
    let fx = hsaSetup (LocalDate(1962, 6, 1))
    fund fx { monthOf (m 2027 6) 3000.0 with outOfPocket = 3000.0 } |> ignore
    near 17000.0 (bal fx acctHsa)
    near 10000.0 (bal fx acctBrokerage)

[<Fact>]
let ``REQ-MC-9.12 REQ-MC-6.5 an HSA whose holder turns 65 on the 15th of a month pays none of that month's medical costs and pays from the next month`` () =
    // Holder turns 65 on 15 June 2027. June: 3,000 out-of-pocket from the brokerage (7,000); the HSA
    // untouched. July: the same costs from the HSA (17,000); the brokerage untouched.
    let fx = hsaSetup (LocalDate(1962, 6, 15))
    fund fx { monthOf (m 2027 6) 3000.0 with outOfPocket = 3000.0 } |> ignore
    near 20000.0 (bal fx acctHsa)
    near 7000.0 (bal fx acctBrokerage)
    fund fx { monthOf (m 2027 7) 3000.0 with outOfPocket = 3000.0 } |> ignore
    near 17000.0 (bal fx acctHsa)
    near 7000.0 (bal fx acctBrokerage)

[<Fact>]
let ``REQ-MC-9.12 REQ-MC-6.5 an HSA held by the spouse pays from the spouse's 65th birthday, not the primary Person's`` () =
    // The HSA held by the spouse. Spouse turns 65 on 1 June 2027, primary 61: the HSA pays June's 3,000
    // (17,000). Swapped (primary turns 65 on 1 June 2027, spouse 64 born 1 June 1963): the HSA pays
    // nothing (20,000), the brokerage pays.
    let spouseHolds (primaryBorn: LocalDate) (spouseBorn: LocalDate) =
        let fx = build { setup primaryBorn with spouseBorn = spouseBorn; hsaOwner = Exemplar.spouseName }
        put fx acctHsa Stocks 20000.0
        put fx acctBrokerage Stocks 10000.0
        fund fx { monthOf (m 2027 6) 3000.0 with outOfPocket = 3000.0 } |> ignore
        fx
    let spouse65 = spouseHolds bornMar1966 (LocalDate(1962, 6, 1))
    near 17000.0 (bal spouse65 acctHsa)
    let primary65 = spouseHolds (LocalDate(1962, 6, 1)) (LocalDate(1963, 6, 1))
    near 20000.0 (bal primary65 acctHsa)
    near 7000.0 (bal primary65 acctBrokerage)

[<Fact>]
let ``REQ-MC-9.12 from its holder's 65, the HSA pays the household's out-of-pocket medical costs in the month they arrive`` () =
    // Holder 67. 2,500 out-of-pocket arrives in June, outflows 2,500: the HSA pays 2,500 that month
    // (17,500); the brokerage untouched.
    let fx = hsaSetup (LocalDate(1960, 1, 15))
    let r = fund fx { monthOf (m 2027 6) 2500.0 with outOfPocket = 2500.0 }
    near 17500.0 (bal fx acctHsa)
    near 10000.0 (bal fx acctBrokerage)
    near 2500.0 (r.hsaWithdrawals |> List.sumBy (fun (_, w) -> float w.paysOutOfPocket))

[<Fact>]
let ``REQ-MC-9.12 from its holder's 65, the HSA pays both Persons' Medicare Part B and Part D premiums with their surcharges in the month they arrive`` () =
    // Holder 67, spouse 66 (born 1 April 1961). Each Person's invented Part B and Part D premiums with
    // surcharges, passed separately: 349.83 the holder's, 293.10 the spouse's, 642.93 for the household,
    // arriving in June as outflows of 642.93: the HSA pays all 642.93 (19,357.07), not the holder's 349.83
    // alone; the brokerage untouched.
    let fx = build (setup (LocalDate(1960, 1, 15)) |> withSpouse (LocalDate(1961, 4, 1)))
    put fx acctHsa Stocks 20000.0
    put fx acctBrokerage Stocks 10000.0
    let premiums: Funding.PersonPremiums list =
        [ { medicarePartsBAndD = usd 349.83; supplementalCoverage = usd 0.0; marketplace = usd 0.0 }
          { medicarePartsBAndD = usd 293.10; supplementalCoverage = usd 0.0; marketplace = usd 0.0 } ]
    let r = fund fx { monthOf (m 2027 6) 642.93 with premiums = premiums }
    near 19357.07 (bal fx acctHsa)
    near 10000.0 (bal fx acctBrokerage)
    near 642.93 (r.hsaWithdrawals |> List.sumBy (fun (_, w) -> float w.paysMedicare))

[<Fact>]
let ``REQ-MC-9.12 from its holder's 65, the HSA pays neither supplemental coverage nor marketplace premiums`` () =
    // Holder 67, the spouse 48 on the marketplace. June's premiums: the holder's Part B and D 300 and
    // supplemental coverage 440; the spouse's marketplace premium 560; outflows 1,300, no other costs.
    // The HSA pays the 300 only (19,700); the brokerage pays the supplemental and marketplace 1,000
    // (9,000).
    let fx = hsaSetup (LocalDate(1960, 1, 15))
    let premiums: Funding.PersonPremiums list =
        [ { medicarePartsBAndD = usd 300.0; supplementalCoverage = usd 440.0; marketplace = usd 0.0 }
          { medicarePartsBAndD = usd 0.0; supplementalCoverage = usd 0.0; marketplace = usd 560.0 } ]
    fund fx { monthOf (m 2027 6) 1300.0 with premiums = premiums } |> ignore
    near 19700.0 (bal fx acctHsa)
    near 9000.0 (bal fx acctBrokerage)

[<Fact>]
let ``REQ-MC-9.12 an HSA holding less than a month's qualified medical costs pays what it holds, and the rest is funded from other sources`` () =
    // Holder 67; HSA 1,000; 3,000 out-of-pocket: the HSA pays 1,000 (0), the brokerage 2,000 (8,000).
    let fx = build (setup (LocalDate(1960, 1, 15)))
    put fx acctHsa Stocks 1000.0
    put fx acctBrokerage Stocks 10000.0
    let r = fund fx { monthOf (m 2027 6) 3000.0 with outOfPocket = 3000.0 }
    near 0.0 (bal fx acctHsa)
    near 8000.0 (bal fx acctBrokerage)
    isFalse "bankrupt" r.bankrupt

[<Fact>]
let ``REQ-MC-9.12 the HSA never reimburses the unreimbursed total, its balance falling only by the qualified medical costs it pays as they arrive`` () =
    // Holder 67; HSA 20,000 with an unreimbursed total of 4,500. June's outflows 6,000, 1,000 of them
    // out-of-pocket: the HSA pays the 1,000 (19,000), nothing toward the 4,500, which stays; the
    // brokerage pays the other 5,000 (5,000).
    let fx = hsaSetup (LocalDate(1960, 1, 15))
    LS.setHsaUnreimbursed (usd 4500.0) fx.s
    fund fx { monthOf (m 2027 6) 6000.0 with outOfPocket = 1000.0 } |> ignore
    near 19000.0 (bal fx acctHsa)
    near 4500.0 (float (LS.hsaUnreimbursed fx.s))
    near 5000.0 (bal fx acctBrokerage)

let private secondRoth401k () =
    extraAccount "Example Second Roth 401k" StartState.TaxTreatment.Roth Exemplar.primaryName HouseholdConfig.RothEmployerPlan

[<Fact>]
let ``REQ-MC-9.11 without the rollover, under the rule of 55, the earnings part of a withdrawal before 59½ from the Roth employer plan named for the primary Person's Roth deferrals is ordinary income with no additional tax`` () =
    // Primary born 15 January 1970: 57 in June 2027, 55 in 2025, retired January 2027 with a plan permitting
    // partial withdrawals, so the rule of 55 reaches the 401k and its designated Roth account (the exemplar
    // names Example Roth 401k for the Roth deferrals). The policy does not roll. Only the Roth 401k holds
    // money: 60,000 with basis 15,000. Outflows 8,000: the plan pays (52,000); a quarter basis, 2,000;
    // earnings 6,000, ordinary income 6,000; additional tax base 0; not bankrupt.
    let check = Check()
    let fx = build (setup bornJan1970 |> withoutRollover)
    put fx acctRoth401k Stocks 60000.0
    putBasis fx acctRoth401k 15000.0
    let r = fund fx (monthOf (m 2027 6) 8000.0)
    check.Near(52000.0, bal fx acctRoth401k)
    let w = rothOf r fx acctRoth401k
    check.Near(2000.0, float w.fromBasis)
    check.Near(6000.0, float w.fromEarnings)
    check.Near(6000.0, float w.ordinaryIncome)
    check.Near(0.0, float w.additionalTaxBase)
    check.True("not bankrupt", not r.bankrupt)

[<Fact>]
let ``REQ-MC-9.11 REQ-MC-9.8 without the rollover, under the rule of 55, a Roth employer plan other than the one named for the primary Person's Roth deferrals is never drawn before its owner is 59½`` () =
    // As above (the rule of 55 applies), with a second Roth employer plan of the primary Person's, not the
    // one the configuration names for the Roth deferrals. Brokerage 1,000; the named Roth 401k empty; the
    // second 60,000 with basis 15,000. Outflows 5,000: brokerage 0; the second untouched; 4,000 unmet,
    // bankrupt.
    let check = Check()
    let fx = build ({ setup bornJan1970 with extra = [ secondRoth401k () ] } |> withoutRollover)
    put fx acctBrokerage Stocks 1000.0
    put fx "Example Second Roth 401k" Stocks 60000.0
    putBasis fx "Example Second Roth 401k" 15000.0
    let r = fund fx (monthOf (m 2027 6) 5000.0)
    check.Near(0.0, bal fx acctBrokerage)
    check.Near(60000.0, bal fx "Example Second Roth 401k")
    check.True("bankrupt", r.bankrupt)
    check.Near(4000.0, float r.unfunded)

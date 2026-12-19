module Tests.Isolated.MonteCarlo.RmdConversion

open Xunit
open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.RothWithdrawal
open Tests.Isolated.MonteCarlo.WorkingLife
open Tests.Isolated.MonteCarlo.RetirementMonth

module Exemplar = Tests.Helpers.MonteCarloExemplar
module LS = Business.FinancialServices.MonteCarlo.LifeState
module RM = Business.FinancialServices.MonteCarlo.RetirementMonth
module TS = Business.FinancialServices.MonteCarlo.TaxSettlement
module PV = Business.FinancialServices.MonteCarlo.PlanValues
module F = Tests.Isolated.MonteCarlo.Funding

// Required minimum distributions (REQ-MC-9.9) and Roth conversions with their five-year clock (REQ-MC-9.10).
//
// On RetirementMonth.fs's harness. December's top-up is read through Rmd.topUp (as the retirement month's
// rmdTopUp step calls it) with each account's prior December 31 balance and the year's withdrawals given, or
// through the retirement month's rmdTopUp on a tax year started at the Retirement Date. Conversions are made by
// the retirement month's convertToRoth, and the clock read through the Roth IRA's withdrawal split with the rules
// data's five taxable years (MonteCarloRules.md §2).
//
// Rules data §4: RMD age 73 for a birth year of 1951 to 1959, 75 from 1960; Uniform Lifetime divisors 73 → 26.5,
// 75 → 24.6, 76 → 23.7. A Person born 10 March 1952 reaches 75 in 2027: 100,000 / 24.6 = 4,065.0406504 and
// 50,000 / 24.6 = 2,032.5203252.

let private born1952 = LocalDate(1952, 3, 10)

let private conversionYears = 5

/// December's top-up in a year, the given accounts' prior December 31 balances and withdrawals by name.
let private topUpIn (fx: F.Fx) (year: int) (prior: (string * float) list) (withdrawn: (string * float) list) =
    let n = fx.ctx.runTables.accounts.Length
    let byName (pairs: (string * float) list) =
        let a = Array.create n 0.0<usd>
        for name, amount in pairs do
            a[F.idx fx name] <- usd amount
        a
    Rmd.topUp fx.ctx (m year 1) (m year 12) true (byName prior) (byName withdrawn) fx.s |> orFail

let private distributedFrom (fx: F.Fx) (top: Rmd.TopUp) (name: string) : float =
    top.distributions
    |> List.tryFind (fun d -> d.account = F.idx fx name)
    |> Option.map (fun d -> float d.distributed)
    |> Option.defaultValue 0.0

// =============================================================================
// REQ-MC-9.9 — required minimum distributions
// =============================================================================

[<Fact>]
let ``REQ-MC-9.9 an account's minimum for a year is its prior December 31 balance divided by the rules data's divisor for the age its owner reaches in the year`` () =
    // Born 10 March 1952, 75 in 2027: a prior December 31 balance of 100,000 gives 4,065.0406504. In the Life: the
    // IRA holds 100,000 on 31 December 2026 and grows 1% a month January to June 2027 (106,152.02 at a July 2027
    // Retirement Date); December 2027 distributes the minimum of the 31 December 2026 balance, 4,065.0406504.
    near 4065.0406504 (float (Rmd.minimumFor rules.Value born1952 2027 (usd 100000.0) |> orFail))
    let future = zeroFuture ()
    for k in at 2027 1 .. at 2027 6 do
        future.stockTotal[k] <- 0.01
    let fx = buildOn (F.setup born1952) future
    F.put fx F.acctRolloverIra Stocks 100000.0
    work fx future (monthsBetween (m 2026 12) (m 2027 6)) |> ignore
    let r = retire fx future (m 2027 7) false
    let top, _ = RM.rmdTopUp r (m 2027 12) (taxStart fx (m 2027 7)) fx.s |> orFail
    near 4065.0406504 (distributedFrom fx top F.acctRolloverIra)

[<Fact>]
let ``REQ-MC-9.9 a Person's first required distribution is in the year they reach the rules data's RMD age for their year of birth, and none is taken in any earlier year`` () =
    // Born 10 May 1959 (RMD age 73): none in 2031, 100,000 / 26.5 = 3,773.5849057 in 2032. Born 10 May 1960
    // (75): none in 2034, 100,000 / 24.6 = 4,065.0406504 in 2035.
    let minimum (born: LocalDate) (year: int) = float (Rmd.minimumFor rules.Value born year (usd 100000.0) |> orFail)
    near 0.0 (minimum (LocalDate(1959, 5, 10)) 2031)
    near 3773.5849057 (minimum (LocalDate(1959, 5, 10)) 2032)
    near 0.0 (minimum (LocalDate(1960, 5, 10)) 2034)
    near 4065.0406504 (minimum (LocalDate(1960, 5, 10)) 2035)

[<Fact>]
let ``REQ-MC-9.9 a Person born on January 1 reaches the RMD age on that birthday, so the first required distribution is in that birthday's year and none is taken in the year before`` () =
    // Born 1 January 1952 (RMD age 73): 73 on 1 January 2025, so none in 2024 and 100,000 / 26.5 =
    // 3,773.5849057 in 2025; in 2027 the age is 75 (divisor 24.6): 4,065.0406504.
    let born = LocalDate(1952, 1, 1)
    let minimum (year: int) = float (Rmd.minimumFor rules.Value born year (usd 100000.0) |> orFail)
    near 0.0 (minimum 2024)
    near 3773.5849057 (minimum 2025)
    near 4065.0406504 (minimum 2027)

[<Fact>]
let ``REQ-MC-9.9 in a year after the Retirement Date's, an account's minimum is its balance at the previous December 31, after that year's growth and distribution, over the year's divisor`` () =
    // Born 10 March 1952; the IRA 100,000 on 31 December 2026, Retirement Date July 2027; it grows 1% a month July
    // to December 2027 (106,152.0150601) and December 2027 distributes 4,065.0406504 (100,000 / 24.6). The 2027
    // settlement's true-up (the tax the distribution adds above the wages before July) is paid from household
    // cash (10,000), so 31 December 2027's balance is 102,086.9744097. In December 2028 (age 76, divisor 23.7),
    // nothing withdrawn in the year, the minimum distributed is 102,086.9744097 / 23.7 = 4,307.4672747.
    let future = zeroFuture ()
    for k in at 2027 7 .. at 2027 12 do
        future.stockTotal[k] <- 0.01
    let fx = buildOn (F.setup born1952) future
    F.put fx F.acctRolloverIra Stocks 100000.0
    work fx future (monthsBetween (m 2026 12) (m 2027 6)) |> ignore
    F.putCash fx 10000.0
    let r = retire fx future (m 2027 7) false
    for month in monthsBetween (m 2027 7) (m 2027 12) do
        RM.grow future month fx.s |> ignore
    let _, t = RM.rmdTopUp r (m 2027 12) (taxStart fx (m 2027 7)) fx.s |> orFail
    let _, t2028 = RM.settle r None t fx.s |> orFail
    near 102086.9744097 (float t2028.priorDecember31[F.idx fx F.acctRolloverIra])
    let top, _ = RM.rmdTopUp r (m 2028 12) t2028 fx.s |> orFail
    near 4307.4672747 (distributedFrom fx top F.acctRolloverIra)

/// The primary Person born 1952 with the Rollover IRA (100,000) and a second IRA (50,000).
let private twoIras () =
    let fx = buildOn ({ F.setup born1952 with extra = [ F.secondIra () ] }) (zeroFuture ())
    F.put fx F.acctRolloverIra Stocks 100000.0
    F.put fx F.acctSecondIra Stocks 50000.0
    fx

let private twoPrior = [ F.acctRolloverIra, 100000.0; F.acctSecondIra, 50000.0 ]

[<Fact>]
let ``REQ-MC-9.9 each of a Person's tax-deferred accounts has its own minimum from its own prior December 31 balance`` () =
    // 2027, nothing withdrawn: the Rollover IRA distributes 4,065.0406504, the second IRA 2,032.5203252.
    let fx = twoIras ()
    let top = topUpIn fx 2027 twoPrior []
    near 4065.0406504 (distributedFrom fx top F.acctRolloverIra)
    near 2032.5203252 (distributedFrom fx top F.acctSecondIra)

[<Fact>]
let ``REQ-MC-9.9 withdrawals from one of a Person's tax-deferred accounts do not count toward another account's minimum`` () =
    // 5,000 withdrawn from the Rollover IRA in the year, more than its own minimum: it distributes nothing more;
    // the second IRA still distributes its whole 2,032.5203252.
    let fx = twoIras ()
    let top = topUpIn fx 2027 twoPrior [ F.acctRolloverIra, 5000.0 ]
    near 0.0 (distributedFrom fx top F.acctRolloverIra)
    near 2032.5203252 (distributedFrom fx top F.acctSecondIra)

[<Fact>]
let ``REQ-MC-9.9 an account whose withdrawals in the year met its minimum distributes nothing more in December`` () =
    // 4,065.05 withdrawn from the Rollover IRA (its minimum 4,065.0406504): nothing distributed, balance 100,000.
    let fx = twoIras ()
    let top = topUpIn fx 2027 twoPrior [ F.acctRolloverIra, 4065.05; F.acctSecondIra, 2032.53 ]
    near 0.0 (distributedFrom fx top F.acctRolloverIra)
    near 100000.0 (F.bal fx F.acctRolloverIra)

[<Fact>]
let ``REQ-MC-9.9 in December an account whose withdrawals in the year fell short of its minimum distributes exactly the shortfall`` () =
    // 1,000 withdrawn against 4,065.0406504: 3,065.0406504 distributed; the IRA 96,934.9593496.
    let fx = twoIras ()
    let top = topUpIn fx 2027 twoPrior [ F.acctRolloverIra, 1000.0; F.acctSecondIra, 2032.53 ]
    near 3065.0406504 (distributedFrom fx top F.acctRolloverIra)
    near 96934.9593496 (F.bal fx F.acctRolloverIra)

[<Fact>]
let ``REQ-MC-9.9 the December distribution counts in the year's ordinary income and is taxed in that December's settlement`` () =
    // Born 1952, the IRA 2,460,000 on its prior December 31, Retirement Date January 2027: December distributes
    // 2,460,000 / 24.6 = 100,000, the year's only income. Deductions 33,200 + 1,700 (65 or older) + 6,000 (senior)
    // = 40,900: federal 2,560 + 12% × (59,100 − 25,600) = 6,580; state (100,000 − 25,500) × 3.49% = 2,600.05.
    // With no instalments paid, December's settlement owes 9,180.05.
    let future = zeroFuture ()
    let fx = buildOn (F.setup born1952) future
    F.put fx F.acctRolloverIra Stocks 2460000.0
    // Retired at the as-of month's end with no working month lived: the balance put in is the Start State's, which
    // stands as the prior December 31 balance.
    LS.recordDecember31Balances fx.s
    let r = retire fx future (m 2027 1) false
    let _, t = RM.rmdTopUp r (m 2027 12) (taxStart fx (m 2027 1)) fx.s |> orFail
    near 100000.0 (float t.income.taxDeferredDistributions)
    let settlement, _ = RM.settle r None t fx.s |> orFail
    near 9180.05 (float settlement.trueUp)

[<Fact>]
let ``REQ-MC-9.9 the part of a December distribution beyond the year's outflows is bought into the brokerage, adding its amount to cost basis`` () =
    // December 2027's 4,065.0406504 from the Rollover IRA (the second IRA's prior balance taken as 0) is bought as
    // brokerage stocks: the brokerage 0 →
    // 4,065.0406504, its stocks' cost basis 0 → 4,065.0406504.
    let fx = twoIras ()
    topUpIn fx 2027 [ F.acctRolloverIra, 100000.0 ] [] |> ignore
    near 4065.0406504 (F.bal fx F.acctBrokerage)
    near 4065.0406504 (basisIn fx F.acctBrokerage Stocks)

[<Fact>]
let ``REQ-MC-9.9 Roth IRA and Roth employer plan accounts distribute nothing, whatever their owner's age`` () =
    // Born 1952 (75): the Roth IRA 100,000 and the Roth 401k 50,000 on their prior December 31; nothing
    // distributed, both unchanged.
    let fx = buildOn (F.setup born1952) (zeroFuture ())
    F.put fx F.acctRothIra Stocks 100000.0
    F.put fx F.acctRoth401k Stocks 50000.0
    let top = topUpIn fx 2027 [ F.acctRothIra, 100000.0; F.acctRoth401k, 50000.0 ] []
    near 0.0 (float top.total)
    near 100000.0 (F.bal fx F.acctRothIra)
    near 50000.0 (F.bal fx F.acctRoth401k)

[<Fact>]
let ``REQ-MC-9.9 no required distribution is taken before the Retirement Date, even from the accounts of a Person past their RMD age`` () =
    // Born 1952 (75 in 2027) and still working through December 2027: the IRA 100,000 is unchanged.
    let future = zeroFuture ()
    let fx = buildOn (F.setup born1952) future
    F.put fx F.acctRolloverIra Stocks 100000.0
    work fx future (monthsBetween (m 2026 12) (m 2027 12)) |> ignore
    near 100000.0 (F.bal fx F.acctRolloverIra)

[<Fact>]
let ``REQ-MC-9.9 in the Retirement Date's year an account whose owner has reached the RMD age distributes its whole year's minimum by December, not a share for the months from the Retirement Date`` () =
    // Born 1952, the IRA 100,000 and prices and returns flat; Retirement Date July 2027: December distributes the
    // whole 4,065.0406504 (not half, 2,032.52).
    let future = zeroFuture ()
    let fx = buildOn (F.setup born1952) future
    F.put fx F.acctRolloverIra Stocks 100000.0
    work fx future (monthsBetween (m 2026 12) (m 2027 6)) |> ignore
    let r = retire fx future (m 2027 7) false
    let top, _ = RM.rmdTopUp r (m 2027 12) (taxStart fx (m 2027 7)) fx.s |> orFail
    near 4065.0406504 (distributedFrom fx top F.acctRolloverIra)

// =============================================================================
// REQ-MC-9.10 — Roth conversions
// =============================================================================

/// The policy's conversion parameter: the amount to convert in each year named, none in any other.
let private conversions (byYear: (int * float) list) (c: Configuration) =
    { c with policy = { c.policy with rothConversions = byYear |> List.map (fun (y, a) -> y, usd a) |> Map.ofList } }

/// The primary Person (57) with the Rollover IRA 100,000, Retirement Date January 2027.
let private converting (setup: F.Setup) =
    let future = zeroFuture ()
    let fx = buildOn setup future
    F.put fx F.acctRolloverIra Stocks 100000.0
    let r = retire fx future (m 2027 1) false
    fx, r, taxStart fx (m 2027 1)

let private rothConversionsOf (fx: F.Fx) (t: TS.TaxState) = t.rothConversions[F.idx fx F.acctRothIra]

[<Fact>]
let ``REQ-MC-9.10 under the baseline policy no Roth conversion is made in any year`` () =
    // The baseline's parameter names no year: nothing is converted in 2027 to 2030; the IRA stays 100,000, the
    // Roth IRA 0.
    let fx, r, t = converting (F.setup F.bornJan1970)
    for year in 2027..2030 do
        let converted, _ = RM.convertToRoth r { t with year = year } fx.s
        near 0.0 (float converted.total)
    near 100000.0 (F.bal fx F.acctRolloverIra)
    near 0.0 (F.bal fx F.acctRothIra)

[<Fact>]
let ``REQ-MC-9.10 in a year the policy's conversion parameter calls for one, the tax-deferred account falls and the Roth IRA rises by the planned amount`` () =
    // The parameter names 20,000 for 2027: the IRA 100,000 → 80,000, the Roth IRA 0 → 20,000.
    let fx, r, t = converting (F.setup F.bornJan1970 |> configure (conversions [ 2027, 20000.0 ]))
    RM.convertToRoth r t fx.s |> ignore
    near 80000.0 (F.bal fx F.acctRolloverIra)
    near 20000.0 (F.bal fx F.acctRothIra)

[<Fact>]
let ``REQ-MC-9.10 a conversion parameter set for one year converts in that year and in no other`` () =
    // The parameter names 20,000 for 2028 only. Each year 2027 to 2030 is offered in turn: 2027 converts nothing,
    // 2028 converts 20,000 (the IRA 100,000 → 80,000, the Roth IRA 0 → 20,000), 2029 and 2030 nothing more.
    let fx, r, t = converting (F.setup F.bornJan1970 |> configure (conversions [ 2028, 20000.0 ]))
    let convertedIn (year: int) = float (fst (RM.convertToRoth r { t with year = year } fx.s)).total
    near 0.0 (convertedIn 2027)
    near 20000.0 (convertedIn 2028)
    near 0.0 (convertedIn 2029)
    near 0.0 (convertedIn 2030)
    near 80000.0 (F.bal fx F.acctRolloverIra)
    near 20000.0 (F.bal fx F.acctRothIra)

[<Fact>]
let ``REQ-MC-9.10 a conversion's amount counts in its year's ordinary income`` () =
    // 50,000 converted in 2027, nothing else: ordinary income 50,000 of conversions, ordinary taxable income
    // 50,000 − 33,200 = 16,800.
    let fx, r, t = converting (F.setup F.bornJan1970 |> configure (conversions [ 2027, 50000.0 ]))
    let _, t = RM.convertToRoth r t fx.s
    near 50000.0 (float t.income.rothConversions)
    near 16800.0 (float (TS.yearTax r.settings t |> orFail).result.ordinaryTaxableIncome)

/// A 20,000 conversion in 2027 into the Roth IRA, its taxable amount still held there (the parameter also names
/// 15,000 for 2030, converted only by the test that lives 2030).
let private convertedIn2027 () =
    let fx, r, t = converting (F.setup F.bornJan1970 |> configure (conversions [ 2027, 20000.0; 2030, 15000.0 ]))
    let _, t = RM.convertToRoth r t fx.s
    fx, r, t

[<Fact>]
let ``REQ-MC-9.10 a withdrawal of a conversion's taxable amount before 59½, within the five taxable years beginning with the conversion year, is judged to carry the rules data's additional tax`` () =
    // 2027's conversion withdrawn in 2031, the fifth taxable year, before 59½: all 10,000 withdrawn is the
    // additional tax's base, and none of the conversion can be drawn free of it.
    let fx, _, t = convertedIn2027 ()
    let conversions = rothConversionsOf fx t
    let s = split conversionYears false 2031 0.0<usd> conversions (usd 20000.0) (usd 10000.0)
    near 10000.0 (float s.additionalTaxBase)
    near 0.0 (float (withoutAdditionalTax conversionYears false 2031 0.0<usd> conversions (usd 20000.0)))

[<Fact>]
let ``REQ-MC-9.10 a withdrawal of a conversion's taxable amount before 59½, after the five taxable years beginning with the conversion year, carries no additional tax`` () =
    // The same withdrawal in 2032: base 0.
    let fx, _, t = convertedIn2027 ()
    let s = split conversionYears false 2032 0.0<usd> (rothConversionsOf fx t) (usd 20000.0) (usd 10000.0)
    near 0.0 (float s.additionalTaxBase)

[<Fact>]
let ``REQ-MC-9.10 a withdrawal of a conversion's taxable amount at or after 59½, within the five taxable years beginning with the conversion year, carries no additional tax`` () =
    // In 2029 from 59½: base 0.
    let fx, _, t = convertedIn2027 ()
    let s = split conversionYears true 2029 0.0<usd> (rothConversionsOf fx t) (usd 20000.0) (usd 10000.0)
    near 0.0 (float s.additionalTaxBase)

[<Fact>]
let ``REQ-MC-9.10 each conversion has its own clock, so a later conversion's taxable amount still carries the additional tax when an earlier one's no longer does`` () =
    // 20,000 converted in 2027 and 15,000 in 2030; all 35,000 withdrawn in 2032 before 59½: 2027's is past its
    // five years, 2030's is not, so the base is 15,000.
    let fx, r, t = convertedIn2027 ()
    let _, t = RM.convertToRoth r { t with year = 2030 } fx.s
    let s = split conversionYears false 2032 0.0<usd> (rothConversionsOf fx t) (usd 35000.0) (usd 35000.0)
    near 15000.0 (float s.additionalTaxBase)

// =============================================================================
// Carried here from slice 7
// =============================================================================

[<Fact>]
let ``REQ-MC-6.5 REQ-MC-9.9 each Person's first required minimum distribution is for the calendar year that Person reaches their own birth year's RMD age, and none is required in an earlier year, whatever the other Person's age`` () =
    // Primary born 10 May 1959 (73 → 2032) owns the Rollover IRA; the spouse born 10 May 1960 (75 → 2035) the
    // Spouse IRA; each 100,000 on its prior December 31. 2031: neither. 2032: the primary 100,000 / 26.5 =
    // 3,773.5849057, the spouse none. 2035: the primary (76) 100,000 / 23.7 = 4,219.4092827, the spouse
    // 4,065.0406504.
    let distributed (year: int) =
        let fx = buildOn (F.setup (LocalDate(1959, 5, 10)) |> F.withSpouse (LocalDate(1960, 5, 10))) (zeroFuture ())
        F.put fx F.acctRolloverIra Stocks 100000.0
        F.put fx F.acctSpouseIra Stocks 100000.0
        let top = topUpIn fx year [ F.acctRolloverIra, 100000.0; F.acctSpouseIra, 100000.0 ] []
        distributedFrom fx top F.acctRolloverIra, distributedFrom fx top F.acctSpouseIra
    let p2031, s2031 = distributed 2031
    let p2032, s2032 = distributed 2032
    let p2035, s2035 = distributed 2035
    near 0.0 p2031
    near 0.0 s2031
    near 3773.5849057 p2032
    near 0.0 s2032
    near 4219.4092827 p2035
    near 4065.0406504 s2035

[<Fact>]
let ``REQ-MC-6.5 REQ-MC-9.9 a Person's required minimum distribution is drawn only from that Person's own tax-deferred accounts, the other Person's accounts unchanged`` () =
    // Primary born 1952 (75), spouse 48; the Rollover IRA and the Spouse IRA 100,000 each: the Rollover IRA
    // 95,934.9593496, the Spouse IRA 100,000.
    let fx = buildOn (F.setup born1952) (zeroFuture ())
    F.put fx F.acctRolloverIra Stocks 100000.0
    F.put fx F.acctSpouseIra Stocks 100000.0
    topUpIn fx 2027 [ F.acctRolloverIra, 100000.0; F.acctSpouseIra, 100000.0 ] [] |> ignore
    near 95934.9593496 (F.bal fx F.acctRolloverIra)
    near 100000.0 (F.bal fx F.acctSpouseIra)

// REQ-MC-9.14 withholding (third build, second test pass): committed as failing placeholders before Src was read.

[<Fact>]
let ``REQ-MC-9.14 of December's RMD top-up, the plan's withholding share is withheld into household cash and only the rest is bought into the brokerage, adding only that rest to cost basis`` () =
    Assert.Fail "placeholder: not yet written"

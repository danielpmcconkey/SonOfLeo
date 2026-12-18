module Tests.Isolated.MonteCarlo.BrokerageSale

open Xunit
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.RunTables
open Business.FinancialServices.MonteCarlo.BrokerageSale
open Tests.Isolated.MonteCarlo.WorkingLife

// Selling from the brokerage: the cost basis and holding period of a sale, and which holding of the
// asset class being reduced is sold first. Sales are made with BrokerageSale.sell on invented
// holdings (value, cost basis, and the fraction of shares turning long-term in each month); the
// income question goes through WorkingLife.step with a Portfolio Lump Sum. Expected figures by hand.

let private june = m 2027 6

let private holding (c: AssetClass) (value: float) (basis: float) (lots: Lot list) : Holding =
    { assetClass = c
      value = value * 1.0<usd>
      costBasis = basis * 1.0<usd>
      lots = lots }

let private lot (longTermFrom: Month.Month) (fraction: float) : Lot =
    { longTermFrom = longTermFrom
      fraction = fraction }

let private allLongTerm = [ lot (m 2025 1) 1.0 ]

// 40% of the shares long-term since December 2026 (bought more than a year before June 2027), 60%
// bought recently and long-term only from November 2027. 10,000 of value on 7,000 of basis.
let private mixedAge = holding Stocks 10000.0 7000.0 [ lot (m 2026 12) 0.4; lot (m 2027 11) 0.6 ]

let private soldFrom (sale: Sale) (i: int) : float =
    sale.sales |> List.filter (fun s -> s.holding = i) |> List.sumBy (fun s -> float s.proceeds)

// =============================================================================
// Cost basis
// =============================================================================

[<Fact>]
let ``REQ-MC-2.9 a sale's cost basis is the shares sold times the holding's cost basis over its quantity`` () =
    // 400 shares at 25 (10,000) on 6,000 of basis: 15 a share. Selling 2,500 is 100 shares: basis 1,500.
    let sale = sell june (Some Stocks) 2500.0<usd> [| holding Stocks 10000.0 6000.0 allLongTerm |]
    near 1500.0 (float sale.costBasisSold)
    near 1000.0 (float sale.longTermGain)

[<Fact>]
let ``REQ-MC-2.9 after a partial sale the holding's remaining cost basis per share is the same as before it`` () =
    // After selling 100 of 400 shares: 300 shares, 7,500 of value, 4,500 of basis — 15 a share still.
    let sale = sell june (Some Stocks) 2500.0<usd> [| holding Stocks 10000.0 6000.0 allLongTerm |]
    near 7500.0 (float sale.holdings[0].value)
    near 4500.0 (float sale.holdings[0].costBasis)

// =============================================================================
// Holding period
// =============================================================================

[<Fact>]
let ``REQ-MC-2.9 a sale no larger than the oldest purchase, when that purchase is held more than a year and later ones are not, is long-term in full`` () =
    // Selling 3,000 (30% of the shares, within the old 40%): basis 2,100, gain 900, all long-term.
    let sale = sell june (Some Stocks) 3000.0<usd> [| mixedAge |]
    near 900.0 (float sale.longTermGain)
    near 0.0 (float sale.shortTermGain)

[<Fact>]
let ``REQ-MC-2.9 a sale spanning a purchase held more than a year and a recent one is long-term for the old purchase's shares and short-term for the rest, each at average cost`` () =
    // Selling 7,000 (70% of the shares): basis 4,900 at average cost, gain 2,100; the old 40% of the
    // shares is 4/7 of those sold: long-term 1,200, short-term 900.
    let sale = sell june (Some Stocks) 7000.0<usd> [| mixedAge |]
    near 4900.0 (float sale.costBasisSold)
    near 1200.0 (float sale.longTermGain)
    near 900.0 (float sale.shortTermGain)

[<Fact>]
let ``REQ-MC-2.9 shares an earlier sale took are not counted again: a second sale starts from the oldest shares still held`` () =
    // The first sale of 3,000 takes 30% of the shares, all old: 10% of the original shares stay old,
    // 60% recent. A second sale of 2,000 (20% of the original shares) takes the 10% old and 10%
    // recent: basis 1,400, gain 600, half long-term (300) and half short-term (300).
    let first = sell june (Some Stocks) 3000.0<usd> [| mixedAge |]
    let second = sell june (Some Stocks) 2000.0<usd> first.holdings
    near 1400.0 (float second.costBasisSold)
    near 300.0 (float second.longTermGain)
    near 300.0 (float second.shortTermGain)

// =============================================================================
// Which holding is sold
// =============================================================================

[<Fact>]
let ``REQ-MC-2.9 among the holdings of the asset class being reduced, the one with the least unrealised gain as a fraction of its value is sold first`` () =
    // B (gain 10% of value) is sold before A (50%), though A comes first.
    let sale =
        sell june (Some Stocks) 3000.0<usd> [| holding Stocks 10000.0 5000.0 allLongTerm; holding Stocks 10000.0 9000.0 allLongTerm |]
    near 3000.0 (soldFrom sale 1)
    near 0.0 (soldFrom sale 0)

[<Fact>]
let ``REQ-MC-2.9 a holding with an unrealised loss is sold before a holding of the same class with a gain`` () =
    // A gains 5%, B is at a loss (12,000 of basis on 10,000): B is sold.
    let sale =
        sell june (Some Stocks) 3000.0<usd> [| holding Stocks 10000.0 9500.0 allLongTerm; holding Stocks 10000.0 12000.0 allLongTerm |]
    near 3000.0 (soldFrom sale 1)
    near 0.0 (soldFrom sale 0)

[<Fact>]
let ``REQ-MC-2.9 the order is by gain as a fraction of value, not by dollar gain: a holding with the larger dollar gain but the smaller fraction is sold first`` () =
    // A: 100,000 on 80,000 (gain 20,000, 20%). B: 10,000 on 5,000 (gain 5,000, 50%). A is sold first.
    let sale =
        sell june (Some Stocks) 3000.0<usd> [| holding Stocks 10000.0 5000.0 allLongTerm; holding Stocks 100000.0 80000.0 allLongTerm |]
    near 3000.0 (soldFrom sale 1)
    near 0.0 (soldFrom sale 0)

[<Fact>]
let ``REQ-MC-2.9 when the first holding is exhausted the sale continues from the class's holding with the next least gain fraction`` () =
    // A 2,000 at 10%, B 10,000 at 30%, C 10,000 at 50%. Selling 3,000: all of A, then 1,000 from B,
    // nothing from C.
    let sale =
        sell
            june
            (Some Stocks)
            3000.0<usd>
            [| holding Stocks 10000.0 5000.0 allLongTerm
               holding Stocks 10000.0 7000.0 allLongTerm
               holding Stocks 2000.0 1800.0 allLongTerm |]
    near 2000.0 (soldFrom sale 2)
    near 1000.0 (soldFrom sale 1)
    near 0.0 (soldFrom sale 0)

[<Fact>]
let ``REQ-MC-2.9 no holding of another asset class is sold to reduce one class`` () =
    // Reducing stocks: the bond holding at a loss is left whole; the stock holding gives the 3,000.
    let sale =
        sell june (Some Stocks) 3000.0<usd> [| holding Bonds 10000.0 12000.0 allLongTerm; holding Stocks 10000.0 9000.0 allLongTerm |]
    near 0.0 (soldFrom sale 0)
    near 10000.0 (float sale.holdings[0].value)
    near 3000.0 (soldFrom sale 1)

[<Fact>]
let ``REQ-MC-2.9 the same holding is sold first in a year of high other income as in a year of none`` () =
    // A Portfolio Lump Sum of 20,000 in May 2027, sold from the brokerage, in a year with a base
    // salary of 1 and in one of 2,000,000. In both, the holding at a loss — the Aggregate Bond Fund
    // in the individual brokerage, 60,000 on 62,000 — gives the whole 20,000.
    let lumpSum =
        { name = "Invented repair"
          amountToday = 20000.0<usdToday>
          month = m 2027 5
          funding = Portfolio }
    let saleWith (pay: float) =
        let c =
            { quiet () with lumpSums = [ lumpSum ] }
            |> withEmployment (fun e -> { e with baseSalary = salary pay (NodaTime.LocalDate(2026, 1, 1)) 0.0 })
        let l = live (household young c) (m 2027 5)
        let sale = (worked l (m 2027 5)).lumpSumSale |> Option.defaultWith (fun () -> failwith "no sale")
        let slots = l.ctx.layout.accountSlots[accountIndex l brokerage]
        l, sale, slots
    for pay in [ 1.0; 2000000.0 ] do
        let l, sale, slots = saleWith pay
        sameInt 1 sale.sales.Length
        let sold = sale.sales.Head
        isTrue
            $"pay {pay}: sold slot {slots[sold.holding]}"
            (l.ctx.runTables.slots[slots[sold.holding]].source = StartLine("Example Individual Brokerage", "Example Aggregate Bond Fund"))
        near 20000.0 (float sold.proceeds)

// =============================================================================
// Holding period through working months
// =============================================================================

// Quiet, with Portfolio Lump Sums (today's dollars, no inflation, so nominal) sold from the brokerage,
// least gain first, and the brokerage's lump contributions given. New money in the brokerage buys
// 90% stocks and 10% bonds.
let private brokerageLife (future: Future) (contributions: (Month.Month * float) list) (sales: (Month.Month * float) list) (through: Month.Month) =
    let c =
        { quiet () with
            lumpSums =
                sales
                |> List.map (fun (month, amount) ->
                    { name = $"Invented sale {Month.toString month}"
                      amountToday = amount * 1.0<usdToday>
                      month = month
                      funding = Portfolio }) }
        |> withAccount brokerage (fun a ->
            { a with
                lumpContributions = contributions |> List.map (fun (month, amount) -> { month = month; amount = amount * 1.0<usd> }) })
    liveFuture future (household young c) through

let private saleIn (l: Lived) (month: Month.Month) : Sale =
    (worked l month).lumpSumSale |> Option.defaultWith (fun () -> failwith $"no sale in {Month.toString month}")

let private soldSource (l: Lived) (sale: Sale) : SlotSource * AssetClass =
    let slot = l.ctx.layout.accountSlots[accountIndex l brokerage][sale.sales.Head.holding]
    l.ctx.runTables.slots[slot].source, l.ctx.runTables.slots[slot].assetClass

// Stocks fall 1% a month from the month given (its index from December 2026); everything else flat.
let private stocksFallingFrom (first: int) (months: int) : Future =
    { futureOf flat months with stockTotal = Array.init months (fun i -> if i < first then 0.0 else -0.01) }

let private fallen (start: float) (months: int) = List.fold (fun v _ -> v * 0.99) start [ 1..months ]

[<Fact>]
let ``REQ-MC-2.9 brokerage shares bought in a working month are short-term in a sale eleven months later and long-term in a sale twelve months later`` () =
    // 10,000 contributed to the brokerage in January 2027 buys 9,000 of a new stock holding; stocks fall
    // 1% every month, so that holding (at a loss) is sold first. A sale of 1,000 from it in December 2027,
    // its value 9,000 × 0.99¹¹, has basis 1,000 / 0.99¹¹ and a gain of 1,000 × (1 − 0.99⁻¹¹), all
    // short-term; in January 2028, 1,000 × (1 − 0.99⁻¹²), all long-term.
    let future = stocksFallingFrom 0 30
    let december = brokerageLife future [ m 2027 1, 10000.0 ] [ m 2027 12, 1000.0 ] (m 2027 12)
    let january = brokerageLife future [ m 2027 1, 10000.0 ] [ m 2028 1, 1000.0 ] (m 2028 1)
    let inDecember, inJanuary = saleIn december (m 2027 12), saleIn january (m 2028 1)
    for l, sale in [ december, inDecember; january, inJanuary ] do
        sameInt 1 sale.sales.Length
        isTrue $"sold {soldSource l sale}" (soldSource l sale = (NewMoney, Stocks))
    near (1000.0 - 1000.0 / fallen 1.0 11) (float inDecember.shortTermGain)
    near 0.0 (float inDecember.longTermGain)
    near (1000.0 - 1000.0 / fallen 1.0 12) (float inJanuary.longTermGain)
    near 0.0 (float inJanuary.shortTermGain)

[<Fact>]
let ``REQ-MC-2.9 a Start State line reported without lots, taken as bought on the as-of date of 15 December 2026, is short-term in a sale in December 2027 and long-term in one in January 2028`` () =
    // Flat Future. The Aggregate Bond Fund in the individual brokerage (60,000 on 62,000 of basis, no
    // lots) is the holding at a loss, sold first. Selling 10,000 of it: basis 10,000 × 62/60 =
    // 10,333.33, a loss of 333.33, short-term in December 2027 and long-term in January 2028.
    let future = futureOf flat 30
    let december = brokerageLife future [] [ m 2027 12, 10000.0 ] (m 2027 12)
    let january = brokerageLife future [] [ m 2028 1, 10000.0 ] (m 2028 1)
    let inDecember, inJanuary = saleIn december (m 2027 12), saleIn january (m 2028 1)
    for l, sale in [ december, inDecember; january, inJanuary ] do
        sameInt 1 sale.sales.Length
        isTrue
            $"sold {soldSource l sale}"
            (fst (soldSource l sale) = StartLine("Example Individual Brokerage", "Example Aggregate Bond Fund"))
    near (-1000.0 / 3.0) (float inDecember.shortTermGain)
    near 0.0 (float inDecember.longTermGain)
    near (-1000.0 / 3.0) (float inJanuary.longTermGain)
    near 0.0 (float inJanuary.shortTermGain)

[<Fact>]
let ``REQ-MC-2.9 across working months, a second sale from a brokerage holding starts from the oldest shares the first sale left`` () =
    // 10,000 contributed in January and in June 2027 buys 9,000 of the new stock holding each time;
    // stocks are flat until then, so each purchase is half the shares (18,000 of value and basis), the
    // January half long-term from January 2028, the June half from June 2028. Stocks fall 1% a month
    // from July 2027, so the holding (at a loss) is sold first.
    // February 2028: the holding is worth V1 = 18,000 × 0.99⁸. Selling 30% of it takes only January
    // shares: gain 0.3 × (V1 − 18,000), all long-term. Left: 0.7 of the shares (2/7 January, 5/7 June),
    // basis 12,600.
    // March 2028: worth V2 = 0.7 × V1 × 0.99. Selling half of it takes the 2/7 January shares left and
    // 3/14 June shares: gain 0.5 × V2 − 6,300, 4/7 long-term and 3/7 short-term. (Counting the
    // January shares again would make it all long-term.)
    let v1 = fallen 18000.0 8
    let v2 = 0.7 * v1 * 0.99
    let l =
        brokerageLife
            (stocksFallingFrom 7 30)
            [ m 2027 1, 10000.0; m 2027 6, 10000.0 ]
            [ m 2028 2, 0.3 * v1; m 2028 3, 0.5 * v2 ]
            (m 2028 3)
    let first, second = saleIn l (m 2028 2), saleIn l (m 2028 3)
    for sale in [ first; second ] do
        sameInt 1 sale.sales.Length
        isTrue $"sold {soldSource l sale}" (soldSource l sale = (NewMoney, Stocks))
    near (0.3 * (v1 - 18000.0)) (float first.longTermGain)
    near 0.0 (float first.shortTermGain)
    let gain = 0.5 * v2 - 6300.0
    near (gain * 4.0 / 7.0) (float second.longTermGain)
    near (gain * 3.0 / 7.0) (float second.shortTermGain)

module Business.FinancialServices.MonteCarlo.AssetClassReduction

open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.AssetClassMapping

/// The order the bucket rule spends asset classes in: cash, then bonds, then stocks; stocks first when the stock
/// index is at its Equity Peak.
let spendingOrder (atPeak: bool) : AssetClass list =
    if atPeak then [ Stocks; Cash; Bonds ] else [ Cash; Bonds; Stocks ]

/// The classes the household's buckets spend an amount from, given the household's holdings of each class (the
/// Portfolio less the HSA). What the holdings cannot cover falls to the last class in the order.
let bucketSpend (atPeak: bool) (householdHoldings: AssetClass -> float<usd>) (amount: float<usd>) : (AssetClass * float<usd>) list =
    let order = spendingOrder atPeak
    let mutable left = max 0.0<usd> amount
    let parts =
        order
        |> List.map (fun c ->
            let part = min left (max 0.0<usd> (householdHoldings c))
            left <- left - part
            c, part)
    let parts =
        if left > 0.0<usd> then
            parts |> List.map (fun (c, part) -> if c = List.last order then c, part + left else c, part)
        else
            parts
    parts |> List.filter (fun (_, part) -> part > 0.0<usd>)

/// One part of a withdrawal: the class the account actually sells and the class the bucket rule spends.
type Reduction =
    { sold: AssetClass
      spent: AssetClass
      amount: float<usd> }

/// Which classes an account sells for the bucket rule's spending: the spent class as far as the account holds it,
/// then what else it holds, in the bucket order.
let fromAccount (atPeak: bool) (spend: (AssetClass * float<usd>) list) (accountHoldings: AssetClass -> float<usd>) : Reduction list =
    let held = spendingOrder atPeak |> List.map (fun c -> c, max 0.0<usd> (accountHoldings c)) |> Map.ofList
    let mutable held = held
    let take (c: AssetClass) (wanted: float<usd>) =
        let part = min wanted held[c]
        held <- held |> Map.add c (held[c] - part)
        part
    spend
    |> List.collect (fun (spent, amount) ->
        let own = take spent amount
        let mutable left = amount - own
        let others =
            spendingOrder atPeak
            |> List.filter (fun c -> c <> spent)
            |> List.map (fun c ->
                let part = take c left
                left <- left - part
                { sold = c; spent = spent; amount = part })
        { sold = spent; spent = spent; amount = own } :: others)
    |> List.filter (fun r -> r.amount > 0.0<usd>)

/// The mirrored exchange: an equal value of the spent class exchanged for the class sold, inside tax-deferred accounts
/// in the order given, as far as their holdings of the spent class allow. The rest is not mirrored.
let exchanges (holdingsOfSpentClass: (int * float<usd>) list) (amount: float<usd>) : (int * float<usd>) list =
    let mutable left = max 0.0<usd> amount
    holdingsOfSpentClass
    |> List.map (fun (account, held) ->
        let part = min left (max 0.0<usd> held)
        left <- left - part
        account, part)
    |> List.filter (fun (_, part) -> part > 0.0<usd>)

module Business.FinancialServices.MonteCarlo.AssetClassReduction

open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.AssetClassMapping

let private atPeakOrder = [ Stocks; Cash; Bonds ]
let private usualOrder = [ Cash; Bonds; Stocks ]

/// The order the bucket rule spends asset classes in: cash, then bonds, then stocks; stocks first when the stock
/// index is at its Equity Peak.
let spendingOrder (atPeak: bool) : AssetClass list =
    if atPeak then atPeakOrder else usualOrder

let private classIndex (c: AssetClass) =
    match c with
    | Stocks -> 0
    | Bonds -> 1
    | Cash -> 2

/// The classes the household's buckets spend an amount from, given the household's holdings of each class (the
/// Portfolio less the HSA). What the holdings cannot cover falls to the last class in the order.
let bucketSpend (atPeak: bool) (householdHoldings: AssetClass -> float<usd>) (amount: float<usd>) : (AssetClass * float<usd>) list =
    let order = spendingOrder atPeak
    let mutable left = max 0.0<usd> amount
    let first = order.Head
    let second = order.Tail.Head
    let last = order.Tail.Tail.Head
    let firstPart = min left (max 0.0<usd> (householdHoldings first))
    left <- left - firstPart
    let secondPart = min left (max 0.0<usd> (householdHoldings second))
    left <- left - secondPart
    let lastPart = min left (max 0.0<usd> (householdHoldings last))
    left <- left - lastPart
    let lastPart = if left > 0.0<usd> then lastPart + left else lastPart
    let keep (c: AssetClass) (part: float<usd>) rest = if part > 0.0<usd> then (c, part) :: rest else rest
    keep first firstPart (keep second secondPart (keep last lastPart []))

/// One part of a withdrawal: the class the account actually sells and the class the bucket rule spends.
type Reduction =
    { sold: AssetClass
      spent: AssetClass
      amount: float<usd> }

/// Which classes an account sells for the bucket rule's spending: the spent class as far as the account holds it,
/// then what else it holds, in the bucket order.
let fromAccount (atPeak: bool) (spend: (AssetClass * float<usd>) list) (accountHoldings: AssetClass -> float<usd>) : Reduction list =
    let order = spendingOrder atPeak
    let held = Array.zeroCreate<float<usd>> 3
    for c in order do
        held[classIndex c] <- max 0.0<usd> (accountHoldings c)
    let take (c: AssetClass) (wanted: float<usd>) =
        let k = classIndex c
        let part = min wanted held[k]
        held[k] <- held[k] - part
        part
    let reductions = ResizeArray<Reduction>()
    for spent, amount in spend do
        let own = take spent amount
        if own > 0.0<usd> then
            reductions.Add { sold = spent; spent = spent; amount = own }
        let mutable left = amount - own
        for c in order do
            if c <> spent then
                let part = take c left
                left <- left - part
                if part > 0.0<usd> then
                    reductions.Add { sold = c; spent = spent; amount = part }
    List.ofSeq reductions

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

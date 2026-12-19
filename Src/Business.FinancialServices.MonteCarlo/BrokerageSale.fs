module Business.FinancialServices.MonteCarlo.BrokerageSale

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.LifeState

// A fraction of a holding's shares and the month from which they are long-term.
type Lot = { longTermFrom: Month.Month; fraction: float }

type Holding =
    { assetClass: AssetClass
      value: float<usd>
      costBasis: float<usd>
      lots: Lot list }

type HoldingSale =
    { holding: int
      proceeds: float<usd>
      costBasisSold: float<usd>
      shortTermGain: float<usd>
      longTermGain: float<usd> }

// unmet is what the eligible holdings could not raise.
type Sale =
    { sales: HoldingSale list
      proceeds: float<usd>
      costBasisSold: float<usd>
      shortTermGain: float<usd>
      longTermGain: float<usd>
      unmet: float<usd>
      holdings: Holding[] }

let unrealisedGainFraction (h: Holding) : float = float ((h.value - h.costBasis) / h.value)

// Shares sold are the oldest held; returns the long-term share of those sold and the lots left, as fractions of the
// shares that remain.
let private consumeOldest (month: Month.Month) (soldFraction: float) (lots: Lot list) : float * Lot list =
    let ordered = lots |> List.sortBy (fun l -> Month.index l.longTermFrom)
    let rec go (toSell: float) (longTermSold: float) (rest: Lot list) (kept: Lot list) =
        match rest with
        | [] -> longTermSold, List.rev kept
        | lot :: tail ->
            let taken = min toSell lot.fraction
            let longTerm = if lot.longTermFrom <= month then taken else 0.0
            let left = lot.fraction - taken
            let kept = if left > 0.0 then { lot with fraction = left } :: kept else kept
            go (toSell - taken) (longTermSold + longTerm) tail kept
    let longTermSold, kept = go soldFraction 0.0 ordered []
    let remaining = 1.0 - soldFraction
    let rescaled =
        if remaining <= 0.0 then [] else kept |> List.map (fun l -> { l with fraction = l.fraction / remaining })
    (if soldFraction > 0.0 then longTermSold / soldFraction else 0.0), rescaled

/// Sells `amount` from the eligible holdings (one asset class, or any when None), the holding with the least
/// unrealised gain as a fraction of its value first, ties by position. Basis out is average cost; the shares sold
/// are the oldest held, long-term when their month has come.
let sell (month: Month.Month) (assetClass: AssetClass option) (amount: float<usd>) (holdings: Holding[]) : Sale =
    let after = Array.copy holdings
    let order =
        holdings
        |> Array.indexed
        |> Array.filter (fun (_, h) -> h.value > 0.0<usd> && assetClass |> Option.forall (fun c -> c = h.assetClass))
        |> Array.sortBy (fun (i, h) -> unrealisedGainFraction h, i)
    let mutable left = max 0.0<usd> amount
    let sales = ResizeArray()
    for i, h in order do
        if left > 0.0<usd> then
            let sold = min left h.value
            let whole = sold >= h.value
            let fraction = if whole then 1.0 else float (sold / h.value)
            let basisSold = if whole then h.costBasis else h.costBasis * fraction
            let gain = sold - basisSold
            let longTermShare, lots = consumeOldest month fraction h.lots
            sales.Add
                { holding = i
                  proceeds = sold
                  costBasisSold = basisSold
                  shortTermGain = gain * (1.0 - longTermShare)
                  longTermGain = gain * longTermShare }
            after[i] <-
                if whole then
                    { h with value = 0.0<usd>; costBasis = 0.0<usd>; lots = [] }
                else
                    { h with value = h.value - sold; costBasis = h.costBasis - basisSold; lots = lots }
            left <- left - sold
    let sales = List.ofSeq sales
    { sales = sales
      proceeds = sales |> List.sumBy _.proceeds
      costBasisSold = sales |> List.sumBy _.costBasisSold
      shortTermGain = sales |> List.sumBy _.shortTermGain
      longTermGain = sales |> List.sumBy _.longTermGain
      unmet = left
      holdings = after }

/// The brokerage's slots, in slot order, as holdings; the ring's lots are read as of the last merged month.
let holdingsOf (s: LifeState) : int[] * Holding[] =
    match s.layout.brokerage with
    | None -> [||], [||]
    | Some b ->
        let slots = s.layout.accountSlots[b]
        let merged = lotsMergedThrough s
        let holding (slot: int) =
            let pending =
                [ 1..lotRingLength ]
                |> List.map (fun k -> merged |> Month.addMonths k)
                |> List.map (fun m -> { longTermFrom = m; fraction = pendingFraction slot m s })
            let longTerm = longTermFraction slot s
            { assetClass = s.layout.slotClass[slot]
              value = slotValue slot s
              costBasis = slotBasis slot s
              lots =
                ({ longTermFrom = merged; fraction = longTerm } :: pending)
                |> List.filter (fun l -> l.fraction > 0.0) }
        slots, slots |> Array.map holding

/// Sells from the Life's brokerage as `sell` does on `holdingsOf`'s holdings, written back to the state: the same
/// arithmetic in the same order, done on the state's own values. A lot fraction not above zero is dropped (left as
/// zero), as holdingsOf drops it. The month's lots must be merged. The Sale's `holdings` is left empty: the state holds
/// them.
let sellFromState (month: Month.Month) (assetClass: AssetClass option) (amount: float<usd>) (s: LifeState) : Sale =
    match s.layout.brokerage with
    | None ->
        { sales = []
          proceeds = 0.0<usd>
          costBasisSold = 0.0<usd>
          shortTermGain = 0.0<usd>
          longTermGain = 0.0<usd>
          unmet = max 0.0<usd> amount
          holdings = [||] }
    | Some b ->
        let slots = s.layout.accountSlots[b]
        let merged = lotsMergedThrough s
        let n = slots.Length
        for slot in slots do
            if not (longTermFraction slot s > 0.0) then
                setLongTermFraction slot 0.0 s
            for k in 1..lotRingLength do
                let m = merged |> Month.addMonths k
                if not (pendingFraction slot m s > 0.0) then
                    setPendingFraction slot m 0.0 s
        // The eligible holdings by (unrealised gain fraction, position): a stable insertion sort of positions taken in
        // ascending order.
        let order = Array.zeroCreate<int> n
        let keys = Array.zeroCreate<float> n
        let mutable count = 0
        for i in 0 .. n - 1 do
            let slot = slots[i]
            let v = slotValue slot s
            if v > 0.0<usd> && (match assetClass with
                                 | None -> true
                                 | Some c -> c = s.layout.slotClass[slot]) then
                order[count] <- i
                keys[count] <- float ((v - slotBasis slot s) / v)
                count <- count + 1
        for a in 1 .. count - 1 do
            let key = keys[a]
            let position = order[a]
            let mutable j = a - 1
            while j >= 0 && keys[j] > key do
                keys[j + 1] <- keys[j]
                order[j + 1] <- order[j]
                j <- j - 1
            keys[j + 1] <- key
            order[j + 1] <- position
        let mutable left = max 0.0<usd> amount
        let sales = ResizeArray()
        for q in 0 .. count - 1 do
            if left > 0.0<usd> then
                let i = order[q]
                let slot = slots[i]
                let value = slotValue slot s
                let costBasis = slotBasis slot s
                let sold = min left value
                let whole = sold >= value
                let fraction = if whole then 1.0 else float (sold / value)
                let basisSold = if whole then costBasis else costBasis * fraction
                let gain = sold - basisSold
                // The oldest shares first: the merged lot, then the ring's months in order (consumeOldest).
                let mutable toSell = fraction
                let mutable longTermSold = 0.0
                let remaining = 1.0 - fraction
                let consume (lotMonth: Month.Month) (lot: float) : float =
                    if lot > 0.0 then
                        let taken = min toSell lot
                        if lotMonth <= month then
                            longTermSold <- longTermSold + taken
                        toSell <- toSell - taken
                        let kept = lot - taken
                        if kept > 0.0 && remaining > 0.0 then kept / remaining else 0.0
                    else
                        0.0
                setLongTermFraction slot (consume merged (longTermFraction slot s)) s
                for k in 1..lotRingLength do
                    let m = merged |> Month.addMonths k
                    setPendingFraction slot m (consume m (pendingFraction slot m s)) s
                let longTermShare = if fraction > 0.0 then longTermSold / fraction else 0.0
                sales.Add
                    { holding = i
                      proceeds = sold
                      costBasisSold = basisSold
                      shortTermGain = gain * (1.0 - longTermShare)
                      longTermGain = gain * longTermShare }
                if whole then
                    setSlotValue slot 0.0<usd> s
                    setSlotBasis slot 0.0<usd> s
                else
                    setSlotValue slot (value - sold) s
                    setSlotBasis slot (costBasis - basisSold) s
                left <- left - sold
        let sales = List.ofSeq sales
        { sales = sales
          proceeds = sales |> List.sumBy _.proceeds
          costBasisSold = sales |> List.sumBy _.costBasisSold
          shortTermGain = sales |> List.sumBy _.shortTermGain
          longTermGain = sales |> List.sumBy _.longTermGain
          unmet = left
          holdings = [||] }

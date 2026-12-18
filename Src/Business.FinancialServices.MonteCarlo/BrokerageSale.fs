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

/// Sells from the Life's brokerage as `sell` does and writes the holdings back. The month's lots must be merged.
let sellFromState (month: Month.Month) (assetClass: AssetClass option) (amount: float<usd>) (s: LifeState) : Sale =
    let slots, holdings = holdingsOf s
    let sale = sell month assetClass amount holdings
    for i in 0 .. slots.Length - 1 do
        let slot = slots[i]
        let h = sale.holdings[i]
        setSlotValue slot h.value s
        setSlotBasis slot h.costBasis s
        setLongTermFraction slot 0.0 s
        for k in 1..lotRingLength do
            setPendingFraction slot (lotsMergedThrough s |> Month.addMonths k) 0.0 s
        for lot in h.lots do
            if lot.longTermFrom <= lotsMergedThrough s then
                setLongTermFraction slot (longTermFraction slot s + lot.fraction) s
            else
                setPendingFraction slot lot.longTermFrom (pendingFraction slot lot.longTermFrom s + lot.fraction) s
    sale

module Business.FinancialServices.MonteCarlo.RothConversion

open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.LifeState
open Business.FinancialServices.MonteCarlo.InitialState
open Business.FinancialServices.MonteCarlo.RothWithdrawal

type Converted =
    { fromAccount: int
      intoAccount: int
      amount: float<usd> }

/// What a conversion did. total is ordinary income for the year; each receiving Roth IRA's conversions gain one entry
/// dated the year, which starts its own five-year clock.
type ConversionResult =
    { converted: Converted list
      total: float<usd>
      rothConversionsAfter: Conversion list[] }

/// The amount the policy converts in a year: the amount its conversion parameter names for the year, otherwise none.
let amountFor (policy: Policy) (year: int) : float<usd> =
    policy.rothConversions |> Map.tryFind year |> Option.map (max 0.0<usd>) |> Option.defaultValue 0.0<usd>

/// Converts up to `amount` from tax-deferred accounts, in the tax-deferred priority order, each into its owner's Roth
/// IRA, every asset class into the same class so the household's mix is unchanged. An account whose owner has no Roth
/// IRA is not converted. A conversion is not a withdrawal, so the owner's age does not restrict it.
let convert
    (ctx: Context)
    (year: int)
    (amount: float<usd>)
    (rothConversions: Conversion list[])
    (s: LifeState)
    : ConversionResult =
    let accountCount = ctx.runTables.accounts.Length
    let conversions =
        Array.init accountCount (fun a -> if a < rothConversions.Length then rothConversions[a] else [])
    let sources =
        [ 0 .. accountCount - 1 ]
        |> List.choose (fun a ->
            let entry = ctx.runTables.accounts[a]
            match entry.owner with
            | OwnedBy role when AccountKind.isTaxDeferred entry.kind ->
                Rollover.rothIraOf ctx role
                |> Option.map (fun ira ->
                    ({ account = a
                       kind = entry.kind
                       ownerBirthdate = (ProjectionLife.accountFacts ctx a).ownerBirthdate
                       balance = accountBalance a s }: TaxDeferredOrder.Candidate),
                    ira)
            | _ -> None)
    let intoOf = sources |> List.map (fun (c, ira) -> c.account, ira) |> Map.ofList
    let ordered = sources |> List.map fst |> TaxDeferredOrder.order
    let mutable left = max 0.0<usd> amount
    let converted =
        ordered
        |> List.choose (fun account ->
            let balance = accountBalance account s
            let take = min left balance
            if take > 0.0<usd> then
                let ira = intoOf[account]
                for c in AssetClass.all do
                    let fromSlot = positionSlot ctx account c
                    let intoSlot = positionSlot ctx ira c
                    let part = take * float (slotValue fromSlot s / balance)
                    setSlotValue fromSlot (slotValue fromSlot s - part) s
                    setSlotValue intoSlot (slotValue intoSlot s + part) s
                conversions[ira] <- conversions[ira] @ [ { year = year; remaining = take } ]
                left <- left - take
                Some
                    { fromAccount = account
                      intoAccount = ira
                      amount = take }
            else
                None)
    { converted = converted
      total = converted |> List.sumBy _.amount
      rothConversionsAfter = conversions }

module Business.FinancialServices.MonteCarlo.Rollover

open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.AssetClassMapping
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.LifeState
open Business.FinancialServices.MonteCarlo.InitialState

type RothRollover =
    { fromAccount: int
      intoAccount: int
      value: float<usd>
      contributionBasis: float<usd> }

/// The Roth IRA a Person's rolled money goes into: the first of that Person's Roth IRAs.
let rothIraOf (ctx: Context) (role: PersonRole) : int option =
    ctx.runTables.accounts
    |> Array.tryFind (fun a -> a.kind = RothIra && a.owner = OwnedBy role)
    |> Option.map _.index

/// At the Retirement Date, under a policy that rolls it, the Roth employer plan moves into its owner's Roth IRA, each
/// asset class into the same class, its basis carried across as contribution basis. With no Roth IRA to receive it,
/// the plan stays where it is and is judged as a Roth IRA from the Retirement Date.
let rollRothEmployerPlan (ctx: Context) (s: LifeState) : RothRollover option =
    let rolls = (configuration ctx.household).policy.rollRothEmployerPlanAtRetirement
    match rolls, ctx.rothPlanAccount with
    | true, Some plan ->
        match ctx.runTables.accounts[plan].owner with
        | OwnedBy role ->
            rothIraOf ctx role
            |> Option.map (fun ira ->
                let value = accountBalance plan s
                let basis = contributionBasis plan s
                for c in AssetClass.all do
                    let fromSlot = positionSlot ctx plan c
                    let intoSlot = positionSlot ctx ira c
                    setSlotValue intoSlot (slotValue intoSlot s + slotValue fromSlot s) s
                    setSlotValue fromSlot 0.0<usd> s
                setContributionBasis ira (contributionBasis ira s + basis) s
                setContributionBasis plan 0.0<usd> s
                { fromAccount = plan
                  intoAccount = ira
                  value = value
                  contributionBasis = basis })
        | Household -> None
    | _ -> None

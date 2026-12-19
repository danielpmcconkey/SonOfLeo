module Business.FinancialServices.MonteCarlo.Rescale

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.Availability
open Business.FinancialServices.MonteCarlo.LifeState
open Business.FinancialServices.MonteCarlo.InitialState

/// Each account's availability at the Retirement Date, counted after the policy's rollover.
let classifyAccounts (ctx: Context) (retirementDate: Month.Month) : Availability[] =
    let primaryBirthdate = (primary ctx.household).birthdate
    Array.init ctx.runTables.accounts.Length (fun a ->
        classify ctx.ruleOf55Age primaryBirthdate retirementDate retirementDate (ProjectionLife.accountFacts ctx a))

/// Available and locked funds at the Retirement Date: household cash and the available accounts; the locked accounts;
/// a Roth account judged on its basis splits into its contribution basis (never above its balance), available, and the
/// rest, locked. The HSA is neither.
type Split = { available: float<usd>; locked: float<usd> }

let private basisPart (account: int) (s: LifeState) : float<usd> =
    max 0.0<usd> (min (contributionBasis account s) (accountBalance account s))

let split (ctx: Context) (retirementDate: Month.Month) (s: LifeState) : Split =
    let classes = classifyAccounts ctx retirementDate
    let mutable available = householdCash s
    let mutable locked = 0.0<usd>
    for a in 0 .. classes.Length - 1 do
        let balance = accountBalance a s
        match classes[a] with
        | Available -> available <- available + balance
        | Locked -> locked <- locked + balance
        | ContributionBasisOnly ->
            let basis = basisPart a s
            available <- available + basis
            locked <- locked + (balance - basis)
        | NotCountable -> ()
    { available = available; locked = locked }

/// What rescaling did: the funds before, the targets in the Retirement Date's dollars, and each side's factor (None
/// where the side's funds were zero and the target entered as new money).
type Rescaling =
    { before: Split
      target: Split
      availableFactor: float option
      lockedFactor: float option }

let private scaleAccount (account: int) (factor: float) (s: LifeState) =
    for slot in s.layout.accountSlots[account] do
        setSlotValue slot (slotValue slot s * factor) s
        setSlotBasis slot (slotBasis slot s * factor) s
    setContributionBasis account (contributionBasis account s * factor) s
    setPriorDecember31Balance account (priorDecember31Balance account s * factor) s

/// A Retirement Life's start: the tested pair, in today's dollars, converted by the Life's cumulative inflation to the
/// Retirement Date; every available holding (household cash included) multiplied by one factor so that available
/// funds equal the available amount, every locked holding by another so that locked funds equal the locked amount,
/// cost basis, contribution basis and each account's prior December 31 balance with them. A Roth account judged on its
/// basis has its basis scaled by the available factor and the rest by the locked factor; every holding then moves by
/// the account's new-to-old ratio, and its basis is the scaled basis, never above the new balance. The HSA is not
/// rescaled. Where a side's funds are zero (or less), its holdings are emptied and the amount enters as new money at
/// the account's target mix, into an account of that side as the FI test classified it (the rule of 55 included), so
/// that the Life holds the pair tested: available money in the brokerage (household cash without one), locked money in
/// the primary Person's employer plan if it is locked at the Retirement Date, otherwise in the first locked account. A
/// positive locked amount with no locked account to hold it is an error: the FI test cannot test such a pair.
let forRetirement
    (ctx: Context)
    (retirementDate: Month.Month)
    (cumulativeInflation: float<usd/usdToday>)
    (available: float<usdToday>)
    (locked: float<usdToday>)
    (s: LifeState)
    : Result<Rescaling, MonteCarloError> =
    let classes = classifyAccounts ctx retirementDate
    let before = split ctx retirementDate s
    let target =
        { available = available * cumulativeInflation
          locked = locked * cumulativeInflation }
    let factor (funds: float<usd>) (wanted: float<usd>) =
        if funds > 0.0<usd> then Some(float (wanted / funds)) else None
    let fa = factor before.available target.available
    let fl = factor before.locked target.locked
    let lockedHome =
        if ctx.planAccount >= 0 && classes[ctx.planAccount] = Locked then
            Some ctx.planAccount
        else
            classes |> Array.tryFindIndex (fun c -> c = Locked)
    match fl, lockedHome with
    | None, None when target.locked > 0.0<usd> ->
        Error(RescaleLockedAmountWithoutLockedAccount(Month.toString retirementDate, float target.locked))
    | _ ->
        let availableBy = fa |> Option.defaultValue 0.0
        let lockedBy = fl |> Option.defaultValue 0.0
        setHouseholdCash (householdCash s * availableBy) s
        for a in 0 .. classes.Length - 1 do
            match classes[a] with
            | Available -> scaleAccount a availableBy s
            | Locked -> scaleAccount a lockedBy s
            | ContributionBasisOnly ->
                let balance = accountBalance a s
                let basis = basisPart a s
                let scaledBasis = contributionBasis a s * availableBy
                let newBalance = basis * availableBy + (balance - basis) * lockedBy
                let ratio = if balance > 0.0<usd> then float (newBalance / balance) else 0.0
                for slot in s.layout.accountSlots[a] do
                    setSlotValue slot (slotValue slot s * ratio) s
                    setSlotBasis slot (slotBasis slot s * ratio) s
                setContributionBasis a (max 0.0<usd> (min scaledBasis newBalance)) s
                setPriorDecember31Balance a (priorDecember31Balance a s * ratio) s
            | NotCountable -> ()
        if fa.IsNone then
            match s.layout.brokerage with
            | Some b -> WorkingLife.deposit ctx retirementDate b target.available s
            | None -> setHouseholdCash (householdCash s + target.available) s
        match fl, lockedHome with
        | None, Some home -> WorkingLife.deposit ctx retirementDate home target.locked s
        | _ -> ()
        Ok
            { before = before
              target = target
              availableFactor = fa
              lockedFactor = fl }

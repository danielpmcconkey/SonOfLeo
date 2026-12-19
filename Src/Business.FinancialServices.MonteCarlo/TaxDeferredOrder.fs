module Business.FinancialServices.MonteCarlo.TaxDeferredOrder

open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.Availability
open Business.FinancialServices.MonteCarlo.LifeState
open Business.FinancialServices.MonteCarlo.InitialState

type Candidate =
    { account: int
      kind: AccountKind
      ownerBirthdate: LocalDate
      balance: float<usd> }

/// The larger balance first, then the lower account index: the order of (−balance, account).
let byLargerBalance (balanceA: float<usd>) (accountA: int) (balanceB: float<usd>) (accountB: int) : int =
    let a = -float balanceA
    let b = -float balanceB
    if a < b then -1
    elif a > b then 1
    else compare accountA accountB

/// Employer plans before IRAs; within a kind the older owner's accounts first; within a kind and owner the larger
/// balance first. Other kinds are left out.
let order (candidates: Candidate list) : int list =
    candidates
    |> List.filter (fun c -> AccountKind.isTaxDeferred c.kind)
    |> List.sortWith (fun a b ->
        let kindA = if a.kind = EmployerPlan then 0 else 1
        let kindB = if b.kind = EmployerPlan then 0 else 1
        if kindA <> kindB then
            compare kindA kindB
        else
            let byOwner = a.ownerBirthdate.CompareTo b.ownerBirthdate
            if byOwner <> 0 then byOwner else byLargerBalance a.balance a.account b.balance b.account)
    |> List.map _.account

/// Whether a withdrawal from a tax-deferred account in the month carries the additional tax: its owner is not yet 59½
/// and the rule of 55 does not reach it.
let carriesAdditionalTax
    (ruleOf55Age: int)
    (primaryBirthdate: LocalDate)
    (retirementDate: Month.Month)
    (month: Month.Month)
    (facts: AccountFacts)
    : bool =
    AccountKind.isTaxDeferred facts.kind
    && classify ruleOf55Age primaryBirthdate retirementDate month facts <> Available

let private candidate (ctx: Context) (s: LifeState) (account: int) : Candidate =
    let facts = ProjectionLife.accountFacts ctx account
    { account = account
      kind = facts.kind
      ownerBirthdate = facts.ownerBirthdate
      balance = accountBalance account s }

let private taxDeferredAccounts (ctx: Context) : int list =
    ctx.runTables.accounts
    |> Array.filter (fun a -> AccountKind.isTaxDeferred a.kind)
    |> Array.map _.index
    |> List.ofArray

/// The tax-deferred accounts the order may draw on in the month, in priority order.
let available (ctx: Context) (retirementDate: Month.Month) (month: Month.Month) (s: LifeState) : int list =
    let primaryBirthdate = (primary ctx.household).birthdate
    taxDeferredAccounts ctx
    |> List.filter (fun a ->
        not (carriesAdditionalTax ctx.ruleOf55Age primaryBirthdate retirementDate month (ProjectionLife.accountFacts ctx a)))
    |> List.map (candidate ctx s)
    |> order

/// The employer plan the rule of 55 reaches, if any.
let ruleOf55Plan (ctx: Context) (retirementDate: Month.Month) : int option =
    let primaryBirthdate = (primary ctx.household).birthdate
    taxDeferredAccounts ctx
    |> List.tryFind (fun a -> ruleOf55 ctx.ruleOf55Age primaryBirthdate retirementDate (ProjectionLife.accountFacts ctx a))

/// Where exchanges inside tax-deferred accounts are made: the rule-of-55 plan first, then every other tax-deferred
/// account in priority order, whatever its owner's age, since an exchange is not a withdrawal.
let exchangeOrder (ctx: Context) (retirementDate: Month.Month) (s: LifeState) : int list =
    let first = ruleOf55Plan ctx retirementDate
    let rest =
        taxDeferredAccounts ctx
        |> List.filter (fun a -> Some a <> first)
        |> List.map (candidate ctx s)
        |> order
    (Option.toList first) @ rest

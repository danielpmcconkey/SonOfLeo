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

let private taxDeferredAccounts (ctx: Context) : int list = ctx.taxDeferredAccounts

// The rule of 55 (Availability.ruleOf55) with the year the primary Person turns its age read once for the Run.
let private reachesRuleOf55 (ctx: Context) (retirementDate: Month.Month) (account: int) : bool =
    let facts = ctx.accountFacts[account]
    facts.kind = EmployerPlan
    && facts.isPrimarysLastEmployerPlan
    && facts.permitsPartialWithdrawalsAfterSeparation
    && Month.year retirementDate >= ctx.ruleOf55Year

/// The accounts of `byKindAndOwner` (an order by kind, owner and index, as the Context's) that `keep` keeps, ordered
/// within each kind and owner by the larger balance first, then the lower index: the order's sort, by kind, owner,
/// balance and index.
let byBalanceWithinKindAndOwner (ctx: Context) (byKindAndOwner: int[]) (keep: int -> bool) (s: LifeState) : int list =
    let accounts = Array.zeroCreate<int> byKindAndOwner.Length
    let balances = Array.zeroCreate<float<usd>> byKindAndOwner.Length
    let mutable n = 0
    for a in byKindAndOwner do
        if keep a then
            let balance = accountBalance a s
            let facts = ctx.accountFacts[a]
            let mutable j = n - 1
            // The kind's rank is the same wherever the owner is (each kind ranks alone).
            while j >= 0
                  && ctx.accountFacts[accounts[j]].kind = facts.kind
                  && ctx.accountFacts[accounts[j]].ownerBirthdate = facts.ownerBirthdate
                  && byLargerBalance balances[j] accounts[j] balance a > 0 do
                accounts[j + 1] <- accounts[j]
                balances[j + 1] <- balances[j]
                j <- j - 1
            accounts[j + 1] <- a
            balances[j + 1] <- balance
            n <- n + 1
    let mutable ordered = []
    for k in n - 1 .. -1 .. 0 do
        ordered <- accounts[k] :: ordered
    ordered

/// The tax-deferred accounts the order may draw on in the month, in priority order: those whose owner has reached
/// 59½ and the plan the rule of 55 reaches (carriesAdditionalTax false).
let available (ctx: Context) (retirementDate: Month.Month) (month: Month.Month) (s: LifeState) : int list =
    byBalanceWithinKindAndOwner
        ctx
        ctx.taxDeferredByKindAndOwner
        (fun a -> month >= ctx.fiftyNineAndAHalf[a] || reachesRuleOf55 ctx retirementDate a)
        s

/// The employer plan the rule of 55 reaches, if any.
let ruleOf55Plan (ctx: Context) (retirementDate: Month.Month) : int option =
    taxDeferredAccounts ctx |> List.tryFind (reachesRuleOf55 ctx retirementDate)

/// Where exchanges inside tax-deferred accounts are made: the rule-of-55 plan first, then every other tax-deferred
/// account in priority order, whatever its owner's age, since an exchange is not a withdrawal.
let exchangeOrder (ctx: Context) (retirementDate: Month.Month) (s: LifeState) : int list =
    let first = ruleOf55Plan ctx retirementDate
    let rest = byBalanceWithinKindAndOwner ctx ctx.taxDeferredByKindAndOwner (fun a -> Some a <> first) s
    (Option.toList first) @ rest

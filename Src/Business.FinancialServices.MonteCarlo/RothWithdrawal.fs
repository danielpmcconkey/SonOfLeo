module Business.FinancialServices.MonteCarlo.RothWithdrawal

open Business.FinancialServices.MonteCarlo.Units

/// A conversion's taxable amount not yet withdrawn, and the year it was converted.
type Conversion = { year: int; remaining: float<usd> }

/// How one Roth withdrawal is made up and taxed. ordinaryIncome is the earnings withdrawn (never qualified);
/// additionalTaxBase is the part that carries the additional tax. unmet is what the balance could not pay.
type RothSplit =
    { fromBasis: float<usd>
      fromConversions: float<usd>
      fromEarnings: float<usd>
      ordinaryIncome: float<usd>
      additionalTaxBase: float<usd>
      basisAfter: float<usd>
      conversionsAfter: Conversion list
      unmet: float<usd> }

let private oldestFirst (conversions: Conversion list) = conversions |> List.sortBy _.year

let private withinPeriod (conversionYears: int) (withdrawalYear: int) (c: Conversion) =
    withdrawalYear < c.year + conversionYears

/// A Roth IRA withdrawal in the rules data's ordering: contribution basis, then conversions oldest first, then
/// earnings. Basis is free of tax and additional tax at any age; a conversion within its five years carries the
/// additional tax before 59½, and earnings are ordinary income carrying it before 59½.
let split
    (conversionYears: int)
    (ownerIsFiftyNineAndAHalf: bool)
    (withdrawalYear: int)
    (basis: float<usd>)
    (conversions: Conversion list)
    (balance: float<usd>)
    (amount: float<usd>)
    : RothSplit =
    let balance = max 0.0<usd> balance
    let taken = min (max 0.0<usd> amount) balance
    let basisHeld = min (max 0.0<usd> basis) balance
    let fromBasis = min taken basisHeld
    let mutable left = taken - fromBasis
    let mutable fromConversions = 0.0<usd>
    let mutable conversionsTaxed = 0.0<usd>
    let conversionsAfter =
        oldestFirst conversions
        |> List.map (fun c ->
            let part = min left (min (max 0.0<usd> c.remaining) (balance - basisHeld - fromConversions))
            let part = max 0.0<usd> part
            left <- left - part
            fromConversions <- fromConversions + part
            if not ownerIsFiftyNineAndAHalf && withinPeriod conversionYears withdrawalYear c then
                conversionsTaxed <- conversionsTaxed + part
            { c with remaining = c.remaining - part })
        |> List.filter (fun c -> c.remaining > 0.0<usd>)
    let fromEarnings = left
    { fromBasis = fromBasis
      fromConversions = fromConversions
      fromEarnings = fromEarnings
      ordinaryIncome = fromEarnings
      additionalTaxBase = conversionsTaxed + (if ownerIsFiftyNineAndAHalf then 0.0<usd> else fromEarnings)
      basisAfter = max 0.0<usd> basis - fromBasis
      conversionsAfter = conversionsAfter
      unmet = max 0.0<usd> amount - taken }

/// The most a Roth IRA can pay in the ordering without any part carrying the additional tax.
let withoutAdditionalTax
    (conversionYears: int)
    (ownerIsFiftyNineAndAHalf: bool)
    (withdrawalYear: int)
    (basis: float<usd>)
    (conversions: Conversion list)
    (balance: float<usd>)
    : float<usd> =
    let balance = max 0.0<usd> balance
    if ownerIsFiftyNineAndAHalf then
        balance
    else
        let basisHeld = min (max 0.0<usd> basis) balance
        let rec free (total: float<usd>) (rest: Conversion list) =
            match rest with
            | c :: tail when not (withinPeriod conversionYears withdrawalYear c) ->
                free (min balance (total + max 0.0<usd> c.remaining)) tail
            | _ -> total
        free basisHeld (oldestFirst conversions)

/// Contribution basis alone, up to the balance.
let basisOnly (basis: float<usd>) (balance: float<usd>) : float<usd> = min (max 0.0<usd> basis) (max 0.0<usd> balance)

/// A Roth employer plan withdrawal: part basis and part earnings in proportion to the balance. The earnings are
/// ordinary income and carry the additional tax before 59½ unless the rule of 55 applies.
let splitEmployerPlan
    (ownerIsFiftyNineAndAHalf: bool)
    (ruleOf55: bool)
    (basis: float<usd>)
    (balance: float<usd>)
    (amount: float<usd>)
    : RothSplit =
    let balance = max 0.0<usd> balance
    let taken = min (max 0.0<usd> amount) balance
    let basisHeld = min (max 0.0<usd> basis) balance
    let fromBasis = if balance > 0.0<usd> then taken * float (basisHeld / balance) else 0.0<usd>
    let fromEarnings = taken - fromBasis
    { fromBasis = fromBasis
      fromConversions = 0.0<usd>
      fromEarnings = fromEarnings
      ordinaryIncome = fromEarnings
      additionalTaxBase = if ownerIsFiftyNineAndAHalf || ruleOf55 then 0.0<usd> else fromEarnings
      basisAfter = max 0.0<usd> basis - fromBasis
      conversionsAfter = []
      unmet = max 0.0<usd> amount - taken }

/// The most a Roth employer plan can pay without carrying the additional tax: all of it from 59½ or under the rule
/// of 55, otherwise all of it only when it holds no earnings.
let employerPlanWithoutAdditionalTax
    (ownerIsFiftyNineAndAHalf: bool)
    (ruleOf55: bool)
    (basis: float<usd>)
    (balance: float<usd>)
    : float<usd> =
    let balance = max 0.0<usd> balance
    if ownerIsFiftyNineAndAHalf || ruleOf55 || basis >= balance then balance else 0.0<usd>

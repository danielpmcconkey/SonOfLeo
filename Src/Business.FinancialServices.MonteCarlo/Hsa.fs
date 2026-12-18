module Business.FinancialServices.MonteCarlo.Hsa

open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData

// The qualified medical costs arriving in a month that an HSA may pay tax-free, kept apart because only the
// out-of-pocket part paid from other money adds to the unreimbursed total.
type QualifiedCosts = { outOfPocket: float<usd>; medicarePartsBAndD: float<usd> }

// How one HSA withdrawal is taxed. ordinaryIncome is the non-qualified part; additionalTaxBase is that part when the
// holder is under 65. outOfPocketUnpaid is the part of the month's out-of-pocket costs the withdrawal left for other
// money to pay.
type Withdrawal =
    { paysOutOfPocket: float<usd>
      paysMedicare: float<usd>
      fromUnreimbursedTotal: float<usd>
      ordinaryIncome: float<usd>
      additionalTaxBase: float<usd>
      unreimbursedTotalAfter: float<usd>
      outOfPocketUnpaid: float<usd> }

let additionalTaxEndsAtAgeRow = "additionalTax.hsaNonQualified.endsAtAge"

/// Qualified medical costs arriving in the month: out-of-pocket costs at any age, and from the holder's 65th
/// birthday (their age on the month's first day) the household's Medicare Part B and Part D premiums with their
/// surcharges. Never supplemental coverage or marketplace premiums.
let qualifiedCosts (holderAge: int) (outOfPocket: float<usd>) (medicarePartsBAndD: float<usd>) : QualifiedCosts =
    { outOfPocket = max 0.0<usd> outOfPocket
      medicarePartsBAndD = if holderAge >= Medicare.eligibilityAge then max 0.0<usd> medicarePartsBAndD else 0.0<usd> }

/// Splits a withdrawal: first the out-of-pocket costs as they arrive, then the Medicare premiums, then the
/// unreimbursed total, all tax-free; the rest is ordinary income, with the additional tax before the holder is 65.
let qualifiedPayment
    (rules: RulesData)
    (holderAge: int)
    (costs: QualifiedCosts)
    (unreimbursedTotal: float<usd>)
    (withdrawal: float<usd>)
    : Result<Withdrawal, MonteCarloError> =
    result {
        let! additionalTaxEndsAt = RulesProjection.lastSetValue additionalTaxEndsAtAgeRow rules
        let paysOutOfPocket = min withdrawal costs.outOfPocket
        let paysMedicare = min (withdrawal - paysOutOfPocket) costs.medicarePartsBAndD
        let fromTotal = min (withdrawal - paysOutOfPocket - paysMedicare) (max 0.0<usd> unreimbursedTotal)
        let rest = withdrawal - paysOutOfPocket - paysMedicare - fromTotal
        return
            { paysOutOfPocket = paysOutOfPocket
              paysMedicare = paysMedicare
              fromUnreimbursedTotal = fromTotal
              ordinaryIncome = rest
              additionalTaxBase = if float holderAge < additionalTaxEndsAt then rest else 0.0<usd>
              unreimbursedTotalAfter = unreimbursedTotal - fromTotal
              outOfPocketUnpaid = costs.outOfPocket - paysOutOfPocket }
    }

/// The unreimbursed total after qualified out-of-pocket costs the Life paid from other money.
let addPaidFromOtherMoney (outOfPocketPaidElsewhere: float<usd>) (unreimbursedTotal: float<usd>) : float<usd> =
    unreimbursedTotal + outOfPocketPaidElsewhere

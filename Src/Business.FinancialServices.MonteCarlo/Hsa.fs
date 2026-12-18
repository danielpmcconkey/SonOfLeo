module Business.FinancialServices.MonteCarlo.Hsa

open App.Utility.Result
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData
open Business.FinancialServices.MonteCarlo.SocialSecurity

// How one HSA withdrawal is taxed. ordinaryIncome is the non-qualified part; additionalTaxBase is that part when the
// holder is under 65.
type Withdrawal =
    { paysQualifiedCosts: float<usd>
      fromUnreimbursedTotal: float<usd>
      ordinaryIncome: float<usd>
      additionalTaxBase: float<usd>
      unreimbursedTotalAfter: float<usd> }

let additionalTaxEndsAtAgeRow = "additionalTax.hsaNonQualified.endsAtAge"

/// Qualified medical costs arriving in the month that an HSA may pay tax-free: out-of-pocket costs at any age, and
/// from the holder's 65th birthday the household's Medicare Part B and Part D premiums with their surcharges. Never
/// supplemental coverage or marketplace premiums.
let qualifiedCosts
    (rules: RulesData)
    (holderAge: int)
    (outOfPocket: float<usd>)
    (medicarePartsBAndD: float<usd>)
    : Result<float<usd>, MonteCarloError> =
    result {
        let! medicareAge = frozenValue additionalTaxEndsAtAgeRow rules
        return if float holderAge >= medicareAge then outOfPocket + medicarePartsBAndD else outOfPocket
    }

/// Splits a withdrawal: first the qualified costs as they arrive, then the unreimbursed total, tax-free; the rest
/// is ordinary income, with the additional tax before the holder is 65.
let qualifiedPayment
    (rules: RulesData)
    (holderAge: int)
    (qualifiedCostsArriving: float<usd>)
    (unreimbursedTotal: float<usd>)
    (withdrawal: float<usd>)
    : Result<Withdrawal, MonteCarloError> =
    result {
        let! medicareAge = frozenValue additionalTaxEndsAtAgeRow rules
        let paysCosts = min withdrawal (max 0.0<usd> qualifiedCostsArriving)
        let fromTotal = min (withdrawal - paysCosts) (max 0.0<usd> unreimbursedTotal)
        let rest = withdrawal - paysCosts - fromTotal
        return
            { paysQualifiedCosts = paysCosts
              fromUnreimbursedTotal = fromTotal
              ordinaryIncome = rest
              additionalTaxBase = if float holderAge < medicareAge then rest else 0.0<usd>
              unreimbursedTotalAfter = unreimbursedTotal - fromTotal }
    }

/// The unreimbursed total after qualified out-of-pocket costs the Life paid from other money.
let addPaidFromOtherMoney (outOfPocketPaidElsewhere: float<usd>) (unreimbursedTotal: float<usd>) : float<usd> =
    unreimbursedTotal + outOfPocketPaidElsewhere

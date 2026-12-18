module Business.FinancialServices.MonteCarlo.HsaPolicy

open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData

/// The holder's age in whole years on the month's first day. Unlike Medicare, the HSA goes by the 65th birthday itself.
let holderAge (holderBirthdate: LocalDate) (month: Month.Month) : int = Ages.ageInMonths holderBirthdate month / 12

/// The baseline policy draws on the HSA only from the first month that begins on or after its holder's 65th birthday.
let paysFrom (holderBirthdate: LocalDate) (month: Month.Month) : bool =
    Ages.hasReached holderBirthdate Medicare.eligibilityAge 0 month

/// How a withdrawal of `amount` from the HSA in the month is taxed, by the holder's age on the month's first day.
let withdrawal
    (rules: RulesData)
    (holderBirthdate: LocalDate)
    (month: Month.Month)
    (outOfPocket: float<usd>)
    (medicarePartsBAndD: float<usd>)
    (unreimbursedTotal: float<usd>)
    (amount: float<usd>)
    : Result<Hsa.Withdrawal, MonteCarloError> =
    let age = holderAge holderBirthdate month
    Hsa.qualifiedPayment rules age (Hsa.qualifiedCosts age outOfPocket medicarePartsBAndD) unreimbursedTotal amount

/// The baseline's draw: nothing before the holder's 65th birthday; from it, the month's qualified medical costs as
/// they arrive, as far as the balance goes. The unreimbursed total is never spent.
let baselinePayment
    (rules: RulesData)
    (holderBirthdate: LocalDate)
    (month: Month.Month)
    (outOfPocket: float<usd>)
    (medicarePartsBAndD: float<usd>)
    (unreimbursedTotal: float<usd>)
    (balance: float<usd>)
    : Result<Hsa.Withdrawal, MonteCarloError> =
    let age = holderAge holderBirthdate month
    let costs = Hsa.qualifiedCosts age outOfPocket medicarePartsBAndD
    let amount =
        if paysFrom holderBirthdate month then
            min (max 0.0<usd> balance) (costs.outOfPocket + costs.medicarePartsBAndD)
        else
            0.0<usd>
    Hsa.qualifiedPayment rules age costs unreimbursedTotal amount

module Business.FinancialServices.MonteCarlo.Loan

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units

type LoanPayment =
    { month: Month.Month
      payment: float<usd>
      interest: float<usd>
      principal: float<usd>
      balanceAfter: float<usd> }

let private maximumPayments = 12 * 100

// Interest is a twelfth of the annual rate on the balance each month; the last payment is what pays the loan off.
// None when the payment never retires the balance within a hundred years.
let amortisation
    (balance: float<usd>)
    (annualRate: float)
    (monthlyPayment: float<usd>)
    (nextPaymentMonth: Month.Month)
    : LoanPayment list option =
    let monthlyRate = annualRate / 12.0
    let rec step (remaining: float<usd>) (month: Month.Month) (count: int) (paid: LoanPayment list) =
        if remaining <= 0.0<usd> then
            Some(List.rev paid)
        elif count >= maximumPayments then
            None
        else
            let interest = remaining * monthlyRate
            let paysOff = monthlyPayment >= remaining + interest
            let payment = if paysOff then remaining + interest else monthlyPayment
            let principal = if paysOff then remaining else payment - interest
            if principal <= 0.0<usd> then
                None
            else
                let after = if paysOff then 0.0<usd> else remaining - principal
                let entry =
                    { month = month
                      payment = payment
                      interest = interest
                      principal = principal
                      balanceAfter = after }
                step after (month |> Month.addMonths 1) (count + 1) (entry :: paid)
    step balance nextPaymentMonth 0 []

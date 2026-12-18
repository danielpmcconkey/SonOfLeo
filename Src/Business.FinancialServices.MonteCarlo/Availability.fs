module Business.FinancialServices.MonteCarlo.Availability

open NodaTime
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.HouseholdConfig

type Availability =
    | Available
    // A Roth IRA before its owner is 59½: its contribution basis is available, the rest locked.
    | ContributionBasisOnly
    | Locked
    // The HSA is not countable wealth.
    | NotCountable

type AccountFacts =
    { kind: AccountKind
      ownerBirthdate: LocalDate
      isPrimarysLastEmployerPlan: bool
      permitsPartialWithdrawalsAfterSeparation: bool }

// Each account is judged by its own owner's age; a jointly held account is a brokerage, which is always available.
// The rule of 55 reaches only the plan the configuration names as the primary Person's last, not its Roth part.
let classify
    (primaryBirthdate: LocalDate)
    (retirementDate: Month.Month)
    (month: Month.Month)
    (facts: AccountFacts)
    : Availability =
    let ownerIsFiftyNineAndAHalf = Ages.hasReached facts.ownerBirthdate 59 6 month
    let ruleOf55 =
        facts.kind = EmployerPlan
        && facts.isPrimarysLastEmployerPlan
        && facts.permitsPartialWithdrawalsAfterSeparation
        && Month.year retirementDate >= Ages.yearTurning primaryBirthdate 55
    match facts.kind with
    | Hsa -> NotCountable
    | Brokerage -> Available
    | _ when ownerIsFiftyNineAndAHalf -> Available
    | EmployerPlan when ruleOf55 -> Available
    | RothIra -> ContributionBasisOnly
    | EmployerPlan
    | Ira
    | RothEmployerPlan -> Locked

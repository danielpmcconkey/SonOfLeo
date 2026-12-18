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

/// The rule of 55 reaches only the plan the configuration names as the primary Person's last, not its Roth part.
let ruleOf55 (primaryBirthdate: LocalDate) (retirementDate: Month.Month) (facts: AccountFacts) : bool =
    facts.kind = EmployerPlan
    && facts.isPrimarysLastEmployerPlan
    && facts.permitsPartialWithdrawalsAfterSeparation
    && Month.year retirementDate >= Ages.yearTurning primaryBirthdate 55

// Each account is judged by its own owner's age; a jointly held account is a brokerage, which is always available.
let classify
    (primaryBirthdate: LocalDate)
    (retirementDate: Month.Month)
    (month: Month.Month)
    (facts: AccountFacts)
    : Availability =
    let ownerIsFiftyNineAndAHalf = Ages.hasReached facts.ownerBirthdate 59 6 month
    let ruleOf55 = ruleOf55 primaryBirthdate retirementDate facts
    match facts.kind with
    | Hsa -> NotCountable
    | Brokerage -> Available
    | _ when ownerIsFiftyNineAndAHalf -> Available
    | EmployerPlan when ruleOf55 -> Available
    | RothIra -> ContributionBasisOnly
    | EmployerPlan
    | Ira
    | RothEmployerPlan -> Locked

/// Whether the policy rolls this account into the Roth IRA at the Retirement Date: it is the Roth part of the primary
/// Person's employer plan and the policy rolls it.
let rolledIntoRothIraAtRetirement (household: HouseholdConfig) (accountName: string) : bool =
    let c = configuration household
    c.policy.rollRothEmployerPlanAtRetirement && c.employment.employerPlan.rothAccount = Some accountName

/// `classify` with the policy's rollover: from the Retirement Date a rolled Roth employer plan is judged as a Roth IRA,
/// so before 59½ its contribution basis is available and the rest locked.
let classifyAfterRollover
    (primaryBirthdate: LocalDate)
    (retirementDate: Month.Month)
    (month: Month.Month)
    (rolled: bool)
    (facts: AccountFacts)
    : Availability =
    let judgedAs =
        if rolled && facts.kind = RothEmployerPlan && month >= retirementDate then
            { facts with kind = RothIra }
        else
            facts
    classify primaryBirthdate retirementDate month judgedAs

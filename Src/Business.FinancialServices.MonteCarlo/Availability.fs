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
      // The account is part of the primary Person's last employer plan: its pre-tax account or its designated Roth
      // account (the Roth employer plan the configuration names for the primary Person's Roth deferrals).
      isPrimarysLastEmployerPlan: bool
      permitsPartialWithdrawalsAfterSeparation: bool }

/// The rule of 55, the one judgement of it: separation (the Retirement Date) in or after the calendar year the primary
/// Person turns the rules data's rule-of-55 age. It reaches only the plan the configuration names as the primary
/// Person's last and the designated Roth account in that plan (REQ-MC-9.11), nothing else. A Person attains an age the day before the birthday, so one born on January 1
/// turns it in the year before.
let ruleOf55 (ruleOf55Age: int) (primaryBirthdate: LocalDate) (retirementDate: Month.Month) (facts: AccountFacts) : bool =
    (facts.kind = EmployerPlan || facts.kind = RothEmployerPlan)
    && facts.isPrimarysLastEmployerPlan
    && facts.permitsPartialWithdrawalsAfterSeparation
    && Month.year retirementDate >= Ages.yearTurning primaryBirthdate ruleOf55Age

// Each account is judged by its own owner's age; a jointly held account is a brokerage, which is always available.
let classify
    (ruleOf55Age: int)
    (primaryBirthdate: LocalDate)
    (retirementDate: Month.Month)
    (month: Month.Month)
    (facts: AccountFacts)
    : Availability =
    let ownerIsFiftyNineAndAHalf = Ages.hasReached facts.ownerBirthdate 59 6 month
    let ruleOf55 = ruleOf55 ruleOf55Age primaryBirthdate retirementDate facts
    match facts.kind with
    | Hsa -> NotCountable
    | Brokerage -> Available
    | _ when ownerIsFiftyNineAndAHalf -> Available
    | EmployerPlan
    | RothEmployerPlan when ruleOf55 -> Available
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
    (ruleOf55Age: int)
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
    classify ruleOf55Age primaryBirthdate retirementDate month judgedAs

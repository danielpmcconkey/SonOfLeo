module Business.FinancialServices.MonteCarlo.PositionCheck

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.StartState
open Business.FinancialServices.MonteCarlo.HouseholdConfig
open Business.FinancialServices.MonteCarlo.Availability
open Business.FinancialServices.MonteCarlo.Requirement

let private accountValue (account: HouseholdAccount) : float<usdToday> =
    account.lines |> List.sumBy (fun (l: ClassifiedLine) -> l.line.marketValue)

let private basisWithin (account: HouseholdAccount) (value: float<usdToday>) : float<usdToday> =
    account.contributionBasis |> max 0.0<usdToday> |> min value

/// The Start State's holdings, with no growth or saving, judged with the candidate as the Retirement Date and each
/// owner's age at it, after the policy's rollover of the Roth employer plan into the Roth IRA. ruleOf55Age is the rules
/// data's.
let positionAt (ruleOf55Age: int) (household: HouseholdConfig) (candidate: Month.Month) : TodayPosition =
    let c = configuration household
    let primaryBirthdate = (primary household).birthdate
    let ownerBirthdate (account: HouseholdAccount) =
        match account.owner with
        | OwnedBy role -> (household |> person role).birthdate
        | Household -> primaryBirthdate
    let parts =
        accounts household
        |> List.map (fun account ->
            let value = accountValue account
            let facts =
                { kind = account.kind
                  ownerBirthdate = ownerBirthdate account
                  isPrimarysLastEmployerPlan =
                    account.accountName = c.employment.employerPlan.account
                    || c.employment.employerPlan.rothAccount = Some account.accountName
                  permitsPartialWithdrawalsAfterSeparation = c.employment.employerPlan.permitsPartialWithdrawalsAfterSeparation }
            let rolled = rolledIntoRothIraAtRetirement household account.accountName
            match classifyAfterRollover ruleOf55Age primaryBirthdate candidate candidate rolled facts with
            | Available -> value, value
            | ContributionBasisOnly -> basisWithin account value, value
            | Locked -> 0.0<usdToday>, value
            | NotCountable -> 0.0<usdToday>, 0.0<usdToday>)
    let cash = householdCashAtStart household
    { availableToday = cash + (parts |> List.sumBy fst)
      countableToday = cash + (parts |> List.sumBy snd) }

type CandidatePosition =
    { candidate: Month.Month
      position: TodayPosition
      meetsRequirement: bool }

type PositionCheck =
    { byCandidate: CandidatePosition list
      earliestMet: Month.Month option }

/// requirements.[k] is candidates.[k]'s.
let compute (ruleOf55Age: int) (household: HouseholdConfig) (candidates: Month.Month[]) (requirements: CandidateRequirement[]) : PositionCheck =
    let byCandidate =
        candidates
        |> Array.mapi (fun k candidate ->
            let position = positionAt ruleOf55Age household candidate
            { candidate = candidate
              position = position
              meetsRequirement = meets requirements.[k] position })
        |> Array.toList
    { byCandidate = byCandidate
      earliestMet = byCandidate |> List.tryFind _.meetsRequirement |> Option.map _.candidate }

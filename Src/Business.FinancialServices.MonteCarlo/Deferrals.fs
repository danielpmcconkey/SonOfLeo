module Business.FinancialServices.MonteCarlo.Deferrals

open NodaTime
open App.Utility.Result
open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.MonteCarloError
open Business.FinancialServices.MonteCarlo.Units
open Business.FinancialServices.MonteCarlo.RulesData
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.HouseholdConfig

type LimitRows =
    private
        { electiveDeferral: int
          catchUp50: int
          catchUp50Age: int
          catchUp60to63: int
          catchUp60to63FirstAge: int
          catchUp60to63LastAge: int
          rothCatchUpWageThreshold: int
          hsaSelfOnly: int
          hsaFamily: int
          hsaCatchUp: int
          hsaCatchUpAge: int }

let prepare (rules: RulesData) : Result<LimitRows, MonteCarloError> =
    let at rowId = rules |> RulesData.indexOf rowId
    result {
        let! electiveDeferral = at "limits.electiveDeferral"
        let! catchUp50 = at "limits.catchUp50"
        let! catchUp50Age = at "limits.catchUp50.age"
        let! catchUp60to63 = at "limits.catchUp60to63"
        let! firstAge = at "limits.catchUp60to63.firstAge"
        let! lastAge = at "limits.catchUp60to63.lastAge"
        let! threshold = at "limits.rothCatchUpWageThreshold"
        let! hsaSelfOnly = at "limits.hsa.selfOnly"
        let! hsaFamily = at "limits.hsa.family"
        let! hsaCatchUp = at "limits.hsa.catchUp"
        let! hsaCatchUpAge = at "limits.hsa.catchUp.age"
        return
            { electiveDeferral = electiveDeferral
              catchUp50 = catchUp50
              catchUp50Age = catchUp50Age
              catchUp60to63 = catchUp60to63
              catchUp60to63FirstAge = firstAge
              catchUp60to63LastAge = lastAge
              rothCatchUpWageThreshold = threshold
              hsaSelfOnly = hsaSelfOnly
              hsaFamily = hsaFamily
              hsaCatchUp = hsaCatchUp
              hsaCatchUpAge = hsaCatchUpAge }
    }

let private value (rules: RulesData) (year: RulesYear) (row: int) : Result<float, MonteCarloError> =
    let v = year.values[row]
    if System.Double.IsNaN v then
        let rows = RulesData.rows rules
        Error(WorkingLifeRulesValueUnsettled(RulesRow.id rows[row], year.year))
    else
        Ok v

/// A Person's age for a limit: the age reached by December 31 of the year.
let ageForLimit (birthdate: LocalDate) (year: int) : int = year - birthdate.Year

/// The first error, or every value in order.
let sequence (results: Result<'a, MonteCarloError> list) : Result<'a list, MonteCarloError> =
    List.foldBack
        (fun r acc ->
            match r, acc with
            | Ok x, Ok xs -> Ok(x :: xs)
            | Error e, _ -> Error e
            | _, Error e -> Error e)
        results
        (Ok [])

type YearLimits =
    { electiveDeferral: float<usd>
      catchUp: float<usd>
      rothCatchUpWageThreshold: float<usd> }

/// The year's employee deferral limit for the Person's age: the elective deferral limit, and the catch-up the age
/// allows (the ages 60–63 amount in place of the age-50 one).
let limitsFor (rows: LimitRows) (rules: RulesData) (birthdate: LocalDate) (year: RulesYear) : Result<YearLimits, MonteCarloError> =
    let v = value rules year
    result {
        let! elective = v rows.electiveDeferral
        let! catchUp50 = v rows.catchUp50
        let! catchUp50Age = v rows.catchUp50Age
        let! catchUp60to63 = v rows.catchUp60to63
        let! firstAge = v rows.catchUp60to63FirstAge
        let! lastAge = v rows.catchUp60to63LastAge
        let! threshold = v rows.rothCatchUpWageThreshold
        let age = float (ageForLimit birthdate year.year)
        let catchUp =
            if age >= firstAge && age <= lastAge then catchUp60to63
            elif age >= catchUp50Age then catchUp50
            else 0.0
        return
            { electiveDeferral = elective * 1.0<usd>
              catchUp = catchUp * 1.0<usd>
              rothCatchUpWageThreshold = threshold * 1.0<usd> }
    }

/// The rules data's annual HSA limit for the coverage and the holder's age.
let hsaLimitFor
    (rows: LimitRows)
    (rules: RulesData)
    (coverage: HsaCoverage)
    (holderBirthdate: LocalDate)
    (year: RulesYear)
    : Result<float<usd>, MonteCarloError> =
    let v = value rules year
    result {
        let! limit = v (if coverage = Family then rows.hsaFamily else rows.hsaSelfOnly)
        let! catchUp = v rows.hsaCatchUp
        let! catchUpAge = v rows.hsaCatchUpAge
        let extra = if float (ageForLimit holderBirthdate year.year) >= catchUpAge then catchUp else 0.0
        return (limit + extra) * 1.0<usd>
    }

type HsaMonth = { employee: float<usd>; employer: float<usd> }

/// The limit less the employer's annual amount, and the employer's amount, each paid in twelve equal parts.
let hsaForMonth (annualLimit: float<usd>) (employerAnnual: float<usd>) : HsaMonth =
    let employer = max 0.0<usd> employerAnnual
    { employee = max 0.0<usd> (annualLimit - employer) / 12.0
      employer = employer / 12.0 }

type Election =
    { pretaxPercent: float
      rothPercent: float
      bonusPercent: float
      matchSchedule: MatchTier list
      hasRothAccount: bool }

let election (plan: EmployerPlan) : Election =
    { pretaxPercent = plan.pretaxDeferralPercent
      rothPercent = plan.rothDeferralPercent
      bonusPercent = plan.bonusDeferralPercent
      matchSchedule = plan.matchSchedule
      hasRothAccount = plan.rothAccount.IsSome }

// Pre-tax amounts go to the employer plan, Roth amounts to its Roth account; the match goes to the employer plan.
type DeferralMonth =
    { salaryPretax: float<usd>
      salaryRoth: float<usd>
      bonusPretax: float<usd>
      bonusRoth: float<usd>
      employerMatch: float<usd>
      contributedThisYear: float<usd> }

/// The employer percentage the schedule gives for a deferral percentage: the tier with the highest threshold reached.
let matchPercent (schedule: MatchTier list) (deferralPercent: float) : float =
    schedule
    |> List.filter (fun t -> t.deferralAtLeast <= deferralPercent + 1e-9)
    |> List.sortBy _.deferralAtLeast
    |> List.tryLast
    |> Option.map _.employerPercent
    |> Option.defaultValue 0.0

/// One month's employee deferrals and match. Contributions count against the year's limit in date order: the
/// salary's pre-tax then Roth deferral, then the bonus deferral when the bonus is paid. The part beyond the elective
/// deferral limit is catch-up; it is Roth when the prior year's wages exceed the threshold, and not made at all then
/// if the plan has no Roth account. The match is on the salary deferrals actually made.
let forMonth
    (election: Election)
    (limits: YearLimits)
    (priorYearWages: float<usd>)
    (contributedSoFar: float<usd>)
    (salary: float<usd>)
    (bonus: float<usd>)
    : DeferralMonth =
    let catchUpRoth = priorYearWages > limits.rothCatchUpWageThreshold
    let baseLimit = limits.electiveDeferral
    let totalLimit =
        if catchUpRoth && not election.hasRothAccount then baseLimit else baseLimit + limits.catchUp
    // Returns (pre-tax made, Roth made, contributed after).
    let contribute (isPretax: bool) (wanted: float<usd>) (soFar: float<usd>) =
        let made = max 0.0<usd> (min wanted (totalLimit - soFar))
        let after = soFar + made
        if isPretax && catchUpRoth then
            let beyondBase = max 0.0<usd> (after - max soFar baseLimit)
            made - beyondBase, beyondBase, after
        elif isPretax then
            made, 0.0<usd>, after
        else
            0.0<usd>, made, after
    let p1, r1, after1 = contribute true (salary * election.pretaxPercent) contributedSoFar
    let p2, r2, after2 = contribute false (salary * election.rothPercent) after1
    let p3, r3, after3 = contribute true (bonus * election.bonusPercent) after2
    let salaryDeferred = p1 + r1 + p2 + r2
    let match' =
        if salary > 0.0<usd> then
            salary * matchPercent election.matchSchedule (float (salaryDeferred / salary))
        else
            0.0<usd>
    { salaryPretax = p1 + p2
      salaryRoth = r1 + r2
      bonusPretax = p3
      bonusRoth = r3
      employerMatch = match'
      contributedThisYear = after3 }

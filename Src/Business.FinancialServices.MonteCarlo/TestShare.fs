module Business.FinancialServices.MonteCarlo.TestShare

open Business.FinancialServices.MonteCarlo.SharedContracts

type Share =
    { count: int
      lives: int
      share: float
      standardError: float }

let share (count: int) (lives: int) : Share =
    let p = float count / float lives
    { count = count
      lives = lives
      share = p
      standardError = sqrt (p * (1.0 - p) / float lives) }

type Measurement =
    { bankrupt: Share
      stressFree: Share
      medianYearsShortAmongBankrupt: float option }

let measure (outcomes: RetirementOutcome[]) : Measurement =
    let lives = outcomes.Length
    let yearsShort = outcomes |> Array.choose (fun (o: RetirementOutcome) -> o.bankruptcy |> Option.map _.yearsShort)
    let stressFree = outcomes |> Array.filter (fun (o: RetirementOutcome) -> o.stressFree) |> Array.length
    { bankrupt = share yearsShort.Length lives
      stressFree = share stressFree lives
      medianYearsShortAmongBankrupt = Percentile.inclusive 0.5 yearsShort }

type Verdict =
    { bankruptShareFailing: bool
      stressFreeShareFailing: bool }

/// A test share fails when it misses its threshold by more than two of its standard errors.
let failing (maxFailureRate: float) (minStressFreeShare: float) (test: Measurement) : Verdict =
    { bankruptShareFailing = test.bankrupt.share - maxFailureRate > 2.0 * test.bankrupt.standardError
      stressFreeShareFailing = minStressFreeShare - test.stressFree.share > 2.0 * test.stressFree.standardError }

module Business.FinancialServices.MonteCarlo.HouseholdPath

open Business.FinancialServices.MonteCarlo
open Business.FinancialServices.MonteCarlo.SharedContracts
open Business.FinancialServices.MonteCarlo.Requirement

/// Each Life's crossing (records.[n − 1] is Life n's): the index of the first candidate whose Requirement its own
/// position meets; None when it meets none.
let crossings (candidates: Month.Month[]) (requirements: CandidateRequirement[]) (records: ProjectionRecord[]) : int option[] =
    records
    |> Array.map (fun record ->
        Array.init candidates.Length id
        |> Array.tryFind (fun k -> record |> positionAt candidates.[k] |> meets requirements.[k]))

/// How many Lives have crossed by each candidate.
let crossedByCandidate (candidateCount: int) (crossings: int option[]) : int[] =
    Array.init candidateCount (fun k -> crossings |> Array.filter (fun c -> c |> Option.exists (fun at -> at <= k)) |> Array.length)

type HouseholdPath =
    { crossings: int option[]
      crossedCount: int[]
      sharesCrossed: float[]
      quarterCrossedBy: Month.Month option
      halfCrossedBy: Month.Month option
      threeQuartersCrossedBy: Month.Month option }

/// The first candidate by which at least numerator/denominator of the Lives have crossed.
let crossedBy (numerator: int) (denominator: int) (lives: int) (candidates: Month.Month[]) (crossedCount: int[]) : Month.Month option =
    crossedCount
    |> Array.tryFindIndex (fun count -> count * denominator >= numerator * lives)
    |> Option.map (fun k -> candidates.[k])

let compute (candidates: Month.Month[]) (requirements: CandidateRequirement[]) (records: ProjectionRecord[]) : HouseholdPath =
    let lives = records.Length
    let crossed = crossings candidates requirements records
    let counts = crossedByCandidate candidates.Length crossed
    { crossings = crossed
      crossedCount = counts
      sharesCrossed = counts |> Array.map (fun count -> float count / float lives)
      quarterCrossedBy = crossedBy 1 4 lives candidates counts
      halfCrossedBy = crossedBy 1 2 lives candidates counts
      threeQuartersCrossedBy = crossedBy 3 4 lives candidates counts }

module Business.FinancialServices.MonteCarlo.LifeBits

/// One yes/no outcome per Life, Life 1 first: bit k of byte k / 8, least significant first, is Life k + 1's.
type LifeBits = { bits: byte[]; lives: int }

let empty: LifeBits = { bits = [||]; lives = 0 }

/// The outcomes of Lives 1 to outcomes.Length.
let ofArray (outcomes: bool[]) : LifeBits =
    let bits = Array.zeroCreate ((outcomes.Length + 7) / 8)
    outcomes |> Array.iteri (fun k yes -> if yes then bits.[k / 8] <- bits.[k / 8] ||| (1uy <<< (k % 8)))
    { bits = bits; lives = outcomes.Length }

/// Life n's outcome (n from 1).
let get (b: LifeBits) (n: int) : bool = (b.bits.[(n - 1) / 8] >>> ((n - 1) % 8)) &&& 1uy = 1uy

/// The bit string as stored, and back: base64.
let toBase64 (b: LifeBits) : string = System.Convert.ToBase64String b.bits

let ofBase64 (lives: int) (text: string) : LifeBits = { bits = System.Convert.FromBase64String text; lives = lives }

module Business.FinancialServices.MonteCarlo.Rng

open System
open Business.FinancialServices.MonteCarlo.SharedContracts

// xoshiro256** (Blackman and Vigna, 2018), its state four successive SplitMix64 outputs from the seed.
type Generator =
    private
        { mutable s0: uint64
          mutable s1: uint64
          mutable s2: uint64
          mutable s3: uint64 }

type RandomStream =
    | Monthly
    | ChiSquare
    | Parameter

let private splitMix64 (state: uint64) : uint64 * uint64 =
    let next = state + 0x9e3779b97f4a7c15UL
    let z1 = (next ^^^ (next >>> 30)) * 0xbf58476d1ce4e5b9UL
    let z2 = (z1 ^^^ (z1 >>> 27)) * 0x94d049bb133111ebUL
    next, z2 ^^^ (z2 >>> 31)

let create (seed: uint64) : Generator =
    let x1, a = splitMix64 seed
    let x2, b = splitMix64 x1
    let x3, c = splitMix64 x2
    let _, d = splitMix64 x3
    { s0 = a; s1 = b; s2 = c; s3 = d }

let private rotl (x: uint64) (k: int) : uint64 = (x <<< k) ||| (x >>> (64 - k))

let next (g: Generator) : uint64 =
    let result = rotl (g.s1 * 5UL) 7 * 9UL
    let t = g.s1 <<< 17
    g.s2 <- g.s2 ^^^ g.s0
    g.s3 <- g.s3 ^^^ g.s1
    g.s1 <- g.s1 ^^^ g.s2
    g.s0 <- g.s0 ^^^ g.s3
    g.s2 <- g.s2 ^^^ t
    g.s3 <- rotl g.s3 45
    result

/// Uniform in [0, 1): the top 53 bits times 2⁻⁵³.
let uniform (g: Generator) : float = float (next g >>> 11) * (1.0 / 9007199254740992.0)

let private setCode (set: FutureSetId) : uint64 =
    match set with
    | Training -> 1UL
    | Validation -> 2UL
    | Test -> 3UL

let private streamCode (stream: RandomStream) : uint64 =
    match stream with
    | Monthly -> 1UL
    | ChiSquare -> 2UL
    | Parameter -> 3UL

/// (set <<< 60) ||| (stream <<< 52) ||| n: one seed per (set, stream, n), so no seed is in two sets. A negative n
/// would fill the set's and stream's bits when widened, so it is refused.
let seedFor (set: FutureSetId) (stream: RandomStream) (n: int) : uint64 =
    if n < 0 then
        raise (ArgumentOutOfRangeException(nameof n, n, "A Future's number cannot be negative."))
    (setCode set <<< 60) ||| (streamCode stream <<< 52) ||| uint64 n

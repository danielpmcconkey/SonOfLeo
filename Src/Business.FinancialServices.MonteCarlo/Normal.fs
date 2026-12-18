module Business.FinancialServices.MonteCarlo.Normal

open Business.FinancialServices.MonteCarlo

// Marsaglia's polar method. Each accepted pair gives two normals, returned in order: u·f, then v·f.
type Stream =
    private
        { rng: Rng.Generator
          mutable spare: float
          mutable hasSpare: bool }

let create (seed: uint64) : Stream = { rng = Rng.create seed; spare = 0.0; hasSpare = false }

let uniform (stream: Stream) : float = Rng.uniform stream.rng

let next (stream: Stream) : float =
    if stream.hasSpare then
        stream.hasSpare <- false
        stream.spare
    else
        let mutable result = 0.0
        let mutable drawing = true
        while drawing do
            let u = 2.0 * Rng.uniform stream.rng - 1.0
            let v = 2.0 * Rng.uniform stream.rng - 1.0
            let s = u * u + v * v
            if s < 1.0 && s > 0.0 then
                let f = sqrt (-2.0 * DeterministicMath.log s / s)
                result <- u * f
                stream.spare <- v * f
                stream.hasSpare <- true
                drawing <- false
        result

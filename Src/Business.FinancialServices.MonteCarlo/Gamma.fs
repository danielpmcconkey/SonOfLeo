module Business.FinancialServices.MonteCarlo.Gamma

open System
open Business.FinancialServices.MonteCarlo

/// Gamma(shape, 1) by Marsaglia and Tsang (2000), for shape at least 1; normals and uniforms from the one stream.
let next (stream: Normal.Stream) (shape: float) : float =
    if not (shape >= 1.0) then
        raise (ArgumentOutOfRangeException(nameof shape, shape, "Marsaglia–Tsang here needs a shape of at least 1."))
    let d = shape - 1.0 / 3.0
    let c = 1.0 / sqrt (9.0 * d)
    let mutable result = 0.0
    let mutable drawing = true
    while drawing do
        let x = Normal.next stream
        let t = 1.0 + c * x
        if t > 0.0 then
            let v = t * t * t
            let u = Normal.uniform stream
            let x2 = x * x
            if u < 1.0 - 0.0331 * x2 * x2
               || DeterministicMath.log u < 0.5 * x2 + d * (1.0 - v + DeterministicMath.log v) then
                result <- d * v
                drawing <- false
    result

/// Chi-square with ν degrees of freedom, 2 × Gamma(ν/2); ν at least 2.
let chiSquare (stream: Normal.Stream) (degreesOfFreedom: float) : float = 2.0 * next stream (degreesOfFreedom / 2.0)

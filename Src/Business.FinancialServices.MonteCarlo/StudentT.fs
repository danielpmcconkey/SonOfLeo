module Business.FinancialServices.MonteCarlo.StudentT

open Business.FinancialServices.MonteCarlo

/// √((ν − 2)/W): times a normal vector, a Student-t vector with ν degrees of freedom whose variances and
/// correlations equal the normal vector's. ν must exceed 2.
let scale (degreesOfFreedom: float) (w: float) : float = sqrt ((degreesOfFreedom - 2.0) / w)

/// The scale for one month, W drawn from the chi-square stream.
let draw (chiSquareStream: Normal.Stream) (degreesOfFreedom: float) : float =
    Gamma.chiSquare chiSquareStream degreesOfFreedom |> scale degreesOfFreedom

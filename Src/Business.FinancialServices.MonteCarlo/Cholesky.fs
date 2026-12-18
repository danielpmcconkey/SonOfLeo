module Business.FinancialServices.MonteCarlo.Cholesky

/// The lower-triangular L with L·Lᵀ = the symmetric matrix (Cholesky–Banachiewicz); None when it is not positive
/// semidefinite. A pivot below −10⁻¹² × the largest diagonal fails; one within ±10⁻¹² × it is taken as zero,
/// with its column below set to zero, which a semidefinite matrix allows only when that column's remainder is
/// itself within 10⁻⁶ × the largest diagonal (r² ≤ pivot × diagonal).
let factor (matrix: float[,]) : float[,] option =
    let n = Array2D.length1 matrix
    let largest = Seq.init n (fun i -> abs matrix[i, i]) |> Seq.fold max 0.0
    let pivotTolerance = 1e-12 * largest
    let remainderTolerance = 1e-6 * largest
    let l = Array2D.zeroCreate n n
    let mutable ok = true
    for i in 0 .. n - 1 do
        for j in 0 .. i do
            if ok then
                let mutable sum = matrix[i, j]
                for k in 0 .. j - 1 do
                    sum <- sum - l[i, k] * l[j, k]
                if i = j then
                    if sum < -pivotTolerance then ok <- false
                    elif sum <= pivotTolerance then l[i, i] <- 0.0
                    else l[i, i] <- sqrt sum
                elif l[j, j] = 0.0 then
                    if abs sum > remainderTolerance then ok <- false
                else
                    l[i, j] <- sum / l[j, j]
    if ok then Some l else None

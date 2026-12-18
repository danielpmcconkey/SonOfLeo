module Business.FinancialServices.MonteCarlo.DeterministicMath

open System

// log and exp are line-for-line ports of fdlibm 5.3 e_log.c and e_exp.c: IEEE + − × ÷ and bit manipulation only,
// so every machine gives the same bits. The platform's Math.Log and Math.Exp are not.

let private hi (x: float) : int = int (BitConverter.DoubleToInt64Bits x >>> 32)

let private lo (x: float) : uint32 = uint32 (BitConverter.DoubleToInt64Bits x)

let private withHi (h: int) (x: float) : float =
    let low = BitConverter.DoubleToInt64Bits x &&& 0xffffffffL
    BitConverter.Int64BitsToDouble((int64 h <<< 32) ||| low)

let private ln2Hi = 6.93147180369123816490e-01
let private ln2Lo = 1.90821492927058770002e-10
let private two54 = 1.80143985094819840000e+16
let private lg1 = 6.666666666666735130e-01
let private lg2 = 3.999999999940941908e-01
let private lg3 = 2.857142874366239149e-01
let private lg4 = 2.222219843214978396e-01
let private lg5 = 1.818357216161805012e-01
let private lg6 = 1.531383769920937332e-01
let private lg7 = 1.479819860511658591e-01

let log (input: float) : float =
    let mutable x = input
    let mutable hx = hi x
    let lx = lo x
    let mutable k = 0
    let mutable special = None
    if hx < 0x00100000 then
        if (hx &&& 0x7fffffff) = 0 && lx = 0u then
            special <- Some Double.NegativeInfinity
        elif hx < 0 then
            special <- Some Double.NaN
        else
            k <- k - 54
            x <- x * two54
            hx <- hi x
    match special with
    | Some s -> s
    | None when hx >= 0x7ff00000 -> x + x
    | None ->
        k <- k + ((hx >>> 20) - 1023)
        hx <- hx &&& 0x000fffff
        let i = (hx + 0x95f64) &&& 0x100000
        x <- withHi (hx ||| (i ^^^ 0x3ff00000)) x
        k <- k + (i >>> 20)
        let f = x - 1.0
        if (0x000fffff &&& (2 + hx)) < 3 then
            if f = 0.0 then
                if k = 0 then
                    0.0
                else
                    let dk = float k
                    dk * ln2Hi + dk * ln2Lo
            else
                let r = f * f * (0.5 - 0.33333333333333333 * f)
                if k = 0 then
                    f - r
                else
                    let dk = float k
                    dk * ln2Hi - ((r - dk * ln2Lo) - f)
        else
            let s = f / (2.0 + f)
            let dk = float k
            let z = s * s
            let mutable i2 = hx - 0x6147a
            let w = z * z
            let j = 0x6b851 - hx
            let t1 = w * (lg2 + w * (lg4 + w * lg6))
            let t2 = z * (lg1 + w * (lg3 + w * (lg5 + w * lg7)))
            i2 <- i2 ||| j
            let r = t2 + t1
            if i2 > 0 then
                let hfsq = 0.5 * f * f
                if k = 0 then
                    f - (hfsq - s * (hfsq + r))
                else
                    dk * ln2Hi - ((hfsq - (s * (hfsq + r) + dk * ln2Lo)) - f)
            elif k = 0 then
                f - s * (f - r)
            else
                dk * ln2Hi - ((s * (f - r) - dk * ln2Lo) - f)

let private huge = 1.0e+300
let private twom1000 = 9.33263618503218878990e-302
let private oThreshold = 7.09782712893383973096e+02
let private uThreshold = -7.45133219101941108420e+02
let private invln2 = 1.44269504088896338700e+00
let private p1 = 1.66666666666666019037e-01
let private p2 = -2.77777777770155933842e-03
let private p3 = 6.61375632143793436117e-05
let private p4 = -1.65339022054652515390e-06
let private p5 = 4.13813679705723846039e-08

let exp (input: float) : float =
    let hxSigned = hi input
    let xsb = (hxSigned >>> 31) &&& 1
    let hx = hxSigned &&& 0x7fffffff
    let ln2HiSigned = if xsb = 0 then ln2Hi else -ln2Hi
    let ln2LoSigned = if xsb = 0 then ln2Lo else -ln2Lo
    let halfSigned = if xsb = 0 then 0.5 else -0.5
    if hx >= 0x7ff00000 then
        if (hx &&& 0xfffff) <> 0 || lo input <> 0u then input + input
        elif xsb = 0 then input
        else 0.0
    elif hx >= 0x40862E42 && input > oThreshold then
        huge * huge
    elif hx >= 0x40862E42 && input < uThreshold then
        twom1000 * twom1000
    elif hx <= 0x3fd62e42 && hx < 0x3e300000 then
        1.0 + input
    else
        let mutable x = input
        let mutable hiPart = 0.0
        let mutable loPart = 0.0
        let mutable k = 0
        if hx > 0x3fd62e42 then
            if hx < 0x3FF0A2B2 then
                hiPart <- x - ln2HiSigned
                loPart <- ln2LoSigned
                k <- 1 - xsb - xsb
            else
                k <- int (invln2 * x + halfSigned)
                let t = float k
                hiPart <- x - t * ln2Hi
                loPart <- t * ln2Lo
            x <- hiPart - loPart
        let t = x * x
        let c = x - t * (p1 + t * (p2 + t * (p3 + t * (p4 + t * p5))))
        if k = 0 then
            1.0 - ((x * c) / (c - 2.0) - x)
        else
            let y = 1.0 - ((loPart - (x * c) / (2.0 - c)) - hiPart)
            if k >= -1021 then
                withHi (hi y + (k <<< 20)) y
            else
                withHi (hi y + ((k + 1000) <<< 20)) y * twom1000

/// x to a non-negative integer power by repeated squaring.
let intPow (x: float) (n: int) : float =
    let mutable result = 1.0
    let mutable b = x
    let mutable e = n
    while e > 0 do
        if e &&& 1 = 1 then
            result <- result * b
        b <- b * b
        e <- e >>> 1
    result

/// Integer y by repeated squaring (a negative one as its reciprocal); otherwise exp(y × log x).
let pow (x: float) (y: float) : float =
    if y = Math.Floor y && abs y < 2147483648.0 then
        let n = int y
        if n >= 0 then intPow x n else 1.0 / intPow x -n
    else
        exp (y * log x)

// Newton's method on x¹² = a, in IEEE arithmetic only; NaN when a is not positive, which has no such root to find
// (callers refuse a rate at or below −100% before converting it).
let twelfthRoot (a: float) : float =
    if not (a > 0.0) then
        nan
    else
        let mutable x = 1.0 + (a - 1.0) / 12.0
        let mutable i = 0
        let mutable moving = true
        while moving && i < 100 do
            let x11 = intPow x 11
            let next = x - (x11 * x - a) / (12.0 * x11)
            moving <- next <> x
            x <- next
            i <- i + 1
        x

/// An annual rate as the monthly rate that compounds to it: (1 + r)^(1/12) − 1.
let monthlyRate (annual: float) : float = twelfthRoot (1.0 + annual) - 1.0

# Slice 2 — fresh-reader review (CodeReviewer, then ArchReviewer)

Diff: `git diff origin/montecarlo-build...montecarlo-build-s2-names` at 78dc599.
Gate 0: `Checks/run-all.sh` 14 pass, 1 skip (traceability, off main). Solution builds with no warnings.
Monte Carlo tests: 106 pass, 2 fail. The 2 failures are the REQ-MC-5.2 pair already ruled in
`s2-failures.md`, so they are not reported again here.

## Checked and found correct

- `Rng.fs`: SplitMix64 (constants, shifts 30/27/31) and xoshiro256** `next` match the reference C
  code by Blackman and Vigna, line by line. The uniform is the top 53 bits × 2⁻⁵³.
- `Normal.fs`: Marsaglia polar. It rejects s ≥ 1 and s = 0, computes f = √(−2 ln s / s), and returns
  u·f and then v·f.
- `Gamma.fs`: Marsaglia–Tsang (2000). It uses d = a − 1/3 and c = 1/√(9d), redraws when t ≤ 0, and
  has the squeeze 1 − 0.0331x⁴ and the log test. Chi-square is 2·Gamma(ν/2).
- `StudentT.fs`: √((ν − 2)/W) gives unit variance for ν > 2. One W is drawn per month for all three
  series, which keeps the correlations. `LognormalGenerator.create` refuses ν ≤ 2.
- `DeterministicMath.log` and `exp`: compared statement by statement with fdlibm 5.3 `e_log.c` and
  `e_exp.c`. No difference found. I also ran an empirical check (not committed): 2,000,000 inputs
  against the platform's `Math.Log` and `Math.Exp`. The inputs covered subnormals, |f| < 2⁻²⁰,
  results in the subnormal range and the overflow edge. The worst difference was 1 ulp, which is
  fdlibm's stated bound. ±0, negatives, NaN and ±∞ all match.
- Seeds: the map is injective and keeps the three sets disjoint for 0 ≤ n < 2³¹. Each seed depends
  on the set, the stream and n alone.
- Thread scheduling: nothing depends on it. Each `Generate` call creates its own `Rng.Generator`
  and `Normal.Stream` from the seed, and `LognormalGenerator` is immutable. There is no module-level
  mutable state (`check-montecarlo-determinism` passes), and the slice uses no platform
  transcendental functions.
- The expected values in the tests come from an independent Python reference, not from the code
  under test. Normal and Student-t golden values are compared exactly.

## Findings

**CR-1 — should-fix.** `Src/Business.FinancialServices.MonteCarlo/DeterministicMath.fs:27,99`.
The fdlibm ports have no golden-value tests of their own, though design §5.2 calls for them.
- `log` is exercised exactly at only the ten s-values inside the polar golden test.
- `exp` is exercised only within 1e-15 absolute (`Futures.fs` 5.1/5.4 goldens). At 0.08 that is
  about 70 ulps, so it does not pin "the same bits on every machine".
- These branches are never exercised: |f| < 2⁻²⁰, the subnormal rescale, exp's k < −1021, and the
  overflow and underflow edges.

A regression in a port would go unnoticed.
*Fix:* add a table of log and exp at chosen arguments, one or more per branch, and compare exactly.
Take the expected values from Java's `StrictMath.log`/`StrictMath.exp`, which are fdlibm 5.3. That
reference is independent and bit-exact. Once it is in place, the Future goldens can be tightened.

**CR-2 — should-fix.** Code that this slice creates and that has no test:
- `FutureTables.fs:49` `build`: CPI and wage index at January 1, COLA by year, the projected rules
  years, and the NaN for an undetermined value.
- `Splice.fs:9` `create`, including `SpliceReplayStartsOutsideFuture`.
- `HistoricalReplayGenerator.create`'s `ReplayStartMonthOutsideHistory`, and the replay's
  truncation at the end of history.
- The refusals `FatTailDegreesOfFreedomNotAboveTwo`, `FutureNumberNegative` and
  `FutureReturnOutOfRange`.

The build plan names "the Future-derived tables on a hand-built Future" as testable in this slice.
Only `cumulativeInflation` and `stockIndexAndPeak` are tested.
*Fix:* add hand-built-Future tests for `build` and `Splice.create`, and one sad-path test per
refusal. Alternatively, record which slice owns each.

**CR-3 — note.** `Rng.fs:60` `seedFor` takes a negative n and sign-extends it. I confirmed that
`seedFor Training Monthly -1` and `seedFor Test Monthly -1` are both `0xFFFFFFFFFFFFFFFF`. So
disjointness rests on the caller's guard. `FutureGenerators.fs:40-49` draws from the parameter
stream before its `n < 0` check. The result is discarded, so this is harmless today.
*Fix:* take n as `uint32`, or guard inside `seedFor`. Also move the `n < 0` check before the
parameter draw.

**CR-4 — note.** `RandomNumbers.fs:89`: "the seed of Future n is the same … alone or among a
thousand" cannot fail. `seedFor` is a pure function, and the test repeats the literal check of the
test above it. The real claim is covered by `futureFiveThreeWays` in `Futures.fs`.
*Fix:* drop it, or merge it into the stated-seed test.

**CR-5 — note.** `DeterministicMath.fs:164` `twelfthRoot`:
- At a = 0 it does not converge in 100 iterations. `monthlyRate -1` gives −0.99985.
- For a < 0 it returns garbage. `monthlyRate -1.5` gives 142.9.

Nothing refuses an as-of inflation, an expected inflation or a real cash spread at or below −100%.
*Fix:* refuse such rates at configuration and Assumption Set validation, or make `monthlyRate`
return a Result.

**CR-6 — note.** `Cholesky.fs:4-26`: the remainder tolerance of 10⁻⁶ × the largest diagonal is not
in design §5.5. A zero pivot whose remainder is ≤ 10⁻⁶ is accepted and set to zero. That matrix is
not positive semidefinite: its determinant is about −10⁻¹⁴. This is harmless for correlations given
to two decimals.
*Fix:* add the rule to design §5.5, so the spec's "one that is not fails" is ruled as "within
tolerance".

**CR-7 — note.** `Gamma.next` and `Cholesky.factor` have no direct tests, though the design's test
table lists both. They are covered indirectly, through the Student-t goldens at ν = 5 and 10 and
through `LognormalGenerator.create`. This is acceptable; no change is needed unless the table is to
be followed literally.

**AR-1 — note.** `ParameterConversion.fs:75` `assetMonthly` takes `item: string` ("stock" or
"bond"), only to name the asset in errors. An `AssetClass` case would keep the error's wording in
`toMessage`, where `Src/README.md` puts error text.

No household facts were found. There are no REQ annotations in Src, no waived ids in the tests, and
no reads of or writes to SonOfLeo.

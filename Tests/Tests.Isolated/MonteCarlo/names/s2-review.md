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

## Disposition (fixer, 2026-12-18)

The two `s2-failures.md` cases (REQ-MC-5.2) were Src bugs, fixed:
- A set missing a listed parameter: `MonteCarloDataConverters.readAssumptionSets` first reads the
  file as a JSON document and finds the first set leaving off a parameter (or giving it no numeric
  `value`); it fails with the new `AssumptionSetParameterMissing(set, parameter)`, e.g. ("Vanguard",
  "bond volatility"). The test now matches that case, and also removes J.P. Morgan's whole inflation
  group ("inflation rate").
- `filledFrom` of the six current income yields now names the outside source as the data file words
  it: "S&P Dow Jones Indices, S&P 500 monthly factsheet" and "iShares Core U.S. Aggregate Bond ETF
  (AGG) product page". `check-montecarlo-data.sh` maps the Summary's "filled (current)" to the
  Source cell of the "Current income yields" table (up to its quoted date), and fails if they
  differ (seen to fail by putting "current" back).

- **CR-1 — fixed.** New tests compare `DeterministicMath.log` (28 arguments) and `exp` (25) bit for
  bit with Java 21's `StrictMath` (fdlibm 5.3), covering every branch: zero, infinity, subnormal
  rescale, |f| < 2⁻²⁰ with each f/k combination, both polynomial branches with k = 0 and k ≠ 0;
  exp's |x| < 2⁻²⁸, k = 0, k = ±1, general k, k < −1021 (subnormal results), overflow, underflow and
  the overflow edge; NaN checked as NaN. The program is in `s2-seen-to-fail.md`. The Future goldens
  (REQ-MC-5.1 stock, bond and inflation; REQ-MC-5.4 twelve months) now compare bits; their expected
  values come from the same Java reference (the Python ones were up to ~1e-16 away, inside 1e-15).
- **CR-2 — fixed / carried.** New tests: negative Future number (REQ-MC-5.4, off and on parameter
  uncertainty), ν ≤ 2 (REQ-MC-3.22), replay start outside history and the replay's truncation at
  history's end (REQ-MC-5.9), an expected return at or below −100% (REQ-MC-5.3, naming the asset).
  `FutureTables.build` and `Splice.create` are carried to slices 6 and 10 (`s2-carried.md`).
- **CR-3 — fixed.** `Rng.seedFor` raises `ArgumentOutOfRangeException` on a negative n;
  `Generate` checks n before drawing parameters. Test cites REQ-MC-5.6; design §5.6 notes it.
- **CR-4 — fixed.** The test now generates Future 500 alone and as the 501st of 1,001 Futures from
  one generator, compares the paths bit for bit, and reads both first months back to the stated
  seed's first normal.
- **CR-5 — fixed.** `AssumptionSet.create` refuses an expected inflation or real cash spread at or
  below −100% (`AssumptionSetRateNotAboveMinusOne`); `forAssumptionSet` refuses such an as-of
  inflation (`AsOfInflationNotAboveMinusOne`); `twelfthRoot` returns NaN for a non-positive
  argument instead of iterating. Tests cite REQ-MC-5.3 and 5.1. Configuration-time validation of the
  as-of inflation belongs to slice 3.
- **CR-6 — fixed.** The 10⁻⁶ remainder tolerance and its reading of "positive semidefinite" are in
  design §5.5; a test pins it (remainder 10⁻⁷ accepted, 10⁻⁵ refused).
- **CR-7 — fixed.** Direct tests: Gamma draws for shapes 1, 2.5 and 5 bit for bit (REQ-MC-5.4);
  Cholesky factors of two stated matrices bit for bit and a non-PSD matrix with none (REQ-MC-5.2).
- **AR-1 — fixed.** `assetMonthly` takes an `AssetClass` (Stock | Bond); `FutureReturnOutOfRange` and
  `FutureReturnConversionNotConverged` carry it and `toMessage` words it.

No REQ annotation was in Src. No test was weakened; every changed or added test is in
`s2-seen-to-fail.md`.

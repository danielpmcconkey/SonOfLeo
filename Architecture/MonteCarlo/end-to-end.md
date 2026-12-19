# End to end: a reduced Run through the command line, and what a full Run would take

Branch `montecarlo-build` @637aeda, Release build (`dotnet build SonOfLeo.slnx -c Release -m:2`: 0 warnings, 0 errors).
Measured 2026-12-19 on the build container: 4 cores, 16 GB, no GPU. Nothing else heavy ran during the timed runs.

## 1. Set-up

- Databases: the throwaway `sonofleo_test` (with the shared test fixture already staged) and `sonofleo_montecarlo_test`.
  Every results migration was already applied to `sonofleo_montecarlo_test`, including
  `202612191200-UnsettledPlansAndNullableYearsShort.sql` (the `unsettled_plans` table exists and `median_years_short` is
  nullable). No other database was touched.
- The CLI was started as the Integrated tests start it: `dotnet Ui.MonteCarloCli.dll` from
  `Tests/Tests.Integrated/bin/Release/net10.0`, whose `appsettings.json` names the two test connection strings. Its
  runtime configuration has the server collector on.
- Household configuration: the invented exemplar (`Tests/Tests.Helpers/MonteCarlo/household.exemplar.json`) with the
  same edits the Integrated CLI tests make to fit the SonOfLeo test fixture (`MonteCarloCli.fs`, `householdJsonFor`):
  - persons Sam Example and Alex Example;
  - the fixture's five investment accounts by name;
  - the fixture's asset-class mapping;
  - every ledger cash account counted as household cash, and every ledger liability excluded;
  - the employer plan on Sam 401k with no Roth account, and no outstanding grants;
  - only the rental mortgage as a loan, on 34 Example Avenue;
  - an invented earnings record to 2025;
  - a 2027 Roth conversion of $5,000.

  The tests' size cuts were **not** made. The Horizon stays at age 95, so Lives are full length. The Floor is at the
  exemplar's full amounts. The lump sums are kept. The spouse's income is kept, so the spouse-income sensitivity has
  something to change.
- As-of date 2026-10-15 (the fixture's d3 + 5 days, as the tests use).
- One alternate rules file: the built-in rules data with only its version changed (`2027.1-alternate-e2e`).

## 2. Sizing: `estimate` first

`estimate` at the exemplar's own test settings, with the same edits: candidates 2026-11 to 2037-06 (128), $25,000 step,
$5,000,000 ceiling, N = 1,000, four Assumption Sets, four sensitivities.

```
Sampled candidate: 2032-03
Seconds per scan Life: 0.02966
Seconds per replay Life: 0.0217
Projected Lives: 130467840
Projected hours on 4 processors: 268.40
Warning: the Run is projected to take more than 10 hours.
```

The command itself took 30 minutes. It times one candidate's scans on one thread.

N cannot be reduced: 1,000 is the spec's minimum (`FutureSetLivesBelowMinimum`). So the Run was reduced in its
candidate range and its grid only.

## 3. The reduced Run

**Configuration** (Run `8a8d074e-da52-4da9-ab8f-8334178b103f`):
- one candidate, 2026-11 (the first of the month after the as-of date, so the present position is measured too);
- grid $0 to $8,000,000 in steps of $1,000,000;
- N = 1,000;
- all four Assumption Sets, both correlations (−0.3, +0.3);
- sensitivities: scheduled Social Security, spouse income, one alternate rules set, parameter uncertainty;
- replays 1966-01, 1973-01 and 2000-01, with a 30-year minimum window;
- `--threads 4`.

```
run --household hmain2.json --as-of 2026-10-15 --alternate-rules alt-rules.json --report-dir <dir> --threads 4
```

| Measure | Value |
|---|---|
| Status | **Completed**; report written (76 KB HTML) |
| Lives simulated | 218,961 (194,961 Retirement and replay Lives by Assumption Set, plus 24,000 Projection Lives) |
| Wall time | 1,799.7 s (29.995 min); simulation 1,798.4 s |
| Lives a second | 122 |
| CPU time (process, user + system) | 6,515.9 s |
| **Per-Life core-ms** | 6,515.9 s ÷ 218,961 = **29.8 core-ms** (thread time 1,798.4 × 4 ÷ 218,961 = 32.9 ms) |
| Peak resident memory (`VmHWM`) | 2,901,848 kB ≈ **2.8 GiB** |

**Unsettled plans** (stored, and shown in the report's Run facts):

| Assumption Set | Unsettled | Plans | Lives with one |
|---|---|---|---|
| Vanguard (deciding: with all sensitivities) | 3 | 6,192,423 | 3 of 123,126 |
| J.P. Morgan | 0 | 843,298 | 0 of 20,108 |
| BlackRock | 2 | 751,171 | 2 of 18,337 |
| Historical | 0 | 1,534,875 | 0 of 33,390 |

**Calibration of `estimate`.** `estimate` on this same configuration projected 219,360 Lives and 0.52 hours on 4
processors. The Run lived 218,961 Lives in 0.50 hours. The estimate is accurate to a few percent.

**What the Run found on this invented household** (the full report is in
`e2e-sample/montecarlo-2026-10-15-8a8d074e-da52-4da9-ab8f-8334178b103f.html`). It is retiring at 44 on a fixture
portfolio of about $17,000.
- Vanguard: an Available Requirement of $6,000,000. The Total Requirement is unreachable at $8,000,000.
- Historical: $5,000,000 and $5,000,000.
- J.P. Morgan and BlackRock: unreachable.
- The binding test is the stress-free share. It reaches 75% only around $5–6 M (for example 709 stress-free of 960
  Lives evaluated at $5 M under Vanguard, in the earlier Run below). Few Lives run out of money from $3 M up.
- The present position fails, as it should for $17,000.
- The approximation check agrees in 3 of 3.
- Because the deciding set's Total Requirement is unreachable, the report has no year-by-year chart ("no retirement to
  chart"). The chart-Lives step is the one step this Run did not exercise.

An earlier Run, on the same household with a $500,000 step and a $5,000,000 ceiling (`5dc66c48-…`), also completed. It
lived 176,368 Lives in 1,416.5 s (125 a second), at 29.5 core-ms a Life, with a peak of 2.7 GiB. Its unsettled plans
were Vanguard 3, BlackRock 2 and the others 0. Its only Requirement was Historical's, at $4.5 M.

## 4. Determinism across thread counts, and scaling

A smaller Run, T (`5b4f7c1a-…`), used the same household with these settings:
- Vanguard only;
- candidate 2026-11;
- grid $0, $2.5 M and $5 M;
- N = 1,000;
- sensitivities: scheduled Social Security, spouse income and parameter uncertainty.

It was then `rerun` twice.

| Run | Threads | Lives | Simulation s | Lives/s | CPU s | Peak RSS |
|---|---|---|---|---|---|---|
| T `5b4f7c1a` (run) | 4 | 38,995 | 260.4 | 150 | 967.7 | 1.41 GiB |
| `5c206220` (rerun of T) | 1 | 38,995 | 890.5 | 44 | 984.4 | 1.16 GiB |
| `1952c41f` (rerun of T) | 2 | 38,995 | 483.6 | 81 | 995.2 | 1.07 GiB |

**Stored rows identical.** For each results table, the rows were hashed (MD5 over each row's JSON, sorted) with
these fields replaced:
- each Run id removed;
- each scope id replaced by the scope's kind, rules version, set, correlation and ordinal;
- the Retirement Life id removed;
- the timestamps and `rerun_of` removed from the `run` row.

All thirteen tables match between T and each rerun, with the same counts and the same hashes. The tables are `run`,
`run_scope` (8), `projection_life` (8,000), `projected_split` (2), `grid_point` (48), `requirement` (8),
`requirement_measure` (8), `replay_result` (4), `retirement_life` (3), `present_position` (4), `position_check` (1),
`household_path` (1) and `unsettled_plans` (1). The three reports are byte-identical once the Run id, the started and
completed times and the "Re-run of" cell are masked.

**Scaling efficiency** (same work, wall time):
- 2 threads: 890.5 ÷ (2 × 483.6) = **0.92**;
- 4 threads: 890.5 ÷ (4 × 260.4) = **0.855**.

CPU per Life barely moves with the thread count (967.7–995.2 CPU s for the same Lives). The loss is idle time, not
extra work. 8 cores have not been measured; the range below assumes **0.75–0.90**, with 0.82 central.

## 5. A full Run on the target machine (8 cores, 23 GB, no GPU)

**Per-Life cost.** The measured figure is 29.8 core-ms per Life, on Lives retiring at 44 and running to age 95
(50.9 years). Cost scales roughly with length:
- `estimate` timed 34.2 ms a scan Life at 2026-11;
- it timed 29.7 ms at 2032-03, which is 45.5 years to age 95.

Per 40-year Life (design §12's unit) that is 29.8 × 40 ÷ 50.9 = **23.4 core-ms**. Design §12.1 assumed 1.0 ms, so the
real Life costs about 23 times the assumption. That matches speed-pass.md's 20–24 ms.

**Hours** = Life count × core-ms ÷ 1000 ÷ 3600 ÷ 8 cores ÷ efficiency × load.
- Efficiency is 0.75–0.90 (central 0.82).
- Load (this container's sharing, and the desktop's unknown per-core speed) is 0.85–1.15 (central 1.0).
- The low end uses 0.90 and 0.85; the high end uses 0.75 and 1.15.

### 5.1 Design §12.2's configuration

84 candidates, N = 1,000, four sets, two correlations, $25,000 step, $5,000,000 ceiling, the four sensitivities.

**(a) With the design's Life count.** Design §12.3 assumes average Requirements of $1.2 M and $2.5 M, so most grid
points pass, and each passing point costs a full N.
- 334 M forty-year Lives × 23.4 ms = 7.82 M core-s = 2,172 core-hours.
- ÷ 8 = 271 h at perfect scaling.
- **≈ 330 h** at 0.82 (range 256–416 h).

**(b) With this household's count, from `estimate`.** `estimate`'s projection at 128 candidates is 268.4 hours on
4 processors at perfect scaling. That is 1,074 core-hours, or 130.5 M Lives at its own per-Life costs.
- 84 of 128 candidates: 704 core-hours, 85.6 M Lives.
- Check: 85.6 M × 29.8 ms = 709 core-hours, so the two agree.
- ÷ 8 = 88 h at perfect scaling.
- **≈ 107 h** at 0.82 (range 83–135 h).

The count is lower here because this household's Requirements sit near or above the ceiling. Most grid points then
fail after 250–960 Lives instead of passing on a full 1,000.

### 5.2 Design §12.4's "reasonable" configuration

Ceiling ≈ 1.5 × the expected Total Requirement ($2.5 M × 1.5 = $3.75 M), $25,000 step, N = 1,000, four sets, the four
sensitivities, 84 candidates.

Using the design's §12.3 count, per scope and candidate, in units of N full Lives:
- above the Requirements: ((3.75 − 1.2) + (3.75 − 2.5)) ÷ 0.025 × 0.92 = 140;
- below: (48 + 100) × 0.25 = 37;
- measurement: 4;
- total: 181.

Then:
- 16 scopes × 84 × 181 × 1,000 × 0.91 = 221 M forty-year Lives.
- × 23.4 ms = 5.18 M core-s = 1,439 core-hours.
- ÷ 8 = 180 h at perfect scaling.
- **≈ 219 h** at 0.82 (range 170–276 h).

For this invented household a 1.5× ceiling would not shrink anything. Its Total Requirement at 44 is above $8 M, so
1.5× of it is above the §12.2 ceiling, and 5.1(b) is its better guide.

**Verdict under §12.4.** Both configurations are far over 10 hours: 107–330 h at §12.2, and about 219 h at the
reasonable configuration. **That is the escalation §12.4 provides for.** Nothing here was changed.

### 5.3 What would bring it under 10 hours (arithmetic only)

The budget is 10 h × 8 cores × 0.82 = 65.6 core-hours. At 23.4 ms per 40-year Life, that is about 10.1 M forty-year
Lives. The reasonable configuration's 221 M has to come down by about 22×. Each lever below multiplies the hours. The
units are the §12.3 per-scope-and-candidate units, with the $1.2 M and $2.5 M Requirements.

- **N:** not a lever. 1,000 is the spec's floor, and hours rise in proportion to N above it.
- **Candidate range:** hours are proportional to the number of candidates.
  - At $25k / $3.75 M, one candidate is 2.6 h, so 10 h allows about 3.8 candidates.
  - 84 → 12 candidates (one year) takes 7× off: 219 → 31 h.
- **Step:** the points above and below the Requirement scale with 1 ÷ step. The 4 measurement units per scope and
  candidate do not.

  | Step | Units | Change | Hours at 84 candidates |
  |---|---|---|---|
  | $25k | 181 | | 219 h |
  | $50k | 92 | ÷2.0 | 112 h |
  | $100k | 48 | ÷3.75 | 58 h |
  | $250k | 21.7 | ÷8.3 | 26 h |
  | $500k | 12.8 | ÷14 | 16 h |

- **Ceiling:** each $1 M of ceiling above the Requirements costs about 74 units at a $25k step (2 searches × 40 points ×
  0.92). Lowering $3.75 M to $3.0 M takes 181 → 126 units: ÷1.44, 219 → 152 h. The ceiling must stay above the
  Requirement, or the month reads as unreachable.
- **Floor:** with any grid, the measurement at the Requirements alone is 16 × 84 × 4 × 1,000 × 0.91 = 4.9 M Lives,
  about **4.9 h**, at 84 candidates. So 84 candidates can never come in much under 5 h.

Combinations that come in at about 10 h or less (central efficiency):

| Step | Ceiling | Candidates | Hours |
|---|---|---|---|
| $25k | $3.75 M | 3 | 7.8 h |
| $50k | $3.0 M | 10 | 9.4 h |
| $100k | $3.75 M | 14 | 9.8 h |
| $100k | $3.0 M | 20 | 10.0 h |
| $250k | $3.75 M | 31 | 9.7 h |
| $500k | $3.75 M | 53 | 9.8 h |
| $500k | $3.0 M | 68 | 9.9 h |

For comparison, the design's 11.5-hour figure (§12.3) would need the Life about 23 times faster than measured.

## 6. Memory

The peak resident set was:
- 2.8 GiB for the 4-thread Run with one candidate;
- 1.1–1.4 GiB for the smaller Run T;
- 0.7 GiB for `estimate` at one candidate;
- 1.6 GiB for `estimate` at 128 candidates.

A full Run keeps more candidate snapshots in each Projection Life. Design §12.5 puts this at about 0.5 MB a Projection
Life at 84 candidates, or about 2 GB for a residency group's 4,000. Its store is capped at 8 GB by
`MonteCarloProjectionStoreBudgetBytes`. Add the server collector's per-core heaps on 8 cores, and the full Run should
stay well inside 23 GB. That is an inference: a full Run was not run here.

## 7. The sample report

`e2e-sample/montecarlo-2026-10-15-8a8d074e-da52-4da9-ab8f-8334178b103f.html` is the report the 30-minute Run wrote,
unchanged. Checked before committing:
- Every person, account, property, balance and amount in it comes from the test fixture (Sam, Alex and Jordan Example;
  34 Example Avenue; the F- ledger codes) and the invented exemplar.
- It holds no file paths, host or database names, or connection details.
- Machine-specific content is limited to the Run's start and completion times and the code version (the commit hash).

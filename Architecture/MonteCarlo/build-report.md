# Monte Carlo build report: the retirement simulator, version 1

**For** Dan (owner) and Hobson (auditor). **Branch** `montecarlo-build`, at `e612964` when this report was written
(2026-12-19). Nothing here has been merged to `main`.

This report says what was built, how it was tested, how long a full Run would take, what was decided along the way,
every change made to the spec, every place the build took the reading least favourable to retiring early, and the
questions only Dan can answer. It holds no household facts. Every figure about a household comes from the invented
exemplar or the invented test fixture.

When a requirement id is cited, a few words after it say what it means. "The spec" is
`Specs/Behavioral/MonteCarlo.md`. "The rules data" is `Specs/Data/MonteCarloRules.md` and its JSON.

---

## 1. What was built

### 1.1 Projects

| Project | Tier | What it does |
|---|---|---|
| `Src/Business.FinancialServices.MonteCarlo` | Business | The simulation core. It is pure: no database, no files, no clock. It references `App.Utility` only. It holds the rules data, the Assumption Sets and the market history as embedded files. It covers taxes, Social Security, healthcare, working life, the retirement month, the annual plan, the buckets, the Retirement Life, and the financial independence test. |
| `Src/Business.FinancialServices.MonteCarloResults` | Business | The results store. One module per results table. Every function takes a results-only transaction, so it cannot reach SonOfLeo's database by type. |
| `Src/Ui.InterfaceBridge` (new files only) | Ui | Contracts and converters for the data files, the household configuration, the Start State and the results. The HTML report writer. The Start State read (it calls existing read routes in process). The Run flow in `Routes/MonteCarloRoutes.fs`: `run`, `rerun`, `report`, `validate`, `estimate`. |
| `Src/Ui.MonteCarloCli` | Ui | The command line. A thin dispatcher: it parses arguments and calls the routes. |
| `App.DataAccessLayer/SimulationResults.fs` | App | A second data source for the results database only, with its own transaction type and execute functions. |
| `DbMigration/MonteCarloScripts/` and the Migrator | — | Four scripts that build the results database (schema `montecarlo`, 13 tables). The Migrator gained `--target results`. Its old invocation still targets SonOfLeo. |
| `Checks/check-montecarlo-data.sh`, `check-montecarlo-determinism.sh`, `check-results-isolation.sh` | — | The rules JSON matches its document; the core uses no CPU-dependent maths and no shared mutable state; the results store never touches SonOfLeo's transaction. |

### 1.2 How to run it

From `Src/README.md`. Build from a git checkout: a Run refuses a build with no commit, and a build with uncommitted
changes is stamped `-dirty`.

```
dotnet run --project Src/Ui.MonteCarloCli -- run --household <file> --report-dir <directory> [--as-of <yyyy-mm-dd>] [--alternate-rules <file>]... [--threads <n>]
dotnet run --project Src/Ui.MonteCarloCli -- rerun <run id> --report-dir <directory> [--threads <n>]
dotnet run --project Src/Ui.MonteCarloCli -- report <run id> --report-dir <directory>
dotnet run --project Src/Ui.MonteCarloCli -- validate --household <file> [--as-of <yyyy-mm-dd>] [--alternate-rules <file>]...
dotnet run --project Src/Ui.MonteCarloCli -- estimate --household <file> [--as-of <yyyy-mm-dd>] [--alternate-rules <file>]... [--threads <n>]
```

- `--as-of` defaults to today. `--threads` defaults to the processor count. Results do not depend on it.
- Run `validate` first. It checks every input and simulates nothing.
- Run `estimate` before an overnight Run. It prints the projected hours and warns above ten. It does not refuse.
- `run` prints the Run's id, the report's path, the Lives simulated, the wall time, Lives a second, and the count of
  unsettled plans per Assumption Set (see §4.4).
- `rerun` re-simulates a stored Run from its own stored inputs. It refuses a different code version and names the
  commit to check out.
- Exit codes: 0 done; 1 the Run's error on stderr; 2 a command line it cannot read.
- A Debug build reads `SONOFLEO_DEV_CONNSTR` and `SONOFLEO_MONTECARLO_DEV_CONNSTR`. A Release build reads the
  `_PROD_` pair. Each is the name of an environment variable that holds the connection string.
- Memory for kept Projection Lives is capped by `MonteCarloProjectionStoreBudgetBytes` (8 GB when absent). Past it,
  a Life re-simulates its Projection Life, with the same result.

**Migrations.** `Migrator --target results` builds the results database. `DbMigration/MonteCarloScripts/README.md`
lists five manual steps per environment (create the database by hand, grant CREATE, add environment rows 4–6 if
needed, register and mark CreateDatabase applied, then apply). **Its rule: do not run `--target results` against
the real migration database until this Migrator is on `main`.** An older Migrator would see the results scripts as
pending for SonOfLeo's own database. Answering `y` there would run `create database` and `create schema` against
`sonofleo_{env}`.

### 1.3 Where results go

- **The results database** (`sonofleo_montecarlo_{env}`, schema `montecarlo`). Thirteen tables: `run` (the header,
  with the Start State, the configuration, the rules data, the alternate rules, the Assumption Sets and the market
  history, all as used), `run_scope`, `projection_life`, `projected_split`, `grid_point`, `requirement`,
  `requirement_measure`, `replay_result`, `retirement_life`, `present_position`, `position_check`,
  `household_path`, `unsettled_plans`. Nothing is written to SonOfLeo's database.
- **The report**: one HTML file, `montecarlo-<as-of date>-<run id>.html`, in `--report-dir`. The directory must be
  outside any git working tree; the route refuses one inside. `report <run id>` rewrites it from the stored Run
  alone. A sample is in `Architecture/MonteCarlo/e2e-sample/`.

### 1.4 Pointing it at the real configuration

- **The household file** is one JSON file. It lives outside the repository. Its format is documented by the
  invented exemplar, `Tests/Tests.Helpers/MonteCarlo/household.exemplar.json`, and design §8.1. Unknown or missing
  items fail the Run before any Life, naming the item (REQ-MC-3.1: the configuration is read strictly). An item
  given twice also fails.
- **Top-level sections:** `formatVersion`, `persons`, `horizonAge`, `state`, `accounts`, `assetClassMapping`,
  `ledger`, `employment`, `spouseIncome`, `floor`, `lumpSums`, `loans`, `loanBalanceTolerance`, `rental`,
  `socialSecurity`, `carriedFromWorkingLife`, `healthcare`, `policy`, `test`, `economy`.
- **What the household must fill** (no default):
  - the primary Person and the spouse, by their SonOfLeo Person names (birthdates come from SonOfLeo);
  - each Investment Account's kind and target mix, and any contributions;
  - the asset-class mapping for every benchmark or investment type the Start State holds;
  - which ledger cash accounts count as household cash, and which liabilities are settled from it or left out;
  - employment: base salary and raise, service start, take-home rate, spending allowance, the employer plan
    (deferrals, match, annual employer contribution), bonus, grants;
  - the spouse's income, the Floor lines, the Lump Sums, the loans, the rental (rent and depreciation);
  - each Person's Social Security earnings record and claiming age (the primary's record ends the year before the
    as-of year);
  - healthcare: the age-21 benchmark premium for the rating area, HSA coverage tier, out-of-pocket and supplemental
    costs;
  - the policy's parameters (bucket years, ACA cap margin, Roth conversions by year, the Roth plan rollover);
  - the test's parameters: thresholds, correlations, deciding Assumption Set, Assumption Sets, search start and end,
    grid step and ceiling, Lives per Future set (at least 1,000), replay start months and minimum window, discount
    and withdrawal tax rates, drawdown depth, Funded Ratio minimum, fat tails and parameter uncertainty;
  - the economy: the inflation rate at the as-of date.
- **Items with defaults** (from the spec): bonus deferral 0, vest years 3, carried items 0, chained-CPI gap 0.2
  points, degrees of freedom 5, medical trend = Part B's, search start = the month on or after the 55th birthday,
  tax household = the two Persons, the real-wage differential = the rules data's, the bracket fill's top rate 12%.
  `null` takes the default.
- **As-of.** `--as-of yyyy-mm-dd` reads the Start State as of that date. Default today.
- **Alternate rules.** `--alternate-rules <file>`, repeatable. Each file is a full rules-data JSON in the format of
  the built-in `rules-2027.1.json`, with its own `version`. Two files with the same version are refused. A file with
  no version is refused, naming it. The end-to-end Run used the built-in rules with only the version changed.

### 1.5 Was a new read route into SonOfLeo needed?

**No.** The Start State is read through six existing read routes, called in process: `Person List`,
`Account FetchAll`, `Account FetchBalances`, `InvestmentAccount List`, `Holding FetchAsOf`, `Property List`.

`git diff main...montecarlo-build --stat -- Src` (against `origin/main`) shows 138 files, 19,915 lines added, 6
removed. Outside the two new Monte Carlo projects, the new CLI and the new bridge files, these existing files changed:

| File | Change | Why |
|---|---|---|
| `App.DataAccessLayer/App.DataAccessLayer.fsproj` | One `<Compile Include>` for the new `SimulationResults.fs` | The results data source. |
| `App.DataAccessLayer/DalError.fs` | Two new cases for a missing or empty results connection setting | The results data source's errors. |
| `App.DataAccessLayer/DbConnection.fs` | Three functions `private` → `internal` | So the results data source reuses the connection-string checks. No behaviour change. |
| `App.DataAccessLayer/ExecuteReader.fs` | New `RowReader` getters (`getInt64`, `getIntArray`, `getDouble`, `getDoubleOption`, `getDoubleArray`, `getDoubleOptionArray`); `readRawRows` `private` → `internal` | The results tables store doubles and arrays; slice 12 review CR-2 asked to share the reader instead of copying it. Additive. |
| `App.Utility/File.fs` | New `readTextFile` | Reading the household file and alternate rules whole. Additive. |
| `Ui.InterfaceBridge/Ui.InterfaceBridge.fsproj` | Nine new `<Compile Include>`s and two project references (the core and the results store) | The new bridge files. |
| `Src/README.md` | Inventory rows for the new projects and `SimulationResults`; a "Running the retirement simulator" section | Documentation. |

No existing behaviour, schema or data of SonOfLeo changed.

---

## 2. Test results

Run on 2026-12-19 at `e612964`, on the build container, with the two test connection strings set
(`SONOFLEO_TEST_CONNSTR`, `SONOFLEO_MONTECARLO_TEST_CONNSTR`). Postgres was already up.

| Run | Result |
|---|---|
| `dotnet build SonOfLeo.slnx -m:2` (Debug) | Build succeeded. **0 warnings, 0 errors.** |
| `Tests.Isolated` | **Total 1,720: passed 1,720, failed 0, skipped 0.** |
| `Tests.Integrated` | **Total 1,906: passed 1,906, failed 0, skipped 0.** |
| `bash Checks/run-all.sh` | **`15 passed, 0 failed, 1 skipped`** |

**The last placeholder, written.** `Tests/Tests.Isolated/MonteCarlo/SocialSecurity.fs`:
``REQ-MC-3.19 a configured level of the wage base gives each pre-retirement year's earnings as that year's wage base,
the same as no configured level`` was carried from slice 3 as a skipped placeholder. It is now written: the exemplar
is read with its explicit `"WageBase"` level and with the level removed, and each gives 2026 and 2027 earnings of
184,500 and 192,300 (the published wage bases). It passes, and each of its two assertions was seen to fail
(`names/s3-seen-to-fail.md`). The Isolated count above is from re-running the suite after writing it.

**Checks, one by one:**

| Check | Result |
|---|---|
| check-apperror-coverage | PASS (report-only: 373 of 526 error cases referenced in Tests, across 14 error types; 153 listed as untested) |
| check-clock | PASS |
| check-compile-order | PASS |
| check-confirm-naming | PASS |
| check-hardwired-dates | PASS |
| check-montecarlo-data | PASS |
| check-montecarlo-determinism | PASS |
| check-npgsql | PASS |
| check-open-order | PASS |
| check-peer-guard | PASS |
| check-result-iserror | PASS |
| check-results-isolation | PASS |
| check-test-ddl | PASS |
| check-testingerror | PASS |
| check-tomessage-wildcard | PASS |
| check-traceability | SKIP: "on branch 'montecarlo-build', not main: traceability is enforced on main after merge (README step 13)" |

**Every active requirement is tested.** The check: I took every bold `**REQ-MC-x.y**` in the spec (113 ids), and
every `REQ-MC-x.y` inside a double-backtick test name in `Tests/**/*.fs` (106 ids). The ids in the spec but in no
test name are exactly the seven in the Waived and Unenforceable tables: REQ-MC-2.3, 3.23, 4.1, 5.7, 13.1 (waived),
13.3, 13.5 (unenforceable). No test name cites an id the spec lacks. A grep for those seven ids anywhere in `Tests/`
(names or comments) finds nothing. The Withdrawn table is empty.

**Tests seen to fail.** Each slice recorded every assertion perturbed and seen to fail
(`Tests/Tests.Isolated/MonteCarlo/names/*-seen-to-fail.md`). I scanned them for exceptions:
- Records of tests that, at the time, could not be seen to fail (slice 5's 18 placeholders, slice 9's
  `Assert.Fail` seams and the two plans refused before their assertions, slice 10's two concerns, slice 7's
  REQ-MC-10.4 cash case, slice 8's conversion placeholder) were each later written, fixed or renamed, and seen to
  fail in their later slice's record. Slice 10's fixer reports "the suite has no `Assert.Fail` left" in the Life's
  tests.
- One test was corrected because it passed when perturbed: slice 10's `REQ-MC-6.2 REQ-MC-7.10 rescaling leaves ...
  unchanged` compared NaN with NaN. It now compares recorded years and was seen to fail.
- **Every test has been seen to fail**, the REQ-MC-3.19 wage-base test included (written last, above).

---

## 3. End-to-end timing and the full-Run estimate

From `end-to-end.md` and `speed-pass.md`.

### 3.1 What one Life costs

| Stage | ms per Life (one core) |
|---|---|
| Design assumption (§12.1) | 1.0 |
| Speed pass, base (slice 9) | 65 |
| After prototypes P1–P5 | 38.1 |
| After per-Run and per-Life precompute | **21** (3.1–3.3× faster, every bit unchanged) |
| After the credit-cliff hold (round 1; failing Lives now live to the end) | 24.0 |
| After round 2 | 20.3 |
| End-to-end Run, measured (Lives retiring at 44, to 95) | 29.8 core-ms; **23.4 per 40-year Life** |

So a real Life costs about 21–23 ms per 40 years: about 23 times the design's assumption. Exact speedups cannot close
that. The main multiplier is the annual plan's iteration count (a mean of about 6 passes, more in hard years).

### 3.2 The end-to-end Run

A reduced Run through the CLI, on the invented exemplar fitted to the test fixture. Release build, 4 cores, 16 GB.
One candidate month, a grid of $0 to $8 M in $1 M steps, N = 1,000, all four Assumption Sets, both correlations, all
four sensitivities, three replays.

- **Completed.** 218,961 Lives in 1,799.7 s (30 min), 122 Lives a second, peak memory 2.8 GiB. Report written.
- Unsettled plans: Vanguard 3 of 6.19 M plans; BlackRock 2 of 0.75 M; the others 0.
- `estimate` on the same configuration projected 0.52 h. The Run took 0.50 h. It is accurate to a few percent.
- **Determinism.** A smaller Run was re-run on 1 and 2 threads. All thirteen tables' rows hashed identical to the
  4-thread Run (ids and times masked). Reports byte-identical once masked.
- **Scaling.** 0.92 on 2 threads, 0.855 on 4. CPU per Life barely moves; the loss is idle time. 8 cores not measured;
  the estimate assumes 0.75–0.90 (0.82 central).

### 3.3 A full Run on the desktop (8 cores, 23 GB)

| Configuration | Hours (central) | Range |
|---|---|---|
| Design §12.2 (84 candidates, $25k step, $5 M ceiling, N = 1,000, 4 sets, 2 correlations, 4 sensitivities), design's Life count (334 M) | **≈ 330 h** | 256–416 h |
| Same, this household's Life count from `estimate` (85.6 M) | **≈ 107 h** | 83–135 h |
| Design §12.4's "reasonable" configuration (ceiling 1.5 × the expected Requirement = $3.75 M, $25k step) | **≈ 219 h** | 170–276 h |

Both are far over 10 hours. That is the escalation design §12.4 and the brief's stop condition 3 provide for (§7,
question 1). Nothing was cut to hide it.

### 3.4 What would reach 10 hours

The budget is about 65.6 core-hours, or about 10.1 M forty-year Lives. The reasonable configuration needs about 22×
fewer.

- **N** is not a lever: 1,000 is the spec's floor (REQ-MC-12.6: each Future set has at least 1,000 Lives).
- **Candidates:** hours scale with them. 84 → 12 (one year) takes 219 h to 31 h.
- **Step:** $50k → 112 h; $100k → 58 h; $250k → 26 h; $500k → 16 h (at 84 candidates).
- **Ceiling:** $3.75 M → $3.0 M takes 219 h to 152 h. It must stay above the Requirement.
- **Floor:** measuring at the Requirements alone costs about 4.9 h at 84 candidates.

Combinations at about 10 h or less: $25k / $3.75 M / 3 candidates (7.8 h); $50k / $3.0 M / 10 (9.4 h);
**$100k / $3.75 M / 14 (9.8 h)**; $100k / $3.0 M / 20 (10.0 h); $250k / $3.75 M / 31 (9.7 h); $500k / $3.75 M / 53
(9.8 h); $500k / $3.0 M / 68 (9.9 h).

Memory: a full Run should stay well inside 23 GB (inference; the store is capped at 8 GB).

---

## 4. Design and review decisions, and how each was settled

### 4.1 The design's escalation candidates (`design-rulings.md`)

| Id | What | Settled |
|---|---|---|
| E-1 | Run time | Not escalated at design time. Build every exact speedup, an `estimate` command and a warning above 10 h. Measure end to end; escalate only if a reasonable configuration still exceeds 10 h. **It does** (§3, §7 Q1). |
| E-2 | A plan that never settles fails the Run | Built as REQ-MC-9.2 said, recorded as a risk. Later changed by spec edit CV-1 (§4.4). |
| E-3 | Roth five-year clock | No start year in the configuration. Roth earnings treated as never qualified. Flag 1. |
| E-4 | Spousal benefit | Pay the smaller of the rules data's larger-of rule and the statutory own-plus-excess rule. Flag 2. |
| E-5 | Social Security earnings exclude pre-tax deferrals | Built as the spec says; flagged (flag 3). |

### 4.2 The architecture review (AR-*, `arch-review-design.md`)

- **AR-1** (run time a gate): folded into E-1.
- **AR-2** (spousal rule against the spec's words): the departure stands under the brief's least-favourable rule;
  the spec was later edited to say it (PR-6, edit 20).
- **AR-3** (the replay window): ruled from the spec's text. The window is the configured minimum window from the
  candidate, cut at the Horizon. The stricter, literal reading; the Funded Ratio leg is never vacuous. Edit 18.
- **AR-4** (the first correlation's data was dropped too early): accepted. Both correlations stay in memory until the
  Requirement is known.
- **AR-5, AR-6** (shared state between Lives): accepted. Replay results built before simulation and read-only; no
  state reused across Lives without a full reset.
- **AR-7** (Funded Ratio healthcare): the spec's literal words built and flagged (flag 4).
- **AR-8** (carryforward character, as-of-year wages): flagged (flags 5 and 6).
- **AR-9** (results routing by convention): fixed by type. `ResultsTransaction` cannot reach SonOfLeo.
- **AR-10** (Run flow in the CLI): moved into `MonteCarloRoutes`; the CLI is a thin dispatcher.
- **AR-11, AR-12**: results keyed by the alternate rules set's version; the Run stores every input as used and the
  code and model versions; `rerun` refuses another code version.
- **AR-13**: determinism rules became `check-montecarlo-determinism.sh`.
- **AR-14, AR-15**: test seams for thread count, order and re-run; a core error type; a failing Run names the
  lowest-indexed failing Life whatever the thread order.
- **AR-16 to AR-23**: accepted (project references, infinite Funded Ratio stored as null plus a flag, completion
  instant, `persistBatch`, ceiling on the grid, percentile at p = 1, empty code version refused, replay yields from
  data, Migrator default unchanged).

### 4.3 The plan review (PR-*, `plan-review.md`)

The plan's coverage was checked mechanically: 113 spec ids, 106 in slices exactly once, 7 waived or unenforceable.

- **PR-1**: slice order restructured so REQ-MC-7.1 (the order of steps in a month) is tested where every step exists
  (slice 10).
- **PR-2, PR-3, PR-5, PR-8, PR-9**: each requirement moved to, or also cited in, the first slice able to observe it;
  each "fails the Run" built in the slice that owns it.
- **PR-4**: every Life's outcome carries its policy (REQ-MC-9.1: the policy is a parameter, recorded per Life).
- **PR-6**: the spousal benefit and Roth-earnings readings written into the spec (edits 20, 21), so tests assert what
  the spec says.
- **PR-7**: slices 7 and 12 split; fourteen slices in all.
- **PR-10, PR-11, PR-12**: business descriptions stripped of mechanism; shared-file edit rules; a throwaway results
  test database so integrated tests can be seen to fail in the cloud.

### 4.4 Plan convergence: the credit cliff, CL-1/CL-2, and round 3

The speed pass found that the annual plan (REQ-MC-9.2: each year's planned withdrawal, tax estimate and expected
premium tax credit, solved by iteration) often did not settle within 100 passes on the exemplar. Under the spec then,
that failed the Run. About half the sampled Lives failed.

- **The credit cliff.** When the year's income sits near a Medicaid or ACA limit, the expected credit itself moves
  the income across the limit. With the credit, income falls below the line (no credit); without it, income rises
  above (a credit). There is no fixed point.
- **CL-1** (round 1): once the credit fell to zero after being positive, hold it at zero. Non-convergence at
  2028-01 fell from 32 of 60 Lives to 4. But it also held the credit on a single transient zero.
- **CL-2** (round 2): hold only on a real flip-flop (positive, zero, positive, zero). Plus a relaxation after pass 64
  for W and T. All four remaining benchmark plans then settled.
- **Round 3** (the smoke Runs still failed in 3 of 4 tiny Runs). A harvest of about 748,000 plans found 29 Lives
  with plans that did not settle, by four mechanisms (cap binding with a slow swing; the bracket fill swinging with
  the tax estimate; a 2-cycle across the cliff; a slow drift). None is a rule making the step jump.
  - **Fix:** after pass 80, relax every carried value, with a secant (Barzilai–Borwein) step factor. A plan is still
    accepted only where an undamped step moves nothing by $1. 28 of the 29 then settled.
  - **Fallback (CV-1):** a plan not settled in 100 passes no longer fails the Run. It takes, among its last 20
    passes, the one with the smallest credit, then the largest tax estimate, then the largest withdrawal. It is
    counted as unsettled; the Run stores and reports the count per Assumption Set. Observed rate: about 1 plan in a
    million (e.g. 3 of 6.19 M under Vanguard end to end).
  - **Accepted deviation (CR-7):** 7 plans of about 748,000, which used to settle after pass 80, now settle sooner on
    the relaxed path, within $1 of the old result but not to the same bits.

### 4.5 The speed pass

Exact speedups only: no warm start, no change to the plan's start or stopping rule, no reordered float operation.
Guarded by a bit-for-bit hash of three exemplar Lives (`LifeExactness.fs`). 65 → 21 ms per Life. A further
array-based projection step (3–5 ms more) was not taken: it would duplicate the month's rules in a second
implementation. It is the next exact lever if wanted.

### 4.6 Per-slice review findings, by theme

Each slice had a code review (CR-*) and an architecture review (AR-*), then a fixer applied the build lead's
rulings (`names/s<k>-review.md`, "Disposition").

- **Law and rules-data defects fixed in Src.** Part D premium rounding (s1); NIIT on a net capital loss and on an
  allowed rental loss (s4 CR-1/CR-2, edits S4-1/S4-2); the capital loss carryforward used only by the lesser of the
  deduction and taxable income (s4 CR-3); a Person born on 1 January attaining 65 a year early (s4 CR-5); exactly 138%
  of poverty is Medicaid (s5); Medicare beginning in the month a Person attains 65 (s5 CR-2); RMD ages on the
  birthday itself (s8 CR-1); the prior-December balance for the first RMD (s8); COLAs missing before 2025 (s9 C-1,
  edit S9-2).
- **Spec gaps that the build filled, then wrote into the spec.** See §5: deferral order and match schedule (s6),
  indexation timing (S8-3), Roth order (S7-2), conversion schedule by year (S8-6), the middle band's unused plan
  (S9-1, C-8), the locked amount's account (S10-1).
- **Rules-data checking.** The data check now ties every rule, parameter, rounding and flag in the JSON to its
  document (s1 CR-1 to CR-5), seen to fail on 19 seeded changes.
- **Determinism and exactness.** Bit-for-bit maths against Java's fdlibm (s2 CR-1); thread count and task order
  give identical results (s10 CR-8, s11 CR-2, s14 CR-15); culture-independent report formatting (s13 CR-1);
  name-based row ids (s14 CR-12).
- **Robustness of the Run.** Failure after the header marks the Run Failed (s14 CR-4); a bounded Projection-Life
  store (s14 AR-2); unsettled counts stored (s14 AR-4); a nullable median Years Short (s14 CR-10).
- **Layering and hygiene.** REQ ids out of Src comments; one rule-of-55 function; shared helpers moved to their
  owners; the results reader shared, not copied (s12 CR-2).

---

## 5. Every spec edit, with its reason

From `spec-edits.md`. Edits 1–21 are in `Specs/Behavioral/MonteCarlo.md`; 22–24 and S9-2 are in the rules data.
None changes a threshold or the definition of bankruptcy, stress or passing, except where the reason says it is a
least-favourable reading (then it is also in §6). The Waived and Unenforceable tables are untouched. No requirement
was added, renumbered or withdrawn.

| # | Where | Change | Reason |
|---|---|---|---|
| 1 | §1 Horizon | A Life's last month is the last that begins before the Horizon birthday. | Which month is last was open. |
| 2 | §1 Funded Ratio | Measured at each month's end on later flows; annual rate applied monthly as (1+r)^(1/12) − 1. | The ratio needed a time in the month. |
| 3 | §1 Percentile Life | Lives ranked by countable wealth in today's dollars, each deflated by its own inflation. | Nominal and deflated rankings differ. |
| 4 | REQ-MC-2.1 (the Start State's accounts) | An active account with no snapshot on or before the date counts as zero; the report names it. | The read route omits it. |
| 5 | REQ-MC-3.11 (new money buys the target mix) | New brokerage money buys a holding per asset class. | New money needed a holding to land in. |
| 6 | REQ-MC-3.19 (future SS earnings) | The configured earnings record ends the year before the as-of year. | Later entries would be silently overridden. |
| 7 | REQ-MC-3.19 | The configured level is the wage base, or a today's-dollar amount indexed by wages and capped at the base. | The level had no stated form. |
| 8 | REQ-MC-3.22 (configuration items) | Fat-tail degrees of freedom must exceed 2. | The variance scaling is defined only above 2. |
| 9 | REQ-MC-6.5 (age in a month) | Age in a month is age on its first day, unless the rules data says otherwise. | Age-dependent rules needed one age per month. |
| 10 | REQ-MC-7.10 (taxable wages) | As-of-year wages before the as-of date taken at configured salary and bonus. | Those months are not simulated. Also flag 5. |
| 11 | REQ-MC-9.2 (annual plan) | The plan's projection never makes a Life bankrupt; an unfundable outflow is left unfunded. | Bankruptcy is defined on real months. |
| 12 | REQ-MC-9.2 | In a year with both age bands, the planned withdrawal is the larger of the 59½–65 need and the bracket fill, within the ACA room. | The turning-65 year was undefined. |
| 13 | REQ-MC-9.2 | The iteration starts from no withdrawal, no tax, no credit. | Near the cliff, the start decides the fixed point. |
| 14 | REQ-MC-9.8 (order when exhausted) | Exhausted order: the band's sources with caps lifted, then other tax-deferred accounts, then Roth. | 9.8 named sources, not their order. |
| 15 | REQ-MC-9.9 (RMDs) | RMDs begin at the Retirement Date. | A spouse could reach RMD age during working life, which is not modelled. |
| 16 | REQ-MC-11.1 (Life records) | The results database keeps each Life's record where the report uses it, aggregates elsewhere. | Every record would be terabytes. |
| 17 | REQ-MC-12.4 (the Requirement) | When the Projected Split is zero, the Total Requirement's pairs are wholly available. | The proportion is undefined at 0/0. |
| 18 | REQ-MC-12.7 (historical replays) | The window is the configured minimum from the candidate, cut at the Horizon; pass or fail on it. | Ruled from the text (AR-3); stricter reading. |
| 19 | REQ-MC-12.12 (sensitivities) | The alternate-rules sensitivity has its own Projection Lives and Projected Split. | Reuse would mix rules. |
| 20 | REQ-MC-7.2 (Social Security benefit) | A dually entitled Person gets the smaller of the rules data's larger-of rule and law's own-plus-reduced-excess. | The two differ both ways; least favourable (E-4, flag 2). Changes a benefit treatment. |
| 21 | REQ-MC-9.11 (Roth access) | Roth earnings are never qualified: ordinary income, plus additional tax before 59½. | No first-contribution year is configured (E-3, flag 1). Fixes a tax treatment. |
| 22 | Rules data §10.2 | From 2028 the MFJ top IRMAA threshold is projected from its own 750,000 by CPI, not 2 × single. | Open; least favourable (flags table). |
| 23 | Rules data §8.4 | COLA months before the as-of date grow at the configured as-of inflation. | REQ-MC-4.3's stand-in did not plainly reach the COLA. |
| 24 | Rules data Conventions | Rounding where none is stated: cents, Medicare premiums to $0.10, half steps round up. | Several rows stated none; Part D was inconsistent. |
| S3-1 | REQ-MC-2.8 (each account's kind) | An account owned by neither Person is left out of the Portfolio and named in the report. | A child's custodial account was folded in. Least favourable. |
| Slice 5 a | REQ-MC-8.2 (premium tax credit) | "At or below" the lower limit, no credit; expansion status from the rules data. | 138% is Medicaid-eligible. Least favourable at exactly the limit. |
| Slice 5 b | REQ-MC-8.2, 8.4 (Medicare) | Medicare from the month a Person attains 65 (day before the birthday); marketplace ends then. | It began a month late. |
| S4-1 | REQ-MC-7.7 (federal tax) | NIIT on net investment income "as law defines it". | An allowed capital loss reduces NII. |
| S4-2 | REQ-MC-7.7 | (Same words) | An allowed rental loss nets into NII. |
| S4-3 | REQ-MC-7.7 | (None) | Carryforward used only by the lesser of the deduction and taxable income (26 USC 1212(b)(2)). |
| S6-1 | REQ-MC-3.5 (salary) | Before its effective date, salary is the configured amount; no backward raise. | Open. |
| S6-2 | REQ-MC-3.6 (plan deferrals) | Roth deferrals, step match schedule, no match on bonus deferral, band edges, deferral order, prior-year wages for the Roth catch-up, no catch-up without a Roth account. | Each was open. |
| S6-3 | REQ-MC-3.7 (other contributions, the HSA's included) | Employer HSA amount in today's dollars, indexed once a year. | Equal monthly parts needed a fixed yearly amount. |
| S6-4 | REQ-MC-3.10 (bonus and vesting proceeds, net) | Allowance indexed to January 1; as-of-year proceeds before the as-of date count against it. | Open. |
| S6-5 | REQ-MC-6.1 (the Projection Life's monthly steps) | The recorded earnings record is every completed year plus the year so far; the as-of month is simulated whole. | Open. |
| S6-6 | REQ-MC-7.10 | Only the primary Person's own HSA contributions reduce their wages. | The spouse's HSA had been subtracted. |
| S11-1 | REQ-MC-12.7 | A replay start month qualifies per candidate, on the window as cut at the Horizon. | Otherwise cut windows gave no replay. Least favourable. |
| S11-2 | REQ-MC-12.6 (Lives and standard error) | "Two of its own standard errors" is the test share's own. | Which share was open. |
| S11-3 | REQ-MC-14.1 (report measures) | Median Years Short is "none", not zero, when no Life is bankrupt. | Median of nothing. |
| M6-1 | REQ-MC-3.6 | As-of-year deferrals before the as-of date count against the year's limit. | The limit is yearly; the Life starts mid-year. |
| S7-1 | REQ-MC-10.4 (outflows from cash, then bonds, then stocks) | The mirrored exchange covers cash as well as bonds. | Same principle. |
| S7-2 | REQ-MC-9.11 | Roth order: IRAs before employer plans, older owner first, larger balance first. | No order was given. |
| S8-1 | REQ-MC-9.10 (Roth conversions) | A conversion's taxable amount inside its clock before 59½ is judged to carry the additional tax, so 9.8 never takes it. | Least favourable. |
| S8-2 | REQ-MC-9.10 | "Five taxable years beginning with the conversion year". | Months or tax years was open. |
| S8-3 | REQ-MC-3.3, 7.5 | A price-indexed amount carries its own month's inflation. | One convention for every indexed amount. Least favourable. |
| S8-4 | REQ-MC-7.10 | Pre-as-of wages: base salary less modelled deferrals plus bonus; vesting not counted. | Refines edit 10. |
| S8-5 | REQ-MC-3.12 (spouse income) | The stream is in today's dollars, indexed from the as-of date. | Unstated. |
| S8-6 | REQ-MC-9.10 | The conversion parameter is a schedule by year. | One switch could not say "in a year when". |
| S8-7 | REQ-MC-9.9 | RMD age counted on the birthday; first-year balance from the Projection Life, rescaled. | Two defects fixed. |
| S9-1 | REQ-MC-9.2 | Between 59½ and 65, the unused planned part is reinvested in the brokerage, as from 65. | Silent before 65 (C-8). |
| S9-2 | Rules data §8.4 | **The enacted COLAs effective December 2000 to December 2024 added**, from SSA's Office of the Chief Actuary (ssa.gov/oact/cola/colaseries.html, read 2026-12-19). A Person eligible before the data's first year is refused at Run start. | The COLA row began in 2025, so anyone first eligible before 2025 failed at their first benefit (C-1). |
| CL-1 | REQ-MC-9.2 | Once the expected credit turns zero after positive, hold it at zero. | No fixed point across the cliff. Least favourable. |
| CL-2 | REQ-MC-9.2 (amends CL-1) | Hold only after the second positive-to-zero (a real flip-flop). | CL-1 caught transient passes. Least favourable. |
| S10-1 | REQ-MC-6.2 (rescaling) | The locked amount goes to the primary's employer plan if locked, else the first locked account. | With the rule of 55 the pair tested differed from the Life's. |
| S10-2 | §1 Funded Ratio | Social Security is the payable benefit, scheduled in the scheduled-benefits sensitivity. | The definition named payable only. |
| CV-1 | REQ-MC-9.2 | A plan not settled in 100 passes takes the least favourable of its last 20 passes and is counted; it no longer fails the Run. | Runs could not complete otherwise. Least favourable. |
| CV-1 note | REQ-MC-9.2 (no text) | 7 plans of ~748,000 now settle within $1 of, but not bit-equal to, their old result. | Accepted deviation (CR-7). |

Proposed but not applied: design I-16's first window wording (replaced by edit 18); I-21's healthcare clause (dropped
per AR-7; flag 4); I-25, the bucket algorithm in the spec (only an offer; REQ-MC-10.2, 10.3, 2.9 and 9.13 already fix
each choice).

---

## 6. Everything flagged under the least-favourable reading

From `flags.md`. Each is a question for Dan. Changing any of them changes what a Life does, so it raises the model
version's major number.

### 6.1 The six class (c) flags (named in every report)

| # | Reading | Why less favourable | What would settle it |
|---|---|---|---|
| 1 | Roth earnings are never qualified (REQ-MC-9.11: Roth access). | A known five-year start could only make some withdrawals tax-free. | Each first Roth contribution year in the configuration. |
| 2 | The spousal benefit pays the smaller of the rules data's larger-of rule and law's own-plus-reduced-excess (REQ-MC-7.2). | The smaller of two is never more than either. | Dan or Hobson naming the rule. |
| 3 | Social Security earnings in the Retirement Date's year exclude pre-tax deferrals, as REQ-MC-3.19 says. | FICA wages include them; the benefit can only be lower. | Add the deferrals back for the earnings record. |
| 4 | The Funded Ratio's healthcare is the month's cost grown for life, with no age curve and no switch to Medicare (§1). | A marketplace premium for life costs far more than Medicare. | Dan choosing the literal or the age-curve-and-Medicare path. |
| 5 | As-of-year wages before the as-of date taken at configured salary and bonus (REQ-MC-7.10). | Counts a full year's wages; more tax, possible loss of credit, higher surcharge. | A configured year-to-date wages figure. |
| 6 | The capital loss carryforward is wholly long-term (REQ-MC-3.21: carried figures). | It offsets lower-taxed gains first, saving the least tax. | A short/long split in the configuration. |

### 6.2 Computability choices that also fall on the less favourable side

| Source | Choice | Why less favourable |
|---|---|---|
| I-9 | The plan's iteration starts from no withdrawal, tax or credit. | Reaches the smaller-credit fixed point first. |
| I-11 | Marketplace age rating re-rated monthly on the age on the month's first day. | Charges the higher rate sooner. |
| I-16 (AR-3) | Replay judged on the configured minimum window. | Keeps the Funded Ratio leg real. |
| I-27 | An account with no snapshot counts as zero. | Unseen money is not counted. |
| Slice 1 R1 | MFJ top IRMAA threshold projected from its own 750,000. | The married household reaches the top surcharge sooner. |
| Slice 3 AR-5 | Accounts owned by neither Person are left out. | Less Portfolio. |
| Slice 5 a | No credit at exactly the lower limit. | Full premium at the line. |
| Slice 6 ruling 2 | Match schedule as steps, no interpolation. | Never more match. |
| Slice 6 CR-8b | No catch-up when it must be Roth and there is no Roth account. | Lost deferral. |
| Slice 11 S11-1 | Replay start months qualify on the cut window. | More replays, more ways to fail. |
| Slice 7 ruling 2 | The rule of 55 never reaches the Roth employer plan; without the rollover, that plan is not drawn before 59½ unless basis covers it. | Money stays locked; a Life may go bankrupt with it unspent. The spec should drop the branch or say which plan. |
| Slice 8 ruling 1 | A conversion inside its five years before 59½ is never taken by the order. | Converted money locked. |
| Slice 8 ruling 3 | Each indexed charge carries its own month's inflation. | Each month's costs one month's inflation more. |
| CL-1 | Credit held at zero once it falls from positive. | Forgoes a credit; only December's settlement gives any back. |
| CL-2 | Hold only on a real flip-flop. | A plan crossing the limit twice still forgoes it. |
| CV-1 | An unsettled plan takes the least credit, most tax, most withdrawal of its last 20 passes. | The unsettled year is planned on the worst of its swings. |

---

## 7. Open escalations: questions for Dan

1. **Run time (brief's stop condition 3).** A full Run at the assumed configuration takes about 100–330 h on the
   desktop (≈ 219 h at design §12.4's reasonable configuration). Which do you want: a coarser grid and fewer
   candidate dates (e.g. a $100k step and 14 candidates fits a night), a Run spread over several nights, or a spec
   change to the plan solver (e.g. starting each plan from last year's answer, which REQ-MC-9.2 now forbids)?
2. **Unsettled plans (CV-1).** REQ-MC-9.2 (the annual plan) changed from "a plan that does not settle in 100
   iterations fails the Run" to "take the least favourable of its last 20 iterations and count it". Without it no Run
   completes; it happens to about 1 plan in a million. Do you confirm?
3. **The credit flip-flop hold (CL-2).** When the expected premium tax credit flips on and off across the Medicaid or
   ACA limit, the plan assumes no credit for that year (December's settlement still pays any real credit). Do you
   confirm?
4. **The turning-65 year (slice 9 concern C-6).** The spec spreads the 59½–65 need over every month that draws
   tax-deferred money first, including the months after 65; the extra is reinvested, and in a marketplace year it
   uses ACA room. Is that what you meant, or should the 59½–65 need be paid only in the months before 65?
5. **Roth five-year clock (flag 1).** Will you add each first Roth contribution year to the configuration, or keep
   "Roth earnings never qualified"?
6. **Spousal benefit (flag 2).** Should REQ-MC-7.2 pay the larger of own and spousal, law's own-plus-reduced-excess,
   or (as now) the smaller of the two?
7. **Social Security earnings (flag 3).** Should the Retirement Date year's earnings add back pre-tax plan deferrals,
   as FICA does?
8. **Funded Ratio healthcare (flag 4).** Keep the literal "this month's healthcare, grown for life", or switch to
   the marketplace age curve and Medicare from 65?
9. **As-of-year wages (flag 5).** Will you supply year-to-date wages as of the as-of date, or keep "configured salary
   and bonus from January"?
10. **Carryforward character (flag 6).** Will you split the capital loss carryforward into short- and long-term, or
    keep "all long-term"?
11. **Rule of 55 and the Roth employer plan (slice 7 ruling 2).** REQ-MC-9.11 says "unless the rule of 55 applies"
    for the Roth employer plan, but the Available-funds definition never lets it apply. Drop the branch, or say
    which Roth plan it reaches?
12. **Re-run and code version.** `rerun` refuses a Run stored under another code version (commit), though
    REQ-MC-13.4 (a re-run reproduces a Run under the same model version) speaks only of the model version. Keep the
    stricter refusal, or allow a later commit with the same model version?
Settled, so not asked: slice 9 C-8 (the middle band's unused plan is reinvested; edit S9-1); the COLA history
(edit S9-2).

---

## 8. Known gaps and risks

- **Run time** (§3, Q1). No full Run is possible overnight at the spec's intended grid.
- **The year-by-year chart was not exercised end to end.** On the exemplar the deciding set's Total Requirement is
  unreachable at an $8 M ceiling, so the report says "no retirement to chart". The chart is tested on invented stored
  Runs (slice 13), not through a real Run.
- **7 plans converge to slightly different bits** after the round-3 relaxation (within $1 of the old result). Every
  benchmark Life is unchanged. Accepted (CR-7).
- **Unsettled plans** remain at about 1 in a million. They are counted, stored and shown in the report.
- **Runs left in the results test database** (`sonofleo_montecarlo_test`): the five end-to-end Runs (`5dc66c48`,
  `8a8d074e`, `5b4f7c1a` and its re-runs `5c206220`, `1952c41f`) and one older Run, `530d1ff6`, stored at
  09:22 on 2026-12-19 under code `ca5b713-dirty` (the round-3 sample Run in `speed-pass.md` §8, before the
  `unsettled_plans` table existed). No test depends on them. Separately, slice 14's integrated tests can leak one Run
  if the CLI fails after the header; accepted.
- **Not yet measured:** 8-core scaling, and a full Run's memory (inferred to fit in 23 GB).
- **Hobson items** (the build did not edit these):
  - the ArchiMate model: add "retirement simulation" to "Domains Build Upward", and the simulator as a third side
    in "UI Layers Build Upward";
  - `Skills/SonOfLeoSrcDeveloper/SKILL.md`'s table-alias list lacks the results tables' aliases (`mcr`, `mcs`,
    `mcpl`, `mcps`, `mcgp`, `mcrq`, `mcrm`, `mcrr`, `mcrl`, `mcpp`, `mcpc`, `mchp`, `mcup`);
  - its naming canon lacks `persistBatch` (bulk insert beside `persist`); `Src/README.md` mentions it, the skill
    does not.
- **Review notes left as notes:** s14 CR-14 (the report-directory check refuses any directory under any `.git`
  ancestor, e.g. a dotfiles-managed home); s14 AR-5 (generator checks could move from the bridge into the core); s4
  AR-3 (hoist `allOk` on second use); `check-apperror-coverage` reports 153 error cases not referenced by any test
  (report-only).
- **Remote slice branches for Dan to delete.** The proxy refused to delete them. `git branch -r | grep
  montecarlo-build-`:
  `montecarlo-build-cliff`, `-converge`, `-s1`, `-s1-final`, `-s1-names`, `-s2`, `-s2-names`, `-s3`, `-s3-names`,
  `-s4`, `-s4-names`, `-s5`, `-s5-names`, `-s6`, `-s6-names`, `-s7`, `-s7-names`, `-s8`, `-s8-names`, `-s9`,
  `-s9-names`, `-s10`, `-s10-names`, `-s11`, `-s11-names`, `-s12`, `-s12-names`, `-s13`, `-s13-names`, `-s14`,
  `-s14-names`, `-speed` (32 branches, each `origin/montecarlo-build-…`).
- **Merging.** Merge to `main` is Dan's. After it, run the results migration as the MonteCarloScripts README says,
  and `check-traceability` will be enforced.

---

## Summary

The retirement simulator's version 1 is built on `montecarlo-build`: a pure core, a separate results store and
database, a command line, and an HTML report. It reads SonOfLeo only through six existing read routes and changes no
existing behaviour. The build has 0 warnings; 1,720 isolated and 1,906 integrated tests pass, none skipped; the checks pass (15 passed, 1 skipped off `main`); every active requirement is cited by a test.
A reduced Run completed end to end, gave the same results on 1, 2 and 4 threads, and showed a real Life costs about
23 ms per 40 years. At that cost a full Run at the spec's intended grid takes roughly 100–330 hours on the desktop.
That is the main question for Dan, with eleven smaller ones above.

---

## 9. Follow-up build: plan method, save as you go, candidate months (branch `montecarlo-build-2`)

Built on 2026-12-19 on `montecarlo-build-2`, made from `montecarlo-build` at `a4c67d5`, at ``90e35e6`` when this section
was written. Nothing here has been merged to `main`. It answers Dan's reply to §7 question 1 with three changes. §7's
other questions are not repeated; questions 2 (unsettled plans) and 3 (the credit flip-flop hold) apply under both
plan methods.

### 9.1 What changed

**Change 1: the annual plan's method (REQ-MC-9.2, 3.22).** The plan is figured by one of two methods, set in the
configuration's policy as `annualPlanMethod`:

- `estimate`, the default. The year's outflows, income, brokerage sales and the two age bands' draws are figured
  from the expected path in one pass, with no projected Life. The tax estimate is then iterated as before.
- `projection`: the old method, word for word in the spec, kept behind the setting.

Every plan test written before this change passes under `projection`, and LifeExactness's hash is unchanged there.
New tests cover `estimate`. The method is part of the stored policy (`annualPlanMethod.<method>` = 1) and so of the
Run's record and fingerprint. The model version is now 2.0 (REQ-MC-13.3), since the default changes what a Life does.

**Change 2: save as you go (REQ-MC-13.6–13.8, new).**

- A Run is split into units: each set's candidate month under one correlation value, the measurement at a
  Requirement, the present-position test under one correlation value, and a final unit for the results that span
  candidates. Each unit's rows, and a `montecarlo.run_unit` row, are stored in one transaction as it finishes.
- `resume <run-id> --report-dir <dir> [--threads n]` carries on a Run that stopped. It keeps the id, reads its inputs
  from the stored Run, and refuses when the inputs no longer match the header's SHA-256 fingerprint, when the code
  version differs, or when the Run is not Running. Projection Lives are generated again on resume, never stored for it.
- `progress <run-id> [--json]` gives provisional figures as the Run goes: each candidate's shares, the provisional
  Requirement at each finished candidate, each set's Projected Split at every candidate, and the hours left. Every
  figure is marked provisional.
- Units run coarse to fine: every 12th configured candidate from the first, then every 6th, every 3rd, then the rest.
  The deciding Baseline set runs first, so the shape of the curve shows within the first part of the Run.
- Tested by stopping a Run after k units through a test seam (k = 0, 1, several, the last), resuming, and comparing
  every stored row and the report, with ids and times masked, to an uninterrupted Run's.
- New migration `DbMigration/MonteCarloScripts/202612191300-RunUnitsAndInputsFingerprint.sql` (`run.inputs_sha256`,
  table `montecarlo.run_unit`). Apply it to the results database with the Migrator `--target results`, as before.

**Change 3: candidate months (REQ-MC-12.1, 3.22).** Only the configured months of the year are candidates; the
default is all twelve. A configuration naming no month, month 13 or a month twice fails the Run, as does a search
range containing no configured month. Coarse-to-fine order counts the configured candidates.

### 9.2 Test results

At ``90e35e6``, with both test connection strings set:

| Run | Result |
|---|---|
| `dotnet build SonOfLeo.slnx` | **0 warnings, 0 errors.** |
| `Tests.Isolated` | **1,793 passed** of 1,793, none skipped (was 1,720). |
| `Tests.Integrated` | **1,936 passed** of 1,936, none skipped (was 1,906). |
| `bash Checks/run-all.sh` | **15 passed, 0 failed, 1 skipped** (traceability, off `main`). |

Test names were drafted from the spec before Src and committed as a contract (`Tests/Tests.Isolated/MonteCarlo/names/f2-names.md`).
Every assertion was seen to fail (`names/f2-seen-to-fail.md`, 209 perturbations). Three committed tests were
renegotiated after rulings (F2-S11-1, F2-S11-3, F2-S11-4 in `spec-edits.md`).

### 9.3 Every spec edit

All are logged with their reasons in `spec-edits.md`, section "Follow-up build". In short:

- **Dan's rulings, from the brief:** F-1 to F-3 (the method and its configuration), F-8 (candidate months), F-9, F-11,
  F-13 (REQ-MC-13.6, 13.7, 13.8).
- **The build's readings, least favourable where open:** F-4 (the estimate's outflows include the tax instalments
  and take no credit or HSA payment off), F-5 (which income is the year's income), F-6 (what the brokerage cannot
  meet is an ordinary-income draw; the refill and RMD rules), F-7 (planned income month by month), F-10 (what a
  unit is; resume reads the stored inputs and checks a fingerprint), F-12 (the one-correlation provisional
  Requirement), F-14 (where coarse to fine starts, and the units' order).
- **Rulings on the test agent's findings:** F2-1 (the refill's gains are income of the year), F2-2 (bands share the
  need by months), F2-3 (the final unit marks the Run complete), F2-4 (coarse to fine everywhere), F2-5 (a range with
  no configured month fails the Run), F2-6 (resume refuses unknown, complete and failed Runs).
- **Rulings at steps 9 and 11:** F2-S11-1 (the Projection Life record test renegotiated), F2-C2 and C3 (early draws
  carry no additional tax; the RMD top-up counts every tax-deferred draw), F2-S11-2 (a Src defect in counting
  Projection Lives, fixed), F2-S11-3 (REQ-MC-13.7 now says how hours left are estimated), F2-S11-4 (Projected Splits
  in their own section).
- **Review:** CR2-1 (model version 2.0), CR2-3 and 4 (two estimate defects, fixed), CR2-8 (the Requirement's replays
  run once, with the first correlation value's measurement; spec wording follows). The rest were code fixes or notes.

None changes what the test tells the household other than through Dan's own rulings, so none was escalated.

### 9.4 The two methods compared

On the invented exemplar: one candidate (2033-01), all four Assumption Sets, both correlation values, N = 1,000, a
grid from $0 to $8 M in $1 M steps. Outputs in the bench logs, not the repo.

**Requirements.** Every Requirement, Available and Total, is unreachable under both methods, for every set and both
correlation values. So no Requirement moves between methods, and there is nothing to escalate under that rule. The
reason it is unreachable is §9.6's question, and it holds under both methods.

**Unsettled plans:** 0 under both methods (Vanguard 1.25 M plans, J.P. Morgan 0.29 M, BlackRock 0.29 M, Historical
0.38 M under the estimate).

**Shares** (bankruptcy, then Stress-free; each as c = −0.3 / c = +0.3):

| Set | Method | $1 M bankrupt | $2 M bankrupt | $2 M Stress-free | $4 M Stress-free | $8 M Stress-free |
|---|---|---|---|---|---|---|
| Vanguard | estimate | .231 / .266 | .003 / .007 | .035 / .038 | .126 / .122 | .033 / .033 |
| Vanguard | projection | .386 / .407 | .008 / .010 | .028 / .029 | .117 / .117 | .030 / .027 |
| J.P. Morgan | estimate | .208 / .230 | .005 / .007 | .008 / .010 | .038 / .038 | .005 / .006 |
| J.P. Morgan | projection | .334 / .354 | .010 / .011 | .009 / .009 | .040 / .038 | .005 / .005 |
| BlackRock | estimate | .194 / .225 | .009 / .010 | .001 / .001 | .008 / .008 | .000 / .001 |
| BlackRock | projection | .297 / .325 | .013 / .014 | .002 / .002 | .007 / .007 | .000 / .001 |
| Historical | estimate | .124 / .168 | .002 / .002 | .014 / .014 | .272 / .274 | .195 / .192 |
| Historical | projection | .250 / .288 | .002 / .002 | .013 / .013 | .262 / .267 | .174 / .172 |

What differs: at $1 M the estimate goes bankrupt about 40% less often (for example Vanguard .231 against .386).
Which of the estimate's rules drives that was not traced, because it moves no Requirement; it is the thin end of the
grid, far below any amount the household would retire on. From $2 M up, where bankruptcy is rare, the two agree to within about 1–2 points
of Stress-free share. Under the estimate the Stress-free shares are slightly higher at $4 M and $8 M.

**Speed** (one thread, 150 Lives from 2033-01, the same Lives under each method):

| Set | projection, ms per Life | estimate, ms per Life |
|---|---|---|
| Vanguard | 28.3 | 17.1 |
| Historical | 27.8 | 17.8 |
| Per 40-year Life (× 40/38) | **≈ 29.6** | **≈ 18.3** |

The estimate is about **1.6× faster**, not the 5× the brief hoped for. The brief's premise was that about 85% of a
Life's time is in the plan; about 67% was measured here, and the estimate still iterates the tax estimate and figures
the credit, so its plan is not free. (The 4-thread comparison Run took 344 s under the estimate and 530 s under the
projection: 17.6 and 28.2 core-ms per Life on a shared machine.)

### 9.5 Full-Run hours under the estimate (8 cores)

From `estimate` (REQ-MC-13.2's sample, on this container) with the estimate method, 84 candidates (2027-01 to
2033-12, all twelve months), a $25k step, N = 1,000, four sets, two correlation values, four sensitivities. The
sample candidate was 2030-07; it measured about 13.8 ms per Life on one core. `estimate` assumes perfect scaling;
the central figure applies §3.2's 0.82 efficiency on 8 cores. Both include one alternate rules set (× 8/7), which the
sample does not run.

| Configuration | Lives | Hours, perfect scaling | Hours, central (0.82) | Before (§3.3, projection) |
|---|---|---|---|---|
| Design §12.2, $5 M ceiling | 100.8 M (115 M with alternate rules) | 55 h | **≈ 67 h** | ≈ 107 h |
| Design §12.4's reasonable configuration, $3.75 M ceiling | 67.0 M (77 M) | 37 h | **≈ 45 h** | ≈ 219 h |
| Design §12.2 at the design's Life count (334 M) | 334 M | 160 h | ≈ 196 h | ≈ 330 h |

Notes:

- The §12.4 row fell much further than the method alone explains (219 h to 45 h). §3.3's 219 h scaled the design's
  Life count; this one is `estimate`'s own Life count on the exemplar at that ceiling. Because no Requirement is
  reachable on the exemplar (§9.6, Q13), every search runs its grid to the ceiling, so these counts are close to the
  most a Run at these settings can need.
- **Still over a night**, so this stays §7 Q1's escalation. But Change 3 now gives a lever Dan already named:
  candidates in February, May and August only (21 of 84) scales the reasonable configuration to about **11 h**
  central (9 h at perfect scaling), and save as you go lets that run over two evenings with no loss.
- 8-core scaling is still not measured (no 8-core machine here).

### 9.6 New questions for Dan

13. **On the exemplar, more money makes the household less Stress-free above about $4 M** (both methods). At
    2033-01, under the estimate, Vanguard: Forced Equity Sales in 82% of Lives at $2 M, 88% at $4 M, 98% at $8 M; the
    Funded Ratio falls below K in 85%, 4% and 0%. So at $8 M nearly every Life fails Stress-free through Forced
    Equity Sales alone, and no Requirement is reachable at any ceiling. The sales are small and monthly (about $650 to
    $3,900 a month in the sampled Lives), and look like tax-deferred withdrawals that sell equity during drawdowns.
    It predates this follow-up: the base commit `a4c67d5` gives Stress-free .11 at $4 M and .049 at $6 M at 2027-01.
    (An earlier end-to-end Run in 2026-10 found 75% Stress-free at $5–6 M; the difference was not traced.) The spec's
    §1 definition counts any month in a deep Drawdown in which the household's equity falls, net of equity bought,
    to fund outflows. Read literally, a larger portfolio holds more equity and draws from it in every drawdown, so
    the richer the household the surer a Forced Equity Sale. Is a small planned withdrawal that sells equity in a
    drawdown meant to count? If not, the definition needs a threshold or an exception, and that is a spec change for
    you to make (it changes what the test tells the household); the build did not change it. Until it is settled,
    no Run on the exemplar finds a Requirement, and the year-by-year chart (§8) still cannot be exercised end to end.
14. **Resuming a Run that is still running.** Nothing stops a second process from resuming a Run another process is
    still running; the two would collide and the Run would be marked Failed. A lock held for a Run's whole life needs
    a connection the data access layer does not offer. For now `Src/README.md` says not to do it. Is that enough, or
    do you want a lock (a data access change, so your call)?
15. **Model version 2.0 and the method's name in the policy.** Making the estimate the default changes what a Life
    does, so the model version went to 2.0 (REQ-MC-13.3); a Run stored at 1.0 is re-run only under 1.0 code. The
    method is stored as a policy parameter named `annualPlanMethod.estimate` (or `.projection`) with the value 1,
    since a stored policy is a list of named numbers. Are both all right?

### 9.7 Housekeeping

- Apply migration `202612191300` to the results database after merging, with the Migrator `--target results`.

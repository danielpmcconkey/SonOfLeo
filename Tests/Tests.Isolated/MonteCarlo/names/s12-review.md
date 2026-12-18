# Slice 12 review (fresh reader): the results database

Diff: `git diff origin/montecarlo-build...montecarlo-build-s12-names` at 3366ff6. Gate 0: Checks 14 pass,
1 skip (traceability, off main). `dotnet build SonOfLeo.slnx -m:2` is clean with no warnings. Isolated
tests: 947 pass. Integrated tests: 1,861 pass, 1 fails. The one failure is the REQ-MC-2.2 "explained after
SonOfLeo's data changed" placeholder, which has been moved to slice 14, so it is not reported again here.

Checked, and correct (not reported further):
- **AR-9.** `ResultsTransaction` is a private record built only by `createResultsTransaction` from the
  `SimulationResultsConnectionStringEnvVar` data source. `ResultsContext` wraps only a `ResultsTransaction`.
  Every results module calls only `executeResults*`. Nothing in `Src/Business.FinancialServices.MonteCarloResults`
  names `DbTransaction`, `executeReader`/`executeNonQuery`/`executeScalar`, `DbConnection` or Npgsql.
- **The DAL is additive.** The new module, the two new `DalError` cases and the lazy second data source are
  touched only when the results functions are called. Three `DbConnection` helpers changed from private to
  internal, and their bodies are unchanged. The full suites pass.
- **AR-23: the default invocation, run and compared.** I built the Migrator at `origin/montecarlo-build` and at
  this branch. I ran each on a pty with a scratch `sonofleo_migration` (schema `migration.dml` and
  `migration.history`, built to match the code) against the test environment: answers `2`, the password, then
  `N`. The default (no argument) output was byte-identical to base, 70 lines: the same registrations and the same
  pending list. `--target sonofleo` was also identical. `--target results` registered and listed only the three
  `MonteCarloScripts`. A bad argument prints the usage line and exits 1. The scratch DB was dropped afterwards.
- **The setup script.** The branch's `build_database` built `DbMigration/Scripts` into a scratch DB. The base
  loop built the same scripts into another. Their `pg_dump -s` (schema and grants) are identical, and both match
  the existing `sonofleo_test`. `MonteCarloScripts` built into a scratch DB matches `sonofleo_montecarlo_test`.
  Neither database has any test-only object. All scratch DBs were dropped.
- **SQL.** Every value is a parameter. The only strings concatenated into SQL are literal structural fragments,
  passed to `buildReadQuery`.
- **Numbers.** Doubles cross as shortest-round-trip JSON to `jsonb_to_recordset` and come back exactly.
  `Json.toJson` turns a NaN or infinity into an `Error`. The tests use non-dyadic values (61,007.33, 0.0957,
  6.4167), which reproduce exactly.
- **Data.** No household facts. The names, amounts and the exemplar are invented.
- **Expected values.** Every expected value is a literal in the test, or the test's own builder. None comes
  from the store.

## Findings

### CR-1 (should-fix): the build plan's own test list is not met
`Tests/Tests.Integrated/MonteCarlo/ResultsStore.fs`. The build plan (slice 12, "Testable alone through") names
"replay results" and "Lives (one fully funded)". No test persists a `ReplayResult`. No test writes a
`FullyFunded` Life: every Life uses `Ratio 0.8317`, so the `null` ratio ↔ `fully_funded = true` path in
`fundedRatioFromColumns`/`fundedRatioToColumn` and the CHECK constraint never run. The following are never
written and read back either: `Run.markCompleted` (Completed, Failed with its message, and the
`ResultsRunNotRunning` mapping by `whenNoRows`), a non-empty `alternateRules`, `rerunOf = Some`,
`PresentPosition`, `PositionCheck`, `HouseholdPath` and `ProjectedSplit`. Their INSERT SQL is unexercised until
slice 14's end-to-end run. Slice 13 reads an invented in-memory stored Run, so it will not exercise them either.
**Fix:** add form-3 round trips for at least the replay result, a fully funded Life and `markCompleted` (both
endings, and marking a Run that is not running). Cite REQ-MC-11.1 or 13.2 where honest. Otherwise the build
lead rules them over to slice 14 and records that.

### CR-2 (should-fix): `ResultsRowReader` re-implements `RowReader`
`Src/App.DataAccessLayer/SimulationResults.fs:78-112`. It duplicates `ExecuteReader.RowReader`'s getters
(`getInt`/`getString`/`getInstant`/`getDate`/`getUuid`/`getBool` and their options) and `readRawRows`. It adds
only doubles and arrays. That fails Pass 1 and the single-author test: `RowReader` is in the `Src/README.md`
inventory. Reaching AR-9 does not need a separate reader type, because the target is fixed by
`ResultsTransaction`, not by the reader. **Fix:** add `getDouble`, `getDoubleOption`, `getIntArray`,
`getDoubleArray` and `getDoubleOptionArray` to `RowReader` (an additive change), and have
`executeResultsReader` take `RowReader -> 'Tuple`. If the duplicate is kept, give the reason in a `(* *)`
comment.

### AR-1 (should-fix): an older Migrator now offers the results scripts to SonOfLeo's database
`DbMigration/Migrator/Program.fs:160-168`. `migration.dml` is shared by both families. The family filter exists
only in this branch's Migrator. I ran `--target results` (it registers the three `MonteCarloScripts`) and then
the *base* Migrator's default invocation. The base Migrator listed all three as pending for SonOfLeo's `test`
environment. Answering `y` would run `create database sonofleo_montecarlo_dev` and `create schema montecarlo` on
`sonofleo_{env}`. Until this Migrator is on every checkout Dan runs (including `main`), one `--target results`
run makes the old binary dangerous. **Fix:** record a deployment rule in the slice report and the build report:
do not run `--target results` against the real migration DB until this Migrator is merged to `main`. Optionally
also have the results family register its paths only after the default family's filter has shipped.

### AR-2 (note): manual steps for the results family are unstated
`DbMigration/MonteCarloScripts/202612181200-CreateDatabase.sql`. The results family's run will fail or
half-apply unless two things are true. First, `sonofleo_migrator` must have CREATE on each
`sonofleo_montecarlo_{env}`, which `create schema … authorization sonofleo_migrator` needs; HobsonsNotes
2026-08-26a records that grant for SonOfLeo's three databases. Second, the CreateDatabase row must be marked
applied by hand, as for SonOfLeo's own. If `migration.history.env_id` references an environment table with rows
1–3 only, the first results script would apply and then fail to record, leaving it applied but unrecorded.
`create schema` is not idempotent. **Fix:** add these steps (grant CREATE, mark CreateDatabase applied, and add
environment rows 4–6 if such a table exists) to the script's header comment and the slice report.

### AR-3 (note): the schema departs from design §9.2
`DbMigration/MonteCarloScripts/202612181220-CreateMonteCarloTables.sql`. `start_state`, `household_config`,
`rules_data`, `alternate_rules` and `assumption_sets` are `json`, not the design's `jsonb`. The script explains
why: json keeps the text exactly as read, and the REQ-MC-2.2 and 13.2 tests depend on that. The script also adds
`projection_life.first_candidate` and `retirement_life.year_end_year`, which the design does not list. All three
look right. **Fix:** update design §9.2 to match, so slice 13 and 14 agents read the real shape.

### AR-4 (note): naming inventory not updated
Design §9.3 (AR-18) says `persistBatch` is "added to the naming inventory beside `persist`". `Src/README.md`
has no `persistBatch`, and it does not list `SimulationResults`/`ResultsTransaction` beside `DbTransaction` in
its DAL row. The build plan's shared-files list for slice 12 does not name `Src/README.md`, so this is a
build-lead call. **Fix:** add both in a docs pass.

### AR-5 (note): AR-9 holds by convention for future code, not by compile
The project references all of `App.DataAccessLayer`, so a later function in
`Business.FinancialServices.MonteCarloResults` could still take a `DbTransaction` and call `executeReader`.
Today none does. **Fix (optional):** a `Checks/` grep that fails on `DbTransaction|executeReader|executeNonQuery|executeScalar`
under `Src/Business.FinancialServices.MonteCarloResults/`.

## Verdict
CONDITIONAL. No blocker. CR-1 and CR-2 can be fixed in a revision pass. AR-1 is a deployment rule to record,
not a code change.

## Disposition (fixer, 2026-12-18)

- **CR-1: fixed.** Eleven round trips added to `Tests/Tests.Integrated/MonteCarlo/ResultsStore.fs`: a fully
  funded Retirement Life (the `null` ratio and `fully_funded` path); replay results (bankrupt with a ratio, passing
  fully funded, and a second scope kind and search); `Run.markCompleted` Completed, Failed with its message, and
  marking a Run that is not running (already ended, and absent) refused with `ResultsRunNotRunning` while the
  first ending stays; non-empty `alternateRules`; `rerunOf = Some`; `PresentPosition`, `PositionCheck`,
  `HouseholdPath` and `ProjectedSplit`. Cited REQ-MC-11.1 (stored results) or 13.2 (the header). Each seen to
  fail (`s12-seen-to-fail.md`).
- **CR-2: fixed.** `getIntArray`, `getDouble`, `getDoubleOption`, `getDoubleArray` and `getDoubleOptionArray`
  added to `ExecuteReader.RowReader` (additive). `readRawRows` is now `internal` so `executeResultsReader`
  shares it. `ResultsRowReader` and its `readRawRows` copy deleted; `executeResultsReader` takes
  `RowReader -> 'Tuple`.
- **AR-1: fixed (recorded).** `DbMigration/MonteCarloScripts/README.md` states the rule: do not run
  `--target results` against the real migration database until this Migrator is on `main`.
- **AR-2: fixed (recorded).** The same README lists the manual steps: create the database, grant CREATE to
  `sonofleo_migrator`, add environment rows 4–6 if an environment table exists, register and mark
  CreateDatabase applied, then apply.
- **AR-3: fixed.** Design §9.2: the five stored inputs are `json`, with the reason; `projection_life.first_candidate`
  and `retirement_life.year_end_year` added.
- **AR-4: fixed.** `Src/README.md` inventory has an `App.DataAccessLayer.SimulationResults` row naming
  `ResultsTransaction`, the results execute functions, and `persist`/`persistBatch`.
- **AR-5: fixed.** `Checks/check-results-isolation.sh` fails on SonOfLeo's transaction type or execute functions
  under `Src/Business.FinancialServices.MonteCarloResults/`; `run-all.sh` runs every `check-*.sh`, so it is wired
  in. Seen to fail on a seeded line.
- **The REQ-MC-2.2 "explained after SonOfLeo's data changed" placeholder:** skipped as carried to slice 14
  (`s12-carried.md`).

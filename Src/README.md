# Src — what already exists

Read this before writing a helper. Most of what you are about to write is here already,
and reinventing any of it is a review rejection.

This file is an **inventory**, not a rule book. The code is the authority for how each
item behaves; this tells you the item exists and roughly what it is for.

## Projects

Three tiers, `App` ← `Business` ← `Ui`:

- `App.Utility`, `App.DataAccessLayer`, `App.Operation`, `App.Session`
- `Business.General` (Person, Cadence, ActivityPeriod), `Business.FinancialServices` (Money, Quantity, Price),
  `Business.FinancialServices.{Ledger,DataIngestion,CashFlow,Classification,Positions}`,
  `Business.CrossDomainOrchestration`; the retirement simulator's pure core
  `Business.FinancialServices.MonteCarlo` (references `App.Utility` only) and its results store
  `Business.FinancialServices.MonteCarloResults`
- `Ui.InterfaceBridge`, `Ui.OperatorCli`, `Ui.ReportCli`, `Ui.MonteCarloCli` (the simulator's command line: a thin
  dispatcher over `Ui.InterfaceBridge.Routes.MonteCarloRoutes`)

What may reference what, and the order of project references, `<Compile Include>` lists and
`open`s, is defined by "Dependencies Build From the Base Up" in
`Architecture/SonOfLeo.archimate`. `Checks/check-compile-order.sh` checks membership only —
every `.fs` on disk has a `<Compile Include>` entry and vice versa — not order. `dotnet build`
catches an order that breaks a reference; nothing mechanical catches an order that compiles but
breaks the archimate principle, so a new file goes at its correct position, never appended
blindly.

## Infrastructure inventory

| Module | Use it for | Never |
|---|---|---|
| `App.Utility.IAppError` | The error interface (`ToMessage`, `DomainName`, `CaseName`). Each container defines its own error DU implementing it (`UtilityError`, `DalError`, `LedgerError`, `DataIngestionError`, `CashFlowError`, `BridgeError`, …); its `ToMessage` is the only place that DU's strings live. | Building an error string anywhere else. Adding a wildcard arm to a `ToMessage`. Using `TestingError` in `Src/`. |
| `App.Utility.Result` | `result { }`, `convertListOfResultsToResultsList`, `convertOptionToDesiredTypeWithFallibleConverter` | Hand-rolling a fold or loop over `Result` values. Adding FsToolkit. |
| `App.Utility.FieldUpdate` | `NoChange \| SetTo`. Converters: `map`, `mapNoChangeToOptionWithConversion`, `convertFieldUpdateToNewTypeFallible`, `convertFieldUpdateOptionToNewTypeOption`, `convertFieldUpdateOptionToNewTypeOptionFallible` | Writing FieldUpdate plumbing by hand. Using an option/flag to mean "don't update this field". |
| `App.Utility.Clock` / `App.Utility.Calendar` | `Calendar.dateFromInstant` on the operation's initiation instant; `Clock.instantToString` for formatting | `DateTime.Now`, `DateTimeOffset.UtcNow`, `SystemClock`; a fresh `Clock.now()` / `Calendar.today()` anywhere in Src outside Clock, Calendar and AuditEnvelope (REQ-SYS-3.4). Enforced by `Checks/check-clock.sh`. |
| `App.DataAccessLayer` | `QueryParameterValue`, `AcceptableExpectedRows`, `buildReadQuery`, `RowReader`, the execute functions, `DbTransaction` | Touching Npgsql anywhere else. Enforced by `Checks/check-npgsql.sh`. Interpolating a value into SQL — structural fragments only. |
| `App.DataAccessLayer.SimulationResults` | The retirement simulator's results database only: `ResultsTransaction` (`createResultsTransaction`, `commit`, `rollback`, holding a connection to the results database and nothing else) and the results execute functions (`executeResultsNonQuery`, `executeResultsReader` with the shared `RowReader`, `executeResultsScalar`). Each results table module exposes `persist` for one row and `persistBatch` for many (rows sent in chunks as one `Jsonb` parameter and inserted with `jsonb_to_recordset`). | Calling `DbTransaction` or the SonOfLeo execute functions from `Business.FinancialServices.MonteCarloResults`, or a results execute function from anywhere that writes SonOfLeo's database. Enforced by `Checks/check-results-isolation.sh`. |
| `App.DataAccessLayer.LookupCache` | The generic route-lifetime column ↔ ID cache machinery (`stringToIdCache`, `idToStringCache`). Each entity module that needs a lookup binds a private cache to its own table and column and exposes typed accessors over it (`Account.idToCode : Context -> AccountId -> Result<AccountCode, IAppError>`, `Person.idToName`, …), so codes, names and IDs never leave the Business tier as bare primitives. A cache reads committed rows only: inside a route that wrote a name, take the name from the entity in hand. | Hand-writing a name-to-ID lookup query, or exposing a raw `Cache<string, Guid>`. Bind a private cache and add a typed accessor. |
| `Business.FinancialServices.Quantity` / `Price` | A Positions quantity or price: six decimal places, and the one sanctioned exact product, `Price.multiplyQuantity` (REQ-MON-2.1, REQ-POS-6.8) | Multiplying a quantity by a price as raw `decimal`s. |
| `Business.FinancialServices.Money` | All money arithmetic — `add`, `subtractVal1FromVal2`, `sumList`, `splitByN` | Arithmetic on raw `decimal` money values. |
| `App.Session.Context` / `App.Operation.AuditEnvelope` | One context per user action — its transaction and its single instant — created at the route handler (`Context.create`) and threaded down. `Ui.InterfaceBridge.CommandRoute.runCommandRouteAndAutoRollback` is the rolled-back bracket. | A fresh `Clock.now()` or `Calendar.today()` anywhere in an operation, read or write. |
| `App.Utility.Json` | `Json.fromJson<'T>` / `Json.toJson<'T>` | Constructing your own `JsonSerializerOptions`. |
| `Ui.InterfaceBridge.Routes.MonteCarloRoutes` | The retirement simulator's Run flow: `run`, `rerun`, `resume`, `progress`, `report`, `validate`, `estimate` (read → validate → simulate → persist → report). `prepare` / `prepareOn` check every input before any Life; `runPrepared` runs prepared inputs from the header on (`runPreparedWith` on a runner the caller makes; `runSources` prepares sources already read first); `codeVersion` is the stamped code version. A Run stores its units as they finish (`resume` continues an interrupted Run, `progress` reads one provisionally); each unit becomes results-store rows through `MonteCarloResultsConverters` (`` convert [UnitResult] to [RunRows] ``). | Putting Run flow in `Ui.MonteCarloCli`, or reading SonOfLeo in `rerun` or `report`: a Run is explained by the Start State it stored (REQ-MC-2.2). |

## Two conventions the code follows silently

The code obeys both of these everywhere, which means you cannot tell from reading it
whether they are deliberate. They are.

- **Parameter order: context first, subject last.** The context, then the subject — so the
  subject rides the pipeline: `accountId |> Account.fetchById context`. Functions operating on several subjects may
  group the subjects before the context arguments.
- **Private by default.** Obvious interface functions are public without argument. A
  function whose analogs in other domains are private must be private, unless it carries a
  documented, Dan-approved rationale at the definition site.

## Where the rest of the rules live

- Behavioral requirements: `Specs/Behavioral/`
- Terms with a SonOfLeo-specific meaning: `Specs/Definitions.md`
- Judgment — layering, validation location, naming, temporal and money handling:
  `CompoundedLearnings/` (start at its catalogs)
- Anything mechanically checkable: `Checks/` — a script, not a paragraph

## Running the retirement simulator

`Ui.MonteCarloCli` reads the Start State from SonOfLeo and writes its results to the `montecarlo` schema of the same
database. The two connections have their own environment variables, `ConnectionStringEnvVar` and
`SimulationResultsConnectionStringEnvVar` (Development: `SONOFLEO_DEV_CONNSTR` and `SONOFLEO_MONTECARLO_DEV_CONNSTR`),
which hold the same connection string: the results store reaches only `montecarlo.*` through `ResultsTransaction`
(`Checks/check-results-isolation.sh`), and a stored Run is explained with SonOfLeo's connection unreachable
(REQ-MC-2.2). Its tables are ordinary migrations in `DbMigration/Scripts/`. Build from a git
checkout: a Run refuses a code version without a commit, and a build with uncommitted changes is stamped `-dirty`.

```
dotnet run --project Src/Ui.MonteCarloCli -- run --household <file> --report-dir <directory> [--as-of <yyyy-mm-dd>] [--alternate-rules <file>]... [--threads <n>]
dotnet run --project Src/Ui.MonteCarloCli -- rerun <run id> --report-dir <directory> [--threads <n>]
dotnet run --project Src/Ui.MonteCarloCli -- resume <run id> --report-dir <directory> [--threads <n>]
dotnet run --project Src/Ui.MonteCarloCli -- progress <run id> [--json]
dotnet run --project Src/Ui.MonteCarloCli -- report <run id> --report-dir <directory>
dotnet run --project Src/Ui.MonteCarloCli -- validate --household <file> [--as-of <yyyy-mm-dd>] [--alternate-rules <file>]...
dotnet run --project Src/Ui.MonteCarloCli -- estimate --household <file> [--as-of <yyyy-mm-dd>] [--alternate-rules <file>]... [--threads <n>]
```

`--as-of` defaults to today; `--threads` to the processor count (results do not depend on it). The household
configuration lives outside the repository, and the report directory must too (the route refuses one inside a working
tree). `estimate` prints the projected duration and warns above ten hours; run it before an overnight Run. A Run stores its results as it goes, one unit at a time; an interrupted Run (power loss, a killed process) is continued by `resume <run id>`, which reads only the stored Run and runs only the units not stored. Do not resume a Run that is still running. `progress <run id>` prints, from what is stored, the units done and left, the hours left and each finished candidate's provisional Requirements; `--json` writes the same for a script. `run`
prints the Run's id, the report's path, the Lives simulated, the wall time and Lives a second, and for each Assumption
Set its count of unsettled plans (annual plans not converged within 100 iterations, REQ-MC-9.2), also written to the
log, stored with the Run and shown in the report's Run facts. The memory the runner keeps Projection Lives in is
bounded by `MonteCarloProjectionStoreBudgetBytes` in `appsettings.json` (8 GB when absent); past it, a Retirement Life
simulates its Projection Life again, with the same results. `rerun` re-simulates a stored Run's own inputs under the same
code version and stores a new Run that names it. Exit codes: 0 done, 1 the Run's error on stderr, 2 a command line it
cannot read (usage on stderr, nothing run). The format of the household configuration is documented by the invented
exemplar, `Tests/Tests.Helpers/MonteCarlo/household.exemplar.json`.

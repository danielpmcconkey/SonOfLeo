# MonteCarloScripts: the simulation results databases

These scripts build the retirement simulator's results databases (`sonofleo_montecarlo_dev`, `_test`,
`_prod`, schema `montecarlo`). They are a second family beside `DbMigration/Scripts`, applied with
`Migrator --target results`. The family shares SonOfLeo's migration database (`migration.dml` and
`migration.history`) and records its runs under environment ids 4 (dev), 5 (test) and 6 (prod).

## Rule: do not run `--target results` against the real migration database until this Migrator is on `main`

Only this branch's Migrator filters the registered scripts by family. An older Migrator (any checkout
of `main` before this one is merged) lists every row of `migration.dml` as pending for SonOfLeo's own
database. Once `--target results` has registered these three scripts, answering `y` in an older
Migrator would run `create database sonofleo_montecarlo_dev` and `create schema montecarlo` against
`sonofleo_{env}`. So `--target results` is run against the real migration database only after this
Migrator is merged to `main` and every checkout that runs the Migrator has it.

## Manual steps, once per environment, before the first `--target results` run

1. **Create the database by hand**, as for SonOfLeo's own: run `202612181200-CreateDatabase.sql` as
   `postgres`, changing the name for the environment. The Migrator cannot apply it, because it
   connects to the database the script creates.
2. **Grant the migrator CREATE on it**: `grant create on database sonofleo_montecarlo_{env} to
   sonofleo_migrator;` (the same grant SonOfLeo's three databases have). `create schema montecarlo
   authorization sonofleo_migrator` in the next script needs it.
3. **Add the environment rows, if the migration database has an environment table.** If
   `migration.history.env_id` references one, add ids 4, 5 and 6 (results dev, test, prod) first.
   Without them the first script would apply and then fail to record, leaving it applied but
   unrecorded; `create schema` is not idempotent, so the next run would fail on it.
4. **Register the scripts and mark CreateDatabase applied by hand.** Run `Migrator --target results`
   and answer `N` at the apply prompt: it registers the three scripts in `migration.dml`. Then insert
   the `migration.history` row for `202612181200-CreateDatabase.sql` under the environment's id
   (action type 1), as was done for SonOfLeo's own CreateDatabase.
5. **Run `Migrator --target results` again** and apply the schema and tables scripts.

The application role for the environment (`sonofleo_{env}`) is granted usage on the schema by
`202612181210-CreateSchemaMonteCarlo.sql`; the table grants are in `202612181220-CreateMonteCarloTables.sql`.

Scripts added after the first three (from `202612191200-UnsettledPlansAndNullableYearsShort.sql`, 2026-12-19) are
ordinary migrations: once an environment has the first three, `Migrator --target results` registers and applies them in
timestamp order. `Tests/Tests.Integrated/setup-throwaway-test-db.sh` applies every script of the family.

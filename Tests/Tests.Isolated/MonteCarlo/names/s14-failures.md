# Slice 14 — tests failing against the Src

| Test | Observed | Expected | Src or spec, and why |
|---|---|---|---|
| `REQ-MC-4.4 a rules file that states no version fails the Run before any Life is simulated, naming the file, and stores no Life` (MonteCarloCli.fs) | The current rules with no `version` item: `prepare` fails with `Failed to deserialize JSON string into type ...RulesDataInput. Missing field for record type ...RulesDataInput: version` (a JSON error, not `RulesDataVersionMissing`). No Run is stored. | `RulesDataVersionMissing`, naming the current rules. | **Src.** `RulesDataInput.version` is a required field of the boundary contract, so a file that states no version never reaches `versionOf` (MonteCarloRoutes.fs), which is the check REQ-MC-4.4 needs. Only a file stating `"version": null` reaches it. The contract's `version` should be optional (as the Src's own comment on `readRulesData` says: "Its version is None when the file has..."). |
| `REQ-MC-4.4 an alternate rules file that states no version fails the Run before any Life is simulated, naming that file` (MonteCarloCli.fs) | `run --alternate-rules <file with no version item>` exits 1 with the same deserialisation error and a .NET stack trace on stderr; the file's path appears nowhere. Nothing is stored. | Exit 1 with an error naming the file (`The rules data in <path> carries no version...`, which the Src prints for `"version": null`). | **Src**, the same cause. |

The known PlanDidNotConverge failure (/tmp/mc/converge-fix.md) did not occur in any Run these tests make: the fixture
household's Runs (one candidate, a short Horizon) converged in every Life, and no expectation depends on a plan's value.

**Fixed (2026-12-19, slice 14 fixer, ruling CR-2).** `readRulesData` reads a rules file with no `version` item as one
stating `"version": null` (the contract's version was already optional; the JSON reader refuses an absent record
field), so `versionOf` refuses it with `RulesDataVersionMissing` naming the source. Both tests pass, names unchanged;
the first now runs through `MonteCarloRoutes.runSources` so that its "stores no Life" can fail (ruling CR-9).

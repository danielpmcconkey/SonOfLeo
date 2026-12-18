# Architecture review — Monte Carlo design v1

**Reviewed:** `Architecture/MonteCarlo/design.md` (branch `montecarlo-build`, 2026-12-18) against
`Specs/Behavioral/MonteCarlo.md` (authority), `Specs/Data/MonteCarloRules.md`,
`MonteCarloAssumptionSets.md`, `MarketHistory.md`/`.csv`, `Skills/ArchReviewer/SKILL.md` and its
references, `Architecture/SonOfLeo.archimate` ("Dependencies Build From the Base Up" and its nested
principles), `Src/README.md`, `CompoundedLearnings/catalogs`, `Checks/`.

**Reviewer:** independent; had not seen the design work before.

**Gate 0:** not applicable. The design proposes no code, so the skill's checks were applied to the
proposed projects, references, types, tables and flows.

**Verdict (skill terms):** **CONDITIONAL** on structure. Domain ownership, tier placement and the
pure-core split are sound, and nothing needs rethinking. Four spec-fit or constraint findings are
**blockers** (AR-1 to AR-4). Each needs a decision or a correction before the build starts.

Severities: **blocker** (resolve before build), **should-fix** (fix in the design before or during
the build), **note** (record; the build can proceed).

---

## Blockers

**AR-1 — blocker — §12, §1.5 E-1.** The full Run does not meet the owner's ≤10 h constraint as
designed.
*Problem:* by the design's own arithmetic the assumed configuration takes about 11.5 h on 8 cores,
and the stated range is 7–23 h. The per-Life cost of 1.0 ms is extrapolated 3.7× from a prototype
that lacks most of the month rules. The arithmetic checks out (16 × 84 × 273 × 1,000 ≈ 367 M Lives;
× 0.91 × 1 ms ≈ 93 core-h ≈ 11.6 h on 8 cores). About 85% of the cost goes on confirming that grid
points above the Requirement pass, which is needed only to report "failing above passing". The
design hands this to Dan as E-1 but offers no design-side guarantee. The 15–25% SMT gain assumes 8
physical cores, which the constraint does not say.
*Fix:* treat E-1 as a gate, not an option list. Get Dan's decision on the configuration envelope:
the ceiling ÷ step ratio, the sensitivities per Run, and a per-search ceiling (which needs a spec
change). State the envelope as a formula in the design. Make `run` call `estimate` first and refuse
(or require `--accept-overrun`) when the projection exceeds 10 h. Re-measure the per-Life cost on the
first real `RetirementMonth.step` before committing to a configuration.

**AR-2 — blocker — §1.3 I-35 (E-4).** The spousal benefit rule contradicts the approved spec.
*Problem:* REQ-MC-7.2 says "the spousal benefit where larger", and rules data §8.5 says "the larger
of own and spousal". The design computes both its reading and the statutory one and pays the
**smaller**. That changes a benefit treatment against the authority's explicit text. The
"least favourable" class (c) is the design's own invention; the spec does not grant it.
*Fix:* implement REQ-MC-7.2 and rules data §8.5 as written. Keep E-4 as an escalation to Hobson and
Dan, with the statutory formula ready behind a model-major bump if they change the rules data.

**AR-3 — blocker — §1.3 I-16.** The replay-window reading quietly removes the Funded Ratio leg of
the replay test.
*Problem:* market history runs from 1934-02 to 2023-06, so a 1966-01 replay has about 57 years of
history. That outlasts every Retirement Life (Horizon 95, candidates 55–62). Under I-16 the window
ends at the Horizon, where the present value of remaining flows is zero or less. The Life is then
"fully funded" by definition, so "Funded Ratio at the window's end ≥ K" (REQ-MC-12.7) can never
fail. The other reading (window = the configured minimum, e.g. 30 years) makes the Funded Ratio a
real test. This changes what passes, and the note does not state this consequence.
*Fix:* reclassify I-16 as an ESCALATION and state the consequence. Do not build either reading as
settled until Dan rules. If he takes the lived-span reading, record that the replay's Funded Ratio
check is vacuous whenever history outlasts the Horizon.

**AR-4 — blocker — §6, §11.2 steps 2/7/12.** The order of work cannot produce the first
correlation's measurements, so the memory claim fails.
*Problem:* §6 runs "one Futures group at a time", correlation c₁'s group before c₂'s, and drops each
group's Futures and snapshots, keeping memory near 1–2 GB. But each Requirement is max(L^c₁, L^c₂)
(REQ-MC-12.4). It is known only after c₂'s scans, yet step 7 must then measure it in full under c₁ on
c₁'s validation and test Futures and Projection Lives. The REQ-MC-14.5 chart Lives (step 12, c₁,
test set) also depend on that Requirement and on the household path (step 8), which comes later.
c₁'s group has been discarded by then.
*Fix:* make the unit of residency (kind, Assumption Set) with both correlations. That is about
1.5–3 GB of snapshots, well inside 23 GB. Alternatively, keep c₁'s blocks until the measurements
finish. Re-sequence §11.2 to scan both → combine → measure both → household path → chart. Say
explicitly whether step 12 keeps every candidate's c₁ test-set year-end records (about 100 MB) or
re-simulates the chosen candidate.

## Should-fix

**AR-5 — should-fix — §1.3 I-17, §11.3, §11.4(4), §4.4 vs §6.** The replay result cache and lazily
built splices are shared mutable state written during simulation.
*Problem:* §6 says "no caches written during simulation", yet §11.3 reads "cached result for (kind,
A, candidate, search, g), else simulate", shared by tasks of both correlations that may run at the
same time. Splices (§4.4) are also built on demand. Purity makes a race give the same values, but
this is the very pattern REQ-MC-6.4's *Why* names. It also makes `decided_by` and the timing
depend on the schedule.
*Fix:* add an explicit replay phase. For each (kind, A, candidate, search), build every splice and
replay outcome for every grid point into a preallocated immutable table before any scan. Scans then
only read that table.

**AR-6 — should-fix — §3.4, §6.** Reusing `LifeState` across Lives risks one Life depending on
another.
*Problem:* one `LifeState` (and its scratch plan state) per task serves every Life in that task. A
snapshot restore covers only the I-6 fields. Tax-year accumulators, Medicare MAGI history, plan
fields, bucket targets, the lot ring beyond the snapshot, and outcome accumulators are not all said
to be reset. Any field left over from Life n−1 breaks REQ-MC-6.3 and 6.4, and nothing in §14 would
catch it.
*Fix:* define `LifeState.resetFrom snapshot` to overwrite **every** field, by building the snapshot
layout from the full state, not a subset. Add the order-independence seams in AR-14.

**AR-7 — should-fix — §1.4 I-21.** The Funded Ratio's healthcare path changes the stress
definition.
*Problem:* §1 of the spec says flows "start at their levels in the Life in that month … only their
growth from the month onward is deterministic: … healthcare grows at expected inflation plus the
medical trend". The design adds the age curve and the switch to Medicare. That raises the present
value and changes who is Stress-free. Classed (b) and decided, though it is a definitional change.
*Fix:* reclassify as an ESCALATION. Build the literal reading (level × deterministic growth) until
Dan rules, with the age-curve variant behind a model-major change.

**AR-8 — should-fix — §1.4 I-31 (also I-12).** Tax treatments are decided as computability
choices.
*Problem:* treating the capital loss carryforward as wholly long-term is a tax-treatment choice; it
is labelled (b) and not escalated. I-12 (pre-as-of wages at configured salary) likewise sets
tax/ACA income in an as-of-year retirement.
*Fix:* move I-31 to class (c) with an escalation, or add a short-term/long-term split to the
configuration (REQ-MC-3.21). List I-12 among the escalations.

**AR-9 — should-fix — §2.2(1), §9.1.** The results-database routing is by convention, so a slip
reads or writes SonOfLeo.
*Problem:* `createSimulationResultsDbTransaction` returns the same `DbTransaction` type, and a
`NoTransaction` or `NewTransaction` context always resolves SonOfLeo's data source
(`ExecuteNonQuery` uses `dataSource.Value` when no transaction is held). One results-store call made
in the house `readOnly` style (`Context.create NoTransaction FetchOnly`, as `report <runId>` would
naturally be written) goes to SonOfLeo's database. REQ-MC-13.1's waiver ("enforced by
configuration") does not cover a code path that ignores the configuration.
*Fix:* make the target part of the type. Options:
- a distinct `SimulationResultsTransaction` that the results store takes instead of `Context`; or
- a data-source tag inside `DbTransaction` that the execute functions honour, with
  `NoTransaction` reads also tagged.

Add an integrated test that a results-store call cannot reach SonOfLeo's connection.

**AR-10 — should-fix — §2.1, §2.2(3).** The CLI holds the Run orchestration and opens a third UI
side.
*Problem:* existing CLIs reference only `Ui.InterfaceBridge` and dispatch to routes. `Ui.MonteCarloCli`
references the core and results store directly and runs the read → validate → simulate → persist →
report flow in `Program.fs`, which is business flow in the interface layer (Check 2). A third side
using the operator routes is out of order under "UI Layers Build Upward". "Out-of-Order Is a Design
Smell" sends that to Dan, not to Hobson to "record".
*Fix:*
- Put the flow in `Routes/MonteCarloRoutes.fs` (`run`, `rerun`, `report`, `validate`, `estimate`),
  calling the core and results store.
- Keep the CLI a thin dispatcher like `Ui.OperatorCli`.
- Raise the third side, and "retirement simulation" in "Domains Build Upward", to Dan for approval.

**AR-11 — should-fix — §9.2.** Results keys cannot tell two alternate rules sets apart.
*Problem:* `--alternate-rules` can be repeated (§7.1), but `projected_split`, `requirement`,
`replay_result` and `present_position` are keyed by `kind`, not by scope or rules version. Two
`AlternateRules` sets would collide.
*Fix:* key these tables by `scope_id`, or add `rules_version` to the key.

**AR-12 — should-fix — §9.2, §9.4, §7.1.** `rerun` and `report` cannot reproduce an older Run
(REQ-MC-13.4, 14.7, 14.8).
*Problem:* the header stores only the rules data, alternate rules and market history **versions**.
`rerun` and `report` use the embedded current files. Alternate rules come from a path that may be
gone. A Run made under rules 2027.1 cannot be re-run or re-reported once the file moves to 2027.2,
and the "not checked" rows and filled values in 14.8 come from the current file, not the one the Run
used.
*Fix:* store the rules data JSON, each alternate rules JSON and the market-history hash in `run`
(jsonb or a content-addressed side table). `rerun` refuses when the stored content's hash differs
from what it would use. `report` reads the stored content.

**AR-13 — should-fix — §3.1, §5.2.** The numeric determinism rules exist only as prose.
*Problem:* REQ-MC-5.4 and 6.4 depend on no `Math.Exp/Log/Pow`, no F# `**`/`exp`/`log` on floats,
no `Math.FusedMultiplyAdd`, no `Vector<T>`/`TensorPrimitives` (whose width varies by CPU), and no
module-level `let mutable` in the core. `Src/README.md`: "Anything mechanically checkable:
`Checks/` — a script, not a paragraph."
*Fix:* add `Checks/check-montecarlo-determinism.sh` that greps the core for these, allowlisting
`DeterministicMath.fs`. Pin the fdlibm ports with golden values that are run on the build container
(x64) and, if one is available, on ARM64.

**AR-14 — should-fix — §14.** No test seams for REQ-MC-6.3, 6.4 or 13.4.
*Problem:* §14 has no seam that shows results are the same across thread counts and orders, or that
a reused `LifeState` gives the same result as a fresh one. `FiTest.run` takes no parallelism
argument. The rerun round trip is not listed.
*Fix:*
- Add a degree-of-parallelism and task-order parameter to `FiTest.run`, plus an isolated test that
  compares bit-for-bit across 1 thread, n threads and shuffled order with a real `lifeRunner` at
  small N.
- Add a test that runs Life n after Life m on one `LifeState` and checks it equals Life n alone.
- Add a form-5 test that runs a Run, then `rerun`, and checks the stored results are identical.

**AR-15 — should-fix — §1.2 I-9, §6.** Plan non-convergence and other in-loop failures: how the
error propagates and which Life it names are unspecified.
*Problem:* a plan that fails inside `Parallel.ForEach` "fails the Run naming the Life". Several Lives
may fail, and which one surfaces first depends on scheduling. The error message, and so the stored
`failure_message`, then breaks REQ-MC-6.4. The core project names no error DU as its container
foundation ("Foundations Are the Base of Their Container"; `IAppError`). Exceptions inside the
parallel loop would bypass the Result convention.
*Fix:*
- Name `MonteCarloError` (implementing `IAppError`, no wildcard `ToMessage`) as the core's
  foundation.
- Have tasks write `Result` into their slots and cancel cooperatively.
- Report the failure with the lowest (scope, set, n, candidate, amount) index, so the same input
  always names the same Life.

The claim that iteration from zero "cannot alternate" is asserted, not shown. Add a `AnnualPlan.make`
test at an ACA-cliff configuration.

## Notes

**AR-16 — note — §2.1 table (`Ui.InterfaceBridge` "References: unchanged").** The bridge needs new
project references.
*Problem:* `MonteCarloConverters` produces core types and the report writer reads the results-store
types. Today the bridge references only App projects and `Business.CrossDomainOrchestration`, which
does not reference the new projects.
*Fix:* list the direct `ProjectReference`s and their base-first order.

**AR-17 — note — §9.3.** Infinite Funded Ratios cannot be written as JSON.
*Problem:* when the present value is ≤ 0 the ratio is "fully funded" (effectively +∞). The bulk
write serialises rows with `App.Utility.Json`, and System.Text.Json rejects NaN and Infinity under
the shared options (which may not be changed).
*Fix:* store `lowest_funded_ratio` as null with a `fully_funded` flag, or cap it, and say which.

**AR-18 — note — §9.2, §9.3.** `completed_at` and the naming of bulk writes.
*Problem:*
- A fresh clock read for `completed_at` would trip `check-clock.sh` (REQ-SYS-3.4).
- The bulk insert function is not named. `persist` means one row by convention.

*Fix:*
- Write the completion as a separate operation whose own context supplies the instant.
- Name the bulk function (for example `persistBatch`) and add it to the naming inventory.

**AR-19 — note — §11.2 step 4.** The grid may skip the ceiling.
*Problem:* gₖ = k × step for k ≤ ⌊ceiling/step⌋ leaves out the ceiling when it is not a multiple of
the step. REQ-MC-12.4 ("does not pass at the ceiling") assumes the ceiling is tested.
*Fix:* at validation, require the ceiling to be a multiple of the step, or always include it.

**AR-20 — note — §10.** PERCENTILE.INC reads past the array at p = 1.
*Problem:* at p = 1 the formula reads x_{N+1}.
*Fix:* return x_N when h = N − 1 exactly. Pin it with a test.

**AR-21 — note — §13.** The code version may be empty when the container has no `.git`.
*Problem:* `SourceRevisionId` needs git at build time. Builds inside the container
(`container-build-discipline`) may not have `.git`, which gives an empty SHA and a non-unique code
version.
*Fix:* fail the build, or refuse `run`, when the SHA is empty.

**AR-22 — note — §4.4, §7.3.** Replay income yields are hard-coded.
*Problem:* the replay's income yields (2.95% and 5.61%) are written into §4.4.
*Fix:* read them from the Historical Assumption Set in the data file, so a data change flows
through.

**AR-23 — note — §2.2(2).** The Migrator change must keep the existing invocation working.
*Problem:* the Migrator gains a target-family choice.
*Fix:* keep the current invocation defaulting to SonOfLeo with no new argument, and test that.

---

**Confirmed sound** (no finding):
- The pure core references `App.Utility` only, so it has no database access and no clock.
- The Start State is read through six existing read routes, and the route names and contract fields
  were checked against the source. Each uses `readOnly` / `NoTransaction` / `FetchOnly` and writes
  nothing.
- Npgsql stays inside `App.DataAccessLayer`.
- The as-of date comes from the initiation instant.
- Household facts stay out of the repository; only the exemplar is committed, as an embedded
  resource.
- The core computes in `float` with units of measure, with conversion at the boundary.
- The seed map is injective, so the three Future sets are disjoint.
- Separate streams per purpose give common random numbers.
- Reductions are single-threaded and in index order.
- Early decision depends on counts only.
- The I-5 count thresholds are equivalent to the share thresholds.
- The results tables cover REQ-MC-13.2 and REQ-MC-14.1 to 14.8, apart from AR-11 and AR-12.

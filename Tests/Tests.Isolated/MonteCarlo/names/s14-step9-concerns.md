# Slice 14 — step 9 concerns

No committed name was found aimed wrong after reading the Src; every placeholder is written. Notes on how some are
reached, and two places where the Src goes beyond the build lead's rulings:

1. **The current rules file and the market history file are built into the simulator** (embedded resources of
   Business.FinancialServices.MonteCarlo), so a test cannot change them "on disk" under a CLI process.
   - `REQ-MC-4.4 a Run records the version its rules file states, and a rules file stating another version...`: the
     other version is reached by Run D, made in process through `MonteCarloRoutes.runPrepared` from Run A's recorded
     inputs with the current rules stating another version.
   - `REQ-MC-4.4 a rules file that states no version fails the Run...`: reached in process through
     `MonteCarloRoutes.prepare`. "Naming the file": the current rules file has no path the operator gives; the test
     takes an error that names it as the current rules (`RulesDataVersionMissing "of the current rules"`).
   - `REQ-MC-13.4 re-running a recorded Run after its rules file has changed on disk...`: the rules file on disk is
     Run A's alternate rules file, changed after the Run.
   - `REQ-MC-5.9 REQ-MC-13.4 re-running ... after the market history file has changed`: Run D was recorded
     with a market history unlike the built-in file (its 1973 stock returns at −20%), which is the situation of a Run
     recorded before the file changed; it is re-run through the CLI.
2. **The re-run refuses another code version** (`confirmSameCodeVersion`, `CodeVersionMismatch`), and every Run
   refuses a build whose code version names no commit (`CodeVersionUnknown`). Slice 14 ruling 2 says "No code-version
   comparison beyond what REQ-MC-13.4 states (the version is recorded)"; REQ-MC-13.4 speaks of the same *model*
   version. A re-run under the same model version from a later commit is refused by the Src. No test asserts either
   way (ruling 3: only the same-version case is tested); flagged for the build lead.
3. **REQ-MC-12.6 and the size of a Run.** N below 1,000 fails the Run, so every CLI Run here simulates 1,000 Lives per
   Future set. The fixture household's configuration is cut down (one Assumption Set, one candidate, a Horizon four to
   sixteen months out, a three-point grid) so a Run takes about twenty seconds; the integrated MonteCarloCli tests
   take about four minutes in all (two shared Runs, a Run as of today, five re-runs and the carried ResultsStore test's
   own Run).
4. **The carried REQ-MC-2.2 test** (`a Run explained after SonOfLeo's data ... has changed`) stays in ResultsStore.fs
   but in a class of its own in the SharedTestData collection, since it needs SonOfLeo's fixture; MonteCarloCli.fs now
   compiles before ResultsStore.fs so the test can use its harness.
5. **REQ-MC-6.4's parallel Runs** force concurrency rather than hope for it: a runner decorator holds the first four
   Projection Lives at a barrier until all four are inside the runner. "In order or in reverse order" is reached by
   simulating every Life the Run asked for, again, last-asked first, on a fresh runner, and building the Run from those
   outcomes: the FiTest orchestration offers no reverse task order.

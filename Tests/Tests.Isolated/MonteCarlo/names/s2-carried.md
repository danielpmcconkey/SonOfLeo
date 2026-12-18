# Slice 2 — carried to later slices

No slice-2 test is skipped: every placeholder of this slice has a body and passes. The review's CR-2
named two pieces of code this slice creates whose behaviour none of its requirements (REQ-MC-5.1 to
5.6, 5.8) covers. Per the fixer rulings they are tested by the slice that uses them; there is no
placeholder to skip, so they are listed here for that slice's name writer.

| Code | File | Target slice | Why |
|---|---|---|---|
| `FutureTables.build`: the CPI and wage index at each January 1 (reached at the as-of inflation before the first month), the COLA by year, every rules value projected per year, NaN for a value the Future cannot settle | `Src/Business.FinancialServices.MonteCarlo/FutureTables.fs` | 6 | The rules projection on a Life's inflation path is REQ-MC-4.3 (slice 1, tested there through `RulesProjection`); the per-Future tables are first read by the Projection Life (slice 6), which steps on a hand-built Future and can work them by hand. |
| `Splice.create`, including `SpliceReplayStartsOutsideFuture` | `Src/Business.FinancialServices.MonteCarlo/Splice.fs` | 10 | Replay Lives on splices are slice 10's (`LifeRunner`, REQ-MC-5.9 owned there, with REQ-MC-12.7; build plan PR-5). |

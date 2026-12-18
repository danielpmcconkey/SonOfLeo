# Monte Carlo design — the build lead's rulings on the design and its review

Rulings on `design.md` (1c915ff) and `arch-review-design.md` (5fae191). Dan's brief for this build
lets the build lead decide everything except a narrow list (household facts; a spec change that
changes what the test tells the household other than for computability; a full Run that cannot
finish overnight without cutting what the spec asks; changing SonOfLeo's behaviour, schema or data;
adding to the Waived or Unenforceable tables). Where the spec seems wrong on law or finance, the
build takes the reading least favourable to retiring early, builds it and flags it, without
stopping.

## Items the design listed as "needing Dan's approval"

All four are additive and change no existing SonOfLeo behaviour, schema or data, so they are the
build's to decide. **Approved:** a second, separate data source in `App.DataAccessLayer` for the
results database; a results-script target in the Migrator (its existing invocation keeps defaulting
to SonOfLeo, AR-23); the simulator's interface side using the existing read routes; and
`Checks/check-montecarlo-data.sh`. The archimate domain-order addition is noted for Hobson in the
build report; the build does not edit the archimate model.

## The design's escalation candidates

- **E-1 (run time) — not an escalation yet.** The grid's step and ceiling, the search range and N
  are configuration (REQ-MC-3.22), not fixed by the spec, and the estimate rests on a stretched
  prototype. The build implements every exact speedup, an `estimate` command, and a warning (not a
  refusal) before `run` when the estimate exceeds 10 hours. The end-to-end run measures the real
  per-Life cost; only if a full Run at a reasonable configuration (ceiling about 1.5× the expected
  Requirement, $25,000 step, N = 1,000) still cannot finish in 10 hours does it become an
  escalation in the build report. (Also settles AR-1.)
- **E-2 (plan non-convergence fails the Run) — not an escalation.** It is what REQ-MC-9.2 says.
  Recorded as a risk.
- **E-3 (Roth five-year clock) — least-favourable reading, flagged.** Build I-34 as written.
- **E-4 (spousal benefit) — least-favourable reading, flagged.** Keep I-35: compute the rules
  data's "larger of own and spousal" and law's own-plus-reduced-excess, pay the smaller. This is
  the instruction for a point where the spec seems wrong in law. (Settles AR-2: the reviewer is
  right that it departs from the spec's words; that departure is the brief's rule, and it is
  flagged in the report.)
- **E-5 — flagged**, as the design says.

## Review findings

- **AR-3 — ruled from the spec text: the window is the configured minimum window.** REQ-MC-12.7
  names a "configured minimum window" and then judges "within the window" and "at the window's
  end"; the window is that configured span, starting at the candidate. The replay Life lives on
  past it for as many months as history holds or until the Horizon (for the records), but passes
  or fails on the window: not bankrupt in any month of it, Funded Ratio at its last month's end at
  least K. If the window would run past the Horizon, it ends at the Horizon. This is the literal
  reading and the stricter one. Replace I-16 and its clarification accordingly.
- **AR-4 — accept.** Keep everything both correlations' searches need until the Requirement (the
  larger of the two) is known, including what REQ-MC-12.6, 12.8, 14.1 and 14.5 measure under the
  first correlation; revise the memory figures.
- **AR-5, AR-6 — accept.** Nothing written during simulation is shared between Lives; replay
  Futures are built before simulation and read-only after. A reused Life state is fully reset
  (prefer a fresh state per Life unless measurement shows the allocation matters, and then reset
  every field by construction).
- **AR-7 — build the spec's literal words; flag.** The Funded Ratio's healthcare starts at the
  month's premiums and costs and only grows (expected inflation plus medical trend, full premium);
  no age curve, no switch to Medicare. That is what §1 says, and it is the less favourable
  reading (a marketplace premium carried for life costs more than Medicare). The report flags it
  as a question for Dan. Drop I-21's age-curve clause and its clarification; keep the
  month's-end timing and the monthly discount conversion, which are computability.
- **AR-8 — accept as flags.** I-31 (carryforward taken as long-term) and I-12 (as-of-year wages
  before the as-of date at the configured salary and bonus) are least-favourable readings; class
  (c), flagged in the report. Neither stops the build.
- **AR-9 — accept.** Make the results store unable to reach SonOfLeo's database by type: a
  distinct results context/transaction type, not the shared one.
- **AR-10 — accept** the reviewer's layering fix: the Run flow is a route in the interface layer;
  the CLI parses arguments and calls it.
- **AR-11, AR-12 — accept.** Key results by the alternate rules set's version. Store the code
  version and model version with the Run; `rerun` refuses to run under a different code version
  and says which to check out (REQ-MC-13.4).
- **AR-13 — accept** the determinism rules as a `Checks/` script (or fold them into
  `check-montecarlo-data.sh`), as far as they are mechanically checkable.
- **AR-14, AR-15 — accept.** Test seams for 6.3, 6.4, 13.4; a core error type implementing
  `IAppError`; a failing Run names the lowest-indexed failing Life, whatever the thread order.
- **AR-16 to AR-23 — accept** as the reviewer suggests.

## The design's proposed spec clarifications

Approved as computability clarifications, to be written into `Specs/Behavioral/MonteCarlo.md`
and logged in `spec-edits.md` with their reasons, except: I-16's (replaced per AR-3) and I-21's
healthcare clause (dropped per AR-7). "The alternate-rules sensitivity has its own Projection
Lives and Projected Split" is approved: an alternate rules set changes working-life limits, so
reusing the current set's Lives would mix rules.

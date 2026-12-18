# Monte Carlo build plan: independent review

**Reviewed** 2026-12-18 on `montecarlo-build`: `build-plan.md` against `Specs/Behavioral/MonteCarlo.md`
(the authority), `design.md`, `README.md` (the slice loop), `Tests/README.md` and
`Skills/SonOfLeoRequirementsAudit/traceability-audit.sh`. The reviewer had not seen this work before.

Severities: **blocker** (fix before slice work starts), **should-fix** (fix before the affected
slice's test step), **note**.

## Coverage, checked mechanically

- The spec has 113 `**REQ-MC-x.y**` definitions and no duplicates. The plan's slice `**Requirements**`
  paragraphs hold 106 ids with no duplicates. The spec's Waived and Unenforceable tables hold 7. Every
  spec id is in exactly one of these, none is in both, and neither list holds an id the spec lacks.
- The coverage table at the end of the plan matches the slice headings line for line, and each
  slice's stated count matches the ids it lists.
- The method was a grep of the spec's bold ids, an awk pass over each slice's `**Requirements**`
  paragraph (they wrap across lines, so line-based grep undercounts to 94), and `comm` set
  differences. The coverage claim is therefore correct as bookkeeping. The findings below are about
  whether each slice can actually *test* the ids it holds.

---

## PR-1: blocker. Slice 7's month cannot call slice 8's buckets, so REQ-MC-7.1 cannot be tested in slice 7

**Problem.** REQ-MC-7.1 (slice 7) fixes the order within a month. In December the RMD top-up comes
first, then **the bucket refill** if the index is at its Peak, then tax settlement. In the Retirement
Date's month, growth is followed by the rollover, **the bucket arrangement** and **the first plan**.
Slice 7 creates `RetirementMonth.fs`, but `Buckets.fs` and `AnnualPlan.fs` belong to slice 8 and come
*after* it in the core's compile order. F# cannot call forward, so as planned `RetirementMonth.step`
cannot do the refill that sits between the RMD top-up and settlement.

The reverse dependency is real: `AnnualPlan` runs "the Life's own month rules" (design §3.7, I-8),
including the refill, so it must come after the month. The plan does not say how this is broken:
by passing a function, or by having the Life (slice 9) orchestrate. Its slice 7 business
description also promises the test agent the refill and the arrangement, which slice 7 does not
have. The plan also never says who calls the January plan (`RetirementLife` in slice 9 is the
likely caller, but that is not stated).

**Suggested fix.** Choose one:
- (a) Move `AcaCap.fs` and `Buckets.fs` (targets, arrange, refill) into slice 7, before
  `RetirementMonth.fs`. They depend only on the brokerage sale (slice 6) and the ACA room.
  `AnnualPlan` stays in slice 8, after the month. Move REQ-MC-10.1–10.3 with them, or keep them in
  slice 8 and test them through `Buckets` there.
- (b) Have `RetirementMonth.step` take the refill and arrangement as function arguments, and state
  this in slice 7's Creates. Move REQ-MC-7.1 to slice 9, where `Life.runRetirement` makes the whole
  order observable. Remove the refill, arrangement and first-plan clauses from slice 7's business
  description.

Either way, state which module makes the January and Retirement Date plans.

## PR-2: should-fix. Requirements about what a Run stores or what a Life experiences sit in slices that have no Run or no Life

**Problem.** These ids sit in slices whose seams cannot observe the clause that makes them
requirements:

| REQ | Slice | Clause the slice cannot observe |
|---|---|---|
| 4.4 | 1 | "the version is stored with the Run". Slice 1 has only the loader. |
| 5.9 | 2 | "Market history is an input file versioned with the Run" |
| 5.5 | 2 | "Every **Life** simulated against Future *n*, whatever its Retirement Date, policy or rules set, experiences the identical Future". Slice 2 has generators, not Lives. |
| 2.2 | 11 | "stored whole, as read, **with the Run**; a Run is explained by the Start State it stored". Slice 11 only round-trips an invented header. Storing what was actually read, and re-running from it, happens in slice 12. |
| 13.2 | 11 | "Every **Run** records a header: … code version, model version, the Future sets and N". Slice 11 can prove the store keeps what it is given, not that a Run gives it all. |
| 11.1 (last sentence) | 9 | "The results database keeps each Life's record where the report uses it". Slice 9 has no database. |

**Suggested fix.** Keep each id where it is for the part the slice can test, and add a line to the
later slice that tells its test agent to cite the id as well:
- Slice 12's form-5 test should cite 2.2, 4.4, 5.9 and 13.2. It should check that the stored header
  of a real `run` holds the Start State JSON as read, the rules and market-history versions, N per
  set, the policy, and the code and model versions, and that `rerun` uses the stored Start State.
- Slice 9 should cite 5.5: Retirement Lives at two candidates on the same Future *n* see identical
  months.
- Alternatively, reassign these ids to 12 and 9, and give slice 11 a REQ it can own outright. As
  things stand, the README rule "do not write tests unless you have a behavioral REQ to cite" leaves
  slice 11 with only 2.2 and 13.2.

## PR-3: should-fix. Several "fails the Run" clauses are implemented in slice 3's validation, but their ids are in other slices

**Problem.** Design §8.2 places these checks in `HouseholdConfig.create` (slice 3): the N ≥ 1,000
floor (REQ-MC-12.6) and the state carried by the rules data (REQ-MC-7.7). But 12.6 is slice 10's,
and slice 10's testable seam is `FiTest.run` "with … small N". A test agent naming
"REQ-MC-12.6 a Run with fewer than 1,000 Lives fails before any Life" from slice 10's description
will find no seam in slice 10, and the stub tests contradict it. Likewise 7.7's unknown-state
failure is in slice 4's description, but its check is slice 3's.

**Suggested fix.** In slices 10 and 4, name where the failure is observable: slice 3's validation,
callable from those slices' tests. Or move the failure clause into slice 3's business description,
with its tests in slice 3's files citing 12.6 and 7.7.

## PR-4: should-fix. REQ-MC-9.1 "every Life records the policy" conflicts with the design

**Problem.** Slice 8 holds REQ-MC-9.1 and says the policy's name, version and parameters are
"recorded per Life". Slice 8 has no Life. Design §3.11's `RetirementOutcome` (a slice 1 shared
contract) has no policy field, and design §9.2 stores the policy only on the Run header.

**Suggested fix.** Hobson rules. Either add the policy to `RetirementOutcome` in slice 1's contracts
and test 9.1 in slice 9 on `Life.runRetirement`'s record, or rule that one policy per Run, held in
the header, satisfies "every Life records". In that case, move 9.1 to slice 12 (or cite it there)
and remove "recorded per Life" from slice 8's Creates.

## PR-5: should-fix. Most of the replay Life's behaviour (REQ-MC-12.7) is built in slice 9 but tested in slice 10 against a stub

**Problem.** REQ-MC-12.7 requires the following of a replay Life: it starts from the rescaled median
Life, lives history from the start month, lives on past the window for the records, continues the
index and Peak, and measures its Funded Ratio at the set's expected inflation. That is
`LifeRunner`, splices and the window-end stop, in slices 9 and 2. Slice 10 drives a stub
`ILifeRunner`, so it can test only `Replay.qualifies`, `.window` and `.passes`, and the requests it
sends. The same holds for the "from their own state, not rescaled" clauses of 12.10 and 12.13.
Slice 10 can show that it asks for unrescaled Lives, but not that the Life honours the request.

**Suggested fix.** Add to slice 9's Testable-alone list a replay Life on a splice and an
`Unrescaled` request, with slice 9's tests citing 12.7, 12.10 and 12.13 for those clauses. Tell
slice 10's test agent that its stub tests cover the pass rule, the window and the requests made.

## PR-6: should-fix. Slice 5's business description tells the test agent to assert the opposite of REQ-MC-7.2's text

**Problem.** REQ-MC-7.2 says "the spousal benefit where larger" (rules data §8.5 says the same).
Slice 5's description says "the build … pays the smaller" (design I-35, `flags.md` 2), and
`flags.md` admits this departs from the spec's words. A test named REQ-MC-7.2 that asserts the
smaller is a test asserting against its requirement, which README's constraint 1 and the
bullshit-specimens file exist to catch. Because the spec is the authority, the test agent will, and
should, raise it at step 9.

**Suggested fix.** Settle it in the spec before slice 5 reaches step 6. Either Dan approves an edit
to REQ-MC-7.2 (and rules data §8.5) stating the "smaller of the two" reading, or the business
description states the spec's rule, the build follows it, and the flag stays a question.

A lesser case: slice 7's "Roth earnings are treated as never qualified" (I-34) fills a gap the spec
leaves rather than contradicting it, so a note in the description is enough.

## PR-7: should-fix. Slices 7 and 12 are too big for one implementing session

**Problem.**
- Slice 7 has 18 requirements and 11 files: the whole retirement month, every band's funding order,
  the exhausted order and bankruptcy, the mirrored exchange, RMDs, Roth ordering and conversions,
  the HSA, the rollover, instalments, the December true-up with its carried amount, and the
  wages-alone tax. It is also on the critical path.
- Slice 12 has the routes (`run`, `rerun`, `report`, `validate`, `estimate`), a new CLI project, the
  results converters, the whole HTML report with two charts, the code-version stamp, the
  determinism tests, a form-5 end-to-end test, and the run-time measurement.

Slices 3 (16 requirements, core plus bridge plus an integrated test plus the exemplar) and 10 (14
files) are large but mostly pure, so they are a note.

**Suggested fix.**
- Split slice 7:
  - 7a, the funding order: REQ-MC-9.3, 9.4, 9.8, 9.11, 9.12, 9.13, 10.4, 6.5 (`Funding`,
    `TaxDeferredOrder`, `RothWithdrawal`, `HsaPolicy`, `AssetClassReduction`).
  - 7b, the month and its taxes: REQ-MC-7.1 (if PR-1(a)), 7.4, 7.5, 7.6, 7.9, 7.10, 3.12, 3.14, 9.9,
    9.10 (`Rmd`, `RothConversion`, `TaxSettlement`, `Rollover`, `RetirementMonth`).
- Split slice 12:
  - 12a, the report writer and results converters on an invented stored Run (REQ-MC-14.1–14.5, 14.7,
    14.8; form 1). This can run in parallel with slice 9, since it needs only slice 11's stored
    shape.
  - 12b, the routes, CLI, determinism and re-run (REQ-MC-6.4, 13.4, and PR-2's citations).

## PR-8: should-fix. Slice 3 builds and lists Available funds and ages as testable, but holds no requirement that uses them

**Problem.** Slice 3 creates `Availability.classify` (spec §1, Available funds) and `Ages`, and lists
`Availability.classify` among its testable seams. But none of slice 3's 16 ids uses "Available
funds", and its business description never describes them. The plan says a §1 term's tests "cite
the requirement that uses the term", and those requirements are 6.2 (slice 9), 9.13 (slice 7) and
12.5/12.9 (slice 10). Age-on-the-first-day is REQ-MC-6.5, in slice 7. So slice 3's test agent has
nothing honest to cite for these seams.

**Suggested fix.** Remove `Availability.classify` from slice 3's Testable-alone list, and say where
it is tested:
- slice 9, citing 6.2, for rescaling's split;
- slice 10, citing 12.9, for the position check's ages at the candidate;
- slice 7, citing 6.5 and 9.13, for each owner's own age.

## PR-9: should-fix. REQ-MC-9.2's funding clauses are built in slice 7 but owned by slice 8, whose seams omit them

**Problem.** REQ-MC-9.2 (slice 8) contains "Funding a month": household cash first, the HSA first
for its qualified costs from 65, and an unplanned tax-deferred withdrawal limited to the room left
under the cap (the cap less year-to-date income and income still planned). Slice 7's `Funding`
implements these. Slice 8's Testable-alone list names only `AnnualPlan.make`, `BracketFill`,
`AcaCap` and `Buckets`.

**Suggested fix.** Add `Funding.fundMonth` / `RetirementMonth.step` (from slice 7) to slice 8's
Testable-alone list for 9.2's funding and room clauses. Or move those clauses' citation to slice 7
by listing 9.2 under slice 7 and testing the plan's solving in slice 8 through 9.4–9.7.

## PR-10: note. Some business descriptions leak mechanism or describe behaviour no spec requirement covers

**Problem.**
- **Slice 9:** "including when Lives are run one after another on reused working storage" describes
  the `LifeState` reuse mechanism. The spec (6.3) says only that the same inputs give identical
  results.
- **Slice 2:** "or how far it is generated" mirrors the generator's months parameter.
- **Slice 5:** "the build computes … and pays the smaller" describes the build, not the behaviour
  (see also PR-6).
- **Slice 11:** describes the separate results database. That is REQ-MC-13.1, which is waived, so a
  test the description invites would create a stale waiver. It also lists stored content (the rules
  data itself, alternate rules, "every value used", CSV content) that comes from design AR-12, not
  13.2.
- **Slice 12:** "re-running under a different code version is refused and names the version to
  check out" (design AR-12/AR-21) has no spec requirement. Under Tests/README, a test agent must
  stop and point that out.

**Suggested fix.**
- Reword slice 9 to "the same inputs give identical results, whatever was simulated before".
- Drop the slice 2 phrase.
- Drop 13.1's sentence from slice 11 and keep the stored items to 13.2's list.
- For the code-version refusal (and the "empty code version" refusal), either ask Dan for a
  requirement or mark it in the plan as untested by REQ and verified in the slice report.

## PR-11: note. Parallel slices share files besides the core's compile list

**Problem.** The plan's ordering rule covers only the core `.fsproj` and the bridge. Other files are
shared too:
- `Tests/Tests.Isolated/Tests.Isolated.fsproj` gets new `<Compile Include>`s from slices 2, 3, 4 and
  5 in parallel (group B), then from 6 and 10 in parallel (group C). No order is given for these.
- `Tests/Tests.Integrated/Tests.Integrated.fsproj` is edited by slices 3 and 11, both in group B.
  Slice 11 also edits `appsettings.json` and `setup-throwaway-test-db.sh`.
- The embedded `rules-2027.1.json` (slice 1) is where slices 4 and 5 would correct any row they find
  wrong while running in parallel.
- The exemplar (slice 3) is read by slices 6 and 10 in parallel. If slice 6 must extend it, slice 10
  sees a moving file.

**Suggested fix.** Add a line to the shared-files rule:
- Test projects take entries under `MonteCarlo/` in slice-number order, and on a conflict both sides
  are kept.
- Data-file and exemplar changes after their creating slice go through Hobson, one branch at a time.
- Slice 11's integrated test needs the results test database, so say whether cloud agents can create
  it. If they cannot, that slice's tests cannot be seen to fail (constraint 3) outside Dan's desktop.

## PR-12: note. Smaller points

- **Report halves of slice 3's requirements.** The "report names the account" halves of REQ-MC-2.1
  and 2.7 (slice 3) can be observed only through REQ-MC-14.8 (slice 12). That is fine, since 14.8
  covers them. Slice 3's test agent should be told that slice 3 can test the zero, but not the report
  line.
- **Plan advice on comments versus the audit script.** The plan says never to cite a waived id "not
  even in a comment", and `Tests/README.md` says a comment counts as a citation. But
  `traceability-audit.sh` counts only ids inside ``…`` test names. The plan's advice is the safe one.
  The disagreement between Tests/README and the script is outside this plan.
- **Median Years Short.** REQ-MC-14.1's median Years Short among bankrupt Lives is computed in slice
  10's measurement step, but only slice 12's report tests see it, on invented stored values.
  Consider a slice 10 test (citing 14.1 or 14.6) on the measurement's median.

## Build lead's rulings (2026-12-18)

- **PR-1 — accept.** Restructure so REQ-MC-7.1 (the month's order) is built and tested in the slice where every step it orders exists (the arrangement, refill, plan and settlement), and say which slice makes the January plan. Splitting or merging slices 7–9 is fine.
- **PR-2 — accept.** Move each REQ to the first slice that can observe it (a Run for 2.2, 4.4, 13.2 and 11.1's stored part; a Life for 5.5 and 5.9's lived part).
- **PR-3 — accept.** A REQ's checks are built in the slice that owns the REQ. Slice 10's stub tests use N ≥ 1,000 (stub Lives are cheap) or a seam below the Run's N check that the 12.6 test does not contradict.
- **PR-4 — accept.** Every Life's outcome record carries its policy name, version and parameters (or a reference to them), as REQ-MC-9.1 says.
- **PR-5 — accept.** The replay Life's behaviour and the not-rescaled starts are tested where they are built, against the real Life, not only a stub.
- **PR-6 — settled by a spec edit.** The spousal-benefit flag (E-4) is a point where the spec seems wrong in law and the build takes the least favourable reading. The spec is the authority the tests are written from, so REQ-MC-7.2 is edited to say what the build does (the smaller of the rules data's larger-of-own-and-spousal and law's own-plus-reduced-excess), logged in spec-edits.md and flagged in flags.md. Likewise E-3 (Roth earnings never qualified) is written into REQ-MC-9.11. Business descriptions then follow the edited spec.
- **PR-7 — accept** the proposed splits.
- **PR-8 — accept.** Available funds' classification is tested under the REQs that use it (REQ-MC-6.2, 12.5 or 12.9) or under REQ-MC-9.13 / 9.3 where it decides a source.
- **PR-9 — accept.** **PR-10 — accept**: strip mechanism and uncovered behaviour from business descriptions. **PR-11 — accept**: parallel slices serialise their edits to shared project files by merging in dependency order; each slice adds its own files and only appends to shared lists, and the merger resolves. **PR-12 — accept** as suggested.

# Seventh build (montecarlo-build-7): agreement and threads — names

Named from `Specs/Behavioral/MonteCarlo.md` alone, as edited at d909c29 (REQ-MC-12.4 *Agreement*, 12.6, 13.6, 13.9). No
file under `Src/`, no design or build report, and no test body was read, but for the opening lines (header, comments,
`open`s, first helper lines) of `MoneySearch.fs` and `MoneySearchStored.fs` and three
helper lines a search for names turned up. Existing test *names* were read. Each name
is committed as a failing placeholder: 22 + 11 isolated, 6 integrated.
The tables are the first draft: the review at the end replaced, split and added names, and the files hold them as they
stand. "F7-C*n*" is a concern at the end.

## Names: `Tests.Isolated/MonteCarlo/Agreement.fs`

| Name | REQ / source | Score |
|---|---|---|
| `REQ-MC-12.4 where the correlation value that found the smaller amount passes at the larger, which its own search did not test, the Requirement is the larger, that value tests exactly one amount more than its own search did, the larger, and the other value tests none more` | Agreement: passes | 95 |
| `REQ-MC-12.4 where the correlation value that found the smaller amount fails at the larger, its search resumes with the lower middle of the grid amounts between that failure and the ceiling, and, where it fails up to some amount and both values pass from there up, the Requirement is that amount, not the larger of the two searches'` | Agreement: fails | 93 |
| `REQ-MC-12.4 where a search resumed in agreement gives an amount above the other correlation value's that the other had not tested, the other value tests that new amount, and where it passes there the Requirement is that amount` | Agreement: repeats | 92 |
| `REQ-MC-12.4 where the other correlation value fails at the amount a search resumed in agreement gave, its own search resumes above it and the first value tests what it gives, and so on by turns until both have passed at one amount, which is the Requirement` | Agreement: repeats | 92 |
| `REQ-MC-12.4 the least passing amount a search resumed in agreement finds is confirmed by the full confirmation count before the other correlation value tests it, and a failing confirmation resumes the search above it first` | Agreement: as after a failing confirmation (F7-C3) | 90 |
| `REQ-MC-12.4 whichever grid amounts pass and fail under each correlation value, a Requirement is an amount tested and passed under both values, with every tested amount that failed under either lying below it` | Agreement: every Requirement has passed under both | 96 |
| `REQ-MC-12.4 where both correlation values' searches found the same amount, it is the Requirement and neither value tests any amount more` | Agreement | 95 |
| `REQ-MC-12.4 where the correlation value that found the smaller amount already passed the larger in its own search's halving or confirmations, the Requirement is the larger and no Life is simulated again at it` | Agreement: already tested keeps its result (F7-C2) | 94 |
| `REQ-MC-12.4 a Requirement whose search is unreachable under one correlation value, the first or the second, is unreachable, and neither value tests any amount more` | Agreement: either is unreachable | 94 |
| `REQ-MC-12.4 where a search resumed in agreement passes at no amount below the ceiling, the Requirement is the ceiling, reachable, and the ceiling is not simulated again under either correlation value` | Agreement; the ceiling itself has passed (F7-C1) | 92 |
| `REQ-MC-12.4 where the Projected Split's locked funds are zero and agreement raises the one search's Requirement above the Available ceiling, the Available Requirement is unreachable at the Available ceiling and the Total Requirement is the raised amount` | Agreement; The ceilings (F7-C1) | 93 |
| `REQ-MC-12.4 where a candidate's Available and Total Requirements are searched apart, agreement that raises one leaves the other's Requirement and tested amounts as they were` | Agreement; Unreachable: the other search is unaffected (F7-C4) | 92 |
| `REQ-MC-12.4 where a candidate's Available Requirement is unreachable under one correlation value, its Total Requirement is still one both values have passed at, and the reverse` | Agreement (F7-C4) | 91 |
| `REQ-MC-12.4 with a confirmation count of zero, the correlation value that found the smaller amount still tests the larger, and a failure there raises the Requirement above it` | Agreement; a count of zero (F7-C5) | 92 |
| `REQ-MC-12.4 REQ-MC-14.1 an amount that fails in agreement, above one that correlation value passed, is reported among the failing amounts under that value and its search, and not under the other value that passed it` | Unreachable: every tested amount that fails; 14.1 | 92 |
| `REQ-MC-12.14 an amount only the agreement tested is judged against every other amount the same search tested under the same correlation value, and a wrong-way pair holding it is named` | 12.14: every pair of that search's tested amounts | 91 |
| `REQ-MC-12.4 REQ-MC-12.11 REQ-MC-12.12 under every Assumption Set and every sensitivity, not only the deciding set, a Requirement the smaller correlation value fails at is raised by agreement` | 12.4; 12.11; 12.12 (F7-C7) | 91 |
| `REQ-MC-12.6 REQ-MC-12.7 REQ-MC-12.8 REQ-MC-12.9 where agreement raises a Requirement, the measured shares, the replays at it, the household's path and the position check are all those of the raised amount, not of the larger of the two searches' amounts` | 12.6 to 12.9; 13.6 | 91 |
| `REQ-MC-12.4 REQ-MC-12.6 on the invented exemplar, every Requirement passes REQ-MC-12.2 under both correlation values when all N validation Lives and the replays at it are judged apart from the search, and at least one is an amount that one value's own search never tested` | 12.4: so every Requirement has passed; 12.6 | 94 |
| `REQ-MC-13.6 REQ-MC-13.8 a candidate's agreement unit runs immediately after the later of its two correlation values' candidate units, and its measurement units run immediately after the agreement` | 13.6; 13.8 (F7-C6) | 93 |
| `REQ-MC-13.6 every candidate has exactly one agreement unit under each Assumption Set and each sensitivity, whether or not its two correlation values found the same amounts` | 13.6 (F7-C7) | 90 |
| `the run-time estimate counts the Lives of the sampled candidate's agreement, beside those of its searches and measurement, once for every candidate and searched variant` | no requirement (F6-C7); owner's brief | 88 |

## Names: `Tests.Isolated/MonteCarlo/Threads.fs`

| Name | REQ / source | Score |
|---|---|---|
| `REQ-MC-13.9 REQ-MC-6.4 on one thread, two threads, eight threads and in a shuffled order, the FI test's results are identical bit for bit, each tested amount's count of Lives, its Life-by-Life outcomes and each set's count of unsettled plans included` | 13.9; 6.4 | 95 |
| `REQ-MC-13.9 REQ-MC-6.4 the report of the same Run made on one thread, two threads, eight threads and in a shuffled order is the same text, run id, times and thread count aside` | 13.9; 6.4 (F7-C10) | 92 |
| `REQ-MC-13.9 on any number of threads the Lives counted at a tested amount are exactly Lives 1 to the one that, taking them in ascending n, settles its verdict, though later Lives finish first` | 13.9: Lives 1 to k in ascending n | 94 |
| `REQ-MC-13.9 REQ-MC-9.2 a Life simulated past the one that decides its amount, with an unsettled plan, adds nothing to the count of unsettled plans` | 13.9; 9.2 | 93 |
| `REQ-MC-13.9 a Life past the one that decides its amount that was simulated and returned an error or threw does not fail the Run, and the Run's results are those of the same Run without the error` | 13.9: a discarded Life never fails the Run | 95 |
| `REQ-MC-13.9 where several Lives at one amount fail, some at or before the Life that would decide it and some past it, the Run names the lowest-numbered of them on one thread, two threads, eight threads and in a shuffled order, though a higher one fails first` | 13.9: names the Life one thread would (F7-C9) | 94 |
| `REQ-MC-13.9 REQ-MC-12.4 where Lives fail at an amount only the agreement tests, under both of a candidate's searches, the Run names the same Life on two threads, eight threads and in a shuffled order as on one thread` | 13.9; 12.4 Agreement (F7-C9) | 91 |
| `REQ-MC-13.9 with eight threads configured and one search running, eight Lives at one tested amount are in progress at once: Lives that each wait for eight to have started all finish` | 13.9: a Run keeps its configured threads busy (F7-C8) | 94 |
| `REQ-MC-13.9 with eight threads configured, eight Lives of one measurement are in progress at once: Lives that each wait for eight to have started all finish` | 13.9: and a measurement's | 94 |
| `REQ-MC-13.9 with eight threads configured, eight Projection Lives are in progress at once: Lives that each wait for eight to have started all finish` | 13.9: and the Projection Lives | 94 |
| `REQ-MC-13.9 never more Lives are in progress at once than the configured threads, though a candidate's two searches run together` | 13.9: across the configured threads (F7-C8) | 90 |

## Names: `Tests.Integrated/MonteCarlo/AgreementStored.fs`

| Name | REQ / source | Score |
|---|---|---|
| `REQ-MC-13.6 REQ-MC-12.4 a Run stopped after a candidate's agreement unit holds, beside the grid points of its two correlation values' units, exactly those of the amounts the agreement tested, and no measurement; stopped one unit earlier it holds none of the agreement's` | 13.6: a unit of its own | 93 |
| `REQ-MC-13.6 a Run stopped after both of a candidate's correlation values' units and before its agreement, resumed by its id, ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside, where the agreement resumes a search` | 13.6: resume | 93 |
| `REQ-MC-13.6 a Run stopped after a candidate's agreement and before its measurements, resumed by its id, simulates no Life at the agreement's amounts again but the measurement's own, measures at the agreed Requirement, and ends with stored rows and a report identical to the same Run uninterrupted, ids and times aside` | 13.6: resume | 92 |
| `REQ-MC-13.7 progress counts each candidate's agreement as one unit, done or remaining, and takes a remaining agreement's Lives as the mean of the stored agreements', not of the stored units of other kinds` | 13.7 (F7-C6) | 91 |
| `REQ-MC-13.7 REQ-MC-12.4 once a candidate's agreement is stored but not its measurement, progress gives as its Requirement the amount both correlation values passed at, above both searches' own amounts where agreement raised it, with each value's shares those of its own Lives there` | 13.7; 12.4 (F7-C6) | 92 |
| `REQ-MC-13.9 REQ-MC-13.4 a Run re-run on eight threads and on two stores every row, each tested amount's count of Lives included, identical bit for bit to the same Run made on one thread, ids, times and thread count aside` | 13.9; 13.4 (F7-C10) | 94 |

## Name review (step 7)

**Not independent.** The session had no tool to spawn a grader agent; the test agent applied
`Skills/TestNameReview/references/grader-prompt.md` to its own names. Scores are self-given, on the final names. An
independent pass is still owed.

1. *Passes at the larger* — "the Requirement stands" is met by never testing. Now says which amount is tested, by which
   value, and that no other is.
2. *Both have passed* — drafted for the worked cases only. The universal ("whichever grid amounts pass and fail") was
   added; a small grid can be tried exhaustively.
3. *Already tested* — "keeps its result" names a mechanism. Now: no Life is simulated again.
4. *One value unreachable* — "tests nothing more" closes the loophole of agreeing to no purpose; both orders named.
5. *Exemplar* — "every Requirement passes under both" could be read off the search itself, and is empty if both values
   always tested it. Now judged apart from the search, and at least one Requirement must be one a value never tested.
6. *Discarded Life's error* — passes emptily if the Life was never started. Now says it was simulated.
7. *Threads busy* — "runs in parallel" and "is faster" are soft or timed. Now a rendezvous: Lives that wait for eight to
   have started cannot finish with fewer than eight in progress. The body needs a long timeout, only to turn a hang
   into a failure.
8. *Resume* — the two resume names were alike in condition and one could pass with nothing for the agreement to do; it now
   requires a resumed search.
9. *Run-time estimate* (88, kept) — no requirement stands behind it (F6-C7); it states what must be counted and no more.

Left unnamed on purpose: the model version (REQ-MC-13.3 is Unenforceable; `LifeExactness.fs` already holds a Life's
bits); the removed "Requirement stands" wording (the case can no longer arise, so its test is retired); the batch size
and its waste (no requirement); the re-measurement of all N Lives under both values (existing REQ-MC-12.6 names).

## Existing names the new spec contradicts

Candidates for renegotiation; nothing was changed.

Contradicted, or their condition can no longer arise:

1. MoneySearch.fs `REQ-MC-12.6 where the validation shares at a Requirement miss a threshold under one correlation
   value, the report says so in the month's row and in its measurements, …` — the flag is gone: retire.
2. MoneySearch.fs `REQ-MC-12.4 REQ-MC-14.1 at a Requirement one correlation value's search never tested, the report
   prints under that value the shares of that value's own measurement …` — no such Requirement; say "at each
   Requirement", or "that one value's own search never tested, only the agreement".
3. MoneySearch.fs `REQ-MC-12.6 REQ-MC-12.4 at a Requirement one correlation value's search never tested, all N
   validation Lives are run under that value …` — the same.
4. MoneySearch.fs `REQ-MC-12.4 the amounts tested under each correlation value follow from that value's own outcomes:
   changing the other value's outcomes changes none of them` — true only before the agreement.
5. UnitOrder.fs `REQ-MC-13.8 REQ-MC-13.6 a candidate's measurement unit runs immediately after the later of its two
   correlation values' candidate units` — the agreement runs between. Superseded by the new name: retire.
6. MonteCarloResume.fs `REQ-MC-13.7 once both correlation values are stored for a candidate, progress gives as its
   Requirement the larger of the two values' least passing amounts` — until the agreement is stored (F7-C6).
7. MoneySearchStored.fs `REQ-MC-13.7 REQ-MC-12.4 once both correlation values are stored but not the measurement, at a
   Requirement one value's search never tested, progress says that value has no shares there, …` — "but not the
   agreement" (F7-C6).
8. MoneySearch.fs `the run-time estimate is the sampled candidate's searches and measurement times …` and `the run-time
   estimate's sample is the middle candidate's own units under both correlation values, …` — neither has the agreement.

True of a search alone, or on some set-ups; step 9 must check what the bodies run:

9. MoneySearch.fs `REQ-MC-12.4 a search gives a Requirement only when …, and it has tested above those only amounts the
   halving came to`, and the names bounding a search's amounts at "one, plus the base-2 logarithm …, plus the
   confirmation count" (whichever least amount; on the invented exemplar) — the agreement can add amounts.
10. MoneySearch.fs `REQ-MC-12.4 where the Projected Split's locked funds are zero, no amount is tested but those of the
    one search from the ceiling` — unless the agreement's tests count as that search's.
11. MoneySearch.fs `REQ-MC-12.4 an amount that would fail above the confirmations, never tested, is not reported and
    leaves the Requirement as it is` — only if the other value does not send the search there.
12. Search.fs `REQ-MC-12.4 the Available Requirement is the first correlation value's when that one is larger` and its
    three siblings — only where the other value passes at it.

## Concerns

- **F7-C1 Agreement cannot find a search unreachable.** A value tests in agreement only if its own search was reachable,
  so its ceiling has passed; a resumed search ends at the ceiling at worst. "Or either is unreachable" can therefore be
  true only before the agreement starts. The one exception: where locked funds are zero and one search serves both
  Requirements, agreement can raise it above the Available ceiling, and the Available Requirement becomes unreachable
  though each value's own search was below that ceiling (F6-C11 again). Read so; each case has a name.
- **F7-C2 "An amount already tested keeps its result" can only be a pass.** Every amount a search tested above the amount
  it gave has passed. So where the smaller value already tested the larger amount, nothing is tested, and "exactly one
  extra amount" holds only where it had not. Read so.
- **F7-C3 Confirmations around an agreement.** The spec does not say whether passing at the Requirement calls for that
  value's own confirmations above it. Read: no, the one amount is enough ("one more confirmation"). A search resumed
  after a failure does confirm the new amount in full, before the other value tests it, and resumes from the failure to
  the ceiling, not to a known lower pass ("as after a failing confirmation"; F6-C2's ruling).
- **F7-C4 Agreement is per Requirement.** "Either is unreachable" reads as either value's search for that Requirement.
  Read: Available and Total agree separately, within the one unit, and an unreachable Available Requirement does not
  stop the Total one from agreeing, since REQ-MC-14.2 plots each where it is reachable.
- **F7-C5 A confirmation count of zero.** The search says a count of zero "confirms nothing", and agreement is "one more
  confirmation". Read: agreement still runs, because "every Requirement has passed … under both correlation values" is
  unconditional. Proposed: say so in the *Agreement* bullet.
- **F7-C6 REQ-MC-13.7 and 13.8 were not updated.** (a) 13.8 still runs the measurement "as soon as both its correlation
  values' units are stored", which 13.6 now forbids, and gives the agreement no place. Read: agreement at once after the
  later candidate unit, measurements at once after it. (b) 13.7's kinds of unit are "candidate, measurement, present
  position, last". Read: agreement is a fifth kind. (c) 13.7 says that once both values are done the Requirement is
  12.4's; it is not until the agreement is stored. Read: until then `progress` gives the larger of the two values'
  amounts, provisional, and says the other value has not tested it; after it, the agreed amount, with each value's
  shares from its own Lives there. Proposed: edit all three.
- **F7-C7 Which candidates have an agreement unit.** 13.6 does not say whether one exists where there is nothing to test
  (same amounts, already tested, unreachable), nor for the other sets and sensitivities. Read: always one, possibly
  empty, for every candidate of every set and sensitivity, so units can be counted before any runs. Also, 13.6 opens
  "units no larger than one candidate under one Assumption Set and correlation value", which a unit spanning both
  values breaks; read as a stated exception.
- **F7-C8 "Keeps its configured threads busy" has no measure.** It cannot be literally true near the last Lives of an
  amount, or in the Run's last unit. Read: with enough Lives left to run, as many are in progress at once as there are
  configured threads, even when only one search is running; and never more than that. The name uses the first Lives of one
  amount. An implementation that grows its batch from a small first one would fail it; if that is wanted, rule before
  step 10.
- **F7-C9 "The Life one thread would have named" depends on one thread's order.** Within an amount it is the lowest
  *n*. Across a candidate's two searches, its amounts, its replays and the units, the spec fixes no order, and one thread
  could take the searches either way. Read: units in REQ-MC-13.8's order; within a unit Available before Total, amounts in
  the order tested, then Lives in ascending *n*. Where replays stand among an amount's Lives, and so whether a replay's
  error counts when the Lives already decide, is unsaid; no name depends on it. Proposed: state the order.
- **F7-C10 "Every stored result and report … identical" needs its exceptions.** Ids and times differ, and so does the
  thread count itself if the Run stores or prints it. Read as ids, times and thread count aside. Seconds per Life
  (REQ-MC-13.7) is a time and now carries the discarded Lives' cost over the counted Lives; the hours left stay
  right only while that waste is steady, and agreement and failing amounts waste more than measurements.
- **F7-C11 The model version.** By REQ-MC-13.3 this is a minor change (what a Life does is unchanged), yet results "are
  compared only within a major version", so a raised Requirement will be compared with an older, lower one as like with
  like. Not testable; no name. The reader of two Runs should be told.
- **F7-C12 The report on agreement, and on older Runs.** REQ-MC-14.1's "how the Requirement was found" does not mention
  agreement; no name asks for it. Nor is it said what a report of a stored sixth-build Run shows where its Requirement
  misses under one value: with the flag gone, nothing warns the reader. Read: no requirement. Proposed: one clause in
  14.1, and a ruling on old Runs.
- **F7-C13 Which Lives the unsettled-plan counts cover.** REQ-MC-9.2 says "the Run counts the unsettled plans in each
  Assumption Set" but not whether a Life run at several amounts, or again by the measurement, counts each time. Read:
  whatever one thread counts, the agreement's counted Lives included.

## Independent review (step 7, by an agent that had seen neither the reasoning nor the Src)

It read the grader prompt, the requirement text and the 39 names. 17 scored 90 or more, 22 between 74 and 89. Every
finding was taken before any Src was read by the test side or committed; the tables above keep the first drafts, the
files hold the names as replaced. In file order (Agreement 1-22, Threads 23-33, stored 34-39):

| Names | Finding | Settled |
|---|---|---|
| 2, 34, 37 | two claims in one name | split in two |
| 17, 4, 28 | ambiguous ("the smaller value", "the first value", "fail") | reworded |
| 6, 26, 14, 22 | one-sided: a trivial wrong answer satisfies it | closed (the amount directly below failed; the exact count; the exact amount) |
| 5, 12, 13, 15, 16, 19, 21, 29, 33, 36, 38 | missing or unclear condition | reworded |

Uncovered clauses it named, all added: an amount met again in a resumed search keeps its result; the Life named when a
measurement's or the Projection Lives fail; eight Lives at once at an amount the agreement tests; a remaining agreement's
Lives while none is stored. The committed files hold 48 names: 24, 14 and
10 (the tenth, `REQ-MC-13.7 progress on a completed Run of model version 3.1…`, came from the code review after Src).

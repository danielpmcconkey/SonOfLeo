# Seventh build (montecarlo-build-7) — seen to fail

Every assertion of every test written for f7-names.md, and of every existing test renegotiated below, was perturbed and
seen to fail. No Src in the working tree was edited: the Src mutants were made in a copy outside the repository.

## MC_PERTURB rounds

As f6-seen-to-fail.md: `Check` numbers a test's assertions and `MC_PERTURB=n` perturbs the n-th. Rounds ran on one build
until none failed. In every test the rounds that failed are exactly 1 … k, and round k + 1 passed. Lines are of the
test's own file (×m: m consecutive rounds at one line; the shared scenario and rendezvous checks fail at one line each).
Threads' lines are of its final text; two of its tests gained checks after the first rounds, and all were run again.

| Test | Rounds failed | Assertion lines, in round order |
|---|---|---|
| `Agreement` `REQ-MC-12.14 an amount only the agreement tested is paired with every other amount the same search tested under the same correlation value, and each …` | 1–4 | 503, 515, 503, 515 |
| `Agreement` `REQ-MC-12.4 REQ-MC-12.11 REQ-MC-12.12 under every Assumption Set and every sensitivity, where the correlation value whose search found the smaller am…` | 1–2 | 567 ×2 |
| `Agreement` `REQ-MC-12.4 REQ-MC-12.6 on the invented exemplar, every reachable Requirement passes REQ-MC-12.2 under both correlation values when all N validation …` | 1–2 | 697, 698 |
| `Agreement` `REQ-MC-12.4 REQ-MC-14.1 an amount at which one correlation value fails in agreement, having passed a lower one, is reported once as failing above a p…` | 1–6 | 458, 475, 478, 458, 475, 478 |
| `Agreement` `REQ-MC-12.4 a Requirement whose search is unreachable under one correlation value, the first or the second, is unreachable, and neither value tests a…` | 1–6 | 334, 338 ×2, 334, 338 ×2 |
| `Agreement` `REQ-MC-12.4 a search resumed in agreement that comes again to an amount it already tested, as a middle or as a confirmation, keeps that result, simul…` | 1–20 | 90, 94, 105, 108, 113, 90, 94, 105, … (5 lines) |
| `Agreement` `REQ-MC-12.4 the least passing amount a search resumed in agreement finds is confirmed at the configured count of grid amounts directly above it, fewe…` | 1–40 | 90, 94, 105, 108, 113, 90, 94, 105, … (5 lines) |
| `Agreement` `REQ-MC-12.4 where a candidate's Available and Total Requirements are searched apart, agreement that raises one leaves the other's Requirement and tes…` | 1–12 | 401, 405, 409, 401, 405, 409, 401, 405, … (3 lines) |
| `Agreement` `REQ-MC-12.4 where a search resumed in agreement gives an amount above the other correlation value's that the other had not tested, the other value te…` | 1–20 | 90, 94, 105, 108, 113, 90, 94, 105, … (5 lines) |
| `Agreement` `REQ-MC-12.4 where a search resumed in agreement passes at no amount below the ceiling, the Requirement is the ceiling, reachable, and the ceiling is …` | 1–21 | 90, 94, 105, 108, 113, 90, 94, 105, … (6 lines) |
| `Agreement` `REQ-MC-12.4 where both correlation values' searches found the same amount, it is the Requirement and neither value tests any amount more` | 1–40 | 90, 94, 105, 108, 113, 90, 94, 105, … (5 lines) |
| `Agreement` `REQ-MC-12.4 where each correlation value in turn fails at the amount the other's search gave, over at least three resumptions, each failure resumes t…` | 1–20 | 90, 94, 105, 108, 113, 90, 94, 105, … (5 lines) |
| `Agreement` `REQ-MC-12.4 where exactly one of a candidate's Available and Total Requirements is unreachable under one correlation value, whichever it is, that one…` | 1–8 | 428 ×8 |
| `Agreement` `REQ-MC-12.4 where the Projected Split's locked funds are zero and agreement raises the one search's Requirement above the Available ceiling, the Avai…` | 1–8 | 370, 377, 382, 386, 370, 377, 382, 386 |
| `Agreement` `REQ-MC-12.4 where the correlation value that found the smaller amount already passed the larger in its own search's halving or confirmations, the Req…` | 1–40 | 90, 94, 105, 108, 113, 90, 94, 105, … (5 lines) |
| `Agreement` `REQ-MC-12.4 where the correlation value that found the smaller amount fails at the larger, the Requirement is the least amount above that failure tha…` | 1–22 | 90, 94, 105, 108, 113, 90, 94, 105, … (6 lines) |
| `Agreement` `REQ-MC-12.4 where the correlation value that found the smaller amount fails at the larger, the next amount it tests is the lower middle, by grid posi…` | 1–24 | 90, 94, 105, 108, 113, 90, 94, 105, … (6 lines) |
| `Agreement` `REQ-MC-12.4 where the correlation value that found the smaller amount passes at the larger, which its own search did not test, the Requirement is the…` | 1–20 | 90, 94, 105, 108, 113, 90, 94, 105, … (5 lines) |
| `Agreement` `REQ-MC-12.4 whichever grid amounts pass and fail under each correlation value, a reachable Requirement was tested and passed under both, every tested…` | 1–2 | 291, 293 |
| `Agreement` `REQ-MC-12.4 with a confirmation count of zero, the correlation value that found the smaller amount still tests the larger, and where it fails there i…` | 1–40 | 90, 94, 105, 108, 113, 90, 94, 105, … (5 lines) |
| `Agreement` `REQ-MC-12.6 REQ-MC-12.7 REQ-MC-12.8 REQ-MC-12.9 where agreement raises a Requirement, the measured shares, the replays at it, the household's path an…` | 1–8 | 619, 620, 621, 622, 619, 620, 621, 622 |
| `Agreement` `REQ-MC-13.6 REQ-MC-13.8 a candidate's agreement unit runs immediately after the later of its two correlation values' candidate units, and its measure…` | 1–4 | 715, 722, 727, 736 |
| `Agreement` `REQ-MC-13.6 every candidate has exactly one agreement unit under each Assumption Set and each sensitivity, whether its two correlation values found t…` | 1 | 778 |
| `Agreement` `the run-time estimate includes, for every candidate and searched variant, exactly the Lives the sampled candidate's agreement ran, added to those of …` | 1–8 | 796, 797, 801, 802, 796, 797, 801, 802 |
| `MoneySearch` `REQ-MC-12.4 REQ-MC-14.1 at a Requirement one correlation value's own search never tested, only the agreement, the report prints under that value the …` | 1–3 | 670, 672, 700 |
| `MoneySearch` `REQ-MC-12.4 on the invented exemplar, a search with no failing confirmation tests at most one, plus the base-2 logarithm of its grid's size rounded u…` | 1–3 | 904, 905, 906 |
| `MoneySearch` `REQ-MC-12.4 the amounts each correlation value's own search tests, before the two values agree, follow from that value's own outcomes: changing the o…` | 1–4 | 487, 489, 487, 489 |
| `MoneySearch` `REQ-MC-12.6 REQ-MC-12.4 at a Requirement one correlation value's own search never tested, only the agreement, all N validation Lives are run under th…` | 1–6 | 670, 672, 914, 917, 918, 919 |
| `MoneySearch` `REQ-MC-14.1 REQ-MC-12.4 a stored Run of model version 3.1 is reported as not having made its two correlations' searches agree, and Ru…` | 1–2 | 1051, 1054 |
| `MoneySearch` `the run-time estimate is the sampled candidate's searches, their agreement and its measurement times the Run's candidates and searched variants, plus…` | 1–6 | 985, 986, 987, 991, 992, 994 |
| `Threads` `REQ-MC-13.9 REQ-MC-12.4 where Lives return errors at an amount only the agreement tests, in both of a candidate's searches, the Run names, on two thr…` | 1–4 | 452, 453, 452, 453 |
| `Threads` `REQ-MC-13.9 REQ-MC-6.4 on one thread, two threads, eight threads and in a shuffled order, the FI test's results are identical bit for bit, each teste…` | 1–18 | 194, 195, 196, 198, 199, 201, 202, 203, … (10 lines) |
| `Threads` `REQ-MC-13.9 REQ-MC-6.4 the report of the same Run made on one thread, two threads, eight threads and in a shuffled order is the same text, run id, ti…` | 1–7 | 264, 265, 267 ×2, 268, 267, 268 |
| `Threads` `REQ-MC-13.9 REQ-MC-9.2 the count of unsettled plans is exactly that of the Lives up to and including the one that decides each amount, where Lives si…` | 1–23 | 337, 339, 337, 339, 344, 346, 337, 339, … (5 lines) |
| `Threads` `REQ-MC-13.9 a Life past the one that decides its amount that was simulated and returned an error or threw does not fail the Run, and the Run's result…` | 1–12 | 383, 386, 383, 387, 383, 386, 383, 387, … (3 lines) |
| `Threads` `REQ-MC-13.9 never more Lives are in progress at once than the configured threads, in a candidate's two searches together, its agreement, a measuremen…` | 1–12 | 619, 620, 621, 619, 620, 621, 619, 620, … (3 lines) |
| `Threads` `REQ-MC-13.9 on any number of threads the Lives counted at a tested amount are exactly Lives 1 to the one that, taking them in ascending n, settles it…` | 1–10 | 295, 300, 302, 303, 300, 302, 303, 300, … (4 lines) |
| `Threads` `REQ-MC-13.9 where several Lives at one amount return errors, at least one before its verdict is settled and at least one after, the Run names the low…` | 1–2 | 433, 434 |
| `Threads` `REQ-MC-13.9 where several Lives of one measurement return errors, the Run names the same Life on two threads, eight threads and in a shuffled order a…` | 1–5 | 467, 468, 478, 480, 481 |
| `Threads` `REQ-MC-13.9 where several Projection Lives return errors, the Run names the same Life on two threads, eight threads and in a shuffled order as on one…` | 1–2 | 497, 498 |
| `Threads` `REQ-MC-13.9 with eight threads configured and one search running, eight Lives at one tested amount are in progress at once: Lives that each wait for …` | 1–3 | 538, 539, 540 |
| `Threads` `REQ-MC-13.9 with eight threads configured, eight Lives at an amount the agreement tests are in progress at once: Lives that each wait for eight to ha…` | 1–3 | 538, 539, 540 |
| `Threads` `REQ-MC-13.9 with eight threads configured, eight Lives of one measurement are in progress at once: Lives that each wait for eight to have started all…` | 1–3 | 538, 539, 540 |
| `Threads` `REQ-MC-13.9 with eight threads configured, eight Projection Lives are in progress at once: Lives that each wait for eight to have started all finish` | 1–3 | 538, 539, 540 |
| `UnitOrder` `REQ-MC-13.8 REQ-MC-12.1 with candidate months configured, coarse to fine counts the configured candidates from the first configured one, not the cale…` | 1–2 | 34 ×2 |
| `UnitOrder` `REQ-MC-13.8 REQ-MC-13.6 a set's present-position unit under a correlation value runs after every candidate unit of that set under that value` | 1–19 | 34 ×2, 37 ×2, 34, 37 ×2, 34, 37 ×2, 34, 37 ×2, … (2 lines) |
| `UnitOrder` `REQ-MC-13.8 REQ-MC-13.6 the FI test's results are identical, value for value, whether its units run in REQ-MC-13.8's order or in reverse` | 1–13 | 34 ×2, 37 ×2, 34, 37 ×8 |
| `UnitOrder` `REQ-MC-13.8 after the deciding set's first correlation value its second runs, then each other Assumption Set in its configured order, each under the …` | 1 | 34 |
| `UnitOrder` `REQ-MC-13.8 every unit of a Run appears in its order exactly once` | 1–2 | 34 ×2 |
| `UnitOrder` `REQ-MC-13.8 the deciding Assumption Set's units under the first correlation value run before any unit of another set or correlation value` | 1–2 | 34 ×2 |
| `UnitOrder` `REQ-MC-13.8 the sensitivities run after every Assumption Set, in the order scheduled Social Security, the spouse's income, each alternate rules set a…` | 1 | 34 |
| `UnitOrder` `REQ-MC-13.8 within the deciding set under the first correlation value, the candidates run every 12th counted from the first, then every 6th not yet r…` | 1 | 34 |

## Src mutants

Each mutant was built alone, and `MonteCarlo.Agreement` and `MonteCarlo.Threads` run on it. The unmutated copy had no
failure. The copy's hold timeout was cut from 120 s to 8 s for the rows marked †, so that a mutant that never releases a
hold fails sooner.

| Mutant | Tests failed |
|---|---|
| The agreement is skipped: the larger of the two values' own amounts is the Requirement | 20 |
| After a rise the other value does not test the new amount | 5 |
| The resumed search confirms nothing | 8 |
| Amounts already tested are tested again | 7 |
| The search resumes one amount past the failure † | 13 |
| Every simulated Life's unsettled plans are counted, not the counted Lives' † | 4 |
| A discarded Life that finishes after the verdict is counted † | 4 |
| An error past the deciding Life fails the Run † | 1 |
| The first error to finish, not the lowest n, is named | 3 |
| An amount is decided in the order its Lives finish † | 7 |
| One amount's Lives run one after another † | 9 |
| A measurement's Lives and the Projection Lives run on at most two threads † | 3 |
| Each search takes the configured threads for itself, outside the Run's scheduler † | 1 |
| Only the deciding Assumption Set's candidates agree † | 2 |
| The measurement is made at the larger of the two values' own amounts † | 2 |
| `estimate` leaves the agreement out † | 1 |

Two things the first round of mutants showed:

- **A fault that survived.** Counting a discarded Life that finishes after the verdict failed no test: the tests' discarded
  Lives all finished before it. `PastTheDecider` (Threads.fs) was added, which holds the Lives past the deciding one
  until that one has been simulated. The mutant now fails 4 tests.
- **A mutant with no result.** A search resumed from below the grid, not above the failure, reported nothing before its
  560 s limit. It most likely finds the same failing amount for ever. It is not counted above; "resumes one past the
  failure" replaces it.

## Renegotiated existing tests

| Test | Change | Reason |
|---|---|---|
| `MoneySearch` `REQ-MC-12.4 the amounts tested under each correlation value follow from…` | Now "the amounts each correlation value's **own search** tests, **before the two values agree**, …"; reads the candidate units | In agreement a value tests the other's amount, so the amounts it tests in all do depend on the other |
| `MoneySearch` `REQ-MC-12.4 REQ-MC-14.1 at a Requirement one correlation value's search never tested, the report prints…` | Now "…**own** search never tested, **only the agreement**, …"; "not those of the Lives the agreement ran" added | The agreement now tests every Requirement under both values |
| `MoneySearch` `REQ-MC-12.6 REQ-MC-12.4 at a Requirement one correlation value's search never tested, all N validation Lives…` | Now "…**own** search never tested, **only the agreement**, …"; the agreement's Lives 1 to 900 are expected beside the measurement's 1 to 1,000 | As above |
| `MoneySearch` `REQ-MC-12.4 on the invented exemplar, a search with no failing confirmation tests at most…` | "plus one in agreement where the other correlation value's amount is larger" added; the bound rises from 7 to 8 there only | The extra confirmation |
| `MoneySearch` the run-time estimate's formula (changed with the Src) | "their agreement" added to the name and the sum | The estimate includes the agreement |
| `MoneySearch` the F6-8 flag's test (removed with the Src) | Removed | A Requirement now passes under both values, so the flag is gone from the spec |
| `UnitOrder` `a candidate's measurement unit runs immediately after the later of its two…` (retired with the Src) | Replaced by Agreement's `REQ-MC-13.6 REQ-MC-13.8 a candidate's agreement unit runs immediately after the later of its two correlation values'…` | The agreement now runs between them |

New beside them: `MoneySearch` `REQ-MC-14.1 REQ-MC-12.4 a stored Run of model version 3.1 is reported as not having made
its two correlations' searches agree, and Runs of 3.0 and 3.2 are not` (reworded after the code review: a 3.1 Run's
measurement did run every validation Life at the Requirement; seen to fail again with the version test at 3.0).

Setup only, no assertion changed: `FiTestStubs.runOn` runs on one thread, not two. The stub's log of requested Lives is
read by several tests as the Lives an amount was given (`REQ-MC-9.2` failed on it), and on two threads it also holds
Lives simulated past the deciding one and discarded, whose number depends on timing. More than one thread is Threads.fs's
subject.

# Slice 14 names: the Run, the command line, and end to end

Named from the spec alone (Specs/Behavioral/MonteCarlo.md §2, §4, §6, §13 and the cited clauses). Self-grading skipped by standing amendment; an independent grader runs after.

## Tests/Tests.Isolated/MonteCarlo/Determinism.fs (form 1, 6 names)

- ``REQ-MC-6.4 a Run's results are identical, value for value, whether its Lives are simulated on one thread or on four``
- ``REQ-MC-6.4 a Run's results are identical, value for value, whether its Lives are simulated in order or in reverse order``
- ``REQ-MC-6.4 a Run's results are identical, value for value, whether its Lives are simulated one at a time or all in parallel``
- ``REQ-MC-6.4 a Life simulated alone has the same record as the same Life simulated in parallel beside the Run's other Lives``
- ``REQ-MC-13.4 a Run re-run from its recorded inputs under the same model version gives results identical, value for value, to the recorded results``
- ``REQ-MC-13.4 the same recorded inputs run at two different start instants give identical results, so the day a Run is re-run changes nothing``

## Tests/Tests.Integrated/MonteCarlo/MonteCarloCli.fs (form 5, 27 names)

- ``REQ-MC-13.2 a Run records a start instant no earlier than the command's invocation and no later than its exit``
- ``REQ-MC-13.2 a Run given an as-of date records that date, not today, as its as-of date``
- ``REQ-MC-13.2 a Run given no as-of date records today in the configured time zone as its as-of date``
- ``REQ-MC-2.2 REQ-MC-13.2 the Start State stored with a Run equals the Start State read from SonOfLeo for its as-of date, every Person, account, line and balance``
- ``REQ-MC-2.2 the stored Start State keeps, as read, an account the Run left out of the Portfolio because neither Person owns it``
- ``REQ-MC-13.2 the household configuration stored with a Run equals, value for value, the configuration file it read``
- ``REQ-MC-4.4 REQ-MC-13.2 a Run records the version its rules file states, and a rules file stating another version records that other version``
- ``REQ-MC-4.4 a Run given an alternate rules set records that set's version beside the current rules set's version``
- ``REQ-MC-5.2 REQ-MC-13.2 a Run records each Assumption Set it used with every value it carried, filled values marked as filled``
- ``REQ-MC-5.9 REQ-MC-13.2 a Run records the market history file's version, and a changed market history file records a different version``
- ``REQ-MC-13.2 a Run records each Future set it simulated with the configured number of Lives in it``
- ``REQ-MC-9.1 REQ-MC-13.2 a Run records its policy's name and version and every parameter the configuration gave it``
- ``REQ-MC-13.2 a Run records the code version of the build that ran it``
- ``REQ-MC-13.2 a Run records the model version's major and minor numbers``
- ``REQ-MC-4.4 a rules file that states no version fails the Run before any Life is simulated, naming the file, and stores no Life``
- ``REQ-MC-4.4 an alternate rules file that states no version fails the Run before any Life is simulated, naming that file``
- ``REQ-MC-12.6 a configuration giving 999 Lives per Future set fails the Run before any Life is simulated, naming the number, and stores no Life``
- ``REQ-MC-7.7 a configuration naming a state the rules data does not carry fails the Run, naming the state``
- ``REQ-MC-5.1 a configuration whose inflation rate at the as-of date is -100 percent or below fails the Run before any Life is simulated, naming the rate``
- ``REQ-MC-11.1 after a Run the results database holds a record for each Life the Run simulated, in every Future set the report draws on``
- ``REQ-MC-11.1 the aggregates a Run stores equal the aggregates recomputed from the Life records it stored``
- ``REQ-MC-2.2 a stored Run is explained with SonOfLeo's database unreachable, showing the Start State it stored``
- ``REQ-MC-13.4 re-running a recorded Run from its stored inputs gives every Life record and aggregate identical to the recorded Run's``
- ``REQ-MC-2.2 REQ-MC-13.4 re-running a recorded Run after SonOfLeo's data for its as-of date has changed reproduces its results exactly``
- ``REQ-MC-13.4 re-running a recorded Run after its household configuration file has changed on disk reproduces its results exactly``
- ``REQ-MC-13.4 re-running a recorded Run after its rules file has changed on disk reproduces its results exactly``
- ``REQ-MC-5.9 REQ-MC-13.4 re-running a recorded Run after the market history file has changed on disk reproduces its results exactly``

## Carried to slice 14 and owned here (stays in its existing file)

- ``REQ-MC-2.2 a Run explained after SonOfLeo's data for its as-of date has changed shows the Start State it stored, not the changed read`` — Tests/Tests.Integrated/MonteCarlo/ResultsStore.fs (from s12-carried.md). Not duplicated: the MonteCarloCli.fs 2.2 names cover explaining with SonOfLeo unreachable and re-running after the change, which are different claims.

## Ids cited beyond the brief

- REQ-MC-5.1, for the configuration refusing an inflation rate at the as-of date of -100% or below. The build lead listed this refusal for slice 14; the brief does not list 5.1 as also cited. 5.1 is where the spec turns that rate into a monthly rate (via REQ-MC-3.22 and 5.3); the spec states no refusal in words. Flagged for the lead to confirm the citation.

## Clauses not named, and why

- **The run-time estimate (s11-carried.md, review CR-3).** Carried to slice 14 by ruling, but no requirement covers it, and Tests/README.md requires every name to start with the requirement it verifies. It cannot be named until the spec gains a requirement for the estimate (spec finding).
- **A resumed Run refused when the code version differs.** The spec says nothing about resuming a Run or comparing code versions; REQ-MC-13.2 only records the code version. Nothing named.
- **REQ-MC-13.4's "under the same model version".** The spec does not say what a re-run under a different model version does (refused, or allowed and flagged). Only the same-version case is named.
- **The command line's arguments themselves** (configuration location required, as-of date optional, alternate rules sets optional) appear only in the business description; no requirement states the usage or what a missing configuration location does. The as-of default (today) is named only through what the header records (REQ-MC-13.2).
- **REQ-MC-13.2 for a Run that fails before any Life.** The spec does not say whether a failed Run records a header. Not named.

## Independent grading (test writer, before reading Src, 2026-12-19)

No grader report exists for slice 14 (/tmp/mc/s14-grader-report.md absent); the test writer graded the 33 names
against the spec alone, under Skills/TestNameReview and the build lead's general rulings. No name scored below 80.
Changes:

- ``REQ-MC-13.2 a Run records each Assumption Set it used ...`` — "filled values marked as filled" is REQ-MC-5.2's
  ("filled from a named other set or a named outside source and marked as filled"), not 13.2's. Kept, and REQ-MC-5.2
  added to the name (general ruling: keep when it follows from another requirement's text, and cite it).
- ``REQ-MC-7.7 a configuration naming a state ...`` — REQ-MC-7.7 says such a state "fails the Run, naming it"; unlike
  2.4, 2.8, 5.2 and 12.6 it does not say "before any Life is simulated". "before any Life is simulated" removed.
- REQ-MC-5.1 (the as-of inflation refusal): citation confirmed by slice 14 ruling 6; kept as named.
- "today in the configured time zone": the configured time zone is SonOfLeo's `LocalizedTimeZone`
  (App.Utility.Clock, outside Monte Carlo Src); Definitions.md requires a declared zone to map an instant to a date. Kept.
- A Run that fails before any Life: slice 14 ruling 5 defers to the spec's Run-failure requirement; the spec states
  none that records a failed Run, so nothing is written and no header name is added. The "stores no Life" clauses of
  the 4.4, 12.6 and 5.1 names stand.

Uncovered clauses: none found for the five owned requirements (2.2, 4.4, 6.4, 13.2, 13.4). 13.3 and 13.5 are
unenforceable and are not cited.

## Withdrawn: the run-time estimate (slice 14 ruling 1)

No requirement covers the run-time estimate, so it is not a tested feature. The CLI may offer `estimate` as an operator
aid that writes nothing. The run-time-estimate placeholder carried from slice 11 (s11-carried.md, review CR-3) is
withdrawn: no name is written for it here or anywhere.
